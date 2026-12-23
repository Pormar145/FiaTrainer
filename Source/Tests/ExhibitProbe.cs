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
        AudioListener.volume=0f;
        Application.targetFrameRate=60;
        active.until=Time.realtimeSinceStartup+340;
    }
    void Update(){if(Time.realtimeSinceStartup>until) {Log("timeout");Application.Quit(2);}}
    static void Log(string info){Debug.Log("[SOUND] "+info);}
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
        Call("Paint",new Vector2(x,y),true);
        Call("Paint",new Vector2(x,y),false);
    }
    string PlotState(){
        string[] files=Directory.GetFiles(slot);Array.Sort(files);
        string result=P.EggOfGod+"|"+P.SoulOfOldGod+"|"+P.OceanKid+"|"+P.SkyKid+"|"+P.AbyssKid+"|"+P.SkullBadge+"|"+P.Ribbon+"|"+P.HolyBlood+"|"+P.HolyHair+"|"+P.HolySword+"|"+P.Hsecene+"|"+SettingManager.gameClear+"|"+CreatePlayer.sceneName+"|"+CreatePlayer.CampFire+"|"+P.isDead+"|"+P.isStoryline+"|"+CreatePlayer.specialDead;
        foreach(string f in files)if(Path.GetFileName(f)!="StatsData" && Path.GetFileName(f)!="RuinData") result+="\n"+Path.GetFileName(f)+" "+File.ReadAllText(f);
        return result;
    }
    GameObject[] Actors { get {return (GameObject[])Get(panel,"figures");} }
    bool Present(int id){return (bool)Call("Present",id);}
    IEnumerator Enter(string area){
        CreatePlayer.sceneName=area;CreatePlayer.CampFire=0;
        SceneManager.LoadScene(area);
        yield return null;yield return null;
        yield return new WaitForSecondsRealtime(2.15f);
        float limit=Time.realtimeSinceStartup+24;
        while((bool)Get(panel,"loadingArt") && Time.realtimeSinceStartup<limit)yield return null;
        yield return null;yield return null;
        Check(SceneManager.GetActiveScene().name==area && SceneManager.sceneCount==1,"only scene "+area);
    }
    string AtRest(){
        string output=PlotState();
        foreach(string name in new[]{"StatsData","RuinData","weaponData"}){
            var path=Path.Combine(slot,name);if(File.Exists(path))output+="\n"+File.ReadAllText(path);
        }
        return output;
    }

    object State(int id){return ((Array)Get(panel,"exhibits")).GetValue(id);}
    Array Phases(int id){
        var g=(Array)Call("AvailableLooks",id);
        var p=g.GetValue(g.Length-1);
        return (Array)Get(Get(p,"exhibit"),"phases");
    }
    void Step(int id,float t){Call("AdvanceExhibit",id,State(id),t);}
    int Phase(int id){return (int)Get(State(id),"phase");}
    int Visit(int id){return (int)Get(State(id),"visit");}
    int Cursor(int id){return (int)Get(State(id),"cursor");}
    float Now(int id){return ((float[])Get(panel,"elapsed"))[id];}
    List<se> Effects(int id){return (List<se>)Get(State(id),"playing");}
    GameObject Ambient(int id){return (GameObject)Get(State(id),"ambience");}
    GameObject Actor(int id){return ((GameObject[])Get(panel,"models"))[id];}
    GameObject Binding(int id){return ((GameObject[])Get(panel,"animNodes"))[id];}
    void Select(int id,bool has){
        string name=id<6?"Cycle":"GuestCycle";
        Call(name,id,0);
        if(has)Call(name,id,-1);
    }
    string Join(int[] numbers){
        return String.Join(",",Array.ConvertAll(numbers,n=>n.ToString()));
    }
    // Expected event frames and bank indices are taken from unmodified clips,
    // the original scene receivers and the special collection's NPC entries.
    void Validate(int id,int k,string name,int frames,int visits,int next,string expected){
        var phase=Phases(id).GetValue(k);
        var clip=(AnimationClip)Get(phase,"clip");
        string label=id+"."+k+" "+name;
        Check(clip.name==name && Mathf.Abs(clip.length*60-frames)<.01f,"clip timing "+label);
        Check((int)Get(phase,"visits")==visits && (int)Get(phase,"next")==next,"native sequence "+label);
        var cues=(Array)Get(phase,"cues");
        string[] all=expected.Split(';');
        Check(cues.Length==all.Length,"sound event count "+label);
        for(int j=0;j<Math.Min(cues.Length,all.Length);j++){
            var cue=cues.GetValue(j);
            string[] parts=all[j].Split(':');
            int[] ids=(int[])Get(cue,"sounds");
            bool loaded=true;
            var bank=soundManager.soundST.GetComponent<se>().audios;
            foreach(int n in ids)if(n<0||n>=bank.Length||bank[n]==null||bank[n].samples<1)loaded=false;
            var point=(string)Get(cue,"point");
            Check(Mathf.Abs((float)Get(cue,"at")*60-int.Parse(parts[0]))<.01f && Join(ids)==parts[1] &&
                loaded && point==(parts.Length==3?parts[2]:null),"bank, spatial origin and frame "+label+" "+j);
        }
        var ambient=(GameObject)Get(phase,"sceneSound");
        if((id==5||id==9)&&k==0){
            var source=ambient==null?null:ambient.GetComponent<AudioSource>();
            Check(source!=null && source.clip!=null && source.clip.name=="blackGoatLick" && source.playOnAwake &&
                !source.loop && source.spatialBlend==0 && ambient.GetComponent<SeInScene>().a==1,"native scene source "+label);
        }else Check(ambient==null,"no foreign soundtrack "+label);
    }
    void Schedules(){
        Validate(1,0,"H_Flower",201,1,0,"20:101,102,103;60:101,102,103;70:119,120,121;100:101,102,103;140:101,102,103;180:101,102,103");
        Validate(7,0,"SexLia",1332,1,0,"20:353,354,355:posSE;80:353,354,355:posSE;140:353,354,355:posSE;200:353,354,355:posSE;260:353,354,355:posSE;320:353,354,355:posSE;370:362,363,364:posSE;400:362,363,364:posSE;430:362,363,364:posSE;460:362,363,364:posSE;490:362,363,364:posSE;520:362,363,364:posSE;550:362,363,364:posSE;580:362,363,364:posSE;610:362,363,364:posSE;640:362,363,364:posSE;642:68,69,70");
        Validate(11,0,"H_Loop",60,1,0,"0:119,120");
        foreach(int id in new[]{3,10}){
            Validate(id,0,"H_Loop",120,6,1,"0:433,434,435;6:639,640,641;60:433,434,435;66:639,640,641");
            Validate(id,1,"H_End",961,1,0,"0:646;6:639,640,641;30:642,643;101:644,645;360:48,49,50;480:81,82;840:541");
        }
        foreach(int id in new[]{5,9}){
            Validate(id,0,"H",540,1,1,"0:344,345,346;120:344,345,346;239:350,351,352;332:286,287,288;420:350,351,352");
            Validate(id,1,"H_Loop",120,6,2,"0:256,257,258");
            Validate(id,2,"H_End",703,1,3,"0:476;180:478;390:477;562:479");
            Validate(id,3,"H_End_Loop",240,1,3,"0:393,394,395");
        }
        for(int id=0;id<12;id++){
            var g=(Array)Call("AvailableLooks",id);
            int count=0;
            for(int n=0;n<g.Length;n++){
                var p=g.GetValue(n);
                if(Get(p,"exhibit")!=null)count++;
            }
            Check(count==((id==1||id==3||id==5||id==7||id==9||id==10||id==11)?1:0),"no audio added to normal poses "+id);
        }
    }
    static bool Close(float a,float b){return Mathf.Abs(a-b)<.001f;}
    static bool Member(int n,int[] ids){return Array.IndexOf(ids,n)>=0;}
    static bool Quiet(List<se> list){
        foreach(var e in list)if(e!=null && e.gameObject.activeSelf)return false;
        return true;
    }
    void ResetTestTimers(){
        // Only the isolated copy uses artificially advanced animation clocks.
        var timers=soundManager.SETimer2;
        for(int i=0;i<timers.Length;i++)timers[i]=0;
    }
    bool PositiveArt(int id){
        if(Actor(id)==null || !Actor(id).activeInHierarchy)return false;
        foreach(var r in Actor(id).GetComponentsInChildren<SpriteRenderer>())
            if(r.enabled && r.sprite!=null && r.color.a>.05f && r.sprite.name!="FiaShadow" &&
                !r.transform.name.Contains("pillow") && r.transform.name!="sofa" && r.transform.name!="lancer")return true;
        return false;
    }

    IEnumerator Audible(int id,float first,params int[] indexes){
        var plot=AtRest();
        ResetTestTimers();
        Select(id,true);
        Check(State(id)!=null && PositiveArt(id),"assigned active track "+id);
        yield return null;yield return null;
        Check(Close(Now(id),0f) && Effects(id).Count==0 && Ambient(id)==null,"silent while paused on selection "+id);
        var savedState=UnityEngine.Random.state;
        if(first>.002f){
            Step(id,first-.002f);
            Check(Cursor(id)==0 && Effects(id).Count==0,"silent before first frame "+id);
            Step(id,.0025f);
        }else Step(id,.0005f);
        Check(UnityEngine.Random.state.Equals(savedState),"sound event does not advance gameplay RNG "+id);
        Check(Cursor(id)==1 && Effects(id).Count==1,"first event crosses once "+id);
        if(Effects(id).Count==0)yield break;
        var effect=Effects(id)[0];var source=effect.GetComponent<AudioSource>();
        var position=Binding(id).transform;
        if(id==7)position=position.Find("posSE");
        Check(Member(effect.num,indexes) && Close(effect.blend,.8f) && Close(effect.vol,soundManager.soundVolume) &&
              Close(effect.transform.position.z,soundManager.camtransform.position.z) &&
              Vector2.Distance((Vector2)position.position,(Vector2)effect.transform.position)<.025f,"original group, position, depth, blend and volume "+id);
        Check(Close(soundManager.SETimer2[effect.num],Time.unscaledTime+.1f),"shared cooldown "+id);
        Step(id,.001f);Check(Effects(id).Count==1,"no duplicate between frames "+id);
        yield return null;yield return null;
        Check(source!=null && source.clip==effect.audios[effect.num] && Close(source.volume,effect.vol) &&
            Close(source.spatialBlend,.8f) && source.rolloffMode==soundManager.soundST.GetComponent<AudioSource>().rolloffMode &&
            Close(source.maxDistance,soundManager.soundST.GetComponent<AudioSource>().maxDistance) && !source.loop,
            "native se driver started selected clip "+id);
        if(source!=null){
            int a=source.timeSamples;
            yield return new WaitForSecondsRealtime(.05f);
            Check(source!=null && source.isPlaying && source.timeSamples>a,"audio sample clock moves "+id);
        }else Check(false,"missing clip playback "+id);
        GameObject oldScene=Ambient(id);
        if(id==5 || id==9){
            var s=oldScene==null?null:oldScene.GetComponent<AudioSource>();
            Check(s!=null && s.clip.name=="blackGoatLick" && !s.loop && s.isPlaying && s.timeSamples>0 &&
                Close(s.transform.position.z,-500) && Close(s.volume,soundManager.soundVolume),"native scene audio starts with first event "+id);
            soundManager.soundVolume=.16f;yield return null;yield return null;
            Check(s!=null && Close(s.volume,.16f),"native scene follows volume "+id);
            soundManager.soundVolume=.32f;
        }else Check(oldScene==null,"no added ambience "+id);
        Select(id,false);
        Check(State(id)==null && (effect==null || !effect.gameObject.activeSelf) && (oldScene==null || !oldScene.activeSelf),"switch stops only owned emitters "+id);
        yield return null;yield return null;
        Check(effect==null && oldScene==null && AtRest()==plot,"cleanup and unchanged story, stats and inventory "+id);
    }
    void Maid(int id){
        ResetTestTimers();
        Select(id,true);
        for(int j=0;j<6;j++){
            Step(id,1.999f);
            Check(Phase(id)==0 && Visit(id)==j && Cursor(id)==4 && PositiveArt(id),"loop "+(j+1)+" before end "+id);
            Step(id,.001f);
        }
        Check(Phase(id)==1 && Cursor(id)==1 && Close(Now(id),0f) && PositiveArt(id),"six loops enter ending clip "+id);
        Step(id,15.995f);
        Check(Phase(id)==1 && Cursor(id)==7 && PositiveArt(id),"all ending cues "+id);
        Step(id,.1f);
        Check(Phase(id)==0 && Visit(id)==0 && Cursor(id)==1 && Close(Now(id),.078333f) &&
              PositiveArt(id),"return to first phase with fractional time "+id);
        Select(id,false);
    }
    void Goat(int id){
        ResetTestTimers();
        Select(id,true);Step(id,8.99f);
        var first=Ambient(id);
        Check(Phase(id)==0 && Cursor(id)==5 && first!=null && PositiveArt(id),"intro with attached scene sound "+id);
        Step(id,.02f);
        Check(Phase(id)==1 && Visit(id)==0 && Cursor(id)==1 && Ambient(id)==null && (first==null||!first.activeSelf) && PositiveArt(id),"intro scene source stops on phase change "+id);
        Step(id,11.98f);
        Check(Phase(id)==1 && Visit(id)==5 && Cursor(id)==1 && PositiveArt(id),"sixth repeat "+id);
        Step(id,.02f);Check(Phase(id)==2 && Cursor(id)==1 && PositiveArt(id),"enter ending "+id);
        Step(id,10f);Check(Phase(id)==2 && Cursor(id)==4 && PositiveArt(id),"four fixed ending effects "+id);
        Step(id,1.8f);Check(Phase(id)==3 && Cursor(id)==1 && PositiveArt(id),"resting loop "+id);
        Step(id,8.01f);Check(Phase(id)==3 && Cursor(id)==1 && Ambient(id)==null && PositiveArt(id),"holds final loop "+id);
        Select(id,false);
    }
    void VerifyLoop(int id,float length,int total,int countAfter,float extra){
        Select(id,true);Step(id,length-.003f);
        Check(Phase(id)==0 && Cursor(id)==total && PositiveArt(id),"all cues in one cycle "+id);
        Step(id,.003f+extra);
        Check(Phase(id)==0 && Cursor(id)==countAfter && Close(Now(id),extra) && PositiveArt(id),"cycle edge "+id);
        Select(id,false);
    }
    void ProbeOverlap(){
        Select(10,true);Select(11,true);
        float left=1000,right=-1000;
        for(int i=0;i<=60;i++){
            foreach(int id in new[]{10,11}){
                foreach(var r in Actor(id).GetComponentsInChildren<SpriteRenderer>()){
                    if(!r.enabled||r.sprite==null||r.color.a<.01f)continue;
                    if(id==10)left=Mathf.Min(left,r.bounds.min.x);else right=Mathf.Max(right,r.bounds.max.x);
                }
                Step(id,.035f);
            }
        }
        Log("GAP "+(left-right)+" "+left+" "+right);
        Check(left>right,"no first-floor overlap between the two selected looks");
        Select(10,false);Select(11,false);
    }

    IEnumerator Switches(){
        ResetTestTimers();
        Select(11,true);Select(10,true);Step(10,.004f);Step(11,.004f);
        Check(Effects(10).Count==1 && Effects(11).Count==1,"independent simultaneous visitors");
        var left=new List<se>(Effects(10));var right=new List<se>(Effects(11));
        var first=State(11);
        Set(panel,"chatId",11);Call("SyncGuestSpeaker",11);
        Check(Quiet(right)&&!Quiet(left)&&Actor(11)!=null&&!Actor(11).activeSelf&&Actors[11].activeSelf,"initial conversation mutes only its own hidden pose");
        Set(panel,"chatId",-1);Call("SyncGuestSpeaker",11);
        Check(Actor(11).activeSelf && State(11)==first && Close(Now(11),.004f),"conversation restores selected frame");
        Step(11,.003f);Check(Effects(11).Count==0,"no duplicate intro after conversation");
        Set(panel,"classicSpeech",false);Set(panel,"chatId",10);Call("SyncGuestSpeaker",10);
        Check(Actor(10).activeSelf&&!Quiet(left),"chosen look keeps own audio during conversation");
        Set(panel,"classicSpeech",true);Set(panel,"chatId",-1);
        Call("GuestPreset",true);
        Check(State(10)==null && State(11)==null && Quiet(left) && Quiet(right),"v7 preset clears custom audio");
        Call("GuestPreset",false);
        Check(State(10)!=null && State(11)!=null && Close(Now(10),0) && Close(Now(11),0),"preset restores independent looks");
        ResetTestTimers();Step(10,.0001f);
        var off=new List<se>(Effects(10));Call("SetHouse",1<<4,false);
        Check(Quiet(off) && !Present(10) && State(10)==null && State(11)!=null,"individual off switch mutes only that visitor");
        Call("SetHouse",1<<4,true);
        Select(10,false);Select(11,false);
        Select(7,true);ResetTestTimers();
        soundManager.soundVolume=0f;Step(7,.34f);
        Check(Effects(7).Count==1 && Effects(7)[0].vol==0,"honors total effect mute");
        Select(7,false);soundManager.soundVolume=.32f;
        ResetTestTimers();Select(11,true);
        soundManager.StartCooldown(119,.5f);soundManager.StartCooldown(120,.5f);
        Step(11,.01f);Check(Cursor(11)==1 && Effects(11).Count==0,"honors shared cooldown even for the first cue");
        Select(11,false);ResetTestTimers();
        yield return null;yield return null;
        Select(11,true);Call("Hide");
        yield return new WaitForSecondsRealtime(.19f);
        Check(State(11)!=null && Now(11)>.05f && Effects(11).Count>0,"normal Update advances native audio with image");
        Call("Show");
        float frozen=Now(11);yield return new WaitForSecondsRealtime(.11f);
        Check(Close(frozen,Now(11)),"pausing does not repeat any cue");
        Call("Hide");Select(11,false);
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

        Flags("First",6);Flags("Town_Room",1,11,12,14,16,17);Flags("Town_Room2F");
        Flags("Town",0,1,11,12);Flags("Pantheon",0);Flags("GreatBridge",0);Flags("FishingINN2",0);
        Flags("Abyss",0);Flags("Beach",1);Flags("UpTown2",3,5);Flags("ImpCave3",0,1);Flags("FishingHamlet",3);
        Flags("DepthsCamp",4);Flags("ImpCave2");Flags("Prison4");Flags("Prison6");Flags("Prison7");
        Call("SetOption",126,true);Call("SetHouse",63,true);Call("GuestPreset",false);
        yield return StartCoroutine(Enter("Town_Room"));
        // bowEvent.Start enables the Town[12] listener only when the first
        // ribbon was collected. Persist it in this isolated simulation as well.
        P.isResting=false;P.Ribbon=1;StatsManager.save=true;yield return null;yield return null;
        string[] statRows=File.ReadAllLines(Path.Combine(slot,"StatsData"));
        int ribbon=Array.IndexOf(statRows[0].Split(','),"Ribbon");
        Check(ribbon>=0 && statRows[1].Split(',')[ribbon]=="1","late-game test data includes first ribbon");
        Check((bool)Get(panel,"artReady"),"gallery completed");
        Log("Audio output "+AudioSettings.outputSampleRate+" bank "+soundManager.soundST.name);
        Schedules();
        Call("Show");soundManager.soundVolume=.32f;
        var camera=soundManager.camtransform;var originalBank=soundManager.soundST;
        var local=FindObjectOfType<soundManager>();var music=local.GetComponent<AudioSource>();var bgm=music.clip;
        var before=AtRest();
        foreach(int who in new[]{1,7,10,11})Check(Present(who),"actor present "+who);
        yield return StartCoroutine(Audible(1,20/60f,101,102,103));
        yield return StartCoroutine(Audible(7,20/60f,353,354,355));
        yield return StartCoroutine(Audible(10,0,433,434,435));
        yield return StartCoroutine(Audible(11,0,119,120));
        VerifyLoop(1,3.35f,6,0,.002f);
        VerifyLoop(7,22.2f,17,0,.002f);
        VerifyLoop(11,1,1,1,.002f);
        Maid(10);ProbeOverlap();
        Check(camera==soundManager.camtransform && originalBank==soundManager.soundST && music.clip==bgm,"keeps original bank, camera and BGM");
        Check(AtRest()==before,"first floor full sequence leaves progression untouched");
        yield return StartCoroutine(Switches());
        yield return StartCoroutine(Enter("Town_Room2F"));
        P.isResting=false;Call("Show");soundManager.soundVolume=.32f;
        Check(Present(9),"upstairs goat present");
        yield return StartCoroutine(Audible(9,0,344,345,346));Goat(9);
        ResetTestTimers();Select(9,true);Step(9,.05f);
        var sounds=new List<se>(Effects(9));var special=Ambient(9);
        Call("Hide");
        yield return StartCoroutine(Enter("Town"));
        Check(State(9)==null && Quiet(sounds) && special==null,"leaving mansion removes transient and scene sources");
        P.isResting=false;Call("Show");soundManager.soundVolume=.32f;
        Check(P.Ribbon>=1 && GameObject.Find("noMaid")!=null,"original ribbon branch resolves before interaction");
        Check(Present(3),"original maid present");
        if(Present(3)){yield return StartCoroutine(Audible(3,0,433,434,435));Maid(3);}
        Call("Hide");
        yield return StartCoroutine(Enter("DepthsCamp"));
        P.isResting=false;Call("Show");soundManager.soundVolume=.32f;
        Check(Present(5),"original goat present");
        if(Present(5)){yield return StartCoroutine(Audible(5,0,344,345,346));Goat(5);}
        Call("Hide");
        yield return StartCoroutine(Enter("Town_Room2F"));
        Check(State(9)!=null && Now(9)>0 && State(5)==null,"re-entering uses saved choice and a new track");
        Call("SetHouse",63,false);
        yield return null;
        bool quiet=true;for(int id=0;id<12;id++)quiet&=State(id)==null;
        Check(quiet && GameObject.Find("FiaExhibitScene")==null,"all off leaves no track or scene source");
        Log("RESULT pass="+good+" fail="+bad);
        Application.Quit(bad==0?0:2);
    }
}
