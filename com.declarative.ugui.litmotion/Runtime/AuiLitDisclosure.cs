// SPDX-License-Identifier: MPL-2.0
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using LitMotion;

namespace DeclarativeUGUI.LitMotionBackend
{
    [DisallowMultipleComponent]
    public sealed class AuiLitDisclosure : MonoBehaviour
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

        private MotionHandle tween;
        private float animatedHeight;

        void OnEnable(){Settle();}
        void OnDisable(){Cancel();Settle();}
        void OnDestroy(){Cancel();}
        private void Cancel(){tween.TryCancel();}
        public void Changed(bool value)
        {
            if(!Configured())return;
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
            // Avoid leaving a selected control in a now-gated collapsing body.
            if(!open&&EventSystem.current!=null)
            {
                var selected=EventSystem.current.currentSelectedGameObject;
                if(selected!=null&&selected.transform.IsChildOf(body))
                    EventSystem.current.SetSelectedGameObject(header.IsInteractable()?header.gameObject:null);
            }
            tween=LMotion.Create(start,end,duration).WithEase(Ease.InOutQuad).WithOnComplete(Settle)
                .Bind(this,(height,owner)=>{owner.animatedHeight=height;owner.Height(height);});
        }
    }
}
