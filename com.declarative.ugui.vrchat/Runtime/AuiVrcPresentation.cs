// SPDX-License-Identifier: MPL-2.0
using UnityEngine;
using UdonSharp;
using VRC.SDK3.Components;

namespace Armagan.AUI
{
    // One controller per view. No Update loop or Animator needed for lifecycle effects.
    [UdonBehaviourSyncMode(BehaviourSyncMode.None)]
    public sealed class AuiVrcPresentation : UdonSharpBehaviour
    {
        [HideInInspector] public CanvasGroup gate;
        [HideInInspector] public float gateAlpha;
        [HideInInspector] public CanvasGroup[] targets;
        [HideInInspector] public float[] alpha,enterDuration,exitDuration,enterDelay,exitDelay;
        [HideInInspector] public Vector3[] scale;
        [HideInInspector] public bool[] enterScale,exitScale;
        [HideInInspector] public int[] enterEase,exitEase;
        [HideInInspector] public float enterTime,exitTime;
        private VRCTweenHandle[] fades,scales;
        private VRCTweenHandle timer;
        // 0 initial, 1 entering, 2 visible, 3 exiting, 4 hidden
        private int phase;
        private bool started;
        void Start(){started=true;Enter();}
        void OnEnable(){if(started)Enter();}
        void OnDisable(){Cancel();phase=0;}
        void OnDestroy(){Cancel();}
        private VRCTweenEase EaseFor(int e) => e==1?VRCTweenEase.InQuad:e==2?VRCTweenEase.OutQuad:e==3?VRCTweenEase.InOutQuad:VRCTweenEase.Linear;
        private void Kill(VRCTweenHandle h){if(h.IsActive)h.Kill();}
        private void Cancel()
        {
            Kill(timer);
            if(fades!=null)for(int i=0;i<fades.Length;i++)Kill(fades[i]);
            if(scales!=null)for(int i=0;i<scales.Length;i++)Kill(scales[i]);
        }
        private void EnsureHandles()
        {
            if(fades==null||fades.Length!=targets.Length){fades=new VRCTweenHandle[targets.Length];scales=new VRCTweenHandle[targets.Length];}
        }
        public void Enter()
        {
            if(gate==null||targets==null||phase==1||phase==2)return;
            bool reversing=phase==3;Cancel();EnsureHandles();phase=1;
            gate.interactable=false;gate.blocksRaycasts=false;
            if(!reversing)gate.alpha=gateAlpha;
            for(int i=0;i<targets.Length;i++)
            {
                var target=targets[i];if(target==null)continue;
                float seconds=enterDuration[i],delay=enterDelay[i];int ease=enterEase[i];
                if(seconds>0)
                {
                    if(!reversing)target.alpha=0;
                    float to=alpha[i];fades[i]=target.TweenFade(to,seconds,EaseFor(ease)).SetDelay(delay);
                }
                else target.alpha=alpha[i];
                if(enterScale[i])
                {
                    var tr=target.transform;if(!reversing)tr.localScale=scale[i]*.94f;
                    var to=scale[i];
                    scales[i]=ScaleTween(tr,to,seconds,delay,ease);
                }
                else if(exitScale[i])target.transform.localScale=scale[i];
            }
            Schedule(true,enterTime);
        }
        public void Exit()
        {
            if(gate==null||targets==null||phase==3||phase==4)return;
            Cancel();EnsureHandles();phase=3;gate.interactable=false;gate.blocksRaycasts=false;
            for(int i=0;i<targets.Length;i++)
            {
                var target=targets[i];if(target==null)continue;
                float seconds=exitDuration[i],delay=exitDelay[i];int ease=exitEase[i];
                if(seconds<=0)continue;
                float to=0;fades[i]=target.TweenFade(to,seconds,EaseFor(ease)).SetDelay(delay);
                if(exitScale[i])scales[i]=ScaleTween(target.transform,scale[i]*.94f,seconds,delay,ease);
            }
            Schedule(false,exitTime);
        }
        private VRCTweenHandle ScaleTween(Transform target,Vector3 to,float seconds,float delay,int ease) => target.TweenScale(to,seconds,EaseFor(ease)).SetDelay(delay);
        private void Schedule(bool enter,float duration)
        {
            if(duration<=0){if(enter)FinishEnter();else FinishExit();return;}
            timer=VRCTween.DelayedCall(this,enter?nameof(FinishEnter):nameof(FinishExit),duration);
        }
        public void FinishEnter()
        {
            if(phase!=1)return;
            for(int i=0;i<targets.Length;i++)if(targets[i]!=null){targets[i].alpha=alpha[i];if(enterScale[i]||exitScale[i])targets[i].transform.localScale=scale[i];}
            gate.alpha=gateAlpha;gate.interactable=true;gate.blocksRaycasts=true;phase=2;
        }
        public void FinishExit()
        {
            if(phase!=3)return;
            for(int i=0;i<targets.Length;i++)if(targets[i]!=null&&exitDuration[i]>0){targets[i].alpha=0;if(exitScale[i])targets[i].transform.localScale=scale[i]*.94f;}
            gate.alpha=0;gate.interactable=false;gate.blocksRaycasts=false;phase=4;
        }
    }
}
