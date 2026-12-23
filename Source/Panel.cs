using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using P = PlayerController;
using UO = UnityEngine.Object;

namespace FiaTools {
    // The only persistent object. All injected calls have simple, version-checked entry points.
    public sealed partial class Panel : MonoBehaviour {
        static Panel instance;
        static int closedFrame = -1;
        const int Friends = 1, Residents = 126, Health = 128, Energy = 256, Spirit = 512, Poise = 1024;
        int options = Friends;
        AreaMap atlas;
        bool mapOpen,guideOpen,returnToGuide;
        P player;
        StatsManager stats;
        RuinManager runes;
        WeaponManager weapons;
        UIManager ui;
        Hpbar hud;
        int backedUp = -1;
        bool open, wasVisible;
        int openScene, openSlot;
        float oldScale, hintUntil;
        CursorLockMode oldLock;
        BaseInputModule[] modules = new BaseInputModule[0];
        string status = "", hint = "";
        bool warning;
        int page;
        static readonly string Root = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Personal), "FiaAdventureData");
        static string Config { get { return Path.Combine(Root, "FiaTrainer"); } }
        static string SaveName { get { return "Save" + P.SaveDataNum.ToString("00"); } }
        static string SaveDir { get { return Path.Combine(Root, SaveName); } }

        public static void Boot() {
            if (instance != null) return;
            try {
                GameObject go = new GameObject("FiaTrainer");
                UO.DontDestroyOnLoad(go);
                instance = go.AddComponent<Panel>();
                SceneManager.sceneLoaded+=instance.ReadConversations;
                instance.BeginSummons();
                instance.LoadOptions();
                instance.ReadStyles();
                instance.ReadHouse();
                instance.InitGuestLooks();
                instance.Welcome();
            } catch (Exception ex) { Debug.LogWarning("[FiaTrainer] Startup " + ex); }
        }
        public static void Bind(P who) {
            Boot();
            if (instance == null) return;
            instance.player = who;
            instance.BindSummons();
            instance.backedUp = -1;
            instance.page = 0;
            instance.Welcome();
        }
        bool Has(int bit) { return (options & bit) != 0; }
        void LoadOptions() {
            try {
                string file = Path.Combine(Config,"options.txt");
                int v;
                if (File.Exists(file) && int.TryParse(File.ReadAllText(file),out v) && v>=0 && v<=2047) options=v;
            } catch (Exception ex) { Debug.LogWarning("[FiaTrainer] Settings " + ex.Message); }
        }
        void SetOption(int bits, bool on) {
            options = on ? (options | bits) : (options & ~bits);
            RefreshResidents();
            try {
                Directory.CreateDirectory(Config);
                File.WriteAllText(Path.Combine(Config,"options.txt"),options.ToString());
                Say((bits & Residents)!=0 ? "设置已保存。符合条件的角色会在原据点出现。" : "设置已保存，所有存档共用。");
            } catch (Exception ex) { Fail("设置只在本次运行生效", ex); }
        }
        // Back up before touching any permanent field. An IO error cancels the edit.
        bool BackupSlot(string file) {
            if (!Ready() || openSlot != P.SaveDataNum || P.SaveDataNum < 1 || P.SaveDataNum > 4) {
                Say("尚未读入有效的存档，请回到游戏后重试。",true);
                return false;
            }
            try {
                using (FileStream test=File.Open(Path.Combine(SaveDir,file),FileMode.Open,FileAccess.Write,FileShare.Read)) {}
            } catch(Exception ex) { Fail("存档文件不可写，本次修改已取消",ex); return false; }
            if (backedUp==P.SaveDataNum) return true;
            try {
                if(!File.Exists(Path.Combine(SaveDir,"StatsData"))) throw new IOException("StatsData");
                string to = Path.Combine(Config,"Backups",SaveName+"_"+DateTime.Now.ToString("yyyyMMdd_HHmmss_fff"));
                Directory.CreateDirectory(to);
                foreach (string item in Directory.GetFiles(SaveDir)) {
                    File.Copy(item, Path.Combine(to,Path.GetFileName(item)), false);
                }
                backedUp=P.SaveDataNum;
                Debug.Log("[FiaTrainer] Backup " + to);
                return true;
            } catch (Exception ex) { Fail("备份失败，本次修改已取消",ex); return false; }
        }
        void Say(string msg,bool error=false) { status=msg; warning=error; }
        void Fail(string msg,Exception ex) {
            Say(msg+"。请检查日志及存档文件。",true);
            Debug.LogWarning("[FiaTrainer] "+msg+" "+ex);
        }
        void Welcome() {
            hint = "F6 手记  /  F7 全图  /  F8 助手  /  长按 "+SummonKey+" 召唤  /  友军无敌" + (Has(Friends) ? "已开" : "已关");
            hintUntil = Time.realtimeSinceStartup+5f;
        }
        public static bool BlockGameInput() {
            return (instance!=null && instance.open) || (closedFrame>=0 && Time.frameCount==closedFrame);
        }
        public static void Protect(Component who) {
            if (instance==null || !instance.Has(Friends) || who==null) return;
            FriendAI a=who as FriendAI;
            if (a!=null) { a.hp=Mathf.Max(1f,a.maxhp); a.stun=Mathf.Max(1f,a.Maxstun); a.fireTimes=0; return; }
            FriendAI_2 b=who as FriendAI_2;
            if (b!=null) { b.hp=Mathf.Max(1f,b.maxhp); b.stun=Mathf.Max(1f,b.Maxstun); b.fireTimes=0; return; }
            FriendAI_3 c=who as FriendAI_3;
            if (c!=null) { c.hp=Mathf.Max(1f,c.maxhp); c.stun=Mathf.Max(1f,c.Maxstun); c.fireTimes=0; }
        }
        static float CapHp { get { return Mathf.Max(1f,P.maxhp + P.maxhpTemp); } }
        public static void Maintain() {
            Panel t=instance;
            if(t==null || (t.options & (Health|Energy|Spirit|Poise))==0 || t.player==null ||
                P.isDead || P.isStoryline || P.isH || P.isConsensual || CreatePlayer.specialDead) return;
            if (t.Has(Health)) {
                if(P.hp<CapHp) { P.hp=CapHp; P.ischangehp=true; }
                P.fireTimes=0;
            }
            if (t.Has(Energy) && P.vit<P.maxvit) { P.vit=P.maxvit; P.ischangevit=true; }
            if (t.Has(Spirit) && P.soul<P.Maxsoul) { P.soul=P.Maxsoul; P.ischangesoul=true; }
            if (t.Has(Poise) && P.stun<P.Maxstun) P.stun=P.Maxstun;
        }
        bool Ready() {
            return player!=null && stats!=null && stats.stats.Count>0 && !P.isDead && !P.isStoryline && !P.isH;
        }
        void Show() { BeginOverlay(false); }
        void BeginOverlay(bool forMap) {
            if(open) return;
            CancelPrayer();
            nearId=-1; DismissSpeech();
            openScene=SceneManager.GetActiveScene().handle;
            openSlot=P.SaveDataNum;
            if(!forMap){
                stats=FindObjectOfType<StatsManager>();
                ui=FindObjectOfType<UIManager>();
                runes=FindObjectOfType<RuinManager>();
                weapons=FindObjectOfType<WeaponManager>();
            }
            oldScale=Time.timeScale;
            oldLock=Cursor.lockState;
            wasVisible=Cursor.visible;
            open=true;
            hintUntil=0;
            try {
                modules=FindObjectsOfType<BaseInputModule>();
                for(int i=0;i<modules.Length;i++) {
                    if(modules[i].enabled) modules[i].enabled=false;
                    else modules[i]=null;
                }
                Cursor.lockState=CursorLockMode.None;
                Cursor.visible=true;
                Time.timeScale=0;
                if(!forMap){SelectPage(Ready() ? page : 5);ResetEditorKeys();}
            } catch(Exception ex) { Hide(); Debug.LogWarning("[FiaTrainer] Open " + ex); }
        }
        bool CanExplore(Scene scene){return !open && MapAvailable(scene);}
        bool MapAvailable(Scene scene){
            return player!=null && player.isActiveAndEnabled && AreaMap.Allowed(scene) &&
                !P.isStoryline && !P.isH && !P.isDead && !P.isConsensual && !CreatePlayer.specialDead &&
                !UIManager.isPaused && !UIManager.isMap && !UIManager.isUpgrade && (open?oldScale:Time.timeScale)>0;
        }
        void OpenGuide(bool resume){
            Scene scene=SceneManager.GetActiveScene();
            if(!CanExplore(scene) || AreaMap.Journal.Region(scene.name)<0 || P.SaveDataNum<1 || P.SaveDataNum>4)return;
            try{
                BeginOverlay(true);
                if(!open)return;
                if(canvas==null)MakeCanvas();
                if(atlas==null)atlas=new AreaMap(canvas.transform,font);
                guideOpen=true;nearId=-1;
                canvas.gameObject.SetActive(true);
                atlas.OpenGuide(scene,SaveDir,player.transform.position,resume);
            }catch(Exception ex){
                Hide();
                Debug.LogWarning("[FiaTrainer] Journal "+ex);
                hint="手记暂不可用，稍后再按 F6 试试。";
                hintUntil=Time.realtimeSinceStartup+3.5f;
            }
        }
        void MenuToMap(){
            if(!open || mapOpen || guideOpen || chatId>=0)return;
            if(Dirty()){
                Say("本页有未应用的修改。请先应用或还原输入，再打开全图。",true);
                return;
            }
            if(!MapAvailable(SceneManager.GetActiveScene())){
                Say("请在能自由行动时查看场景全图。",true);
                return;
            }
            Hide();
            OpenMap();
        }
        void GuideToMap(){
            var chosen=atlas.Selection();
            Hide();
            OpenMap();
            if(mapOpen){
                returnToGuide=true;
                atlas.Focus(chosen);
            }
        }
        void OpenMap(){
            Scene scene=SceneManager.GetActiveScene();
            if(!CanExplore(scene))return;
            try {
                BeginOverlay(true);
                if(!open)return;
                if(canvas==null)MakeCanvas();
                if(atlas==null)atlas=new AreaMap(canvas.transform,font);
                mapOpen=true;
                nearId=-1;
                canvas.gameObject.SetActive(true);
                atlas.Open(scene,player.transform.position);
                Cursor.visible=false;
            } catch(Exception ex) {
                Hide();
                Debug.LogWarning("[FiaTrainer] Atlas startup "+ex);
                hint="地图暂不可用，稍后再按 F7 试试。";
                hintUntil=Time.realtimeSinceStartup+3.5f;
            }
        }
        void Hide() {
            if(!open) return;
            returnToGuide=false;
            if(guideOpen){
                guideOpen=false;
                try{if(atlas!=null)atlas.CloseGuide();}
                catch(Exception ex){Debug.LogWarning("[FiaTrainer] Journal close "+ex);}
            }
            if(mapOpen){
                mapOpen=false;
                try{if(atlas!=null)atlas.Close();}
                catch(Exception ex){Debug.LogWarning("[FiaTrainer] Atlas close "+ex);}
            }
            EndTalk();
            stylesPage=housePage=guestStyleTab=false;
            open=false;ResetEditorKeys();
            if(menuBackdrop!=null)menuBackdrop.gameObject.SetActive(false);
            if(canvas!=null) canvas.gameObject.SetActive(false);
            closedFrame=Time.frameCount;
            Time.timeScale=oldScale;
            Cursor.lockState=oldLock;
            Cursor.visible=wasVisible;
            for(int i=0;i<modules.Length;i++) if(modules[i]!=null) modules[i].enabled=true;
            modules=new BaseInputModule[0];
        }
        void OnDestroy() { if(instance==this) { ReleaseSummons(); SceneManager.sceneLoaded-=ReadConversations; SceneManager.sceneLoaded-=CaptureArt; EndActivation(); Hide(); ClearExhibits(); FreeHouseArt(); ReleaseCellArt(); if(atlas!=null)atlas.Release(); InkArt.Release(); instance=null; } }
        // Keep keyboard actions in one place, so opening a map cannot also open the editor or dialogue.
        bool RouteKeys(bool f6,bool f7,bool esc,bool f8){
            if(guideOpen){
                if(esc || f6 || f8 || player==null || !player.isActiveAndEnabled || P.isStoryline ||
                   P.isH || P.isDead || P.isConsensual || CreatePlayer.specialDead)Hide();
                else if(f7)GuideToMap();
                return true;
            }
            if(f6 && (mapOpen || !open)){
                bool resume=mapOpen && returnToGuide;
                if(mapOpen)Hide();
                OpenGuide(resume);return true;
            }
            return HandleKeys(f7,esc,f8);
        }
        bool HandleKeys(bool f7,bool esc,bool f8){
            if(mapOpen) {
                if(f7 || esc || f8 || player==null || !player.isActiveAndEnabled ||
                   P.isStoryline || P.isH || P.isDead || P.isConsensual || CreatePlayer.specialDead)Hide();
                return true;
            }
            if(f7 && chatId<0){if(open)MenuToMap();else OpenMap();return true;}
            if(f8){if(open)Hide();else Show();return true;}
            if(open && esc){
                if(chatId<0 && !shopping && focus>=0){openingFrame=Time.frameCount;EditorBack();}else Hide();
                return true;
            }
            return false;
        }
        void Update() {
            TickArt();
            TickHouse();
            if(open && (openScene!=SceneManager.GetActiveScene().handle || openSlot!=P.SaveDataNum)) { Hide(); return; }
            if(RouteKeys(Input.GetKeyDown(KeyCode.F6),Input.GetKeyDown(KeyCode.F7),Input.GetKeyDown(KeyCode.Escape),Input.GetKeyDown(KeyCode.F8)))return;
            try { InteractionKeys(); } catch(Exception ex) { Hide(); Debug.LogWarning("[FiaTrainer] Interaction "+ex); }
        }
        void LateUpdate() {
            try { TickSummons(); } catch(Exception ex) { StopBrokenSummons(ex); }
            if(player!=null && (CapHp>200 || P.maxvit>300 || P.Maxsoul>200)) FitBars();
            if (open) {
                Time.timeScale=0;
                if(Cursor.visible==mapOpen)Cursor.visible=!mapOpen;
            }
            try {
                if(guideOpen){
                    int command=atlas.GuideTick();
                    if(command==1)Hide();
                    else if(command==2)GuideToMap();
                    return;
                }
                if(mapOpen){
                    if(atlas.Tick()){
                        bool showJournal=atlas.guideClick, resume=returnToGuide;
                        Hide();
                        if(showJournal)OpenGuide(resume);
                    }
                    return;
                }
                RenderOverlay();
            }
            catch(Exception ex) {
                hintUntil=0;
                Hide();
                Debug.LogWarning("[FiaTrainer] Overlay " + ex);
            }
        }
        void FitBars() {
            if(hud==null && Time.frameCount%15==0) hud=FindObjectOfType<Hpbar>();
            if(hud==null) return;
            Fit(hud.HpBar,hud.HpOutline,490);
            Fit(hud.VitBar,hud.VitOutline,492);
            Fit(hud.SoulBar,hud.SoulOutline,496);
        }
        static void Fit(UnityEngine.UI.Slider bar,UnityEngine.UI.Image frame,float width) {
            if(bar==null || frame==null) return;
            Vector3 s=bar.transform.localScale;
            if(s.x<=6f) return;
            bar.transform.localScale=new Vector3(6f,s.y,s.z);
            RectTransform t=frame.rectTransform;
            t.sizeDelta=new Vector2(width,t.sizeDelta.y);
        }
    }
}
