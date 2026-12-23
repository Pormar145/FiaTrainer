using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.Localization.Components;
using P=PlayerController;

namespace FiaTools {
    public sealed partial class Panel {
        int nearId=-1, chatId=-1, lineIndex, topic, cursor;
        bool shopping;
        Animator speaker;
        AnimatorUpdateMode speakerMode;
        string[] lines;

        // Each first entry is the repeat conversation in this NPC's home. Keep the other
        // local conversations intact and available via the arrow keys. Never run an Event.
        static readonly string[][] talkPaths={
            new[]{"Talk","FirstTalk"},
            new[]{"normal/chat","FirstTalk","soldOutChat","soldOutChat (1)"},
            new[]{"Talk","FirstTalk","TalkDead","TalkDeadRepeat"},
            new[]{"MessageText_Inloop","MessageText_OutLoop2","MessageText_InFirst","MessageText_OutFirst"},
            new[]{"Talk","FirstTalk"},
            new[]{"Talk","FirstTalk"}
        };
        sealed class Speech {
            public GameObject root, button, box;
            public LocalizeStringEvent message;
            public string[][] dialogs;
            public string key;
            public Vector3 offset;
        }
        readonly Speech[] speech=new Speech[ResidentCount];
        Speech visibleSpeech;
        float promptAfter;
        // Cache the game's other interact prompts once per scene, including inactive
        // pickups which may appear when the original NPC is removed later this frame.
        readonly List<GameObject> nativePrompts=new List<GameObject>();
        readonly List<Canvas> coveredPrompts=new List<Canvas>();
        int promptScene=-1;
        void FindPrompts(Scene scene){
            if(promptScene==scene.handle)return;
            promptScene=scene.handle;
            nativePrompts.Clear();
            var components=new List<MonoBehaviour>();
            foreach(GameObject root in scene.GetRootGameObjects()) {
                root.GetComponentsInChildren<MonoBehaviour>(true,components);
                foreach(MonoBehaviour component in components) {
                    if(component is global::PickUp)nativePrompts.Add(((global::PickUp)component).text);
                    else if(component is Campfire)nativePrompts.Add(((Campfire)component).text);
                    else if(component is Sit)nativePrompts.Add(((Sit)component).text);
                    else if(component is TeleportDoor)nativePrompts.Add(((TeleportDoor)component).text);
                    else if(component is TeleportInScene2)nativePrompts.Add(((TeleportInScene2)component).text);
                    else if(component is Chest)nativePrompts.Add(((Chest)component).text);
                    else if(component is OpenDoor)nativePrompts.Add(((OpenDoor)component).text);
                    else if(component is LockDoor)nativePrompts.Add(((LockDoor)component).text);
                    else if(component is SleepTeleport)nativePrompts.Add(((SleepTeleport)component).text);
                    else if(component is station)nativePrompts.Add(((station)component).text);
                    else if(component is Shop){
                        Shop shop=(Shop)component;
                        nativePrompts.Add(shop.text);nativePrompts.Add(shop.talkText);
                    } else if(component is TalkText){
                        TalkText talk=(TalkText)component;
                        nativePrompts.Add(talk.text);nativePrompts.Add(talk.talkText);
                    }
                }
            }
        }
        bool OtherAction(){
            foreach(GameObject g in nativePrompts)
                if(g!=null && g.activeInHierarchy)return true;
            return false;
        }
        void CoverPrompts(){
            foreach(GameObject g in nativePrompts) {
                if(g==null || !g.activeInHierarchy)continue;
                Canvas c=g.GetComponentInParent<Canvas>();
                if(c==null || !c.enabled || c.renderMode!=RenderMode.WorldSpace)continue;
                coveredPrompts.Add(c); c.enabled=false;
            }
        }
        void RestorePrompts(){
            foreach(Canvas c in coveredPrompts)if(c!=null)c.enabled=true;
            coveredPrompts.Clear();
        }
        // The game may remove the regular chat node before it removes the NPC.
        // Read the original sequences and UI before any of those event updates run.
        void ReadConversations(Scene s,LoadSceneMode mode){
            if(mode==LoadSceneMode.Single) {
                ClearExhibits();
                nativePrompts.Clear(); promptScene=-1;
                Array.Clear(speech,0,speech.Length);
                ResetHouse();
                DismissSpeech();
                nearId=-1;
            }
            string map=s.name;
            if(mode==LoadSceneMode.Single && (map=="Town_Room" || map=="Town_Room2F"))PrepareHouse(s);
            if(map!="Town_Room" && map!="Town" && map!="FishingHamlet" && map!="DepthsCamp")return;
            foreach(GameObject root in s.GetRootGameObjects()) {
                int id=-1;
                Transform model=root.transform;
                if(map=="Town_Room"){
                    if(root.name=="Lily")id=0;
                    if(root.name=="Nina")id=1;
                    if(root.name=="elder")id=2;
                }
                if(map=="Town" && root.name=="ArmorMaid")id=3;
                if(map=="FishingHamlet" && root.name=="FishPrincess")id=4;
                if(map=="DepthsCamp" && root.name=="BeforeAbyssDead"){
                    id=5;model=root.transform.Find("GoatDemon");
                }
                if(id<0 || model==null)continue;
                try {CaptureSpeech(id,model);}
                catch(Exception ex){Debug.LogWarning("[FiaTrainer] Speech "+ex);}
            }
        }
        void BindSpeech(int id,Transform model){
            FindPrompts(model.gameObject.scene);
            if(speech[id]==null || speech[id].root==null)CaptureSpeech(id,model);
            speech[id].root.transform.position=model.position+speech[id].offset;
        }
        void CaptureSpeech(int id,Transform model){
            TalkText original=null;
            var sets=new List<string[]>();
            foreach(string path in id>=LocalCount?guestTalkPaths:talkPaths[id]){
                Transform node=model.Find(path);
                TalkText t=node==null?null:node.GetComponent<TalkText>();
                if(t==null || t.dialog==null || t.dialog.Length==0)continue;
                if(original==null)original=t;
                sets.Add((string[])t.dialog.Clone());
            }
            if(original==null || original.text==null || original.talkText==null)
                throw new InvalidOperationException("Missing resident dialogue "+id);
            Transform src=original.text.transform.parent;
            Canvas world=src.GetComponent<Canvas>();
            if(world==null || world.renderMode!=RenderMode.WorldSpace || original.talkText.transform.parent!=src)
                throw new InvalidOperationException("Unexpected dialogue canvas "+id);
            // Clone only the world-space UI, never the TalkText, quest or player triggers.
            // A separate scene root keeps it aligned when a different outfit replaces the art.
            foreach(MonoBehaviour script in src.GetComponentsInChildren<MonoBehaviour>(true)){
                if(!(script is UnityEngine.UI.Graphic) && !(script is UnityEngine.UI.CanvasScaler) &&
                    !(script is UnityEngine.UI.GraphicRaycaster) && !(script is LocalizeStringEvent))
                    throw new InvalidOperationException("Unexpected dialogue behaviour "+script);
            }
            GameObject anchor=new GameObject("FiaSpeech_"+id);
            anchor.SetActive(false);
            try {
                if(anchor.scene!=model.gameObject.scene)SceneManager.MoveGameObjectToScene(anchor,model.gameObject.scene);
                anchor.transform.position=original.transform.position;
                GameObject ui=Instantiate(src.gameObject,anchor.transform,true);
                ui.name=src.name;
                var view=new Speech();
                view.root=anchor;
                view.offset=original.transform.position-model.position;
                view.button=ui.transform.Find(original.text.name).gameObject;
                view.box=ui.transform.Find(original.talkText.name).gameObject;
                view.message=view.box.GetComponentInChildren<LocalizeStringEvent>(true);
                if(view.message==null)throw new InvalidOperationException("Missing localized text "+id);
                view.dialogs=id>=LocalCount && id!=LiaGuest?HouseLines(id):sets.ToArray();
                view.button.SetActive(false); view.box.SetActive(false);
                ui.SetActive(true);
                speech[id]=view;
            } catch {Destroy(anchor);throw;}
        }
        void DismissSpeech(){
            if(visibleSpeech!=null && visibleSpeech.root!=null)visibleSpeech.root.SetActive(false);
            visibleSpeech=null;
        }
        void SyncSpeech(){
            bool talking=chatId>=0 && !shopping;
            int id=talking?chatId:(!open && Time.unscaledTime>=promptAfter?nearId:-1);
            Speech v=id>=0?speech[id]:null;
            if(v!=visibleSpeech)DismissSpeech();
            if(v==null || v.root==null)return;
            visibleSpeech=v;
            if(talking && v.key!=lines[lineIndex]){
                v.key=lines[lineIndex];
                v.message.StringReference.TableEntryReference=v.key;
            }
            if(v.button.activeSelf==talking)v.button.SetActive(!talking);
            if(v.box.activeSelf!=talking)v.box.SetActive(talking);
            if(!v.root.activeSelf)v.root.SetActive(true);
        }
        int Nearest(){
            if(player==null || noChat || ((options&Residents)==0 && houseMask==0) || !player.isActiveAndEnabled || P.isH || P.isDead ||
               P.isStoryline || P.isstuning || P.isConsensual || P.ishurting || P.isResting || P.isdash || P.ishealing || CreatePlayer.specialDead ||
               UIManager.isPaused || UIManager.isMap || UIManager.isUpgrade || (Time.timeScale==0 && !open))return -1;
            int best=-1;
            float min=3.6f*3.6f;
            for(int i=0;i<ResidentCount;i++) {
                if(!ResidentEnabled(i) || speech[i]==null || speech[i].root==null || !Present(i) || figures[i]==null || figures[i].scene.handle!=SceneManager.GetActiveScene().handle)continue;
                Vector2 d=figures[i].transform.position-player.transform.position;
                if(i>=LocalCount && (Mathf.Abs(d.x)>1.65f || d.sqrMagnitude>2.55f*2.55f))continue;
                if(Mathf.Abs(d.x)<=(i==3?3.6f:2f) && d.sqrMagnitude<=min){ min=d.sqrMagnitude; best=i; }
            }
            return best;
        }
        void StartTalk(int id){
            if(open || id<0 || id>=ResidentCount || Nearest()!=id) return;
            Show();
            if(!open || !Ready()){Hide(); return;}
            chatId=id; nearId=-1; shopping=false; cursor=0;
            CoverPrompts();
            SetTopic(0);
            if(id>=LocalCount)SyncGuestSpeaker(id);
            GameObject visual=VisibleModel(id);
            if(visual!=null && (id>=LocalCount || shown[id]==0)) {
                foreach(Animator a in visual.GetComponentsInChildren<Animator>()){
                    if(a.runtimeAnimatorController==null || !a.HasState(0,Animator.StringToHash("Speak")))continue;
                    speaker=a; speakerMode=a.updateMode;
                    a.updateMode=AnimatorUpdateMode.UnscaledTime;
                    a.Play("Speak",0,0); break;
                }
            }
        }
        void SetTopic(int index){
            if(chatId<0)return;
            string[][] sets=speech[chatId].dialogs;
            topic=(index+sets.Length)%sets.Length;
            lines=sets[topic];
            lineIndex=0;
            Say("");
        }
        void NextLine(){
            if(chatId<0 || shopping)return;
            if(lineIndex+1<lines.Length)lineIndex++;
            else Hide();
        }
        void EndTalk(){
            DismissSpeech();
            RestorePrompts();
            if(chatId>=0)promptAfter=Time.unscaledTime+0.1f;
            if(speaker!=null) {
                speaker.updateMode=speakerMode;
                if(speaker.isActiveAndEnabled && speaker.HasState(0,Animator.StringToHash("Idle"))) speaker.Play("Idle",0,0);
            }
            if(chatId==FishGuest)PlayHouseIdle(FishGuest);
            int previous=chatId;
            speaker=null; shopping=false; chatId=-1; nearId=-1; lines=null;
            if(previous>=LocalCount)SyncGuestSpeaker(previous);
        }
        void StoreView(bool enter){
            if(chatId<0)return;
            shopping=enter; cursor=0; Say("");
            if(chatId==IrisGuest)TickIrisLook();
        }
        void OpenStore(int id){
            StartTalk(id);
            if(chatId==id && open)StoreView(true);
        }
        void Approach(bool interact,bool dedicated,bool trade){
            int id=Nearest();
            int previous=nearId;
            nearId=id>=0 && !OtherAction()?id:-1;
            if(id<0)return;
            if(trade)OpenStore(id);
            else if(dedicated || (interact && nearId==id && previous==id && Time.unscaledTime>=promptAfter))StartTalk(id);
        }
        // T still trades on a short release at the same resident. A new
        // prayer cancels the pending tap so it cannot open a store on release.
        int tradeCandidate=-1;
        float tradeUntil;
        bool QuickTrade(){
            if(Input.GetKeyDown(KeyCode.T)){
                tradeCandidate=Nearest();
                tradeUntil=Time.unscaledTime+.18f;
            }
            if(tradeCandidate<0)return false;
            if(Input.GetKey(SummonKey) || Time.unscaledTime>=tradeUntil ||
                Input.GetKeyDown(KeyCode.UpArrow) || Input.GetKeyDown(KeyCode.LeftArrow) || Input.GetKeyDown(KeyCode.RightArrow)){
                tradeCandidate=-1;
                return false;
            }
            if(Input.GetKey(KeyCode.T))return false;
            int id=tradeCandidate;tradeCandidate=-1;
            return id==Nearest();
        }
        void InteractionKeys(){
            if(!open){
                Approach(Input.GetKeyDown(P.CheckKey),Input.GetKeyDown(KeyCode.E),QuickTrade());
                return;
            }
            nearId=-1;
            if(chatId<0)return;
            if(!Ready() || !Present(chatId) || noChat){Hide();return;}
            if(Input.GetKeyDown(P.runKey) || Input.GetMouseButtonDown(1)){
                if(shopping) StoreView(false); else Hide();
                return;
            }
            if(Input.GetKeyDown(KeyCode.T)) { StoreView(!shopping); return; }
            bool next=Input.GetKeyDown(KeyCode.E)||Input.GetKeyDown(P.CheckKey)||Input.GetKeyDown(KeyCode.Return)||Input.GetKeyDown(KeyCode.KeypadEnter);
            if(shopping){
                int count=ShopSize();
                if(Input.GetKeyDown(KeyCode.DownArrow)) cursor=(cursor+1)%count;
                if(Input.GetKeyDown(KeyCode.UpArrow)) cursor=(cursor+count-1)%count;
                if(next) Purchase(cursor);
            } else {
                if(Input.GetKeyDown(KeyCode.LeftArrow)) SetTopic(topic-1);
                else if(Input.GetKeyDown(KeyCode.RightArrow)) SetTopic(topic+1);
                else if(next || Input.GetMouseButtonDown(0)) NextLine();
            }
        }
    }
}
