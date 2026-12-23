using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UO=UnityEngine.Object;
using Light2D=UnityEngine.Experimental.Rendering.Universal.Light2D;

namespace FiaTools {
    internal sealed partial class AreaMap {
        RenderTexture terrain;
        struct LightState {
            public Light2D light;
            public float intensity;
            public Color color;
        }
        static bool SkipArtwork(Transform tr){
            for(Transform t=tr;t!=null;t=t.parent){
                string n=t.name;
                if(n=="Creature" || n=="Enemy" || n=="Enemies" || n=="Monster" || n=="Player" || n=="NPC" ||
                    n=="Canvas" || n=="Curtain" || n=="PickItemFX" || n=="DamageNumber" ||
                    n.StartsWith("Item_PickUp",StringComparison.OrdinalIgnoreCase) ||
                    n.StartsWith("FiaResident_",StringComparison.Ordinal) ||
                    n.StartsWith("FiaPose_",StringComparison.Ordinal))return true;
            }
            return false;
        }
        void FreeTexture(){
            if(terrain==null)return;
            terrain.Release(); UO.Destroy(terrain); terrain=null;
        }
        void Photograph(){
            Camera source=Camera.main;
            if(source==null)throw new InvalidOperationException("No map camera");
            FreeTexture();
            float span=Mathf.Max(area.width,area.height);
            int ceiling=SystemInfo.graphicsMemorySize>0 && SystemInfo.graphicsMemorySize<1500?1800:3072;
            ceiling=Mathf.Min(ceiling,SystemInfo.maxTextureSize);
            float density=Mathf.Clamp(16*span,Mathf.Min(1580,ceiling),ceiling)/span;
            int w=Mathf.Clamp(Mathf.RoundToInt(area.width*density),8,ceiling);
            int h=Mathf.Clamp(Mathf.RoundToInt(area.height*density),8,ceiling);
            GameObject cameraObject=new GameObject("FiaMapLens");
            var hidden=new List<Renderer>();
            var lights=new List<LightState>();
            RenderTexture active=RenderTexture.active;
            Camera cam=null;
            try{
                // No player-camera transform, canvas mode, event, AI or gameplay colliders are changed.
                cameraObject.hideFlags=HideFlags.HideAndDontSave;
                cam=cameraObject.AddComponent<Camera>();
                cam.enabled=false; cam.CopyFrom(source); cam.enabled=false;
                UniversalAdditionalCameraData original=source.GetComponent<UniversalAdditionalCameraData>();
                if(original!=null){
                    var extra=cameraObject.AddComponent<UniversalAdditionalCameraData>();
                    var field=typeof(UniversalAdditionalCameraData).GetField("m_RendererIndex",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic);
                    if(field!=null)extra.SetRenderer((int)field.GetValue(original));
                    extra.renderPostProcessing=false;
                    extra.renderShadows=false;
                    extra.requiresColorTexture=false;
                    extra.requiresDepthTexture=false;
                }
                cam.orthographic=true;
                cam.useOcclusionCulling=false;
                cam.allowHDR=false;
                cam.allowMSAA=false;
                cam.rect=new Rect(0,0,1,1);
                cam.clearFlags=CameraClearFlags.SolidColor;
                cam.backgroundColor=new Color32(5,11,14,255);
                cam.cullingMask=source.cullingMask & ~LayerMask.GetMask("UI");
                cam.nearClipPlane=.1f;
                cam.farClipPlane=1900f;
                cam.transform.rotation=source.transform.rotation;
                cam.transform.position=new Vector3(area.center.x,area.center.y,Mathf.Min(-600f,source.transform.position.z));
                cam.orthographicSize=area.height*.5f;
                cam.aspect=area.width/area.height;
                cam.ResetProjectionMatrix();
                cam.ResetCullingMatrix();
                terrain=new RenderTexture(w,h,24,RenderTextureFormat.ARGB32,RenderTextureReadWrite.Default);
                terrain.name="FiaMapTerrain";
                terrain.wrapMode=TextureWrapMode.Clamp;
                terrain.filterMode=FilterMode.Bilinear;
                terrain.antiAliasing=1;
                if(!terrain.Create())throw new InvalidOperationException("Map texture unavailable");
                cam.targetTexture=terrain;
                // Suppress effects and moving actors only for this synchronous, off-screen draw.
                foreach(Renderer r in UO.FindObjectsOfType<Renderer>()){
                    if(!r.enabled || r.forceRenderingOff)continue;
                    if(r.gameObject.scene!=scene || r is ParticleSystemRenderer || r is TrailRenderer ||
                       (r is SpriteRenderer && SkipArtwork(r.transform))){
                        hidden.Add(r); r.forceRenderingOff=true;
                    }
                }
                foreach(Light2D light in UO.FindObjectsOfType<Light2D>()){
                    if(!light.isActiveAndEnabled || light.gameObject.scene!=scene ||
                        light.lightType!=Light2D.LightType.Global || light.intensity>=.62f)continue;
                    lights.Add(new LightState{light=light,color=light.color,intensity=light.intensity});
                    light.color=new Color(.64f,.75f,.87f,1); light.intensity=.62f;
                }
                cam.Render();
            } finally{
                RenderTexture.active=active;
                foreach(LightState old in lights)if(old.light!=null){
                    old.light.color=old.color; old.light.intensity=old.intensity;
                }
                foreach(Renderer r in hidden)if(r!=null)r.forceRenderingOff=false;
                if(cam!=null)cam.targetTexture=null;
                cameraObject.SetActive(false);
                UO.Destroy(cameraObject);
            }
        }
    }
}