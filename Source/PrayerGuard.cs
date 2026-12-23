using System;
using UnityEngine;
using System.Reflection;
using P=PlayerController;

namespace FiaTools {
    public sealed partial class Panel {
        static readonly Collider2D[] noFoe=new Collider2D[0];
        readonly Collider2D[] contacts=new Collider2D[192];
        static bool ValidFoe(Collider2D c){
            return c!=null && c.enabled && c.gameObject.activeInHierarchy;
        }
        static bool EnemyTag(Collider2D c,int id){
            return c.CompareTag("Enemy") || c.CompareTag("Enemy_noblood") ||
                c.CompareTag("Enemy_noblood_weak") || (id==2 && c.CompareTag("Enemy_weak"));
        }
        // The game also gives Enemy tags to rabbits, inert breakable props,
        // and the separate body left by a defeated enemy. Even a dead body
        // can still have the old parent AI in its transform chain.
        static bool Combatant(Collider2D c){
            return c.GetComponentInParent<ObjectExplosion>()==null && c.GetComponentInParent<Bunny>()==null &&
                   c.GetComponentInParent<ObjectFire>()==null && c.GetComponentInParent<EnemyAI_32>()==null;
        }
        static Vector2 FoeFoot(Collider2D c){
            Rigidbody2D rb=c.attachedRigidbody;
            Vector2 p=c.bounds.center;
            if(rb!=null && (rb.position-p).sqrMagnitude<25)return rb.position;
            return p-Vector2.up*Mathf.Min(.95f,c.bounds.extents.y*.6f);
        }
        // All three allies look at the actual camera rectangle, including its
        // offset at map edges. Facing, running and the hero's position do not
        // revoke a lock. A short grace period smooths camera-edge flicker.
        const float OutOfViewGrace=.72f;
        Camera viewCamera;
        int viewFrame=-1;
        Vector2 viewCentre,viewHalf;
        readonly RaycastHit2D[] shotHits=new RaycastHit2D[64];
        void RefreshView(){
            if(viewFrame==Time.frameCount)return;
            viewFrame=Time.frameCount;
            if(viewCamera==null || !viewCamera.isActiveAndEnabled)viewCamera=Camera.main;
            if(viewCamera!=null && viewCamera.orthographic){
                viewCentre=viewCamera.transform.position;
                viewHalf=new Vector2(viewCamera.orthographicSize*viewCamera.aspect,viewCamera.orthographicSize);
            }else{
                viewCentre=(Vector2)player.transform.position+Vector2.up;
                viewHalf=new Vector2(12.8f,8);
            }
        }
        bool InSight(Collider2D target){
            Bounds b=target.bounds;
            Vector2 off=(Vector2)b.center-viewCentre;
            return Mathf.Abs(off.x)<=viewHalf.x+b.extents.x && Mathf.Abs(off.y)<=viewHalf.y+b.extents.y;
        }
        // A ledge can stop a foot collider while still admitting the game's
        // sword projectiles. Use the projectile layer and its native blockers.
        // The ranged wind-up raises the real fire point by 5.37 units.
        // Testing at the idle height would turn a low damageWall at the lip
        // of a platform into an invisible wall. No physics layers are changed.
        static Vector2 Muzzle(Vector2 pos,Collider2D target,bool volley){
            float side=target.transform.position.x<pos.x?-1:1;
            return pos+new Vector2(.219f*side,volley?7.45f:2.08f);
        }
        bool ClearShot(Ally a,Collider2D target,Vector2 at,bool volley){
            Vector2 start=Muzzle(at,target,volley);
            Vector2 move=(Vector2)target.transform.position-start;
            float distance=move.magnitude;
            if(distance<.12f)return true;
            if(distance>a.victor.slashspeed*a.victor.bulletDeleteTime)return false;
            int layer=(volley?a.victor.bulletPrefab2:a.victor.bulletPrefab).layer;
            int count=Physics2D.RaycastNonAlloc(start,move/distance,shotHits,distance);
            for(int i=0;i<count;i++){
                Collider2D c=shotHits[i].collider;
                if(c==null || c==target || Physics2D.GetIgnoreLayerCollision(layer,c.gameObject.layer))continue;
                if(c.CompareTag("block") || c.CompareTag("EnemyBlock") || c.CompareTag("CanBreak"))return false;
            }
            return count<shotHits.Length;
        }
        // The native FixedUpdate only clears pending wind-ups when it has
        // a target. Clear those flags on target loss, never a fired attack,
        // an active animation or either cooldown. Only the summon is passed.
        const BindingFlags privateInstance=BindingFlags.Instance|BindingFlags.NonPublic;
        static readonly FieldInfo slashPending=typeof(FriendAI).GetField("attack",privateInstance);
        static readonly FieldInfo volleyPending=typeof(FriendAI).GetField("attack2",privateInstance);
        static readonly FieldInfo prepareLeft=typeof(FriendAI).GetField("prepareTimer",privateInstance);
        static readonly FieldInfo aimLeft=typeof(FriendAI).GetField("directionTimer",privateInstance);
        static void LowerWeapon(Ally a){
            if(a.id!=1 || a.victor==null || a.victor.attackmode!=0)return;
            slashPending.SetValue(a.victor,false);
            volleyPending.SetValue(a.victor,false);
            prepareLeft.SetValue(a.victor,0f);
            aimLeft.SetValue(a.victor,0f);
            a.committed=false;
        }
        bool HasApproach(Vector2 from,Vector2 to){
            Vector2 delta=to-from;
            return delta.sqrMagnitude<.9f || Lane(from,to-delta.normalized*.68f);
        }
        void LockOn(Ally a,Collider2D target,Vector2 pos){
            // A repeated empty scan must not clear a detour or restart the stuck timer.
            if(ReferenceEquals(a.foe,target))return;
            LowerWeapon(a);
            a.foe=target;a.chosen[0]=null;a.checkPost=0;a.canMoveShot=false;
            a.volley=a.platform=false;
            a.retryRoute=0;a.route.Clear();a.lastAdvance=-1;
            if(a.id==1)a.victor.attackRange=a.slashRange;
            if(target==null)return;
            a.seenAt=Time.time;
            Vector2 foot=FoeFoot(target);
            Vector2 approach=foot-(Vector2)player.transform.position;
            if(approach.sqrMagnitude<.25f)approach=foot-pos;
            a.intercept=approach.sqrMagnitude<.0025f?Vector2.right:approach.normalized;
            a.platform=target.GetComponentInParent<EnemyAI_9>()!=null;
        }
        void Survey(Ally a,Vector2 pos){
            a.scanAt=Time.time+.105f;
            RefreshView();
            // Scan the viewport, not a direction cone measured from the hero.
            int n=Physics2D.OverlapBoxNonAlloc(viewCentre,viewHalf*2,0,contacts);
            Collider2D result=null;
            float best=float.PositiveInfinity;
            for(int i=0;i<n;i++){
                Collider2D c=contacts[i];
                if(!ValidFoe(c) || !EnemyTag(c,a.id) || !InSight(c) || !Combatant(c))continue;
                Vector2 foot=FoeFoot(c);
                float d=(pos-foot).magnitude;
                float score=d+.15f*((Vector2)player.transform.position-foot).magnitude;
                bool approach=HasApproach(pos,foot);
                // Send melee units to reachable enemies first. Leave the
                // unobstructed cross-gap shot to Victor when there is one.
                if(a.id==1){
                    bool ranged=!approach || ((Vector2)c.transform.position-pos).sqrMagnitude>a.slashRange*a.slashRange;
                    bool shot=ClearShot(a,c,pos,ranged);
                    if(!shot)score+=approach?7:40;
                    else if(!approach && d<14.7f)score-=5;
                }else if(!approach)score+=16;
                if(a.foe==c)score-=1.7f;
                if(score>=best)continue;
                result=c;best=score;
            }
            if(result!=null || !ValidFoe(a.foe) || Time.time-a.seenAt>OutOfViewGrace)LockOn(a,result,pos);
        }
        public static Collider2D[] PartyTargets(Vector2 center,float radius,Component who){
            Ally a=Summoned(who);
            if(a==null || instance.navigationFailed)return Physics2D.OverlapCircleAll(center,radius);
            Panel t=instance;
            try{
                a.chosen[0]=null;
                if(!t.Marching()){if(a.foe!=null)t.LockOn(a,null,center);return noFoe;}
                return t.ChooseTarget(a,center,radius);
            }catch(Exception ex){t.HaltMarch(ex);return Physics2D.OverlapCircleAll(center,radius);}
        }
        Collider2D[] ChooseTarget(Ally a,Vector2 pos,float radius){
            RefreshView();
            if(ValidFoe(a.foe) && EnemyTag(a.foe,a.id)){
                if(InSight(a.foe)){
                    a.seenAt=Time.time;
                    // The hero walking away does not trigger retargeting.
                    // If a solid wall leaves no shot or close approach, let
                    // the ally intercept another enemy in the same viewport.
                    if(!a.committed && Time.time>=a.scanAt){
                        bool blocked=a.id==1?a.checkPost>0 && !a.canMoveShot:!HasApproach(pos,FoeFoot(a.foe));
                        if(blocked)Survey(a,pos);
                    }
                }else if(Time.time>=a.scanAt)Survey(a,pos);
            }else{
                if(!ReferenceEquals(a.foe,null)){
                    LockOn(a,null,pos);a.scanAt=0;
                }
                if(Time.time>=a.scanAt)Survey(a,pos);
            }
            if(!ValidFoe(a.foe))return noFoe;
            Vector2 enemy=FoeFoot(a.foe);
            float distance=(enemy-pos).magnitude;
            bool walk=HasApproach(pos,enemy);
            if(a.id==1){
                float aimRange=((Vector2)a.foe.transform.position-pos).magnitude;
                bool wasAiming=a.victor.targetEnemy!=null;
                if(!a.committed){
                    // Keep the two original attacks, cooldowns, wind-up, projectiles
                    // and damage. A close target across a gap needs the volley too.
                    bool separate=!walk || (a.platform && Mathf.Abs(pos.y-enemy.y)>3f);
                    a.volley=separate || aimRange>a.slashRange;
                    a.victor.attackRange=separate?0:a.slashRange;
                }
                // Do not tear down a release because the animated sword has
                // moved during the attack. The native projectile owns collisions.
                if(aimRange>=radius || (!a.committed && !ClearShot(a,a.foe,pos,a.volley))){
                    if(wasAiming)LowerWeapon(a);
                    return noFoe;
                }
                a.canMoveShot=false;a.checkPost=0;
            }else if(!a.committed && (!walk || distance>5.15f))return noFoe;
            a.chosen[0]=a.foe;
            return a.chosen;
        }
        // When a solid wall really blocks the projectile, take a short,
        // walkable side step or close the distance. Never shoot through it.
        bool FiringPost(Ally a,Vector2 pos,Vector2 end){
            if(a.canMoveShot && (a.firingPost-pos).sqrMagnitude<.08f)a.canMoveShot=false;
            if(Time.time<a.checkPost)return a.canMoveShot;
            a.checkPost=Time.time+.32f;
            a.canMoveShot=false;
            Vector2 dir=(end-pos).normalized;
            Vector2 across=SideOf(dir);
            float limit=a.victor.detectionRange;
            for(int n=1;n<=5;n++){
                for(int k=0;k<5;k++){
                    Vector2 step=k==0?dir:k==1?across:k==2?-across:k==3?(dir+across)*.707f:(dir-across)*.707f;
                    Vector2 next=pos+step*(n*.85f);
                    float d=((Vector2)a.foe.transform.position-next).magnitude;
                    if(d>=limit || !FreeFloor(next) || !Lane(pos,next))continue;
                    bool ranged=d>a.slashRange || !HasApproach(next,end) || (a.platform && Mathf.Abs(next.y-end.y)>3);
                    if(!ClearShot(a,a.foe,next,ranged))continue;
                    a.firingPost=next;a.canMoveShot=true;return true;
                }
            }
            return false;
        }
        Vector2 FrontEdge(Vector2 pos,Vector2 target){
            Vector2 direct=target-pos;
            float len=direct.magnitude;
            if(len<.1f)return pos;
            Vector2 dir=direct/len;
            int n=Physics2D.BoxCast(pos+groundOffset,shoeSize,0,dir,FloorFilter(),floorHits,len);
            float safe=len;
            for(int i=0;i<n;i++)if(Solid(floorHits[i].collider))safe=Mathf.Min(safe,floorHits[i].distance);
            return pos+dir*Mathf.Max(0,safe-.3f);
        }
        Vector2 EngagePoint(Ally a,Vector2 pos){
            Vector2 end=FoeFoot(a.foe);
            // Keep a clear firing position instead of charging through it.
            if(a.id==1){
                if(a.chosen[0]!=null && a.volley)return pos;
                if(a.chosen[0]==null && FiringPost(a,pos,end))return a.firingPost;
            }
            Vector2 centre=end-a.intercept*(a.id==1?3.4f:1.85f);
            Vector2 wing=SideOf(a.intercept)*Flank(a.id)*1.15f;
            if(a.platform && !HasApproach(pos,end))return FrontEdge(pos,end);
            if(FreeFloor(centre+wing) && Lane(pos,centre+wing))return centre+wing;
            if(FreeFloor(centre) && Lane(pos,centre))return centre;
            Vector2 near=end+(pos-end).normalized*(a.id==1?3.4f:1.8f);
            if(FreeFloor(near))return near;
            if(FreeFloor(centre))return centre;
            return FrontEdge(pos,end);
        }
        // A regular enemy can aim at a living shield in its line of approach.
        // This is local to combat coordinates and never alters the Player tag.
        float guardTick=-1,guardRoster=-1,guardDistance;
        bool guardAvailable,guardFound;
        Component guardEnemy;
        Vector3 guardPosition;
        static bool ResolveGuard(Component enemy){
            Panel t=instance;
            if(t==null || t.navigationFailed || t.summonsFaulted)return false;
            try{
                float tick=Time.fixedTime;
                if(t.guardRoster!=tick){
                    t.guardRoster=tick;t.guardAvailable=false;
                    foreach(Ally a in t.party)if(a.ready && a.phase==Life.Fighting){
                        t.guardAvailable=t.Marching();break;
                    }
                }
                if(!t.guardAvailable || enemy==null)return false;
                if(t.guardTick!=tick || t.guardEnemy!=enemy){
                    t.guardTick=tick;t.guardEnemy=enemy;t.guardFound=t.ClosestGuard(enemy);
                }
                return t.guardFound;
            }catch(Exception ex){t.HaltMarch(ex);return false;}
        }
        bool ClosestGuard(Component enemy){
            Vector2 hero=player.transform.position,foe=enemy.transform.position;
            Vector2 axis=foe-hero;
            float range=axis.magnitude;
            if(range>23 || range<.72f)return false;
            axis/=range;
            float best=Mathf.Min(11f,range-.22f);
            bool found=false;
            foreach(Ally a in party){
                if(!a.ready || a.phase!=Life.Fighting || a.hp<=0 || a.brain==null || !a.brain.isActiveAndEnabled ||
                    a.damageBox==null || !a.damageBox.enabled || !a.damageBox.gameObject.activeInHierarchy)continue;
                Vector3 model=a.brain.transform.position;
                Vector2 pos=model,off=pos-hero;
                float distance=(foe-pos).magnitude;
                if(distance>=best || off.sqrMagnitude>529f || Vector2.Dot(off,axis)<.3f ||
                    (distance>3.5f && Mathf.Abs(Vector2.Dot(off,SideOf(axis)))>2.35f))continue;
                if(distance>.85f && !Lane(pos,foe+(pos-foe).normalized*.75f))continue;
                guardPosition=model;guardDistance=best=distance;found=true;
            }
            return found;
        }
        public static Vector3 GuardAim(Vector3 hero,Component enemy){
            return ResolveGuard(enemy)?instance.guardPosition:hero;
        }
        public static float GuardRange(float current,Component enemy){
            return ResolveGuard(enemy)?instance.guardDistance:current;
        }
    }
}