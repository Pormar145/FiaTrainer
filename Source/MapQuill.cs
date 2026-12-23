using UnityEngine;
using UnityEngine.UI;
namespace FiaTools {
    internal sealed partial class AreaMap {
        Image quill;
        Vector2 nib,lastMouse,penOffset,penSize;
        bool quillActive,usingKeys,legendHover;
        float quillSpeed,quillFactor;
        Pin objectivePin;
        void CreateQuill(){
            quill=Node("Feather cursor",root).gameObject.AddComponent<Image>();
            quill.raycastTarget=false;
            quill.rectTransform.pivot=Vector2.one*.5f;
        }
        void OpenQuill(){
            // ImageButtonOverlap speed is in its parent's local coordinates, not pixels.
            // Read the inactive travel map without enabling it or changing its selection.
            quillSpeed=400;quillFactor=.9f;
            penOffset=new Vector2(15.1f,-23.5f);penSize=Vector2.one*50;
            var sprite=InkArt.Get("feather");
            foreach(var overlap in Resources.FindObjectsOfTypeAll<ImageButtonOverlap>()){
                if(overlap==null||!overlap.gameObject.scene.IsValid()||!overlap.targetImage)continue;
                var target=overlap.targetImage.rectTransform;
                var roots=target.GetComponentsInParent<Canvas>(true);
                if(roots.Length<1 || target.parent==null)continue;
                var space=roots[0].rootCanvas.transform;
                float ratio=space.InverseTransformVector(target.parent.TransformVector(Vector3.right)).magnitude;
                if(ratio>.01f && ratio<100)quillFactor=ratio;
                if(overlap.moveSpeed>0)quillSpeed=overlap.moveSpeed;
                foreach(var part in target.GetComponentsInChildren<Image>(true)){
                    if(!part.sprite || part.sprite.name!="feather")continue;
                    sprite=part.sprite;
                    Vector2 offset=space.InverseTransformVector(part.rectTransform.position-target.position);
                    penOffset=new Vector2(offset.x,-offset.y);
                    var r=part.rectTransform;
                    penSize=new Vector2(space.InverseTransformVector(r.TransformVector(Vector3.right*r.rect.width)).magnitude,
                                        space.InverseTransformVector(r.TransformVector(Vector3.up*r.rect.height)).magnitude);
                    break;
                }
                break;
            }
            // In non-standard scenes use the same 50-unit travel-map sprite if available.
            if(penSize.x<5 || penSize.y<5)penSize=Vector2.one*50;
            if(sprite==null){sprite=InkArt.Get("arrow2");penOffset=Vector2.zero;}
            if(sprite==null){sprite=Art("target");penOffset=Vector2.zero;}
            quill.sprite=sprite;quillActive=true;usingKeys=false;
            lastMouse=Input.mousePosition;
            nib=ToSheet(lastMouse);
            if(nib.x<0 || nib.y<0 || nib.x>virtualWidth || nib.y>viewHeight)nib=Mid;
            PlaceQuill(nib);
        }
        Vector2 ToSheet(Vector2 mouse){return new Vector2(mouse.x/scale,(ph-mouse.y)/scale);}
        Vector2 FeatherDirection(Vector2 tip){
            float relative=ph/(900f*scale);
            return new Vector2(tip.x>virtualWidth-(penOffset.x+penSize.x*.5f)*relative?-1:1,
                    tip.y<(Mathf.Abs(penOffset.y)+penSize.y*.5f)*relative?-1:1);
        }
        void PlaceQuill(Vector2 tip){
            Vector2 sign=FeatherDirection(tip);
            var rt=quill.rectTransform;
            float native=ph/900f;
            rt.sizeDelta=penSize*native;
            rt.localScale=new Vector3(sign.x,sign.y,1);
            rt.anchoredPosition=new Vector2(tip.x*scale+sign.x*penOffset.x*native,-tip.y*scale-sign.y*penOffset.y*native);
        }
        bool DriveQuill(Vector2 mouse,Vector2 keys,float dt,float wheel,bool press,bool held,bool reset,bool right){
            // A resting OS pointer never pulls the pen back after a key is released.
            bool mouseUse=press||held||right||(mouse-lastMouse).sqrMagnitude>(usingKeys?.5f:.01f);
            lastMouse=mouse;
            if(mouseUse){nib=ToSheet(mouse);usingKeys=false;}
            else if(keys.sqrMagnitude>0){
                // Same independent axes and unscaled clock as the native paused map.
                usingKeys=true;nib+=keys*(quillSpeed*dt*quillFactor*ph/(900f*scale));
            }
            nib.x=Mathf.Clamp(nib.x,0,virtualWidth-.01f);
            nib.y=Mathf.Clamp(nib.y,0,viewHeight-.01f);
            PlaceQuill(nib);
            return Interact(nib,wheel,press,held,reset);
        }
    }
}
