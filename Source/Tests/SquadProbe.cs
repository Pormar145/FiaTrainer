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
        Application.targetFrameRate=100;
        active.until=Time.realtimeSinceStartup+210;
    }
    void Update(){if(Time.realtimeSinceStartup>until) {Log("timeout");Application.Quit(2);}}
    static void Log(string info){Debug.Log("[SUMMON] "+info);}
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
    void Shot(string file,Vector3 focus,int w,int h,int side,int top){
        var cam=Camera.main;
        var old=cam.targetTexture;
        var origin=cam.transform.position;
        var activeTex=RenderTexture.active;
        var rt=RenderTexture.GetTemporary(w,h,24,RenderTextureFormat.ARGB32);
        try {
            cam.targetTexture=rt;
            cam.transform.position=new Vector3(focus.x,focus.y,origin.z);
            Canvas.ForceUpdateCanvases();
            cam.Render();
            RenderTexture.active=rt;
            int sx=side>0?side:w,sy=top>0?top:h;
            var im=new Texture2D(sx,sy,TextureFormat.RGB24,false);
            im.ReadPixels(new Rect((w-sx)/2,(h-sy)/2,sx,sy),0,0);
            im.Apply();
            File.WriteAllBytes(Path.Combine(dir,file+".png"),im.EncodeToPNG());
            Destroy(im);
        } finally {
            cam.targetTexture=old;
            cam.transform.position=origin;
            RenderTexture.active=activeTex;
            RenderTexture.ReleaseTemporary(rt);
        }
    }
    IEnumerator Enter(string area){
        CreatePlayer.sceneName=area;CreatePlayer.CampFire=0;
        SceneManager.LoadScene(area);
        yield return null;yield return null;
        yield return new WaitForSecondsRealtime(1.35f);
        yield return null;
    }

    static bool fKey,sKey,xKey;
    static int liftedFrame;
    static float horizontal,vertical=0;
    public static bool Lift(KeyCode key){return key==KeyCode.X && Time.frameCount==liftedFrame;}
    static void StopRun(){xKey=false;liftedFrame=Time.frameCount+1;}
    Vector2 Feet(int i){return Brain(i).transform.position;}
    Vector3 Floor(Vector2 v){return new Vector3(v.x,v.y,v.y);}
    void Place(int i,Vector2 v){Brain(i).transform.position=Floor(v);}
    bool Active(int id){return Phase(id)=="Fighting" && (bool)Get(Brain(id),"showUp");}
    bool Silent(int i){return Active(i) && !Playing(i,"ShowUp") && !Playing(i,"show") && Get(Ally(i),"light")==null && Get(Ally(i),"glints")==null && Get(Ally(i),"halo")==null &&
        (GameObject)Get(Ally(i),"burst")==null && (bool)Get(Ally(i),"quiet");}
    BoxCollider2D Obstacle(Vector2 pos,Vector2 size){
        GameObject wall=new GameObject("fixture obstacle");
        wall.layer=8;wall.tag="block";wall.transform.position=Floor(pos);
        var box=wall.AddComponent<BoxCollider2D>();box.size=size;
        Physics2D.SyncTransforms();return box;
    }
    static KeyCode tap;
    static int tapFrame;
    static void Tap(KeyCode key){tap=key;tapFrame=Time.frameCount+1;}
    public static bool Press(KeyCode key){return tap==key && tapFrame==Time.frameCount;}
    public static bool Held(KeyCode key){return (key==KeyCode.X && xKey) || (key==KeyCode.F && fKey) || (key==KeyCode.S && sKey) || Press(key);}
    public static float Axis(string k){if(horizontal!=0 || vertical!=0)return k=="Vertical"?vertical:horizontal; return Press(KeyCode.UpArrow) && k=="Vertical"?1:
        k=="Horizontal"?(Press(KeyCode.LeftArrow)?-1:Press(KeyCode.RightArrow)?1:0):0;}
    void Set(object obj,string key,object value){obj.GetType().GetField(key,inst).SetValue(obj,value);}
    object Ally(int id){return ((Array)Get(panel,"party")).GetValue(id);}
    string Phase(int id){return Get(Ally(id),"phase").ToString();}
    GameObject Unit(int id){return (GameObject)Get(Ally(id),"unit");}
    Animator Actor(int id){return (Animator)Get(Ally(id),"actor");}
    string Info(int id){
        object a=Ally(id);
        var actor=Actor(id);var brain=(MonoBehaviour)Get(a,"brain");
        string state="";
        if(actor!=null && actor.gameObject.activeInHierarchy){
            foreach(var clip in actor.GetCurrentAnimatorClipInfo(0))state+=clip.clip.name;
            state+="@"+actor.GetCurrentAnimatorStateInfo(0).normalizedTime;
        }
        return id+" "+Phase(id)+" "+state+" hp="+Get(a,"hp")+" pos="+(brain==null?"-":brain.transform.position.ToString())+
            " vitality="+P.hp+" soul="+P.soul+" prayer="+P.ishealing;
    }
    void Check(bool ok,string message){
        if(!ok){Log("FAIL "+message);throw new Exception("check failed: "+message);}
        Log("PASS "+message);
    }
    bool Close(float a,float b){return Mathf.Abs(a-b)<.001f;}
    IEnumerator Release(){
        fKey=false;sKey=false;yield return null;yield return null;
    }
    IEnumerator Pick(KeyCode arrow){
        fKey=true;yield return null;Tap(arrow);yield return null;
        yield return StartCoroutine(Release());
    }
    IEnumerator WaitFor(float target){
        while(Time.time<target)yield return null;
        yield return null;
    }
    object Call(string method,params object[] args){
        return typeof(Panel).GetMethod(method,inst).Invoke(panel,args);
    }
    MonoBehaviour Brain(int id){return (MonoBehaviour)Get(Ally(id),"brain");}
    bool Playing(int id,string state){return Actor(id)!=null && Actor(id).GetCurrentAnimatorStateInfo(0).IsName(state);}
    static Component watched;
    static int aims;
    public static Vector3 ObserveAim(Vector3 dest,Component enemy){
        if(watched!=null && watched==enemy && active!=null){
            for(int i=0;i<3;i++)if(active.Brain(i)!=null && active.Brain(i).transform.position==dest){
                if(aims++==0)Log("Knife imp aimed at "+i+" "+dest+" hp="+GetHealth(enemy));
                break;
            }
        }
        return dest;
    }
    static object GetHealth(Component e){return active.Get(e,"hp");}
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
        string last=null;
        while((bool)Get(panel,"cachingSummons")){
            string now=(string)Get(panel,"summonSource");
            if(last!=now)Log("cache "+now+" t="+Time.realtimeSinceStartup+" title="+SceneManager.GetActiveScene().name);
            last=now;yield return null;
        }
        var menu=(GameObject)Get(panel,"prayerMenu");
        foreach(GameObject src in (GameObject[])Get(panel,"summonTemplates"))Log("template "+src);
        Check(menu!=null && SceneManager.sceneCount==1,"menu and isolated sources");
        foreach(GameObject src in (GameObject[])Get(panel,"summonTemplates")){
            Check(src!=null && !src.activeInHierarchy && src.GetComponentInChildren<global::Event>(true)==null &&
                src.GetComponentInChildren<TalkText>(true)==null && src.GetComponentInChildren<SaveFps>(true)==null,"combat template only "+src);
        }
        AudioListener.volume=0;
        Flags("First",6);Flags("Town_Room",1);Flags("Town",0,1);
        yield return StartCoroutine(Enter("Town"));
        var player=FindObjectOfType<P>();var ani=(Animator)Get(player,"animator");
        Vector3 pt=new Vector3(108.35f,-77.45f,-77.45f);
        P.isResting=false;P.ishealing=false;P.isStoryline=false;
        player.transform.position=pt;
        foreach(var can in FindObjectsOfType<Canvas>())if(can.renderMode==RenderMode.WorldSpace&&PathOf(can.transform).Contains("LifeLight/"))can.gameObject.SetActive(false);
        Set(panel,"options",0);
        yield return null;yield return new WaitForSeconds(.45f);
        Log("PLAYER "+player.transform.position+" hp="+P.hp+" cap="+P.maxhp+" S="+player.healKey+" rest="+P.isResting+" story="+P.isStoryline+" slot="+P.SaveDataNum+" timer="+P.healspeed+" ui="+UIManager.isPaused+" chat="+Get(panel,"chatId"));
        P.maxhp=120;P.hp=51;P.Maxsoul=100;P.soul=100;
        Vector3 focus=pt+new Vector3(3.43f,1.55f,0);
        foreach(KeyCode arrow in new[]{KeyCode.UpArrow,KeyCode.LeftArrow,KeyCode.RightArrow})
            yield return StartCoroutine(Pick(arrow));
        yield return new WaitForSeconds(.19f);
        GameObject cast=(GameObject)Get(Ally(2),"burst");
        var part=cast.GetComponent<ParticleSystem>();
        Check(part.main.maxParticles==80 && part.main.startSpeed.constantMax<2.4f && part.particleCount>20 &&
            part.particleCount<=72 && Get(Ally(2),"seal")!=null,"visible small burst "+part.particleCount);
        float combined=0;
        for(int id=0;id<3;id++){
            var halo=(SpriteRenderer)Get(Ally(id),"halo");
            Check(halo!=null && halo.enabled && halo.sprite.name==(id==2?"Prayer amber red":"Prayer gold") &&
                halo.color.a>0 && halo.bounds.size.x>=17.4f && halo.GetComponent<Collider2D>()==null,"opening halo "+id+" width="+(halo==null?0:halo.bounds.size.x));
            combined+=halo.color.a;
        }
        Check(combined<=0.441f && combined>.035f,"limited simultaneous cast "+combined);
        Shot("smallBurst",focus,2400,1350,1152,648);
        yield return new WaitForSeconds(1.27f);
        for(int id=0;id<3;id++){
            var aura=(Light2D)Get(Ally(id),"light");
            var expanded=(SpriteRenderer)Get(Ally(id),"halo");
            Check(expanded!=null && expanded.bounds.size.x>=45.9f && expanded.bounds.size.y>=53f,"fully spread halo "+id);
            bool flash=false;
            foreach(var sr in Actor(id).GetComponentsInChildren<SpriteRenderer>(true))
                if(sr.sharedMaterial!=null && sr.sharedMaterial.name=="Prayer white" && sr.enabled && sr.color.a>.26f &&
                    sr.sharedMaterial.shader.name=="GUI/Text Shader" && sr.sharedMaterial.color.r<=1.71f && sr.transform.parent.name!="FiaShadow")flash=true;
            Check(aura!=null && aura.intensity>0 && aura.intensity<=.43f && aura.pointLightOuterRadius<=1.81f && flash,"bright figure with local light "+id+" intensity="+aura.intensity);
        }
        Shot("smallGlow",focus,2400,1350,1152,648);
        yield return new WaitForSeconds(3.8f);
        for(int i=0;i<3;i++){
            var f=Brain(i).GetComponent<BoxCollider2D>();
            var hit=(Collider2D)Get(Ally(i),"damageBox");
            Log("ready "+Info(i)+" layer="+f.gameObject.layer+" hit="+hit+" active="+hit.gameObject.activeInHierarchy);
            Check(Active(i) && (bool)Get(Ally(i),"ready") && Close((float)Get(Brain(i),"walkSpeed"),player.walkSpeed) && Get(Ally(i),"glints")==null && Get(Ally(i),"seal")==null && Get(Ally(i),"halo")==null &&
                hit.isTrigger && hit.enabled && hit.gameObject.activeInHierarchy && f.enabled && !f.isTrigger && f.size.x<.51f && f.size.y<.41f,
                "combat-ready and narrow footprint "+i);
        }
        Shot("lineup",pt+new Vector3(1.6f,2f,0),2240,1260,1152,648);
        var p0=(Vector2)pt;
        var fixedStep=new WaitForFixedUpdate();
        bool travel=Array.IndexOf(Environment.GetCommandLineArgs(),"-travel")>=0;
        if(!travel){
            float saveWalk=player.walkSpeed,saveRun=player.runSpeed,saveDash=player.dashSpeed;
            float saveMove=player.moveSpeed,saveGround=P.slowDown;
            bool saveIsDash=P.isdash;
            P.isdash=false;P.slowDown=.5f;
            player.walkSpeed=3.8f;player.runSpeed=8.8f;player.dashSpeed=18f;
            player.moveSpeed=player.walkSpeed;
            Check(Close((float)Call("PartyPace"),1.9f),"reads adjusted walk stat and slowdown");
            player.moveSpeed=player.runSpeed;
            Check(Close((float)Call("PartyPace"),4.4f),"reads adjusted run stat and slowdown");
            P.isdash=true;
            Check(Close((float)Call("PartyPace"),9),"reads adjusted dash stat and slowdown");
            P.isdash=saveIsDash;P.slowDown=saveGround;player.moveSpeed=saveMove;
            player.walkSpeed=saveWalk;player.runSpeed=saveRun;player.dashSpeed=saveDash;
            // The real X-down, X-held, X-up and axes are redirected in QA only.
            P.vit=100;horizontal=-1;
            float[] ws=new float[3],rs=new float[3],ds=new float[3];
            for(int f=0;f<17;f++){
                Vector2[] beforeStep={Feet(0),Feet(1),Feet(2)};
                yield return fixedStep;
                for(int i=0;i<3;i++)ws[i]=Mathf.Max(ws[i],(beforeStep[i]-Feet(i)).magnitude/Time.fixedDeltaTime);
            }
            for(int i=0;i<3;i++)Check(Mathf.Abs(ws[i]-player.walkSpeed)<.03f,"walking "+i+" speed="+ws[i]);
            horizontal=0;yield return null;
            player.transform.position=pt;yield return new WaitForSeconds(.55f);
            horizontal=-1;Tap(KeyCode.X);xKey=true;
            yield return null;yield return null;
            bool running=(bool)Get(player,"isRunning");float maxLag=0;
            for(int frame=0;frame<48;frame++){
                Vector2[] beforeStep={Feet(0),Feet(1),Feet(2)};
                yield return fixedStep;
                for(int i=0;i<3;i++)rs[i]=Mathf.Max(rs[i],(beforeStep[i]-Feet(i)).magnitude/Time.fixedDeltaTime);
                if(frame>=31)for(int i=0;i<3;i++)
                    maxLag=Mathf.Max(maxLag,(Feet(i)-(Vector2)player.transform.position).magnitude);
            }
            horizontal=0;StopRun();
            float runDelta=pt.x-player.transform.position.x;
            yield return null;yield return null;
            Check(running && runDelta>5.7f && maxLag<7.7f,"hold X in Town run="+runDelta+" max gap="+maxLag);
            for(int i=0;i<3;i++)Check(Mathf.Abs(rs[i]-player.runSpeed)<.03f,"running "+i+" speed="+rs[i]);
            yield return new WaitForSeconds(1.55f);
            for(int i=0;i<3;i++)Check(Feet(i).x<player.transform.position.x,"front formation "+i+" "+Feet(i));
            P.vit=100;horizontal=1;Tap(KeyCode.X);xKey=true;
            yield return null;yield return null;StopRun();
            bool dashed=false;float maxSpeed=0;
            for(int frame=0;frame<29;frame++){
                Vector2[] beforeStep={Feet(0),Feet(1),Feet(2)};
                yield return fixedStep;
                for(int i=0;i<3;i++)ds[i]=Mathf.Max(ds[i],(beforeStep[i]-Feet(i)).magnitude/Time.fixedDeltaTime);
                if(P.isdash)dashed=true;
                maxSpeed=Mathf.Max(player.moveSpeed,maxSpeed);
            }
            horizontal=0;
            yield return new WaitForSeconds(1.27f);
            for(int i=0;i<3;i++)Check(Mathf.Abs(ds[i]-player.dashSpeed)<.04f,"dashing "+i+" speed="+ds[i]);
            Check(dashed && maxSpeed>=player.dashSpeed-.1f,"tap X peak="+maxSpeed);
            for(int i=0;i<3;i++)Check((Feet(i)-(Vector2)player.transform.position).magnitude<4,"close after X dash "+i);
            // A free-standing wall with no recorded trail on its other side.
            // Measure every physics step so a silent warp cannot pass this test.
            player.transform.position=pt;
            yield return new WaitForSeconds(.48f);
            Call("ResetMarch");
            var wall=Obstacle(p0+new Vector2(-2.2f,.29f),new Vector2(.72f,3.7f));
            for(int i=0;i<3;i++)Place(i,p0+new Vector2(-4.35f,(i-1)*.15f));
            Physics2D.SyncTransforms();
            float[] around=new float[3],fastest=new float[3];
            int crossed=0;
            for(int frame=0;frame<159;frame++){
                Vector2 a=Feet(0),b=Feet(1),c=Feet(2);
                yield return fixedStep;
                for(int i=0;i<3;i++){
                    Vector2 at=Feet(i);
                    float dist=(at-(i==0?a:i==1?b:c)).magnitude;
                    fastest[i]=Mathf.Max(fastest[i],dist/Time.fixedDeltaTime);
                    if(Mathf.Abs(at.x-wall.transform.position.x)<.35f)around[i]=Mathf.Max(around[i],Mathf.Abs(at.y-pt.y));
                    if(wall.bounds.Contains(new Vector3(at.x,at.y+.29f,wall.bounds.center.z)))crossed++;
                }
            }
            for(int i=0;i<3;i++)Check(around[i]>2 && Mathf.Abs(fastest[i]-player.walkSpeed)<.03f && Feet(i).x>pt.x-.1f && crossed==0,
                "detour "+i+" peak="+fastest[i]+" side="+around[i]+" pos="+Feet(i)+" crossed="+crossed);
            Destroy(wall.gameObject);yield return null;
            // A real gap between two solids, too narrow for the native AI box.
            Call("ResetMarch");
            var wall1=Obstacle(p0+new Vector2(-2,2.62f),new Vector2(.8f,4));
            var wall2=Obstacle(p0+new Vector2(-2,-2.04f),new Vector2(.8f,4));
            for(int i=0;i<3;i++)Place(i,p0-Vector2.right*4.6f);
            yield return new WaitForSeconds(1.57f);
            for(int i=0;i<3;i++)Check(Feet(i).x>pt.x-.5f,"narrow door "+i+" "+Feet(i));
            Destroy(wall1.gameObject);Destroy(wall2.gameObject);yield return null;
            // A closed wall with no detour inside the local search radius.
            Call("ResetMarch");
            var closed=Obstacle(p0+new Vector2(-2.2f,.29f),new Vector2(.72f,44));
            ((FriendAI)Brain(1)).hp=645;
            Place(1,p0-Vector2.right*5.85f);
            var still=Unit(1);yield return new WaitForSeconds(.78f);
            Check(Feet(1).x<closed.transform.position.x,"no early teleport through wall");
            yield return new WaitForSeconds(1.55f);
            Check(Unit(1)==still && Feet(1).x>pt.x && ((FriendAI)Brain(1)).hp==645 && !Playing(1,"show") &&
                Get(Ally(1),"light")==null,"recover stuck ally without replay or refill");
            Destroy(closed.gameObject);yield return null;
            yield return null;yield return null;var original=Unit(1);
            Place(1,p0-Vector2.right*25);
            yield return new WaitForSeconds(.19f);
            Check(Unit(1)==original && (Feet(1)-p0).magnitude<4 && Get(Ally(1),"light")==null &&
                !Playing(1,"show") && ((FriendAI)Brain(1)).hp==645,"no replay, no heal after teleport");
            for(int i=0;i<3;i++)Place(i,p0+new Vector2(-4.2f,i-1));
            var dummy=new GameObject("front test");
            dummy.tag="Enemy";dummy.transform.position=pt+Vector3.right*8.5f;
            var trigger=dummy.AddComponent<CircleCollider2D>();trigger.radius=.45f;trigger.isTrigger=true;
            yield return fixedStep;yield return fixedStep;
            Check(Panel.GuardAim(pt,trigger)==pt && Close(Panel.GuardRange(8.5f,trigger),8.5f),"no diversion to rear");
            yield return new WaitForSeconds(1.97f);
            foreach(int i in new[]{0,2})Check(Feet(i).x>pt.x+2.0f,"rush into enemy lane "+Info(i));
            Check(Feet(1).x<pt.x && (bool)Get(Ally(1),"volley"),"Victor takes ranged post");
            Vector3 chosen=Panel.GuardAim(pt,trigger);
            Check(chosen.x>pt.x+2f && Panel.GuardRange(8.5f,trigger)<6.5f,"frontliner draws fire at "+chosen);
            P.isStoryline=true;
            yield return fixedStep;yield return fixedStep;
            Check(Panel.GuardAim(pt,trigger)==pt && Close(Panel.GuardRange(8.5f,trigger),8.5f),"story target stays player");
            P.isStoryline=false;Destroy(dummy);yield return null;
            yield return new WaitForSeconds(4.52f);
            for(int i=0;i<3;i++)Check((Feet(i)-p0).magnitude<4.4f,"returns after combat "+Info(i));
            Check(!Playing(1,"PrepareAtk1") && !Playing(1,"PrepareAtk2") && !(bool)Get(Brain(1),"attack") &&
                !(bool)Get(Brain(1),"attack2"),"cancelled unfinished preparation");
            var imp=Search(SceneManager.GetActiveScene(),"Creature/Imp_knife/Imp_knife");
            if(imp!=null)foreach(var mb in imp.GetComponents<MonoBehaviour>())Log("knife script "+mb.GetType().Name);
            var foe=imp.GetComponent<EnemyAI_5>();watched=foe;Set(foe,"hp",1750f);Set(foe,"maxhp",1750f);
            player.transform.position=new Vector3(173.05f,-26.55f,-26.55f);
            float hp0=P.hp;
            float expire=Time.time+4.8f;
            bool selected=false,attack=false,photographed=false;
            while(Time.time<expire){
                yield return fixedStep;
                for(int i=0;i<3;i++){
                    Transform target=(Transform)Get(Brain(i),"targetEnemy");
                    if(imp!=null && target!=null && target.IsChildOf(imp))selected=true;
                    if(Playing(i,"Atk") || Playing(i,"Atk1") || Playing(i,"Atk2"))attack=true;
                }
                if(!photographed && selected && Time.time>expire-4.25f){
                    photographed=true;
                    Shot("approach",player.transform.position+new Vector3(4,1.8f,0),2304,1296,1344,756);
                }
            }
            Check(selected && attack,"native Imp targeted and attacked "+selected+" "+attack);
            Log("Imp engagement hp="+P.hp+" prev="+hp0+" aims="+aims+" enemy="+imp);
            Check(aims>0,"combat controller picks guard");
            for(int i=0;i<3;i++)Log("post Imp "+Info(i));
            int bodies=0,rabbits=0;bool skipped=true;
            var filter=typeof(Panel).GetMethod("Combatant",stat);
            foreach(var c in Resources.FindObjectsOfTypeAll<Collider2D>()){
                if(c==null || c.gameObject.scene.name!="Town" || !c.CompareTag("Enemy") || !c.gameObject.activeInHierarchy)continue;
                if(c.GetComponentInParent<Bunny>()!=null)rabbits++;
                else if(c.GetComponentInParent<ObjectExplosion>()!=null)bodies++;
                else continue;
                if((bool)filter.Invoke(null,new object[]{c}))skipped=false;
            }
            Check(bodies+rabbits>0 && skipped,"ignored props="+bodies+" animals="+rabbits);
        }else{
            ((FriendAI_3)Brain(0)).hp=163;
            ((FriendAI)Brain(1)).hp=785;
            ((FriendAI_2)Brain(2)).hp=345;P.soul=18;
            yield return null;yield return null;
            site coach=null;
            foreach(var obj in Resources.FindObjectsOfTypeAll<site>())
                if(obj.gameObject.scene.name=="Town" && (string)Get(obj,"target")=="Bridge"){coach=obj;break;}
            Check(coach!=null,"coach station found");
            map.carPosition="Town";
            var buy=typeof(site).GetMethod("ClickYes",inst);
            P.money=0;buy.Invoke(coach,null);
            Check((string)Get(panel,"coachTo")==null,"insufficient fare cannot trigger coach");
            P.money=60;map.carPosition="Bridge";buy.Invoke(coach,null);
            Check((string)Get(panel,"coachTo")==null,"same station cannot trigger coach");
            map.carPosition="Town";buy.Invoke(coach,null);
            yield return null;yield return null;yield return new WaitForSeconds(.25f);
            Log("coach map="+SceneManager.GetActiveScene().name+" state="+Phase(0)+" story="+P.isStoryline+" rest="+P.isResting+" pos="+player.transform.position);
            Check(SceneManager.GetActiveScene().name=="Bridge" && Get(panel,"coachTo")==null,"coach marker consumed");
            for(int i=0;i<3;i++)
                Check(Playing(i,i==1?"show":"ShowUp") && !(bool)Get(Ally(i),"quiet") && Get(Ally(i),"light")!=null && Get(Ally(i),"halo")!=null,
                    "coach replays entry "+Info(i));
            float coachGlow=0;
            for(int i=0;i<3;i++)coachGlow+=((SpriteRenderer)Get(Ally(i),"halo")).color.a;
            Check(coachGlow>0 && coachGlow<=0.441f,"limited coach halos "+coachGlow);
            Check((Feet(0)-Feet(1)).magnitude>1 && (Feet(0)-Feet(2)).magnitude>1 && (Feet(1)-Feet(2)).magnitude>1,"coach separate arrivals");
            yield return new WaitForSeconds(.32f);
            player.transform.position=new Vector3(136.25f,33,33);
            yield return StartCoroutine(Enter("Town_Room"));
            for(int i=0;i<3;i++){
                var hit=(Collider2D)Get(Ally(i),"damageBox");
                bool visible=false;
                foreach(var sr in Actor(i).GetComponentsInChildren<SpriteRenderer>())
                    if(sr.sprite!=null && sr.enabled && sr.color.a>.6f)visible=true;
                Check(Silent(i) && visible && hit!=null && hit.gameObject.activeInHierarchy,"quiet, visible, vulnerable "+Info(i));
            }
            Shot("indoor",player.transform.position+new Vector3(1.7f,2,0),2368,1332,1248,702);
            player.transform.position=pt;
            yield return StartCoroutine(Enter("Town"));
            Check(((FriendAI_3)Brain(0)).hp==163 && ((FriendAI)Brain(1)).hp==785 &&
                ((FriendAI_2)Brain(2)).hp==345 && Close(P.soul,18),"HP and soul retained");
            for(int i=0;i<3;i++)Check(Silent(i),"walking back is quiet "+Info(i));
            Campfire camp=null;
            foreach(Campfire c in Resources.FindObjectsOfTypeAll<Campfire>())
                if(c.gameObject.scene.name=="Town" && c.campNum==0){camp=c;break;}
            Check(camp!=null,"camp found");
            Set(panel,"options",1);
            player.transform.position=camp.transform.position+new Vector3(0,-1.2f,-1.2f);
            yield return new WaitForSeconds(.75f);
            Log("camp player="+player.transform.position+" spot="+camp.transform.position+" active="+camp.isActiveAndEnabled+" stay="+Get(camp,"stay"));
            Check(Active(0) && Active(1) && Active(2) && (bool)Get(camp,"stay"),"camp proximity keeps party");
            int before=SceneManager.GetActiveScene().handle;
            Tap(KeyCode.A);yield return null;yield return null;yield return new WaitForSeconds(.55f);
            Check(before!=SceneManager.GetActiveScene().handle && P.isResting,"camp A reload");
            for(int i=0;i<3;i++)Check(Phase(i)=="Leaving" && Playing(i,"Dead") && !Brain(i).enabled &&
                !Brain(i).GetComponent<BoxCollider2D>().enabled,"camp inert exit "+Info(i));
            Shot("campExit",player.transform.position+new Vector3(1.2f,2,0),2240,1260,1216,684);
            yield return new WaitForSeconds(3f);
            for(int i=0;i<3;i++)Check(Phase(i)=="Free" && Unit(i)==null,"no return after camp "+i);
            P.isResting=false;
            yield return new WaitForSeconds(.45f);
            Check(Phase(0)=="Free" && Phase(1)=="Free" && Phase(2)=="Free","party remains dismissed");
        }
        Log("DONE");Application.Quit(0);
    }
}
