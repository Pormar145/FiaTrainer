using System;
using System.IO;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.Rendering;
using UO=UnityEngine.Object;
using Light2D=UnityEngine.Experimental.Rendering.Universal.Light2D;

namespace FiaTools {
    public sealed partial class Panel {
        sealed class Pose {
            public readonly string label, node, motion;
            public readonly bool stop, still;
            public GameObject template;
            public AnimationClip clip;
            public Exhibit exhibit;
            public string animatorPath;
            public Pose(string display,string source=null,string animation=null,bool endPose=false,bool singleFrame=false) {
                label=display; node=source; motion=animation; stop=endPose; still=singleFrame;
            }
        }
        // Exact scene object names, not the captions on the bonus room's buttons.
        readonly Pose[][] looks={
            new Pose[]{
                new Pose("宅邸 · 待机"),new Pose("宅邸 · 说话","Lily","Speak"),
                new Pose("招呼","Lily","Hello"),new Pose("诀别 · 静候","Lily_pregnant","Speak",false,true),
                new Pose("诀别 · 说话","Lily_pregnant (1)","Speak")},
            new Pose[]{
                new Pose("商人 · 待机"),new Pose("打招呼","Nina","Hello"),new Pose("商人 · 说话","Nina (1)","Speak"),
                new Pose("获救","Nina_rescue","Rescue"),new Pose("悬吊","nina_hang"),new Pose("倒下","nina_dead"),
                new Pose("H · 花","Nina (2)","H_Flower")},
            new Pose[]{ new Pose("宅邸 · 原貌") },
            new Pose[]{
                new Pose("守门 · 待机"),new Pose("守门 · 说话","ArmorMaid (1)","Speak"),
                new Pose("落泪","ArmorMaid (2)","Cry"),new Pose("战斗 · 待机","armorMaid_Battle","Idle"),
                new Pose("战斗 · 说话","armorMaid_Battle (1)","Speak"),new Pose("行走","armorMaid_Battle (2)","Walk"),
                new Pose("出击","armorMaid_Battle (3)","Atk"),new Pose("失衡","armorMaid_Battle (4)","Stun"),
                new Pose("倒下","armorMaid_Battle (5)","Dead",true),new Pose("跪姿","armorMaid_Battle (6)","StunForever"),
                new Pose("H · 巢穴","maidH","H_Loop")},
            new Pose[]{
                new Pose("渔村 · 待机"),new Pose("渔村 · 说话","FishPrincess (2)","Speak"),
                new Pose("回望","FishPrincess","Look"),new Pose("形态二 · 待机","FishPrincess (3)","Idle"),
                new Pose("形态二 · 说话","FishPrincess (4)","Speak"),new Pose("形态三 · 待机","FishPrincess (5)","Idle"),
                new Pose("形态三 · 说话","FishPrincess (6)","Speak"),new Pose("形态四 · 待机","FishPrincess (7)","Idle"),
                new Pose("形态四 · 说话","FishPrincess (8)","Speak")},
            new Pose[]{
                new Pose("营地 · 待机"),new Pose("说话","GoatDemon (1)","Speak"),new Pose("微笑","GoatDemon (2)","Smile"),
                new Pose("兽化 · 待机","GoatBeast","Idle"),new Pose("兽化 · 受击","GoatBeast (1)","Hurt"),
                new Pose("H · 单人","GoatDemon (3)","H")}
        };
        readonly int[] attire=new int[LocalCount], shown=new int[ResidentCount];
        readonly GameObject[] models=new GameObject[ResidentCount], animNodes=new GameObject[ResidentCount];
        readonly float[] elapsed=new float[ResidentCount];
        bool stylesPage, noChat, loadingArt, artReady, artFailed;
        GameObject vault;
        string ProfileFile { get { return Path.Combine(Config,"residents-v2.txt"); } }
        void ReadStyles() {
            try {
                if(!File.Exists(ProfileFile))return;
                string[] s=File.ReadAllText(ProfileFile).Trim().Split(',');
                if(s.Length!=7)return;
                noChat=s[0]=="1";
                for(int i=0;i<6;i++){
                    int v;
                    attire[i]=int.TryParse(s[i+1],out v) && v>=0 && v<looks[i].Length ? v : 0;
                }
            } catch(Exception ex){ Debug.LogWarning("[FiaTrainer] Appearance settings "+ex.Message); }
        }
        void WriteStyles(){
            try {
                Directory.CreateDirectory(Config);
                string packed=noChat?"1":"0";
                foreach(int v in attire)packed+=","+v;
                File.WriteAllText(ProfileFile,packed);
            } catch(Exception ex){Fail("本次设置只在游戏退出前有效",ex);}
        }
        void Cycle(int id,int by){
            if(id<0 || id>=6 || looks[id].Length<=1) return;
            int count=looks[id].Length;
            attire[id]=by==0?0:(attire[id]+count+by)%count;
            Say(Names[id]+"  /  "+looks[id][attire[id]].label+"。"+(Has(2<<id)?"外观设置已更新。":"此角色尚未开启据点显示。"));
            WriteStyles();
            RefreshModel(id);
        }
        bool Present(int i) {
            return (figures[i]!=null && figures[i].activeInHierarchy) || (models[i]!=null && models[i].activeInHierarchy);
        }
        GameObject VisibleModel(int i) {
            return models[i]!=null && models[i].activeInHierarchy?models[i]:figures[i];
        }
        void ShowBase(int i,bool visible) {
            if(figures[i]==null || figures[i].activeSelf==visible)return;
            figures[i].SetActive(visible);
            if(visible && i>=LocalCount)PlayHouseIdle(i);
        }
        void RefreshModel(int i) {
            ApplyAppearance(i,Has(2<<i),attire[i]);
        }
        // Personal settings are kept separately for each location. Only the templates
        // are shared. Their instances, animation clocks and visibility are per resident.
        void ApplyAppearance(int i,bool visible,int wanted) {
            if(figures[i]==null)return;
            if(models[i]==null){SilenceExhibit(i,true); shown[i]=0; animNodes[i]=null;}
            if(models[i]!=null && (!visible || wanted!=shown[i])) {
                SilenceExhibit(i,true);
                models[i].SetActive(false);
                UO.Destroy(models[i]); models[i]=null; animNodes[i]=null; shown[i]=0;
            }
            if(!visible || wanted==0){ShowBase(i,visible);return;}
            if(models[i]!=null && shown[i]==wanted){
                bool speaking=UseHouseSpeaker(i);
                if(speaking)SilenceExhibit(i,false);
                if(models[i].activeSelf==speaking)models[i].SetActive(!speaking);
                ShowBase(i,speaking);
                return;
            }
            ShowBase(i,true);
            if(!artReady) {
                if(!loadingArt && !artFailed) StartCoroutine(ReadArt());
                return;
            }
            Pose pose=AvailableLooks(i)[wanted];
            if(pose.template==null && i==KnightGuest && pose.node==null && wanted>=10 && wanted<=13){
                try{BuildKnightCell(pose,wanted-10);}
                catch(Exception ex){Fail("监牢立绘不可用，已显示初版",ex);return;}
            }
            if(pose.template==null) { Say("该外观暂时不可用，已保留普通形态。",true); return; }
            GameObject copy=null;
            try {
                Transform anchor=figures[i].transform;
                copy=UO.Instantiate<GameObject>(pose.template);
                copy.name="FiaPose_"+i;
                if(copy.scene!=figures[i].scene) SceneManager.MoveGameObjectToScene(copy,figures[i].scene);
                Vector3 feet=anchor.position;
                feet.z=feet.y;
                copy.transform.position=feet;
                copy.transform.rotation=Quaternion.identity;
                if(i==5 && pose.node.StartsWith("GoatBeast"))copy.transform.localScale*=0.57f;
                if(i>=LocalCount)FitGuestLook(i,copy,pose,wanted);
                GameObject bind=copy;
                if(!string.IsNullOrEmpty(pose.animatorPath)) bind=copy.transform.Find(pose.animatorPath).gameObject;
                // Non-legacy clips require a binding in Unity Player. This empty Animator has
                // no controller or state machine and cannot dispatch any original animation events.
                if(pose.clip!=null) {
                    Animator binding=bind.AddComponent<Animator>();
                    binding.fireEvents=false;
                    binding.applyRootMotion=false;
                    binding.cullingMode=AnimatorCullingMode.AlwaysAnimate;
                }
                copy.SetActive(true);
                if(pose.clip!=null) pose.clip.SampleAnimation(bind,0);
                bool talk=UseHouseSpeaker(i);
                if(talk)copy.SetActive(false);else figures[i].SetActive(false);
                models[i]=copy; shown[i]=wanted; animNodes[i]=bind; elapsed[i]=0;
                if(pose.exhibit!=null)exhibits[i]=new ExhibitState{show=pose.exhibit};
            } catch(Exception ex) {
                if(copy!=null) {copy.SetActive(false); UO.Destroy(copy);}
                ShowBase(i,true);
                Fail("外观切换失败，已保留普通形态",ex);
            }
        }
        void TickArt(){
            for(int i=0;i<ResidentCount;i++) {
                if(models[i]==null || animNodes[i]==null || !models[i].activeInHierarchy){
                    if(exhibits[i]!=null && (models[i]==null || exhibits[i].started))
                        SilenceExhibit(i,models[i]==null || animNodes[i]==null);
                    continue;
                }
                Pose pose=AvailableLooks(i)[shown[i]];
                AnimationClip clip=pose.clip;
                if(pose.still || clip==null || clip.length<=0.001f) continue;
                float step=chatId==i ? Time.unscaledDeltaTime : Time.deltaTime;
                if(step<=0 || (pose.stop && elapsed[i]>=clip.length)) continue;
                try {
                    if(exhibits[i]!=null){AdvanceExhibit(i,exhibits[i],step);continue;}
                    float t=elapsed[i]+step;
                    elapsed[i]=pose.stop?Mathf.Min(t,clip.length):Mathf.Repeat(t,clip.length);
                    clip.SampleAnimation(animNodes[i],elapsed[i]);
                }
                catch(Exception ex) {
                    SilenceExhibit(i,true);
                    Debug.LogWarning("[FiaTrainer] Animation "+ex.Message);
                    ShowBase(i,ResidentEnabled(i) && !(i==LiaGuest && liaIsHere));
                    models[i].SetActive(false); UO.Destroy(models[i]); models[i]=null;
                    animNodes[i]=null; shown[i]=0;
                }
            }
        }
        // Loading the gallery additively is only needed once per process, on demand.
        // Do not let its audio manager steal the active scene's camera or sound bank.
        public static bool SkipArchiveAudio(Component who) {
            if(instance!=null && instance.IsSummonSource(who))return true;
            if(instance==null || !instance.loadingArt || who==null || who.gameObject.scene.name!="BonusRoom"
                || SceneManager.GetActiveScene()==who.gameObject.scene) return false;
            // Suppress the archive's auxiliary scene roots before they can register light, input or audio.
            try {
                foreach(GameObject root in who.gameObject.scene.GetRootGameObjects()){
                    if(root.name=="Light" || root.name=="Global Volume" || root.name=="Main Camera"
                        || root.name=="Canvas" || root.name=="EventSystem")root.SetActive(false);
                }
            }catch(Exception ex){ Debug.LogWarning("[FiaTrainer] Gallery isolation "+ex.Message); }
            return true;
        }
        // URP registers global lights in OnEnable, before any gallery scripts run.
        // While activating the extra scene keep the map light enabled for every render,
        // letting the two global lights take turns registering between frames.
        readonly List<Light2D> mapLights=new List<Light2D>();
        bool activating;
        void ShowLights(ScriptableRenderContext context,Camera[] cameras) { SetMapLights(true); }
        void ParkLights(ScriptableRenderContext context,Camera[] cameras) { SetMapLights(false); }
        void SetMapLights(bool value){
            foreach(Light2D light in mapLights) if(light!=null && light.enabled!=value)light.enabled=value;
        }
        void BeginActivation(){
            if(activating || GraphicsSettings.currentRenderPipeline==null)return;
            Scene map=SceneManager.GetActiveScene();
            foreach(Light2D light in UO.FindObjectsOfType<Light2D>()){
                if(light.gameObject.scene==map && light.isActiveAndEnabled && light.lightType==Light2D.LightType.Global)
                    mapLights.Add(light);
            }
            if(mapLights.Count==0)return;
            activating=true;
            RenderPipelineManager.beginFrameRendering+=ShowLights;
            RenderPipelineManager.endFrameRendering+=ParkLights;
            SetMapLights(false);
        }
        void EndActivation(){
            if(!activating)return;
            RenderPipelineManager.beginFrameRendering-=ShowLights;
            RenderPipelineManager.endFrameRendering-=ParkLights;
            SetMapLights(true);
            mapLights.Clear();
            activating=false;
        }
        IEnumerator ReadArt() {
            if(loadingArt || artReady || SceneManager.GetSceneByName("BonusRoom").isLoaded)yield break;
            loadingArt=true;
            while(summonSource!=null) yield return null;
            SceneManager.sceneLoaded+=CaptureArt;
            AsyncOperation load=null;
            try {
                load=SceneManager.LoadSceneAsync("BonusRoom",LoadSceneMode.Additive);
            } catch(Exception ex) {Debug.LogWarning("[FiaTrainer] Archive open "+ex);}
            try {
                if(load!=null) {
                    load.allowSceneActivation=false;
                    while(!load.isDone && load.progress<0.9f)yield return null;
                    if(!load.isDone)BeginActivation();
                    load.allowSceneActivation=true;
                    yield return load;
                }
            } finally {
                if(load!=null && !load.isDone) load.allowSceneActivation=true;
                SceneManager.sceneLoaded-=CaptureArt;
                EndActivation();
            }
            Scene archive=SceneManager.GetSceneByName("BonusRoom");
            if(archive.IsValid() && archive.isLoaded && archive!=SceneManager.GetActiveScene()){
                AsyncOperation unload=SceneManager.UnloadSceneAsync(archive);
                if(unload!=null) yield return unload;
            }
            yield return null;
            loadingArt=false;
            artReady=vault!=null;
            artFailed=!artReady;
            if(artReady) RefreshResidents();
            else Say("未能载入特别收录，已保留普通形态。",true);
        }
        void CaptureArt(Scene scene,LoadSceneMode mode) {
            if(!loadingArt || mode!=LoadSceneMode.Additive || scene.name!="BonusRoom") return;
            Transform modelsRoot=null;
            foreach(GameObject g in scene.GetRootGameObjects()) {
                g.SetActive(false);
                if(g.name=="MainNPC")modelsRoot=g.transform;
            }
            EndActivation();
            if(modelsRoot==null)return;
            vault=new GameObject("FiaArtCache");
            vault.SetActive(false);
            vault.transform.SetParent(transform,false);
            CaptureHouseArt(modelsRoot);
            for(int i=0;i<ResidentCount;i++)foreach(Pose pose in AvailableLooks(i)) {
                if(pose.node==null || pose.template!=null)continue;
                try { PrepareArt(ArchiveSource(modelsRoot,pose),pose); }
                catch(Exception ex){Debug.LogWarning("[FiaTrainer] Template "+pose.node+" "+ex);}
            }
        }
        static string Relative(Transform obj,Transform parent) {
            string key="";
            while(obj!=null && obj!=parent){ key=obj.name+(key.Length==0?"":"/"+key); obj=obj.parent; }
            return key;
        }
        static GameObject Part(Transform source,Transform parent) {
            GameObject t=UO.Instantiate<GameObject>(source.gameObject,parent,false);
            t.name=source.name;
            return t;
        }
        void PrepareArt(Transform src,Pose p) {
            if(src==null) throw new InvalidOperationException("Source missing");
            if(p.motion!=null) {
                foreach(Animator a in src.GetComponentsInChildren<Animator>(true)) {
                    if(a.runtimeAnimatorController==null)continue;
                    foreach(AnimationClip clip in a.runtimeAnimatorController.animationClips) {
                        if(clip.name!=p.motion) continue;
                        p.clip=clip; p.animatorPath=Relative(a.transform,src);
                        ReadExhibit(a,p);
                        break;
                    }
                    if(p.clip!=null)break;
                }
                if(p.clip==null) throw new InvalidOperationException("Clip missing "+p.motion);
            }
            GameObject g;
            if(p.node=="GoatDemon (3)") {
                // Keep only the NPC's own mesh and props. Never copy the player branch or a paired event.
                g=new GameObject("GoatSolo"); g.SetActive(false); g.transform.SetParent(vault.transform,false);
                Transform a=src.Find("GoatDemon");
                Transform b=new GameObject("GoatDemon").transform;
                b.SetParent(g.transform,false); b.localPosition=a.localPosition; b.localRotation=a.localRotation; b.localScale=a.localScale;
                Part(a.Find("h"),b).SetActive(true);
                foreach(string prop in new string[]{"sofa","pillow","pillow2","pillow3"}) {
                    Transform part=src.Find(prop);
                    if(part!=null) Part(part,g.transform);
                }
            } else if(p.node=="slaveKnightH"){
                // Retain the adult knight alone.
                g=PortraitParts(src,"KnightSolo","body");
            } else if(p.motion=="SexLia"){
                g=PortraitParts(src,"LiaCave","body","leg","leg2","FiaShadow","LiaH","posSE");
            } else g=Part(src,vault.transform);
            g.SetActive(false);
            g.transform.localPosition=Vector3.zero;
            foreach(Transform tr in g.GetComponentsInChildren<Transform>(true)) tr.gameObject.tag="Untagged";
            // SpriteSkin references the cloned bone transforms. Keep it, never copy scripts to a live resident.
            foreach(MonoBehaviour m in g.GetComponentsInChildren<MonoBehaviour>(true)) {
                if(m==null || m.GetType().FullName=="UnityEngine.U2D.Animation.SpriteSkin") continue;
                m.enabled=false; UO.DestroyImmediate(m);
            }
            foreach(Animator a in g.GetComponentsInChildren<Animator>(true)) {
                a.fireEvents=false; a.enabled=false; UO.DestroyImmediate(a);
            }
            foreach(Component c in g.GetComponentsInChildren<Component>(true)){
                if(c==null || c is Transform || c is SpriteRenderer || c is SpriteMask || c is SortingGroup ||
                   c.GetType().FullName=="UnityEngine.U2D.Animation.SpriteSkin") continue;
                if(c is ParticleSystemRenderer || c is Rigidbody2D) continue;
                UO.DestroyImmediate(c);
            }
            foreach(Rigidbody2D rb in g.GetComponentsInChildren<Rigidbody2D>(true)) UO.DestroyImmediate(rb);
            if(g.GetComponentsInChildren<SpriteRenderer>(true).Length==0) throw new InvalidOperationException("Empty art");
            if(g.GetComponentsInChildren<Collider2D>(true).Length!=0 || g.GetComponentsInChildren<Collider>(true).Length!=0) throw new InvalidOperationException("Unexpected collider");
            foreach(MonoBehaviour m in g.GetComponentsInChildren<MonoBehaviour>(true)) if(m!=null && m.GetType().FullName!="UnityEngine.U2D.Animation.SpriteSkin") throw new InvalidOperationException("Unexpected script");
            if(g.GetComponent<SortingGroup>()==null) g.AddComponent<SortingGroup>();
            p.template=g;
        }
    }
}
