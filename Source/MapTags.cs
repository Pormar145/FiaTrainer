using System;
using System.Collections.Generic;
using UnityEngine;

namespace FiaTools {
    internal sealed partial class AreaMap {
        readonly List<Rect> occupied=new List<Rect>();
        readonly List<Rect> labels=new List<Rect>();
        static Rect Around(Vector2 center,float radius){
            return new Rect(center.x-radius,center.y-radius,radius*2,radius*2);
        }
        static Rect Pad(Rect r,float gap){return Rect.MinMaxRect(r.xMin-gap,r.yMin-gap,r.xMax+gap,r.yMax+gap);}
        static float SizeOf(Kind kind){
            if(kind==Kind.Hero || kind==Kind.Coach)return 20;
            if(kind==Kind.Common)return 12;
            return 17;
        }
        static float TagWidth(string name,int size){
            float w=30;
            foreach(char c in name){
                if(c==' ')w+=.3f*size;
                else if(c=='·')w+=.47f*size;
                else if(c=='+' || c=='Ⅱ'||c=='Ⅲ'||c=='Ⅳ'||c=='Ⅴ'||c=='Ⅵ')w+=size;
                else if(c<128)w+=.64f*size;
                else w+=size;
            }
            return Mathf.Ceil(w);
        }
        bool Fits(Rect r,float margin){
            if(r.xMin<margin||r.yMin<margin||r.xMax>viewWidth-margin||r.yMax>viewHeight-margin)return false;
            foreach(Rect obstacle in occupied)if(obstacle.Overlaps(r))return false;
            return true;
        }
        Vector2 LimitPoint(Vector2 p,float radius){
            return new Vector2(Mathf.Clamp(p.x,radius,viewWidth-radius),Mathf.Clamp(p.y,radius,viewHeight-radius));
        }
        Vector2 Position(Pin pin){
            float half=SizeOf(pin.type);
            // Expose the bell itself when zoomed in. A leader still ends at the hitbox.
            Vector2 target=pin.anchor;
            if(pin.type==Kind.Coach && zoom>1.05f)target.y+=target.y>viewHeight-64?-40:40;
            Vector2 start=LimitPoint(target,half+3);
            if(Fits(Around(start,half),2))return start;
            for(int ring=1;ring<=9;ring++){
                int steps=ring*8;
                float distance=ring*15;
                for(int j=0;j<steps;j++){
                    float angle=6.2831853f*j/steps;
                    Vector2 v=start+new Vector2(Mathf.Cos(angle),Mathf.Sin(angle))*distance;
                    if(Fits(Around(v,half),2))return v;
                }
            }
            return start;
        }
        Rect FindLabel(Rect span,float w,float h,bool penToLeft){
            Vector2 center=span.center;
            float right=span.xMax+32,left=span.xMin-32-w;
            float top=span.yMin-h-30,bottom=span.yMax+30;
            float middleX=center.x-w*.5f,middleY=center.y-h*.5f;
            // The first four candidates are immediately next to a pin. Search further only when crowded.
            Rect[] direct={new Rect(right,middleY,w,h),new Rect(left,middleY,w,h),
                new Rect(middleX,top,w,h),new Rect(middleX,bottom,w,h)};
            for(int k=0;k<4;k++){
                Rect r=direct[k<2 && !penToLeft ? 1-k : k];
                if(Fits(Pad(r,3),3))return r;
            }
            for(int k=1;k<=12;k++){
                float shift=k*15f;
                for(int d=-1;d<=1;d+=2){
                    float dx=shift*d;
                    Rect r=new Rect(right,middleY+dx,w,h);
                    if(Fits(Pad(r,3),3))return r;
                    r.x=left;
                    if(Fits(Pad(r,3),3))return r;
                    r.x=middleX+dx;r.y=top;
                    if(Fits(Pad(r,3),3))return r;
                    r.y=bottom;
                    if(Fits(Pad(r,3),3))return r;
                }
            }
            // On a particularly dense map find the closest free slot with a leader line.
            Rect best=new Rect();
            float score=float.MaxValue;
            for(float y=8;y<viewHeight-h-6;y+=13)for(float x=8;x<viewWidth-w-6;x+=19){
                Rect r=new Rect(x,y,w,h);
                float cost=(r.center-center).sqrMagnitude;
                if(cost<score && Fits(Pad(r,3),3)){best=r;score=cost;}
            }
            return best;
        }
        void Tag(Pin main){
            int size=main.label.Length>12?19:22;
            float w=Mathf.Min(TagWidth(main.label,size),viewWidth-24),h=size+18;
            var p=main.pos;
            var direction=FeatherDirection(nib);
            float pad=ph/(900f*scale);
            // Keep the tooltip away from the plume and from nearby markers.
            var quillBox=new Rect(nib.x+(direction.x>0?-5:-41)*pad,nib.y+(direction.y>0?-49:0)*pad,46*pad,49*pad);
            occupied.Add(Pad(quillBox,4));
            Rect span=new Rect(p,Vector2.zero);
            Rect r=FindLabel(span,w,h,direction.x<0);
            if(r.width==0){
                float xx=p.x>viewWidth/2?p.x-w-36:p.x+36;
                r=new Rect(Mathf.Clamp(xx,6,viewWidth-w-6),Mathf.Clamp(p.y-h/2,7,viewHeight-h-7),w,h);
            }
            main.tag=r;labels.Add(r);
            Color tint=main.type==Kind.Coach?violet:main.type==Kind.Camp?fire:
                (main==objectivePin||main.type==Kind.Rare)?yellow:main.inactive?softRed:white;
            var end=new Vector2(Mathf.Clamp(p.x,r.xMin+2,r.xMax-2),Mathf.Clamp(p.y,r.yMin+4,r.yMax-4));
            iconsLayer.Segment(p,end,tint,1.6f);
            iconsLayer.Art("TitleBg",r.x-3,r.y,r.width+6,r.height,GameInk.C("090806",.97f),3.5f);
            iconsLayer.Art("barFrame",r.x,r.y+2,r.width,r.height-4,tint,2.55f);
            iconsLayer.Mid(main.label,r.center.x,r.center.y,r.width-17,size,tint);
        }
        // A local transfer can lead back to a different gate. Indicate the landing only while inspecting it.
        void DrawLink(){
            if(hovered==null || !hovered.shown || !hovered.linked)return;
            Vector2 from=hovered.pos, to=Project(hovered.landing),delta=to-from;
            float len=delta.magnitude;
            if(len<45f)return;
            Vector2 unit=delta/len,normal=new Vector2(-unit.y,unit.x);
            float end=Mathf.Min(len-23,Mathf.Sqrt(viewWidth*viewWidth+viewHeight*viewHeight)+20);
            for(float i=22;i<end;i+=20)iconsLayer.Segment(from+unit*i,from+unit*Mathf.Min(end,i+12),active,2.5f);
            Vector2 tip=to-unit*21;
            if(len>58f){
                iconsLayer.Segment(tip,tip-unit*11+normal*7,active,3);
                iconsLayer.Segment(tip,tip-unit*11-normal*7,active,3);
            }
            bool near=false;
            foreach(var p in marks)if(p.shown && (p.pos-to).sqrMagnitude<20*20){near=true;break;}
            if(!near)iconsLayer.Star(to.x,to.y,22,GameInk.gold);
        }
        void DrawPins(){
            occupied.Clear();labels.Clear();
            foreach(var p in marks){
                p.tag=new Rect();p.anchor=Project(p.world);
                p.shown=p.anchor.x>=0 && p.anchor.y>=0 && p.anchor.x<=viewWidth && p.anchor.y<=viewHeight;
                if(!p.shown)continue;
                p.pos=Position(p);
                occupied.Add(Around(p.pos,SizeOf(p.type)+2));
                if((p.pos-p.anchor).sqrMagnitude>6){
                    Color stroke=p.type==Kind.Coach?violet:p.type==Kind.Camp?fire:p.type==Kind.Rare?amber:wire;
                    iconsLayer.Segment(p.anchor,p.pos,stroke);
                    iconsLayer.Box(p.anchor.x-2,p.anchor.y-2,4,4,stroke);
                }
            }
            DrawLink();DrawObjective();
            Vector2 north=new Vector2(viewWidth-101,103);
            if(Fits(Around(north,52),2)){
                occupied.Add(Around(north,52));
                Compass(iconsLayer,north.x,north.y,1);
            }
            if(hovered!=null && hovered.shown && !legendHover && !dragging)Tag(hovered);
            foreach(var p in marks){
                if(!p.shown)continue;
                DrawMark(iconsLayer,p.type,p.sprite,p.pos.x,p.pos.y,p==hovered?1.12f:1,p.inactive);
            }
        }
    }
}
