// SPDX-License-Identifier: MPL-2.0
using UnityEngine;
using LitMotion;

namespace DeclarativeUGUI.LitMotionBackend
{
    // One schedule per animated scope. Scoped mode leaves visibility and input to its owner.
    [DisallowMultipleComponent]
    public sealed class AuiLitPresentation : MonoBehaviour
    {
        [HideInInspector] public CanvasGroup gate;
        [HideInInspector] public float gateAlpha;
        [HideInInspector] public CanvasGroup[] targets;
        [HideInInspector] public float[] alpha,enterDuration,exitDuration,enterDelay,exitDelay;
        [HideInInspector] public Vector3[] scale;
        [HideInInspector] public float[] scaleFactor;
        private float Factor(int i)=>scaleFactor!=null&&i<scaleFactor.Length?scaleFactor[i]:.94f;
        [HideInInspector] public bool[] enterScale,exitScale;
        [HideInInspector] public int[] enterEase,exitEase;
        [HideInInspector] public float enterTime,exitTime;
        [HideInInspector] public bool scoped;
        private MotionHandle[] fades,scales;
        private MotionHandle timer;
        // 0 initial, 1 entering, 2 visible, 3 exiting, 4 hidden
        private int phase;
        void OnEnable(){if(!scoped)Enter();}
        void OnDisable(){if(scoped)ResetScoped();else{Cancel();phase=0;}}
        void OnDestroy(){Cancel();}
        private Ease EaseFor(int e)=>e==1?Ease.InQuad:e==2?Ease.OutQuad:e==3?Ease.InOutQuad:e==4?Ease.InCubic:e==5?Ease.OutCubic:e==6?Ease.InOutCubic:e==7?Ease.InQuart:e==8?Ease.OutQuart:e==9?Ease.InOutQuart:e==10?Ease.InSine:e==11?Ease.OutSine:e==12?Ease.InOutSine:Ease.Linear;
        private void Kill(MotionHandle h){h.TryCancel();}
        private void Cancel()
        {
            Kill(timer);
            if(fades!=null)for(int i=0;i<fades.Length;i++)Kill(fades[i]);
            if(scales!=null)for(int i=0;i<scales.Length;i++)Kill(scales[i]);
        }
        private void EnsureHandles()
        {
            if(fades==null||fades.Length!=targets.Length){fades=new MotionHandle[targets.Length];scales=new MotionHandle[targets.Length];}
        }
        public void Enter(){if(!scoped)BeginEnter(0,enterTime);}
        public void BeginScopedEnter(float delay){RetargetScopedEnter(delay,0);}
        // Owners may supply their own entry duration for an exit-only track
        // interrupted before completion. That track has no authored enter time.
        public void RetargetScopedEnter(float delay,float fallback)
        {
            if(!scoped||phase==1)return;
            if(phase!=3)ResetScoped();
            BeginEnter(delay,fallback);
        }
        public void BeginScopedExit()
        {
            if(!scoped||phase==3)return;
            if(phase!=1)ResetScoped();
            BeginExit();
        }
        public void ResetScoped()
        {
            if(!scoped)return;
            Cancel();phase=0;
            if(targets==null)return;
            for(int i=0;i<targets.Length;i++)
                if(targets[i]!=null)
                {
                    targets[i].alpha=alpha[i];
                    if(enterScale[i]||exitScale[i])targets[i].transform.localScale=scale[i];
                }
        }
        private void BeginEnter(float offset,float fallback)
        {
            if(gate==null||targets==null||phase==1||phase==2)return;
            bool reversing=phase==3;Cancel();EnsureHandles();phase=1;
            if(!scoped){gate.interactable=false;gate.blocksRaycasts=false;if(!reversing)gate.alpha=gateAlpha;}
            for(int i=0;i<targets.Length;i++)
            {
                var target=targets[i];if(target==null)continue;
                float seconds=enterDuration[i],delay=offset+enterDelay[i];int ease=enterEase[i];
                if(reversing&&seconds<=0&&exitDuration[i]>0)
                {
                    seconds=Mathf.Max(enterTime,fallback);delay=offset;
                }
                if(seconds>0)
                {
                    if(!reversing)target.alpha=0;
                    float to=alpha[i];fades[i]=LMotion.Create(target.alpha,to,seconds).WithEase(EaseFor(ease)).WithDelay(delay).Bind(target,(x,g)=>g.alpha=x);
                }
                else target.alpha=alpha[i];
                if(enterScale[i]||exitScale[i])
                {
                    var tr=target.transform;
                    if(seconds>0&&(enterScale[i]||reversing))
                    {
                        if(!reversing)tr.localScale=scale[i]*Factor(i);
                        scales[i]=ScaleTween(tr,scale[i],seconds,delay,ease);
                    }
                    else tr.localScale=scale[i];
                }
            }
            if(!scoped)Schedule(true,enterTime);
        }
        public void Exit(){if(!scoped)BeginExit();}
        private void BeginExit()
        {
            if(gate==null||targets==null||phase==3||phase==4)return;
            Cancel();EnsureHandles();phase=3;if(!scoped){gate.interactable=false;gate.blocksRaycasts=false;}
            for(int i=0;i<targets.Length;i++)
            {
                var target=targets[i];if(target==null)continue;
                float seconds=exitDuration[i],delay=exitDelay[i];int ease=exitEase[i];
                if(seconds<=0)continue;
                float to=0;fades[i]=LMotion.Create(target.alpha,to,seconds).WithEase(EaseFor(ease)).WithDelay(delay).Bind(target,(x,g)=>g.alpha=x);
                if(exitScale[i]||enterScale[i])
                {
                    var toScale=exitScale[i]?scale[i]*Factor(i):scale[i];
                    scales[i]=ScaleTween(target.transform,toScale,seconds,delay,ease);
                }
            }
            if(!scoped)Schedule(false,exitTime);
        }
        private MotionHandle ScaleTween(Transform target,Vector3 to,float seconds,float delay,int ease) => LMotion.Create(target.localScale,to,seconds).WithEase(EaseFor(ease)).WithDelay(delay).Bind(target,(x,t)=>t.localScale=x);
        private void Schedule(bool enter,float duration)
        {
            if(duration<=0){if(enter)FinishEnter();else FinishExit();return;}
            timer=LMotion.Create(0f,1f,duration).WithOnComplete(enter?(System.Action)FinishEnter:FinishExit).RunWithoutBinding();
        }
        public void FinishEnter()
        {
            if(scoped||phase!=1)return;
            for(int i=0;i<targets.Length;i++)if(targets[i]!=null){targets[i].alpha=alpha[i];if(enterScale[i]||exitScale[i])targets[i].transform.localScale=scale[i];}
            gate.alpha=gateAlpha;gate.interactable=true;gate.blocksRaycasts=true;phase=2;
        }
        public void FinishExit()
        {
            if(scoped||phase!=3)return;
            for(int i=0;i<targets.Length;i++)if(targets[i]!=null&&exitDuration[i]>0){targets[i].alpha=0;if(exitScale[i])targets[i].transform.localScale=scale[i]*Factor(i);}
            gate.alpha=0;gate.interactable=false;gate.blocksRaycasts=false;phase=4;
        }
    }
}
