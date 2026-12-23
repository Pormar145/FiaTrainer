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
        active.until=Time.realtimeSinceStartup+250;
    }
    void Update() { if(Time.realtimeSinceStartup>until) { Debug.Log("[QA] TIMEOUT"); Application.Quit(2); } }
    static void Log(string v){Debug.Log("[QA] "+v);}
    void Check(bool b,string text) { Log((b?"PASS ":"FAIL ")+text); if(b) good++; else bad++; }
    object Get(object o,string k){return o.GetType().GetField(k,inst).GetValue(o);}
    void Set(object o,string k,object v){o.GetType().GetField(k,inst).SetValue(o,v);}
    object Call(string key,params object[] values) {return typeof(Panel).GetMethod(key,inst).Invoke(panel,values);}
    string Stat() {return (string)Get(panel,"status");}
    void Flags(string area,params int[] indices) {
        string[] a=new string[31]; a[0]="PickUp"; for(int i=1;i<a.Length;i++) a[i]="0";
        foreach(int n in indices) a[n+1]="1";
        File.WriteAllLines(Path.Combine(slot,area+"OnecEventData"),a);
    }
    void EnableQuests(bool late) {
        Flags("First",6); Flags("Town_Room",1,11,14,16,17); Flags("Town",0,1,11,12);
        Flags("Pantheon",0); Flags("GreatBridge",0); Flags("FishingINN2",0); Flags("Abyss",0); Flags("Beach",1);
        if(late) {
            Flags("UpTown2",3,5); Flags("ImpCave3",0,1); Flags("FishingHamlet",3); Flags("DepthsCamp",4);
        } else {
            Flags("UpTown2"); Flags("ImpCave3"); Flags("FishingHamlet"); Flags("DepthsCamp");
        }
    }
    // Compare the view to the actual scene UI before the original event removes it.
    readonly string[] nativeFrames=new string[6];
    static readonly string[] defaults={"lilyTalk0201","ninaTalk0401","elderTalk0201","katrinaTalk0201","fishPrincessTalk0103","blackGoatTalk0101"};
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
    void SaveFrames(Scene scene){
        foreach(GameObject g in scene.GetRootGameObjects()){
            foreach(var src in g.GetComponentsInChildren<TalkText>(true)){
                if(src.dialog==null || src.dialog.Length==0)continue;
                int id=Array.IndexOf(defaults,src.dialog[0]);
                if(id<0 || (id==5 && src.name!="Talk"))continue;
                nativeFrames[id]=Frame(src.text.transform.parent);
            }
        }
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
    void Trace(Scene scene,LoadSceneMode mode) {
        SaveFrames(scene);
        foreach(GameObject g in scene.GetRootGameObjects()) {
            foreach(global::Event e in g.GetComponentsInChildren<global::Event>(true)) {
                if(scene.name=="Town" && e.Manager!=null) {
                    string ep="";
                    for(Transform tp=e.transform;tp!=null;tp=tp.parent)ep=tp.name+"/"+ep;
                    if(ep.Contains("Maid") || ep.Contains("maid") || e.Target!=null && e.Target.name.Contains("Maid") || e.CreateTarget!=null && e.CreateTarget.name.Contains("Maid"))
                    Log("CHAIN "+ep+" source="+e.Manager.GetComponent<PickUpManager>().Name+"#"+e.num+" remove="+(e.Target==null?"-":e.Target.name)+" create="+(e.CreateTarget==null?"-":e.CreateTarget.name));
                }
                if(e.Target==null) continue;
                string n=e.Target.name;
                if(n=="Lily"||n=="Nina"||n=="elder"||n=="ArmorMaid"||n=="FishPrincess"||n=="BeforeAbyssDead"||n=="GoatDemon") {
                    Log("REMOVE "+scene.name+" "+n+" via "+e.Manager.GetComponent<PickUpManager>().Name+"#"+e.num+" active="+e.gameObject.activeInHierarchy+" -> "+(e.CreateTarget==null?"-":e.CreateTarget.name));
                    if(n=="ArmorMaid") foreach(SpriteRenderer sr in e.Target.GetComponentsInChildren<SpriteRenderer>(true))
                        Log("ART "+sr.name+" pos="+sr.transform.position+" enabled="+sr.enabled+" on="+sr.gameObject.activeSelf+" art="+(sr.sprite!=null?sr.sprite.name:"none")+" animation="+(sr.GetComponent<Animator>()!=null));
                }
            }
        }
    }
    void Inspect(int i,bool expected) {
        GameObject obj=GameObject.Find("FiaResident_"+i);
        Check((obj!=null)==expected,"resident "+i+" present="+(obj!=null));
        if(obj==null) return;
        int visible=0;
        foreach(SpriteRenderer sr in obj.GetComponentsInChildren<SpriteRenderer>()) {
            if(sr.enabled && sr.sprite!=null && sr.color.a>0.01f) visible++;
            Log("RES "+i+" "+sr.name+" "+(sr.sprite!=null?sr.sprite.name:"?")+" "+sr.transform.position+" enabled="+sr.enabled+" color="+sr.color);
        }
        Check(visible>0 && obj.GetComponentsInChildren<MonoBehaviour>(true).Length==0 && obj.GetComponentsInChildren<Collider2D>(true).Length==0,"visible and safe "+i);
        Call("SetOption",2<<i,false);
        Check(!obj.activeSelf,"hide "+i);
        Call("SetOption",2<<i,true);
        Check(obj.activeSelf,"restore "+i);
    }
    void Friend(Type t) {
        GameObject ally=new GameObject("allytest"), enemy=new GameObject("enemytest");
        ally.SetActive(false); enemy.SetActive(false);
        Component a=ally.AddComponent(t);
        if(t.GetField("attackmode",inst)!=null) Set(a,"attackmode",1);
        Set(a,"maxhp",123f); Set(a,"hp",123f); Set(a,"Maxstun",50f); Set(a,"stun",50f);
        enemy.tag="EnemyAtk";
        enemyAtk hit=enemy.AddComponent<enemyAtk>();
        hit.damage=999; hit.stundamage=888; hit.Fire=4;
        Collider2D col=enemy.AddComponent<BoxCollider2D>();
        MethodInfo collision=t.GetMethod("OnTriggerEnter2D",inst);
        collision.Invoke(a,new object[]{col});
        Check((float)Get(a,"hp")==123 && (float)Get(a,"stun")==50 && (float)Get(a,"fireTimes")==0,t.Name+" lethal and burn");
        Call("SetOption",1,false);
        collision.Invoke(a,new object[]{col});
        Check((float)Get(a,"hp")<0 && (float)Get(a,"fireTimes")==4,t.Name+" normal when off");
        Call("SetOption",1,true);
        Destroy(ally); Destroy(enemy);
    }
    void Fill(int idx,string v) { Set(((IList)Get(panel,"rows"))[idx],"text",v); }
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
    IEnumerator Edits() {
        Call("Show");
        Check((bool)Call("Ready"),"player ready in "+SceneManager.GetActiveScene().name);
        if(!(bool)Call("Ready")) { Call("Hide"); yield break; }
        Call("SelectPage",0);
        yield return null; yield return null;
        Check(Get(panel,"canvas")!=null && (int)Get(panel,"labelCount")>30,"menu drawn");
        Click(1414,316); Call("TypeNumber","765432");
        Click(1515,385); Check((string)Get(((IList)Get(panel,"rows"))[7],"text")=="10","step button");
        Fill(7,"77"); Fill(8,"21"); Fill(0,"235"); Fill(9,"4");
        Click(140,286); Check((int)Get(panel,"page")==0 && (bool)Get(panel,"warning"),"tab change blocked on pending edits");
        using(FileStream busy=File.Open(Path.Combine(slot,"StatsData"),FileMode.Open,FileAccess.Read,FileShare.Read)) {
            Click(1424,744);
            Check((bool)Get(panel,"warning") && P.maxhp==100 && P.money==0 && (bool)Call("Dirty"),"locked file rejected without partial edit");
        }
        Click(1424,744);
        Check(P.maxhp==235 && P.money==765432 && P.soulStone==77 && P.godSoulStone==21 && P.SpellSlotNum==4,"stats "+Stat());
        yield return null; yield return null;
        Call("SelectPage",1); Fill(5,"5"); Fill(1,"1"); Call("ApplyPage");
        Check((bool)Get(panel,"warning") && P.SoulOfOldGod!=5 && P.SkullBadge==0,"reject invalid inputs "+Stat());
        Fill(5,"3"); Fill(7,"1"); Fill(8,"1"); Fill(12,"1"); Call("ApplyPage");
        Check(P.SoulOfOldGod==3 && P.SkullBadge==1 && P.HolyBlood==1 && P.SkyKid==1,"inventory "+Stat());
        yield return null; yield return null;
        Call("SelectPage",2); Fill(0,"211"); Fill(7,"8.5"); Fill(12,"25"); Call("ApplyPage");
        Check(P.hp==211 && FindObjectOfType<P>().walkSpeed==8.5f && P.stundamage==25,"runtime "+Stat());
        Call("Refill"); Check(P.hp==235 && P.soul==P.Maxsoul && P.vit==P.maxvit,"refill");
        Call("SetOption",1920,true);
        P.hp=-5; P.soul=1; P.vit=2; P.stun=-54; P.fireTimes=3; Panel.Maintain();
        Check(P.hp==235 && P.soul==P.Maxsoul && P.vit==P.maxvit && P.stun==P.Maxstun && P.fireTimes==0,"locks");
        Call("SetOption",1920,false);
        Call("SelectPage",3); Fill(0,"333"); Fill(1,"6"); Fill(4,"18.5"); Call("ApplyPage");
        Check(P.damage==333 && P.bulletCount==6 && P.maxSpreadAngle==18.5f,"weapon "+Stat());
        Click(1420,180);
        Check((bool)Get(panel,"effects") && ((IList)Get(panel,"rows")).Count==11,"weapon effect tab");
        Fill(0,"4"); Fill(1,"2"); Fill(2,"3"); Fill(5,"2"); Fill(6,"2"); Fill(8,"2"); Click(1421,744);
        Check(P.bulletThunder==4 && P.bulletShield==2 && P.bulletFire==3 && P.Deep==2 && P.Surround==2 && P.Harvest==2,"weapon effects "+Stat());
        if(SystemInfo.graphicsDeviceType!=UnityEngine.Rendering.GraphicsDeviceType.Null) Capture(6);
        Click(1420,180);
        Fill(9,"4"); Fill(10,"2"); Click(1421,744);
        Check((bool)Get(panel,"warning") && P.bulletdurationMin!=4,"reject inverted durations");
        Click(1187,744);
        Check(!(bool)Call("Dirty"),"reset pending values");
        WeaponManager wm=FindObjectOfType<WeaponManager>();
        wm.SwitchWeapon();
        Call("SelectPage",3); Fill(0,"196"); Click(1421,744); 
        Check(P.damage==196 && wm.weapons[1].damage==196 && wm.weapons[0].damage==333,"two independent weapons");
        wm.SwitchWeapon();
        Check(P.damage==333 && P.bulletThunder==4 && P.Deep==2,"weapon swap back");
        Call("SelectPage",4); Call("GrantRune",4,2); Call("GrantRune",-1,1);
        int[] a=(int[])Call("RuneLevels");
        Check(a[4]==2 && a[0]==1 && a[27]==1,"runes "+Stat());
        yield return null; yield return null;
        if(SystemInfo.graphicsDeviceType!=UnityEngine.Rendering.GraphicsDeviceType.Null) {
            for(int i=0;i<=5;i++){
                Click(140,212+74*i);
                yield return null; yield return null;
                Check((int)Get(panel,"page")==i,"click tab "+i);
                Capture(i);
            }
        }
        Click(151,775);
        yield return null;
        Check(!Panel.BlockGameInput() && Time.timeScale>0,"unpause");
        string[] files=Directory.GetDirectories(Path.Combine(root,"FiaTrainer","Backups"));
        Check(files.Length>=1 && File.Exists(Path.Combine(files[files.Length-1],"StatsData")),"slot backup");
        Log("SAVED "+File.ReadAllLines(Path.Combine(slot,"StatsData"))[1]);
        Log("WEAPON "+File.ReadAllLines(Path.Combine(slot,"weaponData"))[1]);
        Array.Sort(files);
        string pick=files[files.Length-1];
        Check(files.Length>0 && File.ReadAllLines(Path.Combine(pick,"StatsData"))[1].Split(',')[6]=="0" &&
              File.ReadAllLines(Path.Combine(pick,"weaponData"))[1].Split(',')[5]=="10" &&
              File.ReadAllLines(Path.Combine(pick,"RuinData"))[1].Split(',')[4]=="0","backup preserves originals");
        GameObject test=new GameObject("ReadBack"); test.SetActive(false);
        StatsManager target=test.AddComponent<StatsManager>();
        P.money=0; P.maxhp=100; P.SkyKid=0; P.SkullBadge=0;
        target.LoadWeaponDataFromCSV(Path.Combine(slot,"StatsData"));
        Check(P.money==765432 && P.maxhp==235 && P.SkyKid==1 && P.SkullBadge==1,"disk stats reload");
        WeaponManager reload=test.AddComponent<WeaponManager>();
        reload.LoadWeaponDataFromCSV(Path.Combine(slot,"weaponData"));
        Check(reload.weapons.Count==2 && reload.weapons[0].thunder==4 && reload.weapons[0].deep==2 && reload.weapons[0].damage==333 && reload.weapons[1].damage==196,"disk weapons reload");
        RuinManager rr=test.AddComponent<RuinManager>();
        typeof(RuinManager).GetMethod("LoadSpellDataFromCSV",inst).Invoke(rr,new object[]{Path.Combine(slot,"RuinData")});
        Check(rr.ruins[0].PickUp[4]==2 && rr.ruins[0].PickUp[27]==1,"disk rune reload");
        Destroy(test);
        for(int i=0;i<18;i++) yield return null;
        Hpbar bars=FindObjectOfType<Hpbar>();
        Check(bars!=null && bars.HpBar.transform.localScale.x<=6.01f && P.maxhp==235,"wide HP bar display");
        Time.timeScale=0; Call("Show"); yield return null; Call("Hide"); yield return null;
        Check(Time.timeScale==0,"preserve prior game pause"); Time.timeScale=1;
        Call("SetOption",126,false); Check(GameObject.Find("FiaResident_0")==null,"all residents off");
        Call("SetOption",126,true); Check(GameObject.Find("FiaResident_0")!=null,"all residents on");
        int expected=(int)Get(panel,"options"); Set(panel,"options",0); Call("LoadOptions");
        Check((int)Get(panel,"options")==expected,"remember options");
    }
    string PlotState(){
        string[] files=Directory.GetFiles(slot);Array.Sort(files);
        string result=P.EggOfGod+"|"+P.SoulOfOldGod+"|"+P.OceanKid+"|"+P.SkyKid+"|"+P.AbyssKid+"|"+P.SkullBadge+"|"+P.Ribbon+"|"+P.HolyBlood+"|"+P.HolyHair+"|"+P.HolySword+"|"+P.Hsecene+"|"+SettingManager.gameClear+"|"+CreatePlayer.sceneName+"|"+CreatePlayer.CampFire+"|"+P.isDead+"|"+P.isStoryline+"|"+CreatePlayer.specialDead;
        foreach(string f in files)if(Path.GetFileName(f)!="StatsData" && Path.GetFileName(f)!="RuinData") result+="\n"+Path.GetFileName(f)+" "+File.ReadAllText(f);
        return result;
    }
    string ShapeState(GameObject model){
        var sb=new System.Text.StringBuilder();
        foreach(Transform t in model.GetComponentsInChildren<Transform>(true)){
            sb.Append(t.name).Append(t.gameObject.activeSelf).Append(t.localPosition.ToString("F5")).Append(t.localRotation.ToString("F5")).Append(t.localScale.ToString("F5"));
            SpriteRenderer sr=t.GetComponent<SpriteRenderer>();
            if(sr!=null)sb.Append(sr.enabled).Append(sr.sprite==null?0:sr.sprite.GetInstanceID()).Append(sr.color.ToString());
        }
        return sb.ToString();
    }
    bool InFrame(GameObject model){
        Camera cam=Camera.main;
        if(cam==null)return false;
        Plane[] planes=GeometryUtility.CalculateFrustumPlanes(cam);
        foreach(SpriteRenderer sr in model.GetComponentsInChildren<SpriteRenderer>()){
            if(sr.enabled && sr.sprite!=null && sr.color.a>0.02f && sr.sprite.name!="FiaShadow" && (cam.cullingMask & (1<<sr.gameObject.layer))!=0 && GeometryUtility.TestPlanesAABB(planes,sr.bounds))return true;
        }
        Log("OUTSIDE "+model.name+" cam="+cam.transform.position+" origin="+model.transform.position);
        return false;
    }
    bool SkinOK(GameObject model){
        foreach(MonoBehaviour m in model.GetComponentsInChildren<MonoBehaviour>(true)) {
            if(m==null || m.GetType().Name!="SpriteSkin")continue;
            SpriteRenderer sprite=m.GetComponent<SpriteRenderer>();
            if(sprite==null)return false;
            // Hidden variants haven't run SpriteSkin.Awake yet. Validate the actual drawing parts each frame.
            if(!m.isActiveAndEnabled || !sprite.enabled || sprite.sprite==null || sprite.color.a<.02f)continue;
            try {
                PropertyInfo pi=m.GetType().GetProperty("isValid",inst);
                if(pi==null || !(bool)pi.GetValue(m,null)){Log("INVALID "+model.name+" "+m.name+" "+sprite.sprite.name);return false;}
            } catch(Exception ex){Log("INVALID "+model.name+" "+m.name+" "+ex.Message);return false;}
        }
        return true;
    }
    bool SafeAnimator(GameObject model) {
        foreach(Animator a in model.GetComponentsInChildren<Animator>(true))if(a.fireEvents || a.runtimeAnimatorController!=null)return false;
        return true;
    }
    IEnumerator TestKeyPrompt(){
        var hero=FindObjectOfType<P>();
        PickUp key=null;
        foreach(var pickup in FindObjectsOfType<PickUp>())if(pickup.IsChapel2FKey){key=pickup; break;}
        Check(key!=null,"unclaimed key interaction exists");
        if(key==null)yield break;
        Vector3 saved=hero.transform.position;
        P.isResting=false;
        yield return null; yield return null;
        var point=key.transform.position;
        hero.transform.position=new Vector3(point.x,point.y,saved.z);
        yield return new WaitForSecondsRealtime(.22f);
        Check(key.text.activeInHierarchy && (int)Call("Nearest")==2 && (int)Get(panel,"nearId")==-1,"key prompt has priority over elder");
        Call("Approach",true,false,false);
        Check(!(bool)Get(panel,"open"),"A cannot start dialogue over side key");
        Call("Approach",false,true,false);
        yield return null;yield return null;
        Check((int)Get(panel,"chatId")==2 && key!=null && key.gameObject.activeInHierarchy,"dedicated conversation leaves key untouched");
        Call("Hide");yield return null;
        Check(key!=null && key.text.activeInHierarchy && key.text.GetComponent<Canvas>().enabled,"key available after leaving conversation");
        hero.transform.position=saved;
        yield return new WaitForSecondsRealtime(.14f);
    }
    IEnumerator TestVisitor(int id){
        P hero=FindObjectOfType<P>();
        GameObject f=((GameObject[])Get(panel,"figures"))[id];
        if(f==null){Check(false,"missing original "+id); yield break;}
        Vector3 saved=hero.transform.position; hero.transform.position=new Vector3(f.transform.position.x+(id==3?-3f:id==2?1.3f:-1.4f),f.transform.position.y,saved.z);
        string before=PlotState();
        Transform camera=soundManager.camtransform;
        GameObject sound=soundManager.soundST;
        int mapId=SceneManager.GetActiveScene().handle;
        P.isResting=true;
        Check((int)Call("Nearest")==-1,"no interaction while resting "+id);
        P.isResting=false;
        P.isStoryline=true;
        Check((int)Call("Nearest")==-1,"no interaction during story "+id);
        P.isStoryline=false;
        Check((int)Call("Nearest")==id,"nearest "+id);
        object view=((Array)Get(panel,"speech")).GetValue(id);
        Check(view!=null,"original UI available "+id);
        if(view==null){hero.transform.position=saved;yield break;}
        GameObject anchor=(GameObject)Get(view,"root");
        GameObject button=(GameObject)Get(view,"button");
        GameObject message=(GameObject)Get(view,"box");
        var label=message.GetComponentInChildren<TMPro.TextMeshProUGUI>(true);
        var sets=(string[][])Get(view,"dialogs");
        Check(sets.Length==new int[]{2,4,4,4,2,2}[id] && sets[0][0]==defaults[id],"repeat and intact original topics "+id);
        Check(anchor.scene==f.scene && anchor.GetComponentsInChildren<TalkText>(true).Length==0 &&
            anchor.GetComponentsInChildren<global::Event>(true).Length==0 && anchor.GetComponentsInChildren<Collider2D>(true).Length==0 &&
            anchor.GetComponentsInChildren<Shop>(true).Length==0,"visual-only dialogue canvas "+id);
        Check(nativeFrames[id]==Frame(button.transform.parent),"native layout, art, opacity, alignment and font "+id);
        float limit=0;
        Call("Approach",false,false,true);
        Check((int)Get(panel,"chatId")==id && (bool)Get(panel,"shopping") && Time.timeScale==0,"direct trade shortcut "+id);
        Call("Hide");
        yield return new WaitForSecondsRealtime(.2f);
        Check(button.activeInHierarchy && !message.activeInHierarchy && IsHidden(),"prompt only "+id);
        string prompt="";
        foreach(var txt in button.GetComponentsInChildren<TMPro.TextMeshProUGUI>())prompt+=txt.text;
        Check(prompt=="A对话","localized interaction label "+id+" "+prompt);
        if(id==1){
            if(button.activeInHierarchy)Shot(button,"promptNina");
            for(int k=0;k<3;k++){
                Call("RouteKeys",k==0,k==1,false,k==2);
                yield return null;yield return null;
                Check((bool)Get(panel,"open") && !anchor.activeInHierarchy && (int)Get(panel,"chatId")==-1,"hide prompt for F"+(k+6));
                Call("RouteKeys",false,false,true,false);
                yield return null;yield return null;
                Check(!(bool)Get(panel,"open") && button.activeInHierarchy,"restore prompt after F"+(k+6));
            }
        }
        if(id==0 && button.activeInHierarchy)Shot(button,"promptLily");
        if(!button.activeInHierarchy){
            foreach(GameObject v in (IList)Get(panel,"nativePrompts"))if(v!=null && v.activeInHierarchy)Log("overlap "+id+" "+v.transform.parent.name+" "+v.name);
        }
        Call("Approach",true,false,false);
        yield return null;yield return null;
        Check((int)Get(panel,"chatId")==id && (bool)Get(panel,"open") && Time.timeScale==0 && Panel.BlockGameInput(),"A starts dialogue "+id);
        if((int)Get(panel,"chatId")!=id){hero.transform.position=saved;Call("Hide");yield break;}
        Check(message.activeInHierarchy && !button.activeInHierarchy && IsHidden(),"native dialogue only "+id);
        Check(InFrame(f),"default in game camera "+id);
        if(id==0){
            bool other=false;
            foreach(Campfire camp in FindObjectsOfType<Campfire>())if(camp.textLeave!=null && camp.textLeave.activeInHierarchy)other=true;
            Check(!other,"Lily dialogue clear of camp exit label");
            Shot(message,"dialogLily");
        }
        if(id==1)Shot(message,"dialogNina");
        var table=UnityEngine.Localization.Settings.LocalizationSettings.StringDatabase.GetTableAsync(
            (UnityEngine.Localization.Tables.TableReference)new Guid("c688987e-ca28-7404-f9d2-33472a16e036"),
            UnityEngine.Localization.Settings.LocalizationSettings.SelectedLocale);
        yield return table;
        Check(table.IsValid() && table.Result!=null,"localization data "+id);
        if(table.IsValid() && table.Result!=null) {
            for(int select=0;select<sets.Length;select++){
                Call("SetTopic",select);
                string[] dialogue=sets[select];
                for(int line=0;line<dialogue.Length;line++){
                    yield return null;yield return null;
                    string key=dialogue[line];
                    var original=table.Result.GetEntry(key);
                    bool match=original!=null && !string.IsNullOrEmpty(label.text) && original.LocalizedValue==label.text;
                    if(!match)Log("unexpected text "+key+" actual="+label.text+" expected="+(original==null?"missing":original.LocalizedValue));
                    Check(match && (string)Get(view,"key")==key && message.activeInHierarchy && !button.activeInHierarchy && IsHidden(),"original line "+key+" topic "+select);
                    if(line+1<dialogue.Length)Call("NextLine");
                }
            }
        }
        Call("SetTopic",0);
        Call("NextLine");
        if(sets[0].Length>1)Check((int)Get(panel,"lineIndex")==1,"advance repeat topic "+id);
        for(int guard=0;guard<24 && (int)Get(panel,"chatId")>=0;guard++)Call("NextLine");
        Check(!anchor.activeInHierarchy && !(bool)Get(panel,"open"),"dismiss native text on last line "+id);
        Call("Approach",false,true,false);
        yield return null;yield return null;
        Check(message.activeInHierarchy && (string)Get(view,"key")==defaults[id] && (int)Get(panel,"lineIndex")==0,"E reopens daily dialogue at start "+id);
        Call("SetTopic",-1);
        Check((int)Get(panel,"topic")==sets.Length-1,"previous topic "+id);
        Call("SetTopic",1);
        Check((int)Get(panel,"topic")==1,"next topic "+id);
        Call("StoreView",true); yield return null;yield return null;
        Check(!anchor.activeInHierarchy && !IsHidden(),"shop hides dialogue "+id);
        Check((bool)Get(panel,"shopping") && (int)Call("ShopSize")== (id==1?9:4),"open shop "+id);
        float start=P.money;
        int stones=P.soulStone, rare=P.godSoulStone;
        if(SystemInfo.graphicsDeviceType!=UnityEngine.Rendering.GraphicsDeviceType.Null && id==1)Capture(8);
        float row=(id==1?13:100)+135;
        Click(823,row);
        Check(P.money==start-100 && P.soulStone==stones+1,"buy "+id+" "+Stat());
        Click(823,row+84);
        Check(P.money==start-50 && P.soulStone==stones,"sell "+id);
        Call("Purchase",1); Call("Purchase",3);
        Check(P.money==start-200 && P.godSoulStone==rare,"rare trade "+id);
        if(id==1) {
            int badge=P.SkullBadge;
            float m=P.money;
            Call("Purchase",8);
            Check(P.SkullBadge==badge && P.money==m && (bool)Get(panel,"warning"),"badge remains protected");
            Call("Purchase",4);Check(P.money==m && (bool)Get(panel,"warning"),"no repeated rune charges");
            int[] rr=(int[])Call("RuneLevels");
            rr[25]=rr[27]=rr[26]=0;
            Call("Purchase",4); Call("Purchase",5); Call("Purchase",6);
            Check(rr[25]==1 && rr[26]==1 && rr[27]==1 && P.money==m-1600,"three rune purchases");
            float hp=P.maxhp,lv=P.HpLevel;
            Call("Purchase",7);
            Check(P.maxhp==hp+15 && P.HpLevel==lv+1 && P.money==m-1800,"health boost");
        }
        float value=P.money;
        P.soulStone=9999;Call("Purchase",0);
        Check(P.money==value && P.soulStone==9999 && (bool)Get(panel,"warning"),"cannot overflow material "+id);
        P.soulStone=stones; P.money=9999999; Call("Purchase",2);
        Check(P.money==9999999 && P.soulStone==stones && (bool)Get(panel,"warning"),"cannot overflow money "+id);
        P.money=value;
        if(id==1){
            using(var file=File.Open(Path.Combine(slot,"StatsData"),FileMode.Open,FileAccess.Read,FileShare.Read)) {
                Call("Purchase",0);
                Check(P.money==value && P.soulStone==stones && (bool)Get(panel,"warning"),"locked trade has no partial effect");
            }
        }
        P.money=0;
        Call("Purchase",0);
        Check(P.money==0 && P.soulStone==stones && (bool)Get(panel,"warning"),"low funds "+id);
        P.money=value; P.soulStone=0; Call("Purchase",2);
        Check(P.money==value && P.soulStone==0 && (bool)Get(panel,"warning"),"zero stock "+id);
        P.soulStone=stones;
        yield return null; yield return null;
        string[] disk=File.ReadAllLines(Path.Combine(slot,"StatsData"))[1].Split(',');
        Check(float.Parse(disk[6])==P.money && int.Parse(disk[8])==P.soulStone,"trade written "+id);
        Click(689,(id==1?13:100)+205+(id==1?9:4)*42-35);
        yield return null;yield return null;
        Check(!(bool)Get(panel,"shopping") && message.activeInHierarchy && !button.activeInHierarchy && IsHidden() && (string)Get(view,"key")==sets[1][0],"shop return to same conversation "+id);
        int max=20;
        while((int)Get(panel,"chatId")>=0 && max-->0) Call("NextLine");
        Check(!(bool)Get(panel,"open") && Time.timeScale>0,"talk end "+id);
        if(id==0 || id==2 || id==3){
            float dx=id==0?1.6f:id==2?-1.4f:0;
            hero.transform.position=new Vector3(f.transform.position.x+dx,f.transform.position.y,saved.z);
            yield return new WaitForSecondsRealtime(.25f);
            Canvas competing=null;
            foreach(GameObject g in (IList)Get(panel,"nativePrompts")) {
                if(g==null || !g.activeInHierarchy)continue;
                competing=g.GetComponentInParent<Canvas>();
                if(competing!=null)break;
            }
            Check(competing!=null && competing.enabled && !anchor.activeInHierarchy,"native action priority "+id);
            Call("Approach",true,false,false);
            Check((int)Get(panel,"chatId")==-1 && !(bool)Get(panel,"open"),"A remains available to game "+id);
            Call("Approach",false,true,false);
            yield return null;yield return null;
            Check(message.activeInHierarchy && competing!=null && !competing.enabled,"E opens dialogue without competing hint "+id);
            Call("Hide");
            Check(competing!=null && competing.enabled && !anchor.activeInHierarchy,"restore native action "+id);
        }

        hero.transform.position=saved;
        yield return null;
        Check(before==PlotState(),"all story flags unchanged by chat and trading "+id);
        Call("Show");Call("SelectPage",5);
        Click(691,681); yield return null;
        Check((bool)Get(panel,"stylesPage"),"show appearance settings "+id);
        if(id==0){
            Click(625,147);
            Check((bool)Get(panel,"noChat") && (int)Call("Nearest")==-1,"dialogue toggle off");
            Click(625,147);
            if(SystemInfo.graphicsDeviceType!=UnityEngine.Rendering.GraphicsDeviceType.Null) Capture(9);
        }
        hero.transform.position=new Vector3(f.transform.position.x+1,f.transform.position.y,saved.z);
        int options=((Array)((Array)Get(panel,"looks")).GetValue(id)).Length;
        for(int k=1;k<options;k++){
            Click(683,235+50*id);
            limit=Time.realtimeSinceStartup+15;
            while((bool)Get(panel,"loadingArt") && Time.realtimeSinceStartup<limit) yield return null;
            yield return null; yield return null;
            if(id==0 && k==1)Check(Time.timeScale==0 && (bool)Get(panel,"artReady") && !(bool)Get(panel,"activating") && !SceneManager.GetSceneByName("BonusRoom").isLoaded,"art ready on first change in pause");
            int number=((int[])Get(panel,"shown"))[id];
            GameObject model=((GameObject[])Get(panel,"models"))[id];
            Check(number==k && model!=null && model.activeInHierarchy && !f.activeSelf,"active style "+id+"."+k);
            if(model==null)continue;
            bool safe=true;
            foreach(MonoBehaviour b in model.GetComponentsInChildren<MonoBehaviour>(true))if(b!=null && b.GetType().FullName!="UnityEngine.U2D.Animation.SpriteSkin")safe=false;
            Check(safe && model.GetComponentsInChildren<Collider2D>(true).Length==0 && SafeAnimator(model) && model.GetComponentsInChildren<Collider>(true).Length==0,"no event receivers "+id+"."+k);
            object entry=((Array)((Array)Get(panel,"looks")).GetValue(id)).GetValue(k);
            AnimationClip clip=(AnimationClip)Get(entry,"clip");
            GameObject bind=((GameObject[])Get(panel,"animNodes"))[id];
            int framesOk=0; int minN=999;
            string origin=null;bool moving=false,skinOk=true;
            for(int t=0;t<4;t++){
                if(clip!=null)clip.SampleAnimation(bind,clip.length*0.23f*t);
                skinOk=SkinOK(model) && skinOk;
                string now=ShapeState(model);
                if(origin==null)origin=now;
                if(now!=origin)moving=true;
                int visible=0;
                foreach(SpriteRenderer art in model.GetComponentsInChildren<SpriteRenderer>())if(art.sprite!=null && art.color.a>0.02f && art.enabled && art.sprite.name!="FiaShadow")visible++;
                if(visible>0)framesOk++;
                minN=Math.Min(minN,visible);
            }
            if(id==5 && k==5) {
                bool solo=true;
                foreach(Transform child in model.GetComponentsInChildren<Transform>(true)) if(child.name.Contains("FiaH"))solo=false;
                Check(solo,"goat has no paired actor");
            }
            Check(InFrame(model),"custom in game camera "+id+"."+k);
            Check(skinOk,"valid sprite bindings "+id+"."+k);
            if(clip!=null && clip.length>0.01f && !(bool)Get(entry,"still")) Check(moving,"animation changes over time "+id+"."+k);
            if(clip!=null && clip.length>0.01f) Log("MOTION "+id+"."+k+" moving="+moving+" length="+clip.length);
            Log("VIS "+id+"."+k+" sprites="+minN+" frames="+framesOk+" clip="+(clip==null?"still":clip.name));
            Check(framesOk==4,"visible all frames "+id+"."+k);
        }
        Check(camera!=null && soundManager.camtransform==camera && soundManager.soundST==sound && SceneManager.GetActiveScene().handle==mapId && !SceneManager.GetSceneByName("BonusRoom").isLoaded,"same scene and audio "+id);
        Check(before==PlotState(),"all story flags unchanged by appearance "+id);
        if(options>1) {
            Call("ReadStyles");Check(((int[])Get(panel,"attire"))[id]==options-1,"appearance saved "+id);
            Call("Hide");hero.transform.position=new Vector3(f.transform.position.x+1,f.transform.position.y,saved.z);
            Call("StartTalk",id);
            yield return null;yield return null;
            Check((int)Get(panel,"chatId")==id && message.activeInHierarchy && IsHidden() && (string)Get(view,"key")==defaults[id],"can talk with alternate model "+id);
            yield return null; yield return null;
            Call("Hide"); hero.transform.position=saved;
            GameObject actor=((GameObject[])Get(panel,"models"))[id];
            string liveA=ShapeState(actor);
            float t0=((float[])Get(panel,"elapsed"))[id];
            bool changed=false;
            // Sprites can hold a cel for more than a quarter second. Observe a complete cycle or stop on movement.
            float duration=((AnimationClip)Get(((Array)((Array)Get(panel,"looks")).GetValue(id)).GetValue(options-1),"clip")).length;
            float end=Time.time+duration+0.2f;
            while(!changed && Time.time<end){
                yield return new WaitForSeconds(0.061f);
                changed=ShapeState(actor)!=liveA;
            }
            float t1=((float[])Get(panel,"elapsed"))[id];
            Log("LIVE "+id+" from="+t0+" to="+t1+" changed="+changed);
            Check(changed && Math.Abs(t1-t0)>.0001f,"motion after closing menu "+id);
            Check(before==PlotState(),"same events after unpaused animation "+id);
            Call("Show");Call("SelectPage",5); Click(691,681);
            Click(850,235+50*id); yield return null;
            Check(f.activeSelf && ((int[])Get(panel,"attire"))[id]==0,"restore default "+id);
        }
        Call("Hide"); hero.transform.position=saved;
        yield return null;
    }
    bool darkFrame;
    int observedLights, activationRenders;
    bool forceRendering;
    void LateUpdate(){
        if(panel==null || !forceRendering || !(bool)Get(panel,"activating"))return;
        Camera cam=Camera.main;
        if(cam==null || cam.gameObject.scene.name!="Town_Room")return;
        RenderTexture save=RenderTexture.active, old=cam.targetTexture;
        RenderTexture temp=RenderTexture.GetTemporary(256,144,24);
        try {
            cam.targetTexture=temp;
            cam.Render();
        } finally {
            cam.targetTexture=old;
            RenderTexture.active=save;
            RenderTexture.ReleaseTemporary(temp);
        }
    }
    void CheckLightFrame(ScriptableRenderContext context,Camera cam){
        if(cam==null || cam.gameObject.scene.name!="Town_Room") return;
        observedLights++;
        if((bool)Get(panel,"activating"))activationRenders++;
        bool visible=false;
        foreach(Light2D lamp in FindObjectsOfType<Light2D>()){
            if(lamp.lightType==Light2D.LightType.Global && lamp.gameObject.scene==cam.gameObject.scene && lamp.isActiveAndEnabled)visible=true;
        }
        if(!visible)darkFrame=true;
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
        SceneManager.sceneLoaded+=Trace;
        Directory.CreateDirectory(slot); P.SaveDataNum=1; CreatePlayer.CampFire=0;
        foreach(SaveSlot x in Resources.FindObjectsOfTypeAll<SaveSlot>()) Log("SLOT "+x.Num);
        Check((int)Get(panel,"options")==1,"default friend protection only");
        Call("Show");
        Check(Time.timeScale==0 && Panel.BlockGameInput(),"pause");
        yield return null; yield return null;
        Check((int)Get(panel,"page")==5 && Get(panel,"canvas")!=null,"title opens options page");
        Click(452,254);
        Check(((int)Get(panel,"options") & 1)==0,"friend switch off via overlay");
        Click(452,254);
        Click(1210,681);
        Check(((int)Get(panel,"options") & 127)==127,"all residents on via overlay");
        Call("Hide");
        yield return null;
        Friend(typeof(FriendAI)); Friend(typeof(FriendAI_2)); Friend(typeof(FriendAI_3));
        EnableQuests(false);
        Flags("Town_Room",1,11,16,17);
        foreach(string level in new string[]{"Town_Room","Town","FishingHamlet","DepthsCamp"}) {
            SceneManager.LoadScene(level);
            yield return null; yield return null;
            yield return new WaitForSeconds(1.7f);
            for(int i=0;i<6;i++) if(GameObject.Find("FiaResident_"+i)!=null) Check(false,"early duplicate "+i);
            Check(GameObject.Find("FiaResident_0")==null && GameObject.Find("FiaResident_3")==null,"no early copies in "+level);
        }
        EnableQuests(true);
        forceRendering=true;
        RenderPipelineManager.beginCameraRendering+=CheckLightFrame;
        // Recreate loading a saved outfit when no templates have been built and the game is not paused.
        Call("Cycle",0,1); Call("Cycle",1,1);
        Call("ReadStyles");
        Check(!(bool)Get(panel,"artReady") && !(bool)Get(panel,"loadingArt"),"postpone art until residents appear");
        SceneManager.LoadScene("Town_Room");
        yield return null;yield return null;yield return new WaitForSeconds(1.8f);
        float deadline=Time.realtimeSinceStartup+20;
        while((bool)Get(panel,"loadingArt") && Time.realtimeSinceStartup<deadline)yield return null;
        forceRendering=false;
        RenderPipelineManager.beginCameraRendering-=CheckLightFrame;
        bool relit=false;
        foreach(Light2D lamp in FindObjectsOfType<Light2D>()) if(lamp.lightType==Light2D.LightType.Global && lamp.gameObject.scene.name=="Town_Room" && lamp.isActiveAndEnabled)relit=true;
        Check(activationRenders>0,"camera rendered during activation "+activationRenders);
        Check(relit && !darkFrame && !(bool)Get(panel,"activating") && ((IList)Get(panel,"mapLights")).Count==0,"original global lights restored for all renders count="+observedLights);
        Check(GameObject.Find("FiaPose_0")!=null && GameObject.Find("FiaPose_1")!=null && GameObject.Find("FiaResident_2")!=null && Time.timeScale>0 && !SceneManager.GetSceneByName("BonusRoom").isLoaded,"cold cache multiple saved outfits");
        Check(Camera.main!=null && soundManager.camtransform==Camera.main.transform && GameObject.Find("Item_PickUp (4)")!=null,"cold cache leaves camera audio and key in place");
        Call("Cycle",0,0);Call("Cycle",1,0);
        yield return null;
        // Restart the helper to repeat the same asset load again, this time while the menu is paused.
        UnityEngine.Object.Destroy(panel.gameObject);
        yield return null;
        Panel.Bind(FindObjectOfType<P>()); panel=FindObjectOfType<Panel>();
        Check(panel!=null && (P)Get(panel,"player")!=null && (int)Get(panel,"options")==127 && !(bool)Get(panel,"artReady"),"new instance reads preferences");
        foreach(string s in new string[]{"Town_Room","Town","FishingHamlet","DepthsCamp"}) {
            Log("loading "+s);
            SceneManager.LoadScene(s);
            yield return null; yield return null;
            yield return new WaitForSeconds(1.8f);
            if(s=="Town_Room") {
                foreach(RuinInfomation r in Resources.FindObjectsOfTypeAll<RuinInfomation>()) if(r.gameObject.scene.IsValid()) Log("RUNEID "+string.Join(",",r.RuinName));
                foreach(SaveSlot x in Resources.FindObjectsOfTypeAll<SaveSlot>()) Log("SLOT "+x.Num);
                Check(GameObject.Find("Item_PickUp (4)")!=null,"Elder replacement key still active");
                Inspect(0,true); Inspect(1,true); Inspect(2,true);
                yield return StartCoroutine(Edits());
                yield return StartCoroutine(TestKeyPrompt());
            } else if(s=="Town") {
                Inspect(3,true);
                foreach(Transform q in Resources.FindObjectsOfTypeAll<Transform>()) if(q.gameObject.scene.name=="Town" && (q.name=="ArmorMaid" || q.name=="noMaid" || q.name=="DoubleCheck" || q.name=="Maid" || q.name=="bowEvent")) Log("STATE "+q.name+" active="+q.gameObject.activeInHierarchy+" position="+q.position+" ports="+q.GetComponentsInChildren<TeleportInScene>().Length);
                Log("Ribbon="+P.Ribbon);
                Check(GameObject.Find("noMaid")!=null,"maid replacement entrance exists");
                int pickups=0;
                foreach(PickUp pu in FindObjectsOfType<PickUp>()) if(pu.IsRibbon2) pickups++;
                Check(pickups==1,"original paired ribbon still obtainable");
                
                Check(P.money==765432 && P.SkullBadge==1 && P.SkyKid==1 && P.maxhp==235,"stats across maps");
            } else if(s=="FishingHamlet") Inspect(4,true);
            else Inspect(5,true);
        }
        Flags("Town_Room",1,11,14,15,16,17,18);
        Flags("UpTown2",3,4,5,6); Flags("FishingHamlet",3,4); Flags("DepthsCamp",4,5);
        Flags("Town",0,1,11,12,13,14);
        foreach(string level in new string[]{"Town_Room","Town","FishingHamlet","DepthsCamp"}) {
            SceneManager.LoadScene(level);
            yield return null; yield return null;
            yield return new WaitForSeconds(1.7f);
            int total=0;
            foreach(Transform v in Resources.FindObjectsOfTypeAll<Transform>()) if(v.gameObject.scene.name==level && v.name.StartsWith("FiaResident_") && v.gameObject.activeInHierarchy)total++;
            Check(total==(level=="Town_Room"?3:1),"collected rewards still have exactly one copy per resident in "+level+" total="+total);
            int rewards=0;
            foreach(PickUp q in FindObjectsOfType<PickUp>()) if(q.IsRibbon2 || q.IsChapel2FKey || q.IsOceanKid || q.IsAbyssKid) rewards++;
            Check(rewards==0,"no repeated key or reward in "+level);
            // Leave the spawn camp before moving. Campfire.Update hides X only during contact.
            P.isResting=false;
            yield return null;yield return null;
            bool campClosed=true;
            foreach(Campfire camp in FindObjectsOfType<Campfire>())if(camp.textLeave!=null && camp.textLeave.activeInHierarchy)campClosed=false;
            Check(campClosed,"no stale rest prompt in "+level);
            if(level=="Town_Room") {for(int j=0;j<3;j++) yield return StartCoroutine(TestVisitor(j));}
            if(level=="Town")yield return StartCoroutine(TestVisitor(3));
            if(level=="FishingHamlet")yield return StartCoroutine(TestVisitor(4));
            if(level=="DepthsCamp")yield return StartCoroutine(TestVisitor(5));
        }
        P.OceanKid=1; P.SkyKid=1; P.AbyssKid=1;
        P.SaveDataNum=1; P.money=12345; StatsManager.save=true;
        yield return null; yield return null;
        Call("Cycle",0,2); Call("Cycle",1,-1);
        SceneManager.LoadScene("Town_Room");
        yield return null; yield return null; yield return new WaitForSeconds(1.8f);
        Check(GameObject.Find("FiaPose_0")!=null && GameObject.Find("FiaPose_1")!=null && GameObject.Find("FiaResident_2")!=null,"saved styles restored on scene load");
        GameObject nina=((GameObject[])Get(panel,"figures"))[1];
        FindObjectOfType<P>().transform.position=nina.transform.position+Vector3.right;
        string completed=PlotState();
        P.isResting=false;
        Call("StartTalk",1);Call("StoreView",true); Call("Purchase",0);
        yield return null; yield return null;
        Check(P.money==12245 && P.OceanKid==1 && P.SkyKid==1 && P.AbyssKid==1 && completed==PlotState(),"full three-child ending path preserved");
        Call("Hide");
        Call("SetOption",126,false);
        Check(GameObject.Find("FiaPose_1")==null && GameObject.Find("FiaResident_1")==null && GameObject.Find("FiaSpeech_1")==null,"no leftovers when toggled off");
        Call("SetOption",126,true);
        Check(GameObject.Find("FiaPose_1")!=null && GameObject.Find("FiaResident_1")==null,"restore selected look once");
        Call("Cycle",0,0);Call("Cycle",1,0);
        SceneManager.LoadScene("BonusRoom");
        yield return null; yield return null;yield return new WaitForSeconds(.5f);
        Check(SceneManager.GetActiveScene().name=="BonusRoom" && Camera.main!=null && Camera.main.transform==soundManager.camtransform && FindObjectOfType<BonusManager>()!=null && GameObject.Find("Canvas")!=null && GameObject.Find("Light")!=null,"original gallery still opens normally");
        Log("COMPLETE "+good+" passed "+bad+" failed");
        Application.Quit(bad==0?0:1);
    }
}