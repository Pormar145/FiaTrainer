using System;
using UnityEngine;
using Light2D=UnityEngine.Experimental.Rendering.Universal.Light2D;
using UO=UnityEngine.Object;

namespace FiaTools {
    public sealed partial class Panel {
        void CachePrayerBurst(){
            // Take just the visual child, never the explosion, hit box or projectile.
            ParticleSystem source=dawnFire;
            foreach(ParticleSystem p in Resources.FindObjectsOfTypeAll<ParticleSystem>()){
                Transform t=p.transform;
                if(t.name=="particle" && t.parent!=null && t.parent.name=="weapon" &&
                    t.root.name=="ExplodeBullet" && t.childCount==0 && t.GetComponent<MonoBehaviour>()==null &&
                    t.GetComponent<Collider2D>()==null){source=p;break;}
            }
            GameObject visual=Part(source.transform,summonVault.transform);
            visual.name="Prayer burst";
            visual.SetActive(false);
            visual.transform.localScale=Vector3.one;
            castBurst=visual.GetComponent<ParticleSystem>();
            var main=castBurst.main;
            main.playOnAwake=false;main.loop=false;main.stopAction=ParticleSystemStopAction.None;
            main.simulationSpace=ParticleSystemSimulationSpace.World;
            main.startColor=Color.white;main.simulationSpeed=1;
            main.startLifetime=new ParticleSystem.MinMaxCurve(.49f,.83f);
            main.startSpeed=new ParticleSystem.MinMaxCurve(.68f,2.34f);
            main.startSize3D=false;
            main.startSize=new ParticleSystem.MinMaxCurve(.078f,.165f);
            main.maxParticles=80;main.gravityModifier=0;
            var shape=castBurst.shape;
            shape.enabled=true;shape.shapeType=ParticleSystemShapeType.Circle;
            shape.radius=.15f;shape.radiusThickness=1;shape.rotation=Vector3.zero;
            var emission=castBurst.emission;emission.enabled=false;
            var velocity=castBurst.velocityOverLifetime;velocity.enabled=false;
            var color=castBurst.colorOverLifetime;color.enabled=true;
            var gradient=new Gradient();
            gradient.SetKeys(new[]{new GradientColorKey(Color.white,0),new GradientColorKey(Color.white,1)},
                new[]{new GradientAlphaKey(.54f,0),new GradientAlphaKey(.93f,.25f),new GradientAlphaKey(0,1)});
            color.color=gradient;
            var scale=castBurst.sizeOverLifetime;scale.enabled=true;
            scale.size=new ParticleSystem.MinMaxCurve(1f,new AnimationCurve(new Keyframe(0,.4f),
                new Keyframe(.22f,1.1f),new Keyframe(1,.12f)));
            ParticleSystemRenderer ren=visual.GetComponent<ParticleSystemRenderer>();
            ren.sortingLayerName="ui";ren.sortingOrder=12;
        }
        GameObject CastAt(Vector3 point){
            if(castBurst==null)CachePrayerBurst();
            GameObject go=UO.Instantiate(castBurst.gameObject,point+new Vector3(0,1.02f,-40),Quaternion.identity);
            go.SetActive(true);
            ParticleSystem p=go.GetComponent<ParticleSystem>();p.Play();p.Emit(72);
            UO.Destroy(go,1.1f);
            return go;
        }
        sealed partial class Ally {
            public SpriteRenderer seal,halo;
            public float haloStart,haloWeight;
            public float castTime;
            public SpriteRenderer[] pieces,glints;
            public Material gleam;
        }
        // The old 120x HDR material fed the camera's bloom pass. Its extent
        // varied with the actor's clothing, the resolution and the render target.
        // Keep the broad warm falloff separate from the white silhouette. The
        // two textures are generated once, in world units at camera size 8.
        const float HaloOpacity=.44f;
        readonly Texture2D[] haloMaps=new Texture2D[2];
        readonly Sprite[] haloSprites=new Sprite[2];
        Sprite GetHaloSprite(bool ember){
            int key=ember?1:0;
            if(haloSprites[key]!=null)return haloSprites[key];
            const int n=256;
            const float radius=23f;
            var map=new Texture2D(n,n,TextureFormat.RGBA32,false);
            haloMaps[key]=map;
            map.name=ember?"Prayer amber red":"Prayer gold";
            map.wrapMode=TextureWrapMode.Clamp;
            var pixels=new Color32[n*n];
            // Match the broad amber skirt and rosy edge of the original cast.
            Color rim=ember?new Color(1,.295f,.20f):new Color(1,.805f,.375f);
            Color outer=ember?new Color(1,.47f,.34f):new Color(1,.89f,.63f);
            for(int y=0;y<n;y++)for(int x=0;x<n;x++){
                float u=((x+.5f)*2/n-1)*radius,v=((y+.5f)*2/n-1)*radius;
                float r=Mathf.Sqrt(u*u+v*v);
                float t=Mathf.SmoothStep(0,1,(r-.68f)/(ember?3.25f:3.95f));
                Color c=Color.Lerp(ember?new Color(1,.87f,.68f):new Color(1,.975f,.73f),Color.Lerp(rim,outer,Mathf.SmoothStep(0,1,(r-6f)/5f)),t);
                float tail=.57f/(1+.016f*r*r)+.43f*Mathf.Exp(-.034f*r*r);
                c.a=tail*(1-Mathf.SmoothStep(0,1,(r-16f)/(radius-16f)));
                pixels[n*y+x]=c;
            }
            map.SetPixels32(pixels);map.Apply(false,true);
            Sprite sprite=Sprite.Create(map,new Rect(0,0,n,n),new Vector2(.5f,.5f),n/(2*radius),0,SpriteMeshType.FullRect);
            sprite.name=map.name;
            return haloSprites[key]=sprite;
        }
        void MakeHalo(Ally a){
            if(a.halo!=null)return;
            var go=new GameObject("Prayer halo");
            a.halo=go.AddComponent<SpriteRenderer>();
            a.halo.color=Color.clear;
            a.halo.sprite=GetHaloSprite(a.id==2);
            a.halo.sortingLayerName="ui";a.halo.sortingOrder=10;
            go.transform.position=a.point+new Vector3(0,1.15f,-40);
            a.haloStart=Time.time;
        }
        // Share one opacity budget between simultaneous casts, including
        // coach arrivals. Leave the global volume, HUD and other lights alone.
        void TickHalos(){
            float total=0,peak=0;
            foreach(Ally a in party)if(a.halo!=null){
                float t=Time.time-a.haloStart;
                float open=Mathf.SmoothStep(0,1,t/.54f);
                float fade=a.phase==Life.Casting?0:Mathf.SmoothStep(0,1,(Time.time-a.shineStart-.62f)/.97f);
                float settle=.24f*Mathf.SmoothStep(0,1,(t-.56f)/.73f);
                a.haloWeight=open*(1-settle)*(1-fade);
                total+=a.haloWeight;
                peak=Mathf.Max(peak,a.haloWeight);
                // Start at the casting circle, then lift the centre with the figure.
                float rise=a.phase==Life.Casting?0:Mathf.SmoothStep(0,1,(Time.time-a.shineStart+.22f)/.53f);
                float height=a.id==2?1.49f:2.15f;
                a.halo.transform.position=a.point+new Vector3(.14f*rise,Mathf.Lerp(1.15f,height,rise),-40);
                float size=.38f+.62f*Mathf.SmoothStep(0,1,t/.86f)+.055f*fade;
                a.halo.transform.localScale=new Vector3(size,size*1.16f,1);
                a.halo.enabled=a.haloWeight>.001f;
            }
            float gain=total>0?HaloOpacity*peak/total:0;
            foreach(Ally a in party)if(a.halo!=null)
                a.halo.color=new Color(1,1,1,a.haloWeight*gain);
        }
        Texture2D sealMap;
        Sprite sealSprite;
        // The marker and all flashes are visual only, with no interaction,
        // collider, combat script or dependency on the brightness of a map.
        void MakeSeal(Ally a){
            MakeHalo(a);
            if(sealSprite==null){
                const int n=192;
                sealMap=new Texture2D(n,n,TextureFormat.RGBA32,false);
                sealMap.name="Prayer bloom";sealMap.wrapMode=TextureWrapMode.Clamp;
                var texels=new Color32[n*n];
                for(int y=0;y<n;y++)for(int x=0;x<n;x++){
                    float u=(x+.5f)*2/n-1,v=(y+.5f)*2/n-1;
                    float r=Mathf.Sqrt(u*u+v*v);
                    float d=(r-.68f);
                    float alpha=.56f*Mathf.Exp(-5*r*r)+.22f*Mathf.Exp(-500*d*d)+.44f*Mathf.Exp(-5100*d*d);
                    alpha+=.44f*Mathf.Exp(-38*r*r);
                    texels[y*n+x]=new Color32(255,252,241,(byte)(255*Mathf.Clamp01(alpha)*(1-Mathf.SmoothStep(0,1,(r-.84f)/.16f))));
                }
                sealMap.SetPixels32(texels);sealMap.Apply(false,true);
                sealSprite=Sprite.Create(sealMap,new Rect(0,0,n,n),new Vector2(.5f,.5f),n*.5f,0,SpriteMeshType.FullRect);
            }
            GameObject go=new GameObject("Prayer circle");
            go.transform.position=a.point+new Vector3(0,1.15f,-40);
            a.seal=go.AddComponent<SpriteRenderer>();
            a.seal.sprite=sealSprite;a.seal.sortingLayerName="ui";a.seal.sortingOrder=11;
            a.castTime=Time.time;
            TickSeal(a);
        }
        void TickSeal(Ally a){
            if(a.seal==null)return;
            float elapsed=Time.time-a.castTime;
            float open=Mathf.SmoothStep(0,1,elapsed/.45f);
            float fade=a.light!=null?Mathf.SmoothStep(0,1,(Time.time-a.shineStart+.14f)/.66f):0;
            float strength=(.44f+.34f*Mathf.Sin(open*Mathf.PI)-.05f*open)*(1-fade);
            a.seal.color=new Color(1,1,1,strength);
            a.seal.transform.localScale=Vector3.one*(.45f+1.16f*open+.18f*fade);
            if(fade>=1){UO.Destroy(a.seal.gameObject);a.seal=null;}
        }
        void BeginShine(Ally a){
            MakeHalo(a);
            // Count the hold from the materialisation, not the invisible
            // beginning of Victor's descent or of the women's ShowUp clips.
            a.shineStart=Time.time+(a.id==1?.96f:.18f);
            GameObject bloom=Part(dawnGlow.transform,a.brain.transform);
            bloom.name="Prayer light";bloom.transform.localPosition=new Vector3(0,1.62f,-1);
            a.light=bloom.GetComponent<Light2D>();
            a.light.color=Color.white;a.light.pointLightInnerRadius=.18f;
            a.light.pointLightOuterRadius=1.8f;a.light.intensity=0;
            // This built-in alpha shader only samples the silhouette. A small fixed
            // gain adds a thin soft edge while keeping the silhouette white.
            // Keep each original sprite, animator and material untouched.
            Shader shader=Shader.Find("GUI/Text Shader");
            if(shader==null || !shader.isSupported)shader=Shader.Find("Sprites/Default");
            if(shader!=null && shader.isSupported){
                a.gleam=new Material(shader);
                a.gleam.name="Prayer white";a.gleam.color=new Color(1.7f,1.7f,1.7f,1);
                a.pieces=a.actor.GetComponentsInChildren<SpriteRenderer>(true);
                a.glints=new SpriteRenderer[a.pieces.Length];
                for(int i=0;i<a.pieces.Length;i++){
                    var source=a.pieces[i];
                    if(source.name=="FiaShadow")continue;
                    var go=new GameObject("Prayer glint");
                    go.layer=source.gameObject.layer;
                    go.transform.SetParent(source.transform,false);
                    go.transform.localPosition=new Vector3(0,0,-.015f);
                    SpriteRenderer edge=go.AddComponent<SpriteRenderer>();
                    edge.sharedMaterial=a.gleam;
                    edge.maskInteraction=source.maskInteraction;
                    a.glints[i]=edge;
                }
            }
            TickShine(a);
        }
        void TickShine(Ally a){
            if(a.light==null && a.gleam==null && a.halo==null && a.seal==null)return;
            float age=Time.time-a.shineStart;
            if(age>=1.65f){EndShine(a);return;}
            TickSeal(a);
            float glow=Mathf.SmoothStep(0,1,(age+.28f)/.32f)*(1-Mathf.SmoothStep(0,1,(age-1)/.65f));
            if(a.light!=null)a.light.intensity=.42f*glow;
            if(a.glints==null)return;
            for(int i=0;i<a.glints.Length;i++){
                var src=a.pieces[i];var edge=a.glints[i];
                if(edge==null || src==null)continue;
                edge.enabled=src.enabled && src.sprite!=null && glow>.002f;
                if(!edge.enabled)continue;
                edge.sprite=src.sprite;edge.flipX=src.flipX;edge.flipY=src.flipY;
                edge.sortingLayerID=src.sortingLayerID;edge.sortingOrder=src.sortingOrder;
                // ShowUp spends most of the flash fading in. Let the white
                // layer reach full opacity early but never unhide an absent limb.
                float mask=Mathf.SmoothStep(0,1,src.color.a/.057f);
                edge.color=new Color(1,1,1,mask*glow);
            }
        }
        void EndShine(Ally a){
            if(a.halo!=null){a.halo.enabled=false;UO.Destroy(a.halo.gameObject);}
            a.halo=null;a.haloWeight=0;
            if(a.glints!=null)foreach(var edge in a.glints)if(edge!=null){edge.enabled=false;UO.Destroy(edge.gameObject);}
            a.glints=null;a.pieces=null;
            if(a.gleam!=null)UO.Destroy(a.gleam);
            if(a.seal!=null)UO.Destroy(a.seal.gameObject);
            if(a.light!=null)UO.Destroy(a.light.gameObject);
            a.light=null;a.gleam=null;a.seal=null;
        }
    }
}