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
        active.until=Time.realtimeSinceStartup+480;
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
    void Capture(string i,int w=1920,int h=1080){
        Canvas c=(Canvas)Get(panel,"canvas");
        if(c==null) { Check(false,"no UI canvas"); return; }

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
            File.WriteAllBytes(Path.Combine(dir,"Ink-"+i+".png"),bytes);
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

    // Hold for a real Update/LateUpdate pair, then leave a release frame.
    static int keyFrame=-1;
    static KeyCode key,hold;
    static bool ctrl,shift,click;
    static string typed;
    static Vector3 mouse=new Vector3(-20,-20,0);
    public static bool Press(KeyCode k){return Time.frameCount==keyFrame && key==k;}
    public static bool Held(KeyCode k){
        return k==hold || Press(k) || (Time.frameCount==keyFrame && ((ctrl && k==KeyCode.LeftControl)||(shift && k==KeyCode.LeftShift)));
    }
    public static string Typed(){return Time.frameCount==keyFrame?typed:"";}
    public static Vector3 Mouse(){return mouse;}
    public static bool Click(int b){return b==0 && click && Time.frameCount==keyFrame;}
    IEnumerator Send(KeyCode k=KeyCode.None,string chars="",bool control=false,bool modifier=false,bool tap=false){
        keyFrame=Time.frameCount+1;key=k;ctrl=control;shift=modifier;typed=chars;click=tap;
        yield return null;yield return null;
        keyFrame=-1;click=ctrl=shift=false;typed="";
    }
    IEnumerator ClickMenu(float x,float y){
        float s=(float)Get(panel,"scale");
        mouse=new Vector3((float)Get(panel,"left")+x*s,Screen.height-(float)Get(panel,"top")-y*s,0);
        yield return Send(KeyCode.None,"",false,false,true);
    }
    IEnumerator ClickGuide(float x,float y){
        float s=(float)Get(atlas,"scale");
        mouse=new Vector3((float)Get(atlas,"marginX")+x*s,Screen.height-(float)Get(atlas,"marginY")-y*s,0);
        yield return Send(KeyCode.None,"",false,false,true);
    }
    void Photo(string name,int w=1920,int h=1080){
        if(Guide){Map("GuideSize",w,h);Map("DrawGuide");}
        else{Call("FitEditor",w,h);Call("Paint",new Vector2(-400,-400),false);}
        Capture("Key16-"+name,w,h);
    }
    int Index {get{return (int)Get(panel,"navIndex");}}
    int Side {get{return (int)Get(panel,"navSide");}}
    int Focus {get{return (int)Get(panel,"focus");}}
    int Page {get{return (int)Get(panel,"page");}}
    int Mode {get{return (int)Get(atlas,"areaMode");}}
    bool Dirty {get{return (bool)Call("Dirty");}}
    IList Stops {get{return (IList)Get(panel,"stops");}}
    IList Rows {get{return (IList)Get(panel,"rows");}}
    string Value(int i){return (string)Get(Rows[i],"text");}
    int Field {get{return Index<0?-1:(int)Get(Stops[Index],"field");}}
    int Lock {get{return (int)Get(panel,"options")&1;}}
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

    bool Can(string id){var e=Item(id);return e!=null && (bool)Map("CanCollect",e);}
    void PricesAndStates(){
        object snapshot=Book;
        try{
            Simulate(Fresh("First","First.6"));
            int shops=0;
            foreach(IList group in (IEnumerable)Get(Book,"local"))foreach(object e in group){
                object t=Get(e,"target");if(Get(t,"source").ToString()!="Shop")continue;
                if(Get(e,"state").ToString()!="Ready")continue;
                shops++;
                string id=Target(e);
                int price=(int)Get(t,"value");Set(Progress,"money",price-1);
                Check(!Can(id),id+" short one coin");
                Set(Progress,"money",price);
                Check(Can(id),id+" affordable at exact price");
                Set(Progress,"money",price+1);
                Check(Can(id),id+" more than enough");
            }
            Check(shops>0,"priced items tested");
            Simulate(Fresh("First","money=999999"));
            Check(!Can("Town_Room.6") && !Can("ElfVillage2.0"),"money cannot unlock closed shops");
            Check(!Can("c.First.0") && !Can("r.Bridge"),"non-item camp and coach never collectable");
            Check(!Can("First.7") && Can("First.1"),"known requirements distinguish locked and ready");
            Simulate(Fresh("First","rune=11"));
            Check(!Can("First.1"),"already owned, even without pickup flag");
            Simulate(Fresh("First","First.1"));
            Check(!Can("First.1"),"event done even if removed from inventory");
            object uncertain=Fresh("First","");
            ((HashSet<string>)Get(uncertain,"unread")).Add("First");Simulate(uncertain);
            Check(!Can("First.1"),"unread record excluded");
            Simulate(Fresh("Town_Room","Town_Room.1 Town_Room.16 egg=1 money=999999"));
            Check(!Can("Town_Room.6"),"closed Nina shop excluded");
            Simulate(Fresh("ElfVillage2","WormNest2.0 money=999999"));
            Check(Can("ElfVillage2.0"),"eligible village shop included");
        }finally{Set(atlas,"journal",snapshot);}
    }
    void ArrowPaths(string name){
        int side=Side,start=Index;
        var reach=new List<int>();reach.Add(start);
        for(int k=0;k<reach.Count;k++){
            foreach(int dir in new int[]{-1,1,-2,2}){
                Set(panel,"navIndex",reach[k]);Call("MoveControl",dir);
                if(Index>=0 && !reach.Contains(Index))reach.Add(Index);
            }
        }
        string missing="";
        for(int j=0;j<Stops.Count;j++)if(!reach.Contains(j))missing+=" "+j;
        Check(missing=="",name+" arrow paths "+reach.Count+"/"+Stops.Count+" missing"+missing);
        Set(panel,"navIndex",start);Set(panel,"navSide",side);
    }
    IEnumerator AllStops(string name,int min){
        int n=Stops.Count;
        Check(Index>=0 && n>=min,name+" reachable controls "+n);
        if(Index<0 || n==0)yield break;
        ArrowPaths(name);
        int initial=Index;
        string state=ReadState();
        for(int i=0;i<n;i++){
            Rect r=(Rect)Get(Stops[Index],"area");
            Check(Index==(initial+i)%n && r.xMin>=290 && r.yMin>=128 && r.xMax<=1560 && r.yMax<=798,
                name+" tab on "+Index+" rect="+r);
            yield return Send(KeyCode.Tab);
        }
        Check(Index==initial && ReadState()==state && Focus<0,name+" Tab wraps with no writes");
        yield return Send(KeyCode.Tab,"",false,true);
        Check(Index==(initial+n-1)%n,name+" reverse Tab");
        yield return Send(KeyCode.Tab);
    }
    IEnumerator FindIndex(int at){
        int n=Stops.Count;
        for(int i=0;i<n && Index!=at;i++)yield return Send(KeyCode.Tab);
        Check(Index==at,"reach stop "+at);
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


        yield return Send(KeyCode.F6);Check(!Open,"title ignores F6");
        yield return Send(KeyCode.F8);
        Check(Open && Page==5 && Side==5 && Index==-1,"title F8 sidebar");
        yield return Send(KeyCode.Z,"z");Check(Index==0,"Z enters title options");
        int oldFlag=Lock;yield return Send(KeyCode.Return,"\r");
        Check(Lock!=oldFlag && Index==0 && Open,"Enter toggles title lock once");
        yield return Send(KeyCode.Z,"z");Check(Lock==oldFlag,"Z restores title lock");
        yield return Send(KeyCode.X);Check(Open && Index<0,"X to sidebar at title");
        yield return Send(KeyCode.E);Check(Page==0 && Index<0,"Q/E cycles from title");
        yield return Send(KeyCode.Return);Check(Index==-1 && Stops.Count==0,"unavailable tab cannot activate");
        yield return Send(KeyCode.F8);Check(!Open,"F8 closes");
        SceneManager.LoadScene("First");
        yield return null;yield return null;yield return new WaitForSecondsRealtime(1.3f);
        P who=FindObjectOfType<P>();
        Check(who!=null && SceneManager.GetActiveScene().name=="First","loaded First");
        P.isStoryline=P.isDead=P.isH=P.isConsensual=false;
        UIManager.isPaused=UIManager.isUpgrade=UIManager.isMap=false;
        Time.timeScale=1;CreatePlayer.sceneName="First";CreatePlayer.CampFire=0;

        float wait=Time.realtimeSinceStartup+90f;
        while((bool)Get(panel,"cachingSummons") && Time.realtimeSinceStartup<wait)yield return null;
        Check(!(bool)Get(panel,"cachingSummons"),"ready after summon asset load");
        var before=ReadState();var start=who.transform.position;
        yield return Send(KeyCode.F6);
        atlas=Get(panel,"atlas");
        Check(Guide && Time.timeScale==0 && (int)Get(atlas,"chapter")==0,"F6 opens journal");
        yield return Send(KeyCode.Alpha3);
        Check((int)Get(atlas,"chapter")==2 && Mode==0,"3 goes to collections");
        PricesAndStates();
        Photo("District");
        if(Entries.Count<=5)yield return Send(KeyCode.E);
        Check(Entries.Count>5,"collection has several pages");
        yield return Send(KeyCode.PageDown);
        Check((int)Get(atlas,"first")==5 && Mode==0,"PageDown pages without filtering");
        yield return Send(KeyCode.LeftArrow,"",false,true);
        Check((int)Get(atlas,"first")==0 && Mode==0,"Shift+left pages back");
        yield return Send(KeyCode.RightArrow);Check(Mode==1,"right to uncollected");
        yield return Send(KeyCode.D);Check(Mode==4,"D to available");
        int count=0;
        for(int i=0;i<11;i++){
            foreach(object entry in Entries){
                string state=Get(entry,"state").ToString();
                var target=Get(entry,"target");
                bool allowed=state=="Here"||state=="Ready";
                if(Get(target,"source").ToString()=="Shop" && (int)Get(Progress,"money")<(int)Get(target,"value"))allowed=false;
                Check(allowed,"available item "+Target(entry)+" state="+state);
                count++;
            }
            if(i==0)Photo("F6");
            yield return Send(KeyCode.E);
            Check(Mode==4,"region change keeps filter "+i);
        }
        Check(count>0,"can collect has actual results");
        yield return Send(KeyCode.Q);Check((int)Get(atlas,"district")!=(int)Get(Book,"region"),"Q changes region");
        yield return Send(KeyCode.R);Check((int)Get(atlas,"district")==(int)Get(Book,"region") && Mode==4,"R returns to local region");
        yield return Send(KeyCode.F,"f");Check(Mode==2,"F to locations");
        yield return Send(KeyCode.F,"F",false,true);Check(Mode==4,"Shift+F goes backward");
        yield return Send(KeyCode.A);Check(Mode==1,"A goes to uncollected");
        yield return Send(KeyCode.LeftArrow);Check(Mode==0,"left to all");
        yield return Send(KeyCode.LeftArrow);Check(Mode==3,"left wraps to items");
        yield return Send(KeyCode.RightArrow);Check(Mode==0,"right wraps to all");
        yield return ClickGuide(550,240);Check(Mode==4,"mouse selects available");
        yield return Send(KeyCode.LeftArrow);Check(Mode==1 && (bool)Get(atlas,"guideKeyboard"),"mouse to keyboard");
        yield return Send(KeyCode.Tab,"",false,true);Check((int)Get(atlas,"chapter")==1,"Shift+Tab previous chapter");
        yield return Send(KeyCode.Tab);Check((int)Get(atlas,"chapter")==2 && Mode==0,"Tab to collections");
        yield return Send(KeyCode.RightArrow);
        yield return Send(KeyCode.DownArrow);int chosen=(int)Get(atlas,"chosen");
        yield return Send(KeyCode.Z,"z");Check(MapOpen && !Guide,"Z opens F7");
        yield return Send(KeyCode.F6);Check(Guide && Mode==1 && (int)Get(atlas,"chosen")==chosen,"F7 to F6 restores selection/filter");
        yield return Send(KeyCode.X);Check(!Open && Time.timeScale>0,"X closes guide");
        Check(before==ReadState(),"journal and map are read only");

        yield return Send(KeyCode.F8);
        Check(Open && Page==0 && Index==-1 && Side==0 && Focus<0 && Stops.Count==15,"F8 sidebar and stats");
        Photo("Panel");
        yield return Send(KeyCode.DownArrow);Check(Page==1 && Index<0,"sidebar down");
        yield return Send(KeyCode.W);Check(Page==0 && Index<0,"sidebar W");
        yield return Send(KeyCode.Return,"\r");Check(Field==0 && Focus<0,"Enter enters controls without editing");
        yield return AllStops("stats",15);
        yield return Send(KeyCode.RightArrow);Check(Field==6 && Focus<0,"right to money");
        float startMoney=P.money;string money=Value(6);
        yield return Send(KeyCode.Z,"z");Check(Focus==6 && Value(6)==money,"Z edits money");
        yield return Send(KeyCode.None,"1200");Check(Value(6)=="1200" && P.money==startMoney,"type as draft");
        yield return Send(KeyCode.UpArrow);Check(Value(6)=="2200","up adds one step");
        yield return Send(KeyCode.A);Check(Value(6)=="1200","A subtracts one step");
        yield return Send(KeyCode.X,"x");Check(Focus<0 && !Dirty && Value(6)==money && P.money==startMoney,"X cancels field");
        yield return Send(KeyCode.KeypadEnter,"\r");Check(Focus==6,"keypad Enter edits");
        yield return Send(KeyCode.Delete);Check(Value(6)=="","delete clears");
        yield return Send(KeyCode.None,"99999999");yield return Send(KeyCode.Return,"\r");
        Check(Focus==6 && (bool)Get(panel,"warning") && P.money==startMoney,"invalid draft is not applied");
        yield return Send(KeyCode.Escape);Check(Open && Focus<0 && !Dirty,"Esc cancels only this edit");
        yield return Send(KeyCode.None,"3419");Check(Focus==6 && Value(6)=="3419","direct digits start input");
        yield return Send(KeyCode.Backspace,"\b");Check(Value(6)=="341","backspace");
        yield return Send(KeyCode.A,"",true);yield return Send(KeyCode.None,"123456");
        Check(Focus==6 && Value(6)=="123456","Ctrl+A replace");
        Photo("Input");Photo("Input720",1280,720);
        yield return Send(KeyCode.Z,"z");Check(Focus<0 && Dirty && P.money==startMoney,"Z confirms draft only");
        yield return Send(KeyCode.Q);Check(Page==0 && Dirty && Field==6,"dirty switch blocked");
        yield return Send(KeyCode.X);yield return Send(KeyCode.X);
        Check(Open && Dirty && Index==-1,"X does not discard a pending page");
        yield return Send(KeyCode.Z);yield return Send(KeyCode.RightArrow);
        yield return Send(KeyCode.F7);Check(Open && !MapOpen && Page==0 && Dirty,"dirty map blocked");
        yield return Send(KeyCode.Return);yield return Send(KeyCode.None,"10");
        yield return Send(KeyCode.Escape);Check(Value(6)=="123456" && Focus<0,"cancel restores earlier draft");
        yield return Send(KeyCode.Return,"\r");yield return Send(KeyCode.Tab);
        Check(Focus==7,"Tab next field");yield return Send(KeyCode.Tab,"",false,true);
        Check(Focus==6,"Shift+Tab previous field");yield return Send(KeyCode.KeypadEnter,"\r");
        Check(Focus<0 && Dirty && P.money==startMoney,"keypad confirms draft");
        yield return Send(KeyCode.Return,"\r",true);
        Check(P.money==123456 && !Dirty && Focus<0,"Ctrl+Enter applies and backs up "+Stat());
        if(File.Exists(Path.Combine(slot,"StatsData")))Check(File.ReadAllLines(Path.Combine(slot,"StatsData"))[1].Split(',')[6]=="123456","applied money in isolated file");
        yield return Send(KeyCode.None,"12");yield return Send(KeyCode.Z,"z");
        yield return FindIndex(13);yield return Send(KeyCode.Return);
        Check(P.money==123456 && !Dirty && Value(6)=="123456","keyboard revert button");
        yield return FindIndex(6);yield return Send(KeyCode.None,"7250");yield return Send(KeyCode.Return);
        yield return FindIndex(14);yield return Send(KeyCode.Z,"z");
        Check(P.money==7250 && !Dirty,"keyboard apply button "+Stat());
        yield return Send(KeyCode.E);Check(Page==1 && Index>=0,"E to plot items");
        yield return AllStops("inventory",16);
        yield return Send(KeyCode.E);Check(Page==2 && Index>=0,"E to statuses");
        yield return AllStops("status",10);
        yield return Send(KeyCode.E);Check(Page==3 && Field==0,"E to weapon");
        yield return AllStops("weapon",10);
        yield return Send(KeyCode.UpArrow);Check(Index==0,"up to weapon effects");
        yield return Send(KeyCode.Z);Check((bool)Get(panel,"effects") && Field==0,"Z opens weapon effects");
        yield return AllStops("effects",8);
        yield return Send(KeyCode.X);Check(!(bool)Get(panel,"effects") && Page==3,"X from effects");
        yield return Send(KeyCode.E);Check(Page==4 && Index==0,"E to runes");
        yield return AllStops("runes",30);
        yield return Send(KeyCode.RightArrow);yield return Send(KeyCode.DownArrow);
        Check(Index==5,"rune grid");
        Photo("Runes");
        int oldRank=((int[])Call("RuneLevels"))[5];
        yield return Send(KeyCode.KeypadEnter);
        Check(((int[])Call("RuneLevels"))[5]==oldRank+1 && Index==5,"Keypad Enter grants exactly one rune rank");
        yield return Send(KeyCode.E);
        Check(Page==5 && Index==0,"E to allies");
        yield return AllStops("allies",15);
        int original=Lock;
        yield return Send(KeyCode.Z,"z");Check(Lock!=original && Index==0,"Z toggles once");
        Photo("Ally");
        yield return Send(KeyCode.Return,"\r");Check(Lock==original && Index==0,"Enter toggles back");
        yield return Send(KeyCode.D);Check(Index==1,"D next option");
        yield return Send(KeyCode.S);Check(Index>=5 && Index<=7,"S to residents");
        yield return FindIndex(11);yield return Send(KeyCode.Return);
        Check((bool)Get(panel,"housePage"),"Enter opens house");
        yield return AllStops("house",10);
        yield return FindIndex(4);yield return Send(KeyCode.RightArrow);Check(Index==5,"house next in grid");
        yield return FindIndex(1);yield return Send(KeyCode.Z);
        Check((bool)Get(panel,"guestStyleTab"),"house to guest styles");
        yield return Send(KeyCode.X);
        Check((bool)Get(panel,"housePage") && Index==1,"back to house from guest styles");
        yield return Send(KeyCode.X);Check(!(bool)Get(panel,"housePage") && Index==11,"back to house launcher");
        yield return Send(KeyCode.RightArrow);Check(Index==12,"right to styles");
        yield return Send(KeyCode.Z);Check((bool)Get(panel,"stylesPage") && !(bool)Get(panel,"guestStyleTab"),"Z opens styles");
        yield return AllStops("residents",8);
        yield return FindIndex(2);yield return Send(KeyCode.Return);
        Check((bool)Get(panel,"guestStyleTab"),"Enter switches guest styles");
        yield return AllStops("guests",8);
        yield return FindIndex(6);Photo("Guests");
        yield return FindIndex(4);yield return Send(KeyCode.Z);Check((bool)Get(panel,"housePage"),"guest styles to house");
        yield return Send(KeyCode.X);Check((bool)Get(panel,"guestStyleTab") && Index==4,"back from house to guest style launcher");
        yield return Send(KeyCode.X);Check(!(bool)Get(panel,"guestStyleTab") && (bool)Get(panel,"stylesPage"),"X returns to resident styles");
        yield return Send(KeyCode.X);Check(!(bool)Get(panel,"stylesPage") && Index==12,"X returns to style launcher");
        yield return Send(KeyCode.X);Check(Index==-1 && Side==5 && Open,"X to sidebar");
        yield return Send(KeyCode.DownArrow);Check(Side==6,"down selects map");
        yield return Send(KeyCode.Return);Check(MapOpen,"Enter opens sidebar map");
        yield return Send(KeyCode.Escape);Check(!Open,"Esc closes map");
        yield return Send(KeyCode.F8);yield return Send(KeyCode.Q);
        yield return Send(KeyCode.RightArrow);Check(Page==4 && Index==0,"start repeat at top of rune grid");
        hold=KeyCode.DownArrow;yield return Send(KeyCode.DownArrow);
        Check(Index==4,"one step before repeat delay");
        yield return new WaitForSecondsRealtime(.52f);
        hold=KeyCode.None;
        Check(Index>=8 && Time.timeScale==0,"hold repeats with pause at "+Index);
        int last=Index;yield return new WaitForSecondsRealtime(.22f);
        Check(Index==last,"arrow release stops repeat");
        yield return ClickMenu(115,212);Check(Page==0,"mouse sidebar");
        yield return ClickMenu(1412,316);Check(Focus==6 && Field==6,"mouse focuses money");
        yield return Send(KeyCode.None,"15");yield return ClickMenu(1452,867);
        Check(Open && Focus<0 && Value(6)=="7250","mouse cancels field like Esc");
        yield return ClickMenu(1412,316);
        yield return Send(KeyCode.None,"2048");yield return Send(KeyCode.Return);
        Check(Dirty && Focus==-1 && Value(6)=="2048" && P.money==7250,"mouse to keyboard edit");
        yield return ClickMenu(1171,744);Check(!Dirty && Value(6)=="7250","mouse restores draft");
        yield return Send(KeyCode.Q);Check(Page==5,"keyboard after mouse");
        int opts=Lock;
        yield return ClickMenu(460,254);
        Check(opts!=Lock,"toggle by mouse");
        mouse=new Vector3(0,0,0);yield return null;yield return null;
        Check(Index==-1,"hovering blank space disarms the last button");
        yield return Send(KeyCode.Z);Check(Index==0 && opts!=Lock,"no hidden toggle on first Z");
        yield return Send(KeyCode.Z);Check(opts==Lock,"Z toggle after visible focus");
        yield return Send(KeyCode.X);
        if(Open && Index==-1 && Side==5){yield return Send(KeyCode.DownArrow);yield return Send(KeyCode.DownArrow);
            Check(Side==7,"select close");yield return Send(KeyCode.Z);}
        Check(!Open && Time.timeScale>0,"close restores game");
        Log("COMPLETE "+good+" passed "+bad+" failed");
        Application.Quit(bad==0?0:1);
    }
}