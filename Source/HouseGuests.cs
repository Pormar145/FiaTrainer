using System;
using System.IO;
using System.Globalization;
using UnityEngine;
using UnityEngine.SceneManagement;
using UO=UnityEngine.Object;

namespace FiaTools {
    public sealed partial class Panel {
        // The six original post-story residents keep their original ids and option bits.
        // Guests have separate preferences and share only the dialogue/merchant UI.
        const int LocalCount=6, IrisGuest=6, LiaGuest=7, FishGuest=8, GoatGuest=9, MaidGuest=10, KnightGuest=11, ResidentCount=12;
        const int AllGuests=(1<<(ResidentCount-LocalCount))-1;
        static readonly Vector2[] housePoints={
            new Vector2(133.80f,21.45f), new Vector2(124.74f,28.41f),
            new Vector2(141.25f,35.30f), new Vector2(146.40f,32.97f),
            new Vector2(140.40f,30.10f), new Vector2(136.80f,27.35f)
        };
        static readonly string[] houseLocations={"一楼 · 篝火右侧","一楼 · 西侧酒柜前","二楼 · 床与楼梯之间","二楼 · 楼梯右下角","一楼 · 楼梯下方","一楼 · 东门左侧"};
        // The menu follows the same reading order as the two-floor diagram.
        static readonly int[] houseCards={IrisGuest,LiaGuest,MaidGuest,KnightGuest,FishGuest,GoatGuest};
        static bool Upstairs(int id){return id==FishGuest || id==GoatGuest;}
        static readonly string[] archiveActors={"FishPrincess","GoatDemon","ArmorMaid","slaveKnight"};
        static readonly string[] guestTalkPaths={"Talk","FirstTalk","ToForest","ToForestRepeat"};
        // Replay only the localized keys, never the sources' event or choice scripts.
        static string[][] HouseLines(int id) {
            switch(id){
                case IrisGuest: return new[]{new[]{"godOfSlaveTalk0202","godOfSlaveTalk0203","godOfSlaveTalk0204"},new[]{"godOfSlaveTalk0201"}};
                case FishGuest: return new[]{new[]{"fishPrincessTalk0103","fishPrincessTalk0104","fishPrincessTalk0105"},
                    new[]{"fishPrincessTalk0101","fishPrincessTalk0102","fishPrincessTalk0103","fishPrincessTalk0104","fishPrincessTalk0105"}};
                case GoatGuest: return new[]{new[]{"blackGoatTalk0101"},new[]{"blackGoatTalk0101","blackGoatTalk0102"}};
                case MaidGuest: return new[]{new[]{"katrinaTalk0201"},new[]{"katrinaTalk0401","katrinaTalk0402"},
                    new[]{"katrinaTalk0101","katrinaTalk0102","katrinaTalk0103","katrinaTalk0104"},
                    new[]{"katrinaTalk0301","katrinaTalk0302","katrinaTalk0303","katrinaTalk0304","katrinaTalk0305","katrinaTalk0306"}};
                case KnightGuest: return new[]{
                    new[]{"slaveKnightTalk0301","slaveKnightTalk0302","slaveKnightTalk0303","slaveKnightTalk0305"},
                    new[]{"slaveKnightTalk0805","slaveKnightTalk0806","slaveKnightTalk0807"},
                    new[]{"slaveKnightTalk0201","slaveKnightTalk0202"},
                    new[]{"slaveKnightTalk0501","slaveKnightTalk0502"},
                    new[]{"slaveKnightTalk0601","slaveKnightTalk0602","slaveKnightTalk0603","slaveKnightTalk0604",
                        "slaveKnightTalk0605","slaveKnightTalk0606","slaveKnightTalk0607","slaveKnightTalk0608",
                        "slaveKnightTalk0609","slaveKnightTalk0610","slaveKnightTalk0611"},
                    new[]{"slaveKnightTalk0801","slaveKnightTalk0802","slaveKnightTalk0803","slaveKnightTalk0804",
                        "slaveKnightTalk0805","slaveKnightTalk0806","slaveKnightTalk0807"}};
                default: throw new ArgumentOutOfRangeException("id");
            }
        }
        string GuestFile {get{return Path.Combine(Config,"house-guests.txt");}}
        int houseMask;
        bool housePage, houseReady, liaIsHere, upstairs;
        int liaStartFrame;
        int houseFailed;
        Scene houseScene;
        GameObject nativeLia;
        Material houseMaterial;
        Texture2D irisSheet;
        Sprite irisIdle,irisTalk;
        SpriteRenderer irisBody;
        readonly GameObject[] guestTemplates=new GameObject[archiveActors.Length];
        static int GuestBit(int id){return 1<<(id-LocalCount);}
        bool ResidentEnabled(int id){return id<LocalCount?Has(2<<id):(houseMask&GuestBit(id))!=0;}
        void ReadHouse(){
            try {
                int value;
                if(File.Exists(GuestFile) && int.TryParse(File.ReadAllText(GuestFile),out value) && value>=0 && value<=AllGuests)houseMask=value;
            } catch(Exception ex){Debug.LogWarning("[FiaTrainer] Guests settings "+ex.Message);}
        }
        void SetHouse(int bits,bool value){
            houseMask=(value?(houseMask|bits):(houseMask&~bits))&AllGuests;
            houseFailed&=~bits;
            try {
                Directory.CreateDirectory(Config);
                File.WriteAllText(GuestFile,houseMask.ToString(CultureInfo.InvariantCulture));
                Say("来客设置已保存，所有存档共用。");
            } catch(Exception ex){Fail("来客设置仅本次有效",ex);}
            RefreshHouse();
        }
        void ResetHouse(){
            nativeLia=null;houseMaterial=null;irisBody=null;houseReady=false;liaIsHere=false;upstairs=false;
            houseFailed=0;houseScene=default(Scene);
            for(int i=LocalCount;i<ResidentCount;i++){
                figures[i]=null;models[i]=null;animNodes[i]=null;shown[i]=0;elapsed[i]=0;
            }
        }
        void FreeHouseArt(){
            ReleaseIrisLooks();
            if(irisIdle!=null)UO.Destroy(irisIdle);
            if(irisTalk!=null)UO.Destroy(irisTalk);
            if(irisSheet!=null)UO.Destroy(irisSheet);
        }
        GameObject EmptyGuest(int id){
            var go=new GameObject("FiaResident_House_"+id);
            go.SetActive(false);
            if(go.scene!=houseScene)SceneManager.MoveGameObjectToScene(go,houseScene);
            var p=housePoints[id-LocalCount];
            go.transform.position=new Vector3(p.x,p.y,id==LiaGuest?0:p.y);
            return go;
        }
        void PrepareHouse(Scene scene){
            // Each floor is a separate scene. Take its original conversation canvas before
            // progression events remove it. No gameplay scene is loaded to fetch a visitor.
            upstairs=scene.name=="Town_Room2F";
            Transform source=null;
            foreach(var root in scene.GetRootGameObjects()){
                if(upstairs && root.name=="normal")source=root.transform;
                if(!upstairs && root.name=="LiaEvent")source=root.transform.Find("Lia");
            }
            if(source==null){Debug.LogWarning("[FiaTrainer] Missing conversation template in "+scene.name);return;}
            houseScene=scene;
            if(!upstairs){
                nativeLia=source.gameObject;
                liaStartFrame=Time.frameCount;
                liaIsHere=nativeLia.activeInHierarchy || (Flag("ImpCave2",1) && !Flag("Town_Room",13));
            }
            for(int i=LocalCount;i<ResidentCount;i++){
                if(Upstairs(i)!=upstairs)continue;
                try {
                    if(i==IrisGuest)houseMaterial=source.Find("body").GetComponent<SpriteRenderer>().sharedMaterial;
                    if(i==LiaGuest){
                        var art=EmptyGuest(i);
                        figures[i]=art;
                        art.transform.localScale=source.lossyScale;
                        CopyArt(source,art.transform);
                    }
                    CaptureSpeech(i,source);
                    var p=housePoints[i-LocalCount];
                    speech[i].root.transform.position=new Vector3(p.x,p.y,0)+speech[i].offset;
                }catch(Exception ex){
                    houseFailed|=GuestBit(i);
                    Debug.LogWarning("[FiaTrainer] Prepare guest "+i+" "+ex);
                }
            }
            FindPrompts(scene);
            houseReady=true;
            RefreshHouse();
        }
        // Share the wardrobe cache. Copy renderers and event-free animation only.
        // Door guards, allies, item rewards and quest scripts stay in their original scenes.
        void CaptureHouseArt(Transform source){
            for(int i=0;i<guestTemplates.Length;i++){
                string path=archiveActors[i];
                var src=source.Find(path);
                if(src==null)continue;
                var template=new GameObject("GuestArt_"+path);
                template.SetActive(false);template.transform.SetParent(vault.transform,false);
                try {
                    template.transform.localScale=src.localScale;
                    CopyArt(src,template.transform);
                    if(template.GetComponentsInChildren<SpriteRenderer>(true).Length==0)throw new InvalidOperationException("No artwork");
                    foreach(var animator in template.GetComponentsInChildren<Animator>(true)){
                        animator.fireEvents=false;animator.applyRootMotion=false;animator.enabled=true;
                    }
                    if(i==0) {
                        Transform water=template.transform.Find("princess/DirtWater_player");
                        if(water!=null){
                            water.gameObject.SetActive(true);
                            var r=water.GetComponent<SpriteRenderer>();
                            if(r!=null){r.enabled=true;r.color=new Color(.30f,.287f,.255f,1f);}
                        }
                    }
                    guestTemplates[i]=template;
                }catch(Exception ex){UO.Destroy(template);Debug.LogWarning("[FiaTrainer] Guest template "+path+" "+ex.Message);}
            }
        }
        // The capital's kneeling sprite is not in the gallery. Read the texture stream
        // of the installed build directly, without activating Capital2 or its quests.
        // sharedassets15.assets texture 4, SlaveOfGod_Headache, BC7, 10 mip levels.
        void LoadIris(){
            if(irisIdle!=null && irisTalk!=null)return;
            var path=Path.Combine(Application.dataPath,"sharedassets15.assets.resS");
            if(!SystemInfo.SupportsTextureFormat(TextureFormat.BC7))throw new InvalidOperationException("BC7 unavailable");
            byte[] bytes;
            using(var file=new BinaryReader(new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.ReadWrite))){
                if(file.BaseStream.Length!=13533128)throw new InvalidDataException("Unexpected capital resource file");
                bytes=file.ReadBytes(174800);
                if(bytes.Length!=174800)throw new EndOfStreamException();
            }
            var sheet=new Texture2D(512,256,TextureFormat.BC7,true,false);
            Sprite a=null,b=null;
            try{
                sheet.name="FiaIris";sheet.wrapMode=TextureWrapMode.Clamp;sheet.filterMode=FilterMode.Bilinear;
                sheet.LoadRawTextureData(bytes);sheet.Apply(false,true);
                var pivot=new Vector2(.5f,.1f);
                a=Sprite.Create(sheet,new Rect(132,4,120,241),pivot,100f,0,SpriteMeshType.FullRect);
                b=Sprite.Create(sheet,new Rect(4,4,120,241),pivot,100f,0,SpriteMeshType.FullRect);
                a.name="headache";b.name="headache2";
                irisIdle=a;irisTalk=b;irisSheet=sheet;
            }catch{
                if(a!=null)UO.Destroy(a);if(b!=null)UO.Destroy(b);UO.Destroy(sheet);throw;
            }
        }
        void BuildGuest(int id){
            GameObject go=null;
            try {
                if(id==IrisGuest){
                    LoadIris();
                    go=EmptyGuest(id);
                    var body=new GameObject("body");
                    body.transform.SetParent(go.transform,false);
                    body.transform.localPosition=new Vector3(0,0,-1);
                    var r=body.AddComponent<SpriteRenderer>();
                    r.sharedMaterial=houseMaterial;r.sprite=irisIdle;r.flipX=true;irisBody=r;
                }else if(id>=FishGuest && id<FishGuest+guestTemplates.Length){
                    var src=guestTemplates[id-FishGuest];
                    if(src==null)throw new InvalidOperationException("Missing guest template");
                    go=UO.Instantiate<GameObject>(src);go.name="FiaResident_House_"+id;
                    if(go.scene!=houseScene)SceneManager.MoveGameObjectToScene(go,houseScene);
                    var p=housePoints[id-LocalCount];go.transform.position=new Vector3(p.x,p.y,p.y);
                }else throw new InvalidOperationException("Missing local artwork");
                figures[id]=go;
            }catch {if(go!=null)UO.Destroy(go);throw;}
        }
        void PlayHouseIdle(int id){
            var go=figures[id]; if(go==null||!go.activeInHierarchy)return;
            foreach(Animator a in go.GetComponentsInChildren<Animator>()){
                if(a.runtimeAnimatorController==null)continue;
                a.fireEvents=false;
                if(a.HasState(0,Animator.StringToHash("Idle")))a.Play("Idle",0,0);
                a.Update(0f);
            }
        }
        void RefreshHouse(){
            if(!houseReady || !houseScene.IsValid() || SceneManager.GetActiveScene()!=houseScene)return;
            for(int i=LocalCount;i<ResidentCount;i++){
                if(Upstairs(i)!=upstairs)continue;
                if(speech[i]==null || speech[i].root==null){houseFailed|=GuestBit(i);continue;}
                bool want=ResidentEnabled(i) && !(i==LiaGuest && liaIsHere);
                if(!want){ApplyAppearance(i,false,0); continue;}
                if((houseFailed&GuestBit(i))!=0)continue;
                try {
                    if(i>=FishGuest && !artReady){
                        if(!loadingArt && !artFailed)StartCoroutine(ReadArt());
                        continue;
                    }
                    if(figures[i]==null)BuildGuest(i);
                    SetGuestAppearance(i);
                } catch(Exception ex){
                    houseFailed|=GuestBit(i);
                    ApplyAppearance(i,false,0);
                    Debug.LogWarning("[FiaTrainer] Mansion guest "+i+" "+ex);
                    Say(Names[i]+"的外观暂时不可用。",true);
                }
            }
        }
        void TickHouse(){
            if(!houseReady || upstairs)return;
            bool now=nativeLia!=null && nativeLia.activeInHierarchy;
            if(liaIsHere!=now && (now || Time.frameCount>liaStartFrame+3)){
                liaIsHere=now;RefreshHouse();
            }
            TickIrisLook();
        }
        string GuestStatus(int id){
            if(id==LiaGuest && houseReady && nativeLia!=null && nativeLia.activeInHierarchy)return "原剧情在场";
            if(!ResidentEnabled(id))return "未开启";
            if((houseFailed&GuestBit(id))!=0 || (id>=FishGuest && artFailed && !artReady))return "外观未载入";
            if(Present(id))return "已在场";
            if(houseReady && upstairs==Upstairs(id) && id>=FishGuest && loadingArt)return "载入中";
            if(houseReady && upstairs!=Upstairs(id))return Upstairs(id)?"二楼已开启":"一楼已开启";
            return "已开启";
        }
        void DrawHouse(){
            if(Tap(24,127,119,36,"<  返回据点",Shine,Light,15)){housePage=false; Say(""); return;}
            Text(162,125,180,40,"宅邸来客",20,Light,false,true);
            if(Tap(346,127,187,36,"来客外观   >",Shine,Aqua,15,true)){
                housePage=false; stylesPage=true; guestStyleTab=true; Say("");return;
            }
            if(Tap(546,127,173,36,"全部开启",On,Aqua,15,true))SetHouse(AllGuests,true);
            if(Tap(731,127,189,36,"全部关闭",Shine,Light,15))SetHouse(AllGuests,false);
            Text(25,171,896,34,"点击角色即可切换。莉亚在场时保留原剧情，离开后自动补位。",15,Soft);
            for(int slot=0;slot<houseCards.Length;slot++){
                int id=houseCards[slot], j=id-LocalCount;
                float x=24+(slot%2)*454, y=210+(slot/2)*96;
                bool on=ResidentEnabled(id);
                if(Tap(x,y,442,87,"",on?On:Card,Light)){
                    SetHouse(GuestBit(id),!on);on=ResidentEnabled(id);
                }
                Text(x+18,y+4,180,36,Names[id],20,Light,false,true);
                Text(x+231,y+4,134,36,GuestStatus(id),15,on?Aqua:Soft,true);
                SwitchInk(SubLeft+(x+375)*SubWidth,SubTop+(y+22)*SubHeight,on);
                Text(x+18,y+40,206,36,houseLocations[j],16,on?Light:Soft);
                Vector2 p=housePoints[j];
                Text(x+225,y+41,210,35,string.Format(CultureInfo.InvariantCulture,"X  {0:F2}    Y  {1:F2}",p.x,p.y),15,on?Aqua:Soft);
            }
            Text(25,498,890,32,"来客与原地点开关独立。和来客对话不会推进任务、交付道具或改变结局。",15,Sand);
            Text(25,531,890,31,noChat?"据点互动已关闭。可在「互动与外观」中重新开启。":"A 对话，左右键换话题，轻点 T 交易。门或篝火附近可用 E 单独交谈。",15,Soft);
        }
    }
}
