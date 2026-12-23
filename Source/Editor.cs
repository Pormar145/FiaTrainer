using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using UnityEngine;
using P = PlayerController;

namespace FiaTools {
    public sealed partial class Panel {
        static readonly CultureInfo CI = CultureInfo.InvariantCulture;
        sealed class Row {
            public string name, original, text;
            public float min, max, step, value;
            public bool fractional;
            public Func<float> get;
            public Action<float> set;
            public bool Changed { get { return text!=original; } }
            public bool Parse(out float v) {
                return float.TryParse(text.Trim().Replace(',','.'),NumberStyles.AllowDecimalPoint | NumberStyles.AllowLeadingSign,CI,out v)
                    && !float.IsNaN(v) && !float.IsInfinity(v) && (fractional || Mathf.Round(v)==v);
            }
            public bool Read() {
                if(!Changed) { value=get(); return true; }
                return Parse(out value) && value>=min && value<=max;
            }
            public void Step(int dir) {
                float old;
                if(!Parse(out old)) old=get();
                text=Num(Mathf.Clamp(old+dir*step,min,max));
            }
        }
        readonly List<Row> rows=new List<Row>();
        bool clearFocus;
        bool effects;
        int weaponNumber;
        weaponData ActiveWeapon {
            get {
                int i=WeaponManager.currentWeaponIndex;
                return (weapons!=null && i>=0 && i<weapons.weapons.Count) ? weapons.weapons[i] : null;
            }
        }
        static string Num(float v) { return v.ToString("0.###",CI); }
        void Field(string name,float lo,float hi,float step,bool fractional,Func<float> read,Action<float> write) {
            string initial=Num(read());
            rows.Add(new Row { name=name,min=lo,max=hi,step=step,fractional=fractional,get=read,set=write,original=initial,text=initial });
        }
        void SelectPage(int target) {
            clearFocus=true;
            page=target;
            if(page!=3) effects=false;
            rows.Clear();
            Say("");
            if(!Ready()) return;
            weaponNumber=WeaponManager.currentWeaponIndex;
            if(page==3 && ActiveWeapon==null) return;
            switch (page) {
                case 0:
                    Field("生命上限", 1f, 999f, 10f, false, ()=>P.maxhp, v=>P.maxhp = (int)v);
                    Field("体力上限", 1f, 999f, 10f, false, ()=>P.maxvit, v=>P.maxvit = (int)v);
                    Field("灵魂上限", 1f, 999f, 5f, false, ()=>P.Maxsoul, v=>P.Maxsoul = (int)v);
                    Field("生命等级", 1f, 999f, 1f, false, ()=>P.HpLevel, v=>P.HpLevel = (int)v);
                    Field("体力等级", 1f, 999f, 1f, false, ()=>P.VitLevel, v=>P.VitLevel = (int)v);
                    Field("灵魂等级", 1f, 999f, 1f, false, ()=>P.SoulLevel, v=>P.SoulLevel = (int)v);
                    Field("金钱", 0f, 9999999f, 1000f, false, ()=>P.money, v=>P.money = (int)v);
                    Field("灵魂石", 0f, 9999f, 10f, false, ()=>P.soulStone, v=>P.soulStone = (int)v);
                    Field("神之灵魂石", 0f, 9999f, 10f, false, ()=>P.godSoulStone, v=>P.godSoulStone = (int)v);
                    Field("额外符文槽", 0f, 4f, 1f, false, ()=>P.SpellSlotNum, v=>P.SpellSlotNum = (int)v);
                    Field("累计捐款", 0f, 9999999f, 100f, false, ()=>P.DonateMoney, v=>P.DonateMoney = (int)v);
                    Field("强化次数", 0f, 9999f, 1f, false, ()=>P.UpgradeTimes, v=>P.UpgradeTimes = (int)v);
                    break;
                case 1:
                    Field("礼拜堂侧门钥匙", 0f, 1f, 1f, false, ()=>P.Chapel2FKey, v=>P.Chapel2FKey = (int)v);
                    Field("骷髅徽章", 0f, 1f, 1f, false, ()=>P.SkullBadge, v=>P.SkullBadge = (int)v);
                    Field("下城区钥匙", 0f, 1f, 1f, false, ()=>P.DownTownKey, v=>P.DownTownKey = (int)v);
                    Field("盗贼钥匙", 0f, 1f, 1f, false, ()=>P.ThiefKey, v=>P.ThiefKey = (int)v);
                    Field("旅店钥匙", 0f, 1f, 1f, false, ()=>P.HotelKey, v=>P.HotelKey = (int)v);
                    Field("古神之魂", 0f, 4f, 1f, false, ()=>P.SoulOfOldGod, v=>P.SoulOfOldGod = (int)v);
                    Field("神之卵", 0f, 1f, 1f, false, ()=>P.EggOfGod, v=>P.EggOfGod = (int)v);
                    Field("蓝色缎带", 0f, 2f, 1f, false, ()=>P.Ribbon, v=>P.Ribbon = (int)v);
                    Field("圣血", 0f, 2f, 1f, false, ()=>P.HolyBlood, v=>P.HolyBlood = (int)v);
                    Field("圣发", 0f, 2f, 1f, false, ()=>P.HolyHair, v=>P.HolyHair = (int)v);
                    Field("圣剑", 0f, 3f, 1f, false, ()=>P.HolySword, v=>P.HolySword = (int)v);
                    Field("海洋神之子", 0f, 1f, 1f, false, ()=>P.OceanKid, v=>P.OceanKid = (int)v);
                    Field("天空神之子", 0f, 1f, 1f, false, ()=>P.SkyKid, v=>P.SkyKid = (int)v);
                    Field("深渊神之子", 0f, 1f, 1f, false, ()=>P.AbyssKid, v=>P.AbyssKid = (int)v);
                    break;
                case 2:
                    Field("当前生命", 1f, 1998f, 10f, true, ()=>P.hp, v=>P.hp = v);
                    Field("当前体力", 0f, 999f, 10f, true, ()=>P.vit, v=>P.vit = v);
                    Field("当前灵魂", 0f, 999f, 10f, true, ()=>P.soul, v=>P.soul = v);
                    Field("当前韧性", 0f, 1009f, 5f, true, ()=>P.stun, v=>P.stun = v);
                    Field("韧性上限", 1f, 999f, 5f, true, ()=>P.Maxstun, v=>P.Maxstun = v);
                    Field("韧性恢复", 0f, 99f, 1f, true, ()=>P.recoverStun, v=>P.recoverStun = v);
                    Field("额外生命", 0f, 999f, 5f, true, ()=>P.maxhpTemp, v=>P.maxhpTemp = v);
                    Field("步行速度", 0.1f, 40f, 1f, true, ()=>player.walkSpeed, v=>player.walkSpeed = v);
                    Field("跑步速度", 0.1f, 60f, 1f, true, ()=>player.runSpeed, v=>player.runSpeed = v);
                    Field("冲刺速度", 0.1f, 100f, 5f, true, ()=>player.dashSpeed, v=>player.dashSpeed = v);
                    Field("攻击间隔（秒）", 0.05f, 5f, 0.05f, true, ()=>player.atkspeed, v=>player.atkspeed = v);
                    Field("治疗间隔（秒）", 0.3f, 5f, 0.05f, true, ()=>P.healspeed, v=>P.healspeed = v);
                    Field("削韧伤害", 0f, 9999f, 5f, true, ()=>P.stundamage, v=>P.stundamage = v);
                    Field("额外体力恢复", 0f, 100f, 1f, true, ()=>P.extraVit, v=>P.extraVit = v);
                    break;
                case 3:
                    if(effects) {
                        Field("雷电",0,5,1,false,()=>P.bulletThunder,v=>P.bulletThunder=ActiveWeapon.thunder=(int)v);
                        Field("护盾",0,3,1,false,()=>P.bulletShield,v=>P.bulletShield=ActiveWeapon.shield=(int)v);
                        Field("燃烧",0,4,1,false,()=>P.bulletFire,v=>P.bulletFire=ActiveWeapon.fire=(int)v);
                        Field("爆炸",0,2,1,false,()=>P.bulletExpode,v=>P.bulletExpode=ActiveWeapon.expode=(int)v);
                        Field("黑暗",0,6,1,false,()=>P.Dark,v=>P.Dark=ActiveWeapon.dark=(int)v);
                        Field("深渊共鸣",0,2,1,false,()=>P.Deep,v=>P.Deep=ActiveWeapon.deep=(int)v);
                        Field("环绕共鸣",0,2,1,false,()=>P.Surround,v=>P.Surround=ActiveWeapon.surround=(int)v);
                        Field("时间共鸣",0,2,1,false,()=>P.TimeGod,v=>P.TimeGod=ActiveWeapon.timeGod=(int)v);
                        Field("收割共鸣",0,2,1,false,()=>P.Harvest,v=>P.Harvest=ActiveWeapon.harvest=(int)v);
                        Field("太阳共鸣",0,2,1,false,()=>P.Sun,v=>P.Sun=ActiveWeapon.sun=(int)v);
                        Field("斩击共鸣",0,2,1,false,()=>P.Slash,v=>P.Slash=ActiveWeapon.slash=(int)v);
                        break;
                    }
                    Field("基础伤害", 0f, 99999f, 10f, true, ()=>P.damage, v=>P.damage = ActiveWeapon.damage = v);
                    Field("弹体数量", 1f, 36f, 1f, false, ()=>P.bulletCount, v=>P.bulletCount = ActiveWeapon.bulletCount = (int)v);
                    Field("弹体大小", 0.1f, 10f, 0.1f, true, ()=>P.bulletSize, v=>P.bulletSize = ActiveWeapon.size = v);
                    Field("飞行速度", 0f, 150f, 5f, true, ()=>P.slashspeed, v=>P.slashspeed = ActiveWeapon.slashspeed = v);
                    Field("散射角度", 0f, 360f, 5f, true, ()=>P.maxSpreadAngle, v=>P.maxSpreadAngle = ActiveWeapon.maxSpreadAngle = v);
                    Field("攻击前摇（秒）", 0.05f, 5f, 0.05f, true, ()=>P.atkpreparespeed, v=>P.atkpreparespeed = ActiveWeapon.prepareSpeed = v);
                    Field("体力消耗", 0f, 999f, 1f, true, ()=>P.atkCostVit, v=>P.atkCostVit = ActiveWeapon.costVit = v);
                    Field("灵魂消耗", 0f, 999f, 1f, true, ()=>P.CostSoul, v=>P.CostSoul = ActiveWeapon.costSoul = v);
                    Field("额外灵魂", 0f, 999f, 1f, true, ()=>P.ExtraSoul, v=>P.ExtraSoul = ActiveWeapon.extraSoul = v);
                    Field("最短持续（秒）", 0.2f, 10f, 0.1f, true, ()=>P.bulletdurationMin, v=>P.bulletdurationMin = ActiveWeapon.bulletdurationMin = v);
                    Field("最长持续（秒）", 0.2f, 10f, 0.1f, true, ()=>P.bulletdurationMax, v=>P.bulletdurationMax = ActiveWeapon.bulletdurationMax = v);
                    Field("追踪等级", 0f, 2f, 1f, false, ()=>P.bulletAim, v=>P.bulletAim = ActiveWeapon.aim = (int)v);
                    break;
            }
        }
        bool Dirty() { foreach(Row r in rows) if(r.Changed) return true; return false; }
        void SwitchPage(int i) {
            if (i==page) return;
            if(Dirty()) { Say("本页有未应用的修改。请先应用，或点「还原输入」放弃。",true); return; }
            SelectPage(i);
        }
        void RefreshBars() {
            P.hp=Mathf.Min(P.hp,CapHp);
            P.soul=Mathf.Min(P.soul,P.Maxsoul);
            P.vit=Mathf.Min(P.vit,P.maxvit);
            P.ischangehp=P.ischangevit=P.ischangesoul=true;
            if(ui!=null && ui.moneyText!=null) ui.moneyText.text=P.money.ToString();
        }
        void Refill() {
            if(!Ready()) return;
            P.hp=CapHp; P.vit=P.maxvit; P.soul=P.Maxsoul; P.stun=P.Maxstun;
            P.fireTimes=0;
            RefreshBars();
            if(page==2) SelectPage(2);
            Say("生命、体力、灵魂和韧性已补满。");
        }
        void ApplyPage() {
            if (!Ready() || rows.Count==0 || page>3) { Say("请先进入可操作的游戏场景。",true); return; }
            if (!Dirty()) { Say("本页数值没有变化。"); return; }
            foreach(Row r in rows) if(!r.Read()) {
                Say(r.name+"  请输入 "+Num(r.min)+" 至 "+Num(r.max)+(r.fractional?" 的数值。":" 的整数。"),true);
                return;
            }
            if(page==3 && (ActiveWeapon==null || weaponNumber!=WeaponManager.currentWeaponIndex)) {
                Say("当前武器已变化，请点「还原输入」重新读取。",true); return;
            }
            if(page==3 && !effects && rows[9].value>rows[10].value) { Say("最短持续时间不能大于最长持续时间。",true); return; }
            if(page==2) {
                if(rows[0].Changed && rows[0].value>P.maxhp+rows[6].value ||
                   rows[1].Changed && rows[1].value>P.maxvit || rows[2].Changed && rows[2].value>P.Maxsoul ||
                   rows[3].Changed && rows[3].value>rows[4].value+10) {
                    Say("当前值超出上限，请先调整上限或降低当前值。",true); return;
                }
            }
            if(page!=2 && !BackupSlot(page==3?"weaponData":"StatsData")) return;
            try {
                int edited=0;
                foreach(Row r in rows) if(r.Changed) { r.set(r.value); edited++; }
                if(page==0 || page==1) {
                    if(page==0 && rows[9].Changed) RefreshSlots();
                    StatsManager.save=true;
                }
                if(page==3) {
                    weapons.SaveWeaponDataToCSV(Path.Combine(SaveDir,"weaponData"));
                    RuinInfomation.resonanceRefresh=true;
                }
                if(page!=3) RefreshBars();
                SelectPage(page);
                Say("已应用 "+edited+" 项修改。"+(page==2?"临时数值会随游戏状态变化。":"修改前的备份已保留。"));
            } catch(Exception ex) { Fail("应用未完成",ex); }
        }
        void RefreshSlots() {
            foreach(EquipSlot s in Resources.FindObjectsOfTypeAll<EquipSlot>()) {
                if(s!=null && s.gameObject.scene.IsValid()) s.gameObject.SetActive(s.SpellSlotNum<=P.SpellSlotNum);
            }
        }
        int[] RuneLevels() {
            if (runes==null || runes.ruins.Count==0) return null;
            int[] a=runes.ruins[0].PickUp;
            return a!=null && a.Length==28 ? a : null;
        }
        // Only advance tiers. Removing a rune could invalidate an existing loadout.
        void GrantRune(int idx,int tier) {
            int[] a=RuneLevels();
            if (a==null || tier<1 || tier>2 || idx>=a.Length || idx< -1 || !Ready()) return;
            bool any=false;
            for(int i=0;i<28;i++) if((idx==-1 || i==idx) && a[i]<tier) any=true;
            if(!any) { Say("已达到所选等级。"); return; }
            if (!BackupSlot("RuinData")) return;
            try {
                for(int i=0;i<28;i++) if((idx==-1 || i==idx) && a[i]<tier) a[i]=tier;
                runes.ModifyRuinData(0,a[0]);
                ButtonFocusSwitch.PickUpRuin=28;
                Say("符文已更新。重新装配后按新等级计算效果。");
            } catch(Exception ex) { Fail("符文写入未完成",ex); }
        }
    }
}
