// SPDX-License-Identifier: MPL-2.0
using UnityEngine;
using UnityEngine.UI;
using UdonSharp;
using VRC.SDK3.Components;

namespace Armagan.AUI
{
    [UdonBehaviourSyncMode(BehaviourSyncMode.None)]
    public sealed class AuiVrcDisclosure : UdonSharpBehaviour
    {
        [HideInInspector] public Toggle header;
        [HideInInspector] public RectTransform body;
        [HideInInspector] public LayoutElement item;
        [HideInInspector] public CanvasGroup gate;
        [HideInInspector] public RectTransform measureRoot;
        [HideInInspector] public float naturalMin,naturalPreferred,naturalFlexible;
        [HideInInspector] public bool naturalInteractable,naturalRaycasts;
        [HideInInspector] public float duration=.18f;

        private bool moving,expanded;
        private bool Configured()=>header!=null&&body!=null&&item!=null&&gate!=null&&measureRoot!=null;
        private void RestoreLayout()
        {
            item.minHeight=naturalMin;item.preferredHeight=naturalPreferred;item.flexibleHeight=naturalFlexible;
        }
        private void Height(float height)
        {
            height=Mathf.Max(0,height);
            item.minHeight=height;item.preferredHeight=height;item.flexibleHeight=0;
        }
        private float Measure()
        {
            RestoreLayout();
            body.gameObject.SetActive(true);
            // Rebuild at the live allocated width; wrapped TMP and nested
            // layouts contribute their preferred height through ordinary uGUI.
            LayoutRebuilder.ForceRebuildLayoutImmediate(measureRoot);
            return Mathf.Max(0,LayoutUtility.GetPreferredHeight(body));
        }
        private void Settle()
        {
            if(!Configured())return;
            moving=false;expanded=header.isOn;
            RestoreLayout();
            gate.interactable=expanded&&naturalInteractable;
            gate.blocksRaycasts=expanded&&naturalRaycasts;
            body.gameObject.SetActive(expanded);
        }
 
        private bool started;
        private VRCTweenHandle tween,timer;
        [System.NonSerialized] public float animatedHeight;

        void Start(){started=true;Settle();}
        void OnEnable(){if(started)Settle();}
        void OnDisable(){Cancel();Settle();}
        void OnDestroy(){Cancel();}
        private void Cancel()
        {
            if(tween.IsActive)tween.Kill();
            if(timer.IsActive)timer.Kill();
        }
        public void Changed()
        {
            if(!Configured())return;
            if(!started){Settle();return;}
            if(!gameObject.activeInHierarchy||!enabled){Cancel();Settle();return;}
            bool open=header.isOn;
            if(open==expanded)return;
            float start=body.gameObject.activeSelf?(moving?animatedHeight:body.rect.height):0;
            Cancel();
            expanded=open;moving=true;
            gate.interactable=false;gate.blocksRaycasts=false;
            float end=open?Measure():0;
            animatedHeight=start;Height(start);
            if(Mathf.Abs(start-end)<.01f||duration<=0){Settle();return;}
            // SDK-native interpolation with a callback only while the height is
            // moving. A LayoutElement write requests Unity's own layout pass.
            tween=VRCTween.TweenFloat(start,end,duration,this,nameof(animatedHeight),nameof(ApplyHeight),VRCTweenEase.InOutQuad);
            timer=VRCTween.DelayedCall(this,nameof(Finish),duration);
        }
        public void ApplyHeight(){if(moving)Height(animatedHeight);}
        public void Finish(){if(moving){Cancel();Settle();}}
    }
}
