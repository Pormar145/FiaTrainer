using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using UiText=UnityEngine.UI.Text;

namespace FiaTools {
    // Shared overlay painter. It owns its UI objects and reuses them when a selection changes.
    internal class GameInk {
        internal static Color C(string hex,float alpha=1){
            Color color; if(!palette.TryGetValue(hex,out color)){
                ColorUtility.TryParseHtmlString("#"+hex,out color);palette.Add(hex,color);
            }
            color.a=alpha;return color;
        }
        static readonly Dictionary<string,Color> palette=new Dictionary<string,Color>();
        internal static readonly Color bone=C("F5F1E9"),pearl=C("FCFBF6"),fog=C("C2BEB5"),gray=C("B6B1A8"),
            gold=C("E5C790"),leaf=C("B7C3A0"),ember=C("F1B076"),lilac=C("D7BEDF"),sun=C("FFDA77");
        static readonly Vector2 origin=new Vector2(0,1);
        protected readonly RectTransform bodies,letters;
        readonly List<Image> pictures=new List<Image>();
        readonly List<TextMeshProUGUI> types=new List<TextMeshProUGUI>();
        readonly List<UiText> spare=new List<UiText>();
        struct Metrics { internal float nominal,available; }
        readonly List<Metrics> metrics=new List<Metrics>();
        static readonly Dictionary<char,string> characters=new Dictionary<char,string>();
        static string Single(char c){
            string value;
            if(!characters.TryGetValue(c,out value)){value=c.ToString();characters.Add(c,value);}
            return value;
        }
        int imageCount,typeCount,fallbackCount;
        float unit;
        internal int Labels{get{return typeCount+fallbackCount;}}
        internal int Images{get{return imageCount;}}
        static RectTransform Node(Transform parent,string name){
            var t=(RectTransform)new GameObject(name,typeof(RectTransform)).transform;
            t.gameObject.layer=parent.gameObject.layer;
            t.SetParent(parent,false);
            t.anchorMin=t.anchorMax=t.pivot=origin;
            t.anchoredPosition=Vector2.zero;
            return t;
        }
        internal GameInk(Transform parent){
            bodies=Node(parent,"Symbols");letters=Node(parent,"Lettering");
        }
        internal void StartPage(float factor,float width,float height){
            imageCount=typeCount=fallbackCount=0;unit=factor;
            var size=new Vector2(width,height);
            if(bodies.sizeDelta!=size)bodies.sizeDelta=size;
            if(letters.sizeDelta!=size)letters.sizeDelta=size;
        }
        static void HideAfter<T>(List<T> list,int start)where T:Graphic{
            for(int k=start;k<list.Count;k++)if(list[k].gameObject.activeSelf)list[k].gameObject.SetActive(false);
        }
        internal void End(){
            HideAfter(pictures,imageCount);HideAfter(types,typeCount);HideAfter(spare,fallbackCount);
        }
        void Fit(RectTransform t,float x,float y,float width,float height,bool mid){
            float w=Mathf.Max(1,width*unit),h=Mathf.Max(1,height*unit);
            var pos=new Vector2(x*unit+(mid?w/2:0),-y*unit-(mid?h/2:0));
            var size=new Vector2(w,h);
            if(!mid){pos.x=Mathf.Round(pos.x);pos.y=Mathf.Round(pos.y);size.x=Mathf.Round(w);size.y=Mathf.Round(h);}
            if(t.anchoredPosition!=pos)t.anchoredPosition=pos;
            if(t.sizeDelta!=size)t.sizeDelta=size;
            if(!t.gameObject.activeSelf)t.gameObject.SetActive(true);
        }
        internal Image Pic(Sprite spr,float x,float y,float w,float h,Color tint,float sliced=0,float angle=0){
            if(imageCount==pictures.Count){
                var rt=Node(bodies,"Shape");rt.pivot=Vector2.one*.5f;
                var img=rt.gameObject.AddComponent<Image>();img.raycastTarget=false;pictures.Add(img);
            }
            var a=pictures[imageCount++];
            Fit(a.rectTransform,x,y,w,h,true);
            a.sprite=spr;a.color=tint;
            a.type=sliced>0 && spr!=null?Image.Type.Sliced:Image.Type.Simple;
            if(a.type==Image.Type.Sliced){float mult=sliced/unit;if(!Mathf.Approximately(a.pixelsPerUnitMultiplier,mult))a.pixelsPerUnitMultiplier=mult;}
            var rot=angle==0?Quaternion.identity:Quaternion.Euler(0,0,angle);
            if(a.transform.localRotation!=rot)a.transform.localRotation=rot;
            return a;
        }
        internal Image Box(float x,float y,float w,float h,Color c){return Pic(null,x,y,w,h,c);}
        internal Image Art(string name,float x,float y,float w,float h,Color c,float slices=0,float angle=0){
            var sp=InkArt.Get(name);
            // Title screen and some cutscenes have no pause canvas.
            if(sp==null && name!="TitleBg" && name!="line")c=Color.clear;
            return Pic(sp,x,y,w,h,c,slices,angle);
        }
        internal void Dot(string name,float x,float y,float size,Color tint){Art(name,x-size/2,y-size/2,size,size,tint);}
        internal void RedX(float x,float y,float size){Dot("playerX",x,y,size,Color.white);}
        internal void Segment(Vector2 a,Vector2 b,Color col,float thickness=1.5f){Stroke(a.x,a.y,b.x,b.y,thickness,col);}
        internal void Legacy(string msg,float x,float cy,float w,float size,Color tint,int align=0){
            if(spare.Count==fallbackCount){
                var text=Node(letters,"Brush").gameObject.AddComponent<UiText>();
                text.raycastTarget=false;text.supportRichText=false;text.horizontalOverflow=HorizontalWrapMode.Overflow;
                text.verticalOverflow=VerticalWrapMode.Overflow;spare.Add(text);
            }
            var t=spare[fallbackCount++];float h=size*1.75f;
            Fit(t.rectTransform,x,cy-h/2,w,h,false);
            t.font=InkArt.Brush;t.fontSize=Mathf.Max(8,Mathf.RoundToInt(size*unit));
            t.alignment=align==1?TextAnchor.MiddleCenter:align==2?TextAnchor.MiddleRight:TextAnchor.MiddleLeft;
            t.color=tint;t.text=msg;
        }
        void Label(string msg,float x,float cy,float w,float size,Color tint,int align,float track){
            if(types.Count==typeCount){
                var add=Node(letters,"Caption").gameObject.AddComponent<TextMeshProUGUI>();
                add.raycastTarget=false;add.enableAutoSizing=false;add.richText=false;add.enableKerning=true;add.enableWordWrapping=false;
                add.overflowMode=TextOverflowModes.Overflow;types.Add(add);metrics.Add(new Metrics());
            }
            var t=types[typeCount++];float h=size*1.65f;
            Fit(t.rectTransform,x,cy-h/2,w,h,false);
            bool newFace=t.font!=InkArt.face;
            if(newFace)t.font=InkArt.face;
            t.alignment=align==1?TextAlignmentOptions.Midline:align==2?TextAlignmentOptions.MidlineRight:TextAlignmentOptions.MidlineLeft;
            float px=Mathf.Max(8,size*unit);
            var last=metrics[typeCount-1];float room=t.rectTransform.sizeDelta.x;
            bool changed=newFace || t.text!=msg || !Mathf.Approximately(t.characterSpacing,track) || last.nominal!=px || last.available!=room;
            t.color=tint;
            if(changed){
                t.characterSpacing=track;t.fontSize=px;
                if(t.text!=msg)t.text=msg;
                float full=t.preferredWidth;
                if(full>room+1)t.fontSize=Mathf.Max(7,px*room/full);
                metrics[typeCount-1]=new Metrics{nominal=px,available=room};
            }
        }
        static float Advance(char c){
            if(c==' ')return .33f;if(c=='·')return .50f;if(c=='–')return .80f;
            return c<128?.62f:1;
        }
        internal void T(string msg,float x,float cy,float w,float size,Color tint,int align=0,float track=0){
            if(String.IsNullOrEmpty(msg)||w<1)return;
            float em=0;bool all=InkArt.face!=null;
            for(int i=0;i<msg.Length;i++){char c=msg[i];em+=Advance(c);if(all && !InkArt.Has(c))all=false;}
            if(all){Label(msg,x,cy,w,size,tint,align,track);return;}
            size=Mathf.Min(size,w/Mathf.Max(1,em));
            if(!InkArt.face||msg=="菲娅助手"||msg.Length>38){
                Legacy(msg,x,cy,w,size,tint,align);
                if(msg=="菲娅助手")Legacy(msg,x+.6f,cy,w,size,tint,align);
                return;
            }
            // Keep the native face for supported glyphs. Only a missing glyph uses the OS brush face.
            float at=x+(align==0?0:align==1?(w-em*size)*.5f:w-em*size);
            for(int i=0;i<msg.Length;i++){
                char c=msg[i];float step=Advance(c)*size;
                if(c=='·')Star(at+step/2,cy,size*.36f,tint);
                else if(c=='–')Stroke(at+step*.19f,cy,at+step*.81f,cy,1.85f,tint);
                else if(c!=' '){
                    if(InkArt.Has(c))Label(Single(c),at-2,cy,step+4,size,tint,1,0);
                    else{Legacy(Single(c),at-2,cy,step+4,size,tint,1);Legacy(Single(c),at-1.46f,cy,step+4,size,tint,1);}
                }
                at+=step;
            }
        }
        internal void Mid(string msg,float x,float y,float w,float size,Color col,float track=0){T(msg,x-w/2,y,w,size,col,1,track);}
        internal void Right(string msg,float x,float y,float w,float size,Color col){T(msg,x-w,y,w,size,col,2);}
        internal void FadeLine(float x,float y,float width,Color color,float height=5){
            Art("line",x,y-height/2,width,height,color);
        }
        internal void Vertical(float x,float y,float len,float alpha=.35f){
            Art("line",x-len/2,y+len/2-2,len,4,C("E1D8C6",alpha),0,90);
        }
        internal void Stroke(float x1,float y1,float x2,float y2,float thickness,Color col){
            Vector2 p=new Vector2(x1,y1),q=new Vector2(x2,y2),d=q-p,m=(p+q)*.5f;
            if(d.magnitude<.01f)return;
            Pic(null,m.x-d.magnitude*.5f,m.y-thickness*.5f,d.magnitude,thickness,col,0,-Mathf.Atan2(d.y,d.x)*Mathf.Rad2Deg);
        }
        internal void Star(float x,float y,float w,Color tint){Art("Star",x-w/2,y-w*.69f,w,w*1.38f,tint);}
        internal void Feather(float x,float y,float d,Color tint){Dot("feather",x,y,d,tint);}
        internal void Trim(float x,float y,float w,float h,float mul,Color tint){Art("outline",x,y-h/2,w,h,tint,mul);}
        internal void Corners(float x,float y,float w,float h,float mul,Color tint){Art("outline2",x,y,w,h,tint,mul);}
        internal void Band(float x,float y,float w,float h,Color tint,bool ends=false){
            Art("TitleBg",x,y-h/2,w,h,tint,2);
            if(ends)Art("barFrame",x,y-h/2,w,h,C("FEF6E4",.9f),1.85f);
        }
        internal void Key(float x,float y,string key,string desc,float keyw=54,float descw=122){
            Box(x,y-17,keyw,34,C("050505",.74f));
            if(key.IndexOf("↑")>=0||key.IndexOf("←")>=0) Legacy(key,x,y,keyw,21,bone,1);
            else T(key,x,y,keyw,19,pearl,1);
            T(desc,x+keyw+13,y,descw,19,fog);
        }
        internal void Divider(float y=814){
            FadeLine(11,y,778,C("E2DBCA",.50f),4);
            Star(800,y,16,C("F5E8CD",.95f));
            FadeLine(811,y,778,C("E2DBCA",.50f),4);
        }
    
        internal void Shade(float x,float y,float w,float h,Color c,int direction){
            if(w<=0 || h<=0)return;
            if(direction<2)Art("wash",x,y,w,h,c,0,direction==0?0:180);
            else Art("wash",x+(w-h)/2,y+(h-w)/2,h,w,c,0,direction==2?-90:90);
        }
        internal void Paper(float amount=.18f){
            Box(0,0,1600,900,C("111110"));
            Art("map_rough",-36,-131,1672,1196,C("C9BCAB",amount));
            Shade(0,0,1600,900,C("151515",.92f),2);
            Shade(0,0,870,900,C("161616",.66f),1);
        }
        internal void Section(float x,float y,float w,string caption,float fontSize=26){
            float cx=x+w/2;
            float gap=caption.Length*fontSize+86;
            float half=(w-gap)*.5f;
            if(half>15){FadeLine(x,y,half,C("DFD3BB",.5f),4);FadeLine(cx+gap/2,y,half,C("DFD3BB",.5f),4);}
            Trim(cx-gap/2,y,gap,40,4.9f,bone);
            Mid(caption,cx,y,gap-44,fontSize,bone,1.5f);
        }
    
    }
}
