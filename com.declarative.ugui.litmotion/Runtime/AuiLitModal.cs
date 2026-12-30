// SPDX-License-Identifier: MPL-2.0
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using LitMotion;

namespace DeclarativeUGUI.LitMotionBackend
{
    /// <summary>One overlay surface per driver, with no Update loop or idle tween.</summary>
    public sealed class AuiLitModal : MonoBehaviour
    {
        [HideInInspector] public CanvasGroup dialog,backdrop;
        [HideInInspector] public AuiLitPresentation contents;
        [HideInInspector] public float contentEnterTime,contentExitTime;
        [HideInInspector] public CanvasGroup[] underlying;
        [HideInInspector] public bool[] underlyingInteractable,underlyingRaycasts;
        [HideInInspector] public bool startOpen;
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
        [HideInInspector] public GameObject focusTrigger;
        [HideInInspector] public Selectable initialFocus;
        [HideInInspector] public Selectable[] focusItems;
        [HideInInspector] public bool dismissable=true;
        private bool gateHeld;

        private bool initialized,opened,moving,destination;
        private MotionHandle dialogFade,backdropFade,timer,scaleTween,slideTween;
        private GameObject returnFocus;
        private bool ownsFocus;

        void OnEnable(){Initialize();}
        void OnDisable()
        {
            Cancel();
            ClearDialogFocus();
            if(cascade)opened=false;
            else if(moving)opened=destination;
            moving=false;
            if(initialized&&Configured())ApplyStable();
            ownsFocus=false;returnFocus=null;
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
        private void CancelMotion(){timer.TryCancel();dialogFade.TryCancel();backdropFade.TryCancel();scaleTween.TryCancel();slideTween.TryCancel();}
        private void Cancel(){CancelMotion();RestorePose();}

        // Fixed dialogs keep the same owner and context while reversing.
        // Scoped child tracks retarget in place along with the parent.
        private bool CanReverse()=>!cascade&&!fitViewport&&popupAnchor==null&&
            (popupAnchors==null||popupAnchors.Length==0)&&
            (textTargets==null||textTargets.Length==0);
        public void Open(){Request(true,null);}
        public void Close(){Request(false,null);}
        public void Dismiss(){if(dismissable&&StableForFocus())Close();}
        public bool CancelFrom(GameObject source)
        {
            if(!dismissable||!StableForFocus()||!AuiLitFocusRelay.Inside(source,dialog.transform))return false;
            Close();return true;
        }
        private bool StableForFocus()=>isActiveAndEnabled&&initialized&&opened&&!moving&&dialog!=null&&dialog.interactable&&dialog.gameObject.activeInHierarchy;
        public bool MoveFocus(Selectable source,MoveDirection direction)
        {
            if(!StableForFocus()||direction==MoveDirection.None)return false;
            var events=EventSystem.current;
            if(events==null||!AuiLitFocusRelay.Inside(events.currentSelectedGameObject,dialog.transform))return false;
            var items=focusItems??dialog.GetComponentsInChildren<Selectable>(true);
            var next=AuiLitFocusRelay.Next(source,dialog.transform,items,direction);
            if(next!=null)events.SetSelectedGameObject(next.gameObject);
            return true; // Consume even at a dead end; never escape the active surface.
        }
        public void OpenFrom(GameObject source)
        {
            if(source==null||!source.activeInHierarchy||!source.transform.IsChildOf(transform))return;
            var control=source.GetComponent<Selectable>();
            if(control==null||!control.isActiveAndEnabled||!control.IsInteractable())return;
            Request(true,source);
        }

        private void Request(bool show,GameObject source)
        {
            if(!isActiveAndEnabled||!Configured())return;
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
                var anchor=popupAnchor;
                if(popupAnchors!=null&&popupAnchors.Length>0)
                {
                    if(source==null&&popupAnchors.Length!=1)return;
                    anchor=source==null?popupAnchors[0]:source.transform as RectTransform;
                    bool allowed=false;
                    foreach(var candidate in popupAnchors)if(candidate==anchor){allowed=true;break;}
                    if(!allowed||!ValidAnchor(anchor))return;
                }
                else if(anchor!=null&&!anchor.gameObject.activeInHierarchy)return;
                if(textTargets!=null&&textTargets.Length>0)
                {
                    var actual=source!=null?source:focusTrigger;
                    int row=-1;
                    if(contextOpeners!=null)
                        for(int i=0;i<contextOpeners.Length;i++)
                            if(contextOpeners[i]!=null&&contextOpeners[i].gameObject==actual){row=i;break;}
                    if(!ApplyContext(row))return;
                }
                activeAnchor=anchor;PositionPopup(anchor);CaptureFocus(source);
                if(cascade){backdrop.transform.SetAsLastSibling();dialog.transform.SetAsLastSibling();}
            }
            else if(!show)ClearDialogFocus();
            destination=show;moving=true;
            GateUnderlying(false);
            dialog.interactable=false;backdrop.interactable=false;
            // The dimmer remains a raycast shield until the last closing frame.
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
                dialogFade=LMotion.Create(dialog.alpha,alpha,seconds).WithEase(ease).WithDelay(delay).Bind(dialog,(value,g)=>g.alpha=value);
                backdropFade=LMotion.Create(backdrop.alpha,alpha,seconds).WithEase(ease).WithDelay(delay).Bind(backdrop,(value,g)=>g.alpha=value);
            }
            else if(show)dialog.alpha=backdrop.alpha=1;
            timer=LMotion.Create(0f,1f,total).WithOnComplete(Finish).RunWithoutBinding();
        }

        private Ease EaseFor(int e)=>e==1?Ease.InQuad:e==2?Ease.OutQuad:e==3?Ease.InOutQuad:e==4?Ease.InCubic:e==5?Ease.OutCubic:e==6?Ease.InOutCubic:e==7?Ease.InQuart:e==8?Ease.OutQuart:e==9?Ease.InOutQuart:e==10?Ease.InSine:e==11?Ease.OutSine:e==12?Ease.InOutSine:Ease.Linear;

        private Vector2 OriginOffset(RectTransform rect,int origin,float factor,Vector3 baseScale)
        {
            if(origin<0)return Vector2.zero;
            float x=origin==3||origin==5||origin==7?0f:origin==4||origin==6||origin==8?1f:.5f;
            float y=origin==1||origin==5||origin==6?1f:origin==2||origin==7||origin==8?0f:.5f;
            var point=Vector2.Scale(new Vector2(x,y)-rect.pivot,rect.rect.size);
            var delta=rect.localRotation*Vector3.Scale(new Vector3(point.x,point.y,0),baseScale)*(1-factor);
            return new Vector2(delta.x,delta.y);
        }
        private void AnimatePose(bool show,int effect,float seconds,float delay,Ease ease,bool reversing)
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
                scaleTween=LMotion.Create(rect.localScale,to,seconds).WithEase(ease).WithDelay(delay).Bind(rect,(value,t)=>t.localScale=value);
            }
            if((poseEffect&2)!=0)
            {
                var hiddenPosition=settledPosition+hiddenOffset;
                if(show&&!reversing)rect.anchoredPosition=hiddenPosition;
                var to=show?settledPosition:hiddenPosition;
                slideTween=LMotion.Create(rect.anchoredPosition,to,seconds).WithEase(ease).WithDelay(delay).Bind(rect,(value,t)=>t.anchoredPosition=value);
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
        private void Finish()
        {
            if(!moving)return;
            dialogFade.TryCancel();backdropFade.TryCancel();scaleTween.TryCancel();slideTween.TryCancel();RestorePose();
            opened=destination;moving=false;ApplyStable();
            if(opened)RefreshPlacement();else activeAnchor=null;
            if(opened)FocusDialog();else RestoreFocus();
        }
        private bool CanOpen()
        {
            if(parentDialog!=null&&(!parentDialog.gameObject.activeInHierarchy||!parentDialog.interactable))return false;
            if(peerDialogs!=null)
                foreach(var peer in peerDialogs)
                    if(peer!=null&&peer.gameObject.activeSelf)return false;
            return true;
        }
        private void CaptureFocus(GameObject source)
        {
            var events=EventSystem.current;
            if(events==null)return;
            var selected=events.currentSelectedGameObject;
            ownsFocus=selected==null||AuiLitFocusRelay.Inside(selected,transform);
            if(!ownsFocus)return;
            var trigger=source!=null?source:(focusTrigger!=null?focusTrigger:(popupAnchor!=null?popupAnchor.gameObject:null));
            returnFocus=trigger!=null?trigger:selected;
            events.SetSelectedGameObject(null);
        }
        private void ClearDialogFocus()
        {
            var events=EventSystem.current;
            if(events==null||dialog==null||backdrop==null)return;
            var selected=events.currentSelectedGameObject;
            if(AuiLitFocusRelay.Inside(selected,dialog.transform)||AuiLitFocusRelay.Inside(selected,backdrop.transform))
            {
                ownsFocus=true;
                events.SetSelectedGameObject(null);
            }
        }
        private void FocusDialog()
        {
            var events=EventSystem.current;
            if(!ownsFocus||events==null||events.currentSelectedGameObject!=null)return;
            if(!CanvasUpdateRegistry.IsRebuildingLayout())Canvas.ForceUpdateCanvases();
            var target=AuiLitFocusRelay.Eligible(initialFocus)&&AuiLitFocusRelay.Inside(initialFocus.gameObject,dialog.transform)
                ?initialFocus:AuiLitFocusRelay.First(dialog.transform);
            if(target!=null)events.SetSelectedGameObject(target.gameObject);
            else if(dismissable&&dialog.GetComponent<AuiLitFocusRelay>()!=null)events.SetSelectedGameObject(dialog.gameObject);
        }
        private void RestoreFocus()
        {
            if(!ownsFocus)return;
            ownsFocus=false;
            var events=EventSystem.current;
            if(events!=null&&events.currentSelectedGameObject==null)
            {
                var scope=parentDialog!=null?parentDialog.transform:transform;
                var item=returnFocus!=null?returnFocus.GetComponent<Selectable>():null;
                if(!AuiLitFocusRelay.Eligible(item)||!AuiLitFocusRelay.Inside(item.gameObject,scope))
                    item=AuiLitFocusRelay.First(scope);
                if(item!=null)events.SetSelectedGameObject(item.gameObject);
                else if(parentDialog!=null&&parentDialog.interactable&&parentDialog.GetComponent<AuiLitFocusRelay>()!=null)
                    events.SetSelectedGameObject(parentDialog.gameObject);
            }
            returnFocus=null;
        }
        // Called only when opening, after the native layout has settled.
        // Work in view-local units, not screen coordinates (also works on world canvases).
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
        private bool ValidAnchor(RectTransform anchor)
        {
            if(anchor==null||!anchor.gameObject.activeInHierarchy)return false;
            var control=anchor.GetComponent<Selectable>();
            return control!=null&&control.isActiveAndEnabled&&control.IsInteractable();
        }
        // Resize events arrive on the view RectTransform, not on the animation target.
        // An in-flight animation completes against its original pose before remeasurement.
        void OnRectTransformDimensionsChange(){RefreshPlacement();}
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
                // A parent disabled before its child must not be re-enabled by that child.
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
