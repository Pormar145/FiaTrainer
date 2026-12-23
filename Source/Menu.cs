using System;
using UnityEngine;
using P=PlayerController;

namespace FiaTools {
    public sealed partial class Panel {
        const float W=944, H=624;
        static readonly Color Base=new Color32(15,25,34,255), Card=new Color32(24,40,50,255),
            Shine=new Color32(32,52,65,255), Divider=new Color32(49,72,83,255),
            Light=new Color32(235,243,246,255), Soft=new Color32(165,189,201,255),
            Aqua=new Color32(113,226,201,255), On=new Color32(31,85,83,255),
            Sand=new Color32(245,199,120,255), Night=new Color32(10,22,29,255);
        static readonly string[] Pages={"属性与金钱","剧情道具","即时状态","武器参数","符文收藏","友军与据点"};
        static readonly string[] RuneNames={"雨","暴雨","彩虹","黑暗","深暗","丘陵","山脉","泥土","大地","天空","树","森林","光","生命之光","河流","湖泊","海洋","雷电","雷枪","噬魂","暴食","灵魂","灵魂枪","贝壳","火焰","爆炸","简化","眼睛"};
        bool Over(float x,float cy,float w,float h){
            return pointer.x>=x && pointer.x<x+w && Mathf.Abs(pointer.y-cy)<=h/2;
        }
        bool ButtonHit(float x,float cy,float w,float h){
            return StopAt(new Rect(x,cy-h/2,w,h),-1,Over(x,cy,w,h)) || MouseHit(x,cy,w,h);
        }
        bool MouseHit(float x,float cy,float w,float h){
            if(!clicked || !Over(x,cy,w,h))return false;
            clicked=false;return true;
        }
        void DrawMenu(){
            menuInk.Box(0,0,1600,900,GameInk.C("191919"));
            menuInk.Art("map_rough",242,-45,1398,1001,GameInk.C("C7BBA1",.235f));
            menuInk.Shade(286,19,1314,255,GameInk.C("191919"),2);
            menuInk.Box(286,274,1314,626,GameInk.C("191919"));
            menuInk.Box(0,0,286,900,GameInk.C("252525"));
            menuInk.Shade(286,0,36,900,GameInk.C("090908",.13f),1);
            menuInk.Mid("菲娅助手",143,85,224,43,GameInk.pearl);
            menuInk.FadeLine(30,138,226,GameInk.C("E9E3D7",.56f));
            for(int i=0;i<6;i++){
                float y=212+74*i;bool selected=page==i;
                if(SideHit(i,0,y,286,68)){SwitchPage(i);return;}
                if(Over(0,y,286,68) && !selected)menuInk.Band(0,y,286,64,GameInk.C("443B2E",.40f));
                if(selected){
                    menuInk.Band(0,y,286,64,GameInk.C("100F0D",.55f));
                    menuInk.Trim(31,y,224,44,4.75f,GameInk.gold);
                }
                menuInk.Mid(Pages[i],143,y,174,27,selected?GameInk.pearl:GameInk.C("DCD8D0"),1.1f);
            }
            menuInk.FadeLine(26,647,235,GameInk.C("E0D0B8",.24f));
            if(SideHit(6,34,714,222,54)){MenuToMap();return;}
            if(SideHit(7,34,775,222,54)||MouseHit(1364,867,201,52)){Hide();return;}
            if(Over(34,714,222,54))menuInk.Band(32,714,225,50,GameInk.C("5F5039",.44f));
            if(Over(34,775,222,54))menuInk.Band(32,775,225,50,GameInk.C("5F5039",.44f));
            if(Over(1364,867,201,52))menuInk.Band(1364,867,201,46,GameInk.C("5F5039",.44f));
            menuInk.Key(54,714,"F7","场景全图",54,110);
            menuInk.Key(54,775,"F8","关闭助手",54,110);
            menuInk.T(Pages[page],348,80,382,44,GameInk.pearl,0,1.3f);
            if(Ready()){
                menuInk.T("存档",857,79,68,21,GameInk.fog);
                menuInk.T(P.SaveDataNum.ToString("00"),919,79,56,23,GameInk.bone);
                menuInk.Vertical(995,53,52,.55f);
                menuInk.Star(1036,79,24,GameInk.bone);
                menuInk.T(Num(P.money),1068,79,158,26,GameInk.bone);
            }else menuInk.Right("尚未进入可操作场景",1208,79,342,20,GameInk.fog);
            menuInk.Vertical(1246,53,52,.55f);
            menuInk.T("友军无敌",1283,79,128,22,GameInk.bone);
            bool protect=Has(Friends);
            menuInk.Star(1435,80,16,protect?GameInk.leaf:GameInk.gray);
            menuInk.T(protect?"已开启":"已关闭",1456,79,110,23,protect?GameInk.leaf:GameInk.gray);
            menuInk.FadeLine(316,133,1255,GameInk.C("F3E7D1",.51f),5);
            if(page==5){
                if(housePage || stylesPage)DrawResidentPage();
                else DrawOptions();
            }else if(!Ready()){
                menuInk.Mid("进入游戏并取得角色控制权后即可编辑",942,398,976,32,GameInk.pearl);
                menuInk.Mid("标题画面也可在「友军与据点」中预先设置开关。",942,469,990,23,GameInk.fog);
            }else if(page==4)DrawRunes();
            else if(rows.Count>0)DrawFields();
            else menuInk.Mid("武器数据尚未就绪，请进入游戏后重新打开。",942,419,986,26,GameInk.fog);
            menuInk.FadeLine(307,800,1262,GameInk.C("EEE4D3",.41f),5);
            ReadyControls();
            string footer=status;
            if(footer.Length==0) footer=page==5?"所有开关即时生效，设置在各个存档间共用。":
                (page==2?"临时数值不写入存档，游戏可能在移动、复活或读档时重算。":
                (backedUp==P.SaveDataNum?"本次读档已有修改前备份。":"首次修改存档前，助手会自动备份当前存档槽。"));
            if(status.Length==0 && focus>=0)footer="输入数字或用方向键微调。确认后暂存，选择「应用修改」生效。";
            else if(status.Length==0 && Dirty())footer="本页有未应用的修改。选择「应用修改」或按 Ctrl + Enter 生效。";
            EditorFooter(footer);
        }
        bool ActionButton(float x,float y,float w,string text,bool primary){
            bool hot=Over(x,y,w,56);
            if(primary){
                menuInk.Band(x,y,w,52,hot?GameInk.C("695437",.77f):GameInk.C("504330",.56f));
                menuInk.Trim(x+6,y,w-12,48,4.0f,GameInk.gold);
            }
            else{
                menuInk.Band(x,y,w,52,hot?GameInk.C("564934",.63f):GameInk.C("292927",.82f));
                menuInk.Art("barFrame",x,y-18,w,36,GameInk.C("D8D5CC",.69f),2);
            }
            menuInk.Mid(text,x+w/2,y,w-32,primary?25:23,primary?GameInk.C("F7E3B7"):GameInk.bone,1.1f);
            return ButtonHit(x,y,w,56);
        }
    }
}