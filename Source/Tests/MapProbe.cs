using System;
using System.IO;
using System.Collections;
using System.Reflection;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.Rendering;
using Light2D=UnityEngine.Experimental.Rendering.Universal.Light2D;
using P=PlayerController;
using Panel=FiaTools.Panel;

public sealed class FiaProbe:MonoBehaviour {
    static FiaProbe active;
    string root,slot,dir;
    Panel panel;
    int good,bad;
    float until;
    static BindingFlags inst=BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.Instance;
    public static void StartTest() {
        if(active!=null) return;
        GameObject go=new GameObject("FiaTestOnly");
        DontDestroyOnLoad(go);
        active=go.AddComponent<FiaProbe>();
        Application.runInBackground=true;
        Application.targetFrameRate=80;
        active.until=Time.realtimeSinceStartup+560;
    }
    void Update() { if(Time.realtimeSinceStartup>until) { Debug.Log("[QA] TIMEOUT"); Application.Quit(2); } }
    static void Log(string v){Debug.Log("[QA] "+v);}
    void OnEnable(){Application.logMessageReceived+=OnLog;}
    void OnDisable(){Application.logMessageReceived-=OnLog;}
    void OnLog(string message,string stack,LogType t){if(t==LogType.Exception && stack.Contains("FiaProbe"))Application.Quit(3);}
    void Check(bool b,string text) { Log((b?"PASS ":"FAIL ")+text); if(b) good++; else bad++; }
    object Get(object o,string k){return o.GetType().GetField(k,inst).GetValue(o);}
    void Set(object o,string k,object v){o.GetType().GetField(k,inst).SetValue(o,v);}
    object Call(string key,params object[] values) {return typeof(Panel).GetMethod(key,inst).Invoke(panel,values);}
    string Stat() {return (string)Get(panel,"status");}
    void Capture(int i){
        Canvas c=(Canvas)Get(panel,"canvas");
        if(c==null) { Check(false,"no UI canvas"); return; }
        int w=Screen.width,h=Screen.height;
        int old=c.sortingOrder;
        GameObject go=new GameObject("FiaPreview");
        Camera cam=go.AddComponent<Camera>();
        cam.enabled=false;
        cam.clearFlags=CameraClearFlags.SolidColor; cam.backgroundColor=new Color(0.14f,0.14f,0.25f);
        cam.orthographic=true; cam.orthographicSize=h*0.5f; cam.nearClipPlane=0.3f; cam.farClipPlane=100;
        cam.transform.position=new Vector3(-9000,-9000,-20);
        cam.cullingMask=1<<5;
        foreach(Transform item in c.GetComponentsInChildren<Transform>(true)) item.gameObject.layer=5;
        RenderTexture saved=RenderTexture.active;
        RenderTexture rt=RenderTexture.GetTemporary(w,h,24,RenderTextureFormat.ARGB32);
        try {
            cam.targetTexture=rt;
            c.renderMode=RenderMode.ScreenSpaceCamera;
            c.worldCamera=cam; c.planeDistance=10;
            Canvas.ForceUpdateCanvases();
            cam.Render();
            RenderTexture.active=rt;
            Texture2D shot=new Texture2D(w,h,TextureFormat.RGB24,false);
            shot.ReadPixels(new Rect(0,0,w,h),0,0); shot.Apply();
            byte[] bytes=shot.EncodeToPNG();
            File.WriteAllBytes(Path.Combine(dir,"off"+i+".png"),bytes);
            Log("UI size="+w+"x"+h+" bytes="+bytes.Length+" active="+c.gameObject.activeInHierarchy+" labels="+Get(panel,"labelCount")+" boxes="+Get(panel,"boxCount"));
            Check(bytes.Length>30000,"render menu "+i);
            Destroy(shot);
        } finally {
            c.worldCamera=null; c.renderMode=RenderMode.ScreenSpaceOverlay; c.sortingOrder=old;
            cam.targetTexture=null; RenderTexture.active=saved; RenderTexture.ReleaseTemporary(rt); Destroy(go);
        }
    }
    object atlas;
    object Map(string name, params object[] xs) {return atlas.GetType().GetMethod(name,inst).Invoke(atlas,xs);}
    IList Marks {get{return (IList)Get(atlas,"marks");}}
    bool MapOpen {get{return (bool)Get(panel,"mapOpen");}}
    bool Open {get{return (bool)Get(panel,"open");}}
    void Key(bool f7,bool esc=false,bool f8=false){Call("RouteKeys",false,f7,esc,f8);}
    object Mark(string kind,string caption=null) {
        foreach(object p in Marks)if(Get(p,"type").ToString()==kind && (caption==null || (string)Get(p,"label")==caption))return p;
        return null;
    }
    void Hover(object p){
        Vector2 v=(Vector2)Get(p,"pos");Set(atlas,"nib",v);Map("PlaceQuill",v);
        Map("Interact",v,0f,false,false,false);
    }
    string ReadState(){
        var bytes=new System.Text.StringBuilder();
        string[] files=Directory.GetFiles(root,"*",SearchOption.AllDirectories);
        Array.Sort(files,StringComparer.Ordinal);
        foreach(string name in files)bytes.Append(name).Append(Convert.ToBase64String(File.ReadAllBytes(name)));
        return bytes.ToString();
    }
    void Layout(string scene,int width,int height){
        Map("Resize",width,height); Map("Draw");
        Map("Interact",new Vector2(-4,-4),0f,false,false,false);
        IList all=(IList)Get(atlas,"labels");
        float w=(float)Get(atlas,"viewWidth"),h=(float)Get(atlas,"viewHeight");
        bool ok=all.Count==0;
        for(int i=0;i<all.Count;i++){
            Rect box=(Rect)all[i];
            if(box.xMin<0 || box.yMin<0 || box.xMax>w || box.yMax>h)ok=false;
            for(int j=i+1;j<all.Count;j++)if(box.Overlaps((Rect)all[j]))ok=false;
        }
        foreach(object p in Marks){
            string type=Get(p,"type").ToString();
            if(!(bool)Get(p,"shown"))ok=false;
            if(((Rect)Get(p,"tag")).width!=0)ok=false;
            Vector2 pos=(Vector2)Get(p,"pos");
            if(pos.x<0 || pos.y<0 || pos.x>w || pos.y>h)ok=false;
            if(type=="Rare" && (string)Get(p,"sprite")!="rare")ok=false;
            if(type=="Camp" && (string)Get(p,"sprite")!="camp")ok=false;
            if(type=="Coach" && (string)Get(p,"sprite")!="coach")ok=false;
            if(type=="Common" && (string)Get(p,"sprite")!="spot")ok=false;
            if(type=="Gate" && !((string)Get(p,"sprite")).StartsWith("gate"))ok=false;
            if((string)Get(p,"label")=="道具" || (string)Get(p,"label")=="符文" || (string)Get(p,"label")=="相邻区域")ok=false;
            foreach(Rect r in all)if(r.Contains(pos))ok=false;
        }
        Check(ok,scene+" pins visible with no labels at rest "+width+"x"+height);
        bool interactive=true;
        foreach(object p in Marks){
            Hover(p);
            Rect tag=(Rect)Get(p,"tag");
            bool shown=Get(atlas,"hovered")==p && tag.width>0 && all.Count==1 &&
                tag.xMin>=0 && tag.yMin>=0 && tag.xMax<=w && tag.yMax<=h;
            foreach(object other in Marks){
                if(other!=p && ((Rect)Get(other,"tag")).width>0)shown=false;
                if(tag.Contains((Vector2)Get(other,"pos")))shown=false;
            }
            if(!shown){Log("BAD PIN "+Get(p,"label")+" "+tag+" "+Get(p,"pos"));interactive=false;}
        }
        Map("Interact",new Vector2(-4,-4),0f,false,false,false);
        Check(interactive && all.Count==0 && Get(atlas,"hovered")==null,scene+" each pin alone shows one contained label "+width+"x"+height);
    }
    static readonly string[] bellScenes={"Bridge","Town","GreatBridge","Sewer2","Capital2","BeachStation","SecretTrail2","ForestInside2","ChurchBackyard","DepthsForest3","ElfVillage2"};
    void StationCheck(string scene,Array sites){
        int expected=Array.IndexOf(bellScenes,scene);
        int total=0;
        foreach(object pin in Marks)if(Get(pin,"type").ToString()=="Coach")total++;
        var p=Mark("Coach","马车站");
        global::ring trigger=null;int live=0;
        foreach(var bell in Resources.FindObjectsOfTypeAll<global::ring>()){
            if(bell.gameObject.scene!=SceneManager.GetActiveScene())continue;
            trigger=bell;live++;
        }
        int count=expected<0?0:1;
        Check(total==count && live==count && p==Get(atlas,"coach") && (p!=null)==(expected>=0),scene+" matches travel bell survey ("+total+")");
        if(expected<0){
            if(scene=="FishingINN2")Check(p==null && FindObjectOfType<Car>()!=null,"decorative wagon does not create a station");
            return;
        }
        if(trigger==null || p==null)return;
        var box=trigger.GetComponent<Collider2D>();
        Vector2 hit=box.transform.TransformPoint(box.offset);
        Vector2 world=(Vector2)Get(p,"world");
        bool aligned=false;
        foreach(object s in sites){
            if(Get(s,"source").ToString()!="Station" || (string)Get(s,"scene")!=scene)continue;
            aligned=(int)Get(s,"value")==expected && Vector2.Distance((Vector2)Get(s,"at"),hit)<.01f;
        }
        Check(aligned && trigger.num==expected && Vector2.Distance(world,hit)<.005f,scene+" pin and journal at actual bell hitbox #"+expected);
        StationManager sm=FindObjectOfType<StationManager>();
        int value=sm.stations[0].PickUp[expected];
        bool present=trigger.station.activeSelf;
        string state=present?"车已到站":(value==1?"已解锁":"未解锁");
        Check((string)Get(atlas,"coachState")==state && ((string)Get(atlas,"coachHint")).Contains(present?"按 A":"攻击车铃"),scene+" live station state "+state);
        bool enabled=trigger.enabled;
        if(scene=="Town")Capture(60);
        Hover(p);
        Check(Get(atlas,"hovered")==p,scene+" hover coach icon");
        Map("Interact",((Rect)Get(p,"tag")).center,0f,false,false,false);
        Check(Get(atlas,"hovered")==null && ((Rect)Get(p,"tag")).width==0,scene+" station label disappears on leaving icon");
        Hover(p);
        if(scene=="Sewer2")Capture(61);
        Map("Interact",new Vector2(1,1),6f,false,false,false);
        Map("Interact",new Vector2(1,1),6f,false,false,false);
        var legend=(Rect)Get(atlas,"coachButton");
        Map("Interact",legend.center,0f,true,true,false);
        Vector2 aim=(Vector2)Get(p,"anchor");
        Check((bool)Get(p,"shown") && (float)Get(atlas,"zoom")==8 && Get(atlas,"hovered")==p && aim.x>0 && aim.x<(float)Get(atlas,"viewWidth") && aim.y>0 && aim.y<(float)Get(atlas,"viewHeight"),scene+" sidebar recovers station at maximum zoom");
        Check(((Rect)Get(p,"tag")).width==0,scene+" sidebar never leaves a pinned tooltip");
        Hover(p);
        Check(((Rect)Get(p,"tag")).width>0 && Vector2.Distance(aim,(Vector2)Get(p,"pos"))>=35,scene+" leader leaves bell visible");
        Map("Interact",Vector2.zero,0f,false,false,true);
        Map("Interact",legend.center,0f,true,true,false);
        Check((bool)Get(p,"shown") && (float)Get(atlas,"zoom")>=2 && !(bool)Get(atlas,"dragging"),scene+" click to locate bell");
        if(scene=="Bridge")Capture(62);
        if(scene=="Town")Capture(63);
        Map("Interact",Vector2.zero,0f,false,false,true);
        Check((float)Get(atlas,"zoom")==1 && (bool)Get(p,"shown"),scene+" return to whole map after station");
        Check(value==sm.stations[0].PickUp[expected] && trigger.enabled==enabled && trigger.station.activeSelf==present,scene+" no summon, unlock or trigger change");
        if(scene=="Sewer2"){
            Vector2 hero=(Vector2)Get(Mark("Hero"),"world");
            var active=SceneManager.GetActiveScene();
            int[] route=sm.stations[0].PickUp;
            string last=global::map.carPosition;
            try {
                route[expected]=1;
                Map("Collect",active,hero);
                Check((string)Get(atlas,"coachState")=="已解锁" && !trigger.station.activeSelf,"unlocked station can be away");
                global::map.carPosition=scene;
                Map("Collect",active,hero);
                Check((string)Get(atlas,"coachState")=="车已到站","arrival shown independently of saved access");
            }finally{
                route[expected]=value;global::map.carPosition=last;
                Map("Collect",active,hero);Map("Draw");
            }
        }
    }
    void CheckKeys(){
        P.isStoryline=true; Key(true); Check(!Open,"F7 ignored during story");P.isStoryline=false;
        P.isDead=true; Key(true); Check(!Open,"F7 ignored after death");P.isDead=false;
        UIManager.isPaused=true; Key(true); Check(!Open,"F7 ignored while game paused");UIManager.isPaused=false;
        UIManager.isMap=true; Key(true); Check(!Open,"F7 ignored during game map");UIManager.isMap=false;
        UIManager.isUpgrade=true;Key(true);Check(!Open,"F7 ignored during upgrade");UIManager.isUpgrade=false;
        Time.timeScale=0;Key(true);Check(!Open,"F7 respects pause by another system");Time.timeScale=1;
        Key(false,false,true);Check(Open && !MapOpen,"F8 still opens regular menu");
        Call("SelectPage",0);
        IList rows=(IList)Get(panel,"rows");
        if(rows.Count>0){
            var first=rows[0];string before=(string)Get(first,"text");
            Set(first,"text","555");
            Key(true);
            Check(Open && !MapOpen && (string)Get(first,"text")=="555" && (bool)Get(panel,"warning"),"F7 preserves unapplied edits in F8");
            Call("Paint",new Vector2(120,714),true);
            Check(Open && !MapOpen && (string)Get(first,"text")=="555","map button preserves unapplied edits");
            Set(first,"text",before);
        }else Check(false,"missing F8 values");
        Key(true);Check(MapOpen && Open && Time.timeScale==0,"F7 from F8 shows the atlas");
        Key(false,true);Check(!Open && !MapOpen && Time.timeScale==1,"Esc closes map from F8");
    }
    void PickupCheck(P who){
        Check((int)Get(atlas,"gates")==5 && (int)Get(atlas,"rare")==3 && (int)Get(atlas,"common")==2,"First 5 exits 3 gold 2 white");
        Check(Mark("Rare","符文 · 树")!=null && Mark("Rare","符文 · 光芒")!=null && Mark("Rare","灵魂等级 +1")!=null,"First named rewards");
        Check(Mark("Gate","过桥往梅赛德斯")!=null && Mark("Gate","遗忘之森深处")!=null && Mark("Gate","牺牲礼拜堂")!=null,"First destinations");
        object white=Mark("Common");
        Hover(white);
        Check(Get(atlas,"hovered")==white && ((Rect)Get(white,"tag")).width>0 && ((string)Get(white,"label")).StartsWith("金钱"),"hover shows ordinary pickup amounts");
        PickUp rune=null,money=null;
        foreach(PickUp p in FindObjectsOfType<PickUp>()){
            if(p.IsRuin && p.ruinNum==11)rune=p;
            if(p.IsMoney)money=p;
        }
        Scene current=SceneManager.GetActiveScene();
        var hero=(Vector2)who.transform.position;
        if(rune==null || money==null){Check(false,"test pickups");return;}
        var list=rune.Manager.GetComponent<PickUpManager>().picks;
        if(rune.num>=list.Count)Check(false,"loaded rune manager list");
        else {
            var flag=list[rune.num];int old=flag.PickUp;
            try {
                flag.PickUp=1;
                Map("Collect",current,hero);
                Check((int)Get(atlas,"rare")==2 && Mark("Rare","符文 · 树")==null && (int)Get(atlas,"common")==2,"claimed rune hidden before destroy");
            } finally{flag.PickUp=old;}
        }
        var sparkle=money.spot;
        try {
            money.spot=null;
            Map("Collect",current,hero);
            Check((int)Get(atlas,"common")==1 && (int)Get(atlas,"rare")==3,"claimed money disappears");
        }finally{money.spot=sparkle;}
        try{
            rune.enabled=false;
            Map("Collect",current,hero);
            Check((int)Get(atlas,"rare")==2 && Mark("Rare","符文 · 树")==null,"disabled pickup excluded");
        }finally{rune.enabled=true;}
        var door=FindObjectOfType<TeleportSence>();
        var collider=door.GetComponent<Collider2D>();
        try{
            collider.enabled=false;
            Map("Collect",current,hero);
            Check((int)Get(atlas,"gates")==5 && (int)Get(atlas,"inactiveGates")==1,"inactive trigger still shown separately");
        }finally{collider.enabled=true;}
        Set(atlas,"hovered",null);
        Map("Collect",current,hero);Map("Draw");
        Check(Mark("Rare","符文 · 树")!=null && (int)Get(atlas,"common")==2 && (int)Get(atlas,"inactiveGates")==0,"scan reflects restored test data");
    }
    void ZoomCheck(){
        Vector2 v=new Vector2(260,280);
        Map("Interact",v,3f,false,false,false);
        Check((float)Get(atlas,"zoom")>1.8f && (float)Get(atlas,"zoom")<2,"wheel zoom");
        Capture(30);
        Vector2 initial=(Vector2)Get(atlas,"pan");
        Map("Interact",v,0f,true,true,false);
        Map("Interact",v+new Vector2(-75,62),0f,false,true,false);
        Check((bool)Get(atlas,"dragging") && ((Vector2)Get(atlas,"pan")-initial).sqrMagnitude>6000,"mouse pan");
        Map("Interact",v,0f,false,false,false);
        Check(!(bool)Get(atlas,"dragging"),"drag release");
        Map("Interact",v,6f,false,false,false);Map("Interact",v,6f,false,false,false);
        Check((float)Get(atlas,"zoom")==8f,"zoom upper limit");
        Map("Interact",v,0f,false,false,true);
        Check((float)Get(atlas,"zoom")==1 && (Vector2)Get(atlas,"pan")==Vector2.zero,"reset zoom and position");
        Map("Interact",v,-5f,false,false,false);
        Check((float)Get(atlas,"zoom")==1,"zoom lower limit");
        Check((bool)Map("Interact",((Rect)Get(atlas,"closeButton")).center,0f,true,true,false),"click close control");
        Check((bool)Map("Interact",((Rect)Get(atlas,"topKey")).center,0f,true,true,false),"click F7 key cap");
    }
    void MazeCheck(){
        int links=0;bool ok=true;
        object sample=null;
        foreach(object p in Marks)if((bool)Get(p,"linked")){
            links++;
            Hover(p);
            if(p!=Get(atlas,"hovered"))ok=false;
            Vector2 destination=(Vector2)Get(p,"landing");
            if(!((Rect)Get(atlas,"area")).Contains(destination))ok=false;
            if((string)Get(p,"label")!="通道 "+links.ToString("00"))ok=false;
            if(Mathf.Abs(destination.x-213)<1 && Mathf.Abs(destination.y+43)<1)sample=p;
        }
        Check(ok && links==12 && (int)Get(atlas,"gates")==15,"12 numbered same-scene transfers with valid destinations");
        if(sample!=null){
            Hover(sample);
            Check(sample==Get(atlas,"hovered") && ((Rect)Get(sample,"tag")).width>0,"inspect transfer at icon");
            Capture(31);
        }else Check(false,"sample portal found");
        Map("Interact",new Vector2(-1,-1),0f,false,false,false);
        Check(Get(atlas,"hovered")==null,"leave gate hides route");
    }
    IEnumerator Start() {
        yield return null; yield return null;
        panel=FindObjectOfType<Panel>();
        dir=Path.GetFullPath(Path.Combine(Application.dataPath,".."));
        root=Path.Combine(dir,"TestData");
        slot=Path.Combine(root,"Save01");
        SettingManager sm=FindObjectOfType<SettingManager>();
        string actual=sm==null?"":(string)Get(sm,"filePath");
        string trainerRoot=(string)typeof(Panel).GetField("Root",BindingFlags.NonPublic|BindingFlags.Static).GetValue(null);
        Log("title actual="+actual+" trainer="+trainerRoot+" expected="+root+" batch="+Application.isBatchMode);
        if(panel==null || !String.Equals(Path.GetFullPath(actual),Path.Combine(root,"SettingData"),StringComparison.OrdinalIgnoreCase) ||
            !String.Equals(Path.GetFullPath(trainerRoot),root,StringComparison.OrdinalIgnoreCase)) {
            Log("FATAL isolation or startup"); Application.Quit(3); yield break;
        }
        Directory.CreateDirectory(slot); P.SaveDataNum=1; CreatePlayer.CampFire=0;
        yield return UnityEngine.Localization.Settings.LocalizationSettings.InitializationOperation;
        yield return new WaitForSecondsRealtime(.4f);
        Key(true);Check(!Open,"title ignores F7");
        Key(false,false,true);Call("Paint",new Vector2(120,714),true);
        Check(Open&&!MapOpen && (bool)Get(panel,"warning"),"title blocks map button");
        Key(false,true);
        int index=10;
        string[] levels={"First","Town","Town_Room","DepthsMaze1","FishingINN","Church3","Sewer2","DemonRuin2","Bridge","Room","Prison7","UpTown2","Capital","ForestInside","ElfRoom","Chapel2F","DownTownCamp","BeachStation","Town_Room2F","Tutorial","GreatBridge","Sewer","Sewer3","CapitalRoom","Capital2","DownTown","DownTown2","DownTown3","DepthsForest","DepthsForest2","DepthsCamp","DepthsForest3","WatchTowerDepths","WatchTowerCapital","UpTown","CapitalPassage","FishingHamlet","FishingHamlet2","FishingHamlet3","FishingINN2","FishingINN3","Beach","SeaCave","Pantheon","Prison","Prison2","Prison3","Prison4","Prison5","Prison6","SecretTrail","SecretTrail2","SecretTrail3","ImpCave","ImpCave2","ImpCave3","ForestInside2","ForestInside3","ElfVillage","WormNest","WormNest2","ElfVillage2","Church","Church2","Church4","Church5","ChurchSecret","Confessional","ChurchBackyard","SkyLand","SkyLand2","DemonRuin","DemonRuin3","DemonRuin4","Abyss","BreedingFarm","BreedingFarm2","BreedingFarm3","PantheonInside"};
        // Independent counts from scene components, excluding mutually exclusive sensors at the same door.
        int[] expectedCamps={1,1,1,0,0,1,1,1,0,0,1,0,1,0,0,0,1,0,0,2,1,1,1,0,1,0,0,1,0,1,1,1,0,0,1,0,1,0,0,0,1,1,1,1,0,1,0,0,0,1,0,0,0,0,0,1,0,1,0,1,0,1,0,1,1,0,1,0,0,0,0,0,0,0,0,1,1,0,0};
        int[] expectedRegions={1,2,2,4,7,8,3,9,1,0,5,3,3,1,1,0,4,7,2,0,3,3,3,3,3,4,4,4,4,4,4,4,4,3,3,3,7,7,7,7,7,7,7,10,5,5,5,5,5,5,6,6,6,6,6,6,1,1,1,1,1,1,8,8,8,8,8,8,8,8,8,9,9,9,9,9,9,9,10};
        int[] expectedDoors={5,13,9,15,5,3,7,3,3,7,6,3,3,3,1,1,2,1,4,1,1,4,4,2,3,2,4,2,5,1,1,3,2,2,3,2,2,2,2,8,5,2,1,2,4,4,4,3,2,3,3,1,3,3,1,2,1,3,2,2,1,2,6,2,5,2,2,1,1,2,2,2,3,3,1,2,3,1,2};
        int[] maxWidth={126,132,94,292,124,183,171,175,114,88,134,148,252,104,40,50,123,80,60,125,124,100,204,69,130,52,86,157,279,38,97,158,38,38,159,130,101,116,126,109,79,162,72,74,160,97,93,109,120,56,154,55,102,105,70,94,47,154,78,172,87,93,68,78,97,105,39,39,54,102,100,51,100,83,144,138,131,94,61};
        int[] maxHeight={99,163,123,260,126,138,126,157,71,55,90,148,112,102,27,31,66,58,137,171,72,130,158,36,134,79,86,98,205,56,86,85,42,36,78,66,104,97,106,106,88,108,101,77,85,132,78,101,70,79,99,55,79,72,83,51,44,141,85,108,52,112,95,44,92,96,55,26,31,147,152,67,72,53,71,81,36,39,80};
        foreach(string scene in levels){
            SceneManager.LoadScene(scene);
            yield return null;yield return null;yield return new WaitForSecondsRealtime(index<30?1.2f:.75f);
            P who=FindObjectOfType<P>();
            Check(who!=null && SceneManager.GetActiveScene().name==scene,"loaded "+scene);
            if(who==null || SceneManager.GetActiveScene().name!=scene){index++;continue;}
            var point=FindObjectOfType<Campfire>();
            var gate=FindObjectOfType<TeleportSence>();
            var door=FindObjectOfType<TeleportDoor>();
            var lift=FindObjectOfType<Elevator>();
            if(scene!="First"){
                if(point!=null)who.transform.position=point.transform.position;
                else if(gate!=null)who.transform.position=gate.transform.position+Vector3.up*2;
                else if(door!=null)who.transform.position=door.transform.position+Vector3.down*2;
                else if(lift!=null)who.transform.position=lift.transform.position+Vector3.up*2;
                else if(scene=="SkyLand")who.transform.position=new Vector3(0,56,0);
            }
            P.isStoryline=false;P.isDead=false;P.isH=false;P.isConsensual=false;
            UIManager.isPaused=false;UIManager.isMap=false;UIManager.isUpgrade=false;
            Time.timeScale=1;
            if(scene=="First")CheckKeys();
            var before=ReadState();
            var hero=who.transform.position;
            float hp=P.hp;
            int saveNum=P.SaveDataNum;
            Camera cam=Camera.main;
            var pos=cam.transform.position;
            float size=cam.orthographicSize;
            var orig=cam.targetTexture;
            var renderers=FindObjectsOfType<Renderer>();
            bool[] hidden=Array.ConvertAll(renderers,r=>r.forceRenderingOff);
            var lights=FindObjectsOfType<Light2D>();
            float[] brightness=Array.ConvertAll(lights,l=>l.intensity);
            Color[] colors=Array.ConvertAll(lights,l=>l.color);
            var modules=FindObjectsOfType<UnityEngine.EventSystems.BaseInputModule>();
            bool[] enabledBefore=Array.ConvertAll(modules,m=>m.enabled);
            bool visible=Cursor.visible;
            var cursor=Cursor.lockState;
            if(scene=="First")Time.timeScale=.75f;
            float slow=Time.timeScale;
            float start=Time.realtimeSinceStartup;
            Key(true);
            float elapsed=(Time.realtimeSinceStartup-start)*1000;
            Check(MapOpen,"open via F7 handler "+scene);
            if(!MapOpen){Log("info open="+Open+" hero="+who+" player="+Get(panel,"player")+" scene="+SceneManager.GetActiveScene().name+" special="+CreatePlayer.specialDead);index++;continue;}
            atlas=Get(panel,"atlas");
            Log("MAP "+scene+" hero="+hero+" bounds="+Get(atlas,"area")+" gates="+Get(atlas,"gates")+" rare="+Get(atlas,"rare")+" common="+Get(atlas,"common")+" labels="+((IList)Get(atlas,"labels")).Count+" ms="+elapsed);
            bool intact=cam==Camera.main && pos==cam.transform.position && size==cam.orthographicSize && orig==cam.targetTexture;
            for(int i=0;i<renderers.Length;i++)if(renderers[i].forceRenderingOff!=hidden[i])intact=false;
            for(int i=0;i<lights.Length;i++)if(lights[i].intensity!=brightness[i] || lights[i].color!=colors[i])intact=false;
            Check(intact,scene+" original camera, renderers and lighting restored");
            var rt=Get(atlas,"terrain") as RenderTexture;
            Check(rt!=null && rt.IsCreated() && Mathf.Max(rt.width,rt.height)<=3072,scene+" bounded terrain texture");
            Check((Vector2)Get(Mark("Hero"),"world")== (Vector2)hero,scene+" hero location");
            Check(Array.TrueForAll(modules,m=>!m.enabled) && Time.timeScale==0 && Panel.BlockGameInput(),scene+" input and time paused");
            yield return null;yield return null;
            Check(MapOpen && Time.timeScale==0 && Panel.BlockGameInput(),"map pause "+scene);
            if(!MapOpen){index++;continue;}
            Layout(scene,1024,768);Layout(scene,1920,1080);Layout(scene,2560,1080);Layout(scene,Screen.width,Screen.height);
            int campCount=0;
            foreach(object x in Marks)if(Get(x,"type").ToString()=="Camp")campCount++;
            int dormant=0; bool aligned=true;
            var jtype=atlas.GetType().GetNestedType("Journal",BindingFlags.Public|BindingFlags.NonPublic);
            var sites=jtype.GetField("sites",BindingFlags.Static|BindingFlags.NonPublic|BindingFlags.Public).GetValue(null) as Array;
            foreach(object pin in Marks){
                if(Get(pin,"type").ToString()!="Camp")continue;
                Vector2 p=(Vector2)Get(pin,"world");
                bool match=false;
                foreach(object entry in sites)if((string)Get(entry,"scene")==scene && Get(entry,"source").ToString()=="Fire" && Vector2.Distance((Vector2)Get(entry,"at"),p)<1.5f)match=true;
                if(!match)aligned=false;
            }
            foreach(Campfire p in Resources.FindObjectsOfTypeAll<Campfire>())if(p.gameObject.scene.name==scene && !p.isActiveAndEnabled)dormant++;
            if(dormant>0)Log("DORMANT "+scene+" "+dormant);
            Check(aligned,scene+" fire coordinates match journal");
            Check(campCount==expectedCamps[index-10] && campCount==(int)Get(atlas,"camps"),scene+" matches camp survey ("+campCount+")");
            StationCheck(scene,sites);
            if(scene=="ChurchSecret"){
                var secret=Mark("Camp");
                Check(secret!=null && ((string)Get(secret,"label")).Contains("前往天之境"),"special save point also shows route");
                Capture(33);
            }
            if(scene=="Tutorial")Capture(34);
            if(index<=17)Capture(index);
            var bounds=(Rect)Get(atlas,"area");
            Check((int)Get(atlas,"gates")==expectedDoors[index-10],scene+" matches static exit survey");
            Check(bounds.width<=maxWidth[index-10] && bounds.height<=maxHeight[index-10],scene+" hero is within map envelope");
            if(scene=="SkyLand"){
                Check((int)Get(atlas,"inactiveGates")==2 && Mark("Gate","未开放 · 教堂密室")!=null && Mark("Gate","未开放 · 女神的闺房")!=null,"SkyLand two disabled entrances remain on map");
            }
            if(scene=="Prison7" || scene=="ElfVillage2" || scene=="PantheonInside"){
                Check((int)Get(atlas,"inactiveGates")==1,scene+" inactive gate is distinguished");
            }
            if(scene=="Prison7")Capture(32);
            if(scene=="First"){
                PickupCheck(who);ZoomCheck();
            } else if(scene=="DepthsMaze1")MazeCheck();
            else if(scene=="Church3")Check(Mark("Rare","宝箱 · 圣血")!=null && Mark("Rare","宝箱 · 圣发")!=null && Mark("Rare","宝箱 · 符文 · 雷电")!=null && (int)Get(atlas,"rare")==5,"named chest loot and no double counting");
            else if(scene=="Room" || scene=="Prison7")Check((int)Get(atlas,"links")==2,scene+" paired internal gates");
            else if(scene=="Town")Check((int)Get(atlas,"gates")==13 && Mark("Gate","宅邸大门")!=null && Mark("Gate","村屋二楼")!=null,"Town duplicate sensors merged and village rooms separated");
            else if(scene=="Town_Room2F")Check(Mark("Gate","村内房间")!=null && Mark("Gate","梅赛德斯宅邸")!=null,"Town upper floor to corresponding rooms");
            index++;
            Key(index%3==1,index%3==2,index%3==0);
            bool restored=Time.timeScale==slow && Cursor.lockState==cursor && Cursor.visible==visible;
            for(int i=0;i<modules.Length;i++)if(modules[i]!=null && modules[i].enabled!=enabledBefore[i])restored=false;
            Check(restored && !Open && !MapOpen,scene+" key close, cursor, time scale and input restored");
            Check(Get(atlas,"terrain")==null && !rt.IsCreated() && Marks.Count==0 && Get(atlas,"coach")==null,scene+" texture and pins released");
            if(scene=="Town"){
                Key(false,false,true);
                Call("Paint",new Vector2(-300,-300),false);
                Call("Paint",new Vector2(120,714),true);
                Check(MapOpen && Open && Mark("Coach","马车站")!=null && Time.timeScale==0,"F8 map button shows the real Town bell");
                Key(false,true);Check(!Open && Time.timeScale==slow,"F8 map button restores play");
            }
            Call("RouteKeys",true,false,false,false);
            bool ready=(bool)Get(panel,"guideOpen") && Time.timeScale==0;
            Check(ready,scene+" guide opens");
            if(ready){
                var journal=Get(atlas,"journal");
                int group=expectedRegions[index-11];
                Check((int)Get(journal,"region")==group && ((IList)Get(journal,"main")).Count>0,scene+" main and region");
                Map("GuideInput",11);
                Map("GuideInput",12);
                Check((int)Get(atlas,"district")==group && Get(atlas,"tileSprite")!=null && ((IList)Get(atlas,"entries")).Count>0,scene+" local targets and map");
                Map("GuideInput",32);
                int count=0;
                foreach(object entry in (IList)Get(atlas,"entries")){
                    var dest=Get(entry,"target");
                    if((string)Get(dest,"scene")==scene && Get(dest,"source").ToString()=="Fire")count++;
                }
                Check(count==campCount,scene+" journal matches F7 fires");
                if(Array.IndexOf(bellScenes,scene)>=0){
                    IList entries=(IList)Get(atlas,"entries");int choice=-1;
                    for(int n=0;n<entries.Count;n++){
                        object goal=Get(entries[n],"target");
                        if((string)Get(goal,"scene")==scene && Get(goal,"source").ToString()=="Station")choice=n;
                    }
                    Check(choice>=0,scene+" F6 includes station in locations");
                    if(choice>=0) {
                        Map("Choose",choice);Map("DrawGuide");
                        if(scene=="Town")Capture(64);
                        Key(true);
                        var coach=Mark("Coach","马车站");
                        var objective=Get(atlas,"objective");
                        Check(MapOpen && coach!=null && objective!=null && Vector2.Distance((Vector2)Get(Get(objective,"target"),"at"),(Vector2)Get(coach,"world"))<.01f,scene+" F6 target aligns with F7 coach");
                        if(scene=="Bridge")Capture(65);
                        Call("RouteKeys",true,false,false,false);
                        Check((bool)Get(panel,"guideOpen") && !MapOpen && (int)Get(atlas,"chosen")==choice,scene+" F6 returns to same station");
                    }
                }
                Key(false,true);
                Check(Time.timeScale==slow&&!Open&&Get(atlas,"journal")==null&&Get(atlas,"tileSprite")==null,scene+" F6 closes cleanly");
            }
            Check(before==ReadState() && P.SaveDataNum==saveNum && P.hp==hp && who.transform.position==hero,scene+" unchanged test save and player state");
            yield return null;
            Check(!Panel.BlockGameInput(),scene+" input unlocked after close frame");
            if(scene=="First"){
                for(int j=0;j<3;j++){
                    Key(true);
                    Check(MapOpen && (float)Get(atlas,"zoom")==1 && (int)Get(atlas,"rare")==3 && Marks.Count==12,"fresh view after reopen "+j);
                    if(j==0){P.isStoryline=true;Key(false);P.isStoryline=false;}
                    else Key(true);
                    Check(!Open && !MapOpen && Get(atlas,"terrain")==null,"repeat map cleanup "+j);
                    yield return null;
                }
                Key(false,false,true);
                Check(Open && !MapOpen,"F8 can still open after F7");
                Key(false,true);
                Time.timeScale=1;
            }
        }
        Log("COMPLETE "+good+" passed "+bad+" failed");
        Application.Quit(bad==0?0:1);
    }
}