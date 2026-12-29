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
        [HideInInspector] public int[] tooltipRow,tooltipSide;
        [HideInInspector] public float[] tooltipDelay,tooltipGap;
        [HideInInspector] public bool[] tooltipViewport;
        private bool[] tooltipShown;
        private bool started;
        void Start(){started=true;Initialize();}
        void OnEnable(){if(started)Initialize();}
        void LateUpdate(){if(started)Refresh();}
        void OnDisable(){Cancel();ResetTooltips();}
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
            tooltipShown=new bool[buttons.Length];ResetTooltips();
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
                int tip=TooltipRow(owner);
                if(next!=old)
                {
                    state[owner]=next;epoch[owner]=now;
                    float seconds=old<0?0:duration[owner];
                    for(int i=firstTarget[owner];i<firstTarget[owner+1];i++)
                    {
                        if(i==tip)continue;
                        CancelRow(i);
                        if(next>=0)Apply(i,next,seconds);
                    }
                }
                if(tip>=0)UpdateTooltip(owner,tip,next,now);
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
        private int TooltipRow(int owner)
        {
            return tooltipRow!=null&&owner<tooltipRow.Length?tooltipRow[owner]:-1;
        }
        private void ResetTooltips()
        {
            if(tooltipShown==null)return;
            for(int owner=0;owner<tooltipShown.Length;owner++)
            {
                tooltipShown[owner]=false;
                int row=TooltipRow(owner);
                if(row>=0&&alphaTargets[row]!=null)alphaTargets[row].alpha=0;
            }
        }
        private void UpdateTooltip(int owner,int row,int next,float now)
        {
            var group=alphaTargets[row];
            if(group==null)return;
            // Keyboard focus is immediate. Hover must be uninterrupted for its authored delay.
            bool show=next==3||(next==1&&now-epoch[owner]>=tooltipDelay[owner]);
            if(!show)
            {
                if(tooltipShown[owner]||group.alpha!=0){CancelRow(row);group.alpha=0;}
                tooltipShown[owner]=false;
                return;
            }
            if(tooltipViewport[owner])PositionTooltip(owner,(RectTransform)group.transform);
            if(tooltipShown[owner])return;
            tooltipShown[owner]=true;
            CancelRow(row);
            Apply(row,next,duration[owner]);
        }
        // Measure both rectangles in view-local coordinates. No screen projection or
        // reparenting, so clipping/CanvasGroup ancestry and world-space scaling survive.
        private Rect LocalBounds(RectTransform root,RectTransform target)
        {
            Rect r=target.rect;
            Vector3 a=root.InverseTransformPoint(target.TransformPoint(new Vector3(r.xMin,r.yMin,0)));
            Vector3 b=root.InverseTransformPoint(target.TransformPoint(new Vector3(r.xMin,r.yMax,0)));
            Vector3 c=root.InverseTransformPoint(target.TransformPoint(new Vector3(r.xMax,r.yMin,0)));
            Vector3 d=root.InverseTransformPoint(target.TransformPoint(new Vector3(r.xMax,r.yMax,0)));
            return Rect.MinMaxRect(Mathf.Min(Mathf.Min(a.x,b.x),Mathf.Min(c.x,d.x)),
                Mathf.Min(Mathf.Min(a.y,b.y),Mathf.Min(c.y,d.y)),
                Mathf.Max(Mathf.Max(a.x,b.x),Mathf.Max(c.x,d.x)),
                Mathf.Max(Mathf.Max(a.y,b.y),Mathf.Max(c.y,d.y)));
        }
        private void PositionTooltip(int owner,RectTransform tip)
        {
            var root=(RectTransform)transform;
            var anchor=(RectTransform)buttons[owner].transform;
            Rect a=LocalBounds(root,anchor),t=LocalBounds(root,tip),b=root.rect;
            float w=t.width,h=t.height,g=tooltipGap[owner];
            int side=tooltipSide[owner];
            float below=a.yMin-b.yMin,above=b.yMax-a.yMax,left=a.xMin-b.xMin,right=b.xMax-a.xMax;
            if(side==0&&below<h+g&&above>below)side=1;
            else if(side==1&&above<h+g&&below>above)side=0;
            else if(side==2&&left<w+g&&right>left)side=3;
            else if(side==3&&right<w+g&&left>right)side=2;
            float x=a.center.x,y=a.center.y;
            if(side==0)y=a.yMin-g-h*.5f;
            else if(side==1)y=a.yMax+g+h*.5f;
            else if(side==2)x=a.xMin-g-w*.5f;
            else x=a.xMax+g+w*.5f;
            x=w<=b.width?Mathf.Clamp(x,b.xMin+w*.5f,b.xMax-w*.5f):b.xMin+w*.5f;
            y=h<=b.height?Mathf.Clamp(y,b.yMin+h*.5f,b.yMax-h*.5f):b.yMax-h*.5f;
            Vector2 delta=new Vector2(x-t.center.x,y-t.center.y);
            if(delta.sqrMagnitude>.000001f)
                tip.position+=root.TransformVector(new Vector3(delta.x,delta.y,0));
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
