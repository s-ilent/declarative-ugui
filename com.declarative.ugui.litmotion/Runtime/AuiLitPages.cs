// SPDX-License-Identifier: MPL-2.0
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using LitMotion;

namespace DeclarativeUGUI.LitMotionBackend
{
    /// <summary>Event-driven page fades; no per-frame polling and no Animator.
    /// The two active page objects remain the same objects throughout navigation.</summary>
    [DisallowMultipleComponent]
    public sealed class AuiLitPages : MonoBehaviour
    {
        [HideInInspector] public CanvasGroup[] pages;
        [HideInInspector] public CanvasGroup[] ancestorPages;
        [HideInInspector] public AuiLitPages parentPages;
        [HideInInspector] public int parentPageIndex=-1;
        [HideInInspector] public AuiLitPresentation[] contents;
        [HideInInspector] public float[] contentEnterTime,contentExitTime;
        [HideInInspector] public Button[] tabs;
        [HideInInspector] public int historyCapacity;
        [HideInInspector] public Button[] backButtons,forwardButtons;
        private int[] history;
        private int historyCount,historyCursor;
        [HideInInspector] public Selectable[] initialFocus;
        private Selectable[] rememberedFocus;
        private bool focusPending,keepSelector;
        [HideInInspector] public TMPro.TMP_Dropdown selector;
        [HideInInspector] public CanvasGroup strip;
        [HideInInspector] public int defaultIndex;
        [HideInInspector] public float duration=.24f;
        [HideInInspector] public bool sequential;
        [HideInInspector] public float[] enterDuration,exitDuration,scaleFactor;
        [HideInInspector] public Vector2[] slideOffset;
        [HideInInspector] public int[] scaleOrigin;
        private float Factor(int i)=>scaleFactor!=null&&i>=0&&i<scaleFactor.Length?scaleFactor[i]:.94f;
        private int Origin(int i)=>scaleOrigin!=null&&i>=0&&i<scaleOrigin.Length?scaleOrigin[i]:-1;
        private Vector2 OriginOffset(RectTransform rect,int origin,float factor,Vector3 baseScale)
        {
            if(origin<0)return Vector2.zero;
            float x=origin==3||origin==5||origin==7?0f:origin==4||origin==6||origin==8?1f:.5f;
            float y=origin==1||origin==5||origin==6?1f:origin==2||origin==7||origin==8?0f:.5f;
            var point=Vector2.Scale(new Vector2(x,y)-rect.pivot,rect.rect.size);
            var delta=rect.localRotation*Vector3.Scale(new Vector3(point.x,point.y,0),baseScale)*(1-factor);
            return new Vector2(delta.x,delta.y);
        }
        private Vector2 Offset(int i)=>slideOffset!=null&&i>=0&&i<slideOffset.Length?slideOffset[i]:new Vector2(0,-16);
        [HideInInspector] public int[] enterEffect,exitEffect,enterEase,exitEase;
        private RectTransform outgoingRect,incomingRect;
        private Vector3 outgoingBaseScale,incomingBaseScale;
        private Vector2 outgoingBasePosition,incomingBasePosition;
        private int outgoingEffect,incomingEffect;

        private int current=-1, destination=-1;
        private bool moving;
        private MotionHandle outgoing,incoming,timer,outgoingScale,incomingScale,outgoingSlide,incomingSlide;

        void OnEnable()
        {
            if(!Configured())return;
            if(current<0)current=defaultIndex;
            ApplyStable();
        }

        void OnDisable()
        {
            Cancel();
            if(moving)current=destination;
            moving=false;focusPending=false;keepSelector=false;
            if(Configured()&&current>=0)ApplyStable();
        }

        void OnDestroy(){Cancel();}

        bool Configured()=>strip!=null&&pages!=null&&tabs!=null&&(selector!=null||pages.Length==tabs.Length)&&defaultIndex>=0&&defaultIndex<pages.Length;
        void Cancel(){timer.TryCancel();CancelPair();}

        private bool AncestorsAllowNavigation()
        {
            if(ancestorPages==null)return true;
            for(int i=0;i<ancestorPages.Length;i++)
            {
                var gate=ancestorPages[i];
                if(gate==null||!gate.gameObject.activeInHierarchy||!gate.interactable||!gate.blocksRaycasts)return false;
            }
            return true;
        }

        public void SelectPage(int index)
        {
            if(selector==null)return;
            if(moving||!AncestorsAllowNavigation()){selector.SetValueWithoutNotify(moving?destination:current>=0?current:defaultIndex);return;}
            Request(index);
        }

        // Visit history is local to this group and survives ancestor deactivation.
        // Mutate only after a request passes the same gates as normal navigation.
        private void EnsureHistory()
        {
            if(historyCapacity<2||historyCapacity>64||history!=null)return;
            history=new int[historyCapacity];history[0]=current;
            historyCount=1;historyCursor=0;
        }
        private void UpdateHistoryButtons()
        {
            bool back=!moving&&history!=null&&historyCursor>0;
            bool forward=!moving&&history!=null&&historyCursor+1<historyCount;
            if(backButtons!=null)for(int i=0;i<backButtons.Length;i++)
                if(backButtons[i]!=null)backButtons[i].interactable=back;
            if(forwardButtons!=null)for(int i=0;i<forwardButtons.Length;i++)
                if(forwardButtons[i]!=null)forwardButtons[i].interactable=forward;
        }
        public void Back()
        {
            if(history!=null&&historyCursor>0)Navigate(history[historyCursor-1],-1);
        }
        public void Forward()
        {
            if(history!=null&&historyCursor+1<historyCount)Navigate(history[historyCursor+1],1);
        }
        private void RecordVisit(int index,int traversal)
        {
            EnsureHistory();
            if(history==null)return;
            if(traversal!=0){historyCursor+=traversal;return;}
            // A new visit after Back discards the forward branch. At capacity,
            // evict the oldest entry, retaining the newest history.
            historyCount=historyCursor+1;
            if(historyCount==history.Length)
            {
                for(int i=1;i<historyCount;i++)history[i-1]=history[i];
                historyCount--;
            }
            historyCursor=historyCount;
            history[historyCount++]=index;
        }

        public void Request(int index)=>Navigate(index,0);
        private void Navigate(int index,int traversal)
        {
            if(!isActiveAndEnabled||!Configured()||!AncestorsAllowNavigation()||moving||index<0||index>=pages.Length)return;
            if(current<0){current=defaultIndex;ApplyStable();}
            if(index==current)return;
            RecordVisit(index,traversal);

            CaptureFocus();
            destination=index;moving=true;
            UpdateHistoryButtons();
            strip.interactable=false;strip.blocksRaycasts=false;
            for(int i=0;i<pages.Length;i++)
            {
                if(selector==null)tabs[i].interactable=false;
                pages[i].interactable=false;pages[i].blocksRaycasts=false;
            }
            BeginPair(false);
        }

        // Explicit controller action only. Authored tab/select/history controls retain
        // their input gates. A sequential transition has a different ownership schedule.
        public void Reverse()
        {
            if(!moving||sequential||!isActiveAndEnabled||!AncestorsAllowNavigation())return;
            if(outgoingRect==null||incomingRect==null)return;
            timer.TryCancel();
            CancelPairMotion();
            RecordVisit(current,0);
            int previous=current;current=destination;destination=previous;
            BeginPair(true);
        }

        private void BeginPair(bool reversing)
        {
            var from=pages[current];var to=pages[destination];
            if(!reversing)to.alpha=0;
            to.gameObject.SetActive(true);
            float fallback=Mathf.Max(.04f,duration)*(sequential?.5f:1f);
            float exit=Seconds(exitDuration,current,fallback),enter=Seconds(enterDuration,destination,fallback);
            float childExit=ContentTime(contentExitTime,current),childEnter=ContentTime(contentEnterTime,destination);
            float outgoingTime=childExit+exit;
            float delay=sequential?outgoingTime:0,total=Mathf.Max(outgoingTime,delay+Mathf.Max(enter,childEnter));
            // Reduced-motion import has explicit zero durations for the entire view.
            // Complete synchronously without creating zero-duration tweens or timers.
            if(total<=0){Finish();return;}
            var fromContent=Content(current);var toContent=Content(destination);
            if(fromContent!=null)fromContent.BeginScopedExit();
            if(toContent!=null)
            {
                if(reversing)toContent.RetargetScopedEnter(delay,enter);
                else toContent.BeginScopedEnter(delay);
            }
            var outEase=EaseFor(Setting(exitEase,current));var inEase=EaseFor(Setting(enterEase,destination));
            AnimatePair((RectTransform)from.transform,(RectTransform)to.transform,exit,enter,childExit,delay,outEase,inEase,reversing);
            outgoing=LMotion.Create(from.alpha,0f,exit).WithEase(outEase).WithDelay(childExit).Bind(from,(value,g)=>g.alpha=value);
            incoming=LMotion.Create(to.alpha,1f,enter).WithEase(inEase).WithDelay(delay).Bind(to,(value,g)=>g.alpha=value);
            timer=LMotion.Create(0f,1f,total).WithOnComplete(Finish).RunWithoutBinding();
        }

        private AuiLitPresentation Content(int index)=>contents!=null&&index>=0&&index<contents.Length?contents[index]:null;
        private float ContentTime(float[] values,int index)=>values!=null&&index>=0&&index<values.Length?Mathf.Max(0,values[index]):0;
        private float Seconds(float[] values,int index,float fallback)
            =>values!=null&&index>=0&&index<values.Length&&values[index]>=0?values[index]:fallback;
        private int Setting(int[] values,int index)=>values!=null&&index<values.Length?values[index]:0;
        private Ease EaseFor(int value)=>value==1?Ease.InQuad:value==2?Ease.OutQuad:value==3?Ease.InOutQuad:value==4?Ease.InCubic:value==5?Ease.OutCubic:value==6?Ease.InOutCubic:value==7?Ease.InQuart:value==8?Ease.OutQuart:value==9?Ease.InOutQuart:value==10?Ease.InSine:value==11?Ease.OutSine:value==12?Ease.InOutSine:Ease.Linear;
        private MotionHandle Scale(RectTransform rect,Vector3 target,float time,float delay,Ease ease)
            =>LMotion.Create(rect.localScale,target,time).WithEase(ease).WithDelay(delay).Bind(rect,(v,t)=>t.localScale=v);
        private MotionHandle Slide(RectTransform rect,Vector2 target,float time,float delay,Ease ease)
            =>LMotion.Create(rect.anchoredPosition,target,time).WithEase(ease).WithDelay(delay).Bind(rect,(v,t)=>t.anchoredPosition=v);
        private void AnimatePair(RectTransform from,RectTransform to,float exit,float enter,float exitDelay,float delay,Ease outEase,Ease inEase,bool reversing)
        {
            int previousOutgoing=outgoingEffect,previousIncoming=incomingEffect;
            if(reversing)
            {
                // Stop the obsolete tracks without restoring their settled transforms.
                // Both pages already have live poses; swap their captured baselines.
                Vector3 scale=outgoingBaseScale;outgoingBaseScale=incomingBaseScale;incomingBaseScale=scale;
                Vector2 position=outgoingBasePosition;outgoingBasePosition=incomingBasePosition;incomingBasePosition=position;
            }
            else
            {
                outgoingBaseScale=from.localScale;incomingBaseScale=to.localScale;
                outgoingBasePosition=from.anchoredPosition;incomingBasePosition=to.anchoredPosition;
            }
            outgoingRect=from;incomingRect=to;
            outgoingEffect=Setting(exitEffect,current);incomingEffect=Setting(enterEffect,destination);
            var outOffset=(outgoingEffect&2)!=0?Offset(current):Vector2.zero;
            var inOffset=(incomingEffect&2)!=0?Offset(destination):Vector2.zero;
            int outOrigin=Origin(current),inOrigin=Origin(destination);
            if((outgoingEffect&1)!=0&&outOrigin>=0)
            {
                outOffset+=OriginOffset(from,outOrigin,Factor(current),outgoingBaseScale);
                outgoingEffect|=2;
            }
            if((incomingEffect&1)!=0&&inOrigin>=0)
            {
                inOffset+=OriginOffset(to,inOrigin,Factor(destination),incomingBaseScale);
                incomingEffect|=2;
            }
            // The new exit can omit a channel previously animated by entry.
            // Retain ownership long enough to recover that channel to its baseline.
            float outFactor=(outgoingEffect&1)!=0?Factor(current):1f;
            float inFactor=(incomingEffect&1)!=0?Factor(destination):1f;
            if(reversing){outgoingEffect|=previousIncoming;incomingEffect|=previousOutgoing;}
            if((outgoingEffect&1)!=0)
                outgoingScale=Scale(from,outgoingBaseScale*outFactor,exit,exitDelay,outEase);
            if((incomingEffect&1)!=0)
            {
                if(!reversing)to.localScale=incomingBaseScale*inFactor;
                incomingScale=Scale(to,incomingBaseScale,enter,delay,inEase);
            }
            if((outgoingEffect&2)!=0)
                outgoingSlide=Slide(from,outgoingBasePosition+outOffset,exit,exitDelay,outEase);
            if((incomingEffect&2)!=0)
            {
                if(!reversing)to.anchoredPosition=incomingBasePosition+inOffset;
                incomingSlide=Slide(to,incomingBasePosition,enter,delay,inEase);
            }
        }
        private void CancelPairMotion()
        {
            outgoing.TryCancel();incoming.TryCancel();outgoingScale.TryCancel();incomingScale.TryCancel();outgoingSlide.TryCancel();incomingSlide.TryCancel();
        }
        private void CancelPair()
        {
            CancelPairMotion();
            if(outgoingRect!=null)
            {
                if((outgoingEffect&1)!=0)outgoingRect.localScale=outgoingBaseScale;
                if((outgoingEffect&2)!=0)outgoingRect.anchoredPosition=outgoingBasePosition;
            }
            if(incomingRect!=null)
            {
                if((incomingEffect&1)!=0)incomingRect.localScale=incomingBaseScale;
                if((incomingEffect&2)!=0)incomingRect.anchoredPosition=incomingBasePosition;
            }
            outgoingRect=null;incomingRect=null;outgoingEffect=incomingEffect=0;
        }

        private void Finish()
        {
            if(!moving)return;
            // Snap the final pose regardless of scheduler ordering.
            CancelPair();
            current=destination;moving=false;
            ApplyStable();RestoreFocus();
        }

        public void RememberFocus(int page,Selectable item)
        {
            if(!Configured()||page<0||page>=pages.Length||page!=current||moving||
                !AuiLitFocusRelay.Eligible(item)||!AuiLitFocusRelay.Inside(item.gameObject,pages[page].transform))return;
            if(rememberedFocus==null||rememberedFocus.Length!=pages.Length)rememberedFocus=new Selectable[pages.Length];
            rememberedFocus[page]=item;
            if(parentPages!=null)parentPages.RememberFocus(parentPageIndex,item);
        }
        private bool IsHistoryButton(GameObject item)
        {
            if(item==null)return false;
            if(backButtons!=null)foreach(var button in backButtons)
                if(button!=null&&button.gameObject==item)return true;
            if(forwardButtons!=null)foreach(var button in forwardButtons)
                if(button!=null&&button.gameObject==item)return true;
            return false;
        }
        private void CaptureFocus()
        {
            focusPending=false;keepSelector=false;
            var events=EventSystem.current;
            if(events==null)return;
            var selected=events.currentSelectedGameObject;
            if(AuiLitFocusRelay.Inside(selected,pages[current].transform))
            {
                RememberFocus(current,selected.GetComponent<Selectable>());
                focusPending=true;events.SetSelectedGameObject(null);
            }
            else if(AuiLitFocusRelay.Inside(selected,strip.transform)||IsHistoryButton(selected))
            {
                focusPending=true;keepSelector=selector!=null&&AuiLitFocusRelay.Inside(selected,strip.transform);
                // The dropdown owns its cloned item's selection until Hide has finished.
                if(!keepSelector)events.SetSelectedGameObject(null);
            }
        }
        private void RestoreFocus()
        {
            bool pending=focusPending,preferSelector=keepSelector;
            focusPending=false;keepSelector=false;
            var events=EventSystem.current;
            if(!pending||events==null)return;
            var selected=events.currentSelectedGameObject;
            if(selected!=null)
            {
                // Another control or a dropdown item may have claimed focus in the meantime.
                if(!AuiLitFocusRelay.Inside(selected,transform))return;
                if(AuiLitFocusRelay.Eligible(selected.GetComponent<Selectable>()))return;
                if(preferSelector&&selector!=null&&selector.IsExpanded)return;
            }
            if(!CanvasUpdateRegistry.IsRebuildingLayout())Canvas.ForceUpdateCanvases();
            Selectable target=preferSelector?selector:null;
            if(!AuiLitFocusRelay.Eligible(target)&&rememberedFocus!=null&&current<rememberedFocus.Length)
                target=rememberedFocus[current];
            if(!AuiLitFocusRelay.Eligible(target)&&initialFocus!=null&&current<initialFocus.Length)
                target=initialFocus[current];
            if(!AuiLitFocusRelay.Eligible(target))target=AuiLitFocusRelay.First(pages[current].transform);
            if(target==null)target=AuiLitFocusRelay.First(strip.transform);
            events.SetSelectedGameObject(target!=null?target.gameObject:null);
        }

        private void ApplyStable()
        {
            for(int i=0;i<pages.Length;i++)
            {
                bool visible=i==current;
                var content=Content(i);
                if(content!=null&&pages[i].gameObject.activeInHierarchy)content.ResetScoped();
                pages[i].alpha=visible?1:0;
                pages[i].interactable=visible;pages[i].blocksRaycasts=visible;
                pages[i].gameObject.SetActive(visible);
                if(selector==null)tabs[i].interactable=!visible;
            }
            if(selector!=null)selector.SetValueWithoutNotify(current);
            strip.interactable=true;strip.blocksRaycasts=true;
            EnsureHistory();UpdateHistoryButtons();
        }
    }
}
