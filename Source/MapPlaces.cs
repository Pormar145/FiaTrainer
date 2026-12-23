using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace FiaTools {
    internal sealed partial class AreaMap {
        // Bounds for this release, in world units. Measured from occupied cells, blocking
        // geometry, doors and room sprites. The camera limits often include distant empty space.
        sealed class Place {
            public readonly string caption;
            public readonly Rect extent;
            public Place(string caption,float left,float bottom,float right,float top){
                this.caption=caption;
                extent=Rect.MinMaxRect(left,bottom,right,top);
            }
        }
        static readonly Dictionary<string,Place> places=new Dictionary<string,Place>(StringComparer.Ordinal){
            {"Tutorial",new Place("初始区域",-130,-115,-13,48)},
            {"Room",new Place("牺牲礼拜堂",-73,-2,7,45)},
            {"First",new Place("遗忘之森",-36,-62,82,29)},
            {"Bridge",new Place("林间桥",-3,-112,103,-43)},
            {"Town",new Place("梅赛德斯",82,-119,206,36)},
            {"Town_Room",new Place("梅赛德斯宅邸",116,-73,202,42)},
            {"Town_Room2F",new Place("宅邸二楼",122,-83,174,46)},
            {"GreatBridge",new Place("城外大桥",-25,-44,91,20)},
            {"Sewer",new Place("王城下水道",23,-145,115,-23)},
            {"Sewer2",new Place("王城下水道 Ⅱ",106,-144,269,-26)},
            {"Sewer3",new Place("王城下水道 Ⅲ",12,-191,208,-41)},
            {"CapitalRoom",new Place("王城入口",243,-38,304,-10)},
            {"Capital",new Place("王城",261,-47,505,57)},
            {"CapitalBedroom",new Place("王城卧室",-18,-14,18,13)},
            {"Capital2",new Place("王城内区",482,1,604,127)},
            {"SlugBelly",new Place("腹腔",-25,-11,22,15)},
            {"DownTown",new Place("下城入口",142,-203,186,-132)},
            {"DownTown2",new Place("下城",104,-254,182,-176)},
            {"DownTown3",new Place("下城深处",-27,-316,122,-226)},
            {"DownTownCamp",new Place("下城住宅区",154,-248,269,-190)},
            {"MimicMob",new Place("拟态怪",-15,-14,16,11)},
            {"DepthsForest",new Place("底层树林",-281,-362,-10,-165)},
            {"DepthsForest2",new Place("底层树林支路",-85,-238,-55,-190)},
            {"DepthsMaze1",new Place("底层迷宫",-28,-124,256,128)},
            {"DepthsCamp",new Place("深渊教团",211,-78,300,0)},
            {"DepthsForest3",new Place("底层树林西部",-417,-266,-267,-189)},
            {"WatchTowerDepths",new Place("下层瞭望塔",-317,-216,-287,-182)},
            {"WatchTowerCapital",new Place("王城瞭望塔",-315,91,-285,119)},
            {"UpTown",new Place("王城上层",-316,64,-165,134)},
            {"CapitalPassage",new Place("王城通道",-202,36,-80,94)},
            {"UpTown2",new Place("王城上层内区",-216,79,-76,219)},
            {"FishingHamlet",new Place("渔村",-484,-287,-391,-191)},
            {"FishingHamlet2",new Place("渔村通道",-564,-259,-456,-170)},
            {"FishingHamlet3",new Place("渔村内区",-481,-230,-363,-132)},
            {"FishmanHut",new Place("渔人小屋",-19,-12,17,15)},
            {"FishingINN",new Place("渔村旅店",-466,-146,-350,-28)},
            {"FishingINN2",new Place("旅店二层",-449,-140,-348,-42)},
            {"FishingINN3",new Place("旅店三层",-443,-128,-372,-48)},
            {"Beach",new Place("宁静海岸",-39,-46,115,54)},
            {"BeachStation",new Place("海岸车站",77,-23,149,27)},
            {"SeaCave",new Place("献祭洞窟",37,42,101,135)},
            {"OceanNest",new Place("海洋巢穴",-16,-9,15,10)},
            {"Pantheon",new Place("万神殿",512,104,578,173)},
            {"Prison",new Place("地下监狱入口",-143,-415,9,-338)},
            {"Prison2",new Place("地下监狱",-92,-448,-3,-324)},
            {"Prison3",new Place("地下监狱西区",-156,-464,-71,-394)},
            {"PrisonExecuted",new Place("处刑室",-17,-12,18,11)},
            {"Prison4",new Place("地下监狱 Ⅳ",-209,-466,-108,-373)},
            {"Prison5",new Place("地下监狱 Ⅴ",-128,-463,-16,-401)},
            {"MimicPrison",new Place("监狱密室",-16,-15,14,11)},
            {"Prison6",new Place("地下监狱 Ⅵ",-48,-419,0,-348)},
            {"Prison7",new Place("地下监狱深处",-55,-360,71,-278)},
            {"SecretTrail",new Place("秘林小径",-171,-327,-25,-236)},
            {"SecretTrail2",new Place("秘林小径支路",-39,-326,8,-279)},
            {"SecretTrail3",new Place("秘林小径北段",-201,-250,-107,-179)},
            {"ImpCave",new Place("小恶魔巢穴",-198,-222,-101,-158)},
            {"ImpCave2",new Place("巢穴支路",-120,-227,-58,-152)},
            {"ImpCave3",new Place("巢穴深处",-200,-182,-114,-139)},
            {"ImpCaveH",new Place("小恶魔巢穴",-64,-22,22,22)},
            {"Chapel2F",new Place("礼拜堂二楼",-81,23,-39,46)},
            {"ForestInside",new Place("遗忘之森深处",-98,-130,-2,-36)},
            {"ForestInside2",new Place("森林深处支路",-23,-103,16,-67)},
            {"ForestInside3",new Place("森林深处西段",-213,-143,-67,-10)},
            {"ElfVillage",new Place("精灵村入口",-219,-38,-149,39)},
            {"WormNest",new Place("虫巢",-309,-176,-145,-76)},
            {"WormNest2",new Place("虫巢深处",-370,-157,-291,-113)},
            {"ElfVillage2",new Place("精灵村",-232,17,-147,121)},
            {"ElfRoom",new Place("精灵住处",-201,48,-169,67)},
            {"Church",new Place("大教堂",-206,188,-146,275)},
            {"Church2",new Place("大教堂东侧",-158,210,-88,246)},
            {"Church3",new Place("大教堂上层",-263,222,-88,352)},
            {"Church4",new Place("大教堂西侧",-284,209,-195,293)},
            {"ChurchH",new Place("大教堂",-20,-14,22,13)},
            {"Church5",new Place("大教堂内区",-207,259,-110,347)},
            {"ChurchSecret",new Place("教堂密室",-191,177,-160,224)},
            {"Confessional",new Place("告解室",-15,-9,16,9)},
            {"ChurchBackyard",new Place("大教堂后院",-263,282,-217,305)},
            {"SkyLand",new Place("天之境",-47,-23,47,116)},
            {"SkyLand2",new Place("女神的闺房",-46,75,46,219)},
            {"DemonRuin",new Place("恶魔遗迹入口",33,-360,76,-301)},
            {"DemonRuin2",new Place("恶魔遗迹",29,-487,196,-338)},
            {"DemonRuin3",new Place("恶魔遗迹下层",58,-528,150,-464)},
            {"DemonRuin4",new Place("恶魔遗迹深处",-6,-532,69,-487)},
            {"Abyss",new Place("深渊",-76,-29,60,34)},
            {"BreedingFarm",new Place("繁殖场",117,-461,247,-388)},
            {"AbyssH",new Place("深渊",-23,-13,23,13)},
            {"BreedingFarm2",new Place("繁殖场 Ⅱ",155,-447,278,-419)},
            {"BreedingFarmH",new Place("繁殖场",186,-458,241,-435)},
            {"BreedingFarm3",new Place("繁殖场深处",268,-446,354,-415)},
            {"PantheonInside",new Place("万神殿内殿",520,155,573,227)},
            {"PantheonH",new Place("万神殿",520,198,573,226)},
            {"PantheonTop",new Place("万神殿塔顶",520,172,590,247)},
            {"Gallery",new Place("回想室",-23,-18,23,18)},
        };
        static string Caption(string scene){
            Place p;
            return !string.IsNullOrEmpty(scene) && places.TryGetValue(scene,out p)?p.caption:"相邻区域";
        }
        static bool Available(Scene scene){
            return scene.IsValid() && scene.isLoaded && places.ContainsKey(scene.name) && scene.name!="Gallery";
        }
        // Disambiguate different rooms which share one area name or a placeholder translation.
        static string Passage(string from,string to, Vector2 a,Vector2 b){
            if(to=="Bridge" && from=="First")return "过桥往梅赛德斯";
            if(to=="Bridge" && from=="Town")return "过桥往遗忘之森";
            if(to=="Town_Room" && (from=="Town" || from=="Town_Room2F") && b.y<20)return "村内房间";
            if(to=="Town_Room2F" && b.y<0)return "村屋二楼";
            if(to==from){
                if(from=="Room")return b.x<a.x?"礼拜堂西厅":"礼拜堂东厅";
                if(from=="Town")return "宅邸大门";
                if(from=="Prison7")return b.x<a.x?"监狱西厅":"监狱东厅";
                return "区内通道";
            }
            return Caption(to);
        }
    }
}