using System;
using System.IO;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Light2D=UnityEngine.Experimental.Rendering.Universal.Light2D;
using P=PlayerController;
using Panel=FiaTools.Panel;
public sealed class FiaProbe:MonoBehaviour {
    static FiaProbe active;
    string root,slot,dir;
    Panel panel;
    float until;
    static BindingFlags inst=BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.Instance;
    static BindingFlags stat=BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.Static;
    public static void StartTest() {
        if(active!=null) return;
        GameObject go=new GameObject("FiaTestOnly");
        DontDestroyOnLoad(go);
        active=go.AddComponent<FiaProbe>();
        Application.runInBackground=true;
        Application.targetFrameRate=50;
        active.until=Time.realtimeSinceStartup+220;
    }
    void Update(){if(Time.realtimeSinceStartup>until) {Log("timeout");Application.Quit(2);}}
    static void Log(string info){Debug.Log("[HOUSE] "+info);}
    object Get(object o,string k){return o.GetType().GetField(k,inst).GetValue(o);}
    void OnEnable(){Application.logMessageReceived+=OnLog;}
    void OnDisable(){Application.logMessageReceived-=OnLog;}
    void OnLog(string message,string stack,LogType t){if(t==LogType.Exception && stack.Contains("FiaProbe"))Application.Quit(3);}
    void Flags(string area,params int[] indices){
       string[] a=new string[31];a[0]="PickUp";for(int i=1;i<a.Length;i++)a[i]="0";
       foreach(int n in indices)a[n+1]="1";
       File.WriteAllLines(Path.Combine(slot,area+"OnecEventData"),a);
    }
    static string PathOf(Transform x) {string s=x.name;while(x.parent!=null){x=x.parent;s=x.name+"/"+s;}return s;}
    Transform Search(Scene sc,string path){
        string[] a=path.Split(new char[]{'/'},2);
        foreach(GameObject go in sc.GetRootGameObjects()) if(go.name==a[0]) return a.Length==1?go.transform:go.transform.Find(a[1]);
        return null;
    }
    void Check(bool b,string text) { Log((b?"PASS ":"FAIL ")+text); if(b) good++; else bad++; }
    int good,bad;
    void Set(object o,string k,object v){o.GetType().GetField(k,inst).SetValue(o,v);}
    object Call(string key,params object[] values) {return typeof(Panel).GetMethod(key,inst).Invoke(panel,values);}
    static string Frame(Transform canvas){
        var sb=new System.Text.StringBuilder();
        sb.Append(canvas.GetComponent<Canvas>().renderMode).Append(canvas.lossyScale.ToString("F4"));
        foreach(RectTransform node in canvas.GetComponentsInChildren<RectTransform>(true)){
            if(node.name.StartsWith("TMP SubMesh"))continue;
            sb.Append(node.name).Append(node.sizeDelta.ToString("F3"));
            if(node!=canvas)sb.Append(node.anchoredPosition.ToString("F3")).Append(node.localScale.ToString("F3"));
            var img=node.GetComponent<UnityEngine.UI.Image>();
            if(img!=null)sb.Append(img.sprite.name).Append(img.type).Append(img.color);
            var txt=node.GetComponent<TMPro.TextMeshProUGUI>();
            if(txt!=null)sb.Append(txt.font.name).Append(txt.fontSize).Append(txt.color).Append(txt.alignment).Append(txt.enableWordWrapping);
        }
        return sb.ToString();
    }
    bool IsHidden(){
        var overlay=(Canvas)Get(panel,"canvas");
        return overlay==null || !overlay.gameObject.activeInHierarchy;
    }
    void Shot(GameObject target,string file){
        if(SystemInfo.graphicsDeviceType==UnityEngine.Rendering.GraphicsDeviceType.Null)return;
        var cam=Camera.main;
        Vector3 point=target.transform.position;
        int w=2560,h=1440;
        var oldTarget=cam.targetTexture;
        var origin=cam.transform.position;
        var activeTex=RenderTexture.active;
        var rt=RenderTexture.GetTemporary(w,h,24,RenderTextureFormat.ARGB32);
        try {
            cam.targetTexture=rt;
            cam.transform.position=new Vector3(point.x,point.y,origin.z);
            Canvas.ForceUpdateCanvases();
            cam.Render();
            RenderTexture.active=rt;
            Vector3 p=cam.WorldToScreenPoint(point);
            int x=Mathf.RoundToInt(p.x),y=Mathf.RoundToInt(p.y);
            Log("capture "+file+" point="+point+" projected="+p+" cam="+cam.transform.position+" size="+cam.orthographicSize);
            int sx=file.StartsWith("prompt")?330:788;
            int sy=208;
            if(x<sx/2 || y<sy/2 || x+sx/2>w || y+sy/2>h) return;
            var im=new Texture2D(sx,sy,TextureFormat.RGB24,false);
            im.ReadPixels(new Rect(x-sx/2,y-sy/2,sx,sy),0,0);
            im.Apply();
            File.WriteAllBytes(Path.Combine(dir,file+".png"),im.EncodeToPNG());
            Destroy(im);
        } finally {
            cam.targetTexture=oldTarget;
            cam.transform.position=origin;
            RenderTexture.active=activeTex;
            RenderTexture.ReleaseTemporary(rt);
        }
    }
    void Click(float x,float y) {
        if(((bool)Get(panel,"stylesPage") || (bool)Get(panel,"housePage")) && (int)Get(panel,"page")==5){
            x=310+1.33f*x;y=1.43f*y-27;
        }
        Call("Paint",new Vector2(x,y),true);
        Call("Paint",new Vector2(x,y),false);
    }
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
    string PlotState(){
        string[] files=Directory.GetFiles(slot);Array.Sort(files);
        string result=P.EggOfGod+"|"+P.SoulOfOldGod+"|"+P.OceanKid+"|"+P.SkyKid+"|"+P.AbyssKid+"|"+P.SkullBadge+"|"+P.Ribbon+"|"+P.HolyBlood+"|"+P.HolyHair+"|"+P.HolySword+"|"+P.Hsecene+"|"+SettingManager.gameClear+"|"+CreatePlayer.sceneName+"|"+CreatePlayer.CampFire+"|"+P.isDead+"|"+P.isStoryline+"|"+CreatePlayer.specialDead;
        foreach(string f in files)if(Path.GetFileName(f)!="StatsData" && Path.GetFileName(f)!="RuinData") result+="\n"+Path.GetFileName(f)+" "+File.ReadAllText(f);
        return result;
    }
    static void Info(Transform host) {
        Bounds total=new Bounds(host.position,Vector3.zero);
        foreach(SpriteRenderer r in host.GetComponentsInChildren<SpriteRenderer>(false)){
           if(!r.enabled||r.sprite==null)continue;
           total.Encapsulate(r.bounds);Log("sprite "+host.name+" "+r.name+" "+r.sprite.name+" min "+r.bounds.min.ToString("F2")+" max "+r.bounds.max.ToString("F2"));
        }
        Log("bounds "+host.name+" at "+host.position.ToString("F2")+" min "+total.min.ToString("F2")+" max "+total.max.ToString("F2"));
    }
    static Rect area=Rect.MinMaxRect(121f,17f,146f,39f);
    void Draw(string file){
       int w=(int)(area.width*64),h=(int)(area.height*64);
       Camera source=Camera.main;
       GameObject obj=new GameObject("Survey"); Camera cam=obj.AddComponent<Camera>();
       cam.enabled=false;cam.CopyFrom(source);cam.enabled=false;
       var extra=source.GetComponent<UniversalAdditionalCameraData>();
       if(extra!=null){
         var add=obj.AddComponent<UniversalAdditionalCameraData>();
         var field=typeof(UniversalAdditionalCameraData).GetField("m_RendererIndex",inst);
         if(field!=null)add.SetRenderer((int)field.GetValue(extra));
         add.renderPostProcessing=false;add.renderShadows=false;add.requiresColorTexture=false;add.requiresDepthTexture=false;
       }
       cam.orthographic=true; cam.useOcclusionCulling=false;cam.allowHDR=false;cam.allowMSAA=false;
       cam.rect=new Rect(0,0,1,1);cam.clearFlags=CameraClearFlags.SolidColor;
       cam.backgroundColor=new Color32(13,19,23,255);cam.cullingMask=source.cullingMask & ~LayerMask.GetMask("UI");
       cam.nearClipPlane=.1f;cam.farClipPlane=1900f;cam.transform.rotation=source.transform.rotation;
       cam.transform.position=new Vector3(area.center.x,area.center.y,Mathf.Min(-600f,source.transform.position.z));
       cam.orthographicSize=area.height*.5f;cam.aspect=area.width/area.height;
       cam.ResetProjectionMatrix();cam.ResetCullingMatrix();
       var lamp=Search(SceneManager.GetActiveScene(),"Grid/Object/LifeLight/LifeLight");
       if(lamp!=null)lamp.gameObject.SetActive(true);
       foreach(Renderer r in FindObjectsOfType<Renderer>()){
           if(!r.enabled)continue;
           if(r.transform.IsChildOf(transform)) continue;
           if(!r.gameObject.scene.Equals(SceneManager.GetActiveScene())||r is ParticleSystemRenderer||r is TrailRenderer||PathOf(r.transform).StartsWith("Item_PickUp")||r.transform.root.name=="Player"||PathOf(r.transform).Contains("/Canvas/"))r.forceRenderingOff=true;
       }
       foreach(Light2D light in FindObjectsOfType<Light2D>()){
           if(light.lightType==Light2D.LightType.Global) {light.color=new Color(.78f,.84f,.96f,1f);light.intensity=.67f;}
       }
       RenderTexture saved=RenderTexture.active;
       RenderTexture rt=RenderTexture.GetTemporary(w,h,24,RenderTextureFormat.ARGB32);
       cam.targetTexture=rt;cam.Render(); RenderTexture.active=rt;
       Texture2D tex=new Texture2D(w,h,TextureFormat.RGB24,false);
       tex.ReadPixels(new Rect(0,0,w,h),0,0);tex.Apply();
       File.WriteAllBytes(Path.Combine(dir,file+".png"),tex.EncodeToPNG());
       cam.targetTexture=null;RenderTexture.active=saved;RenderTexture.ReleaseTemporary(rt);Destroy(tex);Destroy(obj);
       Log("rendered "+file);
    }
    string reference;
    readonly string[] liveLayout=new string[6];
    string RespawnState(){
        return PlotState()+"\n"+File.ReadAllText(Path.Combine(slot,"StatsData"))+"\n"+File.ReadAllText(Path.Combine(slot,"RuinData"));
    }
    void CompareHouseLayout(Transform canvas,int id){
        string actual=Frame(canvas);
        if(reference!=actual)Log("initial["+id+"] expected="+reference+" actual="+actual);
        Check(reference==actual,"original inactive frame "+id);
    }
    void NativeLayout(Scene scene,LoadSceneMode load){
        if(scene.name!="Town_Room" && scene.name!="Town_Room2F")return;
        var t=Search(scene,scene.name=="Town_Room2F"?"normal/Talk":"LiaEvent/Lia/Talk");
        var src=t.GetComponent<TalkText>();
        reference=Frame(src.text.transform.parent);
    }
    GameObject[] Actors { get {return (GameObject[])Get(panel,"figures");} }
    bool Present(int id){return (bool)Call("Present",id);}
    IEnumerator Enter(string area){
        CreatePlayer.sceneName=area;CreatePlayer.CampFire=0;
        SceneManager.LoadScene(area);
        yield return null;yield return null;
        yield return new WaitForSecondsRealtime(1.25f);
        float limit=Time.realtimeSinceStartup+24;
        while((bool)Get(panel,"loadingArt") && Time.realtimeSinceStartup<limit)yield return null;
        yield return null;yield return null;
        // Rebinding a new panel also preloads four companion sources. Those scenes are temporary.
        // Verify the active scene throughout the preload and still require zero extra scenes at completion.
        if((bool)Get(panel,"cachingSummons")){
            bool mainValid=true;
            var sources=new HashSet<string>();
            while((bool)Get(panel,"cachingSummons") && Time.realtimeSinceStartup<limit){
                var main=SceneManager.GetActiveScene();
                mainValid &= main.name==area && Camera.main!=null && soundManager.camtransform==Camera.main.transform;
                for(int i=0;i<SceneManager.sceneCount;i++){
                    var other=SceneManager.GetSceneAt(i);if(other==main)continue;
                    sources.Add(other.name);
                    mainValid &= Array.IndexOf(new[]{"PantheonTop","ImpCave3","Capital","Abyss"},other.name)>=0;
                }
                yield return null;
            }
            Log("Summon warmup in "+area+" sources "+String.Join(",",new List<string>(sources).ToArray())+" scenes left="+SceneManager.sceneCount);
            Check(mainValid && !(bool)Get(panel,"cachingSummons"),"active camera and scene throughout summon preload "+area);
        }
        Check(SceneManager.GetActiveScene().name==area && SceneManager.sceneCount==1,"only scene "+area);
    }
    IEnumerator Guest(int id){
        var f=Actors[id];Check(f!=null && Present(id),"present "+id);if(f==null)yield break;
        Info(f.transform);
        bool safe=f.GetComponentsInChildren<Collider2D>(true).Length==0 && f.GetComponentsInChildren<Collider>(true).Length==0;
        foreach(var mono in f.GetComponentsInChildren<MonoBehaviour>(true))if(mono!=null)safe=false;
        foreach(var a in f.GetComponentsInChildren<Animator>(true))if(a.fireEvents)safe=false;
        Check(safe && f.GetComponentsInChildren<SpriteRenderer>().Length>0,"art only "+id);
        Vector2 expected=new Vector2[]{new Vector2(133.8f,21.45f),new Vector2(124.74f,28.41f),new Vector2(141.25f,35.30f),new Vector2(146.40f,32.97f),new Vector2(140.4f,30.1f),new Vector2(136.80f,27.35f)}[id-6];
        Check(Vector2.Distance(f.transform.position,expected)<.01f,"coordinates "+id);
        int walls=0;foreach(var c in Physics2D.OverlapCircleAll(expected,.36f)){
            if(!c.isTrigger && c.transform.root.name!="Player")walls++;
            if(c.GetComponent<TeleportDoor>()!=null || c.GetComponent<Shop>()!=null || c.GetComponent<Campfire>()!=null)walls++;
        }
        Check(walls==0,"no wall, vendor, door or campfire "+id);
        var hero=FindObjectOfType<P>();Vector3 pos=hero.transform.position;
        var savedView=((Array)Get(panel,"speech")).GetValue(id);
        if(savedView!=null)CompareHouseLayout(((GameObject)Get(savedView,"button")).transform.parent,id);
        P.isResting=true;Check((int)Call("Nearest")==-1,"rest blocks "+id);
        P.isResting=false;
        yield return null;yield return null;
        string old=PlotState();
        hero.transform.position=new Vector3(expected.x+(id==6?-.05f:id==7?.85f:id==8?-.4f:id==9?-1.25f:id==11?-.9f:-1.20f),expected.y+(id==6?1.0f:id==7?-.45f:id==8?-1.1f:id==9?.25f:id==11?-.6f:0),pos.z);
        yield return new WaitForSecondsRealtime(.23f);
        Log("state "+id+" player="+hero.transform.position+" rest="+P.isResting+" story="+P.isStoryline+" isH="+P.isH+" stun="+P.isstuning+" nearest="+Call("Nearest")+" mask="+Get(panel,"houseMask")+" scale="+Time.timeScale);
        Check((int)Call("Nearest")==id,"nearest "+id);
        var v=((Array)Get(panel,"speech")).GetValue(id);Check(v!=null,"dialogue prepared "+id);if(v==null)yield break;
        var btn=(GameObject)Get(v,"button");var box=(GameObject)Get(v,"box");var subtitles=box.GetComponentInChildren<TMPro.TextMeshProUGUI>(true);
        var dialog=(string[][])Get(v,"dialogs");
        Check(btn.activeInHierarchy&&!box.activeInHierarchy,"native prompt "+id);
        liveLayout[id-6]=Frame(btn.transform.parent);
        if(btn.activeInHierarchy)Shot(btn,id==6?"promptHouse":"promptGuest"+id);
        Call("Approach",true,false,false);yield return null;yield return null;
        Check((int)Get(panel,"chatId")==id && (bool)Get(panel,"open") && Time.timeScale==0 && box.activeInHierarchy && IsHidden(),"A dialogue "+id);
        if(!(bool)Get(panel,"open")){Call("Approach",false,true,false);yield return null;yield return null;}
        if((int)Get(panel,"chatId")==id){
            var table=UnityEngine.Localization.Settings.LocalizationSettings.StringDatabase.GetTableAsync(
            (UnityEngine.Localization.Tables.TableReference)new Guid("c688987e-ca28-7404-f9d2-33472a16e036"),
            UnityEngine.Localization.Settings.LocalizationSettings.SelectedLocale);
            yield return table;
            if(box.activeInHierarchy)Shot(box,id==6?"houseDialogue":"guestDialogue"+id);
            for(int j=0;j<dialog.Length;j++){
                Call("SetTopic",j);
                for(int k=0;k<dialog[j].Length;k++){
                    yield return null;yield return null;
                    string key=dialog[j][k];var orig=table.Result.GetEntry(key);
                    Check(orig!=null&&!String.IsNullOrEmpty(subtitles.text)&&orig.LocalizedValue==subtitles.text,"localized "+id+" "+key);
                    if(k<dialog[j].Length-1)Call("NextLine");
                }
            }
            Call("NextLine");yield return null;
            Check(!(bool)Get(panel,"open") && Time.timeScale>0,"exits dialogue "+id);
        }
        Call("Hide");yield return null;
        Call("Approach",false,true,false);
        Check((int)Get(panel,"chatId")==id && !(bool)Get(panel,"shopping"),"E talk "+id);Call("Hide");
        Call("Approach",false,false,true);yield return null;
        Check((int)Get(panel,"chatId")==id && (bool)Get(panel,"shopping") && (int)Call("ShopSize")==4,"T trade "+id);
        float money=P.money;int stones=P.soulStone;
        Call("Purchase",0);yield return null;yield return null;
        Check(P.money==money-100 && P.soulStone==stones+1,"buy "+id);
        Call("Purchase",2);yield return null;yield return null;
        Check(P.money==money-50 && P.soulStone==stones,"sell "+id);
        Call("Hide");hero.transform.position=pos;yield return null;
        Check(old==PlotState(),"story untouched "+id);
    }
    IEnumerator Start(){
        yield return null;yield return null;
        panel=FindObjectOfType<Panel>();dir=Path.GetFullPath(Path.Combine(Application.dataPath,".."));root=Path.Combine(dir,"TestData");slot=Path.Combine(root,"Save01");
        SettingManager sm=FindObjectOfType<SettingManager>();
        string actual=sm==null?"":(string)Get(sm,"filePath");
        string trainerRoot=(string)typeof(Panel).GetField("Root",stat).GetValue(null);
        Log("title actual="+actual+" trainer="+trainerRoot+" expected="+root+" batch="+Application.isBatchMode);
        if(!Application.isBatchMode ||panel==null||!String.Equals(Path.GetFullPath(actual),Path.Combine(root,"SettingData"),StringComparison.OrdinalIgnoreCase)||
           !String.Equals(Path.GetFullPath(trainerRoot),root,StringComparison.OrdinalIgnoreCase)){
           Log("FATAL isolation or startup");Application.Quit(3);yield break;
        }
        Directory.CreateDirectory(slot);P.SaveDataNum=1;CreatePlayer.CampFire=0;
        yield return UnityEngine.Localization.Settings.LocalizationSettings.InitializationOperation;
        yield return new WaitForSecondsRealtime(.25f);
        SceneManager.sceneLoaded+=NativeLayout;
        Check((int)Get(panel,"options")==1 && (int)Get(panel,"houseMask")==0,"clean settings independent");
        Call("Show");yield return null;yield return null;Click(457,681);
        Check((bool)Get(panel,"housePage"),"open at title");
        Click(598,143); Check((int)Get(panel,"houseMask")==63 && (int)Get(panel,"options")==1,"new group independent");
        Click(822,145);Check((int)Get(panel,"houseMask")==0,"all off");
        Call("Hide");yield return null;
        Flags("Town_Room",1,11,12);Flags("First",6);Flags("ImpCave2");Flags("Prison4");Flags("Prison6");Flags("Prison7");Flags("Town");Flags("ImpCave3");Flags("Abyss");Flags("GreatBridge");Flags("FishingINN2");Flags("UpTown2");Flags("Pantheon");
        yield return StartCoroutine(Enter("Town_Room"));
        for(int i=6;i<12;i++)Check(!Present(i),"default off in home "+i);
        string old=RespawnState();
        Call("Show");Call("SelectPage",5);yield return null;yield return null;
        Capture(71);Click(457,681);yield return null;
        for(int k=0;k<6;k++){
           Click(118+(k%2)*454,248+(k/2)*96);
           Check((int)Get(panel,"houseMask")==new[]{1,3,19,51,55,63}[k],"individual toggle in floor order "+k);
        }
        float deadline=Time.realtimeSinceStartup+25;
        while((bool)Get(panel,"loadingArt") && Time.realtimeSinceStartup<deadline)yield return null;
        yield return null;yield return null;
        Capture(72);
        Check((bool)Get(panel,"artReady") && SceneManager.sceneCount==1,"archive unloaded");
        Check(RespawnState()==old,"no writes on guest activation");
        Call("Hide");yield return new WaitForSecondsRealtime(.25f);
        P.money=4500;StatsManager.save=true;P.isResting=false;yield return null;yield return null;
        foreach(Campfire c in FindObjectsOfType<Campfire>())Check(!c.textLeave.activeInHierarchy,"normal camp exit");
        foreach(int i in new[]{6,7,10,11})yield return StartCoroutine(Guest(i));
        Check(!Present(8)&&!Present(9),"no fishing princess or goat downstairs");
        var visitor=FindObjectOfType<P>();
        var homePos=visitor.transform.position;
        visitor.transform.position=new Vector3(140.24f,27.45f,homePos.z);
        yield return new WaitForSecondsRealtime(.22f);
        Check((bool)Call("OtherAction") && (int)Get(panel,"nearId")==-1,"native east exit takes priority");
        Call("Approach",true,false,false);
        Check(!(bool)Get(panel,"open"),"A does not eat exit");
        visitor.transform.position=new Vector3(140.24f,27.60f,homePos.z);
        yield return new WaitForSecondsRealtime(.22f);
        Log("near door native="+Call("OtherAction")+" nearest="+Call("Nearest")+" pos="+visitor.transform.position.ToString("F2"));
        Check((int)Call("Nearest")==10,"dedicated range toward guard");
        Call("Approach",false,true,false);yield return null;
        Check((int)Get(panel,"chatId")==10,"E reaches maid by the east door");
        Call("Hide");yield return null;
        visitor.transform.position=new Vector3(140.24f,27.45f,homePos.z);
        yield return new WaitForSecondsRealtime(.19f);
        Check((bool)Call("OtherAction"),"door prompt restored");
        visitor.transform.position=new Vector3(130.5f,22.45f,homePos.z);
        yield return new WaitForSecondsRealtime(.22f);
        Check((bool)Call("OtherAction") && (int)Get(panel,"nearId")==-1,"campfire priority");
        visitor.transform.position=homePos;yield return new WaitForSecondsRealtime(.15f);
        for(int k=0;k<2;k++){
            Call("RouteKeys",k==0,k==1,false,false);yield return null;yield return null;
            Check((bool)Get(panel,k==0?"guideOpen":"mapOpen"),"guide / map with all guests "+k);
            Call("RouteKeys",false,false,true,false);yield return null;
            Check(!(bool)Get(panel,"open") && Present(6)&&Present(7)&&Present(10)&&Present(11),"return to downstairs guests "+k);
        }
        Draw("homeTest");
        Call("SetHouse",2,false);Check(!Present(7)&&Present(6)&&Present(10)&&Present(11),"disable Lia only");
        Call("SetHouse",2,true);Set(panel,"houseMask",0);Call("ReadHouse");Check((int)Get(panel,"houseMask")==63,"mask reload");
        Flags("ImpCave2",1);
        yield return StartCoroutine(Enter("Town_Room"));
        var native=(GameObject)Get(panel,"nativeLia");
        Check(native!=null && native.activeInHierarchy && !Present(7),"no duplicate when original story visible");
        if(native!=null){
            var talk=native.transform.Find("Talk").GetComponent<TalkText>();
            var hero=FindObjectOfType<P>();P.isResting=false;yield return null;yield return null;
            hero.transform.position=new Vector3(125.57f,28.02f,28f);
            yield return new WaitForSecondsRealtime(.4f);
            Check(talk.text.activeInHierarchy,"original prompt visible");
            var expected=Frame(talk.text.transform.parent);
            foreach(int j in new[]{0,1,4,5}){
                if(liveLayout[j]!=expected)Log("live["+j+"] expected="+expected+" actual="+liveLayout[j]);
                Check(liveLayout[j]==expected,"native active prompt matches "+j);
            }
        }
        Call("SetHouse",63,false);Check(native!=null && native.activeInHierarchy,"switch never hides original");
        Call("SetHouse",63,true);Check(!Present(7),"reenable respects native Lia");
        Call("Show");Call("SelectPage",5);Click(457,681);yield return null;yield return null;Capture(73);Call("Hide");
        Flags("Town_Room",1,11,12,13);Flags("First",6,9);
        yield return StartCoroutine(Enter("Town_Room"));
        Check(Present(7) && ((GameObject)Get(panel,"nativeLia"))==null,"guest after departure");
        Check(Present(10)&&Present(11)&&Present(6)&&!Present(8)&&!Present(9),"downstairs group resume");
        for(int i=0;i<2;i++){
            Call("SetHouse",63,false);
            for(int j=6;j<12;j++) Check(!Present(j),"hide "+j);
            Call("SetHouse",63,true);
            foreach(int j in new[]{6,7,10,11}) Check(Present(j),"reshow "+j);
        }
        Flags("Town_Room2F");
        yield return StartCoroutine(Enter("Town_Room2F"));
        Check(Present(8)&&Present(9)&&!Present(6)&&!Present(7)&&!Present(10)&&!Present(11),"upstairs guests only");
        P.money=4500;StatsManager.save=true;P.isResting=false;yield return null;yield return null;
        foreach(int i in new[]{8,9})yield return StartCoroutine(Guest(i));
        var guestVisitor=FindObjectOfType<P>();
        Vector3 upstairsPos=guestVisitor.transform.position;
        guestVisitor.transform.position=new Vector3(137.8f,36.9f,upstairsPos.z);
        yield return new WaitForSecondsRealtime(.16f);
        Check((int)Call("Nearest")==-1 && (int)Get(panel,"nearId")==-1,"no guest over the bed");
        guestVisitor.transform.position=new Vector3(143.55f,34.28f,upstairsPos.z);
        yield return new WaitForSecondsRealtime(.18f);
        Check((int)Call("Nearest")==-1 && (int)Get(panel,"nearId")==-1,"staircase landing remains clear");
        guestVisitor.transform.position=new Vector3(139.1f,27.19f,upstairsPos.z);
        yield return new WaitForSecondsRealtime(.18f);
        Check((int)Call("Nearest")==-1 && (int)Get(panel,"nearId")==-1 && (bool)Call("OtherAction"),"witch retains native prompt");
        guestVisitor.transform.position=new Vector3(146.95f,33.45f,upstairsPos.z);
        yield return new WaitForSecondsRealtime(.18f);
        Set(panel,"noChat",true);yield return null;yield return null;
        Check((int)Call("Nearest")==-1 && (int)Get(panel,"nearId")==-1 && Present(9),"interaction preference hides prompts only");
        Call("Approach",false,true,false);
        Check(!(bool)Get(panel,"open"),"interaction preference blocks guest talk");
        Set(panel,"noChat",false);yield return null;yield return null;
        Check((int)Call("Nearest")==9 && (int)Get(panel,"nearId")==9,"interaction preference restored");
        guestVisitor.transform.position=upstairsPos;yield return new WaitForSecondsRealtime(.15f);
        area=Rect.MinMaxRect(131f,22f,152f,44f);Draw("upperTest");
        old=PlotState();
        Call("SetHouse",4,false);Check(!Present(8)&&Present(9),"disable princess only");
        Call("SetHouse",8,false);Check(!Present(8)&&!Present(9),"disable goat too");
        Call("SetHouse",4,true);Check(Present(8)&&!Present(9),"reenable princess only");
        Call("SetHouse",8,true);Check(Present(8)&&Present(9),"reenable goat too");
        Check(old==PlotState(),"upstairs switches do not change plot");
        Call("Show");Call("SelectPage",5);Click(457,681);yield return null;yield return null;Capture(74);Call("Hide");
        foreach(int j in new[]{0,1}){
            Call("RouteKeys",j==0,j==1,false,false);yield return null;yield return null;
            Check((bool)Get(panel,j==0?"guideOpen":"mapOpen"),"guide / map upstairs "+j);
            Call("RouteKeys",false,false,true,false);yield return null;
            Check(!(bool)Get(panel,"open") && Present(8)&&Present(9),"return to upstairs guests "+j);
        }
        Flags("Town_Room2F",0,1,2,3,4);
        yield return StartCoroutine(Enter("Town_Room2F"));
        Check(Present(8)&&Present(9),"works after witch and contract progression");
        yield return StartCoroutine(Enter("Town"));
        for(int j=6;j<12;j++)Check(!Present(j) && Actors[j]==null,"no guest outside "+j);
        Flags("Prison4",5);Flags("Prison6",1);Flags("Prison7",1,3);Flags("Town",1,12);Flags("ImpCave3",0,1);
        Flags("Pantheon",0);Flags("Abyss",0);Flags("DepthsCamp",4);Flags("FishingINN2",0);Flags("FishingHamlet",3);Flags("Church",5);Flags("UpTown2",3,5);Flags("GreatBridge",0);
        Flags("Town_Room",1,11,12,13,14,16,17);
        Call("SetOption",126,true);
        UnityEngine.Object.Destroy(panel.gameObject);yield return null;
        Panel.Bind(FindObjectOfType<P>());panel=FindObjectOfType<Panel>();
        Check(panel!=null && (int)Get(panel,"houseMask")==63 && (int)Get(panel,"options")==127 && !(bool)Get(panel,"artReady"),"fresh panel reads both option files");
        yield return StartCoroutine(Enter("Town_Room"));
        Check((bool)Get(panel,"artReady") && !(bool)Get(panel,"loadingArt") && !SceneManager.GetSceneByName("BonusRoom").isLoaded,"cold archive on direct entry");
        Check(Camera.main!=null && soundManager.camtransform==Camera.main.transform,"main camera retained");
        foreach(int j in new[]{0,1,2,6,7,10,11}) Check(Present(j),"old + guests after events "+j);
        old=PlotState();Call("SetOption",126,false);
        Check(!Present(0)&&!Present(1)&&!Present(2)&&Present(6)&&Present(7)&&Present(10)&&Present(11),"local off has no effect on guests");
        Call("SetHouse",63,false);Check(PlotState()==old,"no progress changes via switches");
        Call("SetHouse",63,true);Call("SetOption",126,true);yield return StartCoroutine(Enter("FishingHamlet"));
        Check(Present(4)&&!Present(8),"village original setting only");
        yield return StartCoroutine(Enter("DepthsCamp"));
        Check(Present(5)&&!Present(9),"camp original setting only");
        yield return StartCoroutine(Enter("Town_Room"));
        Check(Present(1)&&Present(7)&&Present(10)&&Present(11),"return after village and camp");
        Call("SetOption",126,false);
        Call("SetHouse",63,false);Call("SetHouse",12,true);
        Check(!Present(10)&&!Present(11)&&!Present(8)&&!Present(9),"upstairs-only request keeps foyer clear");
        UnityEngine.Object.Destroy(panel.gameObject);yield return null;
        Panel.Bind(FindObjectOfType<P>());panel=FindObjectOfType<Panel>();
        Check((int)Get(panel,"houseMask")==12 && !(bool)Get(panel,"artReady"),"reloaded independent upstairs settings");
        yield return StartCoroutine(Enter("Town_Room2F"));
        Check(Present(8)&&Present(9)&&!Present(6)&&!Present(7)&&!Present(10)&&!Present(11),"cold direct entry to upper floor");
        Check(SceneManager.sceneCount==1 && !(bool)Get(panel,"loadingArt") && Camera.main!=null && soundManager.camtransform==Camera.main.transform,"upper floor light and camera retained");
        Call("SetHouse",12,false);Call("SetHouse",48,true);
        Check(!Present(8)&&!Present(9),"knights do not spawn upstairs");
        yield return StartCoroutine(Enter("Town_Room"));
        Check(Present(10)&&Present(11)&&!Present(6)&&!Present(7)&&!Present(8)&&!Present(9),"knights only after both storylines");
        old=PlotState();
        Call("SetHouse",16,false);Check(Present(11)&&!Present(10),"disable maid only");
        Call("SetHouse",16,true);Call("SetHouse",32,false);Check(Present(10)&&!Present(11),"disable red knight only");
        Call("SetHouse",32,true);Check(Present(10)&&Present(11),"restore both knights");
        Call("SetHouse",63,false);
        Check(old==PlotState(),"knight switches preserve ribbon, badge, party and ending");
        yield return StartCoroutine(Enter("Town_Room2F"));
        Check(!Present(8)&&!Present(9),"clear all persists across floors");
        Log("RESULT pass="+good+" fail="+bad);Application.Quit(bad==0?0:1);
    }
}
