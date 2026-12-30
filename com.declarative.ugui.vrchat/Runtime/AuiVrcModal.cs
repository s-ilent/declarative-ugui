// SPDX-License-Identifier: MPL-2.0
using UnityEngine;
using UnityEngine.UI;
using UdonSharp;
using VRC.SDK3.Components;

namespace Armagan.AUI
{
    /// <summary>Local modal presentation using SDK-native tweens.
    /// No per-frame Udon evaluation or network synchronization.</summary>
    [UdonBehaviourSyncMode(BehaviourSyncMode.None)]
    public sealed class AuiVrcModal : UdonSharpBehaviour
    {
        [HideInInspector] public CanvasGroup dialog,backdrop;
        [HideInInspector] public AuiVrcPresentation contents;
        [HideInInspector] public float contentEnterTime,contentExitTime;
        [HideInInspector] public CanvasGroup[] underlying;
        [HideInInspector] public bool[] underlyingInteractable,underlyingRaycasts;
        [HideInInspector] public bool startOpen;
        [HideInInspector] public bool dismissable=true;
        [HideInInspector] public float duration=.18f;
        // Negative durations retain compatibility with earlier imported assets.
        [HideInInspector] public float enterDuration=-1,exitDuration=-1;
        [HideInInspector] public float scaleFactor=.94f;
        [HideInInspector] public int scaleOrigin=-1;
        [HideInInspector] public Vector2 slideOffset=new Vector2(0,-16);
        [HideInInspector] public int enterEffect,exitEffect,enterEase,exitEase;
        private Vector3 settledScale;
        private Vector2 settledPosition;
        private int poseEffect;
        [HideInInspector] public RectTransform popupAnchor;
        [HideInInspector] public RectTransform[] popupAnchors;
        [HideInInspector] public Button[] contextOpeners;
        [HideInInspector] public TMPro.TMP_Text[] textTargets,textSources;
        [HideInInspector] public int popupSide;
        [HideInInspector] public float popupGap, margin;
        [HideInInspector] public bool fitViewport, popupFlip=true;
        [HideInInspector] public int popupAlignment;
        [HideInInspector] public Vector2 preferredSize;
        private RectTransform activeAnchor;
        private bool refreshing;
        [HideInInspector] public bool cascade;
        [HideInInspector] public CanvasGroup parentDialog;
        [HideInInspector] public CanvasGroup[] peerDialogs;
        private bool gateHeld;

        private bool initialized,opened,moving,destination,started;
        private VRCTweenHandle dialogFade,backdropFade,timer,scaleTween,slideTween;

        void Start(){started=true;Initialize();}
        void OnEnable(){if(started)Initialize();}
        void OnDisable()
        {
            Cancel();
            if(cascade)opened=false;
            else if(moving)opened=destination;
            moving=false;
            if(initialized&&Configured())ApplyStable();
        }
        void OnDestroy(){Cancel();}

        private bool Configured()=>dialog!=null&&backdrop!=null&&underlying!=null&&underlyingInteractable!=null&&underlyingRaycasts!=null&&underlying.Length==underlyingInteractable.Length&&underlying.Length==underlyingRaycasts.Length;
        private void Initialize()
        {
            if(!Configured())return;
            if(!initialized){opened=startOpen;gateHeld=startOpen;initialized=true;}
            ApplyStable();
            RefreshPlacement();
        }
        private void Kill(VRCTweenHandle handle){if(handle.IsActive)handle.Kill();}
        private void CancelMotion(){Kill(timer);Kill(dialogFade);Kill(backdropFade);Kill(scaleTween);Kill(slideTween);}
        private void Cancel(){CancelMotion();RestorePose();}

        // Fixed dialogs keep the same owner and context while reversing.
        // Scoped child tracks retarget in place along with the parent.
        private bool CanReverse()=>!cascade&&!fitViewport&&popupAnchor==null&&
            (popupAnchors==null||popupAnchors.Length==0)&&
            (textTargets==null||textTargets.Length==0);
        public void Open(){Request(true,popupAnchor,contextOpeners!=null&&contextOpeners.Length==1?0:-1);}
        public void Close(){Request(false,null,-1);}
        // Optional explicit Cancel/Back event for a world's own input scheme. Never binds movement.
        public void Dismiss(){if(dismissable&&initialized&&opened&&!moving&&dialog!=null&&dialog.interactable&&dialog.gameObject.activeInHierarchy)Close();}
        public void Open0(){OpenIndexed(0);}
        public void Open1(){OpenIndexed(1);}
        public void Open2(){OpenIndexed(2);}
        public void Open3(){OpenIndexed(3);}
        public void Open4(){OpenIndexed(4);}
        public void Open5(){OpenIndexed(5);}
        public void Open6(){OpenIndexed(6);}
        public void Open7(){OpenIndexed(7);}
        private void OpenIndexed(int index)
        {
            if(index<0)return;
            bool contextual=textTargets!=null&&textTargets.Length>0;
            if(contextual&&(contextOpeners==null||index>=contextOpeners.Length))return;
            bool anchored=popupAnchors!=null&&popupAnchors.Length>0;
            if(anchored&&index>=popupAnchors.Length)return;
            if(!contextual&&!anchored)return;
            Request(true,anchored?popupAnchors[index]:null,index);
        }

        private void Request(bool show,RectTransform anchor,int row)
        {
            if(!gameObject.activeInHierarchy||!enabled||!Configured())return;
            if(!initialized)Initialize();
            bool reversing=moving;
            if(reversing)
            {
                if(show==destination||!CanReverse())return;
                CancelMotion();
            }
            else
            {
                if(show==opened)return;
                if(cascade&&(show?!CanOpen():!dialog.interactable))return;
            }
            if(show&&!reversing)
            {
                if(popupAnchors!=null&&popupAnchors.Length>0)
                {
                    if(anchor==null||!anchor.gameObject.activeInHierarchy)return;
                    var control=anchor.GetComponent<Button>();
                    if(control==null||!control.isActiveAndEnabled||!control.IsInteractable())return;
                }
                else if(anchor!=null&&!anchor.gameObject.activeInHierarchy)return;
                if(textTargets!=null&&textTargets.Length>0&&!ApplyContext(row))return;
                activeAnchor=anchor;PositionPopup(anchor);
                if(cascade){backdrop.transform.SetAsLastSibling();dialog.transform.SetAsLastSibling();}
            }
            destination=show;moving=true;
            GateUnderlying(false);
            dialog.interactable=false;backdrop.interactable=false;
            dialog.blocksRaycasts=true;backdrop.blocksRaycasts=true;
            backdrop.gameObject.SetActive(true);dialog.gameObject.SetActive(true);
            float seconds=show?enterDuration:exitDuration;
            if(seconds<0)seconds=Mathf.Max(.04f,duration);
            // Child exits complete before the surface starts disappearing. Entry is concurrent.
            float delay=show?0:contentExitTime;
            float total=show?Mathf.Max(seconds,contentEnterTime):delay+seconds;
            if(contents!=null)
            {
                if(show&&reversing)contents.RetargetScopedEnter(0,seconds);
                else if(show)contents.BeginScopedEnter(0);
                else contents.BeginScopedExit();
            }
            if(total<=0){Finish();return;}
            float alpha=show?1:0;
            int effect=show?enterEffect:exitEffect;
            var ease=EaseFor(show?enterEase:exitEase);
            if(seconds>0)
            {
                AnimatePose(show,effect,seconds,delay,ease,reversing);
                dialogFade=dialog.TweenFade(alpha,seconds,ease).SetDelay(delay);
                backdropFade=backdrop.TweenFade(alpha,seconds,ease).SetDelay(delay);
            }
            else if(show)dialog.alpha=backdrop.alpha=1;
            timer=VRCTween.DelayedCall(this,nameof(Finish),total);
        }
        private VRCTweenEase EaseFor(int e)=>e==1?VRCTweenEase.InQuad:e==2?VRCTweenEase.OutQuad:e==3?VRCTweenEase.InOutQuad:e==4?VRCTweenEase.InCubic:e==5?VRCTweenEase.OutCubic:e==6?VRCTweenEase.InOutCubic:e==7?VRCTweenEase.InQuart:e==8?VRCTweenEase.OutQuart:e==9?VRCTweenEase.InOutQuart:e==10?VRCTweenEase.InSine:e==11?VRCTweenEase.OutSine:e==12?VRCTweenEase.InOutSine:VRCTweenEase.Linear;

        private Vector2 OriginOffset(RectTransform rect,int origin,float factor,Vector3 baseScale)
        {
            if(origin<0)return Vector2.zero;
            float x=origin==3||origin==5||origin==7?0f:origin==4||origin==6||origin==8?1f:.5f;
            float y=origin==1||origin==5||origin==6?1f:origin==2||origin==7||origin==8?0f:.5f;
            var point=Vector2.Scale(new Vector2(x,y)-rect.pivot,rect.rect.size);
            var delta=rect.localRotation*Vector3.Scale(new Vector3(point.x,point.y,0),baseScale)*(1-factor);
            return new Vector2(delta.x,delta.y);
        }
        private void AnimatePose(bool show,int effect,float seconds,float delay,VRCTweenEase ease,bool reversing)
        {
            var rect=(RectTransform)dialog.transform;
            if(!reversing)
            {
                settledScale=rect.localScale;
                settledPosition=rect.anchoredPosition;
                poseEffect=0;
            }
            var hiddenOffset=(effect&2)!=0?slideOffset:Vector2.zero;
            if((effect&1)!=0&&scaleOrigin>=0)
            {
                hiddenOffset+=OriginOffset(rect,scaleOrigin,scaleFactor,settledScale);
                effect|=2;
            }
            // The outgoing and incoming effects can own different channels.
            // Return a channel omitted by the new effect smoothly to its base.
            poseEffect|=effect;
            if((poseEffect&1)!=0)
            {
                var hiddenScale=(effect&1)!=0?settledScale*scaleFactor:settledScale;
                if(show&&!reversing)rect.localScale=hiddenScale;
                var to=show?settledScale:hiddenScale;
                scaleTween=rect.TweenScale(to,seconds,ease).SetDelay(delay);
            }
            if((poseEffect&2)!=0)
            {
                var hiddenPosition=settledPosition+hiddenOffset;
                if(show&&!reversing)rect.anchoredPosition=hiddenPosition;
                var to=show?settledPosition:hiddenPosition;
                slideTween=VRCTween.TweenAnchorPos(rect,to,seconds,ease).SetDelay(delay);
            }
        }
        private void RestorePose()
        {
            if(dialog!=null&&poseEffect!=0)
            {
                var rect=(RectTransform)dialog.transform;
                if((poseEffect&1)!=0)rect.localScale=settledScale;
                if((poseEffect&2)!=0)rect.anchoredPosition=settledPosition;
            }
            poseEffect=0;
        }
        public void Finish()
        {
            if(!moving)return;
            Kill(dialogFade);Kill(backdropFade);Kill(scaleTween);Kill(slideTween);RestorePose();
            opened=destination;moving=false;ApplyStable();
            if(opened)RefreshPlacement();else activeAnchor=null;
        }
        private bool CanOpen()
        {
            if(parentDialog!=null&&(!parentDialog.gameObject.activeInHierarchy||!parentDialog.interactable))return false;
            if(peerDialogs!=null)
                for(int i=0;i<peerDialogs.Length;i++)
                    if(peerDialogs[i]!=null&&peerDialogs[i].gameObject.activeSelf)return false;
            return true;
        }
        // Validate the entire row before mutating any targets. Read live TMP text,
        // not an imported string snapshot; rejected opens cannot replace visible content.
        private bool ApplyContext(int row)
        {
            if(contextOpeners==null||row<0||row>=contextOpeners.Length||textTargets==null||textSources==null)return false;
            var opener=contextOpeners[row];
            if(opener==null||!opener.isActiveAndEnabled||!opener.IsInteractable())return false;
            int count=textTargets.Length;
            if(textSources.Length!=contextOpeners.Length*count)return false;
            int offset=row*count;
            for(int i=0;i<count;i++)
                if(textTargets[i]==null||textSources[offset+i]==null)return false;
            for(int i=0;i<count;i++)
            {
                textTargets[i].richText=false;
                textTargets[i].text=textSources[offset+i].text;
            }
            return true;
        }
        // Called only when opening, after the native layout has settled.
        // Work in view-local units, not screen coordinates (also works on world canvases).
        public void RefreshPlacement()
        {
            if(refreshing||!initialized||!opened||moving||dialog==null||!dialog.gameObject.activeInHierarchy)return;
            if(activeAnchor!=null&&!activeAnchor.gameObject.activeInHierarchy)return;
            refreshing=true;
            PositionPopup(activeAnchor);
            refreshing=false;
        }
        private void PositionPopup(RectTransform anchor)
        {
            if(anchor==null&&!fitViewport)return;
            var root=(RectTransform)transform;
            var menu=(RectTransform)dialog.transform;
            Rect b=root.rect;
            if(b.width<=0||b.height<=0)return;
            // Clamp the inset itself in degenerate viewports, keeping a positive area.
            float mx=Mathf.Clamp(margin,0,Mathf.Max(0,(b.width-1)*.5f));
            float my=Mathf.Clamp(margin,0,Mathf.Max(0,(b.height-1)*.5f));
            b=new Rect(b.xMin+mx,b.yMin+my,b.width-2*mx,b.height-2*my);
            if(fitViewport)
            {
                Vector2 size=new Vector2(Mathf.Min(preferredSize.x,b.width),Mathf.Min(preferredSize.y,b.height));
                if(size.x>0&&size.y>0&&menu.sizeDelta!=size)menu.sizeDelta=size;
            }
            if(anchor==null)return; // Centered dialogs retain their center anchor.
            Rect a=anchor.rect;
            Vector3 c0=root.InverseTransformPoint(anchor.TransformPoint(new Vector3(a.xMin,a.yMin,0)));
            Vector3 c1=root.InverseTransformPoint(anchor.TransformPoint(new Vector3(a.xMin,a.yMax,0)));
            Vector3 c2=root.InverseTransformPoint(anchor.TransformPoint(new Vector3(a.xMax,a.yMin,0)));
            Vector3 c3=root.InverseTransformPoint(anchor.TransformPoint(new Vector3(a.xMax,a.yMax,0)));
            float left=Mathf.Min(Mathf.Min(c0.x,c1.x),Mathf.Min(c2.x,c3.x));
            float right=Mathf.Max(Mathf.Max(c0.x,c1.x),Mathf.Max(c2.x,c3.x));
            float bottom=Mathf.Min(Mathf.Min(c0.y,c1.y),Mathf.Min(c2.y,c3.y));
            float top=Mathf.Max(Mathf.Max(c0.y,c1.y),Mathf.Max(c2.y,c3.y));
            float w=menu.rect.width,h=menu.rect.height,g=popupGap;
            int side=popupSide;
            float below=bottom-b.yMin,above=b.yMax-top;
            float toLeft=left-b.xMin,toRight=b.xMax-right;
            // Prefer the requested side. Flip only if it does not fit and the opposite has more room.
            if(popupFlip)
            {
                if(side==0&&below<h+g&&above>below)side=1;
                else if(side==1&&above<h+g&&below>above)side=0;
                else if(side==2&&toLeft<w+g&&toRight>toLeft)side=3;
                else if(side==3&&toRight<w+g&&toLeft>toRight)side=2;
            }
            float x=(left+right)*.5f,y=(bottom+top)*.5f;
            if(side==0)y=bottom-g-h*.5f;
            else if(side==1)y=top+g+h*.5f;
            else if(side==2)x=left-g-w*.5f;
            else x=right+g+w*.5f;
            if(side==0||side==1)
            {
                if(popupAlignment==1)x=left+w*.5f;
                else if(popupAlignment==2)x=right-w*.5f;
            }
            else
            {
                if(popupAlignment==1)y=top-h*.5f;
                else if(popupAlignment==2)y=bottom+h*.5f;
            }
            // Keep the complete rectangle in view when it fits. Oversized menus retain their
            // authored size and align to the left/top edge rather than being stretched.
            x=w<=b.width?Mathf.Clamp(x,b.xMin+w*.5f,b.xMax-w*.5f):b.xMin+w*.5f;
            y=h<=b.height?Mathf.Clamp(y,b.yMin+h*.5f,b.yMax-h*.5f):b.yMax-h*.5f;
            menu.anchoredPosition=new Vector2(x-b.center.x,y-b.center.y);
        }
        private void GateUnderlying(bool allow)
        {
            if(allow)
            {
                if(!gateHeld)return;
                gateHeld=false;
                if(parentDialog!=null&&!parentDialog.gameObject.activeSelf)return;
            }
            else if(!gateHeld)
            {
                gateHeld=true;
                for(int i=0;i<underlying.Length;i++)
                {
                    if(underlying[i]==null)continue;
                    underlyingInteractable[i]=underlying[i].interactable;
                    underlyingRaycasts[i]=underlying[i].blocksRaycasts;
                }
            }
            for(int i=0;i<underlying.Length;i++)
            {
                if(underlying[i]==null)continue;
                underlying[i].interactable=allow&&underlyingInteractable[i];
                underlying[i].blocksRaycasts=allow&&underlyingRaycasts[i];
            }
        }
        private void ApplyStable()
        {
            if(contents!=null&&dialog.gameObject.activeInHierarchy)contents.ResetScoped();
            GateUnderlying(!opened);
            dialog.alpha=backdrop.alpha=opened?1:0;
            dialog.interactable=backdrop.interactable=opened;
            dialog.blocksRaycasts=backdrop.blocksRaycasts=opened;
            backdrop.gameObject.SetActive(opened);dialog.gameObject.SetActive(opened);
        }
    }
}
