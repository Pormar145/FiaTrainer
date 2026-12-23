using System;
using System.IO;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.SceneManagement;
using UO=UnityEngine.Object;
using UiText=UnityEngine.UI.Text;

namespace FiaTools {
    internal sealed partial class AreaMap {
        const float Sidebar=402f;
        static readonly Vector2 origin=new Vector2(0,1);
        static readonly Color32 bg=new Color32(15,15,14,255), ink=new Color32(21,21,19,255),
            active=new Color32(233,218,190,255), white=new Color32(245,241,233,255),
            blueWhite=new Color32(224,222,210,255), muted=new Color32(193,189,179,255),
            fire=new Color32(241,176,118,255), yellow=new Color32(255,218,119,255), rule=new Color32(85,81,73,255),
            violet=new Color32(215,190,223,255),
            wire=new Color32(225,216,198,190), amber=new Color32(235,195,74,190);
        static RectTransform Node(string name,Transform owner){
            var t=new GameObject(name,typeof(RectTransform)).GetComponent<RectTransform>();
            t.SetParent(owner,false);
            t.pivot=t.anchorMin=t.anchorMax=origin;
            t.anchoredPosition=Vector2.zero;
            return t;
        }
        static void Frame(RectTransform rect, float x,float y,float w,float h){
            rect.anchoredPosition=new Vector2(x,-y);
            rect.sizeDelta=new Vector2(w,h);
        }
        readonly Dictionary<string,Sprite> icons=new Dictionary<string,Sprite>();
        Sprite Art(string name){
            Sprite sp;
            if(icons.TryGetValue(name,out sp))return sp;
            using(Stream data=typeof(AreaMap).Assembly.GetManifestResourceStream("MapArt."+name+".png")){
                if(data==null)throw new InvalidDataException("Missing atlas icon "+name);
                byte[] bytes;
                using(var read=new BinaryReader(data))bytes=read.ReadBytes((int)data.Length);
                Texture2D t=new Texture2D(2,2,TextureFormat.RGBA32,false);
                if(!ImageConversion.LoadImage(t,bytes,true)){UO.Destroy(t);throw new InvalidDataException("Invalid atlas icon");}
                t.name="FiaIcon_"+name;t.filterMode=FilterMode.Bilinear;t.wrapMode=TextureWrapMode.Clamp;
                bool panel=name=="coachtag"||name=="firetag"||name=="row"||name=="chosen"||name=="chip"||name=="tag"||name=="goldtag"||name=="key"||name=="aqua";
                sp=Sprite.Create(t,new Rect(0,0,t.width,t.height),new Vector2(.5f,.5f),panel?200:100,0,SpriteMeshType.FullRect,panel?Vector4.one*12:Vector4.zero);
                icons.Add(name,sp);return sp;
            }
        }
        // Each layer keeps its UI objects. Pan and zoom update geometry without destroying and recreating the canvas.
        sealed class Layer : GameInk {
            readonly AreaMap map;
            public Layer(AreaMap map,RectTransform root):base(root){this.map=map;}
            public void Begin(){StartPage(map.scale,map.pw,map.ph);}
            public Image Paint(float x,float y,float w,float h,Color tint,string icon=null,float angle=0){
                Sprite s=icon==null?null:map.Art(icon);
                return Pic(s,x,y,w,h,tint,s!=null&&s.border!=Vector4.zero?1:0,angle);
            }
            public void Symbol(string icon,float x,float y,float size,float angle=0){
                Paint(x-size*.5f,y-size*.5f,size,size,Color.white,icon,angle);
            }
            public void Label(float x,float y,float width,float height,string value,float size,Color color,bool bold=false,int align=0){
                T(value,x,y,width,size,color,align);
            }
        }
        Font font;
        RectTransform root,window;
        RawImage world;
        Layer iconsLayer,side,backgroundLayer;
        float scale,viewWidth,viewHeight,fit,zoom,virtualWidth;
        int pw,ph;
        Vector2 pan;
        bool dragging;
        internal bool guideClick;
        Vector2 lastPointer;
        Pin hovered;
        bool needsRedraw;
        int drawFrame;
        public static bool Allowed(Scene s){return Available(s);}
        public AreaMap(Transform owner,Font font) {
            this.font=font;
            root=Node("F7 Atlas",owner);
            root.gameObject.SetActive(false);
            window=Node("Map View",root);
            window.gameObject.AddComponent<RectMask2D>();
            var background=Node("Background",window).gameObject.AddComponent<Image>();
            background.color=bg;background.raycastTarget=false;
            background.rectTransform.anchorMin=Vector2.zero;
            background.rectTransform.anchorMax=Vector2.one;
            background.rectTransform.offsetMin=background.rectTransform.offsetMax=Vector2.zero;
            backgroundLayer=new Layer(this,window);
            world=Node("Terrain",window).gameObject.AddComponent<RawImage>();
            world.raycastTarget=false;
            iconsLayer=new Layer(this,window);
            side=new Layer(this,root);
            CreateQuill();
        }
        public void Open(Scene target,Vector2 player){
            InkArt.Prepare(font);
            Collect(target,player);
            Photograph();
            world.texture=terrain;
            ResetView();
            hovered=null;drawFrame=-1;guideClick=false;
            root.SetAsLastSibling();root.gameObject.SetActive(true);
            Resize(Screen.width,Screen.height);
            OpenQuill();
            Draw();
        }
        public void Close(){
            dragging=false;quillActive=false;legendHover=false;objectivePin=null;
            hovered=null;
            if(root!=null)root.gameObject.SetActive(false);
            if(world!=null)world.texture=null;
            FreeTexture();
            objective=null;
            marks.Clear();coach=null;coachState=coachHint=null;
        }
        public void Release(){
            Close();
            ReleaseGuide();
            foreach(var sp in icons.Values)if(sp!=null){UO.Destroy(sp.texture);UO.Destroy(sp);}
            icons.Clear();
            if(root!=null)UO.Destroy(root.gameObject);
        }
        void Resize(int width,int height){
            Vector2 rel=quillActive?new Vector2(nib.x/virtualWidth,nib.y/viewHeight):Vector2.zero;
            pw=Math.Max(1,width); ph=Math.Max(1,height);
            scale=Mathf.Max(.1f,Mathf.Min(ph/900f,pw/1350f));
            virtualWidth=pw/scale;
            viewWidth=virtualWidth-Sidebar;
            viewHeight=ph/scale;
            Frame(root,0,0,pw,ph);
            Frame(window,0,0,viewWidth*scale,ph);
            fit=Mathf.Min(viewWidth/area.width,viewHeight/area.height);
            ResetView();
            if(quillActive){
                nib=new Vector2(virtualWidth*rel.x,viewHeight*rel.y);
                lastMouse=Input.mousePosition;PlaceQuill(nib);
            }
            Background();
        }
        Vector2 Mid {get{return new Vector2(viewWidth*.5f,viewHeight*.5f);}}
        Vector2 Project(Vector2 p) {
            Vector2 offset=p-area.center;offset.y=-offset.y;
            return Mid+pan+offset*(zoom*fit);
        }
        void ResetView(){zoom=1;pan=Vector2.zero;dragging=false;needsRedraw=true;}
        void LimitPan(){
            Vector2 space=(area.size*(zoom*fit)-new Vector2(viewWidth,viewHeight))*.5f;
            float pad=zoom<=1?0:18;
            pan.x=Mathf.Clamp(pan.x,-Mathf.Max(0,space.x+pad),Mathf.Max(0,space.x+pad));
            pan.y=Mathf.Clamp(pan.y,-Mathf.Max(0,space.y+pad),Mathf.Max(0,space.y+pad));
            needsRedraw=true;
        }
        void Magnify(Vector2 anchor,float steps){
            float before=zoom;
            zoom=Mathf.Clamp(zoom*Mathf.Pow(1.24f,steps),1,8);
            if(zoom<1.005f)zoom=1;
            pan=(anchor-Mid)-(anchor-Mid-pan)*(zoom/before);
            LimitPan();
        }
        void LocateCoach(){
            if(coach==null)return;
            dragging=false;
            zoom=Mathf.Max(zoom,2.25f);
            pan=new Vector2(area.center.x-coach.world.x,coach.world.y-area.center.y)*(fit*zoom);
            LimitPan();
        }
        bool Interact(Vector2 mouse,float wheel,bool press,bool held,bool reset){
            bool inside=mouse.x>=0 && mouse.x<viewWidth && mouse.y>=0 && mouse.y<viewHeight;
            if(reset)ResetView();
            if(press && !inside && (closeButton.Contains(mouse) || topKey.Contains(mouse)))return true;
            if(press && !inside && guideKey.Contains(mouse)){
                guideClick=true;return true;
            }
            bool onCoach=!inside && coach!=null && coachButton.Contains(mouse);
            if(onCoach && press)LocateCoach();
            if(inside && Mathf.Abs(wheel)>.001f)Magnify(mouse,Mathf.Clamp(wheel,-6f,6f));
            if(inside && press){dragging=true;lastPointer=mouse;}
            if(!held)dragging=false;
            if(dragging && held && mouse!=lastPointer){
                pan+=mouse-lastPointer;lastPointer=mouse;LimitPan();
            }
            if(needsRedraw){hovered=null;Draw();}
            Pin next=onCoach?coach:null;
            if(inside && !dragging){
                float best=22*22;
                foreach(var pin in marks){
                    if(!pin.shown)continue;
                    float distance=(pin.pos-mouse).sqrMagnitude;
                    float reach=SizeOf(pin.type)+3f;
                    if(distance<best && distance<=reach*reach){best=distance;next=pin;}
                }
                if(objectivePin!=null && objectivePin.shown && (objectivePin.pos-mouse).sqrMagnitude<best)next=objectivePin;
            }
            if(next!=hovered || legendHover!=onCoach){
                hovered=next;legendHover=onCoach;needsRedraw=true;
            }
            if(needsRedraw)Draw();
            return false;
        }
        public bool Tick(){
            if(Screen.width!=pw || Screen.height!=ph)Resize(Screen.width,Screen.height);
            if(terrain==null || !terrain.IsCreated()){Photograph();world.texture=terrain;needsRedraw=true;}
            if(drawFrame==Time.frameCount)return false;
            bool press=Input.GetMouseButtonDown(0),held=Input.GetMouseButton(0),right=Input.GetMouseButtonDown(1);
            float wheel=Input.mouseScrollDelta.y;
            var keys=new Vector2(Input.GetKey(KeyCode.LeftArrow)?-1:Input.GetKey(KeyCode.RightArrow)?1:0,
                Input.GetKey(KeyCode.UpArrow)?-1:Input.GetKey(KeyCode.DownArrow)?1:0);
            return DriveQuill(Input.mousePosition,keys,Time.unscaledDeltaTime,wheel,press,held,right||Input.GetKeyDown(KeyCode.Home),right);
        }
        void Draw(){
            drawFrame=Time.frameCount;
            needsRedraw=false;
            Vector2 center=Mid+pan,extent=area.size*fit*zoom;
            Frame(world.rectTransform,(center.x-extent.x/2)*scale,(center.y-extent.y/2)*scale,extent.x*scale,extent.y*scale);
            iconsLayer.Begin();
            MapEdges(center,extent);
            DrawPins();
            iconsLayer.End();
            side.Begin();DrawBar();side.End();
        }
    }
}