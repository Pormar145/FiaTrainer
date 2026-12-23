using System;
using System.Collections.Generic;
using UnityEngine;

namespace FiaTools {
    internal sealed partial class AreaMap {
        // Chinese labels use a full em per glyph, with room for Latin numerals and punctuation.
        static float Span(char c){
            if(c==' '||c=='.')return .37f;
            if(c<128)return .68f;
            return 1;
        }
        static List<string> Lines(string s,int amount){
            var result=new List<string>();
            if(string.IsNullOrEmpty(s))return result;
            int start=0;float used=0;
            for(int i=0;i<s.Length;i++){
                float next=Span(s[i]);
                if(used+next>amount && i>start){
                    if("，。！？、；」）".IndexOf(s[i])>=0 && used+next<=amount+1){used+=next;continue;}
                    int stop=i;
                    if(i>start+1 && "「（".IndexOf(s[i-1])>=0)stop--;
                    if(i>start+1 && char.IsDigit(s[i])&&char.IsDigit(s[i-1])){
                        while(stop>start+1&&char.IsDigit(s[stop-1]))stop--;
                    }
                    result.Add(s.Substring(start,stop-start).Trim());
                    start=stop;used=0;
                    for(int j=stop;j<i;j++)used+=Span(s[j]);
                }
                used+=next;
            }
            if(start<s.Length)result.Add(s.Substring(start).Trim());
            return result;
        }
        void Paragraph(string s,float x,float top,float bottom,float width,int size,int limit,int max,Color c){
            var lines=Lines(s,limit);
            while(lines.Count>max && size>15){
                size--;limit=Mathf.FloorToInt(width/size);lines=Lines(s,limit);
            }
            if(lines.Count==0)return;
            float step=Mathf.Min(size*1.49f,(bottom-top)/lines.Count);
            for(int i=0;i<lines.Count;i++)book.T(lines[i],x,top+(i+.5f)*step,width,Mathf.Min(size,step-1),c);
        }
        static Vector2 OnTile(Vector2 p,Rect box,Rect extent){
            return new Vector2(box.xMin+(p.x-extent.xMin)/extent.width*box.width,
                               box.yMin+(extent.yMax-p.y)/extent.height*box.height);
        }
        Rect previewBox;
        Vector2 previewPin;
        void PaintTile(string scene,Journal.Entry entry){
            const float x=838,y=197,w=698,h=336;
            book.Box(x,y,w,h,GameInk.C("080A09"));
            Sprite picture=Tile(scene);
            var extent=places[scene].extent;
            float ratio=Mathf.Min((w-10)/extent.width,(h-9)/extent.height);
            Vector2 size=extent.size*ratio;
            Rect box=new Rect(x+(w-size.x)*.5f,y+(h-size.y)*.5f,size.x,size.y);
            previewBox=box;
            if(picture!=null){
                book.Pic(picture,box.x,box.y,box.width,box.height,Color.white);
                float edge=Mathf.Min(54,box.width*.09f);
                book.Shade(box.x-1,box.y,edge,box.height,GameInk.C("080A09"),1);
                book.Shade(box.xMax+1-edge,box.y,edge,box.height,GameInk.C("080A09"),0);
            }else for(int i=1;i<6;i++){
                book.Box(box.x+box.width*i/6,box.y,1,box.height,rule);
                book.Box(box.x,box.y+box.height*i/6,box.width,1,rule);
            }
            book.Corners(x-1,y-1,w+2,h+2,2.8f,GameInk.C("F0E7D4",.78f));
            Vector2 hero=OnTile(journal.p.player,box,extent);
            bool self=scene==journal.p.scene && box.Contains(hero);
            Vector2 goal=entry==null?new Vector2(-100,-100):OnTile(entry.target.at,box,extent);
            previewPin=goal;
            bool close=self && (hero-goal).sqrMagnitude<34*34;
            if(entry!=null){
                bool stop=entry.target.source==Journal.Source.Station;
                if(stop && !close)DrawMark(book,Kind.Coach,"coach",goal.x,goal.y,1);
                else {
                    book.Dot("mapTarget",goal.x,goal.y,close?74:58,GameInk.sun);
                    if(!close)book.Star(goal.x,goal.y,23,GameInk.C("FFF4C1"));
                }
                bool left=goal.x>x+w*.54f;
                float cy=Mathf.Clamp(goal.y,y+19,y+h-19);
                float cx=goal.x+(left?-62:62);
                if(self && Mathf.Abs(hero.x-cx)<52 && Mathf.Abs(hero.y-cy)<32){
                    float other=goal.x+(left?62:-62);
                    if(other>x+34 && other<x+w-34)cx=other;
                    else cy+=cy>y+h*.5f?-46:46;
                }
                book.Band(cx-33,cy,66,29,GameInk.C("181107",.94f));
                book.Mid(stop?"马车":"目标",cx,cy,57,18,stop?GameInk.lilac:GameInk.sun);
            }
            if(self)book.RedX(hero.x,hero.y,close?33:40);
        }
        void Detail(){
            Journal.Entry e=Selection();
            string scene=e==null?journal.p.scene:e.target.scene;
            string name=RoomName(scene,e==null?journal.p.player:e.target.at);
            bool here=scene==journal.p.scene;
            string group=Journal.regions[Journal.Region(scene)];
            string loc=group==name?name:group+"  /  "+name;
            book.T(loc,847,161,474,29,GameInk.bone);
            if(e!=null)book.Right((here?"本图  ·  ":"")+e.target.Direction(),1529,161,193,21,GameInk.fog);
            PaintTile(scene,e);
            if(e==null){
                book.RedX(868,584,39);
                book.T("当前位置",906,584,556,26,GameInk.gold);
                book.T("选择左侧条目后，可查看目标分图与触发方式。",847,642,679,22,GameInk.bone);
                return;
            }
            string kind=chapter==2?Method(e.target):chapter==1||recStart>=0&&chosen>=recStart?"支线":"主线";
            book.T(kind,847,586,68,22,GameInk.gold);
            book.Vertical(919,559,54,.5f);
            book.T(e.title,946,585,448,30,GameInk.pearl);
            book.Right(Badge(e),1523,586,114,20,Hue(e.state));
            Paragraph(e.action,847,624,714,683,24,27,3,GameInk.bone);
            string note=e.note;
            bool warning=e.state==Journal.State.Caution || e.state==Journal.State.Missed || e.state==Journal.State.Unknown;
            if(string.IsNullOrEmpty(note))note=here?"按 F7 查看这张分图，金色准星指向目标。":"黄标位于目标分图。到达对应场景后，可用 F7 对照当前位置。";
            book.FadeLine(845,720,685,GameInk.C("DED6C6",.29f),4);
            book.Star(862,762,18,warning?GameInk.ember:GameInk.gold);
            Paragraph(note,890,Lines(note,31).Count==1?747:732,801,645,20,31,2,warning?GameInk.ember:GameInk.fog);
        }
        void Footer(){
            book.Divider();
            book.Key(49,856,"Tab","切页",55,65);
            book.Key(201,856,"↑ ↓","选择",60,63);
            if(chapter==2){
                book.Key(355,856,"← →","筛选",60,65);
                book.Key(516,856,"Q / E","地区",68,65);
                book.Key(675,856,"PgUp / PgDn","翻页",130,63);
                if(journal.p.unread.Count>0)book.Mid("部分进度未读取",994,856,214,18,GameInk.ember);
                else book.Key(915,856,"R","回本区",46,100);
            }else{
                book.Key(365,856,"← →","翻页",65,70);
                if(chapter==1)book.Key(557,856,"F","筛选",47,71);
                if(journal.p.unread.Count>0)book.Mid("部分记录无法读取，进度可能不完整。",908,856,405,17,GameInk.ember);
                else book.Mid("存档 "+journal.p.slot.ToString("00")+"   ·   开启手记时刷新",901,856,354,18,GameInk.gray);
            }
            bool onMap=Selection()!=null && Selection().target.scene==journal.p.scene;
            Button(2,1130,828,201,58);Button(1,1351,827,225,60);
            if(guideOver==2)book.Band(1130,856,201,44,GameInk.C("71624E",.36f));
            if(guideOver==1)book.Band(1351,856,225,44,GameInk.C("71624E",.36f));
            book.Key(1136,856,"Z / F7",onMap?"本图定位":"场景全图",92,98);
            book.Key(1374,856,"F6 / Esc","关闭",103,72);
        }
        void DrawGuide(){
            guideFrame=Time.frameCount;
            buttons.Clear();book.StartPage(scale,1600*scale,900*scale);
            Header();SubBar();RowPanel();Detail();Footer();
            book.End();
        }
    }
}