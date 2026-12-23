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
        active.until=Time.realtimeSinceStartup+340;
    }
    void Update(){if(Time.realtimeSinceStartup>until) {Log("timeout");Application.Quit(2);}}
    static void Log(string info){Debug.Log("[LOOKS] "+info);}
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
    readonly int[] order={6,7,10,11,8,9};
    readonly int[] example={10,3,11,2,3,13};
    int[] Choice {get{return (int[])Get(panel,"customLooks");}}
    int Selected(int id){return (int)Call("GuestSelection",id);}
    GameObject Active(int id){return (GameObject)Call("VisibleModel",id);}
    bool Classic {get{return (bool)Get(panel,"classicGuests");}}
    bool Speaker {get{return (bool)Get(panel,"classicSpeech");}}
    bool Tab {get{return (bool)Get(panel,"guestStyleTab");}}
    void Styles(){
        Call("Show");Call("SelectPage",5);Click(691,681);Click(409,145);
    }
    static string Pack(int[] values){return string.Join(",",Array.ConvertAll<int,string>(values,x=>x.ToString()));}
    string AtRest(){
        string output=PlotState();
        foreach(string name in new[]{"StatsData","RuinData","weaponData"}){
            var path=Path.Combine(slot,name);if(File.Exists(path))output+="\n"+File.ReadAllText(path);
        }
        return output;
    }
    bool IsArt(GameObject go){
        if(go==null||!go.activeInHierarchy ||go.GetComponentsInChildren<Collider2D>(true).Length!=0||
             go.GetComponentsInChildren<Collider>(true).Length!=0||go.GetComponentsInChildren<Rigidbody2D>(true).Length!=0)return false;
        foreach(var n in go.GetComponentsInChildren<MonoBehaviour>(true)){
            if(n!=null&&n.GetType().FullName!="UnityEngine.U2D.Animation.SpriteSkin")return false;
        }
        foreach(var a in go.GetComponentsInChildren<Animator>(true))if(a.fireEvents)return false;
        return true;
    }
    string Signature(GameObject go){
        var s=new System.Text.StringBuilder();
        foreach(var r in go.GetComponentsInChildren<SpriteRenderer>()){
            if(!r.enabled || r.sprite==null || r.color.a<.1f || r.name.ToLower().Contains("shadow"))continue;
            s.Append(r.sprite.name);s.Append(r.transform.position.ToString("F4"));s.Append(r.transform.eulerAngles.ToString("F3"));
        }
        return s.ToString();
    }
    Bounds Dimensions(GameObject go){
        var b=new Bounds(go.transform.position,Vector3.zero);
        foreach(var r in go.GetComponentsInChildren<SpriteRenderer>()){
            if(r.enabled&&r.sprite&&r.color.a>.1f&&!r.name.ToLower().Contains("shadow"))b.Encapsulate(r.bounds);
        }
        return b;
    }
    bool One(int id){
        var alt=((GameObject[])Get(panel,"models"))[id];
        int count=(Actors[id]!=null && Actors[id].activeInHierarchy?1:0)+(alt!=null && alt.activeInHierarchy?1:0);
        return count==1 && Present(id);
    }
    IEnumerator Settle(){
        float untilNow=Time.realtimeSinceStartup+35;
        while((bool)Get(panel,"loadingArt")&&Time.realtimeSinceStartup<untilNow)yield return null;
        yield return null;yield return null;
    }
    void SetLook(int id,int index){
        Call("GuestCycle",id,0);
        for(int k=0;k<index;k++)Call("GuestCycle",id,1);
    }
    void Examples(){
        foreach(int id in order)SetLook(id,example[id-6]);
    }
    IEnumerator Looks(int id){
        var hero=FindObjectOfType<P>();var start=hero.transform.position;
        var mark=Actors[id].transform.position;
        hero.transform.position=new Vector3(mark.x+(id==6?-.05f:id==7?.85f:id==8?-.4f:id==9?-1.25f:id==11?-.9f:-1.20f),
            mark.y+(id==6?1.0f:id==7?-.45f:id==8?-1.1f:id==9?.25f:id==11?-.6f:0),start.z);
        yield return new WaitForSecondsRealtime(.2f);
        var originalState=AtRest();
        var group=(Array)Call("AvailableLooks",id);
        int n=group.Length;
        Check(n==new[]{20,10,12,6,12,15}[id-6],"option count "+id);
        int row=Array.IndexOf(order,id);
        float y=241+row*49;
        Styles();Click(217,191);Click(845,y);Call("Hide");
        yield return new WaitForSecondsRealtime(.18f);
        string before=Signature(Active(id));
        for(int i=0;i<n;i++){
            string tag=id+"/"+i;
            if(i!=0){Styles();Click(680,y);Call("Hide");}
            yield return StartCoroutine(Settle());
            var chosen=Active(id);
            var pose=group.GetValue(i);
            Check(Selected(id)==i && Choice[id-6]==i && !Classic,"arrow changes selection "+tag);
            Check(chosen && IsArt(chosen) && One(id) && chosen.scene==SceneManager.GetActiveScene(),"single event-free actor "+tag);
            if(!chosen)continue;
            Check(Vector2.Distance((Vector2)chosen.transform.position,(Vector2)mark)<.01f,"keeps anchor "+tag);
            if(id==6){
                var body=(SpriteRenderer)Get(panel,"irisBody");
                Check(body.sprite!=null && body.sprite.name==(i==0?"headache":i==1?"headache2":"IrisLook_"+i),"capital frame "+tag);
            }else if(i>0){
                Check(!Actors[id].activeSelf && chosen!=Actors[id] && (GameObject)Get(pose,"template")!=null,"custom art loaded "+tag);
            }
            var clip=(AnimationClip)Get(pose,"clip");
            string[] states=new string[4];bool visible=true;
            var dims=Dimensions(chosen);
            for(int j=0;j<4;j++){
                if(clip!=null && clip.length>0){
                    var bind=((GameObject[])Get(panel,"animNodes"))[id];
                    if(bind==null)visible=false;
                    else clip.SampleAnimation(bind,clip.length*(j==3?.995f:j/3.4f));
                }
                states[j]=Signature(chosen);
                if(states[j].Length==0)visible=false;
                dims.Encapsulate(Dimensions(chosen));
            }
            bool differs=states[0]!=before || states[1]!=before || states[2]!=before;
            Log("LOOK "+tag+" "+Get(pose,"label")+" min "+dims.min.ToString("F2")+" max "+dims.max.ToString("F2")+" anim="+(states[0]!=states[1] || states[0]!=states[2])+" changed="+differs);
            Check(visible && dims.size.y>.4f && dims.size.x>.25f && dims.size.x<8 && dims.size.y<8,"four nonempty frames "+tag);
            if(clip!=null && clip.length>.001f){
                float t=((float[])Get(panel,"elapsed"))[id];
                yield return new WaitForSecondsRealtime(.08f);
                Check(((float[])Get(panel,"elapsed"))[id]!=t || (bool)Get(pose,"stop"),"animation advances "+tag);
            }
            if(clip!=null && clip.length<=.001f)Check(states[0].Length>0&&states[0]==states[3],"single-frame pose stays visible "+tag);
            if(id==11 && i==14)Check(chosen.transform.childCount==1 && chosen.transform.Find("body")!=null,"knight solo branch only");
            if(id==7 && i==9)Check(chosen.transform.Find("LiaH")!=null && chosen.transform.Find("posSE")!=null && chosen.transform.Find("DeadWomen6")==null,"correct duplicate gallery entry");
            if(id==9 && i==5)Check(chosen.transform.Find("GoatDemon/FiaH_blackGoat")==null,"no player branch");
            if(id==9 && (i==3||i==4))Check(dims.size.y<3.75f && dims.size.x<2.4f,"beast fits upstairs "+tag);
            if(i!=0 && id!=6){
                bool depth=true;foreach(var layer in chosen.GetComponentsInChildren<SortingGroup>(true))if(layer.enabled)depth=false;
                Check(depth,"preserves original depth "+tag);
            }
            var v=((Array)Get(panel,"speech")).GetValue(id);
            var button=(GameObject)Get(v,"button");var box=(GameObject)Get(v,"box");
            yield return new WaitForSecondsRealtime(.15f);
            Check((int)Call("Nearest")==id && button.activeInHierarchy && !box.activeInHierarchy,"native A prompt "+tag);
            Call("Approach",true,false,false);yield return null;yield return null;
            Check((int)Get(panel,"chatId")==id && box.activeInHierarchy && !button.activeInHierarchy && One(id) && Active(id)==Actors[id],"A uses initial speech "+tag);
            if(id==6)Check(((SpriteRenderer)Get(panel,"irisBody")).sprite.name=="headache2","initial talking sprite "+tag);
            Check(box.GetComponentInChildren<TMPro.TextMeshProUGUI>(true).text.Length>0 && ((string[])Get(panel,"lines")).Length>0,"localized dialogue "+tag);
            Call("SetTopic",1);Call("StoreView",true);yield return null;
            Check((bool)Get(panel,"shopping") && (int)Call("ShopSize")==4 && One(id),"trading with guest "+tag);
            Call("StoreView",false);Call("Hide");yield return null;
            Check(One(id) && Active(id)==chosen && (!box.activeInHierarchy) && Selected(id)==i,"resumes original choice "+tag);
            Styles();Click(812,191);Call("Hide");yield return null;
            Call("Approach",false,true,false);yield return null;yield return null;
            Check(!Speaker && Active(id)==chosen && One(id) && box.activeInHierarchy && (int)Get(panel,"chatId")==id,"keep selected art during E dialogue "+tag);
            if(id==6&&i>1)Check(((SpriteRenderer)Get(panel,"irisBody")).sprite.name=="IrisLook_"+i,"keep selected capital frame "+tag);
            Call("Hide");yield return null;Styles();Click(812,191);Call("Hide");
            Check(Speaker && Active(id)==chosen && AtRest()==originalState,"no changes to save or story "+tag);
        }
        Styles();Click(675,y);Check(Selected(id)==0,"wrap forward "+id);
        Click(449,y);Check(Selected(id)==n-1,"wrap back "+id);
        Click(848,y);Check(Selected(id)==0 && Active(id)==Actors[id] && One(id),"restore one "+id);
        SetLook(id,example[id-6]);Call("Hide");
        yield return null;yield return null;
        int bit=1<<(id-6);
        Call("SetHouse",bit,false);Check(!Present(id)&&Selected(id)==example[id-6],"hidden keeps choice "+id);
        Call("SetHouse",bit,true);yield return null;
        Check(One(id) && (id==6 || Active(id)!=Actors[id]),"re-enable keeps custom look "+id);
        hero.transform.position=start; yield return new WaitForSecondsRealtime(.15f);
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
        string cfg=Path.Combine(root,"FiaTrainer");
        string settings=Path.Combine(cfg,"house-looks-v9.txt");
        string maskFile=Path.Combine(cfg,"house-guests.txt");
        string oldFile=Path.Combine(cfg,"residents-v2.txt");
        Check(Classic && Speaker && !File.Exists(settings) && (int)Get(panel,"houseMask")==0,"V7 defaults preserved");
        Directory.CreateDirectory(cfg);
        string previous=Path.Combine(cfg,"house-looks-v8.txt");
        File.WriteAllText(previous,"0,1,0,9,1,1,1,1");Call("ReadGuestLooks");
        Check(Classic && Pack(Choice)=="0,0,0,0,0,0","invalid v8 index cannot activate newly added scene");
        string previousRecord="1,1,0,4,8,4,9,8";
        File.WriteAllText(previous,previousRecord);Call("ReadGuestLooks");
        Check(Classic && Speaker && Pack(Choice)=="0,4,8,4,9,8" && !File.Exists(settings),"keeps v8 numbers on first read");
        Call("Show");Call("SelectPage",5);yield return null;yield return null;
        Click(691,681);
        Check(!Tab && (bool)Get(panel,"stylesPage"),"old appearance page opens first");
        yield return null;yield return null;Capture(81);
        Click(418,145);Check(Tab,"switch from original menu");
        yield return null;yield return null;Capture(82);
        Click(809,145);Check((bool)Get(panel,"housePage") && !Tab,"shortcut to guest switches");
        Click(440,146);Check(Tab && !(bool)Get(panel,"housePage"),"shortcut back to outfits");
        Click(240,144);Check(!Tab,"back to original costumes");
        Click(405,144);Click(690,241);Check(!Classic && Choice[0]==1 && Speaker,"title can customize");
        Click(82,191);Check(Classic && Choice[0]==1 && Selected(6)==0,"initial preset keeps custom");
        Click(817,195);Check(Classic && Speaker,"preset speech locked");
        Check(!File.Exists(maskFile)&&!File.Exists(oldFile),"title leaves other profiles alone");
        Check(File.Exists(settings) && File.ReadAllText(previous)==previousRecord,"writing v9 leaves v8 intact");
        Call("Hide");
        Flags("Town_Room",1,11,12);Flags("First",6);Flags("ImpCave2");Flags("Prison4");Flags("Prison6");Flags("Prison7");
        Flags("Town");Flags("ImpCave3");Flags("Abyss");Flags("GreatBridge");Flags("FishingINN2");Flags("UpTown2");Flags("Pantheon");
        Flags("Town_Room2F");
        Call("SetHouse",63,true);yield return StartCoroutine(Enter("Town_Room"));
        P.isResting=false;StatsManager.save=true;yield return null;yield return null;
        foreach(int id in new[]{6,7,10,11})Check(One(id)&&Active(id)==Actors[id],"starts with unmodified model "+id);
        Check((bool)Get(panel,"artReady") && !(bool)Get(panel,"loadingArt"),"gallery complete");
        foreach(int id in new[]{6,7,10,11})yield return StartCoroutine(Looks(id));
        Examples();yield return null;yield return null;
        var stored=Pack(Choice);
        Check(stored==Pack(example),"six selections independent");
        Styles();yield return null;yield return null;Capture(83);
        foreach(int who in new[]{7,9,10,11}){Call("GuestCycle",who,0);Call("GuestCycle",who,-1);}
        yield return null;yield return null;Capture(95);
        Check(Selected(7)==9&&Selected(9)==5&&Selected(10)==11&&Selected(11)==14,"left once from first chooses the four listed scenes");
        Examples();Call("Hide");yield return null;yield return null;
        Draw("guestCustomF1");yield return null;
        Call("GuestPreset",true);yield return null;yield return null;
        foreach(int id in new[]{6,7,10,11})Check(One(id) && Selected(id)==0 && Active(id)==Actors[id],"original first floor restored "+id);
        Check(Pack(Choice)==stored,"restore-all preserves every custom selection");
        Call("GuestPreset",false);yield return null;
        foreach(int id in new[]{6,7,10,11})Check(One(id)&&Selected(id)==example[id-6],"first floor resumed "+id);
        Check(File.ReadAllText(maskFile).Trim()=="63"&&!File.Exists(oldFile),"switch files unaffected");
        yield return StartCoroutine(Enter("Town_Room2F"));P.isResting=false;StatsManager.save=true;yield return null;yield return null;
        foreach(int id in new[]{8,9})yield return StartCoroutine(Looks(id));
        area=Rect.MinMaxRect(131,22,152,44);Draw("guestCustomF2");
        yield return null;Styles();Click(811,191);yield return null;yield return null;Capture(84);Call("Hide");
        Check(!Speaker && !Classic && Pack(Choice)==stored,"custom speech preference and six outfits");
        Call("GuestPreset",true);yield return null;
        Check(One(8)&&One(9)&&Active(8)==Actors[8]&&Active(9)==Actors[9] && !Speaker,"V7 preset independent of saved speech option");
        UnityEngine.Object.Destroy(panel.gameObject);yield return null;Panel.Bind(FindObjectOfType<P>());panel=FindObjectOfType<Panel>();
        Check(Classic && !Speaker && Pack(Choice)==stored,"reload keeps initial and saved custom");
        Call("GuestPreset",false);
        Flags("ImpCave2",1);yield return StartCoroutine(Enter("Town_Room"));
        var native=(GameObject)Get(panel,"nativeLia");
        Check(!Classic&&!Speaker&&native && native.activeInHierarchy && !Present(7),"original Lia takes precedence");
        var position=native.transform.position;
        Call("GuestCycle",7,1);Call("GuestCycle",7,-1);
        Check(native.activeInHierarchy && !Present(7)&&native.transform.position==position && Choice[1]==3,"changing style never changes native Lia");
        Flags("Town_Room",1,11,12,13);Flags("First",6,9);
        yield return StartCoroutine(Enter("Town_Room"));
        Check(Present(7) && Active(7)!=Actors[7] && Selected(7)==3,"Lia uses saved look after departure");
        string other=File.ReadAllText(settings);
        Call("Cycle",3,1);Call("Cycle",4,1);Call("Cycle",5,1);
        Check(Pack(Choice)==stored && File.ReadAllText(settings)==other,"original outfits do not touch guests");
        string savedLocal=File.ReadAllText(oldFile);
        Call("GuestCycle",10,1);Call("GuestCycle",8,1);Call("GuestCycle",9,1);
        Check(File.ReadAllText(oldFile)==savedLocal && Pack((int[])Get(panel,"attire"))=="0,0,0,1,1,1","guest outfits do not touch originals");
        Examples();Call("SetHouse",63,false);
        foreach(int id in order)Check(!Present(id),"all off "+id);
        File.WriteAllText(settings,"0,7,0,2,-3,1,3,4");Call("ReadGuestLooks");Check(!Classic && !Speaker && Pack(Choice)==stored,"invalid preference ignored");
        File.WriteAllText(settings,"0,1,3,1,2,4,8,999");Call("ReadGuestLooks");Check(!Speaker && Pack(Choice)==stored,"out of range ignored atomically");
        File.WriteAllText(settings,other);
        Call("SetHouse",63,true);
        UnityEngine.Object.Destroy(panel.gameObject);yield return null;Panel.Bind(FindObjectOfType<P>());panel=FindObjectOfType<Panel>();
        Check(!Classic && !Speaker && Pack(Choice)==stored && (int)Get(panel,"houseMask")==63,"new session restores six custom looks");
        yield return StartCoroutine(Enter("Town_Room2F"));
        Check(One(8)&&One(9)&&Active(8)!=Actors[8]&&Active(9)!=Actors[9],"cold upstairs with saved looks");
        yield return StartCoroutine(Enter("Town"));
        foreach(int id in order)Check(!Present(id) && Actors[id]==null && Active(id)==null,"no appearance outside mansion "+id);
        yield return StartCoroutine(Enter("Town_Room"));
        Check(One(6)&&One(7)&&One(10)&&One(11)&&Active(11)!=Actors[11],"return to custom downstairs");
        Check(SceneManager.sceneCount==1 && Camera.main!=null && soundManager.camtransform==Camera.main.transform,"main scene and camera retained");
        Log("RESULT pass="+good+" fail="+bad);Application.Quit(bad==0?0:1);
    }
}
