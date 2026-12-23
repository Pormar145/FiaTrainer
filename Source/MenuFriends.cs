using System;
using UnityEngine;
using P=PlayerController;

namespace FiaTools {
    public sealed partial class Panel {
        void SwitchInk(float x,float cy,bool isOn){
            if(isOn)menuInk.Band(x,cy,68,39,GameInk.C("554429",.7f));
            else menuInk.Band(x,cy,68,39,GameInk.C("0D0D0D",.78f));
            menuInk.Art("barFrame",x,cy-16,68,32,isOn?GameInk.gold:GameInk.C("B4AC9F",.53f),2.4f);
            menuInk.Mid(isOn?"开":"关",x+34,cy,60,21,isOn?GameInk.gold:GameInk.gray);
        }
        static readonly string[] locks={"友军无敌","锁生命","锁体力","锁灵魂","锁韧性"};
        static readonly int[] optionsMap={Friends,Health,Energy,Spirit,Poise};
        void DrawOptions(){
            menuInk.T("按住 "+SummonKey+" 召唤",350,177,137,22,GameInk.fog);
            menuInk.Legacy("↑",491,177,38,21,GameInk.bone,1);menuInk.T("铠甲女仆",534,177,113,22,GameInk.bone);
            menuInk.Legacy("←",653,177,38,21,GameInk.bone,1);menuInk.T("维克托",696,177,108,22,GameInk.bone);
            menuInk.Legacy("→",792,177,38,21,GameInk.bone,1);menuInk.T("奴隶骑士",835,177,118,22,GameInk.bone);
            menuInk.T("消耗灵魂上限的 1/3，再选同伴可遣返。",1032,177,511,21,GameInk.fog);
            for(int i=0;i<5;i++){
                float x=352+i*242;
                if(i!=0)menuInk.Vertical(x-25,220,68,.34f);
                int flag=optionsMap[i];
                if(ButtonHit(x-11,254,219,62))SetOption(flag,!Has(flag));
                if(Over(x-11,254,219,62))menuInk.Band(x-11,254,219,60,GameInk.C("604D36",.44f));
                menuInk.T(locks[i],x,254,123,24,Has(flag)?GameInk.gold:GameInk.bone);
                SwitchInk(x+132,254,Has(flag));
            }
            menuInk.Section(339,338,1201,"退场后留在据点",29);
            menuInk.T(noChat?"现在只显示角色。可在「互动与外观」里重新开启据点对话和交易。":"靠近角色按 A 对话，轻点 T 交易。若旁边有门、篝火或道具，按 E 单独与角色交谈。",352,399,1175,22,GameInk.fog);
            for(int i=0;i<6;i++){
                float x=348+i%3*407,y=481+i/3*98;
                if(i<2)menuInk.Vertical(x+381,433,202,.45f);
                if(i<3)menuInk.FadeLine(x+2,y+49,352,GameInk.C("E5DCCD",.32f),3.8f);
                int flag=2<<i;
                if(ButtonHit(x-4,y,360,85))SetOption(flag,!Has(flag));
                if(Over(x-4,y,360,85))menuInk.Band(x-4,y,360,85,GameInk.C("604D36",.44f));
                string note=Homes[i];
                if(figures[i]!=null)note+=Present(i)?"  ·  已在场":"  ·  已隐藏";
                menuInk.Star(x+21,y,19,GameInk.C("E6D7C3",.72f));
                menuInk.T(Names[i],x+51,y-16,213,25,GameInk.bone);
                menuInk.T(note,x+51,y+18,209,20,GameInk.gray);
                SwitchInk(x+272,y,Has(flag));
            }
            if(ActionButton(350,681,215,"宅邸来客",true)){housePage=true;Say("");return;}
            if(ActionButton(597,681,216,"互动与外观",true)){stylesPage=true;guestStyleTab=false;Say("");return;}
            if(ActionButton(1126,681,182,"全部开启",false))SetOption(Residents,true);
            if(ActionButton(1354,681,182,"全部关闭",false))SetOption(Residents,false);
            menuInk.T("上方开关只管理原地点。进入「宅邸来客」，可分别安排宅邸一楼和二楼的角色。",350,756,1183,21,GameInk.gold);
        }
        void DrawStyles(){
            if(Tap(24,127,119,36,"<  返回据点",Shine,Light,15)) {stylesPage=false;guestStyleTab=false;Say("");return;}
            if(Tap(159,127,164,36,"原地点外观",guestStyleTab?Card:On,guestStyleTab?Soft:Aqua,16,!guestStyleTab)){guestStyleTab=false;Say("");return;}
            if(Tap(328,127,178,36,"宅邸来客外观",guestStyleTab?On:Card,guestStyleTab?Aqua:Soft,16,guestStyleTab)){guestStyleTab=true;Say("");return;}
            if(Tap(520,127,215,36,noChat?"据点互动   已关闭":"据点互动   已开启",noChat?Shine:On,noChat?Soft:Aqua,15)){
                noChat=!noChat; WriteStyles(); Say(noChat?"仅显示角色外观。":"靠近角色后按 A 对话，轻点 T 交易。");
            }
            if(guestStyleTab){DrawGuestStyles();return;}
            if(Tap(747,127,173,36,"全部恢复原貌",Shine,Light,15)) {
                Array.Clear(attire,0,attire.Length); RefreshResidents(); WriteStyles(); Say("已恢复六位角色的普通造型。");
            }
            Text(25,171,899,30,"本页只改原地点的退场角色。H 为特别收录中的成人造型，随动作播放原游戏音效。宅邸来客另存。",15,Soft);
            for(int i=0;i<6;i++){
                float y=213+i*50;
                int n=looks[i].Length;
                Box(24,y,896,45,Card);
                Text(39,y,120,45,Names[i],17,Light,false,true);
                Text(162,y,157,45,Homes[i],15,Soft);
                Text(320,y,100,45,Present(i)?"已在场":Has(2<<i)?"已开启":"未开启",15,Has(2<<i)?Aqua:Soft);
                if(n>1 && Tap(427,y+6,40,33,"<",Shine,Aqua,18)) Cycle(i,-1);
                Text(470,y,192,45,looks[i][attire[i]].label,16,looks[i][attire[i]].label.StartsWith("H")?Sand:Light,true);
                if(n>1 && Tap(665,y+6,40,33,">",Shine,Aqua,18)) Cycle(i,1);
                Text(710,y,85,45,(attire[i]+1)+" / "+n,15,Soft,true);
                if(n>1 && Tap(803,y+6,104,33,"恢复原貌",Shine,Light,14)) Cycle(i,0);
                if(n==1) Text(803,y,104,45,"唯一造型",14,Soft,true);
            }
            Text(25,522,896,40,loadingArt?"正在读取游戏内的小人资源，加载完成后会自动切换。":"A 对话或继续，左右键切换原版话题，T 交易，X 返回。切换外观不触发剧情。",15,loadingArt?Sand:Soft);
        }
    }
}
