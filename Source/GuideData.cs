using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.SceneManagement;
using UO=UnityEngine.Object;
using P=PlayerController;

namespace FiaTools {
    internal sealed partial class AreaMap {
    internal sealed partial class Journal {
        internal enum State { Ready, Caution, Locked, Missed, Done, Owned, Here, Station, Saved, Open, Site, Unknown }
        internal sealed class Entry {
            internal string id,title,action,note;
            internal Site target;
            internal State state;
            internal int priority,sort;
            internal bool Current {get{return state==State.Ready || state==State.Caution || state==State.Site;}}
            internal Entry(string id,string title,Site target,string action,string note,State state,int priority){
                this.id=id;this.title=title;this.target=target;this.action=action;this.note=note;
                this.state=state;this.priority=priority;
            }
        }
        internal sealed class Progress {
            internal string scene,saveScene;
            internal Vector2 player;
            internal int camp,slot,souls,egg,ocean,sky,abyss,badge,hair,blood,sword,ribbon,chapel,lower,hotel,thief;
            internal int money,donation,upgrades;
            internal bool[] rune=new bool[29],station=new bool[28];
            internal readonly HashSet<string> events=new HashSet<string>(StringComparer.Ordinal);
            internal readonly HashSet<string> unread=new HashSet<string>(StringComparer.Ordinal);
            internal readonly HashSet<string> visible=new HashSet<string>(StringComparer.Ordinal);
            internal bool towerChoice;
            internal int Children {get{return (ocean==1?1:0)+(sky==1?1:0)+(abyss==1?1:0);}}
            internal bool Relics {get{return blood==2 && hair==2 && sword>=2;}}
            internal static string EventName(string scene){return scene=="Tutorial"?"Tutotial":scene;}
            internal static string Canon(string area){return area=="Tutotial"?"Tutorial":area;}
            internal bool Has(string scene,int i){return events.Contains(scene+"."+i);}
            void Remember(string name,int id){
                if(!string.IsNullOrEmpty(name)&&id>=0)events.Add(Canon(name)+"."+id);
            }
            // A different scene may own the condition. Only inspect files from the active slot.
            // Missing event files mean the scene has not yet created its list. A failed read is distinct.
            void ReadArea(string location,string name){
                string path=Path.Combine(location,EventName(name)+"OnecEventData");
                try{
                    if(!File.Exists(path))return;
                    using(var file=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete))
                    using(var input=new StreamReader(file)){
                        var header=input.ReadLine();
                        if(header==null || header.Trim()!="PickUp"){unread.Add(name);return;}
                        string line;int i=0;
                        while((line=input.ReadLine())!=null){
                            int bit;
                            if(int.TryParse(line.Trim(),out bit)){
                                if(bit==1)Remember(name,i);
                            }else if(line.Length>0)unread.Add(name);
                            i++;
                        }
                    }
                }catch(IOException){unread.Add(name);}
                 catch(UnauthorizedAccessException){unread.Add(name);}
            }
            internal static Progress Capture(Scene area,string slotDir,Vector2 hero){
                Progress p=new Progress{
                    scene=area.name,player=hero,saveScene=CreatePlayer.sceneName,camp=CreatePlayer.CampFire,slot=P.SaveDataNum,
                    souls=P.SoulOfOldGod,egg=P.EggOfGod,ocean=P.OceanKid,sky=P.SkyKid,abyss=P.AbyssKid,
                    badge=P.SkullBadge,hair=P.HolyHair,blood=P.HolyBlood,sword=P.HolySword,ribbon=P.Ribbon,
                    chapel=P.Chapel2FKey,lower=P.DownTownKey,hotel=P.HotelKey,thief=P.ThiefKey,
                    money=(int)P.money,donation=(int)P.DonateMoney,upgrades=(int)P.UpgradeTimes
                };
                if(p.slot>=1 && p.slot<=4 && Directory.Exists(slotDir)){
                    foreach(string name in places.Keys)if(Region(name)>=0)p.ReadArea(slotDir,name);
                } else p.unread.Add(area.name);
                var rm=UO.FindObjectOfType<RuinManager>();
                if(rm!=null&&rm.ruins!=null&&rm.ruins.Count>0&&rm.ruins[0].PickUp!=null){
                    var ids=rm.ruins[0].PickUp;
                    for(int i=0;i<ids.Length&&i<28;i++)p.rune[i+1]=ids[i]>0;
                }
                var sm=UO.FindObjectOfType<StationManager>();
                if(sm!=null&&sm.stations!=null&&sm.stations.Count>0&&sm.stations[0].PickUp!=null){
                    var ids=sm.stations[0].PickUp;
                    for(int i=0;i<ids.Length && i<p.station.Length;i++)p.station[i]=ids[i]==1;
                }
                // Include events already triggered in this frame, before the game's next disk write.
                foreach(var m in UO.FindObjectsOfType<PickUpManager>()){
                    if(m.gameObject.scene!=area||m.picks==null)continue;
                    for(int i=0;i<m.picks.Count;i++)if(m.picks[i]!=null&&m.picks[i].PickUp==1)p.Remember(m.Name,i);
                }
                foreach(var e in UO.FindObjectsOfType<global::Event>()){
                    if(!e.isTrigger || e.gameObject.scene!=area || e.Manager==null)continue;
                    var m=e.Manager.GetComponent<PickUpManager>();
                    if(m!=null)p.Remember(m.Name,e.num);
                }
                foreach(var cur in UO.FindObjectsOfType<PickUp>()){
                    if(cur.gameObject.scene!=area||!Enabled(cur)||!Unclaimed(cur)||cur.Manager==null)continue;
                    var m=cur.Manager.GetComponent<PickUpManager>();
                    if(m!=null)p.visible.Add(Canon(m.Name)+"."+cur.num);
                }
                p.towerChoice=area.name=="PantheonTop" && (UO.FindObjectOfType<DawnLight>()!=null||UO.FindObjectOfType<JumpDown>()!=null);
                return p;
            }
        }
        internal readonly Progress p;
        internal readonly int region;
        internal readonly List<Entry> main=new List<Entry>(),side=new List<Entry>();
        internal readonly List<Entry>[] local=new List<Entry>[regions.Length];
        internal readonly int[] count=new int[regions.Length],found=new int[regions.Length];
        internal Journal(Progress snapshot){
            p=snapshot;
            region=Region(p.scene);
            for(int i=0;i<local.Length;i++)local[i]=new List<Entry>();
            MainStory();SideStories();Collectibles();
            main.Sort(Compare);side.Sort(Compare);
            foreach(var group in local)group.Sort(Compare);
        }
        bool F(string id){return p.events.Contains(id);}
        bool Here(params string[] names){return Array.IndexOf(names,p.scene)>=0;}
        bool In(int i){return region==i;}
        bool Started {get{return p.scene!="Tutorial" || F("Tutorial.5");}}
        bool City {get{return Here("Capital","CapitalRoom","Capital2","UpTown","UpTown2","WatchTowerCapital","CapitalPassage")||In(8)||In(10)||F("Capital.0")||F("Capital2.0")||F("Capital2.2")||Egg||p.station[4];}}
        bool Egg {get{return p.egg==1;}}
        bool Deep {get{return In(4)||In(5)||In(6)||In(7)||In(9)||p.lower>0||p.station[6]||F("DownTown.0")||F("Prison6.0")||p.station[9];}}
        bool CavePath {get{return In(6)||Here("Prison7")||F("Prison6.0")||F("SecretTrail3.0")||F("SecretTrail3.1")||F("ImpCave2.0")||F("ImpCave2.1")||F("Town_Room.12")||F("Town_Room.13")||F("Town.12")||p.station[6]||Seal;}}
        bool Woods {get{return F("First.9")||F("WormNest2.0")||Here("ForestInside","ForestInside2","ForestInside3","WormNest","WormNest2","ElfVillage","ElfVillage2","ElfRoom")||p.station[7]||p.station[10];}}
        bool Nina {get{return F("First.6")||F("Town_Room.1");}}
        bool NoShop {get{return F("Town_Room.16")||F("Town_Room.17")||F("UpTown2.5");}}
        bool FireKnown {get{return p.rune[25];}}
        bool LilyLost {get{return (!F("Capital2.0") && !F("Church.2") && F("Capital2.2")) || (F("SkyLand.0")&&!F("Church.2"));}}
        bool Seal {get{return F("Prison7.1") || In(9) || F("DemonRuin4.0");}}
        bool HasItem(Site target){
            if(target.rune>0 && p.rune[target.rune])return true;
            switch(target.key){
                case "Town_Room.6":return p.badge>0;
                case "Town_Room.15":return p.chapel>0;
                case "Pantheon.0":return Egg;
                case "Sewer3.1":return p.lower>0;
                case "FishingINN.0":return p.hotel>0;
                case "DownTownCamp.2":return p.thief>0;
                case "Town.13":return p.ribbon==2;
                case "SecretTrail3.1":return p.ribbon==1;
                case "FishingHamlet.4":return p.ocean==1;
                case "UpTown2.4":return p.sky==1;
                case "DepthsCamp.5":return p.abyss==1;
                case "Church3.2":return p.blood>=1;
                case "Church3.11":return p.hair>=1;
                case "Church5.3":return p.sword>=1;
                case "Church.5":return p.sword==3;
            }
            return false;
        }
        static int Compare(Entry a,Entry b){
            int n=a.sort.CompareTo(b.sort);
            return n!=0?n:a.priority.CompareTo(b.priority);
        }
        int Distance(Site site){return site.scene==p.scene?0:(Region(site.scene)==region?1:2);}
        void Add(List<Entry> page,string id,string title,string site,string action,string note,State state){
            Site target=index[site];
            if(p.unread.Contains(target.scene) && (state==State.Ready||state==State.Caution))state=State.Unknown;
            var e=new Entry(id,title,target,action,note,state,page.Count);
            int tier=e.Current?0:state==State.Locked?1:state==State.Unknown?2:state==State.Missed?3:4;
            e.sort=tier*20+Distance(target)*2+(state==State.Caution?0:1);
            page.Add(e);
        }
        void M(string id,string title,string site,string action,string note="",State state=State.Ready){ Add(main,id,title,site,action,note,state); }
        void S(string id,string title,string site,string action,string note="",State state=State.Ready){ Add(side,id,title,site,action,note,state); }
        void Lock(string id,string title,string site,string cond){S(id,title,site,cond,"满足条件后再打开手记查看下一步。",State.Locked);}
        void Miss(string id,string title,string site,string cause){S(id,title,site,cause,"此事件在当前进度下已无法按原流程触发。",State.Missed);}
        void Done(string id,string title,string site,string result){S(id,title,site,result,"",State.Done);}
    }
    }
}