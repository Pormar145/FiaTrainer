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

    static bool fKey,tKey,sKey;
    static KeyCode tap;
    static int tapFrame;
    static void Tap(KeyCode key){tap=key;tapFrame=Time.frameCount+1;}
    public static bool Press(KeyCode key){return tap==key && tapFrame==Time.frameCount;}
    public static bool Held(KeyCode key){return (key==KeyCode.F && fKey) || (key==KeyCode.T && tKey) || (key==KeyCode.S && sKey) || Press(key);}
    public static float Axis(string k){return Press(KeyCode.UpArrow) && k=="Vertical"?1:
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
        fKey=false;tKey=false;sKey=false;yield return null;yield return null;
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
    void Hit(int id,float damage){
        GameObject projectile=new GameObject("probe hit");
        projectile.SetActive(false);
        projectile.tag="EnemyAtk";
        var c=projectile.AddComponent<CircleCollider2D>();c.isTrigger=true;
        var atk=projectile.AddComponent<enemyAtk>();
        atk.damage=damage;atk.stundamage=damage/2f;
        Brain(id).GetType().GetMethod("OnTriggerEnter2D",inst).Invoke(Brain(id),new object[]{c});
        Destroy(projectile);
    }
    string PlotState(){
        string[] files=Directory.GetFiles(slot);Array.Sort(files);
        string result=P.EggOfGod+"|"+P.SoulOfOldGod+"|"+P.OceanKid+"|"+P.SkyKid+"|"+P.AbyssKid+"|"+P.SkullBadge+"|"+P.Ribbon+"|"+P.HolyBlood+"|"+P.HolyHair+"|"+P.HolySword+"|"+P.Hsecene+"|"+SettingManager.gameClear+"|"+CreatePlayer.sceneName+"|"+CreatePlayer.CampFire+"|"+P.isDead+"|"+P.isStoryline+"|"+CreatePlayer.specialDead;
        foreach(string f in files)if(Path.GetFileName(f)!="StatsData" && Path.GetFileName(f)!="RuinData") result+="\n"+Path.GetFileName(f)+" "+File.ReadAllText(f);
        return result;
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
        bool travel=Array.IndexOf(Environment.GetCommandLineArgs(),"-travel")>=0;
        Flags("First",6);
        if(travel){
            Flags("Town_Room",1,11,14,16,17);Flags("Town",0,1,11,12);
            Flags("Pantheon",0);Flags("GreatBridge",0);Flags("FishingINN2",0);Flags("Abyss",0);Flags("Beach",1);
            Flags("UpTown2",3,5);Flags("ImpCave3",0,1);Flags("FishingHamlet",3);Flags("DepthsCamp",4);
        }else{Flags("Town_Room",1);Flags("Town",0,1);}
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
        // Check the former binding before making the first real summon.
        Tap(KeyCode.T);tKey=true;yield return new WaitForSeconds(.29f);
        Check(!menu.activeSelf && !P.ishealing && !((bool)Get(panel,"open")),"holding T is not prayer");
        Tap(KeyCode.UpArrow);yield return null;yield return null;
        Check(Phase(0)=="Free" && Close(P.soul,100) && !menu.activeSelf,"T plus arrow cannot summon");
        yield return StartCoroutine(Release());
        player.transform.position=pt;yield return null;
        fKey=true;
        yield return new WaitForSeconds(.55f);
        Log("aim="+Get(panel,"prayerPoint")+" marker="+menu.transform.position+" timer="+Get(player,"healTimer")+" soul="+P.soul+" hp="+P.hp+" pc="+player.transform.position);
        Check(P.ishealing && menu.activeSelf && ani.GetCurrentAnimatorStateInfo(0).IsName("Heal"),"F native prayer");
        Shot("F14",focus,3840,2160,1200,590);
        foreach(var label in menu.GetComponentsInChildren<TMPro.TextMeshProUGUI>()){
            label.ForceMeshUpdate();string letters="";
            for(int j=0;j<label.textInfo.characterCount;j++)letters+=label.textInfo.characterInfo[j].character;
            Check(letters==label.text,"font "+letters);
        }
        Check(menu.GetComponentInChildren<DawnLight>(true)==null && menu.GetComponentInChildren<Collider2D>(true)==null,"no ending trigger");
        if(travel){
            yield return StartCoroutine(Release());
            foreach(KeyCode key in new[]{KeyCode.F6,KeyCode.F7,KeyCode.F8}){
                fKey=true;yield return null;yield return null;
                Check(menu.activeSelf,"ready before "+key);
                Tap(key);yield return null;yield return null;
                Check(!menu.activeSelf && !P.ishealing && (bool)Get(panel,"open") && Time.timeScale==0, "cancel F for "+key);
                if(key==KeyCode.F6){
                    fKey=false;
                    Tap(KeyCode.Alpha2);yield return null;yield return null;
                    object atlas=Get(panel,"atlas");
                    int mode=(int)Get(atlas,"sideMode");
                    Tap(KeyCode.F);fKey=true;yield return null;yield return null;
                    Check((int)Get(atlas,"chapter")==1 && (int)Get(atlas,"sideMode")!=mode &&
                        (bool)Get(panel,"guideOpen") && !menu.activeSelf && !P.ishealing,"F in F6 filters without prayer");
                }
                Tap(KeyCode.RightArrow);yield return null;yield return null;
                Check(Phase(2)=="Free" && Close(P.soul,100),"blocked while open "+key);
                fKey=false;Tap(key);yield return null;yield return null;
                Check(!(bool)Get(panel,"open") && Time.timeScale>0,"close "+key);
            }
            P.isStoryline=true;
            yield return StartCoroutine(Pick(KeyCode.UpArrow));
            P.isStoryline=false;
            Check(Phase(0)=="Free" && !menu.activeSelf,"story blocked");
            P.isResting=true;
            yield return StartCoroutine(Pick(KeyCode.LeftArrow));
            P.isResting=false;
            Check(Phase(1)=="Free" && !menu.activeSelf,"rest blocked");
            fKey=true;yield return null;yield return null;
            P.ishurting=true;Tap(KeyCode.UpArrow);yield return null;yield return null;
            Log("hurt status "+P.ishurting+" healing="+P.ishealing+" armed="+menu.activeSelf);
            Check(Phase(0)=="Free" && Close(P.soul,100),"hit cancelled");
            P.ishurting=false;yield return StartCoroutine(Release());

            Set(panel,"options",0);
            yield return StartCoroutine(Pick(KeyCode.LeftArrow));yield return new WaitForSeconds(.74f);
            ((FriendAI)Brain(1)).hp=573;
            P.soul=48;
            yield return null;yield return null;
            Log("before travel "+Info(1));
            player.transform.position=new Vector3(136.25f,33f,33f);
            yield return StartCoroutine(Enter("Town_Room"));
            P.isResting=false;P.isStoryline=false;yield return null;yield return null;
            Log("after travel "+Info(1)+" slot="+Get(panel,"partySlot")+" scene="+SceneManager.GetActiveScene().name);
            Check(Phase(1)=="Fighting" && ((FriendAI)Brain(1)).hp==573 && Close(P.soul,48),"travel without refill or cost");
            var survivor=(FriendAI)Brain(1);
            Check(Close(survivor.HpBar.transform.localScale.x,.573f) &&
                Close(survivor.HpBarDelayed.transform.localScale.x,.573f),"both HP layers after travel");
            Check(FindObjectsOfType<FriendAI>().Length==1 && SceneManager.sceneCount==1,"one copy, single active map");
            yield return StartCoroutine(Pick(KeyCode.LeftArrow));
            Check(Phase(1)=="Leaving" && Close(P.soul,48),"no refund at positive soul");
            yield return new WaitForSeconds(3.15f);
            P.isResting=false;P.isStoryline=false;P.Maxsoul=100;P.soul=100;
            yield return StartCoroutine(Pick(KeyCode.UpArrow));Log("fast 1 "+Info(0)+" max="+P.Maxsoul+" P="+player.transform.position);
            yield return StartCoroutine(Pick(KeyCode.UpArrow));Log("fast 2 "+Info(0)+" max="+P.Maxsoul);
            Check(Phase(0)=="Leaving" && Playing(0,"Dead") && Close(P.soul,200f/3f),"retract during burst");
            yield return new WaitForSeconds(3.15f);
            Check(Phase(0)=="Free","no late activation");
            Set(panel,"options",8);Set(panel,"noChat",false);Call("RefreshResidents");yield return null;
            yield return new WaitForSeconds(1.45f);
            var npc=((GameObject[])Get(panel,"figures"))[2];
            Check(npc!=null && npc.activeInHierarchy,"available elder");
            player.transform.position=npc.transform.position+Vector3.right*1.3f;yield return null;yield return null;
            Log("nearest="+Call("Nearest")+" player="+player.transform.position+" npc="+npc.transform.position);
            Check((int)Call("Nearest")==2,"adjacent to trader");
            string state=PlotState();
            Tap(KeyCode.T);tKey=true;yield return null;
            Check(!menu.activeSelf && !(bool)Get(panel,"open"),"tap held briefly");
            tKey=false;yield return null;yield return null;
            Check((bool)Get(panel,"shopping") && (int)Get(panel,"chatId")==2,"short T on release trades");
            Tap(KeyCode.T);yield return null;yield return null;
            Check(!(bool)Get(panel,"shopping") && (int)Get(panel,"chatId")==2 && !menu.activeSelf,"T in conversation only trades");
            Call("Hide");yield return null;yield return new WaitForSecondsRealtime(.2f);
            Tap(KeyCode.T);tKey=true;yield return new WaitForSecondsRealtime(.37f);yield return null;
            Check(!P.ishealing && !menu.activeSelf && !(bool)Get(panel,"open"),"long T by trader cannot summon");
            yield return StartCoroutine(Release());
            Tap(KeyCode.F);fKey=true;yield return new WaitForSecondsRealtime(.37f);yield return null;
            Check(P.ishealing && menu.activeSelf && !(bool)Get(panel,"open"),"hold F by trader");
            yield return StartCoroutine(Release());
            Check(!(bool)Get(panel,"open") && !menu.activeSelf,"no delayed store");
            Tap(KeyCode.T);tKey=true;yield return null;
            Tap(KeyCode.F);fKey=true;tKey=false;yield return null;
            Check(P.ishealing && menu.activeSelf && !(bool)Get(panel,"open"),"F cancels pending T trade");
            yield return StartCoroutine(Release());
            Tap(KeyCode.F);fKey=true;yield return null;Tap(KeyCode.LeftArrow);yield return null;
            yield return StartCoroutine(Release());
            Check(Phase(1)=="Casting" && !(bool)Get(panel,"open"),"F chord near trader summons without trade");
            yield return new WaitForSeconds(.8f);
            Check(state==PlotState(),"trade toggles and F do not write story");
            yield return StartCoroutine(Pick(KeyCode.LeftArrow));
            yield return StartCoroutine(Pick(KeyCode.RightArrow));
            yield return new WaitForSeconds(.8f);
            Check(Phase(2)=="Fighting","resummon");
            P.SaveDataNum=2;yield return null;yield return null;
            Check(Unit(2)==null && Phase(2)=="Free" && !menu.activeSelf,"slot switch clears");
            P.SaveDataNum=1;
        }else{
            sKey=true;yield return new WaitForSeconds(.75f);sKey=false;
            yield return new WaitForSeconds(1f);
            Check(Close(P.hp,51) && Close(P.soul,100) && Close((float)Get(player,"healTimer"),0),"F does not heal or drain");
            yield return StartCoroutine(Release());
            Check(!P.ishealing && !menu.activeSelf,"release cancels");
            string baseline=PlotState();
            P.soul=33.25f;
            yield return StartCoroutine(Pick(KeyCode.UpArrow));
            Check(Phase(0)=="Free" && Close(P.soul,33.25f) && !menu.activeSelf && !(bool)Get(panel,"open"),"insufficient soul");
            sKey=true;yield return new WaitForSeconds(.65f);yield return StartCoroutine(Release());
            Log("after S hp="+P.hp+" soul="+P.soul);
            Check(P.hp>51 && P.soul<33.25f && !P.ishealing,"original S heals");
            P.hp=51;P.soul=100;
            fKey=true;yield return null;Tap(KeyCode.UpArrow);yield return null;
            Check(Phase(0)=="Casting" && !Unit(0).activeSelf && Close(P.soul,200f/3f),"up charges once");
            Check(((Vector2)(Unit(0).transform.position-menu.transform.position+Vector3.up*1.15f)).sqrMagnitude<.001f,"unit at dawn marker");
            var burst=(GameObject)Get(Ally(0),"burst");
            Check(burst!=null && burst.GetComponent<ParticleSystem>()!=null && burst.GetComponentInChildren<Collider2D>()==null,"visual only burst");
            yield return new WaitForSeconds(.23f);
            Check(Phase(0)=="Casting" && !menu.activeSelf && !Unit(0).activeSelf,"particle before model");
            Tap(KeyCode.UpArrow);yield return null;Tap(KeyCode.LeftArrow);yield return null;
            Check(Phase(1)=="Free" && Phase(0)=="Casting" && Close(P.soul,200f/3f),"no repeat while held");
            yield return StartCoroutine(Release());
            yield return StartCoroutine(Pick(KeyCode.LeftArrow));
            Check(Phase(1)=="Casting" && Close(P.soul,100f/3f),"left cost");
            yield return StartCoroutine(Pick(KeyCode.RightArrow));
            Check(Phase(2)=="Casting" && Close(P.soul,0),"right cost, full bar gives three");
            Check(((Vector2)(player.transform.position-pt)).sqrMagnitude<.001f,"no arrow movement");
            yield return new WaitForSeconds(.65f);
            for(int id=0;id<3;id++){
                Check(Playing(id,id==1?"show":"ShowUp") && Get(Ally(id),"light")!=null,"arrival "+Info(id));
                Check(Unit(id).GetComponentInChildren<global::Event>(true)==null && Unit(id).GetComponentInChildren<TalkText>(true)==null,"no quest "+id);
            }
            Check(Brain(0) is FriendAI_3 && Brain(1) is FriendAI && Brain(2) is FriendAI_2 && ((FriendAI_2)Brain(2)).ProVer,"three native controllers");
            yield return new WaitForSeconds(2.7f);
            for(int id=0;id<3;id++)Check(Get(Ally(id),"light")==null,"light cleared "+id);
            Shot("group",pt+new Vector3(4.45f,2f,0),2880,1620,1510,865);
            Check(baseline==PlotState(),"summoning left story and endings alone");
            // Use a stationary target with a game enemy tag. It never writes game data.
            var dummy=new GameObject("training fixture");
            dummy.transform.position=pt+new Vector3(5.75f,.23f,-95);
            dummy.tag="Enemy";
            var trigger=dummy.AddComponent<CircleCollider2D>();trigger.radius=.5f;trigger.isTrigger=true;
            int seen=0,attacks=0,shots=0;
            float wait=Time.time+9;
            while(Time.time<wait){
                for(int i=0;i<3;i++){
                    var b=Brain(i);var target=(Transform)Get(b,"targetEnemy");
                    if(target!=null && (seen&(1<<i))==0){
                        Log("target "+i+"="+PathOf(target));seen|=1<<i;
                    }
                    if((attacks&(1<<i))==0 && (Playing(i,"Atk") || Playing(i,"Atk1") || Playing(i,"Atk2"))){
                        Log("attack "+Info(i));attacks|=1<<i;
                    }
                }
                if(Time.frameCount%4==0)foreach(var bullet in FindObjectsOfType<playerBullet>()){
                    if(bullet.name.Contains("Hit_")){if(shots==0)Log("shot "+bullet.name+" dmg="+bullet.damage);shots++;}
                }
                if(attacks==7 && shots>0)break;
                yield return null;
            }
            Destroy(dummy);yield return null;
            Log("combat targets="+seen+" attacks="+attacks+" projectile samples="+shots);
            Check(seen==7 && attacks==7 && shots>0,"original combat targeting and attacks");
            Set(panel,"options",1);
            Hit(0,4000);yield return null;
            Check(((FriendAI_3)Brain(0)).hp==200 && Phase(0)=="Fighting","F8 protection");
            yield return StartCoroutine(Pick(KeyCode.LeftArrow));
            Check(Playing(1,"Dead") && Phase(1)=="Leaving" && Close(P.soul,0),"free dismissal at zero soul even when protected");
            Set(panel,"options",0);
            Hit(2,5000);yield return null;yield return null;
            Log("after hit "+Info(2));
            Check(Playing(2,"Dead") && Phase(2)=="Leaving","lethal hit beats simultaneous stagger");
            yield return new WaitForSeconds(3.2f);
            Check(Phase(1)=="Free" && Phase(2)=="Free" && Unit(1)==null && Unit(2)==null,"exit cleanup");
            P.soul=100;
            yield return StartCoroutine(Pick(KeyCode.LeftArrow));
            yield return StartCoroutine(Pick(KeyCode.RightArrow));
            yield return new WaitForSeconds(.75f);
            Set(panel,"options",1);P.hp=0;
            yield return null;yield return null;yield return new WaitForSeconds(.4f);
            for(int id=0;id<3;id++)Log("death "+Info(id));
            Check(P.isDead && Playing(0,"StunForever") && Playing(1,"Dead") && Playing(2,"StunForever"),"player death poses");
            yield return new WaitForSeconds(3.25f);
            for(int id=0;id<3;id++)Check(Phase(id)=="Free" && Unit(id)==null,"player death cleanup "+id);
        }
        Log("DONE");Application.Quit(0);
    }
}
