using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using UnityEngine.TextCore;
using TMPro;
using Light2D = UnityEngine.Experimental.Rendering.Universal.Light2D;
using UO = UnityEngine.Object;

namespace FiaTools {
    public sealed partial class Panel {
        // Only detached copies are ever activated. Never run a source map's Start,
        // DawnLight, Event, dialogue, save, camera, or sound manager in the active map.
        static readonly string[] summonMaps={"PantheonTop","ImpCave3","Capital","Abyss"};
        static readonly string[] summonPaths={"BossEvent/armorMaid_Battle","TrapRoom/vector","slaveKnight_battle"};
        static readonly string[] prayerNames={"铠甲女仆","维克托","奴隶骑士"};
        static readonly string[] prayerArrows={"↑","←","→"};
        readonly GameObject[] summonTemplates=new GameObject[3];
        GameObject summonVault,prayerMenu;
        ParticleSystem dawnFire,castBurst;
        Light2D dawnGlow;
        readonly Image[] prayerEdges=new Image[3];
        TMP_FontAsset nameFace,glyphFace;
        string summonSource;
        Scene acquiredScene;
        bool cachingSummons;
        int prayerLight=-2;

        void BeginSummons(){
            summonVault=new GameObject("Prayer sources");
            summonVault.SetActive(false);
            summonVault.transform.SetParent(transform,false);
            SceneManager.sceneLoaded+=SummonScene;
            StartCoroutine(PrepareSummons());
        }
        bool IsSummonSource(Component who){
            return summonSource!=null && who!=null && who.gameObject.scene.name==summonSource &&
                who.gameObject.scene!=SceneManager.GetActiveScene();
        }
        IEnumerator PrepareSummons(){
            if(cachingSummons)yield break;
            cachingSummons=true;
            yield return null;
            yield return null;
            for(int source=0;source<summonMaps.Length;source++){
                if(source==0?prayerMenu!=null:summonTemplates[source-1]!=null)continue;
                while(loadingArt)yield return null;
                summonSource=summonMaps[source];
                acquiredScene=default(Scene);
                AsyncOperation load=null;
                try{
                    load=SceneManager.LoadSceneAsync(summonSource,LoadSceneMode.Additive);
                }catch(Exception ex){Debug.LogWarning("[FiaTrainer] Summon source "+summonSource+" "+ex);}
                try{
                    if(load!=null){
                        load.allowSceneActivation=false;
                        while(!load.isDone && load.progress<.9f)yield return null;
                        if(!load.isDone)BeginActivation();
                        load.allowSceneActivation=true;
                        yield return load;
                    }
                }finally{
                    if(load!=null && !load.isDone)load.allowSceneActivation=true;
                    EndActivation();
                    summonSource=null;
                }
                if(acquiredScene.IsValid() && acquiredScene.isLoaded && acquiredScene!=SceneManager.GetActiveScene()){
                    AsyncOperation unload=SceneManager.UnloadSceneAsync(acquiredScene);
                    if(unload!=null)yield return unload;
                }
                yield return null;
            }
            cachingSummons=false;
        }
        void SummonScene(Scene scene,LoadSceneMode mode){
            if(mode==LoadSceneMode.Single){ChangeSummonMap(scene);return;}
            if(summonSource==null || scene.name!=summonSource || scene==SceneManager.GetActiveScene())return;
            acquiredScene=scene;
            GameObject[] roots=scene.GetRootGameObjects();
            foreach(GameObject go in roots)go.SetActive(false);
            EndActivation();
            try{
                int source=Array.IndexOf(summonMaps,scene.name);
                if(source==0)MakePrayerMenu(roots);
                else CacheCompanion(source-1,SourceNode(roots,summonPaths[source-1]));
            }catch(Exception ex){
                Debug.LogWarning("[FiaTrainer] Summon art "+scene.name+" "+ex);
            }
        }
        static Transform SourceNode(GameObject[] roots,string path){
            int split=path.IndexOf('/');
            string name=split<0 ? path : path.Substring(0,split);
            foreach(GameObject go in roots)if(go.name==name){
                Transform node=split<0 ? go.transform : go.transform.Find(path.Substring(split+1));
                if(node!=null)return node;
            }
            throw new InvalidOperationException("Missing source "+path);
        }
        static void EmptySpeech(GameObject shell){
            if(shell==null)return;
            shell.SetActive(false);
            for(int n=shell.transform.childCount-1;n>=0;n--)UO.DestroyImmediate(shell.transform.GetChild(n).gameObject);
            foreach(MonoBehaviour script in shell.GetComponents<MonoBehaviour>())if(script!=null)UO.DestroyImmediate(script);
            foreach(Collider2D trigger in shell.GetComponents<Collider2D>())UO.DestroyImmediate(trigger);
            Canvas c=shell.GetComponent<Canvas>();if(c!=null)c.enabled=false;
        }
        void CacheCompanion(int id,Transform source){
            GameObject copy=Part(source,summonVault.transform);
            copy.SetActive(false);
            try{
                // The AI flips and enables these transforms even when silent. Leave
                // the empty anchors but remove all narrative content and triggers.
                foreach(SaveFps f in copy.GetComponentsInChildren<SaveFps>(true))UO.DestroyImmediate(f);
                foreach(WaterWaveCreate f in copy.GetComponentsInChildren<WaterWaveCreate>(true))UO.DestroyImmediate(f.gameObject);
                var maid=copy.GetComponentInChildren<FriendAI_3>(true);
                var victor=copy.GetComponentInChildren<FriendAI>(true);
                var knight=copy.GetComponentInChildren<FriendAI_2>(true);
                if(id==0 && maid!=null && maid.destroy==copy){EmptySpeech(maid.Talk);}
                else if(id==1 && victor!=null && victor.destroy==copy){EmptySpeech(victor.Talk);}
                else if(id==2 && knight!=null && knight.destroy==copy && knight.ProVer){EmptySpeech(knight.Talk);}
                else throw new InvalidOperationException("Unexpected combat prefab "+id);
                foreach(Canvas c in copy.GetComponentsInChildren<Canvas>(true))if(c!=null)EmptySpeech(c.gameObject);
                if(copy.GetComponentInChildren<global::Event>(true)!=null || copy.GetComponentInChildren<TalkText>(true)!=null)
                    throw new InvalidOperationException("Story component on companion "+id);
                copy.transform.localScale=source.lossyScale;
                copy.transform.localPosition=Vector3.zero;
                summonTemplates[id]=copy;
            }catch{UO.Destroy(copy);throw;}
        }
        static Image PrayerImage(Transform src,Transform parent){
            Image sample=src.GetComponent<Image>();
            GameObject node=new GameObject(src.name,typeof(RectTransform),typeof(Image));
            node.layer=src.gameObject.layer;node.transform.SetParent(parent,false);
            var pic=node.GetComponent<Image>();
            pic.sprite=sample.sprite;pic.type=sample.type;pic.material=sample.material;
            pic.preserveAspect=sample.preserveAspect;pic.fillCenter=sample.fillCenter;
            pic.pixelsPerUnitMultiplier=sample.pixelsPerUnitMultiplier;
            pic.raycastTarget=false;
            return pic;
        }
        static TextMeshProUGUI PrayerText(Transform src,Transform parent,string value,float size){
            GameObject go=Part(src,parent);
            foreach(MonoBehaviour b in go.GetComponents<MonoBehaviour>())
                if(b!=null && !(b is TextMeshProUGUI))UO.DestroyImmediate(b);
            TextMeshProUGUI tx=go.GetComponent<TextMeshProUGUI>();
            tx.raycastTarget=false;tx.enableWordWrapping=false;tx.overflowMode=TextOverflowModes.Overflow;
            tx.text=value;tx.alignment=TextAlignmentOptions.Center;tx.enableAutoSizing=false;
            tx.fontSize=size;tx.color=Color.white;go.SetActive(true);
            return tx;
        }
        static void PrayerRect(RectTransform rect,float x,float y,float width,float height){
            rect.anchorMin=rect.anchorMax=rect.pivot=Vector2.one*.5f;
            rect.sizeDelta=new Vector2(width,height);
            rect.localScale=Vector3.one;rect.localRotation=Quaternion.identity;
            rect.localPosition=new Vector3(x,y,0);
        }
        // The shipped Chinese atlas lacks U+94E0. A 64x64 Alpha8 image of that
        // one glyph is used by a private TMP fallback for this caption only.
        void CompletePrayerFont(TextMeshProUGUI label){
            if(nameFace!=null){label.font=nameFace;return;}
            foreach(TMP_FontAsset native in Resources.FindObjectsOfTypeAll<TMP_FontAsset>()){
                if(native.name!="300 SDF")continue;
                if(native.HasCharacter((int)'铠'))return;
                byte[] pixels=new byte[4096];
                using(Stream file=typeof(Panel).Assembly.GetManifestResourceStream("PrayerGlyph.bytes")){
                    if(file==null || file.Read(pixels,0,pixels.Length)!=pixels.Length)throw new InvalidDataException("Prayer glyph");
                }
                glyphFace=UO.Instantiate(native);
                glyphFace.name="Prayer caption SDF";
                glyphFace.atlasPopulationMode=AtlasPopulationMode.Static;
                glyphFace.glyphTable.Clear();glyphFace.characterTable.Clear();
                glyphFace.fallbackFontAssetTable=new List<TMP_FontAsset>();
                Texture2D tex=new Texture2D(64,64,TextureFormat.Alpha8,false);
                tex.LoadRawTextureData(pixels);tex.Apply(false,false);
                glyphFace.atlasTextures=new[]{tex};
                // This TMP release exposes read-only atlas dimensions. Use its
                // internal setters on a private clone, leaving all native data intact.
                foreach(string key in new[]{"atlasWidth","atlasHeight"})
                    typeof(TMP_FontAsset).GetProperty(key).SetValue(glyphFace,64,null);
                glyphFace.material=new Material(native.material);
                glyphFace.material.mainTexture=tex;
                glyphFace.material.SetFloat("_TextureWidth",64);glyphFace.material.SetFloat("_TextureHeight",64);
                var metrics=new GlyphMetrics(32.6875f,31.28125f,1.796875f,29.40625f,36);
                Glyph glyph=new Glyph(17864,metrics,new GlyphRect(10,10,34,32),1,0);
                glyphFace.glyphTable.Add(glyph);
                glyphFace.characterTable.Add(new TMP_Character(0x94E0,glyphFace,glyph));
                glyphFace.ReadFontAssetDefinition();
                TMP_FontAsset original=label.font;
                nameFace=UO.Instantiate(original);
                nameFace.name="Prayer names";
                nameFace.fallbackFontAssetTable=original.fallbackFontAssetTable==null?
                    new List<TMP_FontAsset>():new List<TMP_FontAsset>(original.fallbackFontAssetTable);
                nameFace.fallbackFontAssetTable.Add(glyphFace);
                label.font=nameFace;return;
            }
            throw new InvalidOperationException("Chinese dialogue atlas not found");
        }
        void MakePrayerMenu(GameObject[] roots){
            Transform source=SourceNode(roots,"2Choose/End2Object/option/Canvas");
            Transform flame=SourceNode(roots,"PantheonTop/Godness");
            GameObject host=new GameObject(SummonKey+" - Prayer");
            host.SetActive(false);host.transform.SetParent(transform,false);
            try{
                // Neither the ending collider nor DawnLight is cloned.
                Transform marker=new GameObject("Dawn marker").transform;
                marker.SetParent(host.transform,false);
                marker.localPosition=new Vector3(0,-.88f,-112f);
                marker.localScale=flame.lossyScale;
                dawnFire=Part(flame.Find("particle"),marker).GetComponent<ParticleSystem>();
                dawnGlow=Part(flame.Find("Point Light 2D"),marker).GetComponent<Light2D>();
                if(marker.GetComponentInChildren<Collider2D>(true)!=null || marker.GetComponentInChildren<DawnLight>(true)!=null)
                    throw new InvalidOperationException("Unsafe marker");
                dawnFire.gameObject.SetActive(true);dawnGlow.gameObject.SetActive(true);
                var ps=dawnFire.main;
                ps.startSpeedMultiplier*=.48f;ps.startSizeMultiplier*=1.24f;
                ps.startColor=new Color(1f,.84f,.43f,1f);
                dawnGlow.pointLightOuterRadius=1.8f;dawnGlow.intensity=.34f;
                GameObject world=new GameObject("Selection",typeof(RectTransform),typeof(Canvas));
                Transform menu=world.transform;
                menu.SetParent(host.transform,false);menu.localScale=source.lossyScale;
                menu.localPosition=new Vector3(0,0,-200);
                Canvas canvas=world.GetComponent<Canvas>();
                canvas.renderMode=RenderMode.WorldSpace;canvas.sortingLayerName="ui";canvas.sortingOrder=15;
                Transform line=source.Find("YES"),text=line.Find("Text (TMP)");
                for(int i=0;i<3;i++){
                    float x=i==0?0:(i==1?-5.92f:5.92f),y=i==0?4.1f:0;
                    var plate=PrayerImage(source.Find("Image"),menu);
                    var edge=prayerEdges[i]=PrayerImage(line,menu);
                    var name=PrayerText(text,menu,prayerNames[i],.8f);
                    var arrow=PrayerText(text,menu,prayerArrows[i],1f);
                    if(i==0)CompletePrayerFont(name);
                    plate.color=new Color(.123f,.123f,.123f,1);
                    PrayerRect(plate.rectTransform,x,y,4.52f,1.2f);
                    PrayerRect(edge.rectTransform,x,y,6.12f,2);
                    PrayerRect(name.rectTransform,x,y,6.08f,2);
                    PrayerRect(arrow.rectTransform,i==0?0:i==1?-2.07f:2.07f,i==0?2.44f:.17f,1.3f,1.3f);
                }
                prayerMenu=host;
            }catch{UO.Destroy(host);throw;}
        }
        void AimAt(Vector3 point,int pick){
            if(prayerMenu==null)return;
            prayerMenu.transform.position=point+new Vector3(0,1.15f,0);
            if(!prayerMenu.activeSelf){
                prayerMenu.SetActive(true);
                dawnFire.Simulate(8.66f,true,true,true);dawnFire.Play(true);
            }
            if(prayerLight==pick)return;
            prayerLight=pick;
            for(int i=0;i<3;i++)prayerEdges[i].color=new Color(1,1,1,pick<0?.79f:pick==i?1:.21f);
        }
        void HidePrayerMenu(){
            if(prayerMenu!=null && prayerMenu.activeSelf)prayerMenu.SetActive(false);
        }
        void ReleaseSummons(){
            SceneManager.sceneLoaded-=SummonScene;
            CancelPrayer();
            foreach(Ally a in party)ClearAlly(a,false);
            foreach(var sprite in haloSprites)if(sprite!=null)UO.Destroy(sprite);
            foreach(var map in haloMaps)if(map!=null)UO.Destroy(map);
            if(sealSprite!=null)UO.Destroy(sealSprite);
            if(sealMap!=null)UO.Destroy(sealMap);
            if(nameFace!=null)UO.Destroy(nameFace);
            if(glyphFace!=null){
                UO.Destroy(glyphFace.material);UO.Destroy(glyphFace.atlasTextures[0]);UO.Destroy(glyphFace);
            }
        }
    }
}
