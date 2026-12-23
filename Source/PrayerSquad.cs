using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using P=PlayerController;
using UO=UnityEngine.Object;

namespace FiaTools {
    public sealed partial class Panel {
        sealed partial class Ally {
            public bool quiet,restExit,ready,committed;
            public string restAt;
            public readonly List<Vector2> route=new List<Vector2>(24);
            public readonly Collider2D[] chosen=new Collider2D[1];
            public Collider2D foe,damageBox;
            public float retryRoute,scanAt,lastAdvance,progressGap;
            public Vector2 sample,intercept;
            public float seenAt,slashRange,checkPost;
            public bool canMoveShot;
            public Vector2 firingPost;
            public bool volley,platform;
            public bool Busy { get{return (id==0?maid.attackmode:id==1?victor.attackmode:knight.attackmode)!=0;} }
            public void DropRoute(){
                ready=committed=volley=platform=canMoveShot=false;checkPost=0;
                seenAt=-100;intercept=Vector2.zero;foe=chosen[0]=damageBox=null;
                route.Clear();retryRoute=scanAt=0;lastAdvance=-1;progressGap=0;
            }
            public void Walk(float speed){
                GameObject talk;
                if(id==0){maid.PlayItSelf=false;maid.moveSpeed=speed;talk=maid.Talk;}
                else if(id==1){victor.PlayItSelf=false;victor.moveSpeed=speed;talk=victor.Talk;}
                else{knight.PlayItSelf=false;knight.moveSpeed=speed;talk=knight.Talk;}
                if(talk!=null && talk.activeSelf)talk.SetActive(false);
            }
            public void Turn(float sign){
                if(Mathf.Abs(sign)<.075f)return;
                Vector3 scale=new Vector3(sign>0?1:-1,1,1);
                if(brain.transform.localScale==scale)return;
                GameObject info=id==0?maid.Info:id==1?victor.Info:knight.Info;
                GameObject talk=id==0?maid.Talk:id==1?victor.Talk:knight.Talk;
                brain.transform.localScale=scale;
                if(info!=null)info.transform.localScale=scale;
                if(talk!=null)talk.transform.localScale=scale;
            }
        }
        string coachTo;
        bool navigationFailed;
        void ResetMarch(){
            coachTo=null;postExpiry=-1;lastMarch=-1;lastStride=-10;trailCount=0;forward=Vector2.right;
            guardTick=guardRoster=-1;guardEnemy=null;viewFrame=-1;viewCamera=null;
        }
        public static void RideParty(string target){
            Panel t=instance;
            if(t!=null)t.coachTo=target!=SceneManager.GetActiveScene().name?target:null;
        }
        public static void RestParty(){
            Panel t=instance;
            if(t==null)return;
            try{
                t.CancelPrayer();t.ResetMarch();
                string here=SceneManager.GetActiveScene().name;
                foreach(Ally a in t.party){
                    if(a.phase==Life.Free)continue;
                    if(a.phase==Life.Waiting || a.phase==Life.Returning || a.phase==Life.Casting){
                        t.ClearAlly(a,false);continue;
                    }
                    t.Retire(a,false);
                    if(a.unit==null)continue;
                    // Campfire immediately reloads this same map. Carry only the
                    // inert exit animation across that reload, never a combatant.
                    a.restExit=true;a.restAt=here;
                    UO.DontDestroyOnLoad(a.unit);
                }
            }catch(Exception ex){t.StopBrokenSummons(ex);}
        }
        // Use the live gait selected by the game, including changed movement
        // stats and ground slowdowns. Attack lunges are still native.
        float PartyPace(){
            float pace=player.walkSpeed;
            if(P.isdash)pace=player.dashSpeed;
            else if(Mathf.Approximately(player.moveSpeed,player.runSpeed))pace=player.runSpeed;
            return Mathf.Max(0,pace*P.slowDown);
        }
        void EquipMarch(Ally a){
            a.DropRoute();
            float cruise=player.walkSpeed;
            if(a.id==1)a.slashRange=a.victor.attackRange;
            if(a.id==0)a.maid.walkSpeed=cruise;
            else if(a.id==1)a.victor.walkSpeed=cruise;
            else a.knight.walkSpeed=cruise;
            foreach(Collider2D c in a.unit.GetComponentsInChildren<Collider2D>(true)){
                if(c.isTrigger){
                    if(c.CompareTag("Friend"))a.damageBox=c;
                    continue;
                }
                if(c.gameObject.layer==0)c.enabled=false;
            }
            BoxCollider2D foot=a.brain.gameObject.AddComponent<BoxCollider2D>();
            foot.size=shoeSize;foot.offset=groundOffset;
        }
        static Ally Summoned(Component who){
            Panel t=instance;
            if(t!=null && !t.summonsFaulted && who!=null)
                foreach(Ally a in t.party)if(a.phase==Life.Fighting && a.brain==who)return a;
            return null;
        }
        public static bool QuietArrival(Component who){
            Ally a=Summoned(who);
            return a!=null && a.quiet;
        }
        public static void OriginalStep(Transform body,Vector3 delta){
            Panel t=instance;
            if(t!=null && !t.navigationFailed && !t.summonsFaulted){
                foreach(Ally a in t.party)
                    if(a.phase==Life.Fighting && a.brain!=null && a.brain.transform==body)return;
            }
            body.Translate(delta);
        }
        bool Marching(){
            return !navigationFailed && !summonsFaulted && player!=null && player.isActiveAndEnabled &&
                partySlot==P.SaveDataNum && !P.isDead && P.hp>0 && !P.isResting && !P.isStoryline &&
                !P.isH && !P.isConsensual && !CreatePlayer.specialDead && !UIManager.isPaused &&
                !UIManager.isMap && !UIManager.isUpgrade && !open && Time.timeScale>0;
        }
        void HaltMarch(Exception ex){
            if(navigationFailed)return;
            navigationFailed=true;
            Debug.LogWarning("[FiaTrainer] Restoring native companion movement "+ex);
        }
        public static void SquadStep(Component who,bool shown,bool stunned,float hold,ref float search){
            Ally a=Summoned(who);
            if(a==null)return;
            Panel t=instance;
            try{
                a.ready=shown && !stunned && a.hp>0 && t.Marching();
                a.committed=hold>0 || a.Busy;
                if(!a.ready || a.committed){a.lastAdvance=-1;return;}
                t.March(a);
                search=Mathf.Max(.45f,search);
            }catch(Exception ex){t.HaltMarch(ex);}
        }
        void March(Ally a){
            MarkTrail();
            Transform body=a.brain.transform;
            Vector2 pos=body.position;
            bool engage=ValidFoe(a.foe);
            Vector2 goal;
            if(engage){
                // Holding a visible target takes precedence over every follow
                // mechanism, including the off-screen / blocked recovery.
                a.lastAdvance=-1;
                goal=EngagePoint(a,pos);
            }else{
                float gap=(heroFeet-pos).magnitude,now=Time.fixedTime;
                bool tracking=gap>4.5f || (gap>2.3f && !Lane(pos,heroFeet));
                if(!tracking || a.lastAdvance<0 || gap<a.progressGap-.65f ||
                    (pos-a.sample).sqrMagnitude>1f){
                    a.sample=pos;a.progressGap=gap;a.lastAdvance=now;
                }
                if(gap>17 || (tracking && now-a.lastAdvance>1.65f)){
                    body.position=RejoinPoint(a);a.route.Clear();a.retryRoute=a.scanAt=0;
                    a.lastAdvance=-1;a.Walk(0);return;
                }
                goal=Formation(a,heroFeet);
            }
            Vector2 corner=NextCorner(a,pos,goal),delta=corner-pos;
            float remain=delta.magnitude;
            float stop=a.route.Count!=0?.05f:engage?.24f:InStride?.03f:.31f;
            if(remain<=stop){
                a.Walk(0);
                if(!engage)a.Turn(forward.x);
                else if(a.chosen[0]==null)a.Turn((FoeFoot(a.foe)-pos).x);
                return;
            }
            float speed=PartyPace();
            Vector2 step=delta*(Mathf.Min(remain,speed*Time.fixedDeltaTime)/remain);
            body.position=Ground(pos+step);
            if(a.chosen[0]==null)a.Turn(delta.x/remain);
            a.Walk(speed);
        }
    }
}