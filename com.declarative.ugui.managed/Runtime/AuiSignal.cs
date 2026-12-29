// SPDX-License-Identifier: MPL-2.0
// Generated from com.declarative.ugui.vrchat/Runtime/AuiSignal.cs by Tools~/sync-runtime.mjs. Edit the canonical source, not this projection.
using UnityEngine;
using UnityEngine.EventSystems;

namespace Armagan.AUI.Managed
{
    /// <summary>Forwards native uGUI events into the shared AUI signal dispatcher.
    /// Button and slider events remain persistent; pointer state uses only the four
    /// relevant interfaces so a parent ScrollRect can receive scroll and drag events.
    /// Existing imported EventTrigger listeners continue to work until reimport.</summary>
    public class AuiSignal : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IPointerDownHandler, IPointerUpHandler
    {
        [HideInInspector] public AuiView view;
        [HideInInspector] public int id;
        [HideInInspector] public bool pointerEvents;

        public void OnPointerEnter(PointerEventData eventData) { if (pointerEvents) _Enter(); }
        public void OnPointerExit(PointerEventData eventData) { if (pointerEvents) _Exit(); }
        public void OnPointerDown(PointerEventData eventData) { if (pointerEvents) _Down(); }
        public void OnPointerUp(PointerEventData eventData) { if (pointerEvents) _Up(); }

        private void OnDisable()
        {
            if(view!=null)view._CancelTooltip(id);
        }

        public void _Click()
        {
            if (view != null) view._OnSignal(id, AuiView.SIG_CLICK);
        }

        public void _Enter()
        {
            if (view != null) view._OnSignal(id, AuiView.SIG_ENTER);
        }

        public void _Exit()
        {
            if (view != null) view._OnSignal(id, AuiView.SIG_EXIT);
        }

        public void _Down()
        {
            if (view != null) view._OnSignal(id, AuiView.SIG_DOWN);
        }

        public void _Up()
        {
            if (view != null) view._OnSignal(id, AuiView.SIG_UP);
        }

        public void _ValueChanged()
        {
            if (view != null) view._OnSignal(id, AuiView.SIG_VALUE);
        }
    }
}
