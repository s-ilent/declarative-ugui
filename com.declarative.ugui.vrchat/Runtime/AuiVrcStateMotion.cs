// SPDX-License-Identifier: MPL-2.0
using UnityEngine;
using UnityEngine.UI;
using UdonSharp;
using VRC.SDK3.Components;

namespace Armagan.AUI
{
    [UdonBehaviourSyncMode(BehaviourSyncMode.None)]
    public sealed class AuiVrcStateMotion : UdonSharpBehaviour
    {
        [HideInInspector] public Button[] buttons;
        [HideInInspector] public Image[] signals;
        [HideInInspector] public Sprite[] stateSprites;
        [HideInInspector] public float[] duration;
        [HideInInspector] public int[] firstTarget;
        [HideInInspector] public CanvasGroup[] alphaTargets;
        [HideInInspector] public Transform[] scaleTargets;
        [HideInInspector] public Graphic[] tintTargets,textTargets;
        [HideInInspector] public Image[] spriteTargets;
        [HideInInspector] public float[] alpha;
        [HideInInspector] public Vector3[] scale;
        [HideInInspector] public Color[] tint,text;
        [HideInInspector] public Sprite[] sprites;
        [HideInInspector] public Image[] frameImages;
        [HideInInspector] public int[] frameOwner,frameOffset,frameCount,frameState;
        [HideInInspector] public float[] frameRate;
        [HideInInspector] public Sprite[] frameBase,frames;
        private bool started;
        void Start(){started=true;Initialize();}
        void OnEnable(){if(started)Initialize();}
        void LateUpdate(){if(started)Refresh();}
        void OnDisable(){Cancel();}
        void OnDestroy(){Cancel();}
        private void Kill(VRCTweenHandle h){if(h.IsActive)h.Kill();}
        // One scan per view per frame. Native Selectable decides all input states;
        // only changed states create tweens, and unchanged sprites are not written.
        private int[] state,lastFrame;
        private float[] epoch;
        private VRCTweenHandle[] fades,scales,tints,textColors;
        private void Initialize()
        {
            if(buttons==null||firstTarget==null)return;
            Cancel();
            if(state==null||state.Length!=buttons.Length)
            {
                state=new int[buttons.Length];epoch=new float[buttons.Length];
                fades=new VRCTweenHandle[alphaTargets.Length];scales=new VRCTweenHandle[alphaTargets.Length];
                tints=new VRCTweenHandle[alphaTargets.Length];textColors=new VRCTweenHandle[alphaTargets.Length];
                lastFrame=new int[frameImages.Length];
            }
            for(int i=0;i<state.Length;i++)state[i]=-1;
            for(int i=0;i<lastFrame.Length;i++)lastFrame[i]=-2;
            // Defer initial state read until LateUpdate, after Selectable.OnEnable.
        }
        private void CancelRow(int i)
        {
            Kill(fades[i]);Kill(scales[i]);Kill(tints[i]);Kill(textColors[i]);
            fades[i]=new VRCTweenHandle();scales[i]=new VRCTweenHandle();tints[i]=new VRCTweenHandle();textColors[i]=new VRCTweenHandle();
        }
        private void Cancel()
        {
            if(fades==null)return;
            for(int i=0;i<fades.Length;i++)CancelRow(i);
        }
        private int ReadState(int owner)
        {
            var b=buttons[owner];
            // Null button is an autonomous image sequence. A missing signal on a
            // formerly animated button is not an autonomous sequence.
            if(b==null)return signals[owner]==null?0:-1;
            if(!b.gameObject.activeInHierarchy)return -1;
            if(!b.isActiveAndEnabled||!b.IsInteractable())return 4;
            var signal=signals[owner];if(signal==null)return -1;
            var sprite=signal.overrideSprite;
            if(sprite==stateSprites[1])return 1;
            if(sprite==stateSprites[2])return 2;
            if(sprite==stateSprites[3])return 3;
            if(sprite==stateSprites[4])return 4;
            return 0;
        }
        // Also callable immediately after a programmatic change in a test or UI script.
        public void Refresh()
        {
            if(state==null||!gameObject.activeInHierarchy)return;
            float now=Time.time;
            for(int owner=0;owner<state.Length;owner++)
            {
                int next=ReadState(owner),old=state[owner];
                if(next==old)continue;
                state[owner]=next;epoch[owner]=now;
                float seconds=old<0?0:duration[owner];
                for(int i=firstTarget[owner];i<firstTarget[owner+1];i++)
                {
                    CancelRow(i);
                    if(next>=0)Apply(i,next,seconds);
                }
            }
            // No tween or Animator is created for discrete image frames. Calculate
            // from the owner epoch to avoid cumulative drift after dropped frames.
            for(int i=0;i<frameImages.Length;i++)
            {
                int owner=frameOwner[i],s=state[owner];
                int frame=-1;
                if(s>=0&&(frameState[i]<0||frameState[i]==s))
                    frame=Mathf.FloorToInt(Mathf.Repeat(Mathf.Max(0,now-epoch[owner])*frameRate[i],frameCount[i]));
                if(frame==lastFrame[i])continue;
                var image=frameImages[i];if(image==null||!image.gameObject.activeInHierarchy){lastFrame[i]=-2;continue;}
                lastFrame[i]=frame;
                var sprite=frame<0?frameBase[i]:frames[frameOffset[i]+frame];
                if(image.sprite!=sprite)image.sprite=sprite;
            }
        }
        private void Apply(int i,int s,float seconds)
        {
            int v=i*5+s;
            var group=alphaTargets[i];var tr=scaleTargets[i];var background=tintTargets[i];var label=textTargets[i];var image=spriteTargets[i];
            if(image!=null&&image.sprite!=sprites[v])image.sprite=sprites[v];
            if(group!=null&&group.alpha!=alpha[v])
            {
                if(seconds<=0)group.alpha=alpha[v];else fades[i]=VRCTween.TweenFade(group,alpha[v],seconds,VRCTweenEase.Linear);
            }
            if(tr!=null&&tr.localScale!=scale[v])
            {
                if(seconds<=0)tr.localScale=scale[v];else scales[i]=VRCTween.TweenScale(tr,scale[v],seconds,VRCTweenEase.Linear);
            }
            if(background!=null&&background.color!=tint[v])
            {
                if(seconds<=0)background.color=tint[v];else tints[i]=VRCTween.TweenColor(background,tint[v],seconds,VRCTweenEase.Linear);
            }
            if(label!=null&&label.color!=text[v])
            {
                if(seconds<=0)label.color=text[v];else textColors[i]=VRCTween.TweenColor(label,text[v],seconds,VRCTweenEase.Linear);
            }
        }
    }
}
