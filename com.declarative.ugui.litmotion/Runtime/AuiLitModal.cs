// SPDX-License-Identifier: MPL-2.0
using UnityEngine;
using LitMotion;

namespace DeclarativeUGUI.LitMotionBackend
{
    /// <summary>One modal per view, with no Update loop or idle tween.</summary>
    [DisallowMultipleComponent]
    public sealed class AuiLitModal : MonoBehaviour
    {
        [HideInInspector] public CanvasGroup dialog,backdrop;
        [HideInInspector] public CanvasGroup[] underlying;
        [HideInInspector] public bool[] underlyingInteractable,underlyingRaycasts;
        [HideInInspector] public bool startOpen;
        [HideInInspector] public float duration=.18f;

        private bool initialized,opened,moving,destination;
        private MotionHandle dialogFade,backdropFade,timer;

        void OnEnable(){Initialize();}
        void OnDisable()
        {
            Cancel();
            if(moving)opened=destination;
            moving=false;
            if(initialized&&Configured())ApplyStable();
        }
        void OnDestroy(){Cancel();}

        private bool Configured()=>dialog!=null&&backdrop!=null&&underlying!=null&&underlyingInteractable!=null&&underlyingRaycasts!=null&&underlying.Length==underlyingInteractable.Length&&underlying.Length==underlyingRaycasts.Length;
        private void Initialize()
        {
            if(!Configured())return;
            if(!initialized){opened=startOpen;initialized=true;}
            ApplyStable();
        }
        private void Cancel(){timer.TryCancel();dialogFade.TryCancel();backdropFade.TryCancel();}
        public void Open(){Request(true);}
        public void Close(){Request(false);}

        private void Request(bool show)
        {
            if(!isActiveAndEnabled||!Configured()||moving)return;
            if(!initialized)Initialize();
            if(show==opened)return;
            destination=show;moving=true;
            GateUnderlying(false);
            dialog.interactable=false;backdrop.interactable=false;
            // The dimmer remains a raycast shield until the last closing frame.
            dialog.blocksRaycasts=true;backdrop.blocksRaycasts=true;
            backdrop.gameObject.SetActive(true);dialog.gameObject.SetActive(true);
            float seconds=Mathf.Max(.04f,duration),alpha=show?1:0;
            dialogFade=LMotion.Create(dialog.alpha,alpha,seconds).Bind(dialog,(value,g)=>g.alpha=value);
            backdropFade=LMotion.Create(backdrop.alpha,alpha,seconds).Bind(backdrop,(value,g)=>g.alpha=value);
            timer=LMotion.Create(0f,1f,seconds).WithOnComplete(Finish).RunWithoutBinding();
        }

        private void Finish()
        {
            if(!moving)return;
            dialogFade.TryCancel();backdropFade.TryCancel();
            opened=destination;moving=false;ApplyStable();
        }
        private void GateUnderlying(bool allow)
        {
            for(int i=0;i<underlying.Length;i++)
            {
                if(underlying[i]==null)continue;
                underlying[i].interactable=allow&&underlyingInteractable[i];
                underlying[i].blocksRaycasts=allow&&underlyingRaycasts[i];
            }
        }
        private void ApplyStable()
        {
            GateUnderlying(!opened);
            dialog.alpha=backdrop.alpha=opened?1:0;
            dialog.interactable=backdrop.interactable=opened;
            dialog.blocksRaycasts=backdrop.blocksRaycasts=opened;
            backdrop.gameObject.SetActive(opened);dialog.gameObject.SetActive(opened);
        }
    }
}
