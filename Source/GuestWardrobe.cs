using System;
using System.IO;
using UnityEngine;
using UnityEngine.Rendering;
using UO=UnityEngine.Object;

namespace FiaTools {
    public sealed partial class Panel {
        // A preset is a view over the six personal choices. Selecting it must not erase
        // those choices, change guest visibility, or touch the original resident profile.
        const int GuestCount=ResidentCount-LocalCount;
        readonly int[] customLooks=new int[GuestCount];
        readonly Pose[][] guestLooks=new Pose[GuestCount][];
        bool guestStyleTab, classicGuests=true, classicSpeech=true;
        string GuestStyleFile {get{return Path.Combine(Config,"house-looks-v9.txt");}}

        void InitGuestLooks(){
            guestLooks[IrisGuest-LocalCount]=new[]{
                new Pose("初版 · 跪坐"),new Pose("抱头"),new Pose("俯身"),new Pose("苏醒"),
                new Pose("起身"),new Pose("站立"),new Pose("失衡"),
                new Pose("教堂 · 站立"),new Pose("教堂 · 闭眼"),new Pose("教堂 · 背身"),new Pose("教堂 · 回头"),
                new Pose("教堂 · 转身"),new Pose("教堂 · 后撤"),new Pose("教堂 · 突进"),new Pose("教堂 · 抬手"),
                new Pose("教堂 · 投掷"),new Pose("教堂 · 上挑"),new Pose("教堂 · 连击"),new Pose("教堂 · 收势"),
                new Pose("教堂 · 倒地")};
            guestLooks[LiaGuest-LocalCount]=new[]{
                new Pose("初版 · 站立"),new Pose("站姿 · 说话","Lia (1)","Speak"),
                new Pose("站姿 · 微笑","Lia"),new Pose("坐姿 · 用餐","Lia (4)","Idle"),
                new Pose("坐姿 · 说话","Lia (5)","Speak"),new Pose("站姿 · 闭眼","Lia"),
                new Pose("获救 · 休息","Lia_rest"),new Pose("获救 · 站立","Lia (2)","Idle"),
                new Pose("获救 · 说话","Lia (3)","Speak"),new Pose("H · 巢穴","Imp","SexLia")};
            // Only use display art and motion data. These arrays share prepared resources,
            // never the user's selections or a live GameObject from another location.
            var fish=GuestVariants("初版 · 水中",4,1,2,3,4,5,6,7,8);
            Array.Resize(ref fish,12);
            for(int j=0;j<3;j++)fish[j+9]=new Pose("回望 · 表情 "+(j+1),"FishPrincess");
            guestLooks[FishGuest-LocalCount]=fish;
            guestLooks[GoatGuest-LocalCount]=GuestVariants("初版 · 坐垫",5,1,2,3,4,5);
            guestLooks[MaidGuest-LocalCount]=new[]{
                new Pose("初版 · 守门"),looks[3][1],looks[3][2],looks[3][3],looks[3][4],looks[3][5],
                looks[3][6],looks[3][7],new Pose("战斗 · 招呼","armorMaid_Battle","Hello"),looks[3][9],
                new Pose("战斗 · 闪避","armorMaid_Battle","Dodge"),looks[3][10]};
            guestLooks[KnightGuest-LocalCount]=new[]{
                new Pose("初版 · 持剑"),new Pose("坐下休息","slaveKnight","Rest"),
                new Pose("持剑 · 说话","slaveKnight","Speak"),new Pose("行走","slaveKnight","Walk"),
                new Pose("挥剑","slaveKnight","Atk"),new Pose("连击","slaveKnight","Atk2"),
                new Pose("失衡","slaveKnight","Stun"),new Pose("跪姿","slaveKnight","StunForever"),
                new Pose("力竭","slaveKnight","Dead",true),new Pose("闪避","slaveKnight","Dodge"),
                new Pose("监牢 · 沉睡"),new Pose("监牢 · 苏醒"),new Pose("监牢 · 说话"),new Pose("监牢 · 微笑"),
                new Pose("H · 单人","slaveKnightH","H_Loop")};
            ReadGuestLooks();
        }
        Pose[] GuestVariants(string title,int source,params int[] indices){
            var group=new Pose[indices.Length+1];
            group[0]=new Pose(title);
            for(int n=0;n<indices.Length;n++)group[n+1]=looks[source][indices[n]];
            return group;
        }
        Pose[] AvailableLooks(int id){
            return id<LocalCount?looks[id]:guestLooks[id-LocalCount];
        }
        int GuestSelection(int id){return classicGuests?0:customLooks[id-LocalCount];}
        void ReadGuestLooks(){
            try{
                // Read v8 once without ever overwriting its six choices. All v8 ids remain stable.
                bool legacy=!File.Exists(GuestStyleFile);
                string source=legacy?Path.Combine(Config,"house-looks-v8.txt"):GuestStyleFile;
                if(!File.Exists(source))return;
                string[] fields=File.ReadAllText(source).Trim().Split(',');
                if(fields.Length!=GuestCount+2 || (fields[0]!="1" && fields[0]!="0") ||
                    (fields[1]!="1" && fields[1]!="0"))return;
                int[] choices=new int[GuestCount];
                int[] limits=legacy?new[]{7,5,9,5,10,9}:null;
                for(int i=0;i<GuestCount;i++){
                    int n;
                    if(!int.TryParse(fields[i+2],out n) || n<0 || n>=(legacy?limits[i]:guestLooks[i].Length))return;
                    choices[i]=n;
                }
                classicGuests=fields[0]=="1";
                classicSpeech=fields[1]=="1";
                Array.Copy(choices,customLooks,GuestCount);
            }catch(Exception ex){Debug.LogWarning("[FiaTrainer] Guest appearances "+ex.Message);}
        }
        void WriteGuestLooks(string msg){
            try{
                Directory.CreateDirectory(Config);
                string record=(classicGuests?"1":"0")+","+(classicSpeech?"1":"0");
                foreach(int n in customLooks)record+=","+n;
                File.WriteAllText(GuestStyleFile,record);
                Say(msg);
            }catch(Exception ex){Fail("来客外观仅本次生效",ex);}
        }
        void GuestPreset(bool initial){
            classicGuests=initial;
            WriteGuestLooks(initial?"已切回第 7 版的初版造型和对话动作，自选搭配已保留。":"已切换到自选搭配。");
            RefreshHouse();
        }
        void GuestCycle(int id,int change){
            if(id<LocalCount || id>=ResidentCount)return;
            int index=id-LocalCount, n=guestLooks[index].Length;
            if(classicGuests && change==0)return;
            int wanted=change==0?0:(GuestSelection(id)+change+n)%n;
            customLooks[index]=wanted;classicGuests=false;
            WriteGuestLooks(Names[id]+"  /  "+guestLooks[index][wanted].label+"。"+
                (id==LiaGuest && liaIsHere?"本人在场，等她离开后生效。":ResidentEnabled(id)?"自选搭配已保存。":"已保存，开启该来客后生效。"));
            RefreshHouse();
        }
        bool UseHouseSpeaker(int id){
            return id>=LocalCount && chatId==id && (classicGuests || classicSpeech);
        }
        void SetGuestAppearance(int id){
            int look=GuestSelection(id);
            if(id==IrisGuest){
                ShowBase(id,true);
                ChooseIrisLook(look);
                return;
            }
            ApplyAppearance(id,true,look);
        }
        // While talking, temporarily show the v7 model. Keep the other instance
        // parked at its previous frame instead of creating another actor on exit.
        void SyncGuestSpeaker(int id){
            if(!houseReady || !houseScene.IsValid() || figures[id]==null || !Present(id))return;
            if(id==IrisGuest){TickIrisLook();return;}
            if(models[id]==null)return;
            bool original=UseHouseSpeaker(id);
            if(original)SilenceExhibit(id,false);
            if(models[id].activeSelf==original)models[id].SetActive(!original);
            ShowBase(id,original);
        }
        void FitGuestLook(int id,GameObject copy,Pose pose,int choice){
            // These original sprites depend on relative Z for the face, hair and props.
            // A root SortingGroup would draw them at one depth, hiding the face.
            foreach(var group in copy.GetComponentsInChildren<SortingGroup>(true))group.enabled=false;
            if(id==MaidGuest && pose.node=="maidH")copy.transform.localScale*=.71f;
            if(id==GoatGuest && pose.node.StartsWith("GoatBeast"))copy.transform.localScale*=.24f;
            if(id==LiaGuest && pose.node=="Lia"){
                foreach(string name in new[]{"faceSmile","faceClose","faceTalk"}){
                    var t=copy.transform.Find("body/"+name);
                    if(t!=null)t.gameObject.SetActive(name==(choice==5?"faceClose":"faceSmile"));
                }
            }
            if(id==FishGuest){
                if(choice>=9){
                    copy.transform.Find("princess/Idle").gameObject.SetActive(false);
                    var turn=copy.transform.Find("princess/look");
                    turn.gameObject.SetActive(true);
                    for(int j=2;j<=4;j++)turn.Find("face"+j).gameObject.SetActive(j==choice-7);
                }
                var water=copy.transform.Find("princess/DirtWater_player");
                if(water!=null){
                    water.gameObject.SetActive(true);
                    var r=water.GetComponent<SpriteRenderer>();
                    if(r!=null){r.enabled=true;r.color=new Color(.30f,.287f,.255f,1f);}
                }
            }
        }
        // Sprite rectangles and pivots of Capital2 and Church in this game build.
        // Load an optional texture only when a matching portrait is selected.
        Texture2D irisExtraSheet,irisChurchSheet;
        readonly Sprite[] irisExtra=new Sprite[20];
        Sprite chosenIris;
        void ChooseIrisLook(int look){
            chosenIris=null;
            try{
                if(look==1)chosenIris=irisTalk;
                else if(look>=2){
                    if(irisExtra[look]==null)irisExtra[look]=MakeIrisSprite(look);
                    chosenIris=irisExtra[look];
                }
            }catch(Exception ex){Fail("该立绘不可用，已显示初版",ex);}
            TickIrisLook();
        }
        Sprite MakeIrisSprite(int look){
            if(look>=7 && irisChurchSheet==null)irisChurchSheet=ReadPortraitSheet(69,8180820,0,2796240,1024,2048,"FiaIrisChurch");
            if(look>=3 && look<7 && irisExtraSheet==null)
                irisExtraSheet=ReadPortraitSheet(15,13533128,2971040,2796240,1024,2048,"FiaIrisWardrobe");
            Rect rect;
            Vector2 pivot=new Vector2(.5f,0);
            switch(look){
                case 2:rect=new Rect(260,4,167,142);pivot.y=.1f;break;
                case 3:rect=new Rect(571,1662,120,243);pivot.y=.1f;break;
                case 4:rect=new Rect(404,243,122,300);pivot.x=.2f;break;
                case 5:rect=new Rect(404,1506,109,314);break;
                case 6:rect=new Rect(199,506,195,231);break;
                case 7:rect=new Rect(412,981,109,314);break;
                case 8:rect=new Rect(412,337,109,314);break;
                case 9:rect=new Rect(209,881,129,313);break;
                case 10:rect=new Rect(4,1085,142,321);pivot.x=.6f;break;
                case 11:rect=new Rect(412,659,109,314);break;
                case 12:rect=new Rect(536,1187,114,305);break;
                case 13:rect=new Rect(536,551,119,306);pivot.x=.55f;break;
                case 14:rect=new Rect(536,865,115,314);pivot.x=.54f;break;
                case 15:rect=new Rect(4,1414,143,314);pivot.x=.62f;break;
                case 16:rect=new Rect(4,823,183,254);break;
                case 17:rect=new Rect(209,1716,168,227);pivot.x=.2f;break;
                case 18:rect=new Rect(209,1202,164,245);pivot.x=.55f;break;
                case 19:rect=new Rect(703,184,197,170);break;
                default:throw new ArgumentOutOfRangeException("look");
            }
            var sprite=Sprite.Create(look==2?irisSheet:look>=7?irisChurchSheet:irisExtraSheet,rect,pivot,100f,0,SpriteMeshType.FullRect);
            sprite.name="IrisLook_"+look;return sprite;
        }
        void TickIrisLook(){
            if(irisBody==null || !irisBody.gameObject.activeInHierarchy)return;
            Sprite selected=chosenIris!=null && !UseHouseSpeaker(IrisGuest)?chosenIris:
                (chatId==IrisGuest && !shopping?irisTalk:irisIdle);
            if(irisBody.sprite!=selected)irisBody.sprite=selected;
        }
        void ReleaseIrisLooks(){
            for(int i=2;i<irisExtra.Length;i++)if(irisExtra[i]!=null)UO.Destroy(irisExtra[i]);
            if(irisExtraSheet!=null)UO.Destroy(irisExtraSheet);
            if(irisChurchSheet!=null)UO.Destroy(irisChurchSheet);
            chosenIris=null;
        }
        void DrawGuestStyles(){
            if(Tap(747,127,173,36,"来客开关   >",Shine,Light,15)){
                stylesPage=guestStyleTab=false;housePage=true;Say("");return;
            }
            if(Tap(24,176,142,34,"初版预设",classicGuests?On:Card,classicGuests?Aqua:Soft,15,classicGuests))GuestPreset(true);
            if(Tap(171,176,142,34,"自选搭配",classicGuests?Card:On,classicGuests?Soft:Aqua,15,!classicGuests))GuestPreset(false);
            Text(328,173,373,39,classicGuests?"第 7 版原貌，自选搭配已保留。":"H 造型随动作播放原游戏音效。",15,Soft);
            bool auto=classicGuests || classicSpeech;
            if(Tap(709,176,211,34,auto?"交谈用初版   开":"交谈用初版   关",auto?On:Card,auto?Aqua:Soft,15,true)){
                if(classicGuests)Say("初版预设固定使用原对话动作。点「自选搭配」后可以更改。");
                else{
                    classicSpeech=!classicSpeech;
                    WriteGuestLooks(classicSpeech?"交谈时切回初版，结束后恢复自选立绘。":"交谈时保持当前自选立绘。");
                }
            }
            for(int row=0;row<houseCards.Length;row++){
                int id=houseCards[row];
                var group=AvailableLooks(id);
                int index=GuestSelection(id);
                float y=221+row*49;
                Box(24,y,896,44,Card);
                Text(39,y,136,44,Names[id],17,Light,false,true);
                Text(176,y,66,44,Upstairs(id)?"二楼":"一楼",15,Soft);
                Text(242,y,167,44,GuestStatus(id),15,ResidentEnabled(id)?Aqua:Soft);
                if(Tap(427,y+5,40,34,"<",Shine,Aqua,18)){GuestCycle(id,-1);return;}
                Text(469,y,194,44,group[index].label,16,index==0?Soft:Light,true);
                if(Tap(665,y+5,40,34,">",Shine,Aqua,18)){GuestCycle(id,1);return;}
                Text(710,y,85,44,(index+1)+" / "+group.Length,15,Soft,true);
                if(Tap(803,y+5,104,34,"恢复初版",Shine,index==0?Soft:Light,14)){GuestCycle(id,0);return;}
            }
            Text(25,518,898,43,loadingArt?"正在载入来客资源，完成后会自动切换。":
                classicGuests?"从初版向左可直达最后一项。H 造型随动作播放原游戏音效，莉亚本人在场时保留原剧情。":
                (classicSpeech?"交谈时显示初版动作，结束后自动恢复。切回初版预设不会覆盖自选搭配。":
                "交谈时保留自选造型，仍使用原版对话框。切回初版预设不会覆盖自选搭配。"),15,loadingArt?Sand:Soft);
        }
    }
}
