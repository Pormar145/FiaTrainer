using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using Label=UnityEngine.UI.Text;

namespace FiaTools {
    public sealed partial class Panel {
        // Overlay is a sibling of the game's UI. It never changes the scene's canvases or selection.
        Canvas canvas;
        RectTransform shapes,letters,menuSheet,menuBackdrop;
        GameInk menuInk;
        bool drawingResidents;
        const float SubLeft=310,SubTop=-27,SubWidth=1.33f,SubHeight=1.43f;
        void SetEditor(bool shown){
            if(shown && menuSheet==null){
                menuBackdrop=Layer("F8 backdrop",canvas.transform);
                var fill=menuBackdrop.gameObject.AddComponent<Image>();fill.color=GameInk.C("121211");fill.raycastTarget=false;
                menuBackdrop.anchorMin=Vector2.zero;menuBackdrop.anchorMax=Vector2.one;
                menuBackdrop.offsetMin=menuBackdrop.offsetMax=Vector2.zero;
                menuSheet=Layer("F8 Editor",menuBackdrop);
                menuSheet.gameObject.AddComponent<RectMask2D>();
                menuInk=new GameInk(menuSheet);
            }
            if(menuBackdrop!=null && menuBackdrop.gameObject.activeSelf!=shown)menuBackdrop.gameObject.SetActive(shown);
            if(shapes!=null && shapes.gameObject.activeSelf==shown)shapes.gameObject.SetActive(!shown);
            if(letters!=null && letters.gameObject.activeSelf==shown)letters.gameObject.SetActive(!shown);
        }
        void FitEditor(int width,int height){
            scale=Mathf.Max(.1f,Mathf.Min(width/1600f,height/900f));
            left=Mathf.Round((width-1600*scale)/2);
            top=Mathf.Round((height-900*scale)/2);
        }
        void PaintEditor(){
            SetEditor(true);
            menuSheet.anchoredPosition=new Vector2(left,-top);
            menuSheet.sizeDelta=new Vector2(1600*scale,900*scale);
            InkArt.Prepare(font);
            menuInk.StartPage(scale,1600*scale,900*scale);
            BeginControls();
            DrawMenu();
            FinishControls();
            menuInk.End();
            boxCount=menuInk.Images;labelCount=menuInk.Labels;
        }
        // House and wardrobe controls keep their original hit regions in the editor's inset.
        void DrawResidentPage(){
            var previous=pointer;
            pointer=new Vector2((pointer.x-SubLeft)/SubWidth,(pointer.y-SubTop)/SubHeight);
            drawingResidents=true;
            try{if(housePage)DrawHouse();else DrawStyles();}
            finally{drawingResidents=false;pointer=previous;}
        }
        static Color Warm(Color color){
            if(color==Light)return GameInk.bone;
            if(color==Aqua)return GameInk.gold;
            if(color==Sand)return GameInk.ember;
            if(color==Soft)return GameInk.fog;
            if(color==On)return GameInk.C("594C36",.65f);
            if(color==Card)return GameInk.C("2F2E2C",.6f);
            if(color==Divider)return GameInk.C("8D8372",.75f);
            if(color==Shine)return GameInk.C("3A3936",.78f);
            return GameInk.C("100F0C",.85f);
        }
        readonly List<Image> boxes=new List<Image>();
        readonly List<Label> labels=new List<Label>();
        int boxCount,labelCount,focus=-1;
        float left,top,scale;
        Vector2 pointer;
        bool clicked,replace;
        Font font;
        static readonly Vector2 TL=new Vector2(0,1);
        RectTransform Layer(string name,Transform parent) {
            RectTransform node=new GameObject(name,typeof(RectTransform)).GetComponent<RectTransform>();
            node.SetParent(parent,false);
            node.anchorMin=node.anchorMax=node.pivot=TL;
            node.anchoredPosition=Vector2.zero;
            return node;
        }
        void MakeCanvas() {
            font=Font.CreateDynamicFontFromOSFont(new string[]{"Microsoft YaHei UI","Microsoft YaHei","SimHei","SimSun","Arial"},18);
            if(font==null) font=Resources.GetBuiltinResource<Font>("Arial.ttf");
            RectTransform root=Layer("FiaOverlay",transform);
            canvas=root.gameObject.AddComponent<Canvas>();
            canvas.renderMode=RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder=32760;
            canvas.pixelPerfect=true;
            shapes=Layer("Panels",root);
            letters=Layer("Labels",root);
        }
        void Place(RectTransform r,float x,float y,float w,float h) {
            float l=Mathf.Round(x*scale), t=Mathf.Round(y*scale);
            Vector2 pos=new Vector2(left+l,-top-t);
            Vector2 size=new Vector2(Mathf.Max(1,Mathf.Round((x+w)*scale)-l),Mathf.Max(1,Mathf.Round((y+h)*scale)-t));
            if(r.anchoredPosition!=pos) r.anchoredPosition=pos;
            if(r.sizeDelta!=size) r.sizeDelta=size;
            if(!r.gameObject.activeSelf) r.gameObject.SetActive(true);
        }
        void Box(float x,float y,float w,float h,Color color) {
            if(drawingResidents){
                menuInk.Box(SubLeft+x*SubWidth,SubTop+y*SubHeight,w*SubWidth,h*SubHeight,Warm(color));
                return;
            }
            if(boxes.Count==boxCount) {
                Image img=Layer("Panel",shapes).gameObject.AddComponent<Image>();
                img.raycastTarget=false;
                boxes.Add(img);
            }
            Image item=boxes[boxCount++];
            Place(item.rectTransform,x,y,w,h);
            item.color=color;
        }
        void Text(float x,float y,float w,float h,string value,int size,Color color,bool centered=false,bool bold=false) {
            if(drawingResidents){
                menuInk.T(value,SubLeft+x*SubWidth,SubTop+(y+h/2)*SubHeight,w*SubWidth,size*1.31f,Warm(color),centered?1:0);
                return;
            }
            if(labels.Count==labelCount) {
                Label add=Layer("Label",letters).gameObject.AddComponent<Label>();
                add.font=font; add.raycastTarget=false; add.supportRichText=false;
                add.horizontalOverflow=HorizontalWrapMode.Overflow;
                add.verticalOverflow=VerticalWrapMode.Overflow;
                labels.Add(add);
            }
            Label item=labels[labelCount++];
            Place(item.rectTransform,x,y,w,h);
            item.color=color;
            item.fontStyle=bold?FontStyle.Bold:FontStyle.Normal;
            item.fontSize=Mathf.Max(8,Mathf.RoundToInt(size*scale));
            item.alignment=centered?TextAnchor.MiddleCenter:TextAnchor.MiddleLeft;
            item.text=value;
        }
        bool Tap(float x,float y,float w,float h,string value,Color bg,Color fg,int size=16,bool bold=false) {
            bool hover=new Rect(x,y,w,h).Contains(pointer);
            if(drawingResidents){
                float l=SubLeft+x*SubWidth,cy=SubTop+(y+h/2)*SubHeight,width=w*SubWidth,height=h*SubHeight;
                bool activate=StopAt(new Rect(l,cy-height/2,width,height),-1,hover);
                if(activate)return true;
                menuInk.Band(l,cy,width,height,hover?GameInk.C("6A5A41",.75f):Warm(bg),value.Length!=0);
                if((value=="<" || value==">") && InkArt.Get("arrow2")!=null){
                    menuInk.Art("arrow2",l+(width-23)/2,cy-11.5f,23,23,Warm(fg),0,value=="<"?180:0);
                    value="";
                }
            }else Box(x,y,w,h,hover?Color.Lerp(bg,Light,0.13f):bg);
            if(value.Length>0) Text(x,y,w,h,value,size,fg,true,bold);
            if(!hover || !clicked) return false;
            clicked=false;
            return true;
        }
        void TypeNumber(string chars) {
            if(focus<0 || focus>=rows.Count || chars==null) return;
            Row r=rows[focus];
            foreach(char c in chars) {
                if(c=='\b') {
                    if(replace || r.text.Length==0) r.text="";
                    else r.text=r.text.Substring(0,r.text.Length-1);
                    replace=false; Say(""); continue;
                }
                if(c>='0' && c<='9' || (r.fractional && (c=='.'||c==','))) {
                    if(replace) r.text="";
                    replace=false;
                    if(r.text.Length>=10) continue;
                    if(c=='.'||c==',') {
                        if(!r.text.Contains(".")) r.text+=r.text.Length==0?"0.":".";
                    } else r.text+=c;
                    Say("");
                }
            }
        }
        void Paint(Vector2 pos,bool press) {
            pointer=pos; clicked=press;
            if(press)navOn=false;
            if(clearFocus || clicked) { focus=-1; clearFocus=false; }
            boxCount=labelCount=0;
            if(open && !mapOpen && !guideOpen && chatId<0 && !shopping){
                PaintEditor();return;
            }
            SetEditor(false);
            if(open && !mapOpen && !guideOpen) {
                left=top=0;
                if(chatId<0 || shopping) Box(-1,-1,Screen.width/scale+2,Screen.height/scale+2,new Color(0.01f,0.025f,0.04f,0.73f));
                left=Mathf.Floor((Screen.width-W*scale)/2);
                top=Mathf.Floor((Screen.height-H*scale)/2);
                if(shopping)DrawShop();
                else return;
            } else {
                if(Time.realtimeSinceStartup<=hintUntil) {
                    left=top=18;
                    Box(0,0,445,37,Base); Box(0,0,4,37,Aqua);
                    Text(7,0,432,37,hint,16,Light,true);
                }
            }
            for(int i=boxCount;i<boxes.Count;i++) if(boxes[i].gameObject.activeSelf) boxes[i].gameObject.SetActive(false);
            for(int i=labelCount;i<labels.Count;i++) if(labels[i].gameObject.activeSelf) labels[i].gameObject.SetActive(false);
        }
        void RenderOverlay() {
            SyncSpeech();
            if((chatId>=0 && !shopping) || (!open && (nearId>=0 || Time.realtimeSinceStartup>hintUntil))) {
                if(canvas!=null && canvas.gameObject.activeSelf) canvas.gameObject.SetActive(false);
                return;
            }
            if(canvas==null) MakeCanvas();
            if(!canvas.gameObject.activeSelf) canvas.gameObject.SetActive(true);
            scale=Mathf.Max(0.1f,Mathf.Min(1.65f,Mathf.Min(Screen.width/(W+40f),Screen.height/(H+32f))));
            float x=Mathf.Floor((Screen.width-W*scale)/2), y=Mathf.Floor((Screen.height-H*scale)/2);
            if(open && chatId<0 && !shopping){
                FitEditor(Screen.width,Screen.height);
                x=left;y=top;
            }
            Vector3 mouse=Input.mousePosition;
            bool press=open && Input.GetMouseButtonDown(0);
            Vector2 point=new Vector2((mouse.x-x)/scale,(Screen.height-mouse.y-y)/scale);
            bool dispatch=false;
            if(open && chatId<0 && !shopping && !guideOpen && !mapOpen){
                bool moved=((Vector2)mouse-editorMouse).sqrMagnitude>.25f;
                editorMouse=mouse;
                if(press || moved){
                    navOn=false;editorArrows.Reset();
                    if(focus<0){navIndex=-1;navSide=page;}
                }
                if(press && focus>=0 && point.x>=1364 && point.x<1565 && Mathf.Abs(point.y-867)<=26){
                    EditorBack();press=false;
                }else if(!press)Keys();
                if(!open || mapOpen || guideOpen)return;
                dispatch=fireControl;
                if(navOn)point=new Vector2(-200,-200);
            }
            Paint(point,press);
            // Update the whole page immediately after a button changes data or tabs.
            if((press || dispatch) && open && !mapOpen && !guideOpen) {
                if(chatId>=0 && !shopping){canvas.gameObject.SetActive(false);SyncSpeech();}
                else Paint(point,false);
            }
        }
    }
}