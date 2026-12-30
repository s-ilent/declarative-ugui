// SPDX-License-Identifier: MPL-2.0
using UnityEngine;
using UnityEngine.EventSystems;
using LitMotion;

namespace DeclarativeUGUI.LitMotionBackend
{
    /// <summary>One reusable non-modal notification. No polling or global input gate.</summary>
    [DisallowMultipleComponent]
    public sealed class AuiLitNotice : MonoBehaviour
    {
        [HideInInspector] public CanvasGroup surface;
        [HideInInspector] public float timeout,duration,authoredAlpha=1;
        [HideInInspector] public bool authoredInteractable=true,authoredRaycasts=true;
        private bool shown;
        private MotionHandle fade,timer;

        void OnDisable(){Cancel();ResetSurface();}
        void OnDestroy(){Cancel();}
        private void Cancel()
        {
            fade.TryCancel();timer.TryCancel();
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
            var events=EventSystem.current;
            if(events!=null&&events.currentSelectedGameObject!=null&&events.currentSelectedGameObject.transform.IsChildOf(surface.transform))
                events.SetSelectedGameObject(null);
            surface.interactable=false;surface.blocksRaycasts=false;
            Animate(0);
        }
        private void Animate(float target)
        {
            if(duration<=0||Mathf.Abs(surface.alpha-target)<.001f){Finish();return;}
            surface.interactable=false;surface.blocksRaycasts=false;
            fade=LMotion.Create(surface.alpha,target,duration).WithEase(Ease.OutQuad).Bind(surface,(value,g)=>g.alpha=value);
            timer=LMotion.Create(0f,1f,duration).WithOnComplete(Finish).RunWithoutBinding();
        }
        private void Finish()
        {
            Cancel();
            if(!shown){ResetSurface();return;}
            surface.alpha=authoredAlpha;
            surface.interactable=authoredInteractable;surface.blocksRaycasts=authoredRaycasts;
            if(timeout>0)
                timer=LMotion.Create(0f,1f,timeout).WithOnComplete(Hide).RunWithoutBinding();
        }
    }
}
