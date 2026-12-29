// SPDX-License-Identifier: MPL-2.0
// Generated from com.declarative.ugui.vrchat/Runtime/AuiColorPicker.cs by Tools~/sync-runtime.mjs. Edit the canonical source, not this projection.
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;

namespace Armagan.AUI.Managed
{
    /// <summary>Managed pointer adapter for the canonical AUI HSV picker.
    /// The view receives the same live/final colour events as the original runtime.
    /// Older serialized slider-based instances retain their original event methods.</summary>
    public class AuiColorPicker : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IPointerMoveHandler, IPointerDownHandler, IPointerUpHandler, IDragHandler, IInitializePotentialDragHandler
    {
        /// <summary>
        /// Rows over the square, and so brightness steps. The builder makes exactly this many and
        /// wires row i's PointerEnter to "_R" + i; the methods below must cover 0..ROWS-1.
        /// </summary>
        public const int ROWS = 32;

        [Header("Wiring (baked by the AUI builder)")]
        [HideInInspector] public AuiView view;
        /// <summary>The runtime element index of the &lt;colorpicker&gt;, reported as colorResultElem.</summary>
        [HideInInspector] public int elem = -1;
        /// <summary>The saturation/brightness area and the hue bar, both centre-pivoted and coplanar.</summary>
        [HideInInspector] public RectTransform square;
        [HideInInspector] public RectTransform hueBar;
        /// <summary>The square's bottom layer, tinted to the pure hue.</summary>
        [HideInInspector] public Image squareBase;
        [HideInInspector] public RectTransform squareCursor;
        [HideInInspector] public RectTransform squareHover;
        [HideInInspector] public RectTransform hueCursor;
        [HideInInspector] public RectTransform hueHover;
        /// <summary>The invisible pointer sliders over the square, bottom row first. <see cref="ROWS"/> of them.</summary>
        [HideInInspector] public Slider[] rows;
        /// <summary>The invisible vertical pointer slider over the hue bar.</summary>
        [HideInInspector] public Slider hueSlider;
        /// <summary>min-value: the darkest brightness offered. The square's bottom edge is this, not black.</summary>
        [HideInInspector] public float minValue;
        [HideInInspector] public bool interactable = true;

        private const int PART_NONE = 0, PART_SQUARE = 1, PART_HUE = 2;

        // The picked colour.
        private float _h, _s = 1f, _v = 1f;
        private bool _painted;

        // What the pointer is over, from the Enter events: a part, and for the square which row.
        private int _overPart;
        private int _overRow = -1;

        private bool _dragging;
        private int _dragPart;
        /// <summary>The row that took the press: its slider is the one uGUI keeps dragging.</summary>
        private int _dragRow = -1;
        private Color _lastReported;

        private void Start()
        {
            if (!_painted) Paint();
            HideHover();
            if (!NativePointer) enabled = false;
        }

        // ================================================================ API

        /// <summary>Show <paramref name="c"/> without reporting it. Called by the view's generated setter.</summary>
        public void SetColor(Color c)
        {
            float h, s, v;
            RgbToHsv(c, out h, out s, out v);
            // A grey carries no hue: keep the one the bar is on, so the cursor does not jump to red.
            if (s > 0.0001f && v > 0.0001f) _h = h;
            _s = s;
            _v = Mathf.Clamp(v, minValue, 1f);
            Paint();
        }

        public Color GetColor() { return HsvToRgb(_h, _s, _v); }

        public void SetInteractable(bool on)
        {
            interactable = on;
            // The sliders go with it, or a disabled picker would still move them under the laser.
            if (rows != null)
                for (int i = 0; i < rows.Length; i++)
                    if (rows[i] != null) rows[i].interactable = on;
            if (hueSlider != null) hueSlider.interactable = on;
            if (!on && _dragging) { _dragging = false; Report(true); }
            if (!on) { _nativePointer = int.MinValue; HideHover(); }
        }

        // ================================================================ pointer events (EventTrigger, slider)

        public void _HueEnter() { Over(PART_HUE, -1); }

        public void _Exit()
        {
            // Moving from one row to the next is Exit then Enter in the same frame; Enter restores it.
            _overPart = PART_NONE;
            if (_dragging) return;
            HideHover();
            enabled = false;
        }

        public void _Down()
        {
            if (!interactable || _overPart == PART_NONE) return;
            _dragging = true;
            _dragPart = _overPart;
            _dragRow = _overRow;
            // The slider already took this press (it is listed before the trigger), so its value
            // is where the pointer is, whether or not it changed and raised _Moved.
            ApplyFromSliders();
            Report(false);
        }

        /// <summary>A pointer slider's value changed: the press, or a frame of a drag.</summary>
        public void _Moved()
        {
            if (!_dragging) return;
            ApplyFromSliders();
            if (GetColor() != _lastReported) Report(false);
        }

        public void _Up()
        {
            if (!_dragging) return;
            _dragging = false;
            ApplyFromSliders();
            Report(true);
            if (_overPart == PART_NONE) { HideHover(); enabled = false; }
        }

        private void Over(int part, int row)
        {
            _overPart = part;
            if (row >= 0) _overRow = row;
            // During a drag the brightness follows the row under the pointer.
            if (_dragging && _dragPart == PART_SQUARE && row >= 0) _Moved();

        }

        // One PointerEnter per row. Udon events carry no argument, so each row names its own.
        public void _R0() { Over(PART_SQUARE, 0); }
        public void _R1() { Over(PART_SQUARE, 1); }
        public void _R2() { Over(PART_SQUARE, 2); }
        public void _R3() { Over(PART_SQUARE, 3); }
        public void _R4() { Over(PART_SQUARE, 4); }
        public void _R5() { Over(PART_SQUARE, 5); }
        public void _R6() { Over(PART_SQUARE, 6); }
        public void _R7() { Over(PART_SQUARE, 7); }
        public void _R8() { Over(PART_SQUARE, 8); }
        public void _R9() { Over(PART_SQUARE, 9); }
        public void _R10() { Over(PART_SQUARE, 10); }
        public void _R11() { Over(PART_SQUARE, 11); }
        public void _R12() { Over(PART_SQUARE, 12); }
        public void _R13() { Over(PART_SQUARE, 13); }
        public void _R14() { Over(PART_SQUARE, 14); }
        public void _R15() { Over(PART_SQUARE, 15); }
        public void _R16() { Over(PART_SQUARE, 16); }
        public void _R17() { Over(PART_SQUARE, 17); }
        public void _R18() { Over(PART_SQUARE, 18); }
        public void _R19() { Over(PART_SQUARE, 19); }
        public void _R20() { Over(PART_SQUARE, 20); }
        public void _R21() { Over(PART_SQUARE, 21); }
        public void _R22() { Over(PART_SQUARE, 22); }
        public void _R23() { Over(PART_SQUARE, 23); }
        public void _R24() { Over(PART_SQUARE, 24); }
        public void _R25() { Over(PART_SQUARE, 25); }
        public void _R26() { Over(PART_SQUARE, 26); }
        public void _R27() { Over(PART_SQUARE, 27); }
        public void _R28() { Over(PART_SQUARE, 28); }
        public void _R29() { Over(PART_SQUARE, 29); }
        public void _R30() { Over(PART_SQUARE, 30); }
        public void _R31() { Over(PART_SQUARE, 31); }

        /// <summary>
        /// The colour from where uGUI put the sliders. Saturation from the slider that took the
        /// press (uGUI keeps dragging that one, and it measures only x); brightness from the row
        /// under the pointer now, or the pressed row if the pointer has left the square.
        /// </summary>
        private void ApplyFromSliders()
        {
            if (_dragPart == PART_HUE)
            {
                if (hueSlider == null) return;
                // Just under 1: hue 1 is red again, and the cursor would jump to the bottom on repaint.
                _h = Mathf.Clamp(hueSlider.value, 0f, 0.9999f);
            }
            else if (_dragPart == PART_SQUARE)
            {
                if (rows == null || _dragRow < 0 || _dragRow >= rows.Length || rows[_dragRow] == null) return;
                _s = Mathf.Clamp01(rows[_dragRow].value);
                int row = _overPart == PART_SQUARE && _overRow >= 0 ? _overRow : _dragRow;
                int n = rows.Length;
                // The bottom row is min-value and the top row full brightness: both ends reachable.
                float f = n > 1 ? (float)row / (n - 1) : 1f;
                _v = minValue + Mathf.Clamp01(f) * (1f - minValue);
            }
            Paint();
        }

        private void Report(bool final)
        {
            if (view == null) return;
            Color c = GetColor();
            _lastReported = c;
            view.colorResult = c;
            view.colorResultElem = elem;
            view.colorResultFinal = final;
            view._OnColorResult();
        }

        // Managed uGUI supplies exact coordinates, including the camera for world-space
        // canvases. The legacy slider path remains callable on older imported instances.
        private int _nativePointer = int.MinValue;
        private bool NativePointer => rows == null || rows.Length == 0;

        private bool CanPoint()
        {
            return NativePointer && interactable && isActiveAndEnabled &&
                view != null && view.IsVisible();
        }

        private bool Coordinates(RectTransform rect, PointerEventData data, Camera camera, out Vector2 uv)
        {
            uv = Vector2.zero;
            if (rect == null || !RectTransformUtility.ScreenPointToLocalPointInRectangle(rect, data.position, camera, out var local))
                return false;
            var bounds = rect.rect;
            if (bounds.width <= 0f || bounds.height <= 0f) return false;
            uv = new Vector2((local.x - bounds.xMin) / bounds.width, (local.y - bounds.yMin) / bounds.height);
            return true;
        }

        private bool InsideUV(Vector2 uv)
        {
            return uv.x >= 0f && uv.x <= 1f && uv.y >= 0f && uv.y <= 1f;
        }

        private int PartAt(PointerEventData data, Camera camera, out Vector2 uv)
        {
            if (Coordinates(square, data, camera, out uv) && InsideUV(uv)) return PART_SQUARE;
            if (Coordinates(hueBar, data, camera, out uv) && InsideUV(uv)) return PART_HUE;
            return PART_NONE;
        }

        private void ShowHover(int part, Vector2 uv)
        {
            if (squareHover != null)
            {
                squareHover.gameObject.SetActive(part == PART_SQUARE);
                if (part == PART_SQUARE) PositionMarker(squareHover, new Vector2(Mathf.Clamp01(uv.x), Mathf.Clamp01(uv.y)));
            }
            if (hueHover != null)
            {
                hueHover.gameObject.SetActive(part == PART_HUE);
                if (part == PART_HUE) PositionMarker(hueHover, new Vector2(.5f, Mathf.Clamp01(uv.y)));
            }
        }

        private void UpdateHover(PointerEventData data)
        {
            if (!CanPoint()) { HideHover(); return; }
            if (_dragging) return;
            int part = PartAt(data, data.enterEventCamera, out var uv);
            ShowHover(part, uv);
        }

        public void OnPointerEnter(PointerEventData data) { if (NativePointer) UpdateHover(data); }
        public void OnPointerMove(PointerEventData data) { if (NativePointer) UpdateHover(data); }
        public void OnPointerExit(PointerEventData data) { if (NativePointer && !_dragging) HideHover(); }

        public void OnInitializePotentialDrag(PointerEventData data)
        {
            if (NativePointer && _dragging && data.pointerId == _nativePointer) data.useDragThreshold = false;
        }

        public void OnPointerDown(PointerEventData data)
        {
            if (!CanPoint() || _dragging || data.button != PointerEventData.InputButton.Left) return;
            int part = PartAt(data, data.pressEventCamera, out var uv);
            if (part == PART_NONE) return;
            _dragging = true;
            _dragPart = part;
            _nativePointer = data.pointerId;
            ApplyPointer(part, uv);
            Report(false);
        }

        private void ApplyPointer(int part, Vector2 uv)
        {
            if (part == PART_HUE) _h = Mathf.Clamp(uv.y, 0f, .9999f);
            else if (part == PART_SQUARE)
            {
                _s = Mathf.Clamp01(uv.x);
                _v = minValue + Mathf.Clamp01(uv.y) * (1f - minValue);
            }
            Paint();
            ShowHover(part, uv);
        }

        private bool SampleDrag(PointerEventData data)
        {
            var rect = _dragPart == PART_SQUARE ? square : hueBar;
            if (!Coordinates(rect, data, data.pressEventCamera, out var uv)) return false;
            ApplyPointer(_dragPart, uv);
            return true;
        }

        public void OnDrag(PointerEventData data)
        {
            if (!NativePointer || !_dragging || data.pointerId != _nativePointer) return;
            if (!CanPoint()) { ClearNativeDrag(); return; }
            if (SampleDrag(data) && GetColor() != _lastReported) Report(false);
        }

        public void OnPointerUp(PointerEventData data)
        {
            if (!NativePointer || !_dragging || data.pointerId != _nativePointer) return;
            if (!CanPoint()) { ClearNativeDrag(); return; }
            SampleDrag(data);
            ClearNativeDrag();
            UpdateHover(data);
            Report(true);
        }

        private void ClearNativeDrag()
        {
            _dragging = false;
            _nativePointer = int.MinValue;
            HideHover();
        }

        private void OnDisable()
        {
            if (NativePointer) ClearNativeDrag();
        }

        private static void PositionMarker(RectTransform marker, Vector2 uv)
        {
            // Normalized anchors keep selection and hover aligned on responsive resize.
            marker.anchorMin = marker.anchorMax = uv;
            marker.anchoredPosition = Vector2.zero;
        }

        // ================================================================ paint

        private void Paint()
        {
            _painted = true;
            if (squareBase != null) squareBase.color = HsvToRgb(_h, 1f, 1f);
            if (square != null && squareCursor != null)
            {
                float f = minValue >= 1f ? 1f : (_v - minValue) / (1f - minValue);
                PositionMarker(squareCursor, new Vector2(_s, Mathf.Clamp01(f)));
            }
            if (hueBar != null && hueCursor != null)
            {
                PositionMarker(hueCursor, new Vector2(.5f, _h));
            }
        }

        private void HideHover()
        {
            if (squareHover != null) squareHover.gameObject.SetActive(false);
            if (hueHover != null) hueHover.gameObject.SetActive(false);
        }

        // ================================================================ colour maths
        //
        // Hand-rolled: Color.HSVToRGB's Udon exposure is not something to find out the hard way (a
        // failed UdonSharp pass keeps the old program running). HsvToRgb is the twin of
        // AuiSpriteGenerator.Hsv, which paints the hue bar this reads back; change both or neither.

        public Color HsvToRgb(float h, float s, float v)
        {
            h = h - Mathf.Floor(h);
            s = Mathf.Clamp01(s);
            v = Mathf.Clamp01(v);

            float c = v * s;
            float hp = h * 6f;
            float xm = c * (1f - Mathf.Abs(hp - Mathf.Floor(hp / 2f) * 2f - 1f));
            float m = v - c;

            float r = 0f, g = 0f, b = 0f;
            if (hp < 1f) { r = c; g = xm; }
            else if (hp < 2f) { r = xm; g = c; }
            else if (hp < 3f) { g = c; b = xm; }
            else if (hp < 4f) { g = xm; b = c; }
            else if (hp < 5f) { r = xm; b = c; }
            else { r = c; b = xm; }

            return new Color(r + m, g + m, b + m, 1f);
        }

        public void RgbToHsv(Color c, out float h, out float s, out float v)
        {
            float r = c.r, g = c.g, b = c.b;
            float max = r > g ? r : g;
            if (b > max) max = b;
            float min = r < g ? r : g;
            if (b < min) min = b;

            v = max;
            float d = max - min;
            s = max <= 0.0001f ? 0f : d / max;
            if (d <= 0.0001f) { h = 0f; return; }

            float hp;
            if (max == r) hp = (g - b) / d;
            else if (max == g) hp = 2f + (b - r) / d;
            else hp = 4f + (r - g) / d;

            hp = hp / 6f;
            if (hp < 0f) hp += 1f;
            h = hp;
        }
    }
}
