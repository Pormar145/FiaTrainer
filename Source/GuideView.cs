using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.SceneManagement;
using UO=UnityEngine.Object;

namespace FiaTools {
    internal sealed partial class AreaMap {
        const int Rows=5;
        // Keep the original mode numbers for map/guide round trips and older tests.
        const int Collectable=4;
        static readonly int[] filterOrder={0,1,Collectable,2,3};
        readonly PageArrows guideArrows=new PageArrows();
        Vector2 guideMouse;
        bool guideKeyboard;
        bool CanCollect(Journal.Entry entry){
            if(!entry.target.IsItem)return false;
            if(entry.state==Journal.State.Here)return true;
            if(entry.state!=Journal.State.Ready)return false;
            return entry.target.source!=Journal.Source.Shop || journal.p.money>=entry.target.value;
        }
        void CycleFilter(int direction){
            int n=filterOrder.Length;
            areaMode=filterOrder[(Array.IndexOf(filterOrder,areaMode)+n+direction)%n];
            Rebuild();
        }
        RectTransform guideRoot,guideSheet;
        Layer book;
        Journal journal;
        Journal.Entry objective;
        readonly List<Journal.Entry> entries=new List<Journal.Entry>();
        int chapter,district,sideMode,areaMode,chosen,first,recStart,guideFrame,guideOver;
        float marginX,marginY;
        string currentTile;
        Sprite tileSprite;
        readonly List<Control> buttons=new List<Control>();
        struct Control {
            internal Rect r;
            internal int key;
            internal Control(int key,float x,float y,float w,float h){this.key=key;r=new Rect(x,y,w,h);}
        }
        void Button(int key,float x,float y,float w,float h){buttons.Add(new Control(key,x,y,w,h));}
        internal Journal.Entry Selection(){
            return chosen<0||chosen>=entries.Count?null:entries[chosen];
        }
        public void OpenGuide(Scene scene,string slot,Vector2 hero,bool resume){
            InkArt.Prepare(font);
            if(guideRoot==null){
                guideRoot=Node("F6 Journal",root.parent);
                var paper=guideRoot.gameObject.AddComponent<Image>();
                paper.color=new Color32(19,18,17,255);paper.raycastTarget=false;
                guideSheet=Node("Sheet",guideRoot);
                guideSheet.gameObject.AddComponent<RectMask2D>();
                book=new Layer(this,guideSheet);
            }
            journal=new Journal(Journal.Progress.Capture(scene,slot,hero));
            if(!resume){
                sideMode=areaMode=chapter=0;
                district=journal.region;
            }
            guideRoot.SetAsLastSibling();guideRoot.gameObject.SetActive(true);
            GuideSize(Screen.width,Screen.height);
            guideOver=-1;guideArrows.Reset();guideKeyboard=true;guideMouse=Input.mousePosition;
            Rebuild(resume);
            DrawGuide();
        }
        public void CloseGuide(){
            if(guideRoot!=null)guideRoot.gameObject.SetActive(false);
            journal=null;
            entries.Clear();buttons.Clear();
            FreeTile();
        }
        void ReleaseGuide(){
            CloseGuide();
            if(guideRoot!=null)UO.Destroy(guideRoot.gameObject);
        }
        void FreeTile(){
            if(tileSprite!=null){UO.Destroy(tileSprite.texture);UO.Destroy(tileSprite);}
            tileSprite=null;currentTile=null;
        }
        // Decode only the selected location. The guide never loads a gameplay scene.
        Sprite Tile(string scene){
            if(currentTile==scene && tileSprite!=null)return tileSprite;
            FreeTile();
            using(Stream data=typeof(AreaMap).Assembly.GetManifestResourceStream("GuideMaps."+scene+".jpg")){
                if(data==null)return null;
                byte[] buffer;
                using(var reader=new BinaryReader(data))buffer=reader.ReadBytes((int)data.Length);
                var t=new Texture2D(2,2,TextureFormat.RGB24,false);
                if(!ImageConversion.LoadImage(t,buffer,true)){UO.Destroy(t);return null;}
                t.wrapMode=TextureWrapMode.Clamp;t.filterMode=FilterMode.Bilinear;t.name="Journal_"+scene;
                tileSprite=Sprite.Create(t,new Rect(0,0,t.width,t.height),new Vector2(.5f,.5f),100,0,SpriteMeshType.FullRect);
                currentTile=scene;return tileSprite;
            }
        }
        void GuideSize(int width,int height){
            pw=Math.Max(1,width);ph=Math.Max(1,height);
            scale=Mathf.Max(.1f,Mathf.Min(pw/1600f,ph/900f));
            marginX=Mathf.Round((pw-1600*scale)/2f);marginY=Mathf.Round((ph-900*scale)/2f);
            Frame(guideRoot,0,0,pw,ph);
            Frame(guideSheet,marginX,marginY,1600*scale,900*scale);
        }
        internal void Focus(Journal.Entry entry){
            if(entry!=null && entry.target.scene==scene.name){
                objective=entry;
                objectivePin=new Pin(Kind.Rare,entry.target.at,entry.title,"target");
                Draw();
            }
        }
        void DrawObjective(){
            if(objectivePin!=null){objectivePin.shown=false;objectivePin.tag=new Rect();}
            if(objective==null)return;
            Vector2 to=Project(objective.target.at);
            if(to.x<0||to.y<0||to.x>viewWidth||to.y>viewHeight)return;
            Vector2 spot=LimitPoint(to,19);
            foreach(var pin in marks){
                if(pin.type!=Kind.Hero && pin.shown && (pin.world-objective.target.at).sqrMagnitude<1.5f){spot=pin.pos;break;}
            }
            if(objectivePin!=null){objectivePin.pos=spot;objectivePin.shown=true;}
            occupied.Add(Around(spot,27));
            iconsLayer.Symbol("target",spot.x,spot.y,80);
        }
        int SideCount(){
            int n=0;
            foreach(var e in journal.side)if(e.Current||e.state==Journal.State.Site)n++;
            return n;
        }
        void Rebuild(bool keep=false){
            entries.Clear();recStart=-1;
            if(chapter==0){
                entries.AddRange(journal.main);
                if(entries.Count<=3){
                    foreach(var e in journal.side){
                        if(!e.Current || entries.Count>=4)continue;
                        bool same=entries.Exists(x=>x.target==e.target);
                        if(same)continue;
                        if(recStart==-1)recStart=entries.Count;
                        entries.Add(e);
                    }
                }
            }else if(chapter==1){
                foreach(var e in journal.side)if(sideMode==1 || e.Current || e.state==Journal.State.Site)entries.Add(e);
            }else{
                foreach(var e in journal.local[district]){
                    if(areaMode==1 && (!e.target.IsItem||e.state==Journal.State.Done))continue;
                    if(areaMode==Collectable && !CanCollect(e))continue;
                    if(areaMode==2 && e.target.IsItem)continue;
                    if(areaMode==3 && !e.target.IsItem)continue;
                    entries.Add(e);
                }
            }
            if(!keep)chosen=first=0;
            chosen=Mathf.Clamp(chosen,0,Mathf.Max(0,entries.Count-1));
            first=chosen/Rows*Rows;
        }
        int Hit(Vector2 cursor){
            foreach(var b in buttons)if(b.r.Contains(cursor))return b.key;
            return -1;
        }
        void Choose(int index){
            if(entries.Count==0)return;
            chosen=Mathf.Clamp(index,0,entries.Count-1);
            first=chosen/Rows*Rows;
        }
        // Controls are handled by the assistant while the game's input modules are paused.
        int GuideInput(int command){
            if(command==1||command==2)return command;
            if(command>=10&&command<=12){
                chapter=command-10;
                if(chapter==2){district=journal.region;areaMode=0;}
                Rebuild();
            }
            else if(command==20 || command==21){
                if(chapter==2){
                    int n=Journal.regions.Length;
                    district=(district+(command==20?n-1:1))%n;Rebuild();
                }else{
                    chapter=(chapter+(command==20?2:1))%3;Rebuild();
                }
            }
            else if(command==22){district=journal.region;Rebuild();}
            else if(command==23 || command==24){
                if(chapter==2)CycleFilter(command==23?1:-1);
                else{
                    if(chapter==1)sideMode=1-sideMode;
                    else chapter=1;
                    Rebuild();
                }
            }else if(command>=30&&command<=34){areaMode=command-30;Rebuild();}
            else if(command==40)Choose(chosen-1);
            else if(command==41)Choose(chosen+1);
            else if(command==42 && first>0)Choose(first-Rows);
            else if(command==43 && first+Rows<entries.Count)Choose(first+Rows);
            else if(command==44)Choose(0);
            else if(command==45)Choose(entries.Count-1);
            else if(command>=100&&command<100+Rows)Choose(first+command-100);
            else return 0;
            guideOver=-1;DrawGuide();
            return 0;
        }
        internal int GuideTick(){
            if(Screen.width!=pw || Screen.height!=ph){GuideSize(Screen.width,Screen.height);DrawGuide();}
            if(guideFrame==Time.frameCount)return 0;
            Vector2 m=Input.mousePosition;
            bool click=Input.GetMouseButtonDown(0);
            if(click || (m-guideMouse).sqrMagnitude>.25f){guideKeyboard=false;guideArrows.Reset();}
            guideMouse=m;
            var p=new Vector2((m.x-marginX)/scale,(ph-m.y-marginY)/scale);
            int key=guideKeyboard?-1:Hit(p);
            if(click && key>0)return GuideInput(key);
            bool prev=Input.GetKey(KeyCode.LeftShift)||Input.GetKey(KeyCode.RightShift);
            int cmd=-1;
            int move=guideArrows.Read();
            if(Input.GetKeyDown(KeyCode.Tab))cmd=10+(chapter+(prev?2:1))%3;
            else if(Input.GetKeyDown(KeyCode.Alpha1))cmd=10;
            else if(Input.GetKeyDown(KeyCode.Alpha2))cmd=11;
            else if(Input.GetKeyDown(KeyCode.Alpha3))cmd=12;
            else if(Input.GetKeyDown(KeyCode.Q))cmd=20;
            else if(Input.GetKeyDown(KeyCode.E))cmd=21;
            else if(Input.GetKeyDown(KeyCode.F))cmd=prev?24:23;
            else if(chapter==2 && Input.GetKeyDown(KeyCode.R))cmd=22;
            else if(Input.GetKeyDown(KeyCode.Home))cmd=44;
            else if(Input.GetKeyDown(KeyCode.End))cmd=45;
            else if(Input.GetKeyDown(KeyCode.PageUp))cmd=42;
            else if(Input.GetKeyDown(KeyCode.PageDown))cmd=43;
            else if(Input.GetKeyDown(KeyCode.Z)||Input.GetKeyDown(KeyCode.Return)||Input.GetKeyDown(KeyCode.KeypadEnter))cmd=2;
            else if(Input.GetKeyDown(KeyCode.X))cmd=1;
            else if(move==-1)cmd=chapter==2 && !prev?24:42;
            else if(move==1)cmd=chapter==2 && !prev?23:43;
            else if(move==-2)cmd=40;
            else if(move==2)cmd=41;
            if(cmd>=0){
                guideKeyboard=true;guideOver=-1;
                return GuideInput(cmd);
            }
            float wheel=Input.mouseScrollDelta.y;
            if(wheel>.01f || wheel<-.01f){guideKeyboard=false;return GuideInput(wheel>0?40:41);}
            if(guideOver!=key){guideOver=key;DrawGuide();}
            return 0;
        }
    }
}