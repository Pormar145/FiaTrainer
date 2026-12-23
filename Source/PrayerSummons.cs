using System;
using UnityEngine;
using UnityEngine.SceneManagement;
using UO=UnityEngine.Object;
using P=PlayerController;

namespace FiaTools {
    public sealed partial class Panel {
        // Indices follow the UI: up, left, right. The slots exist only in memory.
        enum Life { Free, Waiting, Casting, Fighting, Leaving, Returning }
        sealed partial class Ally {
            public readonly int id;
            public Life phase;
            public float due,hp,stun;
            public Vector3 point;
            public GameObject unit,exitFx,burst;
            public Transform fire;
            public Animator actor;
            public MonoBehaviour brain;
            public FriendAI_3 maid;
            public FriendAI victor;
            public FriendAI_2 knight;
            public UnityEngine.Experimental.Rendering.Universal.Light2D light;
            public float shineStart;
            public Ally(int index){id=index;}
            public void GetActors(){
                if(id==0){
                    maid=unit.GetComponentInChildren<FriendAI_3>(true);
                    brain=maid;actor=maid.animator;fire=maid.firePoint;exitFx=maid.destroyFX;
                }else if(id==1){
                    victor=unit.GetComponentInChildren<FriendAI>(true);
                    brain=victor;actor=victor.animator;fire=victor.firePoint;exitFx=victor.destroyFX;
                }else{
                    knight=unit.GetComponentInChildren<FriendAI_2>(true);
                    brain=knight;actor=knight.animator;fire=knight.firePoint;exitFx=knight.destroyFX;
                }
            }
            public void ReadVitals(){
                if(id==0){hp=maid.hp;stun=maid.stun;}
                else if(id==1){hp=victor.hp;stun=victor.stun;}
                else{hp=knight.hp;stun=knight.stun;}
            }
            // Fresh native controllers have a full health bar even if the
            // unit was already hurt. Restore both layers and the easing origin.
            public void SyncBars(){
                float cap=id==0?maid.maxhp:id==1?victor.maxhp:knight.maxhp;
                GameObject bar=id==0?maid.HpBar:id==1?victor.HpBar:knight.HpBar;
                GameObject delayed=id==0?maid.HpBarDelayed:id==1?victor.HpBarDelayed:knight.HpBarDelayed;
                float ratio=cap>0?Mathf.Clamp01(hp/cap):1;
                foreach(GameObject layer in new[]{bar,delayed})if(layer!=null){
                    Vector3 scale=layer.transform.localScale;
                    scale.x=ratio;layer.transform.localScale=scale;
                }
                foreach(string name in new[]{"HPpercent","HPpercentDelayed"}){
                    var field=brain.GetType().GetField(name,System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Instance);
                    if(field!=null)field.SetValue(brain,ratio);
                }
            }
            public void RestoreVitals(){
                if(id==0){maid.hp=hp;maid.stun=stun;}
                else if(id==1){victor.hp=hp;victor.stun=stun;}
                else{knight.hp=hp;knight.stun=stun;}
                SyncBars();
            }
        }
        readonly Ally[] party={new Ally(0),new Ally(1),new Ally(2)};
        int prayerFrame=-1,selectedAlly=-1,partySlot=-1,lastRetry=-1000;
        Vector3 prayerPoint;
        float showChoiceUntil;
        bool summonsFaulted;

        // Reserved for field summons. With the guide open, F belongs to GuideTick.
        const KeyCode SummonKey=KeyCode.F;
        static bool UsingPrayer(){
            Panel t=instance;
            return t!=null && !t.summonsFaulted && Input.GetKey(SummonKey) && !BlockGameInput() &&
                !P.isResting && P.hp>0 && t.chatId<0 && t.CanExplore(SceneManager.GetActiveScene()) &&
                !Input.GetKeyDown(KeyCode.F6) && !Input.GetKeyDown(KeyCode.F7) && !Input.GetKeyDown(KeyCode.F8);
        }
        public static float PrayerAxis(string axis){
            return UsingPrayer()?0f:Input.GetAxisRaw(axis);
        }
        public static bool PrayerHeld(KeyCode healingKey){
            return UsingPrayer() || (healingKey!=SummonKey && Input.GetKey(healingKey));
        }
        public static bool PrayerGate(){
            Panel t=instance;
            if(t==null)return false;
            if(!UsingPrayer() || !P.ishealing){
                t.EndAim();
                return false;
            }
            // Never run any part of S's heal path, including bonus-rune effects.
            try{t.ChooseAlly();}catch(Exception ex){t.StopBrokenSummons(ex);}
            return true;
        }
        void EndAim(){
            if(prayerFrame<0)return;
            prayerFrame=-1;selectedAlly=-1;
            HidePrayerMenu();
        }
        void CancelPrayer(){
            tradeCandidate=-1;
            if(prayerFrame>=0 && player!=null && P.ishealing){
                P.ishealing=false;
                player.moveSpeed=player.walkSpeed;
            }
            EndAim();
        }
        void ChooseAlly(){
            int frame=Time.frameCount;
            if(prayerFrame==frame)return;
            if(prayerFrame<0){
                selectedAlly=-1;
                if(!cachingSummons && frame-lastRetry>300 &&
                    (prayerMenu==null || Array.IndexOf(summonTemplates,null)>=0)){
                    lastRetry=frame;StartCoroutine(PrepareSummons());
                }
            }
            prayerFrame=frame;
            if(selectedAlly>=0){
                if(Time.time>=showChoiceUntil)HidePrayerMenu();
                else AimAt(prayerPoint,selectedAlly);
                return;
            }
            prayerPoint=FindPrayerPoint();
            AimAt(prayerPoint,-1);
            int choice=Input.GetKeyDown(KeyCode.UpArrow)?0:Input.GetKeyDown(KeyCode.LeftArrow)?1:
                Input.GetKeyDown(KeyCode.RightArrow)?2:-1;
            if(choice<0)return;
            Ally a=party[choice];
            if(a.phase==Life.Leaving)return;
            if(a.phase==Life.Waiting)ClearAlly(a,false);
            else if(a.phase!=Life.Free)Retire(a,false);
            else{
                if(!CanAfford())return;
                a.point=prayerPoint;
                if(summonTemplates[choice]!=null && prayerMenu!=null)StartCast(a);
                else if(cachingSummons)a.phase=Life.Waiting;
                else return;
            }
            selectedAlly=choice;showChoiceUntil=Time.time+.105f;
            AimAt(prayerPoint,choice);
        }
        static bool CanAfford(){
            return P.Maxsoul>0 && P.soul>0 && P.soul+P.Maxsoul*.0000002f>=P.Maxsoul/3f;
        }
        void StartCast(Ally a){
            if(!CanAfford()){a.phase=Life.Free;return;}
            partySlot=P.SaveDataNum;
            // No deduction until a valid model and the landing effect exist.
            MakeAlly(a,false);
            a.burst=CastAt(a.point);
            MakeSeal(a);
            a.phase=Life.Casting;
            a.due=Time.time+.5f;
            P.soul-=P.Maxsoul/3f;
            if(P.soul<P.Maxsoul*.0000002f)P.soul=0;
            P.ischangesoul=true;
        }
        static readonly Vector2[] spots={
            new Vector2(3.96f,0),new Vector2(6.65f,1.05f),new Vector2(9.23f,-.36f),
            new Vector2(6.5f,-2.45f),new Vector2(2.02f,-1.15f),new Vector2(4.10f,2.9f),new Vector2(4.1f,-3.1f),
            new Vector2(3.15f,0),new Vector2(2.4f,1.6f),new Vector2(2.4f,-1.6f),
            new Vector2(-3.96f,0),new Vector2(-3.96f,2.45f),new Vector2(-3.96f,-2.45f),
            new Vector2(1.65f,0),new Vector2(-1.65f,0),new Vector2(0,2),new Vector2(0,-2)};
        readonly RaycastHit2D[] pathHits=new RaycastHit2D[48];
        bool IsAlly(Transform node){
            foreach(Ally a in party)if(a.unit!=null && node.IsChildOf(a.unit.transform))return true;
            return false;
        }
        Vector3 FindPrayerPoint(){
            Vector3 origin=player.transform.position;
            Camera cam=Camera.main;
            Vector3 fallback=origin;
            for(int n=0;n<spots.Length;n++){
                Vector2 d=spots[n];
                if(d.x>5 && fallback==origin)continue;
                Vector3 dest=origin+new Vector3(d.x,d.y,d.y);
                if(cam!=null && cam.orthographic){
                    Vector3 screen=cam.WorldToViewportPoint(dest+Vector3.up*1.15f);
                    float w=1.64f/(cam.orthographicSize*cam.aspect);
                    if(screen.x<w || screen.x>1-w || screen.y<.085f || screen.y>.865f)continue;
                }
                Vector2 from=(Vector2)origin+Vector2.up*.28f;
                int count=Physics2D.CircleCastNonAlloc(from,.43f,d.normalized,pathHits,d.magnitude);
                bool blocked=false;
                for(int j=0;j<count;j++){
                    Collider2D c=pathHits[j].collider;
                    if(c==null || c.isTrigger || c.transform.IsChildOf(player.transform) ||
                        Physics2D.GetIgnoreLayerCollision(0,c.gameObject.layer) || IsAlly(c.transform))continue;
                    if(pathHits[j].fraction==0 && Vector2.Distance((Vector2)dest,c.ClosestPoint(dest))>.55f)continue;
                    blocked=true;break;
                }
                if(blocked)continue;
                if(fallback==origin)fallback=dest;
                bool close=false;
                foreach(Ally a in party){
                    if(a.phase==Life.Free || a.phase==Life.Returning)continue;
                    Vector3 other=a.brain!=null?a.brain.transform.position:a.point;
                    if(((Vector2)(dest-other)).sqrMagnitude<3.8f){close=true;break;}
                }
                if(!close)return dest;
            }
            return fallback;
        }
        void BindSummons(){
            if(partySlot>=0 && partySlot!=P.SaveDataNum)ForgetParty();
            partySlot=P.SaveDataNum;
        }
        void ChangeSummonMap(Scene map){
            CancelPrayer();
            bool byCoach=coachTo==map.name;
            ResetMarch();
            bool travel=partySlot==P.SaveDataNum && !P.isDead && P.hp>0 && !CreatePlayer.specialDead &&
                player!=null && AreaMap.Allowed(map);
            foreach(Ally a in party){
                if(a.restExit && a.phase==Life.Leaving && a.unit!=null && a.restAt==map.name && partySlot==P.SaveDataNum){
                    SceneManager.MoveGameObjectToScene(a.unit,map);
                    a.restExit=false;
                    continue;
                }
                bool keep=travel && (a.phase==Life.Casting || a.phase==Life.Fighting || a.phase==Life.Returning) && a.hp>0;
                ClearAlly(a,keep);
                a.quiet=keep && !byCoach;
            }
            if(!travel)partySlot=-1;
        }
        void ForgetParty(){
            CancelPrayer();
            ResetMarch();
            foreach(Ally a in party)ClearAlly(a,false);
            partySlot=-1;
        }
        void MakeAlly(Ally a,bool travelling){
            a.unit=UO.Instantiate(summonTemplates[a.id],a.point,Quaternion.identity);
            a.unit.name="Prayer - "+prayerNames[a.id];
            a.GetActors();
            EquipMarch(a);
            if(travelling)a.RestoreVitals();else a.ReadVitals();
            a.actor.cullingMode=AnimatorCullingMode.AlwaysAnimate;
        }
        static void PassThrough(Collider2D[] mine,GameObject other){
            foreach(Collider2D c in other.GetComponentsInChildren<Collider2D>()){
                if(c.isTrigger || !c.enabled)continue;
                foreach(Collider2D m in mine)if(m.enabled && !m.isTrigger)Physics2D.IgnoreCollision(m,c,true);
            }
        }
        void Appear(Ally a,bool travelling){
            if(travelling){a.point=RejoinPoint(a);MakeAlly(a,true);}
            a.unit.SetActive(true);
            Collider2D[] mine=a.unit.GetComponentsInChildren<Collider2D>();
            PassThrough(mine,player.gameObject);
            foreach(Ally other in party)if(other!=a && other.unit!=null && other.unit.activeInHierarchy)
                PassThrough(mine,other.unit);
            a.phase=Life.Fighting;
            if(a.quiet){
                a.Walk(0);
                a.actor.Play("Idle",0,0);
                a.actor.Update(0);
            }else{
                a.actor.Play(a.id==1?"show":"ShowUp",0,0);a.actor.Update(0);
                BeginShine(a);
            }
        }
        void Retire(Ally a,bool forced){
            if(a.phase==Life.Free || a.phase==Life.Leaving)return;
            if(a.unit==null || a.brain==null){ClearAlly(a,false);return;}
            a.phase=Life.Leaving;
            a.DropRoute();
            if(a.burst!=null){UO.Destroy(a.burst);a.burst=null;}
            EndShine(a);
            // Suppress queued attacks, the native delayed destroy and any later
            // invincibility refresh. This never touches the story's own AI.
            a.brain.CancelInvoke();a.brain.StopAllCoroutines();a.brain.enabled=false;
            foreach(Collider2D c in a.unit.GetComponentsInChildren<Collider2D>(true))c.enabled=false;
            foreach(Rigidbody2D rb in a.unit.GetComponentsInChildren<Rigidbody2D>(true))rb.simulated=false;
            if(!a.unit.activeSelf)a.unit.SetActive(true);
            GameObject info=a.id==0?a.maid.Info:a.id==1?a.victor.Info:a.knight.Info;
            if(info!=null)info.SetActive(false);
            string pose=forced && a.id!=1?"StunForever":"Dead";
            a.actor.enabled=true;a.actor.speed=1;
            a.actor.Play(pose,0,0);a.actor.Update(0);
            a.due=Time.time+3f;
        }
        void ClearAlly(Ally a,bool travel){
            EndShine(a);
            if(a.burst!=null)UO.Destroy(a.burst);
            if(a.unit!=null){a.unit.SetActive(false);UO.Destroy(a.unit);}
            a.burst=a.unit=a.exitFx=null;a.actor=null;a.brain=null;a.fire=null;
            a.maid=null;a.knight=null;a.victor=null;
            a.quiet=false;a.restExit=false;a.restAt=null;
            a.DropRoute();
            a.phase=travel?Life.Returning:Life.Free;
        }
        void TickSummons(){
            if(summonsFaulted)return;
            if(prayerFrame>=0 && (prayerFrame!=Time.frameCount || !P.ishealing || !UsingPrayer()))CancelPrayer();
            if(partySlot>=0 && partySlot!=P.SaveDataNum){ForgetParty();return;}
            bool gone=P.isDead || P.hp<=0 || CreatePlayer.specialDead;
            foreach(Ally a in party){
                if(a.phase==Life.Free)continue;
                if(a.phase==Life.Leaving){
                    if(a.unit==null || Time.time>=a.due){
                        if(a.unit!=null && a.exitFx!=null && a.fire!=null)
                            UO.Instantiate(a.exitFx,a.fire.position,Quaternion.identity);
                        ClearAlly(a,false);
                    }
                    continue;
                }
                if(gone){Retire(a,true);continue;}
                if(a.phase==Life.Returning || a.phase==Life.Waiting){
                    if(P.isResting || !CanExplore(SceneManager.GetActiveScene()))continue;
                    if(a.phase==Life.Returning)Appear(a,true);
                    else if(summonTemplates[a.id]!=null && prayerMenu!=null)StartCast(a);
                    else if(!cachingSummons)ClearAlly(a,false);
                    continue;
                }
                if(a.unit==null || a.brain==null){ClearAlly(a,false);continue;}
                if(a.phase==Life.Casting){
                    TickSeal(a);
                    if(Time.time>=a.due)Appear(a,false);
                    continue;
                }
                float previous=a.hp;
                a.ReadVitals();
                if(a.hp>previous && Has(Friends))a.SyncBars();
                if(a.hp<=0){Retire(a,false);continue;}
                TickShine(a);
            }
            TickHalos();
        }
        void StopBrokenSummons(Exception error){
            if(summonsFaulted)return;
            summonsFaulted=true;
            Debug.LogWarning("[FiaTrainer] Summoning "+error);
            ForgetParty();
        }
    }
}
