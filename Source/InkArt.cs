using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.SceneManagement;
using TMPro;
using UO=UnityEngine.Object;

namespace FiaTools {
    // Borrow only the inactive game's UI sprites. Never activate or reparent an original control.
    internal static class InkArt {
        static readonly Dictionary<string,Sprite> stock=new Dictionary<string,Sprite>();
        static readonly Dictionary<char,bool> support=new Dictionary<char,bool>();
        static readonly HashSet<string> wanted=new HashSet<string>{
            "TitleBg","barFrame","outline","outline2","line","Star","arrow2","map_rough","mapTarget",
            "feather","Heart","Vit","Soul","SoulStone","SoulStone_God","soulOfTheGod","EggOfGod","SwichMagic","AvatarFrame"
        };
        static int scene=-1;
        static Sprite shade,position,city;
        static Font brush;
        internal static TMP_FontAsset face;
        internal static Font Brush {get{return brush;}}
        internal static void Prepare(Font fallback){
            int current=SceneManager.GetActiveScene().handle;
            if(scene==current && brush!=null)return;
            scene=current;
            stock.Clear();support.Clear();face=null;
            foreach(var f in Resources.FindObjectsOfTypeAll<TMP_FontAsset>())
                if(f!=null && f.name=="BaskervvilleSC-Regular SDF"){face=f;break;}
            if(brush==null){
                try{brush=Font.CreateDynamicFontFromOSFont(new string[]{"KaiTi","STKaiti","SimSun","Microsoft YaHei UI","Microsoft YaHei"},24);}
                catch(Exception){brush=null;}
            }
            if(brush==null)brush=fallback;
            foreach(var img in Resources.FindObjectsOfTypeAll<Image>()){
                if(!img || !img.sprite || !img.gameObject.scene.IsValid())continue;
                var sp=img.sprite;string name=sp.name;
                if(wanted.Contains(name)||name.StartsWith("Ruin_",StringComparison.Ordinal)){
                    if(!stock.ContainsKey(name)||img.gameObject.scene.handle==current)stock[name]=sp;
                }
            }
            var atlas=Get("map_rough");
            if(city!=null && (atlas==null || city.texture!=atlas.texture)){UO.Destroy(city);city=null;}
            if(atlas!=null && city==null){
                var b=atlas.rect;
                Rect uv=new Rect(b.x+b.width*.46f,b.y+b.height*.578f,b.width*.44f,b.height*.417f);
                city=Sprite.Create(atlas.texture,uv,Vector2.one*.5f,100,0,SpriteMeshType.FullRect);
                city.name="Town skyline";
            }
            if(shade==null)shade=Gradient();
            if(position==null)position=Cross();
        }
        internal static Sprite Get(string name){
            if(name=="playerX")return position;
            if(name=="wash")return shade;
            if(name=="skyline")return city;
            Sprite s;return stock.TryGetValue(name,out s)?s:null;
        }
        internal static bool Has(char c){
            if(face==null)return false;
            bool ok;
            if(support.TryGetValue(c,out ok))return ok;
            ok=face.HasCharacter(c);
            if(!ok && face.fallbackFontAssetTable!=null)
                foreach(var f in face.fallbackFontAssetTable)if(f!=null && f.HasCharacter(c)){ok=true;break;}
            support[c]=ok;return ok;
        }
        static Sprite Make(Texture2D tex,string name){
            tex.name=name;tex.wrapMode=TextureWrapMode.Clamp;tex.filterMode=FilterMode.Bilinear;tex.Apply(false,true);
            var s=Sprite.Create(tex,new Rect(0,0,tex.width,tex.height),Vector2.one*.5f,100,0,SpriteMeshType.FullRect);
            s.name=name;return s;
        }
        static Sprite Gradient(){
            var tex=new Texture2D(128,1,TextureFormat.RGBA32,false);
            for(int x=0;x<128;x++)tex.SetPixel(x,0,new Color(1,1,1,Mathf.SmoothStep(0,1,x/127f)));
            return Make(tex,"Soft edge");
        }
        // Two uneven brush strokes with tapered ends, a dark undercoat and a fine lit edge.
        static Sprite Cross(){
            const int w=128;
            var tex=new Texture2D(w,w,TextureFormat.RGBA32,false);
            var pixels=new Color32[w*w];
            for(int y=0;y<w;y++)for(int x=0;x<w;x++){
                float u=x-64,v=y-64;
                float a=(u*.70f-v*.714f),b=(u*.714f+v*.70f);
                float t=Mathf.Clamp01((a+56)/111f),s=Mathf.Clamp01((b+49)/110f);
                float m=b-(2.6f*Mathf.Sin(.068f*a)-.026f*a+1);
                float n=a-(-1.8f*Mathf.Sin(.084f*b)+.044f*b-1);
                float grain=Mathf.Sin(x*3.23f+y*.65f)+Mathf.Sin(y*1.05f+x*1.2f);
                float r1=2.2f+7.7f*Mathf.Pow(1-t,.75f)+1.1f*Mathf.Sin(t*10f);
                float r2=3f+6.0f*s+1.6f*Mathf.Sin(s*8f);
                float first=Mathf.Max(Mathf.Abs(m)-r1,Mathf.Max(-54-a-.36f*m,a-52-.58f*m));
                float second=Mathf.Max(Mathf.Abs(n)-r2,Mathf.Max(-49-b+.75f*n,b-56-.4f*n));
                float d=Mathf.Min(first,second)+.61f*grain;
                var ink=Color.Lerp(new Color32(149,23,21,255),new Color32(250,69,48,255),Mathf.Clamp01(.66f-.016f*u+.018f*v-.04f*d+.051f*grain));
                var rim=Color.Lerp(ink,new Color32(255,191,135,255),Mathf.Clamp01((d+2.6f)*.55f));
                var result=Color.Lerp(rim,new Color32(30,10,9,255),Mathf.Clamp01((d-.6f)*.64f));
                result.a=Mathf.Clamp01((6.8f-d)*.36f);
                pixels[y*w+x]=result;
            }
            tex.SetPixels32(pixels);
            return Make(tex,"Vermilion X");
        }
        internal static void Release(){
            foreach(var s in new[]{shade,position})if(s!=null){UO.Destroy(s.texture);UO.Destroy(s);}
            if(city!=null)UO.Destroy(city);
            stock.Clear();support.Clear();scene=-1;face=null;brush=null;city=shade=position=null;
        }
    }
}
