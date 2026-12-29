// SPDX-License-Identifier: MPL-2.0
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using TMPro;

namespace DeclarativeUGUI.LitMotionBackend
{
    /// <summary>Routes ordinary uGUI selection, move and cancel events inside a presentation
    /// surface. No input polling, global EventSystem replacement or per-frame navigation.</summary>
    public sealed class AuiLitFocusRelay : MonoBehaviour, ISelectHandler, IMoveHandler, ICancelHandler
    {
        [HideInInspector] public Selectable control;
        [HideInInspector] public AuiLitModal modal;
        [HideInInspector] public AuiLitPages pages;
        [HideInInspector] public int pageIndex=-1;

        public void OnSelect(BaseEventData eventData)
        {
            if(!Eligible(control))return;
            if(pages!=null)pages.RememberFocus(pageIndex,control);
            Reveal(control);
        }

        public void OnMove(AxisEventData eventData)
        {
            if(modal==null||eventData.used||ConsumesMove(control,eventData.moveDir))return;
            if(modal.MoveFocus(control,eventData.moveDir))eventData.Use();
        }

        public void OnCancel(BaseEventData eventData)
        {
            if(modal==null||eventData.used||Editing(control))return;
            if(modal.CancelFrom(gameObject))eventData.Use();
        }

        public static bool Inside(GameObject obj,Transform scope)
            =>obj!=null&&scope!=null&&(obj.transform==scope||obj.transform.IsChildOf(scope));

        // A TMP dropdown clones its inactive template at runtime. Its generated items own
        // their native navigation and cancel handlers, not the containing modal's relays.
        public static bool IsDropdownTemplate(Selectable item)
        {
            for(var parent=item.transform.parent;parent!=null;parent=parent.parent)
            {
                var dropdown=parent.GetComponent<TMP_Dropdown>();
                if(dropdown!=null&&dropdown.template!=null&&item.transform.IsChildOf(dropdown.template))return true;
            }
            return false;
        }
        public static bool Eligible(Selectable item)
            =>item!=null&&item.isActiveAndEnabled&&item.IsInteractable()&&item.navigation.mode!=Navigation.Mode.None&&!IsDropdownTemplate(item);

        public static bool Editing(Selectable item)
            =>(item is TMP_InputField input&&input.isFocused)||(item is TMP_Dropdown select&&select.IsExpanded);

        private static bool ConsumesMove(Selectable item,MoveDirection direction)
        {
            if(Editing(item))return true;
            bool horizontal=direction==MoveDirection.Left||direction==MoveDirection.Right;
            if(item is Slider slider)
                return horizontal==(slider.direction==Slider.Direction.LeftToRight||slider.direction==Slider.Direction.RightToLeft);
            if(item is Scrollbar scrollbar)
                return horizontal==(scrollbar.direction==Scrollbar.Direction.LeftToRight||scrollbar.direction==Scrollbar.Direction.RightToLeft);
            return false;
        }

        public static Selectable First(Transform scope)
        {
            if(scope==null)return null;
            foreach(var item in scope.GetComponentsInChildren<Selectable>())
                if(Eligible(item))return item;
            return null;
        }

        private static Vector2 Center(Selectable item,Transform scope)
        {
            var rect=item.transform as RectTransform;
            return rect!=null?(Vector2)scope.InverseTransformPoint(rect.TransformPoint(rect.rect.center)):
                (Vector2)scope.InverseTransformPoint(item.transform.position);
        }

        // Score like uGUI's spatial search, but only within the active surface. Recalculate
        // from the live transforms and flags on every move, including resized world canvases.
        public static Selectable Next(Selectable source,Transform scope,Selectable[] items,MoveDirection direction)
        {
            if(scope==null||items==null||direction==MoveDirection.None)return null;
            Vector2 axis=direction==MoveDirection.Left?Vector2.left:direction==MoveDirection.Right?Vector2.right:
                direction==MoveDirection.Up?Vector2.up:Vector2.down;
            if(!Eligible(source))
            {
                foreach(var item in items)if(Eligible(item)&&Inside(item.gameObject,scope))return item;
                return null;
            }
            Vector2 origin=Center(source,scope);
            Selectable best=null,wrap=null;
            float bestScore=0,wrapDistance=0,wrapCross=float.PositiveInfinity;
            foreach(var item in items)
            {
                if(item==source||!Eligible(item)||!Inside(item.gameObject,scope))continue;
                Vector2 delta=Center(item,scope)-origin;
                float forward=Vector2.Dot(axis,delta);
                if(forward>.01f)
                {
                    float score=forward/delta.sqrMagnitude;
                    if(score>bestScore){bestScore=score;best=item;}
                }
                else if(forward<-.01f)
                {
                    float distance=-forward,cross=Mathf.Abs(Vector2.Dot(new Vector2(-axis.y,axis.x),delta));
                    if(distance>wrapDistance+.01f||(Mathf.Abs(distance-wrapDistance)<=.01f&&cross<wrapCross))
                    {wrapDistance=distance;wrapCross=cross;wrap=item;}
                }
            }
            return best!=null?best:wrap;
        }

        private static Rect BoundsIn(RectTransform rect,RectTransform space)
        {
            Rect r=rect.rect;
            Vector2 a=space.InverseTransformPoint(rect.TransformPoint(new Vector2(r.xMin,r.yMin)));
            Vector2 b=space.InverseTransformPoint(rect.TransformPoint(new Vector2(r.xMin,r.yMax)));
            Vector2 c=space.InverseTransformPoint(rect.TransformPoint(new Vector2(r.xMax,r.yMin)));
            Vector2 d=space.InverseTransformPoint(rect.TransformPoint(new Vector2(r.xMax,r.yMax)));
            return Rect.MinMaxRect(Mathf.Min(Mathf.Min(a.x,b.x),Mathf.Min(c.x,d.x)),Mathf.Min(Mathf.Min(a.y,b.y),Mathf.Min(c.y,d.y)),
                Mathf.Max(Mathf.Max(a.x,b.x),Mathf.Max(c.x,d.x)),Mathf.Max(Mathf.Max(a.y,b.y),Mathf.Max(c.y,d.y)));
        }

        // Move the smallest amount necessary to reveal the selected control. Use normalized
        // scroll positions so native ScrollRect keeps responsibility for its own content.
        public static void Reveal(Selectable item)
        {
            if(!(item.transform is RectTransform target))return;
            for(var p=target.parent;p!=null;p=p.parent)
            {
                var scroll=p.GetComponent<ScrollRect>();
                if(scroll==null||!scroll.isActiveAndEnabled||scroll.content==null||!target.IsChildOf(scroll.content))continue;
                var viewport=scroll.viewport!=null?scroll.viewport:scroll.transform as RectTransform;
                if(viewport==null)continue;
                Rect view=viewport.rect,b=BoundsIn(target,viewport),content=BoundsIn(scroll.content,viewport);
                float dx=b.width>view.width?view.xMin-b.xMin:b.xMin<view.xMin?view.xMin-b.xMin:b.xMax>view.xMax?view.xMax-b.xMax:0;
                float dy=b.height>view.height?view.yMax-b.yMax:b.yMax>view.yMax?view.yMax-b.yMax:b.yMin<view.yMin?view.yMin-b.yMin:0;
                float w=content.width-view.width,h=content.height-view.height;
                bool x=scroll.horizontal&&w>.01f&&Mathf.Abs(dx)>.01f,y=scroll.vertical&&h>.01f&&Mathf.Abs(dy)>.01f;
                if(!x&&!y)continue;
                scroll.StopMovement();
                if(x)scroll.horizontalNormalizedPosition=Mathf.Clamp01(scroll.horizontalNormalizedPosition-dx/w);
                if(y)scroll.verticalNormalizedPosition=Mathf.Clamp01(scroll.verticalNormalizedPosition-dy/h);
            }
        }
    }
}
