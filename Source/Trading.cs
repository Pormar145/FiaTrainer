using System;
using System.IO;
using UnityEngine;
using P=PlayerController;
namespace FiaTools {
    public sealed partial class Panel {
        // Costs < 0 are payments to the player. Only Nina offers her old shop's merchandise.
        static readonly string[] stock={"灵魂石","神之灵魂石","灵魂石","神之灵魂石","符文 · 爆炸","符文 · 眼睛","符文 · 简化","生命提升","骷髅徽章"};
        static readonly int[] prices={100,300,-50,-150,800,500,300,200,500};
        static readonly int[] runeIds={25,27,26};
        int ShopSize(){return chatId==1?9:4;}
        int HealthGain() {return P.HpLevel<3?15:(P.HpLevel<7?10:5);}
        string ItemCount(int i){
            if(i<4)return (i%2==0?P.soulStone:P.godSoulStone).ToString();
            if(i<7) {
                int[] a=RuneLevels();
                if(a==null)return "未载入";
                int v=a[runeIds[i-4]];
                return v==0?"未持有":(v==1?"已持有":"已强化");
            }
            if(i==7)return "等级 "+Num(P.HpLevel);
            return P.SkullBadge>0?"已持有":"任务物品";
        }
        string Denied(int i){
            if(i==8)return "剧情商品保留原售罄记录。";
            if(i==7 && (P.HpLevel>=999 || P.maxhp+HealthGain()>999 || P.HpLevelUp))return "生命提升已达上限或正在结算。";
            if(i>=4 && i<=6) {
                int[] a=RuneLevels();
                if(a==null)return "符文数据未加载。";
                if(a[runeIds[i-4]]!=0)return "已有这枚符文，不能重复购买。";
            }
            if(i==0 && P.soulStone>=9999 || i==1 && P.godSoulStone>=9999) return "材料已达上限。";
            if(i==2 && P.soulStone<=0 || i==3 && P.godSoulStone<=0)return "没有可出售的材料。";
            if(P.money<prices[i])return "金钱不足。";
            if(prices[i]<0 && P.money-prices[i]>9999999)return "出售后金钱将超过上限。";
            return null;
        }
        void Purchase(int i){
            if(!shopping || chatId<0 || !open || !Ready() || !Present(chatId) || i<0 || i>=ShopSize())return;
            cursor=i;
            string why=Denied(i);
            if(why!=null){ Say(why,true); return; }
            bool rune=i>=4 && i<=6;
            if(!BackupSlot("StatsData") || (rune && !BackupSlot("RuinData")))return;
            if(rune){
                int ri=runeIds[i-4];
                try {
                    runes.ModifyRuinData(ri,1);
                    string[] copy=File.ReadAllLines(Path.Combine(SaveDir,"RuinData"));
                    if(copy.Length<2 || copy[1].Split(',')[ri]!="1")throw new IOException("Rune not saved");
                    ButtonFocusSwitch.PickUpRuin=28;
                } catch(Exception ex) {
                    RuneLevels()[ri]=0; Fail("符文写入失败，未扣款",ex); return;
                }
            }
            // No original event flags, quest callbacks, acquisition counters, covenant or ending data.
            if(i==0)P.soulStone++;
            if(i==1)P.godSoulStone++;
            if(i==2)P.soulStone--;
            if(i==3)P.godSoulStone--;
            if(i==7){
                P.maxhp+=HealthGain();
                P.HpLevel+=1;
                P.ischangehp=true;
            }
            P.money-=prices[i];
            StatsManager.save=true;
            if(ui!=null && ui.moneyText!=null) ui.moneyText.text=P.money.ToString();
            Say((prices[i]<0?"已出售 ":"已购买 ")+stock[i]+"    金钱 "+(prices[i]<0?"+":"")+(-prices[i]));
        }
        void DrawShop(){
            bool nina=chatId==1;
            int count=ShopSize();
            float topY=nina?13:100;
            float bottom=topY+205+count*42;
            Box(17,topY,910,bottom-topY,Base);Box(17,topY,910,3,Aqua);
            Text(43,topY+12,402,46,nina?"妮娜的商店":Names[chatId]+"   /   据点补给",24,Light,false,true);
            Text(490,topY+13,417,44,"金钱   "+Num(P.money),19,Sand,true,true);
            Text(44,topY+56,858,29,nina?"补给可重复买卖，原店符文只补缺。徽章保留售罄状态，交易不会触发离店事件。":"六位据点居民均可代购与回收材料。特殊商品仅在妮娜的商店供应。",15,Soft);
            float y=topY+87;
            Text(62,y,180,30,"商品",14,Soft);Text(298,y,134,30,"持有",14,Soft);
            Text(466,y,150,30,"数量或效果",14,Soft);Text(639,y,120,30,"单价",14,Soft);
            for(int i=0;i<count;i++){
                float sy=y+31+42*i;
                bool sell=prices[i]<0;
                string state=Denied(i);
                bool allowed=state==null;
                Box(42,sy,860,38,cursor==i?Shine:Card);
                if(cursor==i)Box(42,sy,4,38,Aqua);
                Text(62,sy,221,38,stock[i],17,Light);
                Text(298,sy,152,38,ItemCount(i),16,Soft);
                Text(466,sy,160,38,i<4?(sell?"卖出 1":"买入 1"):(i<7?"学会符文":(i==7?"上限 +"+HealthGain():"原店售罄")),15,Soft);
                Text(639,sy,106,38,(sell?"+":"-")+Math.Abs(prices[i]),17,sell?Aqua:Sand);
                string action=i==8?"售罄":(i>=4 && i<=6 && ItemCount(i).StartsWith("已")?"已有":(sell?"出售":"购买"));
                if(Tap(750,sy+3,143,32,action,allowed?(sell?On:Aqua):Divider,allowed?(sell?Aqua:Night):Soft,16,true)) {Purchase(i);return;}
            }
            string msg=status.Length>0?status:"上下选择，A 确认。交易立即保存，X 返回交谈。";
            Text(44,bottom-70,562,58,msg,15,warning?Sand:Soft);
            if(Tap(612,bottom-60,138,40,"返回交谈  X",Shine,Light,15)){StoreView(false);return;}
            if(Tap(761,bottom-60,139,40,"离开  Esc",Shine,Light,15))Hide();
        }
    }
}