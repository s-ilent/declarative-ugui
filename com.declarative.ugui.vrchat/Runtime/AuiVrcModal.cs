// SPDX-License-Identifier: MPL-2.0
using UnityEngine;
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
        [HideInInspector] public CanvasGroup[] underlying;
        [HideInInspector] public bool[] underlyingInteractable,underlyingRaycasts;
        [HideInInspector] public bool startOpen;
        [HideInInspector] public float duration=.18f;

        private bool initialized,opened,moving,destination,started;
        private VRCTweenHandle dialogFade,backdropFade,timer;

        void Start(){started=true;Initialize();}
        void OnEnable(){if(started)Initialize();}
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
        private void Kill(VRCTweenHandle handle){if(handle.IsActive)handle.Kill();}
        private void Cancel(){Kill(timer);Kill(dialogFade);Kill(backdropFade);}
        public void Open(){Request(true);}
        public void Close(){Request(false);}

        private void Request(bool show)
        {
            if(!gameObject.activeInHierarchy||!enabled||!Configured()||moving)return;
            if(!initialized)Initialize();
            if(show==opened)return;
            destination=show;moving=true;
            GateUnderlying(false);
            dialog.interactable=false;backdrop.interactable=false;
            dialog.blocksRaycasts=true;backdrop.blocksRaycasts=true;
            backdrop.gameObject.SetActive(true);dialog.gameObject.SetActive(true);
            float seconds=Mathf.Max(.04f,duration),alpha=show?1:0;
            dialogFade=dialog.TweenFade(alpha,seconds,VRCTweenEase.Linear);
            backdropFade=backdrop.TweenFade(alpha,seconds,VRCTweenEase.Linear);
            timer=VRCTween.DelayedCall(this,nameof(Finish),seconds);
        }
        public void Finish()
        {
            if(!moving)return;
            Kill(dialogFade);Kill(backdropFade);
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
