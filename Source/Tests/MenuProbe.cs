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
    Vector2 V(string name){return (Vector2)Get(atlas,name);}
    float F(string name){return (float)Get(atlas,name);}
    void Drive(Vector2 mouse,Vector2 axes,float step=.1f){
        Map("DriveQuill",mouse,axes,step,0f,false,false,false,false);
    }
    Vector2 Mouse(Vector2 pos){
        float scale=F("scale");
        return new Vector2(pos.x*scale,(int)Get(atlas,"ph")-pos.y*scale);
    }
    void Point(Vector2 pos){
        var target=Mouse(pos);
        Set(atlas,"lastMouse",target+new Vector2(-3,0));
        Drive(target,Vector2.zero);
    }
    int Art(string rootName,string name){
        var tf=(Transform)Get(atlas,rootName);
        int count=0;
        foreach(var img in tf.GetComponentsInChildren<UnityEngine.UI.Image>())if(img.sprite!=null && img.sprite.name==name)count++;
        return count;
    }
    void AtResolution(int w,int h){
        Map("Resize",w,h); Map("Draw");
        Vector2 start=new Vector2(438,389);
        bool same=true,stable=true;
        float pxPerSecond=0;
        foreach(var original in Resources.FindObjectsOfTypeAll<ImageButtonOverlap>()){
            if(!original.targetImage || !original.gameObject.scene.IsValid())continue;
            var t=original.targetImage.rectTransform;
            // The native controller adds moveSpeed * deltaTime to each local axis.
            // Measure the corresponding root displacement using two points instead of our overlay math.
            var canvas=t.GetComponentsInParent<Canvas>(true)[0].rootCanvas;
            var a=canvas.transform.InverseTransformPoint(t.position);
            var b=canvas.transform.InverseTransformPoint(t.position+t.parent.TransformVector(Vector3.right*original.moveSpeed));
            pxPerSecond=(b-a).magnitude*h/900;
            break;
        }
        foreach(int x in new[]{-1,0,1})foreach(int y in new[]{-1,0,1}){
            if(x==0&&y==0)continue;
            Point(start);
            var delta=new Vector2(x,y);
            for(int n=0;n<5;n++)Drive(Mouse(start),delta,.025f);
            Vector2 stop=V("nib");
            if(Vector2.Distance((stop-start)*F("scale"),delta*(pxPerSecond*.125f))>.06f)same=false;
            Drive(Mouse(start),Vector2.zero,.1f);
            if(V("nib")!=stop)stable=false;
            Drive(Mouse(start)+new Vector2(44,26),Vector2.zero,.1f);
            if(Vector2.Distance(Mouse(V("nib")),Mouse(start)+new Vector2(44,26))>.1f)stable=false;
        }
        Log("NATIVE "+w+"x"+h+" axisPxPerSec="+pxPerSecond+" factor="+F("quillFactor")+" offset="+V("penOffset")+" pen="+V("penSize"));
        Check(same&&pxPerSecond>0,w+"x"+h+" 8 axes match native travel map");
        Check(stable,w+"x"+h+" release holds position and mouse resumes freely");
        Point(new Vector2(-1,-1));Check(V("nib")==Vector2.zero,w+" top left");
        Point(new Vector2(w,h)*20);var end=V("nib");
        Check(Mathf.Abs(end.x-F("virtualWidth"))<.03f && Mathf.Abs(end.y-F("viewHeight"))<.03f,w+" bottom right");
        Point(new Vector2(53,66));
        Check(((IList)Get(atlas,"labels")).Count==0,w+" empty space has no labels");
        var image=(UnityEngine.UI.Image)Get(atlas,"quill");
        Check(image.sprite && image.sprite.name=="feather" && image.enabled && image.transform.GetSiblingIndex()==image.transform.parent.childCount-1,w+" travel quill on top");
        Check(Art("root","Vermilion X")==2,w+" painted red X on F7 terrain and legend");
        foreach(object pin in Marks){
            var pos=(Vector2)Get(pin,"pos");
            Point(pos);
            Check(pin==Get(atlas,"hovered") && ((IList)Get(atlas,"labels")).Count==1 && ((Rect)Get(pin,"tag")).width>0,w+" hover "+Get(pin,"label"));
            Point(new Vector2(53,66));
            Check(Get(atlas,"hovered")==null && ((Rect)Get(pin,"tag")).width==0,w+" leave "+Get(pin,"type"));
        }
        var near=Mark("Rare");
        var goal=(Vector2)Get(near,"pos");
        int dx=goal.x<260?1:-1;
        var startKey=goal+new Vector2(65*dx,0);
        Point(startKey);
        Drive(Mouse(startKey),new Vector2(-dx,0),65*F("scale")/pxPerSecond);
        Check(Get(atlas,"hovered")==near,w+" keyboard shows label");
        Drive(Mouse(startKey),new Vector2(dx,0),65*F("scale")/pxPerSecond);
        Check(Get(atlas,"hovered")!=near && ((Rect)Get(near,"tag")).width==0,w+" keyboard hides label");
    }
    void VisitMenu(int i,string name){
        Call("SelectPage",i);
        Call("FitEditor",1920,1080);
        Call("Paint",new Vector2(-200,-200),false);
        Check((int)Get(panel,"page")==i && (int)Get(panel,"labelCount")>10 && (int)Get(panel,"boxCount")>30,"editor "+name);
        Capture(name);
    }
    void Click(float x,float y){
        Call("Paint",new Vector2(x,y),true);
        Call("Paint",new Vector2(x,y),false);
    }
    void EditorCheck(){
        Call("Show");Call("RenderOverlay");
        VisitMenu(0,"attributes");
        VisitMenu(1,"items");
        VisitMenu(2,"state");
        VisitMenu(3,"weapon");
        Click(1422,180);
        Check((bool)Get(panel,"effects"),"subpage weapon resonance");
        Capture("resonance");
        VisitMenu(4,"runes");
        var onCanvas=(Transform)Get(panel,"menuSheet");
        int icons=0;
        foreach(var img in onCanvas.GetComponentsInChildren<UnityEngine.UI.Image>()){
            if(img.sprite!=null && img.sprite.name.StartsWith("Ruin_"))icons++;
        }
        Check(icons==28,"28 native rune drawings, found "+icons);
        VisitMenu(5,"friends");
        Click(449,681);Check((bool)Get(panel,"housePage"),"house navigation");Capture("house");
        Click(407,180);Check(!(bool)Get(panel,"housePage"),"return from house");
        Click(648,681);Check((bool)Get(panel,"stylesPage"),"costume navigation");Capture("styles");
        Click(882,181);Check((bool)Get(panel,"guestStyleTab"),"second appearance tab");Capture("guest");
        Click(398,180);
        for(int n=0;n<6;n++){
            Click(144,212+74*n);
            Check((int)Get(panel,"page")==n,"select F8 tab "+n);
        }
        Click(102,714);
        Check(MapOpen && !((Transform)Get(panel,"menuBackdrop")).gameObject.activeSelf,"F8 to F7 cleans editor");
        Key(false,true);
    }
    // Optional in-game capture. Only the QA fixture accepts this flag.
    Camera filmCamera;
    RenderTexture filmSurface;
    Texture2D filmPixels;
    int frame;
    string frames;
    const int fps=30;
    void Snapshot(){
        Canvas.ForceUpdateCanvases();filmCamera.Render();
        RenderTexture.active=filmSurface;
        filmPixels.ReadPixels(new Rect(0,0,1920,1080),0,0,false);
        filmPixels.Apply(false,false);
        File.WriteAllBytes(Path.Combine(frames,(frame++).ToString("0000")+".jpg"),filmPixels.EncodeToJPG(97));
    }
    void StrokeKeys(int x,int y,int framesCount){
        for(int i=0;i<framesCount;i++){Drive(V("lastMouse"),new Vector2(x,y),1f/fps);Snapshot();}
    }
    void Slide(Vector2 dest,int count){
        var start=V("nib");
        for(int i=1;i<=count;i++){
            float t=Mathf.SmoothStep(0,1,(float)i/count);
            Drive(Mouse(Vector2.Lerp(start,dest,t)),Vector2.zero,1f/fps);Snapshot();
        }
    }
    void Inspect(string kind,int count){
        object pin=Mark(kind);
        Slide((Vector2)Get(pin,"pos"),count);
        Check(Get(atlas,"hovered")==pin,"mouse at "+kind+" frame "+frame);
        StrokeKeys(0,0,34);
    }
    void Demo(Vector2 entrance){
        Canvas c=(Canvas)Get(panel,"canvas");
        int sorting=c.sortingOrder;
        frames=Path.Combine(dir,"QuillDemo");
        Directory.CreateDirectory(frames);
        var go=new GameObject("Menu capture");
        filmCamera=go.AddComponent<Camera>();filmCamera.enabled=false;
        filmCamera.clearFlags=CameraClearFlags.SolidColor;filmCamera.backgroundColor=Color.black;
        filmCamera.orthographic=true;filmCamera.orthographicSize=540;
        filmCamera.nearClipPlane=.3f;filmCamera.farClipPlane=100;
        filmCamera.transform.position=new Vector3(-9000,-9000,-20);filmCamera.cullingMask=1<<5;
        foreach(Transform item in c.GetComponentsInChildren<Transform>(true))item.gameObject.layer=5;
        RenderTexture saved=RenderTexture.active;
        filmSurface=RenderTexture.GetTemporary(1920,1080,24,RenderTextureFormat.ARGB32);
        filmPixels=new Texture2D(1920,1080,TextureFormat.RGB24,false);
        try{
            filmCamera.targetTexture=filmSurface;c.renderMode=RenderMode.ScreenSpaceCamera;
            c.worldCamera=filmCamera;c.planeDistance=10;
            float step=F("quillSpeed")*F("quillFactor")/fps;
            var start=entrance-new Vector2(20,14)*step;
            Point(start);
            StrokeKeys(0,0,16);
            StrokeKeys(1,0,6);StrokeKeys(1,1,14);
            Check((V("nib")-entrance).magnitude<.05f && Get(atlas,"hovered")!=null,"keyboard lands at nest frame "+frame);
            StrokeKeys(0,0,37);
            StrokeKeys(-1,-1,7);StrokeKeys(0,-1,7);
            StrokeKeys(0,0,8);
            Inspect("Camp",24);
            Inspect("Coach",36);
            Inspect("Rare",24);
            Slide(entrance,34);StrokeKeys(0,0,34);
            Slide(start,28);StrokeKeys(0,0,9);
            Log("Recorded frames "+frame+" at "+fps+" fps");
        }finally{
            c.worldCamera=null;c.renderMode=RenderMode.ScreenSpaceOverlay;c.sortingOrder=sorting;
            filmCamera.targetTexture=null;RenderTexture.active=saved;
            RenderTexture.ReleaseTemporary(filmSurface);Destroy(filmPixels);Destroy(go);
        }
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
        Call("Show");Call("RenderOverlay");Call("FitEditor",1920,1080);
        Call("Paint",new Vector2(-100,-100),false);
        Capture("title");
        Click(650,681);Capture("titleStyles");
        Check((bool)Get(panel,"stylesPage"),"title shows appearance controls");
        Call("Hide");yield return null;
        SceneManager.LoadScene("First");
        yield return null;yield return null;yield return new WaitForSecondsRealtime(1.3f);
        P who=FindObjectOfType<P>();
        Check(who!=null && SceneManager.GetActiveScene().name=="First","loaded First");
        P.isStoryline=P.isDead=P.isH=P.isConsensual=false;
        UIManager.isPaused=UIManager.isUpgrade=UIManager.isMap=false;
        Time.timeScale=1;CreatePlayer.sceneName="First";CreatePlayer.CampFire=0;
        var before=ReadState();var start=who.transform.position;
        float previous=Time.timeScale;bool cursor=Cursor.visible;
        F6();atlas=Get(panel,"atlas");
        Map("GuideSize",1920,1080);Map("DrawGuide");
        Check(Guide && !MapOpen && Art("guideSheet","Vermilion X")==2,"F6 two red marks");
        Capture("journal");G(11);Capture("side");G(12);Capture("collect");
        F6();Check(!Open&&Cursor.visible==cursor,"close journal");
        Key(true);
        Check(MapOpen && !Cursor.visible && Panel.BlockGameInput(),"open F7 and hide native pointer");
        if(!MapOpen){Application.Quit(1);yield break;}
        yield return null;yield return null;
        AtResolution(1024,768);AtResolution(1280,720);AtResolution(2560,1080);AtResolution(2560,1600);AtResolution(1920,1080);
        Point(new Vector2(848,591));Capture("forest");
        Point((Vector2)Get(Mark("Rare"),"pos"));Capture("rare");
        Point((Vector2)Get(Mark("Camp"),"pos"));Capture("camp");
        Point((Vector2)Get(Mark("Common"),"pos"));Capture("pickup");
        Point((Vector2)Get(Mark("Hero"),"pos"));Capture("hero");
        F6();Check(Guide&&!MapOpen&&Cursor.visible,"quill to journal restores OS pointer");F6();
        Check(Cursor.visible==cursor && Time.timeScale==previous && !Open,"restore time and cursor after F7 F6");
        EditorCheck();
        Check(!Open && start==who.transform.position && before==ReadState(),"UI inspection changes neither test character nor slot");
        yield return null;
        bool found=false;
        foreach(string area in new[]{"ImpCave2","ImpCave","Town"}){
            SceneManager.LoadScene(area);
            yield return null;yield return null;yield return new WaitForSecondsRealtime(1.1f);
            Time.timeScale=1;P.isStoryline=P.isDead=P.isH=P.isConsensual=false;
            UIManager.isPaused=UIManager.isUpgrade=UIManager.isMap=false;
            // Place the test actor in the active scene. Direct scene loads do not traverse a game door.
            var camp=FindObjectOfType<Campfire>();var gate=FindObjectOfType<TeleportSence>();
            var actor=FindObjectOfType<P>();
            if(camp!=null)actor.transform.position=camp.transform.position+Vector3.right*5;
            else if(gate!=null)actor.transform.position=gate.transform.position+Vector3.up*2;
            Key(true);Check(MapOpen,"load overlay "+area);
            if(!MapOpen)continue;
            Map("Resize",1920,1080);Map("Draw");
            foreach(object p in Marks){
                if(Get(p,"type").ToString()=="Gate")Log(area+" door "+Get(p,"label"));
                if(Get(p,"type").ToString()=="Gate" && ((string)Get(p,"label")).Contains("巢穴深处")){
                    var pt=(Vector2)Get(p,"pos");
                    Point(pt+new Vector2(pt.x>630?-92:92,25));
                    Capture(area=="Town"?"nest-rest":"cave-rest");
                    Point(pt);found=true;
                    Capture(area=="Town"?"nest":"cave");
                    Check(Get(atlas,"hovered")==p && ((IList)Get(atlas,"labels")).Count==1,"nest entrance alone shows name");
                    Point(pt+new Vector2(pt.x>630?-92:92,25));
                    Check(((Rect)Get(p,"tag")).width==0,"nest entrance clears");
                    if(area=="Town" && Array.IndexOf(Environment.GetCommandLineArgs(),"-quill-demo")>=0)Demo(pt);
                }
            }
            if(area=="Town"){
                Point((Vector2)Get(Mark("Coach"),"pos"));Capture("coach");
                Point(new Vector2(812,664));Capture("town");
            }
            Key(false,true);
            yield return null;
        }
        Check(found,"found actual nest connection");
        Log("COMPLETE "+good+" passed "+bad+" failed");
        Application.Quit(bad==0?0:1);
    }
}