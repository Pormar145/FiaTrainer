using System;
using System.Collections.Generic;
using UnityEngine;

namespace FiaTools {
    public sealed partial class Panel {
        // Use the same ground plane and footprint as the hero. The Friend damage
        // colliders belong to the animation and must not be scaled or repositioned.
        static readonly Vector2 groundOffset=new Vector2(0,.29f);
        static readonly Vector2 shoeSize=new Vector2(.48f,.36f);
        const int solidLayers=(1<<0)|(1<<8);
        readonly RaycastHit2D[] floorHits=new RaycastHit2D[24];
        readonly Collider2D[] floorChecks=new Collider2D[24];
        readonly Vector2[] trail=new Vector2[70];
        int trailHead,trailCount;
        float lastMarch=-1,lastStride=-10;
        Vector2 heroFeet,forward=Vector2.right;
        bool InStride {get{return Time.fixedTime-lastStride<.22f;}}

        bool Solid(Collider2D c){
            if(c==null || c.isTrigger)return false;
            Rigidbody2D body=c.attachedRigidbody;
            if(body!=null && body.bodyType==RigidbodyType2D.Dynamic)return false;
            return !IsAlly(c.transform) && (player==null || !c.transform.IsChildOf(player.transform));
        }
        static ContactFilter2D FloorFilter(){
            ContactFilter2D f=new ContactFilter2D();
            f.SetLayerMask(solidLayers);f.useTriggers=false;
            return f;
        }
        bool FreeFloor(Vector2 pos){
            int n=Physics2D.OverlapBox(pos+groundOffset,shoeSize,0,FloorFilter(),floorChecks);
            for(int i=0;i<n;i++)if(Solid(floorChecks[i]))return false;
            return n<floorChecks.Length;
        }
        bool Lane(Vector2 src,Vector2 dst){
            Vector2 move=dst-src;
            float len=move.magnitude;
            if(len<.005f)return true;
            Vector2 start=src+groundOffset;
            int count=Physics2D.BoxCast(start,shoeSize,0,move/len,FloorFilter(),floorHits,len);
            for(int i=0;i<count;i++){
                RaycastHit2D hit=floorHits[i];
                if(!Solid(hit.collider))continue;
                // An actor pressed against a wall must be allowed to step away.
                if(hit.distance<.001f){
                    Vector2 outwards=start-hit.collider.ClosestPoint(start);
                    if(outwards.sqrMagnitude>.0001f && Vector2.Dot(outwards,move)>=-.0001f && FreeFloor(dst))continue;
                }
                return false;
            }
            return count<floorHits.Length;
        }
        static Vector3 Ground(Vector2 v){return new Vector3(v.x,v.y,v.y);}
        void MarkTrail(){
            if(lastMarch==Time.fixedTime)return;
            lastMarch=Time.fixedTime;
            Vector2 pos=player.transform.position,shift=pos-heroFeet;
            if(trailCount==0 || shift.sqrMagnitude>25){
                trailCount=0;trailHead=0;forward=Vector2.right;lastStride=-10;
            }else if(shift.sqrMagnitude>.000016f){
                forward=shift.normalized;lastStride=lastMarch;
            }
            heroFeet=pos;
            if(trailCount==0 || (trail[trailHead]-pos).sqrMagnitude>.16f){
                trailHead=(trailHead+1)%trail.Length;trail[trailHead]=pos;
                trailCount=Mathf.Min(trailCount+1,trail.Length);
            }
        }
        static float Flank(int slot){return slot==0?0:slot==1?1:-1;}
        static Vector2 SideOf(Vector2 v){return new Vector2(-v.y,v.x);}
        readonly Vector2[] posts=new Vector2[3];
        Vector2 postOwner,postDirection;
        float postExpiry=-1;
        int postMask;
        bool ClearPost(int slot,Vector2 hero,Vector2 candidate,bool strict){
            Vector2 offset=candidate-hero;
            // Leave the player visible even when the room is shallow.
            if(strict && Mathf.Abs(offset.x)<1.2f && Mathf.Abs(offset.y)<2.75f)return false;
            for(int i=0;i<slot;i++)if((postMask&(1<<i))!=0){
                Vector2 d=candidate-posts[i];
                if(strict ? Mathf.Abs(d.x)<1.27f && Mathf.Abs(d.y)<2.26f : d.sqrMagnitude<.9f)return false;
            }
            return Lane(hero,candidate) && FreeFloor(candidate);
        }
        Vector2 Post(int slot,Vector2 hero){
            float sign=Flank(slot);
            Vector2 right=SideOf(forward);
            Vector2 ahead=forward*(slot==0?3.38f:1.77f);
            Vector2 wing=right*sign*1.86f;
            Vector2 ideal=hero+ahead+wing;
            if(ClearPost(slot,hero,ideal,true))return ideal;
            // Near a wall the lead fighter's shorter post can consume both
            // shoulders. Try a wider front line before turning back.
            if(slot!=0){
                Vector2 wide=hero+forward*1.48f+right*sign*2.52f;
                if(ClearPost(slot,hero,wide,true))return wide;
            }
            // First shorten the lead on approach to a wall. A clear forward
            // shoulder is preferable to a point directly behind the player.
            for(int n=0;n<2;n++){
                Vector2 shortLead=hero+ahead*(n==0?.68f:.43f)+wing*(n==0?.82f:.62f);
                if(ClearPost(slot,hero,shortLead,true))return shortLead;
            }
            if(InStride && ClearPost(slot,hero,hero+ahead*.44f+wing*.55f,false))
                return hero+ahead*.44f+wing*.55f;
            // The shoulders may be blocked by furniture at a station or indoors.
            // Reserve a different place for each slot, in a deterministic order.
            for(int n=0;n<8;n++){
                float turn=(slot==2?-1:1)*((n%2==0?1:-1)*(1+n/2))*Mathf.PI*.25f;
                Vector2 v=forward*Mathf.Cos(turn)+right*Mathf.Sin(turn);
                Vector2 goal=hero+v*(n<2?2.88f:2.36f);
                if(ClearPost(slot,hero,goal,true))return goal;
            }
            // Leave a sight line to the hero in furnished rooms. Try offsets
            // just off the vertical axis, then an open L-shaped approach.
            if(!InStride){
                for(int n=0;n<8;n++){
                    Vector2 outwards=new Vector2((n&1)==0?.77f:-.77f,(n&2)==0?-3.14f:3.14f);
                    Vector2 bend=hero+outwards;
                    if(n<4){if(ClearPost(slot,hero,bend,true))return bend;}
                    else{
                        Vector2 floor=bend+Vector2.right*((n&1)==0?1.93f:-1.93f);
                        bool free=FreeFloor(floor) && Lane(hero,bend) && Lane(bend,floor);
                        for(int i=0;i<slot && free;i++)if((postMask&(1<<i))!=0 && (floor-posts[i]).sqrMagnitude<2.4f)free=false;
                        if(free)return floor;
                    }
                }
            }
            int back=Mathf.Min(trailCount-1,3+slot*3);
            if(back>0){
                Vector2 old=trail[(trailHead+trail.Length-back)%trail.Length];
                if(ClearPost(slot,hero,old,false))return old;
            }
            for(int n=0;n<12;n++){
                float angle=(slot*3+n)*Mathf.PI/4;
                Vector2 goal=hero+new Vector2(Mathf.Cos(angle),Mathf.Sin(angle))*(n<8?1.42f:.8f);
                if(ClearPost(slot,hero,goal,false))return goal;
            }
            return hero;
        }
        Vector2 Formation(Ally a,Vector2 hero){
            int mask=1<<a.id;
            foreach(Ally b in party)if(b.phase==Life.Fighting || b.phase==Life.Returning || b.phase==Life.Casting)
                mask|=1<<b.id;
            if(mask!=postMask || postOwner!=hero || postDirection!=forward || Time.fixedTime>=postExpiry){
                postOwner=hero;postDirection=forward;postMask=mask;postExpiry=Time.fixedTime+.18f;
                for(int i=0;i<3;i++)if((mask&(1<<i))!=0)posts[i]=Post(i,hero);
            }
            return posts[a.id];
        }
        Vector3 RejoinPoint(Ally a){
            return Ground(Formation(a,player.transform.position));
        }
        // One reusable local A* scratch grid for all three agents. Probe actual
        // colliders on demand, so opening a gate never leaves a stale map mesh.
        const int grid=49,mid=grid/2,sourceCell=mid*grid+mid;
        const float spacing=.6f;
        readonly float[] gCost=new float[grid*grid],estimate=new float[grid*grid];
        readonly int[] prevCell=new int[grid*grid],frontier=new int[grid*grid];
        readonly byte[] visitedCell=new byte[grid*grid];
        static Vector2 CellPoint(int cell,Vector2 origin){
            return origin+new Vector2(cell%grid-mid,cell/grid-mid)*spacing;
        }
        static float HCost(Vector2 pos,Vector2 goal){return (goal-pos).magnitude*1.08f;}
        bool FindDetour(Ally a,Vector2 origin,Vector2 goal){
            Array.Clear(visitedCell,0,visitedCell.Length);
            int openCount=1;
            frontier[0]=sourceCell;gCost[sourceCell]=0;estimate[sourceCell]=0;
            visitedCell[sourceCell]=1;
            for(int expanded=0;expanded<160 && openCount>0;expanded++){
                int best=0;
                for(int i=1;i<openCount;i++)if(estimate[frontier[i]]<estimate[frontier[best]])best=i;
                int cell=frontier[best];frontier[best]=frontier[--openCount];
                visitedCell[cell]=2;
                Vector2 p=CellPoint(cell,origin);
                if(cell!=sourceCell && Lane(p,goal)){
                    a.route.Add(goal);
                    for(int n=cell;n!=sourceCell;n=prevCell[n])a.route.Add(CellPoint(n,origin));
                    return true;
                }
                int x=cell%grid,y=cell/grid;
                for(int oy=-1;oy<=1;oy++)for(int ox=-1;ox<=1;ox++){
                    if((ox==0 && oy==0) || x+ox<0 || x+ox>=grid || y+oy<0 || y+oy>=grid)continue;
                    int next=cell+ox+oy*grid;
                    if(visitedCell[next]==2)continue;
                    float d=gCost[cell]+(ox!=0 && oy!=0?spacing*1.414214f:spacing);
                    if(visitedCell[next]!=0 && gCost[next]<=d)continue;
                    Vector2 point=CellPoint(next,origin);
                    if(!Lane(p,point))continue;
                    if(visitedCell[next]==0){frontier[openCount++]=next;visitedCell[next]=1;}
                    prevCell[next]=cell;gCost[next]=d;estimate[next]=d+HCost(point,goal);
                }
            }
            return false;
        }
        Vector2 NextCorner(Ally a,Vector2 pos,Vector2 goal){
            if(Lane(pos,goal)){a.route.Clear();a.retryRoute=0;return goal;}
            if(a.route.Count>1 && (a.route[0]-goal).sqrMagnitude>4)a.route.Clear();
            if(a.route.Count==1 && (pos-a.route[0]).sqrMagnitude<.1f){a.retryRoute=0;a.route.Clear();}
            if(a.route.Count==0 && Time.fixedTime>=a.retryRoute){
                a.retryRoute=Time.fixedTime+.3f+.05f*a.id;
                // Prefer the player's actual path to a blind search, especially
                // around a sequence of corners or a door narrower than a cell.
                if(!ValidFoe(a.foe) && (pos-heroFeet).sqrMagnitude>10 && !Lane(pos,heroFeet)){
                    for(int j=0;j<trailCount;j++){
                        Vector2 p=trail[(trailHead+trail.Length-j)%trail.Length];
                        if((pos-p).sqrMagnitude<.22f || (pos-p).sqrMagnitude>145)continue;
                        if(!Lane(pos,p))continue;
                        a.route.Add(p);break;
                    }
                }
                if(a.route.Count==0)FindDetour(a,pos,goal);
            }
            // The list is reversed. Walk to the furthest visible corner, never
            // clipping the edge of a wall with a diagonal centre-line ray.
            for(int k=0;k<a.route.Count;k++){
                Vector2 p=a.route[k];
                if((pos-p).sqrMagnitude<.008f || !Lane(pos,p))continue;
                if(k+1<a.route.Count)a.route.RemoveRange(k+1,a.route.Count-k-1);
                return p;
            }
            a.route.Clear();
            return pos;
        }
    }
}