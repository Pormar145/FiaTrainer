using System;
using System.Collections.Generic;
using UnityEngine;

namespace FiaTools {
    // Use real time. Both pages remain usable while simulation time is stopped.
    internal sealed class PageArrows {
        int held;
        float due;
        internal void Reset(){held=0;due=0;}
        internal static bool Shift(){return Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift);}
        internal int Read(){
            bool left=Input.GetKey(KeyCode.LeftArrow)||Input.GetKey(KeyCode.A);
            bool right=Input.GetKey(KeyCode.RightArrow)||Input.GetKey(KeyCode.D);
            bool up=Input.GetKey(KeyCode.UpArrow)||Input.GetKey(KeyCode.W);
            bool down=Input.GetKey(KeyCode.DownArrow)||Input.GetKey(KeyCode.S);
            int pressed=Input.GetKeyDown(KeyCode.UpArrow)||Input.GetKeyDown(KeyCode.W)?-2:
                        Input.GetKeyDown(KeyCode.DownArrow)||Input.GetKeyDown(KeyCode.S)?2:
                        Input.GetKeyDown(KeyCode.LeftArrow)||Input.GetKeyDown(KeyCode.A)?-1:
                        Input.GetKeyDown(KeyCode.RightArrow)||Input.GetKeyDown(KeyCode.D)?1:0;
            if(pressed!=0){
                held=pressed;due=Time.unscaledTime+.35f;return pressed;
            }
            if(held==0)return 0;
            bool still=held==-2?up:held==2?down:held==-1?left:right;
            if(!still){Reset();return 0;}
            if(Time.unscaledTime<due)return 0;
            due=Time.unscaledTime+.095f;return held;
        }
    }
    public sealed partial class Panel {
        // Controls register their actual rectangles as the editor is drawn. Keyboard
        // activation goes through the same branches as mouse clicks, including guards.
        struct MenuStop {
            internal Rect area;
            internal int field;
            internal MenuStop(Rect box,int row){area=box;field=row;}
        }
        readonly List<MenuStop> stops=new List<MenuStop>(40);
        readonly PageArrows editorArrows=new PageArrows();
        Vector2 editorMouse;
        string beforeEdit="";
        bool navOn,requestBody,fireControl;
        int navIndex=-1,navSide,navScope=-1,openingFrame=-1;
        struct ReturnPoint {
            internal int view,button;
            internal ReturnPoint(int from,int id){view=from;button=id;}
        }
        // The wardrobe is reachable through either the house or the original residents.
        readonly List<ReturnPoint> viewHistory=new List<ReturnPoint>(4);
        MenuStop requested;
        int Scope(){
            return page*8+(page==3 && effects?1:page==5 && housePage?2:page==5 && stylesPage?(guestStyleTab?4:3):0);
        }
        void ResetEditorKeys(){
            stops.Clear();editorArrows.Reset();
            navOn=true;navSide=page;navIndex=navScope=focus=-1;viewHistory.Clear();
            fireControl=requestBody=false;
            beforeEdit="";openingFrame=Time.frameCount;editorMouse=Input.mousePosition;
        }
        void BeginControls(){
            int scope=Scope();
            if(navScope!=scope){
                // A layout change can move the same index to a completely different action.
                fireControl=false;
                int previous=-1;
                if(navScope/8==5 && scope/8==5){
                    // Going back to a visited view collapses the path, even for a mouse click.
                    for(int i=viewHistory.Count-1;i>=0;i--)if(viewHistory[i].view==scope%8){
                        previous=viewHistory[i].button;viewHistory.RemoveRange(i,viewHistory.Count-i);break;
                    }
                    if(previous<0 && scope%8!=0)viewHistory.Add(new ReturnPoint(navScope%8,navIndex));
                    if(scope%8==0)viewHistory.Clear();
                }else viewHistory.Clear();
                if(navScope>=0 && navIndex>=0){
                    navIndex=previous;requestBody=previous<0;
                }
                navScope=scope;navSide=page;
            }
            // No invisible button may stay armed after the mouse leaves it.
            if(!navOn && focus<0){navIndex=-1;navSide=page;requestBody=false;}
            stops.Clear();
        }
        bool StopAt(Rect box,int field,bool mouseOver){
            int index=stops.Count;
            stops.Add(new MenuStop(box,field));
            if(!navOn && mouseOver && (clicked || focus<0)){navIndex=index;navSide=page;}
            if(!fireControl || index!=navIndex || requested.field!=field || requested.area!=box)return false;
            fireControl=false;
            return true;
        }
        bool SideHit(int side,float x,float y,float width,float height){
            if(!navOn && Over(x,y,width,height) && (clicked || focus<0)){navSide=side;navIndex=-1;}
            return MouseHit(x,y,width,height);
        }
        int DefaultControl(){
            for(int i=0;i<stops.Count;i++)if(stops[i].field==0)return i;
            return stops.Count>0?0:-1;
        }
        void ReadyControls(){
            fireControl=false;
            if(requestBody){navIndex=DefaultControl();requestBody=false;}
            if(navIndex>=stops.Count)navIndex=DefaultControl();
            if(focus>=0)for(int i=0;i<stops.Count;i++)if(stops[i].field==focus){navIndex=i;break;}
        }
        void FinishControls(){
            ReadyControls();
            if(!navOn && focus<0)return;
            Rect frame;
            if(navIndex<0){
                float y=navSide<6?212+74*navSide:navSide==6?714:775;
                frame=new Rect(12,y-30,262,60);
            }else frame=stops[navIndex].area;
            if(focus>=0 && navIndex>=0 && stops[navIndex].field>=0)
                frame=new Rect(frame.xMax-255,frame.y,254,frame.height);
            float x=frame.x+2,w=frame.width-4,cy=frame.center.y,h=frame.height-3;
            var tint=focus>=0?GameInk.sun:GameInk.C("F7D398");
            menuInk.Band(x,cy,w,h,GameInk.C("E3B459",focus>=0?.17f:.14f));
            menuInk.Art("barFrame",x,cy-h/2,w,h,tint,2.15f);
            menuInk.FadeLine(x+1,cy-h/2,w-2,tint,3.8f);
            menuInk.FadeLine(x+1,cy+h/2,w-2,tint,3.8f);
            if(focus<0){
                menuInk.Star(x,cy,17,GameInk.sun);
                menuInk.Star(x,cy,11,GameInk.pearl);
            }
            if(InkArt.Get("barFrame")==null){
                menuInk.Box(x,cy-h/2,2,h,tint);menuInk.Box(x+w-2,cy-h/2,2,h,tint);
            }
        }
        void KeyboardMode(){
            navOn=true;
            if(navScope!=Scope()){navIndex=-1;navSide=page;fireControl=false;}
        }
        void BrowsePage(int target,bool into){
            if(target<0 || target>=Pages.Length)return;
            if(target!=page){
                SwitchPage(target);
                if(target!=page)return; // Pending drafts blocked the switch.
                stylesPage=guestStyleTab=housePage=false;
                navIndex=-1;navSide=page;requestBody=into;
                return;
            }
            navSide=page;navIndex=into?DefaultControl():-1;
        }
        void MoveControl(int direction){
            bool vertical=Math.Abs(direction)==2;
            int sign=direction>0?1:-1;
            if(navIndex<0){
                if(vertical){
                    int next=(navSide+sign+8)%8;
                    if(next<6)BrowsePage(next,false);
                    else navSide=next;
                }else if(sign>0){
                    if(navSide<6)BrowsePage(navSide,true);
                    else{navSide=page;navIndex=DefaultControl();}
                }
                return;
            }
            if(navIndex>=stops.Count){navIndex=-1;navSide=page;return;}
            Vector2 from=stops[navIndex].area.center;
            int best=-1;
            float primary=float.MaxValue,secondary=float.MaxValue;
            for(int i=0;i<stops.Count;i++){
                if(i==navIndex)continue;
                Vector2 delta=stops[i].area.center-from;
                float advance=sign*(vertical?delta.y:delta.x);
                float side=Mathf.Abs(vertical?delta.x:delta.y);
                if(advance<12 || (!vertical && side>13))continue;
                // Travel one visible row at a time. In an uneven grid, favor the closest column.
                if(advance<primary-8 || (Mathf.Abs(advance-primary)<=8 && side<secondary)){
                    best=i;primary=advance;secondary=side;
                }
            }
            if(best>=0)navIndex=best;
            else if(direction==-1){navIndex=-1;navSide=page;}
        }
        void StartNumber(int index){
            if(index<0 || index>=rows.Count)return;
            beforeEdit=rows[index].text;
            focus=index;replace=true;clearFocus=false;Say("");
        }
        bool FinishNumber(bool cancel){
            if(focus<0 || focus>=rows.Count){focus=-1;return true;}
            Row row=rows[focus];
            if(cancel)row.text=beforeEdit;
            else if(row.Changed && !row.Read()){
                Say(row.name+"  请输入 "+Num(row.min)+" 至 "+Num(row.max)+(row.fractional?" 的数值。":" 的整数。"),true);
                replace=true;return false;
            }
            focus=-1;replace=false;
            Say(Dirty()?"输入已暂存，选择「应用修改」或按 Ctrl + Enter 生效。":"");
            return true;
        }
        void CycleStop(int direction){
            int n=stops.Count;
            if(n==0)return;
            bool editing=focus>=0;
            if(editing && !FinishNumber(false))return;
            if(editing){
                // Keep Tab's fast numeric entry workflow, without hitting a page action.
                for(int k=0;k<n;k++){
                    navIndex=(navIndex+n+direction)%n;
                    if(stops[navIndex].field>=0){StartNumber(stops[navIndex].field);return;}
                }
            }else if(navIndex<0)navIndex=direction<0?n-1:DefaultControl();
            else navIndex=(navIndex+n+direction)%n;
        }
        void ConfirmControl(){
            if(focus>=0){FinishNumber(false);return;}
            if(navIndex<0){
                if(navSide==7)Hide();
                else if(navSide==6)MenuToMap();
                else BrowsePage(navSide,true);
                return;
            }
            if(navIndex>=stops.Count || navScope!=Scope())return;
            var control=stops[navIndex];
            if(control.field>=0)StartNumber(control.field);
            else{requested=control;fireControl=true;}
        }
        void EditorBack(){
            KeyboardMode();editorArrows.Reset();
            if(focus>=0){FinishNumber(true);return;}
            if(page==5 && (housePage||stylesPage)){
                int previous=viewHistory.Count>0?viewHistory[viewHistory.Count-1].view:0;
                housePage=previous==2;stylesPage=previous==3 || previous==4;guestStyleTab=previous==4;
                Say("");return;
            }
            if(page==3 && effects){
                if(Dirty())Say("请先应用修改或还原输入，再返回基础参数。",true);
                else{effects=false;SelectPage(3);}
                return;
            }
            if(navIndex>=0 || navSide!=page){navIndex=-1;navSide=page;return;}
            if(Dirty()){Say("尚有未应用的输入。请选择「应用修改」或「还原输入」。",true);return;}
            Hide();
        }
        void Keys(){
            if(Time.frameCount==openingFrame || navScope!=Scope())return;
            bool ctrl=Input.GetKey(KeyCode.LeftControl)||Input.GetKey(KeyCode.RightControl);
            bool enter=Input.GetKeyDown(KeyCode.Return)||Input.GetKeyDown(KeyCode.KeypadEnter);
            bool confirm=Input.GetKeyDown(KeyCode.Z)||enter;
            if(Input.GetKeyDown(KeyCode.X)){EditorBack();return;}
            if(Input.GetKeyDown(KeyCode.Tab)){
                KeyboardMode();editorArrows.Reset();CycleStop(PageArrows.Shift()?-1:1);return;
            }
            if(ctrl && enter && page<4 && rows.Count>0){
                KeyboardMode();editorArrows.Reset();
                if(FinishNumber(false)){ApplyPage();clearFocus=true;}
                return;
            }
            if(confirm){KeyboardMode();editorArrows.Reset();ConfirmControl();return;}
            if(ctrl && focus>=0 && Input.GetKeyDown(KeyCode.A)){
                KeyboardMode();replace=true;editorArrows.Reset();return;
            }
            int move=ctrl?0:editorArrows.Read();
            if(focus>=0 && focus<rows.Count){
                if(Input.GetKeyDown(KeyCode.Delete)){
                    KeyboardMode();rows[focus].text="";replace=false;Say("");return;
                }
                if(move!=0){
                    KeyboardMode();rows[focus].Step(move==1 || move==-2?1:-1);replace=true;Say("");return;
                }
                string typed=Input.inputString;
                if(!String.IsNullOrEmpty(typed)){KeyboardMode();TypeNumber(typed);}
                return;
            }
            if(Input.GetKeyDown(KeyCode.Q) || Input.GetKeyDown(KeyCode.E)){
                KeyboardMode();editorArrows.Reset();
                BrowsePage((page+Pages.Length+(Input.GetKeyDown(KeyCode.Q)?-1:1))%Pages.Length,navIndex>=0);return;
            }
            if(move!=0){KeyboardMode();MoveControl(move);return;}
            if(navOn && navIndex>=0 && navIndex<stops.Count && stops[navIndex].field>=0){
                string typed=Input.inputString;
                if(!String.IsNullOrEmpty(typed) && typed[0]>='0' && typed[0]<='9'){
                    StartNumber(stops[navIndex].field);TypeNumber(typed);
                }
            }
        }
        void EditorFooter(string message){
            bool editing=focus>=0;
            bool fields=page<4 && rows.Count>0;
            bool onRow=navIndex>=0 && navIndex<stops.Count && stops[navIndex].field>=0;
            string confirm=editing?"确认输入":navIndex<0 && navSide<6?"进入":onRow?"编辑":"确认";
            menuInk.Star(361,824,14,warning?GameInk.ember:GameInk.gold);
            menuInk.T(message,388,824,1151,18.5f,warning?GameInk.ember:GameInk.gray);
            menuInk.Key(346,867,"方向键",editing?"增减":"移动",81,71);
            if(editing)menuInk.Key(523,867,"Tab","下一项",60,84);
            else menuInk.Key(523,867,"Q / E","切页",71,75);
            menuInk.Key(702,867,"Z / Enter",confirm,98,94);
            bool topLevel=navIndex<0 && navSide==page && !Dirty() && !(page==3 && effects) && !(page==5 && (housePage || stylesPage));
            menuInk.Key(930,867,"X",editing?"撤销本项":topLevel?"关闭":"返回",44,100);
            if(fields)menuInk.Key(1109,867,"Ctrl + Enter","应用修改",126,99);
            else menuInk.Key(1109,867,"Tab","下一项",58,104);
            menuInk.Key(1382,867,"Esc",editing?"取消":"关闭",63,85);
        }
    }
}