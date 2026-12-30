// SPDX-License-Identifier: MPL-2.0
using UnityEngine;
using UdonSharp;
using VRC.SDK3.Components;

namespace Armagan.AUI
{
    /// <summary>One reusable non-modal notification. No polling or global input gate.</summary>
    [UdonBehaviourSyncMode(BehaviourSyncMode.None)]
    public sealed class AuiVrcNotice : UdonSharpBehaviour
    {
        [HideInInspector] public CanvasGroup surface;
        [HideInInspector] public float timeout,duration,authoredAlpha=1;
        [HideInInspector] public bool authoredInteractable=true,authoredRaycasts=true;
        private bool shown;
        private VRCTweenHandle fade,timer;

        void OnDisable(){Cancel();ResetSurface();}
        void OnDestroy(){Cancel();}
        private void Cancel()
        {
            if(fade.IsActive)fade.Kill();if(timer.IsActive)timer.Kill();
        }
        private void ResetSurface()
        {
            shown=false;
            if(surface==null)return;
            surface.alpha=0;surface.interactable=false;surface.blocksRaycasts=false;
            surface.gameObject.SetActive(false);
        }
        public void Show()
        {
            if(surface==null||!gameObject.activeInHierarchy||!enabled)return;
            // Repeated activation refreshes the same instance and its dwell time.
            // When reversing a fade, retain the current alpha.
            Cancel();shown=true;
            if(!surface.gameObject.activeSelf)
            {
                surface.alpha=0;surface.interactable=false;surface.blocksRaycasts=false;
                surface.gameObject.SetActive(true);
            }
            Animate(authoredAlpha);
        }
        public void Hide()
        {
            if(surface==null||!gameObject.activeInHierarchy||!enabled||!shown)return;
            Cancel();shown=false;
            
            surface.interactable=false;surface.blocksRaycasts=false;
            Animate(0);
        }
        private void Animate(float target)
        {
            if(duration<=0||Mathf.Abs(surface.alpha-target)<.001f){Finish();return;}
            surface.interactable=false;surface.blocksRaycasts=false;
            fade=surface.TweenFade(target,duration,VRCTweenEase.OutQuad);
            timer=VRCTween.DelayedCall(this,nameof(Finish),duration);
        }
        public void Finish()
        {
            Cancel();
            if(!shown){ResetSurface();return;}
            surface.alpha=authoredAlpha;
            surface.interactable=authoredInteractable;surface.blocksRaycasts=authoredRaycasts;
            if(timeout>0)
                timer=VRCTween.DelayedCall(this,nameof(Hide),timeout);
        }
    }
}
