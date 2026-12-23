using System;

namespace FiaTools {
    internal sealed partial class AreaMap {
    internal sealed partial class Journal {
        void SideStories(){
            if(!Started){
                Lock("nina","花中的商人","rescueNina","通过序章，到达遗忘之森后可以解救妮娜。");
                Lock("lily","莉莉的祈祷","lilyHome","穿过遗忘之森，前往梅赛德斯宅邸。");
                return;
            }
            Lily();Merchants();Mother();Knight();Maid();Lia();Ocean();Goat();ChurchStories();Extras();
        }
        void Lily(){
            if(!F("Town_Room.10")&&!F("GreatBridge.0")&&!F("Capital2.0")&&!F("Capital2.2")&&!F("Church.2")&&!F("UpTown2.3"))
                S("lilyHome","莉莉 · 宅邸初遇","lilyHome","在梅赛德斯宅邸的篝火附近和莉莉交谈，听完她的自我介绍。","打完城外大桥的首领，她会离开。这里的初遇独立于王城对话。",State.Caution);
            if(p.sky==1){Done("lily","莉莉 · 天空神之子","UpTown2.4","已持有天空神之子。");}
            else if(F("UpTown2.4"))Miss("lily","莉莉 · 核对托付","UpTown2.4","已有领取记录，当前没有检测到天空神之子。");
            else if(F("UpTown2.3"))S("lily","莉莉 · 拾取神之子","UpTown2.4","回到大教堂外的王城上层内区，在诀别处拾取黄色光点。","完成对白后仍需亲自拾取。");
            else if(LilyLost)Miss("lily","莉莉 · 错过交友",F("Capital2.0")?"lilyChurch":"lilyCapital",F("Capital2.0")?"击败天空之神前未完成教堂的三段交友对话。":"击败神祇奴仆前未和王城的莉莉谈完。");
            else if(!F("Capital2.0")&&!F("Church.2")){
                if(City)S("lily","莉莉 · 战前祈祷","lilyCapital","在万神殿门前的王城内区找到莉莉。完成她提出为你祈祷的谈话。","击败神祇奴仆后会错过。此处是天空神之子路线的前置。",State.Caution);
                else Lock("lily","莉莉 · 战前祈祷","lilyCapital","进入王城后，在神祇奴仆战前和莉莉交谈。");
            }else if(!F("Church.2")){
                string next=!F("Church.0")?"听完她回忆过去的初次谈话":!F("Church.1")?"继续交谈，听她谈起成为朋友":"再交谈一次，确认和她成为朋友";
                S("lily","莉莉 · 教堂交友","lilyChurch","到大教堂正厅偏左找到莉莉，"+next+"。谈到她可以反复为你祈祷。","必须在击败天空之神前谈完。",State.Caution);
            }else if(!F("SkyLand.0"))Lock("lily","莉莉 · 等待托付","UpTown2.4","教堂交友已经完成。击败天空之神后回到王城上层内区。");
            else S("lily","莉莉 · 最后的托付","UpTown2.4","从大教堂入口往左下方走，和莉莉谈完托付，再在原处拾取神之子。","这段谈话会让原角色退场。",State.Caution);
            if(F("UpTown2.3")&&F("PantheonInside.0"))S("blessing","莉莉 · 熟悉的庇护","lilyBless","重返万神殿外厅，在篝火的右上方查看留下的庇护。","这是托付后的呼应，不会让原角色重返教堂。",State.Site);
        }
        void Merchants(){
            if(F("UpTown2.5")){
                if(!F("UpTown2.6"))S("nina","妮娜 · 取回灵魂石","UpTown2.6","在王城上层内区的遗留物旁拾取神之灵魂石。");
                else Done("nina","妮娜 · 旅途终点","UpTown2.6","相关奖励已拾取。");
            }else if(F("Town_Room.17"))S("nina","妮娜 · 寻找补货人","ninaLast","前往王城上层内区查找离开宅邸的妮娜。若要保留现状，请避开她的受击范围。","击中悬挂形态会使她永久退场，并留下神之灵魂石。",State.Caution);
            else if(F("Town_Room.16")||(F("Town_Room.2")&&F("Town_Room.3")&&F("Town_Room.4")&&F("Town_Room.5")&&F("Town_Room.6")))S("nina","妮娜 · 售罄后的选择","merchant","五件商品已售完。与她谈完补货的对话后，她会离店前往王城。","希望她留下时，先不要完成这次谈话。",State.Caution);
            else if(!Nina)S("nina","妮娜 · 解救商人","rescueNina","在遗忘之森中部找到困住妮娜的花，击败它。她获救后会去梅赛德斯宅邸。","她的原商店出售通往深渊的骷髅徽章。");
            else if(!F("Town_Room.1"))S("nina","妮娜 · 宅邸开店","merchant","回梅赛德斯宅邸，与获救的妮娜谈完，打开她的原商店。","只买徽章也能推进主线，最好留一件商品。");
            else{
                int left=0;for(int i=2;i<=6;i++)if(!F("Town_Room."+i))left++;
                S("nina","妮娜 · 商店与补货","merchant","原商店还剩 "+left+" 件商品。买空后再谈补货，妮娜就会离开宅邸。","保留至少一件货物可以避开离店事件。",State.Caution);
            }
            if(!F("Town_Room2F.2"))S("witch","卡露拉 · 符文强化","witch","从梅赛德斯宅邸上二楼，和魔女谈完最初的两段对话，开启符文强化。","强化达到 3 次和 6 次时，她会换一组对话。");
            else if(p.upgrades<6)S("witch","卡露拉 · 新的对话","witch","当前已强化 "+p.upgrades+" 次。继续强化到 "+(p.upgrades<3?"3":"6")+" 次，重新进图与卡露拉交谈。","同一组对白可以重复查看。");
            else Done("witch","卡露拉 · 强化对话","witch","已达到最后一组对白的强化条件。");
        }
        void Mother(){
            if(F("Chapel2F.1"))Done("mother","母亲 · 最后的托付","mother","礼拜堂二楼的最后对话已经完成。");
            else if(F("Chapel2F.0"))S("mother","母亲 · 最后的托付","mother","在战场附近与母亲谈完最后的托付。","对话结束后原角色会消失。",State.Caution);
            else if(F("First.7")||Here("Chapel2F"))S("mother","母亲 · 礼拜堂二楼","Chapel2F.0","从侧门进入礼拜堂西厅，上二楼完成战斗，再听最后的托付。","战斗奖励为符文槽提升。");
            else if(p.chapel>=1)S("mother","母亲 · 打开侧门","First.7","回遗忘之森北侧，在最左边的礼拜堂侧门使用钥匙。从礼拜堂西厅前往二楼。");
            else if(F("Town_Room.14"))S("mother","村长 · 拾取侧门钥匙","Town_Room.15","回宅邸查看村长原来的位置，拾取礼拜堂侧门钥匙。","若原场景还没有刷新，离开再回来。");
            else if(!F("Town_Room.11"))S("mother","村长 · 初次拜访","elder","在梅赛德斯宅邸右上方找到村长，谈完初次对话。","取得神之卵后再回来，可接续礼拜堂支线。");
            else if(!F("Pantheon.0"))Lock("mother","村长 · 使命的终点","elder","先完成万神殿的第一次谈话，再返回宅邸。");
            else S("mother","村长 · 使命的终点","elder","和村长谈完交代使命的对话。换图再回宅邸，从他原来的位置取得钥匙。","完成这次谈话，原村长会退场。",State.Caution);
        }
        void Knight(){
            // The abyss encounter uses the vow itself. A missing earlier dialogue flag must not undo it.
            if(F("Prison7.3")){
                if(F("Abyss.0"))Done("knight","奴隶骑士 · 深渊战后","Abyss.0",F("Prison7.1")?"深渊战已结束。可重返战场查看剑与面具。":"深渊战已结束。");
                else Done("knight","奴隶骑士 · 助战约定","knightSeal","骑士已答应参加深渊战。");
                return;
            }
            if(!F("Prison4.5")){
                if(!Deep){Lock("knight","奴隶骑士 · 解救","knight","从底层树林南侧前往地下监狱，抵达监狱 Ⅳ。");return;}
                if(!F("Prison4.2")&&p.thief<1&&!F("Prison4.3")&&!F("Prison4.4")){
                    S("knight","奴隶骑士 · 取得牢门钥匙","DownTownCamp.2","与下城住宅区东边的盗贼谈话并拾取钥匙，可开启地下监狱 Ⅳ 骑士附近的门。","同一把钥匙还可打开王城通道等处的门。");return;
                }
                string action=F("Prison4.4")?"锁链已断。回到获救的骑士身边，听她说完感谢的话。":F("Prison4.3")?"攻击牢内锁链。解开束缚后再和她交谈。":"带盗贼钥匙前往监狱西侧牢房。先交谈，打断锁链，再与骑士谈话。";
                S("knight","奴隶骑士 · 解救","knight",action,"离开前务必完成获救后的对话。");return;
            }
            if(!F("Prison6.0")&&!F("Prison6.1"))S("knight","奴隶骑士 · 协战邀请","knightHelp","到地下监狱 Ⅵ，在铁处女战前与骑士谈完，她会前来助战。","击败铁处女后会错过这次助战。",State.Caution);
            else if(F("Abyss.0"))Miss("knight","奴隶骑士 · 错过助战","knightSeal","深渊战已经结束，战前没有完成重拾誓言的对话。");
            else if(!F("Prison6.0")&&!Here("Prison7"))Lock("knight","奴隶骑士 · 封印前再会","knightSeal","已经邀请骑士。通过铁处女战后，前往地下监狱深处。");
            else if(!F("Prison7.2"))S("knight","奴隶骑士 · 封印前再会","knightSeal","到地下监狱深处，在封印旁和骑士谈话。带上骷髅徽章可以接续誓言。");
            else if(p.badge<1)Lock("knight","奴隶骑士 · 重拾誓言","knightSeal","先从妮娜的原商店购买骷髅徽章，再与骑士交谈。");
            else S("knight","奴隶骑士 · 重拾誓言","knightSeal","带骷髅徽章回地下监狱深处，完成重拾誓言的对话。","这样可在深渊之神战中获得助战。");
        }
        void Maid(){
            if(F("Town.13")){Done("maid","女仆 · 成对的缎带","Town.13","成对的蓝色缎带已拾取。");return;}
            if(F("ImpCave3.1")){
                if(F("ImpCave3.0"))S("maid","女仆 · 回村寻访","Town.13","回梅赛德斯，前往倒下的女仆身边拾取成对的蓝色缎带。","这一结果取决于复仇对话与首领战胜利，助战无敌不会阻止。");
                else Miss("maid","女仆 · 错过复仇邀约","maidFight","小恶魔王已经被击败，战前复仇对话没有完成。");
                return;
            }
            if(F("ImpCave3.0"))S("maid","女仆 · 小恶魔王战","ImpCave3.1","复仇对话已完成。与女仆一起挑战小恶魔王。","胜利会触发她的牺牲。要保留原角色，请不要继续这场战斗。",State.Caution);
            else if(F("Town.12"))S("maid","女仆 · 复仇前夕","maidFight","在小恶魔巢穴深处与铠甲女仆谈话。务必在击败小恶魔王前决定是否邀请她。","谈完后再击败首领会触发女仆牺牲，友军无敌也无法阻止。",State.Caution);
            else if(!F("Town.1"))S("maid","女仆 · 寻妹的委托","maid","在梅赛德斯的宅邸大门与守门女仆交谈，进出大门，听完寻妹的谈话。","若想留住她，取得蓝色缎带后先不要交付。");
            else if(p.ribbon>=1)S("maid","女仆 · 交付缎带","maid","带缎带回宅邸大门和女仆交谈，即可推进复仇线。","交付后她会离开门口。若希望她继续守门，请暂缓交付。",State.Caution);
            else if(!CavePath)Lock("maid","女仆 · 妹妹的遗物","SecretTrail3.1","先穿过地下监狱，前往深处西侧的秘林小径。");
            else S("maid","女仆 · 妹妹的遗物","SecretTrail3.1","进入秘林小径北段，在女仆妹妹的遗体旁拾取蓝色缎带。","从地下监狱深处西侧进入秘林小径。拾取本身不会触发牺牲。");
        }
        void Lia(){
            if(F("ElfRoom.0")||F("ElfRoom.2")){
                if(!F("ElfRoom.1"))S("lia","莉亚 · 拜访奶奶","granny","在精灵住处和莉亚的奶奶谈话。");
                else Done("lia","莉亚 · 一家重逢","liaRoom","已与精灵住处的莉亚和奶奶谈过。");
            }else if(F("Town_Room.13")){
                if(F("WormNest2.0"))S("lia","莉亚 · 重返故乡","liaRoom","到精灵村东南方的住处，和莉亚、奶奶分别谈话。");
                else if(!F("ElfVillage.0"))S("lia","莉亚 · 精灵村前","liaVillage","经遗忘之森深处西段，在精灵村入口处与莉亚谈话。","森林之神倒下后，她会离开入口。",State.Caution);
                else Lock("lia","莉亚 · 回到村里","liaRoom","击败虫巢深处的森林之神，解除精灵村封锁。");
            }else if(!CavePath)Lock("lia","莉亚 · 巢穴救援","rescueLia","从地下监狱深处西侧到秘林小径，经北段前往小恶魔巢穴。");
            else if(!F("ImpCave2.0"))S("lia","莉亚 · 巢穴救援","rescueLia","到小恶魔巢穴支路，击败看守精灵的持刀小恶魔。","经秘林小径北段进入小恶魔巢穴。");
            else if(!F("ImpCave2.1"))S("lia","莉亚 · 平安离开","rescueLia","击败看守后，和获救的莉亚谈完，她会前往梅赛德斯宅邸。");
            else if(!F("Town_Room.12"))S("lia","莉亚 · 宅邸重逢","liaHome","到梅赛德斯宅邸西侧，完成莉亚的初次对话。");
            else if(!F("First.9"))Lock("lia","莉亚 · 森林通路","First.9","用带燃烧的法术烧掉遗忘之森入口的藤蔓。");
            else S("lia","莉亚 · 回乡启程","liaHome","回到梅赛德斯宅邸，告诉莉亚森林道路已开放。谈完让她出发。");
        }
        void Ocean(){
            if(p.ocean==1){Done("ocean","公主 · 海洋神之子","FishingHamlet.4","已持有海洋神之子。");return;}
            if(F("FishingHamlet.4"))Miss("ocean","公主 · 核对神之子","FishingHamlet.4","已经拾取过，当前持有状态不符。");
            else if(F("FishingHamlet.3"))S("ocean","公主 · 拾取神之子","FishingHamlet.4","在渔村篝火右边检查公主留下的黄色光点，拾取神之子。");
            else if(F("Beach.1"))S("ocean","公主 · 最后的选择","FishingHamlet.4","回到最初的渔村，在篝火右方找到受控制的公主。攻击她会留下神之子。","此举会让公主永久退场。想保留她，请避免误伤。",State.Caution);
            else if(F("SeaCave.0"))S("ocean","公主 · 海岸上的谢意","princess3","回宁静海岸，在篝火左侧与渔村公主谈完解救村庄的对话。","之后她会在最初的渔村再次出现。");
            else if(In(7)||Deep){
                if(!F("FishingHamlet.0")&&!F("FishingINN2.0"))S("ocean","公主 · 渔村初见","princess1","在最初的渔村，找到公主听她说明村里的情况。","旅店事件后她会离开此处。");
                else if(!F("FishingINN.3"))S("ocean","公主 · 旅店再会","princess2","在渔村旅店右上方的房间寻找公主，听完她的谈话。","击败海洋之神后，改去宁静海岸找她。");
                else Lock("ocean","公主 · 解救渔村","SeaCave.0","先到宁静海岸北边的献祭洞窟击败海洋之神。");
            }else Lock("ocean","公主 · 渔村初见","princess1","从底层树林西部向西前往渔村。");
        }
        void Goat(){
            if(p.abyss==1)Done("goat","黑山羊 · 深渊神之子","DepthsCamp.5","已持有深渊神之子。");
            else if(F("DepthsCamp.5"))Miss("goat","黑山羊 · 核对神之子","DepthsCamp.5","已经领过，当前持有状态不符。");
            else if(F("DepthsCamp.4"))S("goat","黑山羊 · 拾取神之子","DepthsCamp.5","兽化体已倒下。等约两秒，攻击遗体一次，或重进深渊教团，再拾取光点。");
            else if(F("Abyss.0"))S("goat","黑山羊 · 兽化之后","goat","从底层树林穿过底层迷宫回到深渊教团。击败兽化的黑山羊，再查看遗体。","此举会导致黑山羊死亡。取得神之子不要求先立约。",State.Caution);
            else if(!Deep)Lock("goat","黑山羊 · 教团契约","goatTalk","通过下城到达底层树林，再从北侧穿过迷宫。");
            else if(!F("DepthsCamp.1"))S("goat","黑山羊 · 教团契约","DepthsCamp.1","穿过底层迷宫，前往深渊教团。在祭坛旁与黑山羊谈话，可花 300 金币缔约。","击败深渊之神后，这个机会会消失。",State.Caution);
            else Lock("goat","黑山羊 · 教团的变化","goat","击败深渊之神后，重回深渊教团。");
        }
        void ChurchStories(){
            if(F("Church.5")||p.sword==3)Done("iris","半神 · 光之圣剑","Church.5","已完成半神战或持有光之圣剑。");
            else if(F("Capital2.7"))S("iris","半神 · 大教堂决斗","Church.5","回到大教堂正厅，与半神艾莉丝菲尔决战，可获得光之圣剑。","这是可选支线，不是登塔条件。");
            else if((p.Children==3||F("Capital2.6"))&&F("Capital2.2"))S("iris","半神 · 旧战场的头痛","iris","回到王城内区神祇奴仆的旧战场，听完艾莉丝菲尔头痛的对白。","之后大教堂会出现半神战。");
            else Lock("iris","半神 · 光之圣剑","iris","先击败神祇奴仆并收齐三位神之子，再回王城内区。");
            if(!F("Capital.0")){
                if(City||F("GreatBridge.0"))S("victor","维克托 · 王城援军","vector","进入王城的陷阱房，击败第一名敌人后维克托会加入。清理整场战斗。");
                else Lock("victor","维克托 · 王城援军","vector","从下水道进入王城，在陷阱房触发战斗。");
            }else if(F("Church5.5"))Done("victor","维克托 · 灵魂枪","Church5.5","已拾取维克托留下的符文。");
            else if(!F("Church5.3"))Lock("victor","维克托 · 战友的祈祷","victor","先在大教堂内区击败骑士团长克里夫。");
            else if(!F("Church5.4"))S("victor","维克托 · 战友的祈祷","victor","在大教堂内区战场与维克托谈完告别。离开后重新进入，即可看到符文。");
            else S("victor","维克托 · 灵魂枪","Church5.5","回大教堂内区原战场，拾取他留下的灵魂枪符文。");
            if(F("Church4.2"))Done("donate","教会 · 捐赠","churchGift","已完成修士的两阶段事件。");
            else if(F("Church4.3") || (F("Church4.1")&&!F("Church4.0"))){
                S("donate",F("Church4.3")?"教会 · 第二次回应":"教会 · 第一次回应","churchGift","捐赠已达标。回到大教堂西侧和修士交谈，完成当前阶段的选择。","已累计捐赠 "+p.donation+" 金币。");
            }else if(City||F("Church4.0")){
                bool next=F("Church4.0");int price=next?800:300;
                string message=p.donation<price?"与修士交谈，累计捐赠达到 "+price+" 金币后，再听他的答复。":"累计捐赠已达 "+price+" 金币，返回修士处完成此阶段的问答与选择。";
                S("donate","教会 · "+(next?"第二次":"第一次")+"捐赠","churchGift",message,"当前累计 "+p.donation+" 金币。第二阶段要求累计 800 金币。");
            }else Lock("donate","教会 · 捐赠","churchGift","抵达大教堂西侧后，寻找修士。");
        }
        void Extras(){
            if(In(2)||Here("Bridge")||F("Town.0")||F("Town.2")){
                if(!F("Town.2"))S("coach","艾希莉 · 初次搭车","r.Town","前往梅赛德斯西北侧的车站。用攻击敲响铃铛，与车夫艾希莉谈完第一次对话。","乘车前准备 10 金币。");
                else Done("coach","艾希莉 · 车站初遇","r.Town","已与梅赛德斯的艾希莉谈过。车站可重复使用。");
                if(!F("Town_Room2F.4"))S("vow","村屋 · 祭坛契约","Town_Room2F.4","从梅赛德斯南部的门进入村屋，在祭坛附近选择立约。","需要 300 金币。村屋和宅邸二楼共用一张分图。");
                else Done("vow","村屋 · 祭坛契约","Town_Room2F.4","已经在村屋祭坛立约。");
            }
            if((In(4)||Here("FishingHamlet"))&&!F("DepthsForest3.0"))S("rabbit","底层树林 · 金色兔子","DepthsForest3.0","在底层树林西部，从车站往东南走寻找金色兔子。击倒后可获得 100 金币。","此处的奖励只能领取一次。");
            if(F("WormNest2.0")&&!F("ElfVillage2.6"))S("cat","精灵村 · 猫商人","ElfVillage2.6","到精灵村西北侧的猫商人处，谈话后可在商店购买神之灵魂石。","售价 800 金币。其余四件普通灵魂石各 300 金币。");
            if(!F("DownTownCamp.2")&&p.thief==0&&Deep)S("thief","盗贼 · 取回钥匙",F("DownTownCamp.1")?"DownTownCamp.2":"thief",F("DownTownCamp.1")?"拾取盗贼旁边出现的钥匙。":"到下城住宅区的东端和盗贼对话，再拾取原地的钥匙。","可用于住宅区、王城通道、监狱和教堂的锁门。");
            if(!F("Pantheon.3") && F("Pantheon.0") && !F("PantheonInside.0")){
                if(p.souls>=2)S("life","大神官 · 生命之光","Pantheon.3","进入万神殿外厅，在篝火附近与大神官反复交谈，完成赠礼对话。","她的对话随古神之魂数量改变。");
                else Lock("life","大神官 · 生命之光","Pantheon.3","完成外厅的谈话，持有至少两份古神之魂后再来。");
            }
            if(F("WormNest2.0")&&!F("ElfVillage2.0"))S("tree","神树 · 彩虹","ElfVillage2.0","进入精灵村最北边，与神树谈完获得彩虹符文。","这是谈话赠礼，无需寻找地面光点。");
            if((In(9)||Seal) && !F("BreedingFarm3.0"))S("prince","恶魔王子","BreedingFarm3.0","从恶魔遗迹或遗迹下层进入繁殖场，向深处挑战恶魔王子。","奖励为暴食符文，不计入四份古神之魂。");
            if(CavePath&&!F("ImpCave3.1")&&!F("ImpCave3.0"))
                S("imp","小恶魔王","ImpCave3.1","从秘林小径北段前往小恶魔巢穴，进入深处击败小恶魔王。","打赢后会错过女仆的战前邀约。先决定是否要做她的复仇线。",State.Caution);
            if(F("SkyLand.0")&&!F("SkyLand2.0"))S("skyAltar","女神的祭坛","SkyLand2.0","从天之境北侧的出口前往女神的闺房，在祭坛前选择立约。");
            if((In(3)||In(8))&&!F("UpTown2.0")&&City)S("gift","喷泉的赠礼","UpTown2.0","在王城上层内区东南方的喷泉旁保持治疗状态，累计约八秒。","可以获得 200 金币。");
        }
    }
    }
}
