using System;
using System.IO;
using UnityEngine;
using UnityEngine.SceneManagement;
using UO = UnityEngine.Object;

namespace FiaTools {
    public sealed partial class Panel {
        static readonly string[] Names={"莉莉","妮娜","村长","铠甲女仆","渔村公主","黑山羊","艾莉丝菲尔","莉亚","渔村公主","黑山羊","铠甲女仆","奴隶骑士"};
        static readonly string[] Homes={"梅赛德斯宅邸","梅赛德斯宅邸","梅赛德斯宅邸","梅赛德斯村","渔村","深渊营地"};
        readonly GameObject[] figures=new GameObject[ResidentCount];
        void RefreshResidents() {
            for(int i=0;i<LocalCount;i++) RefreshModel(i);
            RefreshHouse();
        }
        static bool Flag(string area,int index) {
            string file=Path.Combine(SaveDir,area+"OnecEventData");
            if (!File.Exists(file)) return false;
            string[] data=File.ReadAllLines(file);
            return index>=0 && data.Length>index+1 && data[index+1].Trim()=="1";
        }
        public static void RemoveTarget(UO target,global::Event ev) {
            // This call replaces only Event.Update's removal of a completed event target.
            // Original destruction and CreateTarget (keys, dead forms, rewards) always run.
            try {
                GameObject go=target as GameObject;
                if(instance!=null && ev!=null && go!=null && ev.Manager!=null) {
                    PickUpManager source=ev.Manager.GetComponent<PickUpManager>();
                    if(source!=null) instance.Remember(go,source.Name,ev.num);
                }
            } catch(Exception ex) { Debug.LogWarning("[FiaTrainer] Resident " + ex); }
            finally { UO.Destroy(target); }
        }
        void Remember(GameObject target,string area,int n) {
            string map=target.scene.name;
            int id=-1;
            Transform model=target.transform;
            if(map=="Town_Room") {
                if(target.name=="Lily" && area=="GreatBridge" && n==0 && Flag("UpTown2",3)) id=0;
                if(target.name=="Nina" && area=="Town_Room" && n==17 && Flag("UpTown2",5)) id=1;
                if(target.name=="elder" && area=="Town_Room" && n==14) id=2;
            }
            if(map=="Town" && target.name=="ArmorMaid" && area=="Town" && n==12 &&
                Flag("ImpCave3",0) && Flag("ImpCave3",1)) id=3;
            if(map=="FishingHamlet" && target.name=="FishPrincess" && area=="FishingINN2" &&
                n==0 && Flag("FishingHamlet",3)) id=4;
            if(map=="DepthsCamp" && target.name=="BeforeAbyssDead" && area=="Abyss" &&
                n==0 && Flag("DepthsCamp",4)) {
                id=5;
                model=target.transform.Find("GoatDemon");
            }
            if(id<0 || model==null || figures[id]!=null) return;
            GameObject visual=new GameObject("FiaResident_"+id);
            visual.SetActive(false);
            try {
                if(visual.scene!=target.scene) SceneManager.MoveGameObjectToScene(visual,target.scene);
                visual.transform.position=model.position;
                visual.transform.rotation=model.rotation;
                visual.transform.localScale=model.lossyScale;
                CopyArt(model,visual.transform);
                if(visual.GetComponentsInChildren<SpriteRenderer>(true).Length==0) {
                    UO.Destroy(visual);
                    return;
                }
                figures[id]=visual;
                RefreshModel(id);
                try { BindSpeech(id,model); }
                catch(Exception ex){ Debug.LogWarning("[FiaTrainer] Speech "+ex); }
            } catch { UO.Destroy(visual); throw; }
        }
        // Whitelist only artwork. No cloned quest scripts, save components, UI, physics, audio or loot.
        static void CopyArt(Transform src,Transform dst) {
            dst.gameObject.layer=src.gameObject.layer;
            SpriteRenderer original=src.GetComponent<SpriteRenderer>();
            if(original!=null) {
                SpriteRenderer art=dst.gameObject.AddComponent<SpriteRenderer>();
                art.sprite=original.sprite;
                art.sharedMaterial=original.sharedMaterial;
                art.color=original.color;
                art.flipX=original.flipX; art.flipY=original.flipY;
                art.sortingLayerID=original.sortingLayerID;
                art.sortingOrder=original.sortingOrder;
                art.enabled=original.enabled;
            }
            Animator old=src.GetComponent<Animator>();
            if(old!=null && old.runtimeAnimatorController!=null) {
                Animator anim=dst.gameObject.AddComponent<Animator>();
                anim.runtimeAnimatorController=old.runtimeAnimatorController;
                anim.applyRootMotion=false;
                anim.fireEvents=false;
                anim.enabled=old.enabled;
            }
            foreach(Transform child in src) {
                if(child is RectTransform || child.GetComponent<Canvas>()!=null ||
                   child.GetComponent<global::PickUp>()!=null || child.GetComponent<TalkText>()!=null ||
                   child.GetComponentsInChildren<SpriteRenderer>(true).Length==0) continue;
                Transform v=new GameObject(child.name).transform;
                v.SetParent(dst,false);
                v.localPosition=child.localPosition;
                v.localScale=child.localScale;
                v.localRotation=child.localRotation;
                v.gameObject.SetActive(child.gameObject.activeSelf);
                CopyArt(child,v);
            }
        }
    }
}
