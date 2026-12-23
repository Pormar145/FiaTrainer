using System;

namespace FiaTools {
    internal sealed partial class AreaMap {
    internal sealed partial class Journal {
        // Story goals describe the next action. The original game has independent flags, not a single quest stage.
        void MainStory(){
            if(p.towerChoice || F("PantheonTop.1")){
                M("light","结局 · 曙光","endLight","月神倒下后等待约 10 秒。到场地中央的金光处选择「触碰光芒」，再确认。","两处互动点会通向不同结局，选「否」可以返回。",State.Caution);
                M("dark","结局 · 黑夜","endDark","从金光正下方向南走约 11 格，在另一处互动点选择「跳下」，再确认。","此处与「触碰光芒」是两个不同的互动点。",State.Caution);
                return;
            }
            if(F("PantheonTop.0")){
                if(p.Children==3)M("moon","迎战月神","final","三位神之子齐全。完成塔顶演出后，击败月神。","胜利后稍等，场地上将出现两处结局互动点。");
                else M("nurse","结局 · 乳母","final","死亡与重生之神已经倒下。三子不足时，塔顶演出会直接进入「乳母」。","若要挑战月神，须在塔顶分流前备齐三子。",State.Caution);
                return;
            }
            if(F("PantheonInside.0") || Here("PantheonTop")){
                string tip=p.Children==3?"三子齐全，胜利后可以继续挑战月神。":"当前仅有 "+p.Children+" / 3 位神之子。在塔顶打赢会进入「乳母」。";
                if(Here("PantheonTop")) M("god","死亡与重生之神","final","在塔顶中央完成决战。最终分支取决于三位神之子的持有状态。",tip,p.Children<3?State.Caution:State.Ready);
                else M("tower","乘升降台登塔","toTop","在万神殿内殿等待战后演出结束，乘升降台前往塔顶。建议登塔前备份进度。",tip,p.Children<3?State.Caution:State.Ready);
                return;
            }
            if(p.souls>=4 || Here("PantheonInside")){
                if(Here("PantheonInside"))M("priest","击败大神官奥菲莉亚","priest","面对提议时选「否」，继续对话至开战。也可以直接攻击大神官。","选「是」会触发特殊败北。击败她后可乘升降台。",State.Caution);
                else M("hall","打开万神殿内殿","towerEntrance","四份古神之魂已齐。从王城内区北门进入万神殿，向北进内殿。若门尚未开启，重新进入万神殿。","与大神官交谈时选「否」继续主线。若要挑战月神，登塔前补齐三子。",State.Caution);
                return;
            }
            if(!Egg){
                if(F("Pantheon.0")){
                    M("eggMismatch","检查神之卵的持有状态","Pantheon.0","初次谈话已经完成，但当前没有有效的神之卵。四处神力结界检查的是持有状态。","手记只读取进度。请核对该槽中的剧情道具与原事件。",State.Unknown);
                    return;
                }
                if(F("Capital2.2") || Here("Pantheon")){
                    M("egg","取得神之卵","Pantheon.0","从王城内区北端进入万神殿。和死亡与重生之神谈完第一次对话，取得神之卵。","神之卵用来解除四处神力结界，之后各条路线可以并行。");
                }else if(Here("Capital2")||F("Capital.0")||F("Capital2.0")||p.station[4]){
                    if(!F("Capital2.0"))M("beforeLily","战前先与莉莉交谈","lilyCapital","在王城内区南段的生命之光附近找到莉莉，听完她提出祈祷的对话。","可选，但会影响天空神之子。击败神祇奴仆后，这次谈话就会消失。",State.Caution);
                    M("servant","击败神祇奴仆","Capital2.2","从王城内区向北进入战场。胜利后沿北侧通道前往万神殿。",F("Capital2.0")?"莉莉的战前对话已完成。":"收集三子前务必先和莉莉谈话。");
                }else if(Here("Capital","CapitalRoom") || In(8) || Here("UpTown","UpTown2","CapitalPassage","WatchTowerCapital")){
                    M("capital","穿过王城","vector","从王城入口进入王城，清理陷阱房的敌人，再往王城内区走。维克托会在战斗中加入。","神祇奴仆战前留意莉莉，她的对话关系到天空神之子。");
                }else if(Here("Sewer","Sewer2","Sewer3") || F("GreatBridge.0") || Deep || p.station[3]){
                    M("sewer","穿越下水道进入王城","toCapital","城外大桥东侧通往下水道。从王城下水道 Ⅱ 右上方前往王城入口，再进王城。","下水道 Ⅲ 的蛞蝓之母会掉落下城钥匙，可提前取得。");
                }else if(Here("GreatBridge")){
                    M("bridge","打通城外大桥","GreatBridge.0","从西侧篝火向东经过桥上战场，击败首领后，从东边进入王城下水道。","此战结束后，梅赛德斯宅邸里的莉莉会离开。");
                }else if(!Started){
                    M("intro","击败祭品监视者","Tutorial.5","从初始区域一路向北，沿途打开铁门，在北侧战场击败祭品监视者。","胜利后可获得黑暗符文，继续前往牺牲礼拜堂。");
                }else if(Here("Tutorial","Room","Chapel2F") && !F("First.6") && !F("Town.0") && !F("Town.2")){
                    M("room","走出牺牲礼拜堂","roomExit","经牺牲礼拜堂东厅南面的出口前往遗忘之森。西侧二楼属于后续支线。","进入森林后，先找生命之光，再从南面走向林间桥。");
                }else if(Here("Bridge") || In(2) || F("Town.0")||F("Town.2")||F("Town_Room.11")){
                    string site=Here("Bridge")?"r.Bridge":"r.Town";
                    M("travel","乘车前往城外大桥",site,"在车站用攻击敲响召车铃，再与车站互动。选择「城外大桥」方向的车站，确认乘车。","车费 10 金币。林间桥、梅赛德斯和城外大桥是最初开放的三个站点。");
                }else{
                    M("woods","前往林间桥","eastExit","到遗忘之森南缘的出口进入林间桥。桥南有车站，往东也可以先到梅赛德斯。","建议先救出困在花中的妮娜。后续可在宅邸向她购买骷髅徽章。");
                }
                return;
            }
            bool sea=!F("SeaCave.0"),wood=!F("WormNest2.0"),sky=!F("SkyLand.0"),dark=!F("Abyss.0");
            bool needLower=!Deep && (sea||dark||(wood&&!Woods&&!FireKnown));
            if(needLower){
                M("lowerKey","打开下城路线","Sewer3.1","从王城下水道前往下水道 Ⅲ，击败蛞蝓之母取得下城钥匙。回到下水道 Ⅱ 南侧，前往下城。","下城深处通往底层树林，可分头前往地下监狱和渔村。");
            }else if(!F("DownTown.0") && p.lower>0 && (sea||dark||wood) && !F("Prison6.0") && !p.station[9] && !In(5) && !In(7) && !In(9)){
                M("lower","进入下城","DownTown.0","从王城下水道 Ⅱ 南面进入下城入口，用钥匙开门。经下城深处进入底层树林。","从底层树林往西可去渔村，往南通向地下监狱。");
            }
            if(wood){
                if(Woods)M("forestGod","森林之魂 · 虫巢深处","WormNest2.0","从遗忘之森深处西段进入虫巢，持神之卵穿过结界，在虫巢深处击败森林之神。","胜利后精灵村的封锁解除，可向村内神树领取彩虹符文。");
                else if(FireKnown)M("vine","森林之魂 · 烧开藤蔓","First.9","把火焰符文编入法术，用带燃烧的攻击烧掉遗忘之森西南角的藤蔓。进入森林深处。","经森林深处西段到虫巢，在最深处挑战森林之神。");
                else if(F("Prison6.0"))M("noFire","森林之魂 · 检查火焰符文","First.9","铁处女战已完成，当前未检测到火焰符文。请检查符文栏，使用带燃烧的攻击清除藤蔓。","藤蔓位于遗忘之森西南角。",State.Unknown);
                else if(!needLower)M("fire","森林之魂 · 取得火焰符文","Prison6.0","从底层树林南端进入地下监狱。到地下监狱 Ⅵ 击败铁处女，再用火焰符文烧开遗忘之森的藤蔓。","想要援军，可先去地下监狱 Ⅳ 解救奴隶骑士。");
            }
            if(sea&&!needLower){
                if(F("FishingINN3.0")&&!F("FishingINN2.4")&&!Here("Beach","BeachStation","SeaCave")&&!F("Beach.0")&&!p.station[5]){
                    M("innExit","海洋之魂 · 旅店新路","FishingINN2.4","你已在三层休息过。回到二层，在东北方找到尽头的门，穿过去返回一层。","返抵一层后，继续向北开门就能到宁静海岸。");
                }else if(F("FishingINN2.4")&&Here("FishingINN","FishingINN2","FishingINN3")&&!F("Beach.0")&&!p.station[5]){
                    M("beachExit","海洋之魂 · 走出旅店","toBeach","从二层东北门回到旅店一层北部，经过走廊北端的大门，到宁静海岸。","海岸北边的神力结界之后就是献祭洞窟。");
                }else if(Here("Beach","BeachStation","SeaCave") || F("Beach.0") || F("FishingINN2.4") || p.station[5]){
                    M("seaGod","海洋之魂 · 献祭洞窟","SeaCave.0","由宁静海岸北侧越过神力结界，进入献祭洞窟，向北迎战海洋之神。","胜利后先回宁静海岸，找渔村公主谈话。");
                }else if(p.hotel>0 || F("FishingINN2.0") || Here("FishingINN3")){
                    if(!F("FishingINN2.0"))M("hotelDoor","海洋之魂 · 进入 205 房","FishingINN2.0","在旅店二层用钥匙打开 205 房。沿房间间的通道上到三层。","到三层的篝火休息，返回二层查找新通路。");
                    else M("innFire","海洋之魂 · 在旅店休息","c.FishingINN3.0","在旅店三层的篝火休息一次，回二层查看变化，再从旅店前往宁静海岸。","普通的旅店对话不会替代这次休息。");
                }else M("hotel","海洋之魂 · 旅店钥匙","FishingINN.0","从底层树林西部去渔村，经渔村内区进入旅店。先在一层南部拿到 205 房钥匙。","沿二层和三层通道穿过旅店，前往宁静海岸。");
            }
            if(sky){
                if(F("Church.4") || p.Relics || Here("ChurchSecret","SkyLand","SkyLand2")){
                    if(!Here("SkyLand","SkyLand2"))M("skyWay","天空之魂 · 从圣棺出发","secretCamp","由大教堂圣棺进入教堂密室。到存档点休息，保持休息约 11 秒即可前往天之境。","打倒天空之神前，要完成莉莉在大教堂的交友对话。");
                    else M("skyGod","天空之魂 · 天之境","SkyLand.0","在天之境的中央区域击败天空之神，取得古神之魂与天空符文。",F("Church.2")?"胜利后回王城上层内区找莉莉。":"莉莉的交友记录尚未完成，胜利会让她离开教堂。",F("Church.2")?State.Ready:State.Caution);
                }else{
                    if(p.blood==0)M("blood","天空之魂 · 寻找圣血","Church3.2","从王城上层内区进入大教堂。走东侧楼梯到大教堂上层，开启东侧房间的宝箱。","祭坛所需的圣发也在这张分图。");
                    if(p.hair==0)M("hair","天空之魂 · 寻找圣发","Church3.11","到大教堂上层偏北的独立房间，在宝箱里取得圣发。","圣血在同一层东侧，圣剑由骑士团长掉落。");
                    if(p.sword==0)M("sword","天空之魂 · 取得圣剑","Church5.3","从大教堂上层前往大教堂内区，击败骑士团长克里夫，完成两阶段战斗。","胜利后可留意维克托的告别与灵魂枪符文。");
                    if(p.blood!=0 && p.hair!=0 && p.sword!=0){
                        string missing=(p.hair==1?"左侧的圣发、":"")+(p.sword==1?"中央的圣剑、":"")+(p.blood==1?"右侧的圣血、":"");
                        M("altar","天空之魂 · 供奉圣遗物","Church.4","回大教堂正厅的三座祭坛，放好"+missing.TrimEnd('、')+"。","三座祭坛上全部放好后，从圣棺后的通路进入教堂密室。");
                    }
                }
            }
            if(dark){
                if(Seal)M("abyss","深渊之魂 · 前往深渊",Here("Abyss")?"Abyss.0":"abyssLift","穿过恶魔遗迹到最深处。持神之卵通过结界，乘西侧升降台进入深渊，击败深渊之神。","胜利会改变深渊教团里的黑山羊，想立约请先完成。");
                else if(p.badge<1){
                    if(!Nina)M("nina","深渊之魂 · 救出妮娜","rescueNina","击败遗忘之森中困住妮娜的花。之后前往梅赛德斯宅邸找她购买骷髅徽章。","徽章售价 500 金币。买空商店会推进她的离店剧情。");
                    else if(NoShop || F("Town_Room.6"))M("lostBadge","深渊之魂 · 核对徽章","Town_Room.6","妮娜原商店的库存或事件已结束，但没有检测到骷髅徽章。请检查剧情道具。","据点互动商店不会重复出售剧情徽章。",State.Unknown);
                    else M("badge","深渊之魂 · 购入徽章","Town_Room.6","在梅赛德斯宅邸与妮娜交谈，从原商店购买骷髅徽章，再前往地下监狱深处。",p.money<500?"还差 "+(500-p.money)+" 金币。不要买空其他商品。":"需要 500 金币，保留至少一件其他商品可避免她离店。");
                }else if(!needLower)M("seal","深渊之魂 · 解开封印","Prison7.1","从地下监狱 Ⅵ 进入深处，带骷髅徽章开启封印，经东侧通道去恶魔遗迹。","如果已救出奴隶骑士，记得在封印前和他谈完。");
            }
            if(main.Count==0)M("souls","核对古神之魂","towerEntrance","四场胜利均有记录，但古神之魂少于四份。入口根据当前持有数量判断是否开门。","请核对该槽的剧情进度与道具数量。",State.Unknown);
        }
    }
    }
}