using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using UO=UnityEngine.Object;
using P=PlayerController;

namespace FiaTools{
    internal sealed partial class AreaMap {
        enum Kind { Hero, Camp, Coach, Rare, Gate, Common }
        sealed class Pin {
            internal Kind type;
            internal Vector2 world, pos, anchor;
            internal string label, sprite;
            internal bool shown, linked, inactive;
            internal Vector2 landing;
            internal Rect tag;
            internal Pin(Kind k,Vector2 at,string name,string img){type=k;world=at;label=name;sprite=img;}
        }
        readonly List<Pin> marks=new List<Pin>();
        int gates, rare, common, links, inactiveGates, camps;
        Rect area;
        string areaName;
        Scene scene;
        // The pickup captions in the Chinese text table differ from some of the short inventory names.
        static readonly string[] spells={"","雨","暴雨","彩虹","黑暗","深渊","丘","山","土壤","土地","天空","树","森林","光芒","生命之光","河川","湖泊","大海","雷电","雷电枪","噬魂","暴食","灵魂","灵魂枪","外壳","火焰","爆炸","简化","眼睛"};
        static string ItemLabel(PickUp p){
            if(p.IsRuin) return p.ruinNum>0 && p.ruinNum<spells.Length?"符文 · "+spells[p.ruinNum]:"符文";
            if(p.IsHp)return "血量等级 +1";
            if(p.IsVit)return "体力等级 +1";
            if(p.IsSoul)return "灵魂等级 +1";
            if(p.IsSlot)return "符文槽 +1";
            if(p.IsChapel2FKey)return "礼拜堂侧门钥匙";
            if(p.IsThiefKey)return "盗贼钥匙";
            if(p.IsHotelKey)return "205房钥匙";
            if(p.IsOceanKid)return "海洋神之子";
            if(p.IsSkyKid)return "天空神之子";
            if(p.IsAbyssKid)return "深渊神之子";
            if(p.IsRibbon2)return "成对的蓝色缎带";
            if(p.IsRibbon)return "蓝色缎带";
            if(p.IsHolyBlood)return "圣血";
            if(p.IsHolyHair)return "圣发";
            if(p.IsGodSoulStone)return "神之灵魂石";
            if(p.IsSoulStone)return "灵魂石";
            if(p.IsMoney)return "金钱 +"+p.moneyNum;
            return "道具";
        }
        static bool Finished(GameObject manager,int number){
            if(manager==null || number<0)return false;
            PickUpManager p=manager.GetComponent<PickUpManager>();
            return p!=null && p.picks!=null && number<p.picks.Count && p.picks[number].PickUp==1;
        }
        // Read the in-memory state only. This also catches a pickup before its GameObject disappears.
        static bool Unclaimed(PickUp p){
            return p!=null && p.spot!=null && !Finished(p.Manager,p.num);
        }
        void Item(PickUp p,Vector2 pos,bool chest){
            bool notable=!p.IsMoney && !p.IsSoulStone;
            string desc=ItemLabel(p);
            if(chest)desc="宝箱 · "+desc;
            marks.Add(new Pin(notable?Kind.Rare:Kind.Common,pos,desc,notable?"rare":"spot"));
            if(notable)rare++;else common++;
        }
        static bool Enabled(Behaviour part){
            if(part==null || !part.isActiveAndEnabled)return false;
            var col=part.GetComponent<Collider2D>();
            return col==null || col.enabled;
        }
        static Vector2 Center(Component part){
            var col=part.GetComponent<Collider2D>();
            if(col!=null){
                return col.transform.TransformPoint(col.offset);
            }
            return part.transform.position;
        }
        void Exit(Behaviour source,string dest,Vector2 landing,bool lift=false){
            if(string.IsNullOrEmpty(dest) || source==null || source.gameObject.scene!=scene)return;
            bool inactive=!Enabled(source);
            // Same-room transfers in Town have several mutually exclusive scripts at one gate.
            if(inactive && dest==scene.name)return;
            Vector2 origin=Center(source);
            string desc=Passage(scene.name,dest,origin,landing);
            if(lift)desc="升降台 · "+desc;
            bool house=scene.name=="Town" && dest=="Town";
            // A gate may contain two trigger scripts and a pair of direction sensors.
            if(house)origin=new Vector2(150.65f,-4.25f);
            foreach(Pin other in marks){
                if(other.type==Kind.Gate && (origin-other.world).sqrMagnitude<.5f && other.label==desc)return;
            }
            Vector2 delta=landing-origin;
            if(lift || (delta.sqrMagnitude>100f && dest!=scene.name) || delta.sqrMagnitude<.01f){
                var r=area;
                float horizontal=(origin.x-r.center.x)/r.width;
                float vertical=(origin.y-r.center.y)/r.height;
                delta=source is TeleportDoor?Vector2.up:new Vector2(horizontal,vertical);
            }
            if(house)delta=Vector2.up;
            int direction=Mathf.Abs(delta.x)>Mathf.Abs(delta.y)?(delta.x<0?2:3):(delta.y>=0?0:1);
            var pin=new Pin(Kind.Gate,origin,desc,"gate"+direction);
            pin.inactive=inactive;
            if(dest==scene.name && !house && (landing-origin).sqrMagnitude>64f){
                pin.landing=landing;
                pin.linked=true;
            }
            marks.Add(pin);
            gates++;
        }
        internal static bool SavedAt(string name,int camp){
            return string.Equals(CreatePlayer.sceneName,name,StringComparison.Ordinal) && CreatePlayer.CampFire==camp;
        }
        void Camp(Behaviour trigger,int number,string transfer){
            // SaveFps hides the LifeLight child when the player is far away.
            // It is still a real save point. Restrict the scan to scene instances and never wake the object.
            if(trigger==null || trigger.gameObject.scene!=scene)return;
            bool here=SavedAt(scene.name,number);
            string title=here?"当前复活点":"篝火";
            if(scene.name=="Tutorial")title+=" "+number;
            if(!string.IsNullOrEmpty(transfer)){
                gates++;
                title+=" · 休息后前往"+Caption(transfer);
            }
            marks.Add(new Pin(Kind.Camp,Center(trigger),title,"camp"));
            camps++;
        }
        // One fixed bell per travel scene. Ashley and her Travel trigger move or disappear.
        // Never activate a bell, invoke a trigger, or write to StationData while opening the map.
        Pin coach;
        string coachState,coachHint;
        void CollectCoach(){
            coach=null;coachState=coachHint=null;
            Journal.Site stop;
            if(!Journal.index.TryGetValue("r."+scene.name,out stop) || stop.source!=Journal.Source.Station)return;
            // The bell's origin is at the foot of the pole. Aim at the actual attack
            // trigger, with the surveyed journal coordinates as fallback for unloaded bells.
            Vector2 at=stop.at;
            foreach(global::ring bell in Resources.FindObjectsOfTypeAll<global::ring>()){
                if(bell==null || bell.gameObject.scene!=scene || bell.num!=stop.value)continue;
                if(bell.GetComponent<Collider2D>()!=null)at=Center(bell);
                break;
            }
            coach=new Pin(Kind.Coach,at,"马车站","coach");
            marks.Add(coach);
            int route=-1;
            StationManager manager=UO.FindObjectOfType<StationManager>();
            if(manager!=null && manager.gameObject.scene==scene && manager.stations!=null &&
               manager.stations.Count>0 && manager.stations[0]!=null){
                int[] open=manager.stations[0].PickUp;
                if(open!=null && stop.value>=0 && stop.value<open.Length)route=open[stop.value];
            }
            if(global::map.carPosition==scene.name){
                coachState="车已到站";
                coachHint="马车在站，靠近车夫按 A 互动。";
            }else if(route==0){
                coachState="未解锁";
                coachHint="攻击车铃召来马车，解锁此站。";
            }else{
                coachState=route==1?"已解锁":"召车铃";
                coachHint="攻击车铃召车，再找车夫互动。";
            }
        }
        void Collect(Scene target,Vector2 hero){
            scene=target;
            areaName=Caption(scene.name);
            Place place;
            area=places.TryGetValue(scene.name,out place)?place.extent:new Rect(hero.x-16f,hero.y-10f,32,20);
            marks.Clear();gates=rare=common=links=inactiveGates=camps=0;
            marks.Add(new Pin(Kind.Hero,hero,"当前位置","hero"));
            foreach(Campfire p in UnityEngine.Resources.FindObjectsOfTypeAll<Campfire>())Camp(p,p.campNum,null);
            // The bed in ChurchSecret saves before transferring. Use one marker for its two functions.
            foreach(SleepTeleport p in UnityEngine.Resources.FindObjectsOfTypeAll<SleepTeleport>())Camp(p,p.campNum,p.targetScene);
            CollectCoach();
            var inBoxes=new HashSet<PickUp>();
            foreach(Chest box in UO.FindObjectsOfType<Chest>()){
                if(!Enabled(box) || box.gameObject.scene!=scene || box.Treasure==null)continue;
                global::Event evt=box.GetComponent<global::Event>();
                if(evt!=null && (evt.isTrigger || Finished(evt.Manager,evt.num)))continue;
                PickUp treasure=box.Treasure.GetComponentInChildren<PickUp>(true);
                if(Unclaimed(treasure) && inBoxes.Add(treasure))Item(treasure,Center(box),true);
            }
            foreach(PickUp p in UO.FindObjectsOfType<PickUp>()){
                if(p.gameObject.scene!=scene || !Enabled(p) || inBoxes.Contains(p) || !Unclaimed(p))continue;
                Item(p,p.transform.position,false);
            }
            // Include switches and disabled gate colliders without activating their GameObjects.
            // Exit rejects prefab assets and objects belonging to a different scene.
            foreach(TeleportSence p in UnityEngine.Resources.FindObjectsOfTypeAll<TeleportSence>())Exit(p,p.targetScene,p.pos);
            foreach(TeleportDoor p in UnityEngine.Resources.FindObjectsOfTypeAll<TeleportDoor>())Exit(p,p.targetScene,p.pos);
            foreach(Elevator p in UnityEngine.Resources.FindObjectsOfTypeAll<Elevator>())Exit(p,p.targetScene,p.pos,true);
            foreach(Elevator2 p in UnityEngine.Resources.FindObjectsOfTypeAll<Elevator2>())Exit(p,p.targetScene,p.pos,true);
            foreach(TeleportInScene p in UO.FindObjectsOfType<TeleportInScene>())if(p.targetPostion!=null)Exit(p,scene.name,p.targetPostion.transform.position);
            foreach(TeleportInScene2 p in UO.FindObjectsOfType<TeleportInScene2>())if(p.targetPostion!=null)Exit(p,scene.name,p.targetPostion.transform.position);
            marks.Sort(delegate(Pin a,Pin b) {
                int order=a.type.CompareTo(b.type);
                if(order!=0)return order;
                int row=b.world.y.CompareTo(a.world.y);
                return row!=0?row:a.world.x.CompareTo(b.world.x);
            });
            // Pad for newly spawned objects outside the normal footprint, including the player.
            foreach(Pin q in marks){
                if(q.inactive){
                    inactiveGates++;
                    q.label="未开放 · "+q.label;
                }
                if(q.linked){
                    links++;
                    if(scene.name=="DepthsMaze1")q.label="通道 "+links.ToString("00");
                }
                area.xMin=Mathf.Min(area.xMin,q.world.x-3);
                area.yMin=Mathf.Min(area.yMin,q.world.y-3);
                area.xMax=Mathf.Max(area.xMax,q.world.x+3);
                area.yMax=Mathf.Max(area.yMax,q.world.y+3);
            }
        }
    }
}