using System;
using System.IO;
using System.Text;
using System.Diagnostics;
using System.Security.Cryptography;
using System.Windows.Forms;
using System.Drawing;
using System.Reflection;
using System.Collections.Generic;

[assembly:AssemblyTitle("菲娅助手 16 安装工具")]
[assembly:AssemblyProduct("FiaTrainer 16")]
[assembly:AssemblyVersion("16.0.0.0")]

namespace FiaSetup {
    public enum Mode { Clean, Installed, Incomplete, OtherCopy }
    public sealed class State {
        public Mode Mode;
        public string Message;
        public bool CanInstall,CanRestore;
    }

    // A release is pinned to one clean build. Files are checked before any
    // writes. The launcher never reads saves or edits Unity preferences.
    public sealed class Installer {
        const string Stock="FF828EF00FC4798306B33F38190A44274EE1B0DCF572A04FB6E9415C36E092CB";
        const string Patched="06E4DBF3EF77F0D6E22F67DD2C1659CCD719CA6639556D1A166D11B840A964AC";
        const string Helper="E6A5792A86D0209B80D06337479165BB6571CB8BF74AF698136E6FD3F1DFF493";
        const string Patch="81FF930FBC4F10F95F247FE59042F37D9E329591D053284A1CDE9A2160DEEB00";
        const int FinalSize=504832;
        readonly string root,exe,data,managed,game,addon,home,backup,original,delta,plugin;
        public Installer(string folder,string kit) {
            root=Path.GetFullPath(folder);
            exe=Path.Combine(root,"ADVENTURE.exe");
            data=Path.Combine(root,"ADVENTURE_Data");
            managed=Path.Combine(data,"Managed");
            game=Path.Combine(managed,"Assembly-CSharp.dll");
            addon=Path.Combine(managed,"FiaTrainer.dll");
            home=Path.Combine(root,"FiaTrainer16");
            backup=Path.Combine(home,"Backup");
            original=Path.Combine(backup,"Assembly-CSharp.dll.original");
            delta=Path.Combine(kit,"Package","Game.v16.delta");
            plugin=Path.Combine(kit,"Package","FiaTrainer.dll");
        }
        static void Require(bool condition,string message) {
            if(!condition)throw new InvalidOperationException(message);
        }
        static string Digest(byte[] bytes) {
            using(var sha=SHA256.Create())
                return BitConverter.ToString(sha.ComputeHash(bytes)).Replace("-","");
        }
        static string Hash(string path) {
            if(!File.Exists(path))return "";
            using(var data=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.Read))
            using(var sha=SHA256.Create())
                return BitConverter.ToString(sha.ComputeHash(data)).Replace("-","");
        }
        static void CheckPath(string path,bool directory) {
            FileAttributes attributes;
            try{attributes=File.GetAttributes(path);}
            catch(FileNotFoundException){return;}
            catch(DirectoryNotFoundException){return;}
            Require((attributes&FileAttributes.ReparsePoint)==0,
                "文件或子目录是链接，无法确认写入位置。请使用实际的游戏目录。");
            Require(((attributes&FileAttributes.Directory)!=0)==directory,
                "路径类型不符，请检查 "+Path.GetFileName(path)+"。");
        }
        void CheckGame() {
            Require(File.Exists(exe) && Directory.Exists(managed) && File.Exists(game),
                "请点「选择游戏」，选中完整 Windows 版游戏中的 ADVENTURE.exe。");
            CheckPath(data,true);CheckPath(managed,true);CheckPath(home,true);CheckPath(backup,true);
            CheckPath(game,false);CheckPath(addon,false);CheckPath(original,false);
        }
        void CheckStopped() {
            foreach(var proc in Process.GetProcessesByName("ADVENTURE")){
                using(proc){
                    string name;
                    try{if(proc.HasExited)continue;name=proc.MainModule.FileName;}
                    catch(InvalidOperationException){continue;}
                    catch(System.ComponentModel.Win32Exception){
                        throw new InvalidOperationException("无法确认游戏状态，请退出 ADVENTURE 后重试。");
                    }
                    Require(!String.Equals(name,exe,StringComparison.OrdinalIgnoreCase),"请先退出游戏，再点「重新检查」。");
                }
            }
        }
        string Compatibility() {
            // The portrait reader uses fixed offsets and lengths in these streams.
            int[] ids={15,48,69},sizes={13533128,392752,8180820};
            for(int i=0;i<ids.Length;i++){
                var f=new FileInfo(Path.Combine(data,"sharedassets"+ids[i]+".assets.resS"));
                if(!f.Exists || f.Length!=sizes[i])return "立绘资源 "+f.Name+" 缺失或大小不符，请检查游戏版本和文件完整性。";
            }
            if(Hash(plugin)!=Helper || Hash(delta)!=Patch)return "安装包缺件或校验未通过。请重新完整解压原始 ZIP。";
            return "";
        }
        public State Inspect() {
            CheckGame();
            string now=Hash(game),other=Hash(addon),saved=Hash(original);
            Require(now==Stock || now==Patched,"游戏脚本版本不符或已有其他补丁。请使用与第 16 版相符的原版游戏。");
            Require(other=="" || other==Helper,"已存在其他版本的 FiaTrainer.dll。请先用原安装工具恢复原版。");
            Require(saved==""||saved==Stock,"原版备份校验失败。请保留备份并检查游戏目录。");
            if(saved=="" && (now==Patched || other!="")){
                return new State{Mode=Mode.OtherCopy,Message=now==Patched&&other==Helper?
                    "已装有第 16 版，但此处没有原版备份。请用原安装工具恢复。" :
                    "检测到其他安装留下的文件，找不到本工具的原版备份。请用原安装工具恢复。"};
            }
            CheckStopped();
            if(now==Patched && other==Helper)
                return new State{Mode=Mode.Installed,CanRestore=true,Message="启动游戏即可使用。恢复原版会保留存档与个人设置。"};
            bool clean=now==Stock&&other=="";
            string error=Compatibility();
            return new State{Mode=clean?Mode.Clean:Mode.Incomplete,CanInstall=error=="",CanRestore=!clean,
                Message=error!=""?error:clean?"已确认游戏版本。安装前会自动备份原版脚本。":"检测到安装未完成。可继续安装或恢复原版。"};
        }

        // FIA13D1! contains signed little-endian run lengths. Positive runs
        // contain literal bytes; negative runs copy from a stock-file offset.
        static byte[] ApplyDelta(byte[] stock,byte[] patch) {
            Require(Digest(stock)==Stock && Digest(patch)==Patch,"补丁或游戏脚本校验失败。");
            byte[] result=new byte[FinalSize];
            using(var stream=new MemoryStream(patch,false))
            using(var r=new BinaryReader(stream)){
                Require(Encoding.ASCII.GetString(r.ReadBytes(8))=="FIA13D1!","补丁格式异常。");
                int pos=0;
                while(stream.Position<stream.Length){
                    int run=r.ReadInt32();
                    Require(run!=0 && run<=FinalSize-pos && run>=pos-FinalSize,"补丁数据长度异常。");
                    if(run<0){
                        int from=r.ReadInt32();run=-run;
                        Require(from>=0 && from<=stock.Length-run,"补丁偏移量异常。");
                        Buffer.BlockCopy(stock,from,result,pos,run);
                    }else{
                        Require(r.Read(result,pos,run)==run,"补丁数据不完整。");
                    }
                    pos+=run;
                }
                Require(pos==result.Length && Digest(result)==Patched,"生成的游戏脚本校验失败。");
            }
            return result;
        }
        static void Writable(string path) {
            if(File.Exists(path))using(var f=new FileStream(path,FileMode.Open,FileAccess.ReadWrite,FileShare.None)){}
        }
        static void PutFile(string path,string before,byte[] value,string after) {
            Require(Digest(value)==after,"待写入的数据校验失败。");
            string temp=Path.Combine(Path.GetDirectoryName(path),Guid.NewGuid().ToString("N")+".tmp");
            bool created=false;
            try{
                using(var file=new FileStream(temp,FileMode.CreateNew,FileAccess.Write,FileShare.None)){
                    created=true;
                    file.Write(value,0,value.Length);
                    file.Flush(true);
                }
                Require(Hash(temp)==after,"写入校验失败，请检查磁盘空间。");
                CheckPath(path,false);
                Require(Hash(path)==before,"文件在操作中发生变化，已停止。");
                if(before=="")File.Move(temp,path);else File.Replace(temp,path,null);
                created=false;
                Require(Hash(path)==after,"文件写入后校验失败，请点击「重新检查」。");
            }finally{if(created&&File.Exists(temp))File.Delete(temp);}
        }
        void RemoveHelper() {
            CheckPath(addon,false);
            Require(Hash(game)==Stock && Hash(addon)==Helper,"文件状态变化，已停止移除助手。");
            File.Delete(addon);
        }
        public void Install() {
            var state=Inspect();
            if(state.Mode==Mode.Installed)return;
            Require(state.CanInstall,state.Message);
            var stock=File.ReadAllBytes(File.Exists(original)?original:game);
            var module=File.ReadAllBytes(plugin);
            Require(Digest(module)==Helper,"助手文件校验失败。");
            var gameBytes=ApplyDelta(stock,File.ReadAllBytes(delta));
            Writable(game);Writable(addon);
            if(!File.Exists(original)){
                Require(Hash(game)==Stock && Hash(addon)=="","游戏文件已变化，请重新检查。");
                Directory.CreateDirectory(backup);
                CheckGame();
                PutFile(original,"",stock,Stock);
            }
            Require(Hash(original)==Stock,"未能验证原版备份，请检查安装目录。");
            CheckStopped();
            bool add=Hash(addon)=="";
            try{
                if(add)PutFile(addon,"",module,Helper);
                Require(Hash(addon)==Helper,"助手文件在操作中发生变化。");
                if(Hash(game)!=Patched)PutFile(game,Stock,gameBytes,Patched);
                Require(Hash(game)==Patched&&Hash(addon)==Helper,"安装未完成，请重新检查。");
            }catch{
                // If the game script is still original, remove only our own newly
                // installed helper. A matching backup makes an interruption repairable.
                if(add && Hash(game)==Stock && Hash(addon)==Helper)RemoveHelper();
                throw;
            }
        }
        public void Restore() {
            var state=Inspect();
            if(state.Mode==Mode.Clean)return;
            Require(state.CanRestore,state.Message);
            var stock=File.ReadAllBytes(original);
            Require(Digest(stock)==Stock,"原版备份校验失败。");
            Writable(game);Writable(addon);
            CheckStopped();
            if(Hash(game)!=Stock)PutFile(game,Patched,stock,Stock);
            if(File.Exists(addon))RemoveHelper();
            Require(Hash(game)==Stock && !File.Exists(addon),"恢复未完成，请重新检查。");
        }
    }

    public sealed class Window:Form {
        readonly string kit;
        string folder;
        readonly Color dark=Color.FromArgb(28,54,53), muted=Color.FromArgb(71,91,90);
        readonly Color green=Color.FromArgb(17,97,79);
        readonly TextBox pathText=new TextBox();
        readonly Label status,detail;
        readonly Panel box;
        readonly Button install,restore,browse,again;
        string success;
        Label Caption(Control parent,string value,int x,int y,int width,int height,int size,Color color,bool bold) {
            var item=new Label{AutoSize=false,Text=value,ForeColor=color,BackColor=Color.Transparent,
                Font=new Font("Microsoft YaHei UI",size,bold?FontStyle.Bold:FontStyle.Regular,GraphicsUnit.Pixel),
                TextAlign=ContentAlignment.MiddleLeft,UseMnemonic=false};
            item.SetBounds(x,y,width,height);
            parent.Controls.Add(item);
            return item;
        }
        Button ActionButton(string caption,int x,int y,int w,int h,bool primary,EventHandler act) {
            var b=new Button{Text=caption,ForeColor=primary?Color.White:dark,BackColor=primary?green:Color.White,
                FlatStyle=FlatStyle.Flat,Cursor=Cursors.Hand,UseVisualStyleBackColor=false,
                Font=new Font("Microsoft YaHei UI",14,FontStyle.Regular,GraphicsUnit.Pixel)};
            b.FlatAppearance.BorderColor=Color.FromArgb(198,210,205);
            b.FlatAppearance.BorderSize=primary?0:1;
            b.SetBounds(x,y,w,h);b.Click+=act;
            Controls.Add(b);return b;
        }
        public static string Locate(string baseDir) {
            DirectoryInfo here=new DirectoryInfo(baseDir);
            for(int i=0;i<3 && here!=null;i++,here=here.Parent){
                if(File.Exists(Path.Combine(here.FullName,"ADVENTURE.exe")))return here.FullName;
            }
            return "";
        }
        public Window(string baseDir):this(baseDir,Locate(baseDir)){}
        public Window(string baseDir,string initialFolder){
            kit=baseDir;folder=initialFolder;
            Text="菲娅助手 16  ·  安装与恢复";
            StartPosition=FormStartPosition.CenterScreen;FormBorderStyle=FormBorderStyle.FixedDialog;
            MaximizeBox=false;AutoScaleDimensions=new SizeF(96,96);AutoScaleMode=AutoScaleMode.Dpi;
            Font=new Font("Microsoft YaHei UI",14,FontStyle.Regular,GraphicsUnit.Pixel);
            ClientSize=new Size(634,410);
            BackColor=Color.FromArgb(248,249,247);
            var appIcon=Icon.ExtractAssociatedIcon(Assembly.GetExecutingAssembly().Location);
            if(appIcon!=null)Icon=appIcon;
            var title=new Panel{BackColor=dark};
            title.SetBounds(0,0,634,87);Controls.Add(title);
            title.Paint+=delegate(object sender,PaintEventArgs e){
                var g=e.Graphics;
                g.SmoothingMode=System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                using(var pen=new Pen(Color.FromArgb(229,202,146),1.6f))
                using(var ink=new SolidBrush(Color.FromArgb(244,217,160))){
                    g.DrawEllipse(pen,28,22,42,42);
                    g.FillPolygon(ink,new Point[]{new Point(49,15),new Point(54,37),new Point(68,43),
                        new Point(54,49),new Point(49,71),new Point(44,49),new Point(30,43),new Point(44,37)});
                }
            };
            Caption(title,"菲娅助手",86,11,196,39,25,Color.White,true);
            Caption(title,"第 16 版   /   Windows",87,47,300,24,13,Color.FromArgb(210,227,218),false);
            Caption(title,"F6  手记     F7  地图     F8  助手     F  召唤",306,26,318,36,14,Color.FromArgb(244,220,167),false);
            Caption(this,"游戏程序",25,101,164,28,15,dark,true);
            var border=new Panel{BackColor=Color.FromArgb(201,211,207)};
            border.SetBounds(28,133,455,60);
            var field=new Panel{BackColor=Color.White};
            field.SetBounds(1,1,453,58);border.Controls.Add(field);
            Controls.Add(border);
            pathText.BorderStyle=BorderStyle.None;pathText.ReadOnly=true;
            pathText.BackColor=Color.White;pathText.ForeColor=dark;
            pathText.Multiline=true;pathText.WordWrap=true;
            pathText.SetBounds(10,8,432,42);pathText.AccessibleName="游戏程序路径";field.Controls.Add(pathText);
            browse=ActionButton("选择游戏…",495,133,111,60,false,Choose);
            box=new Panel();box.SetBounds(28,211,578,94);Controls.Add(box);
            status=Caption(box,"",14,9,546,27,16,dark,true);
            detail=Caption(box,"",14,35,546,51,14,dark,false);
            Caption(this,"安装工具只处理游戏程序。恢复原版会保留已写入存档的数值。",25,307,589,39,13,muted,false);
            again=ActionButton("重新检查",28,349,110,39,false,delegate{RefreshState(null);});
            restore=ActionButton("恢复原版",309,349,136,39,false,delegate{Run(false);});
            install=ActionButton("安装第 16 版",457,349,149,39,true,delegate{Run(true);});
            RefreshState(null);
        }
        void Choose(object sender,EventArgs e){
            using(var ask=new OpenFileDialog()){
                ask.Filter="游戏主程序 (ADVENTURE.exe)|ADVENTURE.exe";
                ask.FileName="ADVENTURE.exe";
                ask.Title="请选择《菲娅的冒险》的 ADVENTURE.exe";
                ask.CheckFileExists=true;ask.RestoreDirectory=true;
                if(Directory.Exists(folder))ask.InitialDirectory=folder;
                if(ask.ShowDialog(this)!=DialogResult.OK)return;
                folder=Path.GetDirectoryName(ask.FileName);
                RefreshState(null);
            }
        }
        void PaintState(string heading,string message,bool caution){
            box.BackColor=caution?Color.FromArgb(255,241,216):Color.FromArgb(226,241,234);
            status.ForeColor=caution?Color.FromArgb(141,73,16):green;
            status.Text=heading;detail.Text=message;
        }
        public void RefreshState(string failure){
            install.Enabled=restore.Enabled=false;
            pathText.Text=folder==""?"未选择游戏":Path.Combine(folder,"ADVENTURE.exe");
            pathText.Top=pathText.GetLineFromCharIndex(pathText.TextLength)>0?8:18;
            pathText.Select(0,0);pathText.ScrollToCaret();
            if(folder==""){
                PaintState("请选择游戏程序","点「选择游戏」，找到已安装游戏中的 ADVENTURE.exe。",true);
            }else{
                try{
                    var r=new Installer(folder,kit).Inspect();
                    install.Enabled=r.CanInstall;restore.Enabled=r.CanRestore;
                    string label=r.Mode==Mode.Installed?"已安装第 16 版":r.Mode==Mode.Clean?
                        (r.CanInstall?"可以安装":"请检查文件"):r.Mode==Mode.OtherCopy?"检测到已有安装":"可恢复原版";
                    PaintState(success??label,success!=null && r.Mode==Mode.Clean && r.CanInstall?"可以正常启动游戏。如需再启用助手，点击「安装第 16 版」。":r.Message,!r.CanInstall&&r.Mode!=Mode.Installed || r.Mode==Mode.Incomplete);
                }catch(Exception ex){PaintState("暂时无法操作",ex.Message,true);}
            }
            if(failure!=null)PaintState("操作未完成",failure,true);
            install.BackColor=install.Enabled?green:Color.FromArgb(225,230,227);
            restore.BackColor=restore.Enabled?Color.White:Color.FromArgb(239,241,239);
            success=null;
        }
        void Run(bool adding){
            string error=null;
            UseWaitCursor=true;install.Enabled=restore.Enabled=browse.Enabled=again.Enabled=false;
            try{
                var target=new Installer(folder,kit);
                if(adding)target.Install();else target.Restore();
                success=adding?"第 16 版安装完成":"已恢复原版游戏程序";
            }catch(Exception ex){
                error=ex.Message;
                if(ex is UnauthorizedAccessException)error="游戏目录无法写入。请检查文件权限和只读属性。";
                else if(ex is IOException)error="文件被占用或无法写入。请退出游戏，检查目录和剩余空间后重试。";
            }finally{
                UseWaitCursor=false;browse.Enabled=again.Enabled=true;RefreshState(error);
            }
        }
    }
    public static class Program {
        [STAThread]
        public static void Main(){
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.Run(new Window(AppDomain.CurrentDomain.BaseDirectory));
        }
    }
}
