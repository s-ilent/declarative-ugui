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
        [HideInInspector] public Button[] tabs;
        [HideInInspector] public Selectable[] initialFocus;
        private Selectable[] rememberedFocus;
        private bool focusPending,keepSelector;
        [HideInInspector] public TMPro.TMP_Dropdown selector;
        [HideInInspector] public CanvasGroup strip;
        [HideInInspector] public int defaultIndex;
        [HideInInspector] public float duration=.24f;
        [HideInInspector] public bool sequential;

        private int current=-1, destination=-1;
        private bool moving;
        private MotionHandle outgoing,incoming,timer;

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
        void Cancel(){timer.TryCancel();outgoing.TryCancel();incoming.TryCancel();}

        public void SelectPage(int index)
        {
            if(selector==null)return;
            if(moving){selector.SetValueWithoutNotify(destination);return;}
            Request(index);
        }

        public void Request(int index)
        {
            if(!isActiveAndEnabled||!Configured()||moving||index<0||index>=pages.Length)return;
            if(current<0){current=defaultIndex;ApplyStable();}
            if(index==current)return;

            CaptureFocus();
            destination=index;moving=true;
            strip.interactable=false;strip.blocksRaycasts=false;
            for(int i=0;i<pages.Length;i++)
            {
                if(selector==null)tabs[i].interactable=false;
                pages[i].interactable=false;pages[i].blocksRaycasts=false;
            }
            var from=pages[current];var to=pages[destination];
            to.alpha=0;to.gameObject.SetActive(true);
            float total=Mathf.Max(.04f,duration), span=sequential?total*.5f:total;
            outgoing=LMotion.Create(from.alpha,0f,span).Bind(from,(value,g)=>g.alpha=value);
            incoming=LMotion.Create(0f,1f,span).WithDelay(sequential?span:0).Bind(to,(value,g)=>g.alpha=value);
            timer=LMotion.Create(0f,1f,total).WithOnComplete(Finish).RunWithoutBinding();
        }

        private void Finish()
        {
            if(!moving)return;
            // Snap the final pose regardless of scheduler ordering.
            outgoing.TryCancel();incoming.TryCancel();
            current=destination;moving=false;
            ApplyStable();RestoreFocus();
        }

        public void RememberFocus(int page,Selectable item)
        {
            if(!Configured()||page<0||page>=pages.Length||page!=current||moving||
                !AuiLitFocusRelay.Eligible(item)||!AuiLitFocusRelay.Inside(item.gameObject,pages[page].transform))return;
            if(rememberedFocus==null||rememberedFocus.Length!=pages.Length)rememberedFocus=new Selectable[pages.Length];
            rememberedFocus[page]=item;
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
            else if(AuiLitFocusRelay.Inside(selected,strip.transform))
            {
                focusPending=true;keepSelector=selector!=null;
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
                pages[i].alpha=visible?1:0;
                pages[i].interactable=visible;pages[i].blocksRaycasts=visible;
                pages[i].gameObject.SetActive(visible);
                if(selector==null)tabs[i].interactable=!visible;
            }
            if(selector!=null)selector.SetValueWithoutNotify(current);
            strip.interactable=true;strip.blocksRaycasts=true;
        }
    }
}
