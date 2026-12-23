using System;
using UnityEngine;
using P=PlayerController;

namespace FiaTools {
    public sealed partial class Panel {
        static readonly string[] items={null,null,null,null,null,"soulOfTheGod","EggOfGod",null,null,null,null,"Ruin_Ocean","Ruin_Sky","Ruin_DeepDark"};
        static readonly string[] instant={"Heart","Vit","Soul",null,"AvatarFrame",null,"Heart"};
        static readonly string[] enchant={"Ruin_Thunder","Ruin_Shell","Ruin_Fire","Ruin_Explore","Ruin_Dark","Ruin_DeepDark"};
        static readonly string[] arm={null,null,null,null,null,null,"Vit","Soul","Soul"};
        void AttributeIcon(int i,float x,float y){
            if(page!=0){
                string[] symbols=page==1?items:page==2?instant:effects?enchant:arm;
                string key=i<symbols.Length?symbols[i]:null;
                if(key!=null && InkArt.Get(key)!=null){
                    Color c=key=="Heart"?GameInk.C("CE3723"):key=="Vit"?GameInk.C("BACC70"):GameInk.bone;
                    menuInk.Dot(key,x,y,key.StartsWith("Ruin_")?46:40,c);
                }else menuInk.Star(x,y,19,GameInk.C("DFD1B4"));
                return;
            }
            if(i<6){
                int type=i%3;
                if(i>=3)menuInk.Dot("AvatarFrame",x,y,42,GameInk.C("B7AE9A",.36f));
                menuInk.Dot(type==0?"Heart":type==1?"Vit":"Soul",x,y,i>=3?30:42,type==0?GameInk.C("CE3723"):type==1?GameInk.C("BACC70"):GameInk.C("DEDAC8"));
            }else if(i==6)menuInk.Star(x,y,28,GameInk.pearl);
            else if(i<9)menuInk.Dot(i==7?"SoulStone":"SoulStone_God",x,y,47,GameInk.pearl);
            else if(i==9){menuInk.Dot("SwichMagic",x,y,47,GameInk.C("FCF1D4"));menuInk.Star(x,y,12,GameInk.C("FCF1D4"));}
            else if(i==10)menuInk.Dot("soulOfTheGod",x,y,43,GameInk.bone);
            else if(i==11)menuInk.Dot("Ruin_Light",x,y,46,GameInk.bone);
        }
        void Control(int i,Row r,float x,float y){
            const float w=136;
            StopAt(new Rect(x-370,y-26,558,52),i,Over(x-370,y,558,52));
            if(MouseHit(x-52,y,46,49) || MouseHit(x+w+6,y,46,49)){
                r.Step(pointer.x<x?-1:1);clearFocus=true;Say("");
            }
            if(MouseHit(x-4,y,w+8,49))StartNumber(i);
            bool hot=Over(x-52,y,w+104,49),active=focus==i;
            Color edge=active || hot || r.Changed?GameInk.gold:GameInk.C("DED9CE",.70f);
            menuInk.Band(x,y,w,40,active?GameInk.C("594628",.88f):hot?GameInk.C("312C22",.86f):GameInk.C("090909",.82f));
            menuInk.Art("barFrame",x,y-18,w,36,edge,2.05f);
            menuInk.Mid(r.text+(active && !replace && Time.unscaledTime%1f<.55f?"|":""),x+w/2,y,w-10,26,active||r.Changed?GameInk.gold:GameInk.pearl);
            if(active)menuInk.FadeLine(x+2,y+19,w-4,GameInk.gold,4);
            menuInk.Stroke(x-39,y,x-21,y,2.3f,edge);
            menuInk.Stroke(x+w+21,y,x+w+39,y,2.3f,edge);
            menuInk.Stroke(x+w+30,y-9,x+w+30,y+9,2.3f,edge);
        }
        void DrawFields() {
            string help="";
            if(page==0)help="等级和上限可分别调整。金钱每次增减 1,000，也可直接输入。";
            if(page==1)help="0 为未持有，1 为持有。圣遗物 2 为已献上，圣剑 3 为强化。更改三子会影响结局。";
            if(page==2)help="支持小数。已锁定的数值会自动补满。间隔越短，动作越快。";
            if(page==3) {
                help="当前武器 "+(weaponNumber+1)+(effects?"    共鸣值达到 2 时生效。雷电达到 4 时触发额外共鸣。":"    修改写入该套武器。重新组合符文时会重算参数。");
                if(ActionButton(1314,180,222,effects?"返回基础参数":"编辑武器特效",false)){
                    if(Dirty())Say("请先应用修改或还原输入，再切换武器参数。",true);
                    else {effects=!effects;SelectPage(3);}
                    return;
                }
            }
            menuInk.T(help,350,177,page==3?925:1190,22,page==1?GameInk.gold:GameInk.fog);
            menuInk.Section(340,246,558,page==0?"角色属性":page==1?"钥匙与信物":page==2?"当前状态":effects?"武器特效":"攻击参数");
            menuInk.Section(972,246,562,page==0?"金钱与资源":page==1?"圣遗物与神之子":page==2?"移动与动作":effects?"武器共鸣":"消耗与持续");
            menuInk.Vertical(938,224,490,.32f);
            int count=(rows.Count+1)/2;
            float gap=count==7?58:69;
            for(int i=0;i<rows.Count;i++){
                Row r=rows[i];float x=i<count?339:975,y=(count==7?306:316)+i%count*gap;
                AttributeIcon(i,x+29,y);
                menuInk.T(r.name,x+66,y,158,24.5f,r.Changed?GameInk.gold:GameInk.bone);
                menuInk.Right(Num(r.min)+" – "+Num(r.max),x+308,y,Mathf.Min(146,306-r.name.Length*24-62),19.5f,GameInk.gray);
                Control(i,r,x+374,y);
                if(i%count<count-1)menuInk.FadeLine(x+4,y+gap*.5f,560,GameInk.C("E9E0D2",.22f),3.8f);
            }
            if(page==0 || page==2){
                if(ActionButton(348,744,216,"一键补满状态",false)){
                    if(page==2 && Dirty())Say("请先应用或还原输入，再补满。",true);else Refill();
                    return;
                }
            }
            if(page==1)menuInk.T("缎带 2 为成对缎带。道具修改不会自动重置任务进度。",350,744,718,20,GameInk.fog);
            if(page==3)menuInk.T("切换武器后重新打开面板，可编辑另一套。",350,744,718,20,GameInk.fog);
            if(ActionButton(1101,744,174,"还原输入",false)){SelectPage(page);return;}
            if(ActionButton(1315,744,223,Dirty()?"应用修改  *":"应用修改",true)){ApplyPage();clearFocus=true;}
        }
        static readonly string[] runeArt={"Ruin_Rain","Ruin_HeavyRain","Ruin_Rainbow","Ruin_Dark","Ruin_DeepDark","Ruin_Hill","Ruin_Mountain","Ruin_Dirt","Ruin_Land","Ruin_Sky","Ruin_Tree","Ruin_Forest","Ruin_Light","Ruin_LifeLight","Ruin_River","Ruin_Lake","Ruin_Ocean","Ruin_Thunder","Ruin_ThunderSpear","Ruin_SoulEater","Ruin_Gluttony","Ruin_Soul","Ruin_SoulSpear","Ruin_Shell","Ruin_Fire","Ruin_Explore","Ruin_Simplify","Ruin_Eye"};
        void DrawRunes(){
            int[] levels=RuneLevels();
            if(levels==null){menuInk.Mid("请等待符文数据加载。",942,419,885,26,GameInk.fog);return;}
            int got=0,upgraded=0;
            menuInk.T("确认符文后获得或强化，立即写入存档。已强化的符文保留现有等级。",350,177,1190,22,GameInk.fog);
            for(int i=0;i<3;i++)menuInk.Vertical(627+i*308,205,495,.36f);
            for(int i=0;i<levels.Length;i++){
                int col=i%4,row=i/4,rank=levels[i];
                float x=338+col*308,y=242+row*68;
                bool up=rank>1,owned=rank>0;
                if(owned)got++;if(up)upgraded++;
                if(ButtonHit(x-5,y,276,65)){GrantRune(i,rank+1);return;}
                if(Over(x-5,y,276,65))menuInk.Band(x-5,y,276,61,GameInk.C("6B5733",.55f),true);
                else if(up)menuInk.Band(x-5,y,276,61,GameInk.C("473825",.47f));
                if(row>0)menuInk.FadeLine(x-6,y-34,274,GameInk.C("EEE4D3",.18f),3);
                menuInk.Dot(runeArt[i],x+30,y,55,owned?Color.white:GameInk.C("BCB4A9",.54f));
                menuInk.Dot("AvatarFrame",x+30,y,64,up?GameInk.gold:GameInk.C("F0E4CC",.35f));
                if(up)menuInk.Star(x+48,y-18,16,GameInk.gold);
                menuInk.T((i+1).ToString("00"),x+73,y,38,18,GameInk.gray);
                menuInk.T(RuneNames[i],x+110,y,86,22,up?GameInk.gold:owned?GameInk.bone:GameInk.gray);
                menuInk.Right(up?"已强化":owned?"已持有":"未持有",x+261,y,64,18,up?GameInk.gold:owned?GameInk.fog:GameInk.gray);
            }
            menuInk.T("已持有",349,744,103,23,GameInk.bone);
            menuInk.T(got+" / "+levels.Length,447,744,129,23,GameInk.gold);
            menuInk.Vertical(577,718,52,.55f);
            menuInk.T("已强化",620,744,102,23,GameInk.bone);
            menuInk.T(upgraded+" / "+levels.Length,719,744,121,23,GameInk.gold);
            if(ActionButton(1101,744,174,"补齐全部",false))GrantRune(-1,1);
            if(ActionButton(1315,744,223,"全部强化",true))GrantRune(-1,2);
        }
    }
}