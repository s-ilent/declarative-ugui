// SPDX-License-Identifier: MPL-2.0
// Generated from com.declarative.ugui.vrchat/Runtime/AuiView.Modal.cs by Tools~/sync-runtime.mjs. Edit the canonical source, not this projection.
using LitMotion;
using UnityEngine;

namespace Armagan.AUI.Managed
{
    /// <summary>
    /// Modals: a body over a dimming scrim, both baked as the LAST children of Content so they
    /// draw over everything without a Canvas or sorting order of their own. The scrim swallows
    /// clicks and, when the modal is dismissable, closes it. A select's popup keeps its own
    /// Canvas (sorting order 100), so an open dropdown still draws above an open modal.
    ///
    /// Opening moves the scrim and body to the end of Content again, so the last opened modal
    /// is on top; Back() closes the open select first, then the top dismissable modal.
    /// Hide() leaves the modal stack alone: the view comes back with its modal still open.
    /// </summary>
    public partial class AuiView
    {
        public const int KIND_MODAL_SCRIM = 9;

        [Header("Modals (baked)")]
        [HideInInspector] public int[] modalElem;        // body element
        [HideInInspector] public int[] modalScrimElem;   // scrim element
        [HideInInspector] public int[] modalScrimSig;    // scrim's signal id
        [HideInInspector] public int[] modalKind;        // TRANS_* for the body
        [HideInInspector] public bool[] modalDismissable;
        [HideInInspector] public bool[] modalStartOpen;
        [HideInInspector] public float modalDur = 0.16f;

        private bool[] _modalOpen;
        private int[] _modalStack;
        private int _modalDepth;
        private int _modalSeq;
        /// <summary>When the snap trailing each modal's latest open/close is due (see _PageSnap for the same guard).</summary>
        private float[] _modalSnapAt;

        // Allocate placement options only for views that declare an anchored popup.
        private int[] _popupOwner, _popupSide, _popupAlignment, _popupParent;
        private bool _modalBranchBusy;
        private float[] _popupGap, _popupMargin;
        private bool[] _popupFlip;
        private bool _modalPopupFollowPending;

        protected void ConfigureModalPopup(int modal, int owner, int side, float gap, int alignment, bool flip, float margin, float dim)
        {
            if (_modalOpen == null || modal < 0 || modal >= _modalOpen.Length) return;
            if (_popupOwner == null)
            {
                int count = _modalOpen.Length;
                _popupOwner = new int[count];
                _popupSide = new int[count];
                _popupParent = new int[count];
                _popupAlignment = new int[count];
                _popupGap = new float[count];
                _popupMargin = new float[count];
                _popupFlip = new bool[count];
                for (int i = 0; i < count; i++)
                {
                    _popupOwner[i] = -1;
                    _popupSide[i] = -1;
                    _popupParent[i] = -1;
                }
            }
            _popupOwner[modal] = owner;
            _popupSide[modal] = side;
            _popupAlignment[modal] = alignment;
            _popupGap[modal] = gap;
            _popupMargin[modal] = margin;
            _popupFlip[modal] = flip;
            GameObject scrim = elemObjects[modalScrimElem[modal]];
            if (scrim != null)
            {
                var image = scrim.GetComponent<UnityEngine.UI.Image>();
                if (image != null) image.color = new Color(0f, 0f, 0f, dim);
            }
        }

        protected void ConfigureModalPopupParent(int modal, int parent)
        {
            if (!IsPopupModal(modal) || parent < 0 || parent >= _modalOpen.Length || parent == modal) return;
            _popupParent[modal] = parent;
        }

        private bool IsPopupModal(int modal)
        {
            return _popupSide != null && modal >= 0 && modal < _popupSide.Length && _popupSide[modal] >= 0;
        }

        private int PopupParent(int modal)
        {
            return IsPopupModal(modal) ? _popupParent[modal] : -1;
        }

        private bool IsModalDescendant(int modal, int ancestor)
        {
            // Bounded even for an invalid manually configured table.
            for (int i = 0; i < _modalOpen.Length; i++)
            {
                modal = PopupParent(modal);
                if (modal < 0) return false;
                if (modal == ancestor) return true;
            }
            return false;
        }

        // The stack is also the paint order. Close in reverse order, without
        // recursion (Udon), leaving unrelated overlays alone.
        private void ClosePopupDescendants(int ancestor)
        {
            for (int i = _modalDepth - 1; i >= 0; i--)
            {
                int child = _modalStack[i];
                if (IsModalDescendant(child, ancestor)) SetModalCore(child, false, true);
            }
        }

        // Called before a repeat slot changes identity or a page starts exiting.
        // A stale physical row must not remain the anchor of another record.
        private void InvalidateModalPopupOwners(int root, int end)
        {
            if (_popupOwner == null) return;
            for (int i = 0; i < _popupOwner.Length; i++)
            {
                int owner = _popupOwner[i];
                if (owner < root || owner >= end) continue;
                _popupOwner[i] = -1;
                if (_modalOpen[i]) SetModal(i, false, true);
            }
        }

        private bool PopupOwnerVisible(int owner)
        {
            return owner >= 0 && owner < elemObjects.Length && elemObjects[owner] != null &&
                elemObjects[owner].activeInHierarchy && elemRects[owner] != null &&
                (elemButtons == null || elemButtons[owner] == null || elemButtons[owner].interactable);
        }

        protected void OpenModalPopup(int modal, int owner)
        {
            if (!IsPopupModal(modal) || _modalBranchBusy || !PopupOwnerVisible(owner)) return;
            int parent = PopupParent(modal);
            if (parent >= 0 && !_modalOpen[parent]) return;
            _popupOwner[modal] = owner;
            if (_modalOpen[modal]) { PositionModalPopup(modal); return; }
            SetModal(modal, true, true);
        }

        // Same side preference, alignment and fixed-size fallback as the native
        // presentation adapter. All geometry is in the content's local coordinates.
        private Vector2 PopupCenter(Rect bounds, Rect source, Vector2 size, int side, float gap, int alignment, bool flip)
        {
            float w = size.x, h = size.y;
            float below = source.yMin - bounds.yMin, above = bounds.yMax - source.yMax;
            float left = source.xMin - bounds.xMin, right = bounds.xMax - source.xMax;
            if (flip)
            {
                if (side == 0 && below < h + gap && above > below) side = 1;
                else if (side == 1 && above < h + gap && below > above) side = 0;
                else if (side == 2 && left < w + gap && right > left) side = 3;
                else if (side == 3 && right < w + gap && left > right) side = 2;
            }
            float x = source.center.x, y = source.center.y;
            if (side == 0) y = source.yMin - gap - h * .5f;
            else if (side == 1) y = source.yMax + gap + h * .5f;
            else if (side == 2) x = source.xMin - gap - w * .5f;
            else x = source.xMax + gap + w * .5f;
            if (side == 0 || side == 1)
            {
                if (alignment == 1) x = source.xMin + w * .5f;
                else if (alignment == 2) x = source.xMax - w * .5f;
            }
            else
            {
                if (alignment == 1) y = source.yMax - h * .5f;
                else if (alignment == 2) y = source.yMin + h * .5f;
            }
            x = w <= bounds.width ? Mathf.Clamp(x, bounds.xMin + w * .5f, bounds.xMax - w * .5f) : bounds.xMin + w * .5f;
            y = h <= bounds.height ? Mathf.Clamp(y, bounds.yMin + h * .5f, bounds.yMax - h * .5f) : bounds.yMax - h * .5f;
            return new Vector2(x, y);
        }

        private void PositionModalPopup(int modal)
        {
            if (!IsPopupModal(modal) || !PopupOwnerVisible(_popupOwner[modal]) || contentRect == null) return;
            int body = modalElem[modal];
            RectTransform menu = elemRects[body], anchor = elemRects[_popupOwner[modal]];
            if (menu == null || menu.parent != contentRect) return;
            Rect b = contentRect.rect, a = anchor.rect;
            float mx = Mathf.Min(_popupMargin[modal], Mathf.Max(0f, (b.width - 1f) * .5f));
            float my = Mathf.Min(_popupMargin[modal], Mathf.Max(0f, (b.height - 1f) * .5f));
            Rect bounds = new Rect(b.xMin + mx, b.yMin + my, b.width - 2f * mx, b.height - 2f * my);
            Vector3 c0 = contentRect.InverseTransformPoint(anchor.TransformPoint(new Vector3(a.xMin, a.yMin, 0)));
            Vector3 c1 = contentRect.InverseTransformPoint(anchor.TransformPoint(new Vector3(a.xMin, a.yMax, 0)));
            Vector3 c2 = contentRect.InverseTransformPoint(anchor.TransformPoint(new Vector3(a.xMax, a.yMin, 0)));
            Vector3 c3 = contentRect.InverseTransformPoint(anchor.TransformPoint(new Vector3(a.xMax, a.yMax, 0)));
            float left = Mathf.Min(Mathf.Min(c0.x, c1.x), Mathf.Min(c2.x, c3.x));
            float right = Mathf.Max(Mathf.Max(c0.x, c1.x), Mathf.Max(c2.x, c3.x));
            float bottom = Mathf.Min(Mathf.Min(c0.y, c1.y), Mathf.Min(c2.y, c3.y));
            float top = Mathf.Max(Mathf.Max(c0.y, c1.y), Mathf.Max(c2.y, c3.y));
            Vector2 size = menu.rect.size;
            if (size.x <= 0f || size.y <= 0f || b.width <= 0f || b.height <= 0f) return;
            Vector2 center = PopupCenter(bounds, new Rect(left, bottom, right-left, top-bottom),
                size, _popupSide[modal], _popupGap[modal], _popupAlignment[modal], _popupFlip[modal]);
            // Anchor relative to the actual parent, not the inset viewport center.
            Vector2 reference = b.min + Vector2.Scale(b.size, menu.anchorMin);
            Vector2 position = center - reference + Vector2.Scale(size, menu.pivot - new Vector2(.5f, .5f));
            elemBasePos[body] = position;
            if (modalKind[modal] == TRANS_FADE_SCALE || modalKind[modal] == TRANS_SCALE)
                position += MotionScaleOffset(menu, menu.localScale.x);
            if ((menu.anchoredPosition - position).sqrMagnitude > .0001f) menu.anchoredPosition = position;
        }

        private void StartModalPopupFollow()
        {
            if (_modalPopupFollowPending || !_visible || _popupOwner == null) return;
            for (int i = 0; i < _popupOwner.Length; i++)
            {
                if (!IsPopupModal(i) || !_modalOpen[i]) continue;
                _modalPopupFollowPending = true;
                AuiManagedScheduler.Frames(this, _ModalPopupFollow, 1);
                return;
            }
        }

        public void _ModalPopupFollow()
        {
            _modalPopupFollowPending = false;
            if (!_visible || _popupOwner == null) return;
            for (int i = 0; i < _popupOwner.Length; i++)
            {
                if (!IsPopupModal(i) || !_modalOpen[i]) continue;
                if (!PopupOwnerVisible(_popupOwner[i])) SetModal(i, false, true);
                else PositionModalPopup(i);
            }
            StartModalPopupFollow();
        }

        private void _AuiModalsInit()
        {
            int count = modalElem == null ? 0 : modalElem.Length;
            _modalOpen = new bool[count];
            _modalStack = new int[count];
            _modalSnapAt = new float[count];
            _modalDepth = 0;
            for (int m = 0; m < count; m++)
            {
                if (elemObjects[modalElem[m]] != null) elemObjects[modalElem[m]].SetActive(false);
                if (elemObjects[modalScrimElem[m]] != null) elemObjects[modalScrimElem[m]].SetActive(false);
            }
            for (int m = 0; m < count; m++) if (modalStartOpen != null && m < modalStartOpen.Length && modalStartOpen[m]) SetModal(m, true, false);
        }

        public int ModalCount() { return modalElem == null ? 0 : modalElem.Length; }

        public bool IsModalOpen(int modal)
        {
            modal = EnsureStartedI(modal);
            return _modalOpen != null && modal >= 0 && modal < _modalOpen.Length && _modalOpen[modal];
        }

        /// <summary>The topmost open modal, or -1.</summary>
        public int TopModal()
        {
            EnsureStarted();
            return _modalDepth > 0 ? _modalStack[_modalDepth - 1] : -1;
        }

        /// <summary>Open or close a modal. notify = run the generated hook (binding + onopen/onclose); false when set from a binding.</summary>
        public void SetModal(int modal, bool open, bool notify)
        {
            if (!_started) { _auiStashI = modal; _auiStashB = open; _auiStashI2 = notify ? 1 : 0; _AuiStart(); modal = _auiStashI; open = _auiStashB; notify = _auiStashI2 != 0; }
            if (_modalOpen == null || modal < 0 || modal >= _modalOpen.Length) return;
            if (_modalOpen[modal] == open || _modalBranchBusy) return;
            if (open && IsPopupModal(modal))
            {
                if (!PopupOwnerVisible(_popupOwner[modal])) return;
                int parent = PopupParent(modal);
                if (parent >= 0)
                {
                    if (!_modalOpen[parent] || _modalDepth == 0) return;
                    int top = _modalStack[_modalDepth - 1];
                    // Cannot open a child through an unrelated top-level modal.
                    if (top != parent && !IsModalDescendant(top, parent)) return;
                    _modalBranchBusy = true;
                    ClosePopupDescendants(parent);
                    _modalBranchBusy = false;
                }
            }
            if (!open && _popupParent != null)
            {
                _modalBranchBusy = true;
                CloseSelect();
                ClosePopupDescendants(modal);
                _modalBranchBusy = false;
            }
            SetModalCore(modal, open, notify);
        }

        private void SetModalCore(int modal, bool open, bool notify)
        {
            _CancelTooltip(_tooltipOwner);
            _modalOpen[modal] = open;
            _modalSeq++;
            int body = modalElem[modal], scrim = modalScrimElem[modal];
            bool resume = elemObjects[body] != null && elemObjects[body].activeSelf;
            if (elemObjects[scrim] != null) _motion.KillAllTweens(elemObjects[scrim]);
            if (open)
            {
                CloseSelect();
                _modalStack[_modalDepth++] = modal;
                // Last opened on top: both move to the end of Content again.
                if (elemObjects[scrim] != null) { elemObjects[scrim].transform.SetAsLastSibling(); elemObjects[scrim].SetActive(true); }
                if (elemObjects[body] != null) { elemObjects[body].transform.SetAsLastSibling(); elemObjects[body].SetActive(true); }
                if (elemGroups[scrim] != null)
                {
                    elemGroups[scrim].blocksRaycasts = true;
                    elemGroups[scrim].interactable = true;
                    if (Tweens() && modalDur > 0f) { if (!resume) elemGroups[scrim].alpha = 0f; _motion.TweenFade(elemGroups[scrim], 1f, modalDur, MotionEase(true, AuiManagedEase.OutQuad)); }
                    else elemGroups[scrim].alpha = 1f;
                }
                if (IsPopupModal(modal)) PositionModalPopup(modal);
                MotionHandle a = new MotionHandle(), b = new MotionHandle(), c = new MotionHandle();
                Enter(elemGroups[body], elemRects[body], modalKind[modal], modalDur, new Vector2(0f, -16f), 0.94f, elemBasePos[body], resume, true, ref a, ref b, ref c);
                MarkLayoutDirty();   // texts that changed while the modal was closed get measured now
                StartModalPopupFollow();
            }
            else
            {
                RemoveFromStack(modal);
                if (elemGroups[scrim] != null)
                {
                    elemGroups[scrim].blocksRaycasts = false;
                    elemGroups[scrim].interactable = false;
                    if (Tweens() && modalDur > 0f) _motion.TweenFade(elemGroups[scrim], 0f, modalDur, MotionEase(false, AuiManagedEase.InQuad)); else elemGroups[scrim].alpha = 0f;
                }
                // Off now, not at the snap, as Hide and PageExit do. Exit only fades, so a closing body
                // otherwise stays on top taking clicks; nothing else protects the modal below it.
                if (elemGroups[body] != null)
                {
                    elemGroups[body].blocksRaycasts = false;
                    elemGroups[body].interactable = false;
                }
                MotionHandle a = new MotionHandle(), b = new MotionHandle(), c = new MotionHandle();
                Exit(elemGroups[body], elemRects[body], modalKind[modal], modalDur, new Vector2(0f, -16f), 0.94f, elemBasePos[body], ref a, ref b, ref c);
                ResetPointerStatesUnder(body);
            }
            // Per-modal due time: an open followed by a close inside modalDur used to have the
            // open's snap kill the exit tween and deactivate the body mid-animation.
            _modalSnapAt[modal] = Time.time + modalDur + 0.02f;
            if (_reducedMotion || modalDur <= 0f) { _modalSnapAt[modal] = 0f; _ModalSnap(); }
            else AuiManagedScheduler.Seconds(this, _ModalSnap, modalDur + 0.02f);
            if (notify) _OnModalChanged(modal, open);
        }

        private void FinishModalMotion()
        {
            if (_modalSnapAt == null) return;
            for (int i = 0; i < _modalSnapAt.Length; i++) _modalSnapAt[i] = 0f;
            _ModalSnap();
        }

        private void RemoveFromStack(int modal)
        {
            int w = 0;
            for (int i = 0; i < _modalDepth; i++) if (_modalStack[i] != modal) _modalStack[w++] = _modalStack[i];
            _modalDepth = w;
        }

        /// <summary>
        /// Trails every open/close: closed modals are deactivated once their exit tween is over.
        ///
        /// A SNAP THAT FINDS A MODAL NOT DUE MUST BOOK ANOTHER. "Not due" does not prove a newer snap
        /// is coming: this can be the modal's own and last one, fired early. Udon's scheduler adds
        /// Time.deltaTime in UdonManager.Update, and a click arrives from EventSystem.Update, which
        /// runs before it (order -1000 against 0), so the event is booked one frame's delta behind
        /// the Time.time recorded as due. Measured with tweens on: 6 of 12 closes from a click
        /// skipped their only snap, 0 of 12 from LateUpdate. The closed modal then stayed active
        /// on top of the one below it, invisible, until the next open or close.
        /// </summary>
        public void _ModalSnap()
        {
            if (_modalOpen == null || _modalSnapAt == null) return;
            float rearm = 0f;
            for (int m = 0; m < _modalOpen.Length; m++)
            {
                float left = _modalSnapAt[m] - Time.time;
                if (left > 0.005f)   // still animating
                {
                    if (left > rearm) rearm = left;
                    continue;
                }
                int body = modalElem[m], scrim = modalScrimElem[m];
                if (_modalOpen[m])
                {
                    if (elemObjects[body] != null) _motion.KillAllTweens(elemObjects[body]);
                    if (elemObjects[scrim] != null) _motion.KillAllTweens(elemObjects[scrim]);
                    if (IsPopupModal(m)) PositionModalPopup(m);
                    SnapShown(elemGroups[body], elemRects[body], elemBasePos[body]);
                    if (elemGroups[scrim] != null) elemGroups[scrim].alpha = 1f;
                    continue;
                }
                if (elemObjects[body] != null && elemObjects[body].activeSelf)
                {
                    _motion.KillAllTweens(elemObjects[body]);
                    SnapHidden(elemGroups[body]);
                    if (elemRects[body] != null) { elemRects[body].localScale = Vector3.one; elemRects[body].anchoredPosition = elemBasePos[body]; }
                    elemObjects[body].SetActive(false);
                }
                if (elemObjects[scrim] != null && elemObjects[scrim].activeSelf)
                {
                    _motion.KillAllTweens(elemObjects[scrim]);
                    SnapHidden(elemGroups[scrim]);
                    elemObjects[scrim].SetActive(false);
                }
            }
            if (rearm > 0f) AuiManagedScheduler.Seconds(this, _ModalSnap, rearm);
        }

        /// <summary>Generated: writes the enabled binding and calls onopen / onclose.</summary>
        protected virtual void _OnModalChanged(int modal, bool open)
        {
        }

        /// <summary>A click on a modal's backdrop.</summary>
        private void ClickModalScrim(int scrimElem)
        {
            if (_modalOpen == null) return;
            for (int m = 0; m < _modalOpen.Length; m++)
            {
                if (modalScrimElem[m] != scrimElem) continue;
                if (modalDismissable[m]) SetModal(m, false, true);
                return;
            }
        }

        /// <summary>The escape gesture: closes an open select, else the top dismissable modal. True when it consumed the press.</summary>
        public bool Back()
        {
            EnsureStarted();
            // An armed keyboard panel is invisible and eats the next click aimed through it.
            if (inputPanel != null && inputPanel.IsOpen()) { inputPanel.Cancel(); return true; }
            if (_openSelect >= 0) { CloseSelect(); return true; }
            for (int i = _modalDepth - 1; i >= 0; i--)
            {
                int m = _modalStack[i];
                // A non-dismissable submenu consumes its branch's Back boundary:
                // never dismiss the parent underneath it.
                if (!modalDismissable[m] && PopupParent(m) >= 0) return false;
                if (!modalDismissable[m]) continue;
                SetModal(m, false, true);
                return true;
            }
            return false;
        }

        private void ResetPointerStatesUnder(int root)
        {
            if (elemSubtreeEnd == null || root < 0 || root >= elemSubtreeEnd.Length) return;
            int end = elemSubtreeEnd[root];
            if (inputPanel != null) inputPanel.InvalidateRange(this, root, end - root);
            CancelTooltipUnder(root);
            for (int e = root; e < end; e++)
            {
                int id = elemSignal[e];
                if (id < 0 || (!_hover[id] && !_press[id])) continue;
                _hover[id] = false; _press[id] = false;
                ApplyState(id);
            }
        }
    }
}
