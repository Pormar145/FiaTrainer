namespace FiaTools {
    internal sealed partial class AreaMap {
    internal sealed partial class Journal {
        // Status is tied to a particular acquisition event. Inventory alone never completes a location.
        void Collectibles(){
            foreach(var site in sites){
                if(site.source==Source.Trigger)continue;
                int group=Region(site.scene);
                if(group<0)continue;
                string id=site.key,action="",note="",title=site.name;
                State status=State.Ready;
                bool done=site.flag>=0&&F(id);
                if(site.IsItem){
                    count[group]++;
                    if(done)found[group]++;
                }
                switch(site.source){
                    case Source.Fire:
                        bool saved=p.saveScene==site.scene && p.camp==site.value;
                        status=saved?State.Saved:State.Site;
                        action=saved?"这里是当前复活点。在别处休息会更新复活地点。":"靠近生命之光按 A 休息，保存当前复活点。";
                        note=site.scene=="ChurchSecret"?"保持休息约 11 秒会传送到天之境。":site.scene=="FishingINN3"?"在此休息会改变旅店的道路。":"F7 的橙色火焰代表存档点。";
                        break;
                    case Source.Station:
                        status=p.station[site.value]?State.Open:State.Station;
                        action="用攻击敲铃呼叫马车，再到车站互动，选择已经开放的目的地。";
                        note="每次乘车需要 10 金币。地图上的标记对准召车铃。";
                        break;
                    case Source.Ground:
                        action="在标记位置附近寻找发光点，靠近后按互动键拾取。";
                        if(site.rune>0)note="拾取后可以在符文配置中使用。";
                        break;
                    case Source.Box:
                        action=F(site.scene+"."+site.value)?"宝箱已经打开，拾取箱旁留下的光点。":"在标记处先开宝箱，再拾取出现的光点。";
                        note="开箱与取得物品是两次独立判定。";
                        break;
                    case Source.Gift:
                        action="前往标记位置，与"+site.extra+"谈完相关对话。";
                        break;
                    case Source.Fight:
                        action="在标记附近进入战场，击败"+site.extra+"，等胜利事件结算。";
                        note=site.name.Contains("古神之魂")?"本场胜利会同时获得符文与一份古神之魂。":"由战斗胜利直接发放，无需再找光点。";
                        break;
                    case Source.Shop:
                        action="在"+site.extra+"的原商店购买，售价 "+site.value+" 金币。";
                        note="当前有 "+p.money+" 金币。"+(p.money<site.value?"还差 "+(site.value-p.money)+" 金币。":"");
                        if(site.scene=="Town_Room"){
                            if(!Nina){status=State.Locked;action="先解救遗忘之森中困在花里的妮娜，回到宅邸打开原商店。";note="原价 "+site.value+" 金币。";}
                            else if(NoShop){status=State.Missed;action="妮娜的原商店已结束营业。";note="留在据点的互动副本不补写原商店事件。";}
                            else note+="买空商店会推进妮娜的离店剧情。";
                        }else if(!F("WormNest2.0")&&!Here("ElfVillage2")){status=State.Locked;note="击败森林之神后进入精灵村。";}
                        break;
                    case Source.Point:
                        action=site.extra;note=site.note;
                        status=State.Site;
                        break;
                }
                if(site.source!=Source.Fire && site.source!=Source.Station && !done){
                    switch(id){
                        case "First.7":if(p.chapel<1)status=State.Locked;break;
                        case "SecretTrail.0":case "First.9":if(!FireKnown)status=State.Locked;break;
                        case "DownTown.0":if(p.lower<1)status=State.Locked;break;
                        case "FishingINN2.0":if(p.hotel<1)status=State.Locked;break;
                        case "FishingINN2.4":if(!F("FishingINN3.0"))status=State.Locked;break;
                        case "SecretTrail3.0":if(!CavePath&&!Here("SecretTrail3"))status=State.Locked;break;
                        case "DemonRuin2.6":if(!Seal){status=State.Locked;note="先用骷髅徽章开启地下监狱深处的封印。";}break;
                        case "Prison7.1":if(p.badge<1)status=State.Locked;break;
                        case "Church.4":if(p.hair==0||p.blood==0||p.sword==0)status=State.Locked;break;
                        case "DepthsCamp.1":if(F("Abyss.0")){status=State.Missed;note="深渊之神已倒下，原教团不再出现。";}break;
                        case "SkyLand2.0":if(!F("SkyLand.0"))status=State.Locked;break;
                        case "DemonRuin4.1":case "Beach.0":case "ChurchSecret.0":case "WormNest.3":
                            if(!Egg)status=State.Locked;break;
                        case "SecretTrail3.1":
                            if(!CavePath){status=State.Locked;note="先通过地下监狱，从监狱深处进入秘林小径。";}
                            break;
                        case "Town.13":
                            action="先交付缎带，在小恶魔巢穴深处完成复仇对话，再击败小恶魔王。回村查看女仆身边。";
                            note="这条路线会让原女仆牺牲。";
                            if(!F("ImpCave3.0"))status=F("ImpCave3.1")?State.Missed:State.Locked;
                            else if(!F("ImpCave3.1"))status=State.Locked;
                            break;
                        case "Town_Room.15":
                            action="在万神殿完成初次谈话后，与村长谈完使命，再回宅邸拾取钥匙。";
                            if(!F("Town_Room.14")){status=State.Locked;note="村长会在最后的对话后退场。";}break;
                        case "Town_Room2F.0":note="从村内房间上楼进入这间村屋。它和宅邸二楼共用一张图。";break;
                        case "DownTownCamp.2":
                            if(!F("DownTownCamp.1"))action="和东边的盗贼对话，再拾取出现的钥匙。";
                            note="开监狱、王城通道和下城住宅区的部分锁门时会用到。";break;
                        case "DownTown3.1":case "Prison4.7":case "DemonRuin2.3":
                            string gate=id=="DownTown3.1"?"DownTown3.0":id=="Prison4.7"?"Prison4.6":"DemonRuin2.2";
                            if(!F(gate)){action="检查标记处的拟态怪，先完成战斗，再拾取它留下的光点。";note="战斗结束前，光点可能尚未出现。";}
                            break;
                        case "DepthsForest2.0":
                            if(!F("DepthsForest2.1")){action="先用燃烧法术清除藤蔓，露出光点后再拾取。";if(!FireKnown)status=State.Locked;}break;
                        case "DepthsCamp.5":
                            action="击败深渊之神后返回教团，击倒兽化黑山羊，再攻击遗体或重进场景，拾取神之子。";
                            if(!F("DepthsCamp.4")){status=State.Locked;note="击倒兽化体会导致角色死亡。";}break;
                        case "UpTown2.4":
                            action="完成莉莉的王城祈祷和教堂交友。击败天空之神后，到教堂外听完托付，再拾取。";
                            if(!F("UpTown2.3")){status=LilyLost?State.Missed:State.Locked;note=LilyLost?"关键战前对话已经错过。":"听完托付后原角色会退场。";}break;
                        case "UpTown2.6":
                            action="妮娜离开宅邸后，击中她在王城上层的悬挂形态，再拾取留下的神之灵魂石。";
                            if(!F("UpTown2.5")){status=State.Locked;note="此举会让原角色永久退场。";}break;
                        case "FishingHamlet.4":
                            action="击败海洋之神，听完海岸的感谢，再回渔村。攻击受控制的公主后可拾取神之子。";
                            if(!F("FishingHamlet.3")){status=State.Locked;note="公主会永久退场，想保留她请避开攻击。";}break;
                        case "Church5.5":
                            action="完成王城陷阱房、击败克里夫后，和维克托谈完告别，再回到他原来的位置。";
                            if(!F("Church5.4"))status=State.Locked;break;
                        case "Church.5":
                            if(!F("Capital2.7")){status=State.Locked;note="先集齐三子，回王城内区完成艾莉丝菲尔头痛的对白。";}break;
                        case "Pantheon.0":
                            if(!F("Capital2.2")&&!Here("Pantheon")){status=State.Locked;note="先在王城内区击败神祇奴仆。";}break;
                        case "Pantheon.3":
                            action="在万神殿外厅，与大神官反复交谈至她赠送符文。";
                            if(!F("Pantheon.0")||p.souls<2){status=State.Locked;note="先取得神之卵，带至少两份古神之魂回来。";}break;
                        case "ElfVillage2.0":
                            if(!F("WormNest2.0")&&!Here("ElfVillage2")){status=State.Locked;note="击败森林之神，解除精灵村的封锁。";}break;
                        case "PantheonInside.0":case "PantheonTop.0":
                            if(p.souls<4 && !In(10)){status=State.Locked;note="先取得四份古神之魂，重进万神殿。";}
                            else if(p.souls<4 && !Here("PantheonInside","PantheonTop"))status=State.Locked;
                            break;
                        case "Chapel2F.0":if(!F("First.7") && p.chapel<1&&!Here("Chapel2F")){status=State.Locked;note="先从梅赛德斯宅邸的村长处取得礼拜堂侧门钥匙。";}break;
                        case "SeaCave.0":case "WormNest2.0":case "Abyss.0":case "SkyLand.0":
                            if(!Egg && !Here(site.scene)){status=State.Locked;note="神力结界需要万神殿的神之卵。";}
                            else if(id=="SkyLand.0"&&!F("Church.4")&&!p.Relics&&!Here("SkyLand")){status=State.Locked;note="先在大教堂供奉三件圣遗物，进入密室。";}
                            else if(id=="WormNest2.0"&&!Woods){status=State.Locked;note="先用带燃烧的法术烧开遗忘之森入口的藤蔓。";}
                            else if(id=="Abyss.0"&&!Seal){status=State.Locked;note="先用骷髅徽章开启地下监狱深处的封印。";}
                            break;
                    }
                    if(site.IsItem){
                        if(p.visible.Contains(id))status=State.Here;
                        if(HasItem(site)){
                            status=State.Owned;
                            note="已经持有，但该地点尚无领取记录，未计入已收集。";
                        }
                    }
                }
                if(done){
                    status=State.Done;
                    note=site.IsItem?"此处的获取事件已完成。进度按地点记录，不受消耗或装备影响。":"该地点的事件已完成。";
                }
                if(p.unread.Contains(site.scene)&&site.flag>=0&&!done){status=State.Unknown;note="此处事件记录暂时无法读取，请稍后重开手记。";}
                Entry e=new Entry(id,title,site,action,note,status,local[group].Count);
                // Keep rewards grouped by map. Always list the current room first.
                int rank=site.IsItem?0:1;
                e.sort=rank*100000+(site.scene==p.scene?0:1000+SceneRank(group,site.scene)*3)+(status==State.Done?2:0);
                local[group].Add(e);
            }
        }
        static int SceneRank(int group,string scene){return areaGroups[group].IndexOf(" "+scene+" ",System.StringComparison.Ordinal);}
    }
    }
}