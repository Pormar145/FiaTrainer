using System;
using UnityEngine;
namespace FiaTools {
    internal sealed partial class AreaMap {
        Rect closeButton,topKey,coachButton,guideKey;
        void Background(){
            var b=backgroundLayer;b.Begin();
            b.Box(0,0,viewWidth,viewHeight,GameInk.C("0D0E0E"));
            float h=Mathf.Max(viewHeight,viewWidth/1.397f);
            b.Art("map_rough",(viewWidth-h*1.397f)/2,(viewHeight-h)/2,h*1.397f,h,GameInk.C("AF9F8C",.105f));
            b.Shade(0,0,viewWidth,viewHeight,GameInk.C("0D0E0E",.9f),2);
            b.End();
        }
        void MapEdges(Vector2 center,Vector2 extent){
            var b=iconsLayer;
            float x=center.x-extent.x/2,y=center.y-extent.y/2;
            float w=extent.x,h=extent.y;
            var edge=GameInk.C("0D0E0E");
            float fx=Mathf.Min(76,w*.14f),fy=Mathf.Min(48,h*.14f);
            if(x>0)b.Shade(0,0,x+1,viewHeight,edge,0);
            if(x+w<viewWidth)b.Shade(x+w-1,0,viewWidth-x-w+1,viewHeight,edge,1);
            if(y>0)b.Shade(0,0,viewWidth,y+1,edge,2);
            if(y+h<viewHeight)b.Shade(0,y+h-1,viewWidth,viewHeight-y-h+1,edge,3);
            b.Shade(x-1,0,fx,viewHeight,edge,1);b.Shade(x+w-fx+1,0,fx,viewHeight,edge,0);
            b.Shade(0,y-1,viewWidth,fy,edge,3);b.Shade(0,y+h-fy+1,viewWidth,fy,edge,2);
            b.Corners(20,20,viewWidth-40,viewHeight-40,3.25f,GameInk.C("E3DCCE",.56f));
        }
        void Compass(GameInk k,float x,float y,float s){
            k.Mid("N",x,y-47*s,66*s,19*s,white);
            k.Dot("AvatarFrame",x,y,77*s,GameInk.C("E7DCC2",.48f));
            for(int i=0;i<16;i++){
                Vector2 d=new Vector2(Mathf.Sin(i*Mathf.PI/8),Mathf.Cos(i*Mathf.PI/8))*s;
                float start=i%2==0?26:29;
                k.Stroke(x+d.x*start,y+d.y*start,x+d.x*32,y+d.y*32,1,GameInk.C("ECE0C3",.64f));
            }
            k.Art("Star",x-17*s,y-24*s,34*s,48*s,GameInk.C("EFE3C9",.63f),0,45);
            k.Star(x,y,53*s,GameInk.C("FBF4E4",.95f));
            k.Dot("mapTarget",x,y,17*s,GameInk.C("4D4134"));
        }
        void DrawMark(Layer layer,Kind kind,string sprite,float x,float y,float s,bool inactive=false){
            if(kind==Kind.Hero){layer.RedX(x,y,43*s);return;}
            if(kind==Kind.Common){layer.Star(x,y,24*s,GameInk.pearl);return;}
            if(kind==Kind.Gate){
                int dir=sprite[sprite.Length-1]-'0';
                float angle=dir==0?90:dir==1?-90:dir==2?180:0;
                Color tone=inactive?softRed:white;
                layer.Dot("mapTarget",x,y,50*s,tone);
                layer.Art("arrow2",x-12*s,y-12*s,24*s,24*s,tone,0,angle);
                if(inactive)layer.Stroke(x-10*s,y+11*s,x+10*s,y-11*s,2*s,softRed);
                return;
            }
            float size=(kind==Kind.Camp?58:kind==Kind.Coach?62:60)*s;
            var tone2=kind==Kind.Camp?GameInk.C("F6DEB8"):kind==Kind.Coach?GameInk.C("E7DFE4"):Color.white;
            layer.Paint(x-size/2,y-size/2,size,size,tone2,sprite);
        }
        void LegendItem(int i,Kind kind,string sprite,string name,int total,Color tint){
            float x=viewWidth,y=(viewHeight-900)/2+292+i*51;
            DrawMark(side,kind,sprite,x+66,y,1);
            side.T(name,x+109,y,kind==Kind.Coach?86:172,23,tint);
            if(total>=0)side.Right(total.ToString(),x+355,y,49,24,tint);
            if(kind==Kind.Coach && coach!=null)side.T(coachState,x+204,y,98,18,legendHover?white:muted);
            if(kind==Kind.Gate && inactiveGates>0)side.T(inactiveGates+" 个未开放",x+199,y,115,16,softRed);
        }
        void DrawBar(){
            float x=viewWidth,v=(viewHeight-900)*.5f,l=x+44,r=x+355,m=x+201;
            side.Box(x,0,Sidebar,viewHeight,GameInk.C("1C1C1B"));
            side.Art("skyline",x,0,402,v+272,GameInk.C("D8C7AF",.43f));
            side.Shade(x,0,402,v+272,GameInk.C("1C1C1B"),2);
            side.Vertical(x,0,viewHeight,.6f);
            topKey=new Rect(x+80,v+33,242,60);
            side.Trim(x+83,v+62,236,43,4.2f,topKey.Contains(nib)?gold:white);
            side.Mid("场景全图",m,v+62,189,27,GameInk.pearl,1.5f);
            side.Mid(areaName,m,v+138,357,areaName.Length<=7?43:Math.Min(40,335/areaName.Length),GameInk.pearl,2);
            side.FadeLine(x+19,v+201,360,GameInk.C("F5EDDD",.63f),5);
            side.T("地图标记",l,v+238,200,22,muted);
            if(zoom>1.01f)side.Right(zoom.ToString("0.0")+" ×",r,v+238,112,20,gold);
            coachButton=new Rect(x+32,v+420,338,50);
            if(legendHover)side.Band(x+31,v+445,343,46,GameInk.C("5A4261",.50f),true);
            LegendItem(0,Kind.Hero,"hero","当前位置",-1,white);
            LegendItem(1,Kind.Gate,"gate0","出入口",gates,white);
            LegendItem(2,Kind.Camp,"camp","篝火存档点",camps,fire);
            LegendItem(3,Kind.Coach,"coach","马车站",coach!=null?1:0,violet);
            LegendItem(4,Kind.Common,"spot","普通光点",common,white);
            LegendItem(5,Kind.Rare,"rare","重要道具",rare,yellow);
            side.FadeLine(x+25,v+584,349,GameInk.C("EAE2D2",.43f),4);
            side.T("未拾取",l,v+621,113,22,muted);
            int left=common+rare;
            side.Right(left+" 处",r,v+621,98,23,white);
            if(left<=9){
                for(int i=0;i<left;i++)side.Star(x+147+i*18,v+621,13,i<rare?(Color)yellow:GameInk.C("E8E0CF",.68f));
            }else{
                float segment=157f/left;
                for(int i=0;i<left;i++)side.Box(x+141+i*segment,v+620,Mathf.Max(1,segment-2),3,i<rare?yellow:muted);
            }
            string message=left==0?"当前场景没有可拾取的光点。":"拾取后，光点将从地图上消失。";
            if(coach!=null)message="点击「马车站」定位召车铃。";
            if(links>0)message="悬停在区内通道上可查看落点。";
            if(objective!=null)message="手记 · "+objective.title;
            if(hovered!=null){
                message=legendHover?coachHint:hovered.label;
                if(hovered.linked)message+="  ·  虚线指向传送落点";
            }
            var lines=Lines(message,16);
            for(int i=0;i<lines.Count && i<3;i++)side.T(lines[i],l,v+680+(i-(lines.Count-1)*.5f)*26,320,lines.Count>1?18:20,
                hovered==null?(objective==null?muted:yellow):(hovered==coach?violet:hovered.type==Kind.Camp?fire:hovered.type==Kind.Rare?yellow:white));
            side.FadeLine(x+25,v+728,349,GameInk.C("EAE2D2",.43f),4);
            side.T("鼠标或方向键移动羽毛笔",l,v+762,326,19,muted);
            side.T(zoom>1.01f?"滚轮缩放 · 拖动平移 · 右键复位":"滚轮缩放  ·  拖动平移",l,v+799,326,19,muted);
            closeButton=new Rect(x+29,v+825,196,54);guideKey=new Rect(x+228,v+825,145,54);
            side.Key(l,v+852,"F7 / Esc","关闭",100,73);side.Key(x+245,v+852,"F6","手记",48,68);
        }
    }
}
