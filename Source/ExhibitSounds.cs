using System;
using System.Collections.Generic;
using UnityEngine;
using UO=UnityEngine.Object;

namespace FiaTools {
    public sealed partial class Panel {
        // The original event receivers also control combat, counters, death and
        // teleportation. Read only their sound assignments and the clip's timing.
        sealed class SoundCue {
            public float at;
            public int[] sounds;
            public string point;
        }
        sealed class ExhibitPhase {
            public AnimationClip clip;
            public SoundCue[] cues;
            public int visits,next;
            public GameObject sceneSound;
        }
        sealed class Exhibit {
            public ExhibitPhase[] phases;
        }
        sealed class ExhibitState {
            public Exhibit show;
            public int phase,visit,cursor;
            public bool started;
            public GameObject ambience;
            public readonly List<se> playing=new List<se>();
        }
        readonly ExhibitState[] exhibits=new ExhibitState[ResidentCount];
        // Use the game's Unity selection semantics without advancing gameplay RNG.
        UnityEngine.Random.State? effectState;
        int PickEffect(int[] choices){
            if(choices.Length==1)return choices[0];
            var saved=UnityEngine.Random.state;
            try{
                if(effectState.HasValue)UnityEngine.Random.state=effectState.Value;
                int index=UnityEngine.Random.Range(0,choices.Length);
                effectState=UnityEngine.Random.state;
                return choices[index];
            }finally{ UnityEngine.Random.state=saved; }
        }
        static AnimationClip NamedMotion(Animator link,string key){
            foreach(var clip in link.runtimeAnimatorController.animationClips)
                if(clip!=null && clip.name==key)return clip;
            throw new InvalidOperationException("Missing motion "+key);
        }
        static int[] SoundGroup(EnemyAnime source,string fn){
            switch(fn){
                case "soundRandom01":return source.randomSound;
                case "soundRandom02":return source.randomSound2;
                case "soundRandom03":return source.randomSound3;
                case "soundRandom04":return source.randomSound4;
                case "soundRandom05":return source.randomSound5;
                case "soundRandom06":return source.randomSound6;
                case "soundRandom07":return source.randomSound7;
                case "soundPos3":return source.PosSound3;
                case "soundPos4":return source.PosSound4;
                case "sound01":case "sound02":case "sound03":case "sound04":
                    int pos=fn[fn.Length-1]-'1';
                    if(source.sound!=null && pos<source.sound.Length)return new[]{source.sound[pos]};
                    break;
            }
            return null;
        }
        static ExhibitPhase ReadPhase(Animator link,string key,int visits,int next){
            var clip=NamedMotion(link,key);
            if(clip.length<=0)throw new InvalidOperationException("Empty animation "+key);
            var handler=link.GetComponent<EnemyAnime>();
            if(handler==null)throw new InvalidOperationException("Missing sound configuration "+key);
            var list=new List<SoundCue>();
            foreach(AnimationEvent e in clip.events){
                int[] ids=SoundGroup(handler,e.functionName);
                if(ids==null || ids.Length==0)continue;
                bool positional=e.functionName=="soundPos3" || e.functionName=="soundPos4";
                string path=null;
                if(positional){
                    if(handler.posSE==null || !handler.posSE.IsChildOf(link.transform))continue;
                    path=Relative(handler.posSE,link.transform);
                }
                list.Add(new SoundCue{at=e.time,sounds=(int[])ids.Clone(),point=path});
            }
            list.Sort((a,b)=>a.at.CompareTo(b.at));
            return new ExhibitPhase{clip=clip,cues=list.ToArray(),visits=visits,next=next};
        }
        GameObject CaptureSceneSound(Transform link){
            var marker=link.Find("lickSE");
            if(marker==null)return null;
            var audio=marker.GetComponent<AudioSource>();
            var scene=marker.GetComponent<SeInScene>();
            if(audio==null || !audio.playOnAwake || audio.clip==null || scene==null)return null;
            // This single node contains only the native sound source and its
            // volume controller. No unrelated scene sounds or music are copied.
            if(marker.childCount!=0)return null;
            foreach(var c in marker.GetComponents<Component>())
                if(!(c is AudioSource || c is Transform || c is SeInScene))return null;
            var copy=Part(marker,vault.transform);
            copy.name="FiaExhibitScene";copy.SetActive(false);
            return copy;
        }
        void ReadExhibit(Animator link,Pose pose){
            if(pose.motion!="H_Flower" && pose.motion!="H_Loop" && pose.motion!="H" && pose.motion!="SexLia")return;
            ExhibitPhase[] stages;
            // EnemyAnime.count advances on the sixth completed loop. HLoop
            // returns to the loop, H_End_Rest holds the final repeating pose.
            if(pose.node=="maidH"){
                stages=new[]{ReadPhase(link,"H_Loop",6,1),ReadPhase(link,"H_End",1,0)};
            }else if(pose.node=="GoatDemon (3)"){
                stages=new[]{ReadPhase(link,"H",1,1),ReadPhase(link,"H_Loop",6,2),
                    ReadPhase(link,"H_End",1,3),ReadPhase(link,"H_End_Loop",1,3)};
                stages[0].sceneSound=CaptureSceneSound(link.transform);
            }else stages=new[]{ReadPhase(link,pose.motion,1,0)};
            pose.exhibit=new Exhibit{phases=stages};
        }
        static void StopSoundObject(GameObject go){
            if(go==null)return;
            var audio=go.GetComponent<AudioSource>();
            if(audio!=null)audio.Stop();
            go.SetActive(false);
            UO.Destroy(go);
        }
        void SilenceExhibit(int id,bool clear){
            var state=exhibits[id];
            if(state==null)return;
            foreach(var active in state.playing)if(active!=null)StopSoundObject(active.gameObject);
            state.playing.Clear();
            StopSoundObject(state.ambience);
            state.ambience=null;state.started=false;
            if(clear)exhibits[id]=null;
        }
        void ClearExhibits(){
            for(int i=0;i<exhibits.Length;i++)SilenceExhibit(i,true);
        }
        // Same bank, 100 ms per-sample cooldown, camera plane, spatial blend
        // and gain as EnemyAnime -> soundManager.SE. Keep the returned instance
        // so unloading a visitor never stops another actor's sound.
        void EmitEffect(ExhibitState state,SoundCue cue,Transform bind){
            Transform point=cue.point==null?bind:bind.Find(cue.point);
            var bank=soundManager.soundST;
            var camera=soundManager.camtransform;
            var timers=soundManager.SETimer2;
            if(point==null || camera==null || bank==null || timers==null)return;
            int index=PickEffect(cue.sounds);
            var source=bank.GetComponent<se>();
            if(source==null || source.audios==null || index<0 || index>=source.audios.Length ||
               source.audios[index]==null || index>=timers.Length || Time.unscaledTime<=timers[index])return;
            var position=point.position;
            position.z=camera.position.z;
            soundManager.StartCooldown(index,.1f);
            var go=UO.Instantiate<GameObject>(bank,position,Quaternion.identity);
            var effect=go.GetComponent<se>();
            effect.num=index;
            effect.blend=.8f;
            effect.vol=soundManager.soundVolume;
            for(int k=state.playing.Count-1;k>=0;k--)if(state.playing[k]==null)state.playing.RemoveAt(k);
            state.playing.Add(effect);
        }
        static void StartSceneSound(ExhibitState state,GameObject prefab,Transform bind,float time){
            if(prefab==null)return;
            var src=prefab.GetComponent<AudioSource>();
            if(src==null || src.clip==null || (time>=src.clip.length && !src.loop))return;
            var pos=bind.TransformPoint(prefab.transform.localPosition);
            pos.z=-500f;
            var go=UO.Instantiate<GameObject>(prefab,pos,Quaternion.identity);
            state.ambience=go;
            go.SetActive(true);
            if(time>.001f)go.GetComponent<AudioSource>().time=Mathf.Repeat(time,src.clip.length);
        }
        void AdvanceExhibit(int id,ExhibitState state,float delta){
            var bind=animNodes[id];
            float t=elapsed[id];
            // Split at actual clip boundaries. Trigger a frame-zero cue once,
            // including when a frame crosses a loop or enters another stage.
            while(true){
                var phase=state.show.phases[state.phase];
                if(!state.started){
                    state.started=true;
                    StartSceneSound(state,phase.sceneSound,bind.transform,t);
                }
                float remaining=phase.clip.length-t;
                // A final fragment such as 1.999 + .001 rounds differently
                // from subtracting from the duration. Stay within 10 microseconds.
                bool complete=delta>=remaining || phase.clip.length-(t+delta)<.00001f;
                float target=complete?phase.clip.length:t+delta;
                while(state.cursor<phase.cues.Length && phase.cues[state.cursor].at<=target){
                    var cue=phase.cues[state.cursor++];
                    if(cue.point!=null)phase.clip.SampleAnimation(bind,cue.at);
                    EmitEffect(state,cue,bind.transform);
                }
                if(!complete){
                    elapsed[id]=target;
                    phase.clip.SampleAnimation(bind,target);
                    return;
                }
                if(state.ambience!=null)StopSoundObject(state.ambience);
                state.ambience=null;state.started=false;
                if(++state.visit>=phase.visits){state.visit=0;state.phase=phase.next;}
                state.cursor=0;
                delta=Mathf.Max(0,delta-remaining);t=0;
            }
        }
    }
}
