using System;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using Pen=System.Windows.Media.Pen;
using Color=System.Windows.Media.Color;
class MapSymbols{
    static readonly CultureInfo zh=CultureInfo.GetCultureInfo("zh-CN");
    static DrawingContext draw;
    const string teal="#79F1D7",white="#E4F4F4",main="#EDF5F4",muted="#A2BBC2",dim="#7D969F",gold="#FFDE66",ink="#08131B",line="#283F49";
    static Color C(string s){return (Color)ColorConverter.ConvertFromString(s);}
    static SolidColorBrush B(string s){return new SolidColorBrush(C(s));}
    static Pen P(string s,double w){Pen p=new Pen(B(s),w);p.LineJoin=PenLineJoin.Round;p.StartLineCap=PenLineCap.Round;p.EndLineCap=PenLineCap.Round;return p;}
    static void box(double x,double y,double w,double h,string s,double r=0,string edge=null,double thick=1){
        draw.DrawRoundedRectangle(B(s),edge==null?null:P(edge,thick),new Rect(x,y,w,h),r,r);
    }
    static void ln(double x,double y,double xx,double yy,string c,double t=1){draw.DrawLine(P(c,t),new Point(x,y),new Point(xx,yy));}
    static void circle(double x,double y,double r,string f=null,string edge=null,double t=1){
        draw.DrawEllipse(f==null?null:B(f),edge==null?null:P(edge,t),new Point(x,y),r,r);
    }
    static void shape(string data,string f,string edge=null,double t=1) {
        draw.DrawGeometry(f==null?null:B(f),edge==null?null:P(edge,t),Geometry.Parse(data));
    }
    static void on(double x,double y,double s=1){draw.PushTransform(new TranslateTransform(x,y));draw.PushTransform(new ScaleTransform(s,s));}
    static void off(){draw.Pop();draw.Pop();}
    static void shine(double x,double y,double r,string color,double strength=1) {
        Color core=C(color),fade=core,mid=core;fade.A=0;mid.A=(byte)(core.A*.38);
        var b=new RadialGradientBrush();b.GradientStops.Add(new GradientStop(core,0));b.GradientStops.Add(new GradientStop(mid,.42));b.GradientStops.Add(new GradientStop(fade,1));b.Opacity=strength;
        draw.DrawEllipse(b,null,new Point(x,y),r,r);
    }
    static double txt(string msg,double x,double y,double sz,string col,bool bold=false,int align=0,string font="Microsoft YaHei UI") {
        Typeface face=new Typeface(new FontFamily(font),FontStyles.Normal,bold?FontWeights.Bold:FontWeights.Normal,FontStretches.Normal);
        var f=new FormattedText(msg,zh,FlowDirection.LeftToRight,face,sz,B(col),1.0);
        draw.DrawText(f,new Point(x-f.Width*.5*align,y-f.Height*.5-.6));return f.Width;
    }
    static void star(double x,double y,double scale,string c){
        on(x,y,scale);shape("M0,-10 Q1,-2 7,0 Q1,1 0,10 Q-1,2 -7,0 Q-1,-2 0,-10Z",c);off();
    }
    static void compass(double x,double y) {
        on(x,y);
        string k="#BED5DAD1";circle(0,0,34,null,"#5A9EC8C6");circle(0,0,26,null,"#6385B6B2",.8);
        for(int i=0;i<32;i++){
            draw.PushTransform(new RotateTransform(i*11.25));ln(0,31,0,i%4==0?37:34,"#7799BBB9",.85);draw.Pop();
        }
        for(int i=0;i<4;i++){
            draw.PushTransform(new RotateTransform(i*90));shape("M0,-36 L-4,0 0,-6 4,0Z",i==0?teal:k);
            shape("M0,-36 L0,-6 4,0Z","#547D80");
            shape("M16,-16 L1,-3 3,-1Z","#8AB5B8");draw.Pop();
        }
        circle(0,0,4,ink,k);circle(0,0,1.8,k);txt("N",0,-49,16,white,true,1,"Georgia");off();
    }
    static void player(double x,double y,double scale){
        on(x,y,scale);shine(0,0,34,"#49BDFF",.63);
        circle(0,0,20,"#8C061A2D","#739ADDFB",1.4);
        circle(0,0,16,"#DD134569","#C0A0E5FF",1.5);
        draw.PushTransform(new RotateTransform(28));shape("M0,-14 L10,10 0,5 -10,10Z","#C6EEFF","#FFFFFF",1.6);draw.Pop();off();
    }
    static void gate(double x,double y,double scale,int direction=0){
        on(x,y,scale);shine(0,0,26,"#2DFFBC",.51);
        circle(0,0,17,"#F0082929","#A2061017",3);circle(0,0,16.5,null,teal,1.8);
        shape("M-8,8 L-8,-2 A8,8 0 0 1 8,-2 L8,8 M-10,8 L-6,8 M6,8 L10,8",null,teal,2);
        if(direction==3) shape("M-5,0 L5,0 M2,-3 L5,0 2,3",null,"#DCEFE8",1.9);
        else if(direction==2)shape("M5,0 L-5,0 M-2,-3 L-5,0 -2,3",null,"#DCEFE8",1.9);
        else if(direction==1)shape("M0,-4 L0,7 M-3.5,3.5 L0,7 3.5,3.5",null,"#DCEFE8",2);
        else shape("M0,7 L0,-4 M-3.5,-.5 L0,-4 3.5,-.5",null,"#DCEFE8",2);
        off();
    }
    static void pearl(double x,double y,double s){
        on(x,y,s);shine(0,0,24,"#AEEDFF",.8);circle(0,0,10,"#C0122634","#DCF0FB",1.1);
        circle(0,0,5.1,"#EEFAFF");shine(0,0,12,"#C2E3FF",.65);star(0,0,1.23,"#FFFFFF");off();
    }
    static void prize(double x,double y,double s) {
        on(x,y,s);
        shine(0,0,34,"#ECA400",.73);shape("M0,-17 L17,0 0,17 -17,0Z","#CF281D04","#C408100F",3.2);
        shape("M0,-16 L16,0 0,16 -16,0Z",null,"#FFDC50",2);
        shine(0,0,20,"#FFBB00",1);circle(0,0,6,"#FFDD38");star(0,0,1.34,"#FFFFB3");circle(0,0,2.8,"#FFFFFF");off();
    }
    static void emblem(double x,double y) {
        on(x,y);shape("M-15,10 L-15,-10 -5,-14 5,-10 15,-14 15,7 5,11 -5,7Z",null,teal,2.1);
        ln(-5,-14,-5,7,teal,2.1);ln(5,-9,5,11,teal,2.1);off();
    }
    static void Coach(){
        // The wheels and the negative space under the hood remain distinct at legend size.
        const string frost="#F9F1FF", lilac="#D5B4FF", dark="#281C43";
        shine(0,0,34,"#AC75F0",.72);
        circle(0,0,20.5,"#F325193B","#B00A0C18",3);
        circle(0,0,20,null,"#D3ACFF",1.5);
        // Bowed canvas, open driver's bench, shaft and wooden bed.
        shape("M-13,1 L-13,-5 C-13,-10 -10,-13 -6,-13 L1,-13 C5,-13 8,-9 8,-4 L8,1Z",lilac,frost,.85);
        shape("M0,.4 L0,-5 C0,-12 6,-12 6,-5 L6,.4Z",dark);
        ln(-6,-11.8,-6,0,"#9370C5",1.2);
        shape("M-14,-1 L8,-1 9,-4 12,-4 12,1 16,1 M-12,0 L-10,4 10,4 11,1",null,frost,2.1);
        ln(-11,2,10,2,"#C59AF5",2);
        foreach(int x in new[]{-8,8}){
            circle(x,7.2,5,dark,"#281C43",2.2);
            circle(x,7.2,4.45,dark,frost,2.1);
            circle(x,7.2,1.35,lilac);
        }
    }
    static void FireIcon() {
        shine(0,0,32,"#FF9840",.65);
        circle(0,0,19,"#F52D1B13","#A30B1116",3.5);
        circle(0,0,18.7,null,"#FFB16A",1.6);
        shape("M-9,3 C-10,-2 -5,-6 -6,-10 Q-3,-8 -3,-5 C-1,-8 1,-12 -1,-15 Q7,-12 6,-4 L9,-7 Q14,5 4,8 Q-5,10 -9,3Z","#FF8A43", "#FFBA6A",1);
        shape("M-4,5 Q-5,2 -2,-2 L-1,1 Q2,-2 2,-6 Q9,4 2,7 Q-2,8 -4,5Z","#FFF2BB");
        ln(-9.2,12,8.6,9.5,"#FFD49D",2.3);ln(9.2,12,-8.6,9.5,"#FFD49D",2.3);
    }
    static void Journal(){
        shape("M-14,-14 Q-14,-18 -10,-18 L12,-18 Q15,-18 15,-15 L15,11 L-10,11 Q-14,11 -14,16 Z","#0F3034",teal,1.8);
        shape("M-9,11 Q-17,11 -13,17 L14,17 M-8,-17 L-8,11",null,teal,1.9);
        shape("M3,-18 L3,-7 7,-10 11,-7 11,-18Z","#ECCC80");
        ln(-2,3,8,3,teal,1.6);
    }
    static void Route(){
        shape("M0,16 L-13,2 0,-17 13,2Z",null,teal,2);
        shape("M0,-10 L6,4 0,0 -6,4 Z","#93F8E2");ln(0,4,0,14,teal,1.6);
    }
    static void Leaf(){
        shape("M-7,9 C-13,-1 -11,-9 14,-15 Q14,11 -7,9Z","#132F3C","#AED2FA",2);
        shape("M-13,15 L7,-7 M-4,5 L-4,-3 M0,1 L7,1",null,"#AED2FA",2);
    }
    static void BoxIcon(){
        shape("M-15,-2 L-15,-5 Q-15,-12 -8,-12 L8,-12 Q15,-12 15,-5 L15,-2Z M-15,-2 L-15,11 15,11 15,-2Z","#29241B","#FFDA7E",2);
        shape("M-9,-12 L-9,11 M9,-12 L9,11",null,gold,1.6);
        box(-3,-4,6,7,"#FFD971",1);circle(0,-1,1,"#39230E");
    }
    static void Tracker(){
        shine(0,0,30,"#FFD65B",.7);
        circle(0,0,14,"#BE1E1D13","#7A040F11",5);
        circle(0,0,13,null,"#FFE37D",2.7);
        for(int i=0;i<4;i++){
            draw.PushTransform(new RotateTransform(i*90));ln(0,18,0,24,"#F4090D10",5.4);ln(0,17,0,24,"#FFF0AC",2.7);draw.Pop();
        }
        star(0,0,.93,"#FFF5CC");
    }
    static void render(string folder,string name,int size,int detail,Action paint) {
        var visual=new DrawingVisual();
        using(draw=visual.RenderOpen()){
            draw.PushTransform(new ScaleTransform(detail,detail));
            on(size*.5,size*.5);paint();off();
            draw.Pop();
        }
        RenderTargetBitmap surface=new RenderTargetBitmap(size*detail,size*detail,96,96,PixelFormats.Pbgra32);
        surface.Render(visual);
        var file=new PngBitmapEncoder();
        file.Frames.Add(BitmapFrame.Create(surface));
        using(Stream stream=File.Open(Path.Combine(folder,name+".png"),FileMode.Create))file.Save(stream);
    }
    [STAThread]
    static void Main(string[] args) {
        string folder=args[0];
        render(folder,"coach",72,4,()=>Coach());
        render(folder,"coachtag",32,2,()=>box(-15.5,-15.5,31,31,"#F4201735",4,"#C4B58CE6"));
        render(folder,"camp",68,3,()=>FireIcon());
        render(folder,"firetag",32,2,()=>box(-15.5,-15.5,31,31,"#ED2C1B14",4,"#BFE5915A"));
        render(folder,"journal",44,3,()=>Journal());
        render(folder,"route",40,3,()=>Route());
        render(folder,"leaf",40,3,()=>Leaf());
        render(folder,"chest",40,3,()=>BoxIcon());
        render(folder,"target",64,3,()=>Tracker());
        render(folder,"check",34,3,delegate{circle(0,0,13,"#133A37",teal,1.5);shape("M-6,0 L-1,5 7,-5",null,teal,2.4);});
        render(folder,"dot",24,3,()=>circle(0,0,5.8,white));
        render(folder,"ring",34,3,()=>circle(0,0,12,null,white,1.8));
        render(folder,"row",36,2,()=>box(-17.5,-17.5,35,35,"#142A34",6,"#243E46"));
        render(folder,"chosen",36,2,()=>box(-17.5,-17.5,35,35,"#183B42",6,"#60C6B5",1.3));
        render(folder,"chip",36,2,()=>box(-17.5,-17.5,35,35,"#FFFFFF",5));
        render(folder,"glint",128,1,()=>shine(0,0,64,"#3EDBC9",.14));
        render(folder,"hero",72,3,()=>player(0,0,1));
        render(folder,"rare",72,3,()=>prize(0,0,1));
        render(folder,"spot",56,3,()=>pearl(0,0,1));
        for(int i=0;i<4;i++)render(folder,"gate"+i,56,3,()=>gate(0,0,1,i));
        render(folder,"compass",128,2,()=>compass(0,0));
        render(folder,"emblem",36,3,()=>emblem(0,0));
        render(folder,"star",22,3,()=>star(0,0,.82,"#83D4C6"));
        render(folder,"field",128,1,delegate{
            var bg=new LinearGradientBrush(C("#152731"),C("#0D1922"),90);
            draw.DrawRectangle(bg,null,new Rect(-64,-64,128,128));
        });
        render(folder,"fade",192,1,delegate{
            var bg=new LinearGradientBrush(C("#FC071218"),C("#00071218"),0);
            bg.GradientStops.Add(new GradientStop(C("#73071218"),.44));
            draw.DrawRectangle(bg,null,new Rect(-96,-96,192,192));
        });
        render(folder,"tag",32,2,()=>box(-15.5,-15.5,31,31,"#E30A1B20",4,"#97568988"));
        render(folder,"goldtag",32,2,()=>box(-15.5,-15.5,31,31,"#ED1C1B11",4,"#BAAC8835"));
        render(folder,"key",32,2,()=>box(-15.5,-15.5,31,31,"#172934",4,"#405662"));
        render(folder,"aqua",32,2,()=>box(-15.5,-15.5,31,31,"#123734",4,"#528D80"));
    }
}