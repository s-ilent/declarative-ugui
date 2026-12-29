// SPDX-License-Identifier: MPL-2.0
using UnityEngine;
using UnityEngine.UI;
using UdonSharp;
using VRC.SDK3.Components;

namespace Armagan.AUI
{
    /// <summary>Local, event-driven page navigation using SDK-native tweens.
    /// No per-frame Udon interpolation, polling, or network synchronization.</summary>
    [UdonBehaviourSyncMode(BehaviourSyncMode.None)]
    public sealed class AuiVrcPages : UdonSharpBehaviour
    {
        [HideInInspector] public CanvasGroup[] pages;
        [HideInInspector] public Button[] tabs;
        [HideInInspector] public TMPro.TMP_Dropdown selector;
        [HideInInspector] public CanvasGroup strip;
        [HideInInspector] public int defaultIndex;
        [HideInInspector] public float duration=.24f;
        [HideInInspector] public bool sequential;

        private int current=-1, destination=-1;
        private bool moving,started;
        private VRCTweenHandle outgoing,incoming,timer;

        void Start(){started=true;Initialize();}
        void OnEnable(){if(started)Initialize();}
        void OnDisable()
        {
            Cancel();
            if(moving)current=destination;
            moving=false;
            if(Configured()&&current>=0)ApplyStable();
        }
        void OnDestroy(){Cancel();}
        private bool Configured()=>strip!=null&&pages!=null&&tabs!=null&&(selector!=null||pages.Length==tabs.Length)&&defaultIndex>=0&&defaultIndex<pages.Length;
        private void Initialize()
        {
            if(!Configured())return;
            if(current<0)current=defaultIndex;
            ApplyStable();
        }
        private void Kill(VRCTweenHandle handle){if(handle.IsActive)handle.Kill();}
        private void Cancel(){Kill(timer);Kill(outgoing);Kill(incoming);}

        public void SelectPage()
        {
            if(selector==null)return;
            if(moving){selector.SetValueWithoutNotify(destination);return;}
            Request(selector.value);
        }

        public void Page0(){Request(0);}
        public void Page1(){Request(1);}
        public void Page2(){Request(2);}
        public void Page3(){Request(3);}
        public void Page4(){Request(4);}
        public void Page5(){Request(5);}
        public void Page6(){Request(6);}
        public void Page7(){Request(7);}

        private void Request(int index)
        {
            if(!gameObject.activeInHierarchy||!enabled||!Configured()||moving||index<0||index>=pages.Length)return;
            if(current<0)Initialize();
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
            float total=Mathf.Max(.04f,duration),span=sequential?total*.5f:total;
            outgoing=from.TweenFade(0,span,VRCTweenEase.Linear);
            incoming=to.TweenFade(1,span,VRCTweenEase.Linear).SetDelay(sequential?span:0);
            timer=VRCTween.DelayedCall(this,nameof(Finish),total);
        }

        // Called by VRCTween only while a transition is pending.
        public void Finish()
        {
            if(!moving)return;
            Kill(outgoing);Kill(incoming);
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
