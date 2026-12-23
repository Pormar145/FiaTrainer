using System;
using System.IO;
using System.Collections.Generic;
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
        active.until=Time.realtimeSinceStartup+240;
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
    string ReadState(){
        var bytes=new System.Text.StringBuilder();
        string[] files=Directory.GetFiles(root,"*",SearchOption.AllDirectories);
        Array.Sort(files,StringComparer.Ordinal);
        foreach(string name in files)bytes.Append(name).Append(Convert.ToBase64String(File.ReadAllBytes(name)));
        return bytes.ToString();
    }

    bool Guide {get{return (bool)Get(panel,"guideOpen");}}
    void F6(){Call("RouteKeys",true,false,false,false);}
    void G(int cmd){Map("GuideInput",cmd);}
    object Book{get{return Get(atlas,"journal");}}
    object Progress{get{return Get(Book,"p");}}
    IList Entries{get{return (IList)Get(atlas,"entries");}}
    string Target(object e){return (string)Get(Get(e,"target"),"key");}
    object Simulate(object p){
        object journal=Activator.CreateInstance(Book.GetType(),inst,null,new object[]{p},null);
        Set(atlas,"journal",journal);
        return journal;
    }
    static BindingFlags stat=BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.Static;
    object Global(Type t,string name){return t.GetField(name,stat).GetValue(null);}
    object Find(IList page,string id){
        foreach(object e in page)if((string)Get(e,"id")==id)return e;
        return null;
    }
    object Item(string id){
        foreach(IList area in (IEnumerable)Get(Book,"local")){
            object e=Find(area,id);if(e!=null)return e;
        }
        return null;
    }
    int Sum(string key){
        int n=0;foreach(int k in (int[])Get(Book,key))n+=k;
        return n;
    }
    bool At(string id,string state){
        var e=Item(id);
        return e!=null && Get(e,"state").ToString()==state;
    }
    string ActionAt(string id){return (string)Get(Item(id),"action");}
    void InspectData(){
        var all=(Array)Global(Book.GetType(),"sites");
        var names=new HashSet<string>();
        var assets=new HashSet<string>(atlas.GetType().Assembly.GetManifestResourceNames());
        var regions=(string[])Global(Book.GetType(),"regions");
        var keys=new HashSet<string>();
        var runes=new HashSet<int>();
        var places=(IDictionary)Global(atlas.GetType(),"places");
        int fire=0,station=0,spot=0,item=0;
        bool coords=true,unique=true,images=true,flagged=true;
        foreach(object site in all){
            string scene=(string)Get(site,"scene"),id=(string)Get(site,"key");
            var pos=(Vector2)Get(site,"at");
            string type=Get(site,"source").ToString();
            int rune=(int)Get(site,"rune");
            if(!keys.Add(id))unique=false;
            if(!places.Contains(scene)||!((Rect)Get(places[scene],"extent")).Contains(pos))coords=false;
            if(!assets.Contains("GuideMaps."+scene+".jpg"))images=false;
            names.Add(scene);
            if(rune>0&&!runes.Add(rune))unique=false;
            if(type=="Fire")fire++;
            else if(type=="Station")station++;
            else if(type=="Point")spot++;
            else if(type!="Trigger"){
                item++;
                if(id!=scene+"."+Get(site,"flag") || Item(id)==null)flagged=false;
            }
        }
        int n=0;
        foreach(string file in assets){
            if(!file.StartsWith("GuideMaps.",StringComparison.Ordinal))continue;
            string name=file.Substring(10,file.Length-14);
            int area=(int)Book.GetType().GetMethod("Region",stat).Invoke(null,new object[]{name});
            var sprite=Map("Tile",name) as Sprite;
            Check(area>=0 && area<11 && sprite!=null && sprite.texture.width>45 && sprite.texture.height>45,"decode and classify "+name);
            n++;
        }
        Check(n==80 && images && regions.Length==11,"80 embedded maps, 11 regions, every target mapped");
        Check(all.Length==215 && unique && coords,"215 unique targets with in-bounds coordinates");
        Check(item==88 && flagged && Sum("count")==88 && runes.Count==28 && runes.Contains(1) && runes.Contains(28),"88 acquisition records with 28 unique runes");
        Check(station==11 && fire==36 && spot==24,"36 save points, 11 bells, 24 landmarks");
        Check((int)Book.GetType().GetMethod("Region",stat).Invoke(null,new object[]{"Gallery"})<0,"gallery excluded");
        G(12);
    }
    void AssertKeys(){
        P.isDead=true; F6(); Check(!Open,"no guide after death");P.isDead=false;
        P.isStoryline=true;F6();Check(!Open,"no guide in scripted sequence");P.isStoryline=false;
        P.isH=true;F6();Check(!Open,"no guide in special scene");P.isH=false;
        P.isConsensual=true;F6();Check(!Open,"no guide in special interaction");P.isConsensual=false;
        UIManager.isPaused=true;F6();Check(!Open,"no guide in pause menu");UIManager.isPaused=false;
        UIManager.isUpgrade=true;F6();Check(!Open,"no guide in upgrade menu");UIManager.isUpgrade=false;
        UIManager.isMap=true;F6();Check(!Open,"no guide in original map");UIManager.isMap=false;
        Time.timeScale=0;F6();Check(!Open,"no guide under external pause");Time.timeScale=1;
        P.SaveDataNum=0;F6();Check(!Open,"reject missing slot");P.SaveDataNum=1;
        Key(false,false,true);F6();Check(Open&&!Guide&&!MapOpen,"F6 leaves F8 editor in place");Key(false,true);
    }
    int Hit(int x,int y){return (int)Map("Hit",new Vector2(x,y));}
    void Controls(){
        var labelRoot=(RectTransform)Get(Get(atlas,"book"),"letters");
        bool visible=false;
        foreach(var t in labelRoot.GetComponentsInChildren<UnityEngine.UI.Text>())if(t.text=="主线"&&t.color.a>.7f)visible=true;
        foreach(var t in labelRoot.GetComponentsInChildren<TMPro.TextMeshProUGUI>())if(t.text=="主线"&&t.color.a>.7f)visible=true;
        Check(visible,"main label has nonzero contrast on first selection");
        Check(Hit(120,153)==10 && Hit(350,159)==11 && Hit(590,148)==12,"select all three tabs by mouse");
        Check(Hit(1515,54)==1 && Hit(1177,859)==2 && Hit(1411,861)==1,"mouse close and map controls");
        Check((int)Map("GuideInput",2)==2 && (int)Map("GuideInput",1)==1,"close and map commands");
        G(11);int available=Entries.Count;
        Check(Find(Entries,"nina")!=null && Find(Entries,"lia")==null && Find(Entries,"goat")==null,"early quest filter");
        G(23);Check(Entries.Count>available && Find(Entries,"lia")!=null && Find(Entries,"knight")!=null,"all side stories include prerequisites");
        G(43);Check((int)Get(atlas,"first")==5 && (int)Get(atlas,"chosen")==5,"next quest page");
        G(42);Check((int)Get(atlas,"first")==0 && (int)Get(atlas,"chosen")==0,"prior quest page");
        G(23);G(12);
        Check((int)Get(atlas,"district")==1 && (int)Get(atlas,"first")==0 && (int)Get(atlas,"chosen")==0,"current region defaults to forest");
        Check(Hit(80,234)==20 && Hit(322,234)==21 && Hit(212,234)==22 && Hit(508,234)==31 && Hit(340,298)==100,"district and item click targets");
        G(20);G(20);Check((int)Get(atlas,"district")==10,"previous area wraps");
        G(21);Check((int)Get(atlas,"district")==0,"next area wraps");
        G(22);Check((int)Get(atlas,"district")==1,"return to local region");
        G(31);Check(Entries.Count==11,"uncollected filter");
        G(32);Check(Find(Entries,"c.First.0")!=null && Find(Entries,"r.Bridge")!=null && Find(Entries,"First.1")==null,"locations filter");
        G(33);Check(Entries.Count==11 && Find(Entries,"First.1")!=null && Find(Entries,"c.First.0")==null,"items filter");
        G(23);Check((int)Get(atlas,"areaMode")==0,"cyclic filter");
        G(101);Check((int)Get(atlas,"chosen")==1,"click another reward");
        G(41);G(40);Check((int)Get(atlas,"chosen")==1,"one-step selection");
        G(45);G(43);Check((int)Get(atlas,"chosen")==Entries.Count-1,"end page cannot overflow");
        G(44);G(40);Check((int)Get(atlas,"chosen")==0,"home cannot underflow");
        for(int i=0;i<11;i++){
            int d=(int)Get(atlas,"district");
            var count=(int[])Get(Book,"count");
            G(33);Check(Entries.Count==count[d] && Entries.Count>0,"item total for district "+d);
            G(32);Check(Entries.Count>0 && Get(atlas,"tileSprite")!=null,"site list for district "+d);
            G(21);
        }
        G(12);
        int[] w={1024,1280,1920,2560,1280},h={768,720,1080,1080,720};
        for(int i=0;i<w.Length;i++){
            Map("GuideSize",w[i],h[i]);Map("DrawGuide");
            var sheet=(RectTransform)Get(atlas,"guideSheet");
            var pin=(Vector2)Get(atlas,"previewPin");
            Check(((Rect)Get(atlas,"previewBox")).Contains(pin) && sheet.sizeDelta.x<=w[i]+1 && sheet.sizeDelta.y<=h[i]+1 && (float)Get(atlas,"marginX")>=0 && (float)Get(atlas,"marginY")>=0,"guide and preview in bounds "+w[i]+"x"+h[i]);
        }
    }
    object Fresh(string scene,string flags){
        object p=Activator.CreateInstance(Progress.GetType(),true);
        Set(p,"scene",scene);Set(p,"slot",1);
        foreach(string f in flags.Split(new char[]{' '},StringSplitOptions.RemoveEmptyEntries)){
            var a=f.Split('=');
            if(a.Length==1)((HashSet<string>)Get(p,"events")).Add(f);
            else if(a[0]=="rune" || a[0]=="station")((bool[])Get(p,a[0]))[int.Parse(a[1])]=true;
            else Set(p,a[0],int.Parse(a[1]));
        }
        return p;
    }
    bool Match(object e,string spec){
        if(spec.StartsWith("!"))return e==null;
        if(e==null)return false;
        var a=spec.Split('@');var status=a[0].Split(':');
        return (a.Length==1 || Target(e)==a[1]) && (status.Length==1 || Get(e,"state").ToString()==status[1]);
    }
    static int Shape(string s,int limit,MethodInfo lines){
        return ((IList)lines.Invoke(null,new object[]{s,limit})).Count;
    }
    bool Fits(object e,MethodInfo lines){
        return Shape((string)Get(e,"action"),29,lines)<=3 && Shape((string)Get(e,"note"),31,lines)<=2 &&
            ((string)Get(e,"title")).Length<=19;
    }
    void Scenarios(){
        var lines=atlas.GetType().GetMethod("Lines",stat);
        bool fits=true;
        int index=0;
        string[] cases={
            "Tutorial||intro@Tutorial.5|nina:Locked lily:Locked|",
            "Tutorial|Tutorial.5|room@roomExit||",
            "Room||room||",
            "First||woods@eastExit|nina:Ready@rescueNina knight:Locked lia:Locked donate:Locked lilyHome:Caution|c.First.0:Site",
            "Town||travel@r.Town|maid:Ready coach:Ready vow:Ready|Town_Room.6:Locked",
            "Town|Town.2 Town_Room2F.4 Town.1|travel|coach:Done vow:Done maid:Locked|Town_Room2F.4:Done",
            "Bridge||travel@r.Bridge||",
            "GreatBridge||bridge|donate:Locked lily:Locked|",
            "Sewer2|GreatBridge.0|sewer|victor:Ready donate:Locked !lilyHome|",
            "Capital||capital@vector|victor:Ready donate:Ready|",
            "Capital2|Capital.0|beforeLily:Caution@lilyCapital servant|lily:Caution|",
            "Capital2|Capital.0 Capital2.0|!beforeLily servant|lily:Caution@lilyChurch|",
            "Capital2|Capital2.2|egg@Pantheon.0|lily:Missed|UpTown2.4:Missed",
            "Church|Capital2.0 Church.0 Church.1 SkyLand.0||lily:Missed|",
            "Church|Capital2.0 Church.2 SkyLand.0||lily:Caution@UpTown2.4|",
            "UpTown2|UpTown2.3 PantheonInside.0|tower:Caution|lily:Ready blessing:Site|",
            "UpTown2|UpTown2.4 sky=1||lily:Done|UpTown2.4:Done",
            "Pantheon|Pantheon.0|eggMismatch:Unknown||",
            "Pantheon|Pantheon.0 egg=1|lowerKey blood hair sword nina !abyss !fire|life:Locked|Pantheon.3:Locked",
            "Pantheon|Pantheon.0 egg=1 souls=2 First.6 lower=1|lower badge fire hotel|life:Ready|Town_Room.6:Ready",
            "Sewer3|egg=1 First.6 Town_Room.6 badge=1 lower=1|lower seal|knight:Ready|Sewer3.1:Owned",
            "DownTown|egg=1 DownTown.0 badge=1 First.6|!lower !lowerKey fire seal hotel|knight:Ready@DownTownCamp.2 lia:Locked|",
            "Prison6|egg=1 Prison6.0|noFire:Unknown|lia:Ready|Prison6.0:Done",
            "First|egg=1 rune=25|vine@First.9||Prison6.0:Owned First.9:Site",
            "First|egg=1 First.9|forestGod@WormNest2.0||WormNest2.0:Ready",
            "WormNest2|egg=1 WormNest2.0|!forestGod|tree:Ready cat:Ready|WormNest2.0:Done ElfVillage2.0:Ready",
            "ElfVillage2|egg=1 WormNest2.0 ElfVillage2.0 ElfVillage2.6||!tree !cat|ElfVillage2.0:Done",
            "FishingINN|egg=1|hotel@FishingINN.0|ocean:Ready@princess1|",
            "FishingINN2|egg=1 hotel=1 FishingHamlet.0|hotelDoor@FishingINN2.0|ocean:Ready@princess2|",
            "FishingINN3|egg=1 FishingINN2.0|innFire@c.FishingINN3.0||FishingINN2.4:Locked",
            "FishingINN2|egg=1 FishingINN2.0 FishingINN3.0|innExit@FishingINN2.4||FishingINN2.4:Site",
            "FishingINN|egg=1 FishingINN2.4|beachExit@toBeach||",
            "Beach|egg=1|seaGod@SeaCave.0||",
            "Beach|egg=1 SeaCave.0|!seaGod|ocean:Ready@princess3|",
            "FishingHamlet|SeaCave.0 Beach.1||ocean:Caution@FishingHamlet.4|FishingHamlet.4:Locked",
            "FishingHamlet|SeaCave.0 Beach.1 FishingHamlet.3||ocean:Ready@FishingHamlet.4|FishingHamlet.4:Ready",
            "FishingHamlet|ocean=1||ocean:Done|FishingHamlet.4:Owned",
            "Church3|egg=1 blood=1|!blood hair sword||Church3.2:Owned",
            "Church|egg=1 hair=2 blood=1 sword=2|altar@Church.4 !blood !sword !hair||",
            "ChurchSecret|egg=1 blood=2 hair=2 sword=2|skyWay@secretCamp||",
            "SkyLand|egg=1 Church.4|skyGod:Caution@SkyLand.0||",
            "SkyLand|egg=1 Church.2 Church.4|skyGod:Ready@SkyLand.0|lily:Locked|",
            "Prison7|egg=1 badge=1|seal@Prison7.1||",
            "DemonRuin2|egg=1 Prison7.1|abyss@abyssLift|prince:Ready|DemonRuin2.6:Site",
            "Abyss|egg=1|abyss@Abyss.0|goat:Caution|",
            "DepthsCamp|DepthsCamp.1||goat:Locked|DepthsCamp.1:Done",
            "DepthsCamp|Abyss.0||goat:Caution@goat|DepthsCamp.1:Missed DepthsCamp.5:Locked",
            "DepthsCamp|Abyss.0 DepthsCamp.4||goat:Ready@DepthsCamp.5|DepthsCamp.5:Ready",
            "DepthsCamp|abyss=1||goat:Done|DepthsCamp.5:Owned",
            "First|First.6||nina:Ready@merchant|Town_Room.6:Ready",
            "Town_Room|First.6 Town_Room.1||nina:Caution@merchant|",
            "Town_Room|Town_Room.1 Town_Room.16 egg=1|lostBadge:Unknown|nina:Caution@merchant|Town_Room.6:Missed",
            "Town_Room|Town_Room.17||nina:Caution@ninaLast|",
            "UpTown2|UpTown2.5||nina:Ready@UpTown2.6|UpTown2.6:Ready",
            "UpTown2|UpTown2.5 UpTown2.6||nina:Done|UpTown2.6:Done",
            "Town_Room|Town_Room.11||mother:Locked|",
            "Town_Room|Town_Room.11 Pantheon.0 egg=1||mother:Caution@elder|",
            "Town_Room|Town_Room.14||mother:Ready@Town_Room.15|Town_Room.15:Ready",
            "First|chapel=1||mother:Ready@First.7|Town_Room.15:Owned",
            "Chapel2F|First.7||mother:Ready@Chapel2F.0|",
            "Chapel2F|Chapel2F.0||mother:Caution@mother|Chapel2F.0:Done",
            "Chapel2F|Chapel2F.1||mother:Done|",
            "Town|Town.1 ribbon=1||maid:Caution@maid|SecretTrail3.1:Owned",
            "ImpCave3|Town.12||maid:Caution@maidFight|",
            "ImpCave3|ImpCave3.0||maid:Caution@ImpCave3.1 !imp|",
            "ImpCave3|ImpCave3.1||maid:Missed|Town.13:Missed",
            "Town|ImpCave3.0 ImpCave3.1||maid:Ready@Town.13|Town.13:Ready",
            "Town|Town.13||maid:Done|",
            "Prison4|thief=1||knight:Ready@knight|",
            "Prison6|Prison4.5||knight:Caution@knightHelp|",
            "Prison6|Prison4.5 Prison6.1||knight:Locked|",
            "Prison7|Prison4.5 Prison6.0||knight:Ready@knightSeal|",
            "Prison7|Prison4.5 Prison6.0 Prison7.2||knight:Locked|",
            "Prison7|Prison4.5 Prison6.0 Prison7.2 badge=1||knight:Ready@knightSeal|",
            "Prison7|Prison4.5 Prison6.0 Prison7.3||knight:Done|",
            "Prison7|Prison4.5 Prison6.0 Prison7.2 Prison7.3||knight:Done|",
            "Abyss|Prison4.5 Prison6.0 Prison7.1 Prison7.2 Prison7.3 Abyss.0||knight:Done@Abyss.0|",
            "Abyss|Prison4.5 Prison6.0 Prison7.1 Abyss.0||knight:Missed|",
            "ImpCave2|ImpCave2.0||lia:Ready@rescueLia|",
            "Town_Room|ImpCave2.0 ImpCave2.1||lia:Ready@liaHome|",
            "Town_Room|ImpCave2.0 ImpCave2.1 Town_Room.12||lia:Locked@First.9|",
            "Town_Room|ImpCave2.0 ImpCave2.1 Town_Room.12 First.9||lia:Ready@liaHome|",
            "ElfVillage|Town_Room.13 First.9||lia:Caution@liaVillage|",
            "ElfVillage|Town_Room.13 WormNest2.0||lia:Ready@liaRoom|",
            "ElfRoom|ElfRoom.0 ElfRoom.1||lia:Done|",
            "Capital2|Capital2.2 sky=1 ocean=1 abyss=1||iris:Ready@iris|",
            "Church|Capital2.7||iris:Ready@Church.5|Church.5:Ready",
            "Church|Church.5||iris:Done|Church.5:Done",
            "Church5|Capital.0 Church5.3||victor:Ready@victor|Church5.5:Locked",
            "Church5|Capital.0 Church5.3 Church5.4||victor:Ready@Church5.5|Church5.5:Ready",
            "Church4|Church4.1 donation=300||donate:Ready@churchGift|",
            "Church4|Church4.0 Church4.3 donation=800||donate:Ready@churchGift|",
            "Church4|Church4.2||donate:Done|",
            "Church|egg=1 SeaCave.0 SkyLand.0 Abyss.0 WormNest2.0|souls:Unknown||",
            "Capital2|souls=4|hall:Caution@towerEntrance||",
            "PantheonInside|souls=4|priest:Caution@priest||",
            "PantheonInside|souls=4 PantheonInside.0|tower:Caution@toTop||",
            "PantheonTop|souls=4 PantheonInside.0|god:Caution@final||",
            "PantheonTop|souls=4 PantheonTop.0 sky=1 ocean=1|nurse:Caution !moon||",
            "PantheonTop|souls=4 PantheonTop.0 sky=1 ocean=1 abyss=1|moon:Ready !nurse||",
            "PantheonTop|PantheonTop.1|light:Caution@endLight dark:Caution@endDark||",
        };
        foreach(string spec in cases){
            var col=spec.Split('|');
            var p=Fresh(col[0],col[1]);
            object j=Simulate(p);
            bool pass=((IList)Get(j,"main")).Count>0;
            for(int n=2;n<5;n++){
                var page=n==4?null:(IList)Get(j,n==2?"main":"side");
                if(n<4){
                    var ids=new HashSet<string>();
                    foreach(object e in page){
                        if(!ids.Add((string)Get(e,"id")) || !Fits(e,lines)){Log("unexpected length or duplicate "+spec+" "+Get(e,"id"));fits=false;}
                    }
                }
                foreach(string term in col[n].Split(new char[]{' '},StringSplitOptions.RemoveEmptyEntries)){
                    string key=term.TrimStart('!').Split('@')[0].Split(':')[0];
                    var entry=n==4?Item(key):Find(page,key);
                    if(!Match(entry,term)){
                        Log("case: "+term+" got "+(entry==null?"absent":Get(entry,"state")+"@"+Target(entry)));
                        pass=false;
                    }
                }
            }
            Check(pass,"sequence "+(++index)+" "+col[0]+" "+col[1]);
        }
        foreach(IList region in (IEnumerable)Get(Book,"local"))foreach(object e in region)if(!Fits(e,lines)){Log("unexpected detail "+Get(e,"id"));fits=false;}
        Check(fits,"task titles, descriptions and notes fit page limits");
        Simulate(Fresh("Church3","Church3.1"));
        Check(At("Church3.2","Ready") && ActionAt("Church3.2").Contains("已经打开") && Sum("found")==0,"open chest is not a collected reward");
        Simulate(Fresh("Church3","Church3.1 Church3.2 blood=2"));
        Check(At("Church3.2","Done") && Sum("found")==1,"offered relic remains credited");
        Simulate(Fresh("First","rune=11"));
        Check(At("First.1","Owned") && Sum("found")==0,"edited rune does not complete the location");
        Simulate(Fresh("First","rune=11 First.1 station=7"));
        Check(At("First.1","Done") && Sum("found")==1 && At("r.ForestInside2","Open"),"real pickup and unlocked bell consume different flags");
        Simulate(Fresh("Church4","Church4.0 donation=350"));
        Check(((string)Get(Find((IList)Get(Book,"side"),"donate"),"action")).Contains("800"),"second donation threshold");
        Simulate(Fresh("Church","egg=1 blood=2 hair=2 sword=1"));
        string hint=(string)Get(Find((IList)Get(Book,"main"),"altar"),"action");
        Check(hint.Contains("圣剑")&&!hint.Contains("圣血")&&!hint.Contains("圣发"),"only unoffered relics in altar step");
        object fresh=Fresh("Tutorial","");Set(fresh,"saveScene","Tutorial");Set(fresh,"camp",2);Simulate(fresh);
        Check(At("c.Tutorial.2","Saved") && At("c.Tutorial.1","Site"),"two fires in one map keep distinct save ids");
        var done=Fresh("First","");
        foreach(object target in (Array)Global(Book.GetType(),"sites")){
            if((int)Get(target,"flag")>=0)((HashSet<string>)Get(done,"events")).Add((string)Get(target,"key"));
        }
        Simulate(done);G(12);G(31);
        Check(Sum("found")==88 && Entries.Count==0 && Map("Selection")==null,"all 88 collected, empty filter valid");
        for(int i=0;i<11;i++){G(21);Check(Entries.Count==0,"empty uncollected filter "+i);}
        Simulate(Fresh("Tutorial",""));G(11);Check(Entries.Count==0 && Map("Selection")==null,"no prologue side quests ready");
        G(23);Check(Entries.Count==2,"prologue prerequisites view");
        G(23);
        Simulate(Fresh("Capital2","First.6 First.9 Capital.0 Capital2.0 Capital2.2 Pantheon.0 WormNest2.0 SeaCave.0 FishingHamlet.4 First.1 Town_Room.1 Town_Room.6 Town_Room.11 Prison6.0 DownTown.0 GreatBridge.0 egg=1 badge=1 lower=1 money=452 souls=2 ocean=1"));
        G(10);Capture(48);G(11);Capture(49);G(12);Capture(50);
        Simulate(Fresh("Capital2","Capital.0 GreatBridge.0 Town.0 Town_Room.10 Town_Room.11"));
        G(11);Capture(51);
    }
    void FilesAndMemory(){
        string alt=Path.Combine(root,"Save02");
        Directory.CreateDirectory(alt);
        File.WriteAllText(Path.Combine(alt,"Church3OnecEventData"),"PickUp\n0\n1\n1\n");
        File.WriteAllText(Path.Combine(slot,"Church3OnecEventData"),"PickUp\n0\n1\n0\n");
        File.WriteAllText(Path.Combine(slot,"TutotialOnecEventData"),"PickUp\n1\n0\n0\n0\n0\n1\n");
        File.WriteAllText(Path.Combine(slot,"FishingINNOnecEventData"),"bad header\n0\n");
        string before=ReadState();F6();
        Check(At("Church3.2","Ready") && ActionAt("Church3.2").Contains("已经打开"),"read only active slot");
        Check(At("Tutorial.0","Done") && At("Tutorial.5","Done"),"original Tutotial event spelling");
        Check(At("FishingINN.0","Unknown"),"corrupt header reported, not rewritten");
        Key(false,true);Check(before==ReadState(),"guide does not change valid, invalid or other slot files");
        P.SaveDataNum=2;
        F6();Check(At("Church3.2","Done") && !At("Tutorial.0","Done") && (int)Get(Progress,"slot")==2,"second slot read independently");
        Key(false,true);P.SaveDataNum=1;
        File.WriteAllText(Path.Combine(slot,"FishingINNOnecEventData"),"PickUp\n0\n");
        var pick=Array.Find(FindObjectsOfType<PickUp>(),t=>t.IsRuin && t.ruinNum==11);
        if(pick==null){Check(false,"expected live pickup");return;}
        var list=pick.Manager.GetComponent<PickUpManager>().picks;
        var flag=list[pick.num];int old=flag.PickUp;
        before=ReadState();
        try{
            flag.PickUp=1;F6();
            Check(At("First.1","Done") && At("FishingINN.0","Ready"),"unflushed scene progress and repaired file reflected on reopen");
            Key(false,true);
        }finally{flag.PickUp=old;}
        F6();Check(At("First.1","Here") && ReadState()==before,"memory flags refresh and never write back");Key(false,true);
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

        F6();Check(!Open,"title ignores F6");
        SceneManager.LoadScene("First");
        yield return null;yield return null;yield return new WaitForSecondsRealtime(1.3f);
        P who=FindObjectOfType<P>();
        Check(who!=null && SceneManager.GetActiveScene().name=="First","loaded First");
        P.isStoryline=P.isDead=P.isH=P.isConsensual=false;
        UIManager.isPaused=UIManager.isUpgrade=UIManager.isMap=false;
        Time.timeScale=1;CreatePlayer.sceneName="First";CreatePlayer.CampFire=0;
        AssertKeys();
        Vector3 start=who.transform.position;
        float hp=P.hp;
        Time.timeScale=.75f;
        var before=ReadState();
        F6();atlas=Get(panel,"atlas");
        Check(Guide && Open && !MapOpen && Time.timeScale==0 && Panel.BlockGameInput(),"F6 guide pauses gameplay");
        if(!Guide){Log("FATAL start "+Stat());Application.Quit(1);yield break;}
        yield return null;yield return null;
        Capture(40);
        Check((int)Get(atlas,"chapter")==0 && (string)Get(Map("Selection"),"id")=="woods","default to main objective");
        Controls();
        G(11);Capture(41);G(12);Capture(42);
        Check(At("c.First.0","Saved") && At("First.1","Here") && At("r.Bridge","Open"),"current fire, visible pickup and starting bell");
        Key(true);Check(MapOpen&&!Guide&&Get(atlas,"objective")!=null && Target(Get(atlas,"objective"))=="First.1","F7 from local journal entry");Capture(43);
        F6();Check(Guide&&!MapOpen && (int)Get(atlas,"chapter")==2 && Target(Map("Selection"))=="First.1","F6 returns to same journal entry");
        G(32);
        for(int i=0;i<Entries.Count;i++) if(Get(Entries[i],"state").ToString()=="Saved"){Map("Choose",i);break;}
        Map("DrawGuide");Capture(46);
        Key(true);Capture(44);
        Check(Mark("Camp","当前复活点")!=null && Get(atlas,"objective")!=null && Target(Get(atlas,"objective"))=="c.First.0","F7 saved fire and focus ring");
        F6();G(21);G(21);Capture(45);G(33);Capture(47);
        string wanted=Target(Map("Selection"));
        Key(true);Check(MapOpen && Get(atlas,"objective")==null && Mark("Camp","当前复活点")!=null,"remote location never projected onto current F7");
        F6();Check((int)Get(atlas,"district")==3 && (int)Get(atlas,"areaMode")==3 && Target(Map("Selection"))==wanted,"restore remote selection and filter");
        F6();Check(!Open&&!Guide && Time.timeScale==.75f && Get(atlas,"tileSprite")==null,"exact speed and texture restored on F6");
        Key(true);F6();Check(Guide && !MapOpen && (int)Get(atlas,"chapter")==0 && Get(atlas,"terrain")==null,"F6 also opens from independent map");
        Key(false,true);Check(!Open,"Esc exits guide");
        F6();Key(false,false,true);Check(!Open,"F8 does not stack editor over guide");
        F6();P.isDead=true;Key(false);P.isDead=false;Check(!Open,"close guide on player death");
        F6();P.isStoryline=true;Key(false);P.isStoryline=false;Check(!Open,"close guide before storyline");
        Check(ReadState()==before && P.hp==hp && start==who.transform.position && P.SaveDataNum==1,"unchanged save files, health, position and slot");
        F6();InspectData();Scenarios();Key(false,true);
        Check(!Open&&!Guide && ReadState()==before,"synthetic cases isolated from player save");
        FilesAndMemory();
        for(int i=0;i<5;i++){
            F6();G(12);G(21);Key(false,true);
            Check(!Open&&!Guide&&Get(atlas,"journal")==null&&Get(atlas,"tileSprite")==null && Time.timeScale==.75f,"repeat close and release "+i);
        }
        Time.timeScale=1;
        yield return null;yield return null;
        Check(!Panel.BlockGameInput(),"input resumes after close frame");
        // Tower has no conventional door or pickup. Verify it separately from MapProbe's 79 exploration scenes.
        SceneManager.LoadScene("PantheonTop");
        yield return null; yield return null;yield return new WaitForSecondsRealtime(1.1f);
        P.isDead=P.isStoryline=P.isH=P.isConsensual=false;
        UIManager.isMap=UIManager.isPaused=UIManager.isUpgrade=false;
        Time.timeScale=1;
        F6();Check(Guide && (int)Get(Book,"region")==10,"tower guide opens outside scripted sequences");
        if(Guide){
            G(12);Check(Get(atlas,"tileSprite")!=null && Item("PantheonTop.0")!=null,"tower location and map");
            Key(false,true);
        }
        Log("COMPLETE "+good+" passed "+bad+" failed");
        Application.Quit(bad==0?0:1);
    }
}