// SPDX-License-Identifier: MPL-2.0
using UnityEngine;
using UnityEngine.UI;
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
            moving=false;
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
            ApplyStable();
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
