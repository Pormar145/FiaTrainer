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
        active.until=Time.realtimeSinceStartup+340;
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
        if(P.isH || P.isConsensual){Log("unsafe mode");Application.Quit(3);return;}
        var cam=Camera.main;
        cam.cullingMask&=~(1<<5);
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
    static float horizontal=0,vertical=0;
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
    static Component watched=null;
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
        bool field=Array.IndexOf(Environment.GetCommandLineArgs(),"-travel")>=0;
        if(field)yield return StartCoroutine(FieldTest());
        else yield return StartCoroutine(HighTest());
        Log("DONE");Application.Quit(0);
    }
    Collider2D Locked(int id){return (Collider2D)Get(Ally(id),"foe");}
    bool AllMarked(Collider2D c){
        return Locked(0)==c && Locked(1)==c && Locked(2)==c;
    }
    IEnumerator HighTest(){
        yield return StartCoroutine(Enter("DownTownCamp"));
        var player=FindObjectOfType<P>();var ani=(Animator)Get(player,"animator");
        var high=Search(SceneManager.GetActiveScene(),"creature/mobA/mobA");
        var tgt=high.GetComponent<EnemyAI_9>();
        Check(tgt!=null,"tower archer found");
        foreach(var enemy in Resources.FindObjectsOfTypeAll<MonoBehaviour>()){
            if(enemy==null||enemy.gameObject.scene!=SceneManager.GetActiveScene()||enemy==tgt || !enemy.GetType().Name.StartsWith("EnemyAI")) continue;
            enemy.CancelInvoke();enemy.enabled=false;
            foreach(var c in enemy.GetComponentsInChildren<Collider2D>(true))c.enabled=false;
            enemy.gameObject.SetActive(false);
        }
        var target=high.Find("mobA/hitBox");
        Vector3 pt=Floor((Vector2)high.position+new Vector2(4.3f,-6.72f));
        P.isResting=false;P.ishealing=false;P.isStoryline=false;
        player.transform.position=pt;
        foreach(var can in FindObjectsOfType<Canvas>())if(can.renderMode==RenderMode.WorldSpace&&PathOf(can.transform).Contains("LifeLight/"))can.gameObject.SetActive(false);
        Set(panel,"options",129);
        yield return null;yield return new WaitForSeconds(.45f);
        Log("PLAYER "+player.transform.position+" hp="+P.hp+" cap="+P.maxhp+" S="+player.healKey+" rest="+P.isResting+" story="+P.isStoryline+" slot="+P.SaveDataNum+" timer="+P.healspeed+" ui="+UIManager.isPaused+" chat="+Get(panel,"chatId"));
        P.maxhp=120;P.hp=120;P.Maxsoul=100;P.soul=100;
        Vector3 focus=pt+new Vector3(3.43f,1.55f,0);

        Set(tgt,"maxhp",1800f);Set(tgt,"hp",1800f);
        var mark=target.GetComponent<Collider2D>();
        yield return StartCoroutine(Pick(KeyCode.LeftArrow));
        float now=Time.time;
        yield return new WaitForSeconds(.16f);
        Check(Phase(1)=="Casting" && Get(Ally(1),"seal")!=null,"visible circle before entry");
        yield return StartCoroutine(WaitFor(now+1.89f));
        var a=Ally(1);
        var halo=(SpriteRenderer)Get(a,"halo");
        Check(halo!=null && halo.enabled && halo.color.a<=0.441f && halo.color.a>.10f && halo.sprite.name=="Prayer gold","Victor gold halo");
        var material=(Material)Get(a,"gleam");
        var glints=(SpriteRenderer[])Get(a,"glints");
        bool visible=false;
        foreach(var piece in glints)if(piece!=null && piece.enabled && piece.gameObject.activeInHierarchy && piece.color.a>.96f && piece.transform.parent.name!="FiaShadow")visible=true;
        Check(Playing(1,"show") && visible && material!=null && material.shader.name=="GUI/Text Shader" && Close(material.color.r,1.7f),"white silhouette on original entrance");
        yield return StartCoroutine(WaitFor(now+3.37f));
        Check(Get(a,"light")==null && Get(a,"glints")==null && Get(a,"seal")==null && Get(a,"halo")==null && halo==null && material==null,"clean flash release");
        var brain=(FriendAI)Brain(1);
        var cam=Camera.main;
        Check(Mathf.Abs(cam.orthographicSize-8)<.01f,"orthographic height "+(2*cam.orthographicSize)+" width "+(2*cam.orthographicSize*cam.aspect));
        Check(Mathf.Approximately(brain.attackRange,8f)&&Mathf.Approximately(brain.detectionRange,15f),"native Victor distances 8 / 15");
        for(int index=0;index<3;index++){
            if(index>0){
                // Second coordinate has a damageWall on the idle ray, last
                // one is in the nominal melee band across the broken bridge.
                Place(1,index==1?new Vector2(189.619f,-203.587f):new Vector2(184.36f,-203.51f));
                Physics2D.SyncTransforms();
                yield return new WaitForSeconds(.17f);
            }
            float hitBefore=(float)Get(tgt,"hp");
            float until=Time.time+10;
            var ids=new HashSet<int>();
            bool rightTarget=false,volley=false;
            float at=(Feet(1)-(Vector2)target.position).magnitude,shotRange=-1;
            while(Time.time<until && ids.Count<4){
                if(brain.targetEnemy==target && Locked(1)==mark)rightTarget=true;
                if(Playing(1,"PrepareAtk2") || Playing(1,"Atk2"))volley=true;
                foreach(var bullet in FindObjectsOfType<playerBullet>()){
                    if(!bullet.name.StartsWith("Hit_GodSword") || !ids.Add(bullet.GetInstanceID()))continue;
                    if(shotRange<0)shotRange=(Feet(1)-(Vector2)target.position).magnitude;
                    Log("fire "+index+" number="+ids.Count+" muzzle="+bullet.transform.position+" target="+target.position+" hp="+Get(tgt,"hp"));
                }
                yield return null;
            }
            yield return new WaitForSeconds(1.42f);
            float lost=hitBefore-(float)Get(tgt,"hp");
            Log("high "+index+" initial="+at+" range="+shotRange+" pos="+Feet(1)+" lowered="+brain.attackRange+" hp loss="+lost+" count="+ids.Count+" "+Info(1));
            Check(!(bool)Call("Lane",Feet(1),(Vector2)high.position),"ledge obstructs walking "+index);
            Check(rightTarget && volley && ids.Count==4 && lost>0,"ledge confirmed ranged hits "+index);
            if(index==0)Check(shotRange>8 && shotRange<15,"normal volley band");
            if(index==1)Check(Mathf.Abs(shotRange-9.62f)<.23f,"clear fire over low wall");
            if(index==2)Check(shotRange>0 && shotRange<=8 && brain.attackRange==0,"close ledge uses volley");
        }
        mark.enabled=false;
        yield return new WaitForSeconds(.34f);
        Check(Locked(1)==null && brain.attackRange==8f,"native slash restored on target loss");
        yield return new WaitForSeconds(2.6f);
        Check((Feet(1)-(Vector2)player.transform.position).magnitude<4.5f,"back after tower cleared");

        // Two more elevated rock throwers on the preceding DownTown2 map.
        yield return StartCoroutine(Enter("DownTown2"));
        player=FindObjectOfType<P>();
        foreach(var extra in Resources.FindObjectsOfTypeAll<MonoBehaviour>()){
            if(extra==null || extra.gameObject.scene.name!="DownTown2" || extra is EnemyAI_9 ||
               !extra.GetType().Name.StartsWith("EnemyAI"))continue;
            extra.CancelInvoke();extra.enabled=false;
            foreach(var col in extra.GetComponentsInChildren<Collider2D>(true))col.enabled=false;
            extra.gameObject.SetActive(false);
        }
        Check(Silent(1),"no entry replay in lower town");
        foreach(string path in new[]{"Creature/mobA (1)/mobA","Creature/mobA/mobA"}){
            var platform=Search(SceneManager.GetActiveScene(),path);
            var sentry=platform.GetComponent<EnemyAI_9>();
            Set(sentry,"hp",1500f);Set(sentry,"maxhp",1500f);
            Vector2 start=(Vector2)platform.position+new Vector2(4.95f,-6.32f);
            Vector2 dest=start;
            bool found=false;
            for(int j=0;j<15 && !found;j++)for(int k=-j;k<=j && !found;k++){
                foreach(int sign in new[]{1,-1}){
                    Vector2 possible=start+new Vector2(k*.34f,sign*(j-Math.Abs(k))*.34f);
                    if(!(bool)Call("FreeFloor",possible))continue;
                    dest=possible;found=true;break;
                }
            }
            Check(found,"floor by "+path+" "+dest);
            player.transform.position=Floor(dest);
            Place(1,dest);Physics2D.SyncTransforms();
            float end=Time.time+13;var shots=new HashSet<int>();bool acquired=false;
            while(Time.time<end && shots.Count<4){
                if(Locked(1)!=null && Locked(1).transform.IsChildOf(platform))acquired=true;
                foreach(var bullet in FindObjectsOfType<playerBullet>())if(bullet.name.StartsWith("Hit_GodSword"))shots.Add(bullet.GetInstanceID());
                yield return null;
            }
            yield return new WaitForSeconds(1.35f);
            Log("ridge "+path+" HP="+Get(sentry,"hp")+" target="+Locked(1)+" n="+shots.Count+" hero="+player.transform.position+" "+Info(1));
            Check(acquired && shots.Count==4 && (float)Get(sentry,"hp")<1500,"secondary tower hit "+path);
        }
    }
    CircleCollider2D Mark(string name,Vector2 pos){
        GameObject dummy=new GameObject(name);
        dummy.tag="Enemy";dummy.layer=8;dummy.transform.position=Floor(pos);
        CircleCollider2D c=dummy.AddComponent<CircleCollider2D>();
        c.radius=.34f;c.isTrigger=true;Physics2D.SyncTransforms();return c;
    }
    IEnumerator FieldTest(){
        yield return StartCoroutine(Enter("Town"));
        var player=FindObjectOfType<P>();var ani=(Animator)Get(player,"animator");
        Vector3 pt=new Vector3(108.35f,-77.45f,-77.45f);
        P.isResting=false;P.ishealing=false;P.isStoryline=false;
        player.transform.position=pt;
        foreach(var can in FindObjectsOfType<Canvas>())if(can.renderMode==RenderMode.WorldSpace&&PathOf(can.transform).Contains("LifeLight/"))can.gameObject.SetActive(false);
        Set(panel,"options",129);
        yield return null;yield return new WaitForSeconds(.45f);
        Log("PLAYER "+player.transform.position+" hp="+P.hp+" cap="+P.maxhp+" S="+player.healKey+" rest="+P.isResting+" story="+P.isStoryline+" slot="+P.SaveDataNum+" timer="+P.healspeed+" ui="+UIManager.isPaused+" chat="+Get(panel,"chatId"));
        P.maxhp=120;P.hp=51;P.Maxsoul=100;P.soul=100;
        Vector3 focus=pt+new Vector3(3.43f,1.55f,0);

        foreach(KeyCode arrow in new[]{KeyCode.UpArrow,KeyCode.LeftArrow,KeyCode.RightArrow})
            yield return StartCoroutine(Pick(arrow));
        yield return new WaitForSeconds(5.87f);
        Check(Active(0)&&Active(1)&&Active(2),"three awake");
        var cam=Camera.main;var p0=(Vector2)pt;var brain=(FriendAI)Brain(1);
        // Fixed training target. Layer 8 ignores the original projectiles,
        // so it can be held for several native AI and cooldown cycles.
        var enemy=Mark("sentry",p0+new Vector2(7.05f,.62f));
        yield return new WaitForSeconds(.24f);
        for(int i=0;i<3;i++)Log("acquire "+Info(i)+" lock="+Locked(i));
        Check(AllMarked(enemy),"all acquire living target");
        float max=Time.time+3.4f;bool sawSlash=false;
        while(Time.time<max){
            sawSlash|=Playing(1,"PrepareAtk1")||Playing(1,"Atk1");
            yield return null;
        }
        Check(sawSlash && brain.attackRange==8f && !(bool)Get(Ally(1),"volley"),"close level enemy uses native single slash");
        bool held=true,beyond=false,shield=true,visible=true;
        Vector2 first=Feet(0);
        for(int k=0;k<3;k++){
            horizontal=k==1?1:-1;
            float end=Time.time+(k==0?.69f:.61f);
            while(Time.time<end){
                Vector3 vp=cam.WorldToViewportPoint(enemy.transform.position);
                if(vp.x<0||vp.x>1||vp.y<0||vp.y>1)visible=false;
                if(!AllMarked(enemy))held=false;
                if((Feet(0)-(Vector2)player.transform.position).magnitude>7.3f)beyond=true;
                if(Feet(0).x<pt.x+1.4f || Feet(2).x<pt.x+1.4f)shield=false;
                yield return null;
            }
            Log("reversal "+k+" hero="+player.transform.position+" foe="+cam.WorldToViewportPoint(enemy.transform.position)+" guard="+Feet(0)+" old="+first+" Victor="+Feet(1)+" knight="+Feet(2)+" held="+held+" shield="+shield);
        }
        horizontal=0;
        Check(visible && held && beyond,"hold through turns while enemy is in camera");
        Check(shield,"front pair never circles back");
        // If another foe remains, hand off to it instead of falling back.
        Vector2 hero=player.transform.position;
        var second=Mark("replacement",hero+new Vector2(-5.2f,.8f));
        yield return new WaitForSeconds(.24f);
        Check(AllMarked(enemy),"do not switch because player walked");
        enemy.enabled=false;
        yield return new WaitForSeconds(.14f);
        Check(AllMarked(second),"immediate handoff to remaining visible foe");
        // Walk the moving camera's left edge. A hitbox touching the border
        // counts as visible. A short excursion offscreen must not cancel it.
        second.transform.position=Floor((Vector2)cam.transform.position-new Vector2(cam.aspect*cam.orthographicSize+.12f,.8f));
        yield return new WaitForSeconds(.97f);
        Check(AllMarked(second),"partially visible target held at edge");
        second.transform.position=Floor((Vector2)cam.transform.position-new Vector2(cam.aspect*cam.orthographicSize+2,.8f));
        yield return new WaitForSeconds(.34f);
        Check(AllMarked(second),"offscreen hysteresis");
        second.transform.position=Floor(hero+new Vector2(-7.1f,.6f));
        yield return new WaitForSeconds(.22f);
        Check(AllMarked(second),"edge re-entry retained");
        second.transform.position=Floor(hero+new Vector2(-23,.6f));
        yield return new WaitForSeconds(1.05f);
        Check(AllMarked(null),"drop after 0.72s away");
        yield return new WaitForSeconds(5);
        for(int i=0;i<3;i++)Check((Feet(i)-(Vector2)player.transform.position).magnitude<4.3f && Locked(i)==null,"rejoin after last visible foe "+Info(i));
        Destroy(enemy.gameObject);Destroy(second.gameObject);
        // Screen-wide acquisition can require approaching from outside
        // Victor's native 15-unit radius. A stale lock must not block that.
        player.transform.position=pt;
        yield return new WaitForSeconds(.75f);
        Place(1,p0+new Vector2(-6.45f,.3f));
        var flag=Mark("distant",p0+new Vector2(10.1f,.6f));
        float firstDist=Vector2.Distance(Feet(1),(Vector2)flag.transform.position);
        yield return new WaitForSeconds(.17f);
        Check(firstDist>15 && Locked(1)==flag && brain.targetEnemy==null,"screen lock beyond weapon radius");
        yield return new WaitForSeconds(1.3f);
        float dist=Vector2.Distance(Feet(1),(Vector2)flag.transform.position);
        Check(dist<15 && dist>8 && brain.targetEnemy==flag.transform,"closes into attack range "+dist);
        flag.enabled=false;yield return new WaitForSeconds(.22f);
        Check(AllMarked(null),"defeat releases lock immediately");
        yield return new WaitForSeconds(2.45f);
        Place(1,p0-new Vector2(1.7f,0));
        var barrier=Obstacle(p0+new Vector2(4.68f,3),new Vector2(.52f,25));
        barrier.gameObject.layer=11;barrier.isTrigger=true;
        var blocked=Mark("behind solid screen",p0+new Vector2(9.6f,.6f));
        yield return new WaitForSeconds(.21f);
        Check(Locked(1)==blocked && brain.targetEnemy==null &&
              !(bool)Call("ClearShot",Ally(1),blocked,Feet(1),true),"physical projectile blocker prevents firing");
        var nearer=Mark("unobstructed on left",p0+new Vector2(-6.25f,.8f));
        yield return new WaitForSeconds(.29f);
        Check(Locked(1)==nearer && brain.targetEnemy==nearer.transform,"blocked Victor shifts to hittable enemy");
        Destroy(nearer.gameObject);Destroy(blocked.gameObject);Destroy(barrier.gameObject);
    }
}