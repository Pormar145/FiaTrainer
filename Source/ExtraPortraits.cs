using System;
using System.IO;
using UnityEngine;
using UO=UnityEngine.Object;

namespace FiaTools {
    public sealed partial class Panel {
        // Raw BC7 texture streams from the installed game. Reading them never starts
        // a second gameplay map or any of its events, camera, lighting or actors.
        static Texture2D ReadPortraitSheet(int area,int fileSize,int start,int bytes,int w,int h,string label){
            if(!SystemInfo.SupportsTextureFormat(TextureFormat.BC7))throw new InvalidOperationException("BC7 unavailable");
            var path=Path.Combine(Application.dataPath,"sharedassets"+area+".assets.resS");
            byte[] buffer;
            using(var br=new BinaryReader(new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.ReadWrite))){
                if(br.BaseStream.Length!=fileSize)throw new InvalidDataException("Unexpected portrait stream "+area);
                br.BaseStream.Position=start;
                buffer=br.ReadBytes(bytes);
                if(buffer.Length!=bytes)throw new EndOfStreamException();
            }
            var sheet=new Texture2D(w,h,TextureFormat.BC7,true,false);
            try{
                sheet.name=label;
                sheet.wrapMode=TextureWrapMode.Clamp;
                sheet.filterMode=FilterMode.Bilinear;
                sheet.LoadRawTextureData(buffer);sheet.Apply(false,true);
                return sheet;
            }catch{ UO.Destroy(sheet);throw; }
        }

        Texture2D knightCellSheet;
        readonly Sprite[] cellSprites=new Sprite[4];
        Sprite CellSprite(int n){
            if(cellSprites[n]!=null)return cellSprites[n];
            if(knightCellSheet==null)
                knightCellSheet=ReadPortraitSheet(48,392752,43200,349552,512,512,"FiaKnightCell");
            Rect[] frames={new Rect(4,4,153,251),new Rect(165,5,153,250),
                new Rect(4,263,78,114),new Rect(4,385,78,114)};
            var anchor=new Vector2(.5f,n<2?0:.5f);
            var sp=Sprite.Create(knightCellSheet,frames[n],anchor,100f,0,SpriteMeshType.FullRect);
            sp.name="FiaKnightCell_"+n;cellSprites[n]=sp;return sp;
        }
        void BuildKnightCell(Pose pose,int n){
            if(n<0||n>3)throw new ArgumentOutOfRangeException("n");
            GameObject art=new GameObject("KnightCell_"+n);
            art.SetActive(false);
            art.transform.SetParent(vault.transform,false);
            try{
                var r=art.AddComponent<SpriteRenderer>();
                r.sharedMaterial=houseMaterial;r.sprite=CellSprite(n==0?0:1);
                if(n>=2){
                    var face=new GameObject("face");
                    face.transform.SetParent(art.transform,false);
                    face.transform.localPosition=new Vector3(.044f,1.88f,n==2?-.01f:-.02f);
                    var fr=face.AddComponent<SpriteRenderer>();
                    fr.sharedMaterial=houseMaterial;fr.sprite=CellSprite(n);
                }
                pose.template=art;
            }catch{UO.Destroy(art);throw;}
        }
        void ReleaseCellArt(){
            foreach(var s in cellSprites)if(s!=null)UO.Destroy(s);
            if(knightCellSheet!=null)UO.Destroy(knightCellSheet);
        }
        static Transform ArchiveSource(Transform modelsRoot,Pose pose){
            if(pose.motion!="SexLia")return modelsRoot.Find(pose.node);
            // Two identically named entries have different subjects. Resolve by
            // both the gallery's assigned motion and the named sprite branch.
            foreach(Transform candidate in modelsRoot){
                if(candidate.name!=pose.node||candidate.Find("LiaH")==null)continue;
                var setting=candidate.GetComponent<PlayAnime>();
                if(setting!=null && setting.playWhat==pose.motion)return candidate;
            }
            return null;
        }
        // Copy only artwork used by a particular pose. Never duplicate the
        // gameplay character, alternative subjects or other actors in a scene.
        GameObject PortraitParts(Transform src,string name,params string[] parts){
            var shell=new GameObject(name);
            shell.SetActive(false);
            shell.transform.SetParent(vault.transform,false);
            shell.transform.localScale=src.localScale;
            try{
                foreach(string key in parts){
                    var child=src.Find(key);
                    if(child==null)throw new InvalidDataException("Missing part "+key);
                    Part(child,shell.transform);
                }
                return shell;
            }catch{UO.Destroy(shell);throw;}
        }
    }
}
