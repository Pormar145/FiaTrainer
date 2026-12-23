using System;
using System.Collections.Generic;
using UnityEngine;

namespace FiaTools {
    internal sealed partial class AreaMap {
        static readonly Color32 gold=new Color32(229,199,144,255),softRed=new Color32(242,155,133,255);
        static readonly string[] tabs={"主线","支线","地区收集"};
        static readonly string[] choices={"全部","未收集","地点","道具","可收集"};
        void Angle(float x,float y,bool right,int key,bool enabled=true){
            if(enabled)Button(key,x-23,y-23,46,46);
            Color tint=!enabled?GameInk.C("746E65"):guideOver==key?GameInk.sun:GameInk.bone;
            book.Art("arrow2",x-13,y-13,26,26,tint,0,right?0:180);
        }
        static string RoomName(string scene,Vector2 point){
            if(scene=="Town_Room2F" && point.y<0)return "村屋（宅邸二楼分图）";
            if(scene=="Town_Room" && point.y<0)return "村内房间（宅邸分图）";
            return Caption(scene);
        }
        void Header(){
        book.Paper(.26f);
        book.Box(0,118,793,690,GameInk.C("161515",.43f));
        book.Trim(49,61,302,62,3.25f,GameInk.bone);
        book.Mid("冒险手记",200,61,222,44,GameInk.pearl,2);
        book.Vertical(396,29,64,.64f);
        book.RedX(449,60,42);
        book.T("当前位置",486,61,107,20,GameInk.fog);
        string region=Journal.regions[journal.region];
        string location=RoomName(journal.p.scene,journal.p.player);
        book.T(location==region?region:region+" / "+location,595,61,260,location==region?26:21,GameInk.bone);
        book.T("古神之魂",944,61,127,23,GameInk.bone);
        book.T(journal.p.souls+" / 4",1075,61,88,24,GameInk.gold);
        book.Dot("soulOfTheGod",899,59,53,GameInk.bone);
        book.Vertical(1187,31,61,.55f);
        book.Dot("EggOfGod",1234,59,53,GameInk.bone);
        book.T("神之子",1274,61,93,23,GameInk.bone);
        book.T(journal.p.Children+" / 3",1375,61,92,24,GameInk.gold);
        Button(1,1482,20,77,76);
        var tone=guideOver==1?GameInk.gold:GameInk.bone;
        book.Stroke(1511,49,1535,73,2,tone);book.Stroke(1535,49,1511,73,2,tone);
        book.Divider(117);
        book.Vertical(791,128,672,.48f);
        int regionId=chapter==2?district:journal.region;
        string[] num={journal.main.Count.ToString(),SideCount().ToString(),journal.found[regionId]+" / "+journal.count[regionId]};
        float[] lefts={50,267,476},widths={191,191,272};
        for(int i=0;i<3;i++){
            float x=lefts[i],w=widths[i],cy=167;
            bool on=chapter==i;
            Button(10+i,x,128,w,74);
            if(guideOver==10+i && !on)book.Band(x,cy,w,49,GameInk.C("78705D",.31f));
            if(on){book.Band(x,cy,w,49,GameInk.C("3C3327",.62f));book.Trim(x+1,cy,w-2,40,4.8f,GameInk.gold);}
            book.Mid(tabs[i],x+(i==2?98:79),cy,i==2?135:75,27,on?GameInk.pearl:GameInk.fog,1.2f);
            book.Mid(num[i],x+(i==2?202:134),cy,i==2?76:36,22,on?GameInk.gold:GameInk.gray);
        }
        book.FadeLine(28,209,730,GameInk.C("C7BBA3",.45f),3.6f);
        }
        string StageName(){
            if(FinalStage())return "万神殿决战";
            if(journal.p.egg==1)return "寻回古神之魂";
            if(journal.p.Has("Capital2",2))return "觐见神明";
            if(journal.p.scene=="Tutorial"&&!journal.p.Has("Tutorial",5))return "离开祭坛";
            return "前往万神殿";
        }
        bool FinalStage(){return journal.p.souls>=4 || journal.p.scene=="PantheonInside" || journal.p.scene=="PantheonTop";}
        void SubBar(){
            if(chapter==0){
                book.T(StageName(),68,244,410,23,GameInk.gold);
                book.Right("当前目标  "+journal.main.Count,727,244,205,19,GameInk.fog);
            }else if(chapter==1){
                book.T(sideMode==0?"当前可推进的支线":"全部支线与进度",68,244,394,23,GameInk.gold);
                Button(23,512,213,232,51);
                if(guideOver==23)book.Band(512,244,232,41,GameInk.C("71624E",.32f));
                book.Right(sideMode==0?"显示全部":"只看可推进",671,244,153,19,GameInk.bone);
                book.Box(684,229,42,30,GameInk.C("0A0909",.82f));book.Mid("F",705,244,36,18,GameInk.pearl);
            }else{
                Angle(81,242,false,20);
                Button(22,105,214,193,50);
                book.Mid(Journal.regions[district],202,242,189,22,guideOver==22?GameInk.sun:GameInk.gold);
                Angle(323,242,true,21);
                float x=349;
                foreach(int i in filterOrder){
                    float w=choices[i].Length==3?94:67;
                    Button(30+i,x,214,w,52);
                    if(i==areaMode)book.Band(x,242,w,36,GameInk.C("665333",.58f),true);
                    else if(guideOver==30+i)book.Band(x,242,w,36,GameInk.C("746858",.32f));
                    book.Mid(choices[i],x+w/2,242,w-8,19,i==areaMode?GameInk.gold:GameInk.fog);
                    x+=w+5;
                }
            }
        }
        static Color Hue(Journal.State state){
            switch(state){
                case Journal.State.Caution:case Journal.State.Saved:return GameInk.ember;
                case Journal.State.Missed:case Journal.State.Unknown:return softRed;
                case Journal.State.Locked:case Journal.State.Station:return GameInk.gray;
                case Journal.State.Here:case Journal.State.Owned:return GameInk.sun;
                default:return GameInk.leaf;
            }
        }
        string Badge(Journal.Entry e){
            switch(e.state){
                case Journal.State.Unknown:return "待核对";
                case Journal.State.Missed:return "已错过";
                case Journal.State.Locked:return "需前置";
                case Journal.State.Caution:return "请留意";
                case Journal.State.Done:return chapter==2 && e.target.IsItem?"已收集":"已完成";
                case Journal.State.Open:return "已解锁";
                case Journal.State.Saved:return "复活点";
                case Journal.State.Owned:return "已持有";
                case Journal.State.Here:return "可拾取";
                case Journal.State.Site:return e.target.source==Journal.Source.Fire?"可存档":"可前往";
                case Journal.State.Station:return "未解锁";
                default:return chapter==2?(areaMode==Collectable?"可收集":"未收集"):"可推进";
            }
        }
        static string Method(Journal.Site site){
            switch(site.source){
                case Journal.Source.Box:return "宝箱";
                case Journal.Source.Shop:return "商店";
                case Journal.Source.Fight:return "首领";
                case Journal.Source.Gift:return "对话";
                case Journal.Source.Fire:return "存档";
                case Journal.Source.Ground:return "拾取";
                case Journal.Source.Station:return "车站";
                default:return "地点";
            }
        }
        void DrawEntry(Journal.Entry e,int i,float y){
            int key=100+i;
            bool selected=first+i==chosen,hot=guideOver==key;
            Button(key,51,y-42,683,84);
            var site=e.target;
            if(selected||hot)book.Band(51,y,683,84,selected?GameInk.C("57492E",.56f):GameInk.C("514A3D",.41f),selected);
            if(i>0 && first+i!=recStart)book.FadeLine(70,y-46,655,GameInk.C("E6DCC6",.20f),3.4f);
            if(chapter==2 && site.source==Journal.Source.Fire)DrawMark(book,Kind.Camp,"camp",95,y,.93f);
            else if(chapter==2 && site.source==Journal.Source.Station)DrawMark(book,Kind.Coach,"coach",95,y,.93f);
            else if(chapter==2 && site.IsItem)DrawMark(book,Kind.Rare,"rare",95,y,.91f);
            else if(selected)book.Feather(94,y,45,GameInk.pearl);
            else book.Star(95,y,18,GameInk.C("E2D9C7",.78f));
            bool here=site.scene==journal.p.scene;
            string line=(here?"本图  ·  ":"")+RoomName(site.scene,site.at)+"  ·  "+site.Direction();
            if(chapter==2 && site.IsItem)line+="  ·  "+Method(site);
            book.T(e.title,139,y-15,430,26,selected?GameInk.C("FFF0CD"):e.state==Journal.State.Done?GameInk.fog:GameInk.bone,0,.7f);
            book.T(line,139,y+19,448,19.5f,selected?GameInk.C("E2D8C2"):GameInk.gray);
            book.Right(Badge(e),699,y,106,20,selected && e.state==Journal.State.Ready?GameInk.gold:Hue(e.state));
        }
        void RowPanel(){
            if(entries.Count==0){
                book.Star(388,420,39,GameInk.gold);
                book.Mid(chapter==2?"没有符合条件的记录":"当前没有可推进的支线",390,501,669,26,GameInk.bone);
                book.Mid(chapter==2?"试试「全部」或切换地区。":"切换到全部支线，查看前置条件和已完成的记录。",390,552,667,19,GameInk.gray);
            }else{
                float y=318;
                for(int i=0;i<Rows && first+i<entries.Count;i++){
                    if(first+i==recStart){
                        book.Star(81,y-9,16,GameInk.fog);
                        book.T("支线提示",110,y-9,160,21,GameInk.fog,0,1.5f);
                        book.FadeLine(232,y-9,493,GameInk.C("DBD0BD",.30f),4);
                        y+=52;
                    }
                    DrawEntry(entries[first+i],i,y);y+=92;
                }
            }
            int pages=Math.Max(1,(entries.Count+Rows-1)/Rows);
            string bottom=chapter==2?(district==journal.region?(areaMode==0?"当前地区  ·  先列道具，再列地点":areaMode==1?"按领取记录筛选，含已持有和需前置的道具。":"当前地区"):"按 R 或点击地区名称回到本区"):(chapter==1?"完成前置后，重新打开手记刷新。":"优先显示所在分图的目标。");
            if(chapter==2 && areaMode==Collectable)bottom="仅列已满足已知前置的物品，战斗等步骤仍需完成。";
            book.T(bottom,66,773,498,19,GameInk.gray);
            if(pages>1){
                Angle(590,773,false,42,first>0);
                book.Mid((first/Rows+1)+" / "+pages,661,773,91,19,GameInk.bone);
                Angle(733,773,true,43,first+Rows<entries.Count);
            }else if(chapter!=0)book.Right(entries.Count+" 条记录",722,773,145,19,GameInk.gray);
        }
    }
}