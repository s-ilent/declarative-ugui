using UdonSharp;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using VRC.SDKBase;
using VRC.SDK3.Components;

namespace Armagan.AUI
{
    /// <summary>
    /// Base class of every compiled AUI view. The compiler generates a partial subclass per
    /// .aui file (Foo.g.cs) and the author writes the other half (Foo.cs). This class owns the
    /// mechanics that are the same for every view: the element tables the prefab builder
    /// fills, pointer-state styles, show/hide and page transitions, repeats, selects, the
    /// input box, translation refresh and signal dispatch. Generated code only adds the
    /// typed surface: properties for bindings, handler calls, per-text placeholder rendering.
    ///
    /// EVERYTHING IS INDEXED BY RUNTIME ELEMENT INDEX. Core's AuiIndexMap assigns one index to
    /// every baked GameObject (a repeat template's subtree gets one block per instance), and
    /// the builder fills every elem* array to that size. Entries are null where an element
    /// has no such component; every use checks for null.
    ///
    /// NOTHING HERE RUNS IN Update. Pointer, click and value events arrive through AuiSignal;
    /// delayed steps are SendCustomEventDelayedSeconds with sequence guards, because VRCTween
    /// does not animate at all under ClientSim and an inactive object stops its tweens. The
    /// behaviour's own GameObject is never deactivated; only `content` and pages are, and only
    /// in a snap step after the transition, never mid-fade.
    ///
    /// A FIELD ANOTHER BEHAVIOUR WRITES MUST BE PUBLIC AND SERIALIZED. UdonSharp exports a
    /// symbol only for such fields, and SetProgramVariable against an unexported symbol is a
    /// silent no-op. inputResult / inputResultId are written by AuiInputPanel; the tables are
    /// written by the builder at edit time. None of them may become [NonSerialized].
    /// </summary>
    [UdonBehaviourSyncMode(BehaviourSyncMode.None)]
    public partial class AuiView : UdonSharpBehaviour
    {
        // ---- signal kinds
        public const int SIG_CLICK = 0, SIG_ENTER = 1, SIG_EXIT = 2, SIG_DOWN = 3, SIG_UP = 4, SIG_VALUE = 5;
        // ---- visual states; index into styleRange (sig * STATE_COUNT + state)
        public const int STATE_NORMAL = 0, STATE_HOVER = 1, STATE_PRESSED = 2, STATE_SELECTED = 3, STATE_DISABLED = 4, STATE_COUNT = 5;
        // ---- style row properties
        public const int PROP_BG = 0, PROP_COLOR = 1, PROP_ICON = 2, PROP_BORDER = 3, PROP_OPACITY = 4, PROP_SCALE = 5, PROP_OFFSET = 6, PROP_SPRITE = 7;
        // ---- element kinds (what a click means)
        public const int KIND_NONE = 0, KIND_BUTTON = 1, KIND_TOGGLE = 2, KIND_TAB = 3, KIND_OPTION = 4, KIND_INPUT = 5, KIND_SELECT = 6, KIND_SLIDER = 7, KIND_SCRIM = 8;
        // ---- transitions
        public const int TRANS_NONE = 0, TRANS_FADE = 1, TRANS_FADE_SCALE = 2, TRANS_FADE_SLIDE = 3, TRANS_SLIDE_LEFT = 4, TRANS_SLIDE_RIGHT = 5, TRANS_SLIDE_UP = 6, TRANS_SLIDE_DOWN = 7, TRANS_SCALE = 8;
        public const int PAGE_CROSSFADE = 0, PAGE_SEQUENTIAL = 1;

        [Header("Wiring (baked by the AUI builder)")]
        [HideInInspector] public AuiLanguageService lang;
        [HideInInspector] public AuiInputPanel inputPanel;
        [HideInInspector] public GameObject content;
        [HideInInspector] public CanvasGroup contentGroup;
        [HideInInspector] public RectTransform contentRect;
        [HideInInspector] public string auiBakeHash;
        /// <summary>&lt;view attach&gt;: the sibling that moves this view's root with the player, null when the markup has no attach (BuilderVersion 21).</summary>
        [HideInInspector] public AuiAttach attach;
        // ---- attach modes and corners; index into AuiSchema.AttachModes / AttachCorners, same values as AuiAttach.MODE_* / CORNER_*
        public const int ATTACH_NONE = 0, ATTACH_WRIST_LEFT = 1, ATTACH_WRIST_RIGHT = 2, ATTACH_CORNER = 3, ATTACH_FOLLOW = 4, ATTACH_FRONT = 5;
        public const int CORNER_BOTTOM_LEFT = 0, CORNER_BOTTOM_RIGHT = 1, CORNER_TOP_LEFT = 2, CORNER_TOP_RIGHT = 3;

        [Header("Element tables, index = runtime element index")]
        [HideInInspector] public GameObject[] elemObjects;
        // Optional outer layout slot. Registered elements remain the original
        // controls and their IDs are unchanged.
        [HideInInspector] public GameObject[] nativeFlowSlots;
        // Optional native space-between gaps, indexed by the following flow item.
        [HideInInspector] public LayoutElement[] nativeBetweenGaps;
        [HideInInspector] public RectTransform[] elemRects;
        [HideInInspector] public CanvasGroup[] elemGroups;
        [HideInInspector] public Image[] elemBg;
        [HideInInspector] public bool[] elemProcedural;
        [HideInInspector] public int[] elemSliderParts;
        // Optional chrome references; old baked views have no entries.
        [HideInInspector] public Image[] elemToggleBox, elemSelectionMark;
        private bool HasSliderPart(int e,int flag)=>elemSliderParts!=null&&e>=0&&e<elemSliderParts.Length&&(elemSliderParts[e]&flag)!=0;
        private bool IsProcedural(int elem)=>elemProcedural!=null&&elem>=0&&elem<elemProcedural.Length&&elemProcedural[elem];
        [HideInInspector] public Image[] elemBorder;
        [HideInInspector] public Image[] elemIcon;
        [HideInInspector] public TextMeshProUGUI[] elemText;
        [HideInInspector] public Button[] elemButtons;
        [HideInInspector] public Slider[] elemSliders;
        // A <rawimage>'s RawImage. KEPT OUT OF elemBg ON PURPOSE: the cascade writes sprites,
        // materials and colour tweens into elemBg, and a texture set from code would be replaced
        // by the next state change. Nothing in the cascade reads this table.
        [HideInInspector] public RawImage[] elemRaw;
        // <rawimage mask="circle">: the element's OWN material (AUI/CircleMask), null elsewhere
        // (BuilderVersion 24; older prefabs have no table). SetRawUv writes the uvRect into it,
        // because the shader has to undo the crop to find the element's centre. One per element
        // and per nested copy, never shared, or one element's uv would move another's circle.
        [HideInInspector] public Material[] elemRawMat;
        [HideInInspector] public Vector2[] elemBasePos;
        [HideInInspector] public int[] elemSignal;   // signal id or -1
        [HideInInspector] public int[] elemKey;      // translation key index or -1 (text label, input placeholder, slider format)
        [HideInInspector] public int[] elemKind;     // KIND_*

        [Header("Signals")]
        [HideInInspector] public int[] sigElem;
        [HideInInspector] public AuiSignal[] signals;
        // Optional tooltip wiring, indexed by the existing trigger signal.
        [HideInInspector] public int[] tooltipElem;
        [HideInInspector] public float[] tooltipDelay;
        [HideInInspector] public bool[] tooltipViewport, elemTooltipRoot;
        private int _tooltipOwner=-1;
        private float _tooltipAt;
        private bool _tooltipFollowPending;

        [Header("View transition")]
        [HideInInspector] public int showKind = TRANS_FADE_SCALE;
        [HideInInspector] public float showDur = 0.18f;
        [HideInInspector] public float hideDur = 0.14f;
        [HideInInspector] public Vector2 slideFrom = new Vector2(0f, -24f);
        [HideInInspector] public float scaleFrom = 0.94f;
        [HideInInspector] public bool startHidden;

        [Header("Pages")]
        [HideInInspector] public int[] pageGroupStart;   // index into pageElem
        [HideInInspector] public int[] pageGroupCount;
        [HideInInspector] public int[] pageGroupMode;
        [HideInInspector] public int[] pageGroupDefault;
        [HideInInspector] public int[] pageElem;         // element index of each page root
        [HideInInspector] public int[] pageTabSig;       // signal id of the tab for each page, or -1
        [HideInInspector] public int[] pageKind;         // TRANS_* per page
        [HideInInspector] public float pageDur = 0.18f;

        [Header("Repeats")]
        [HideInInspector] public int[] repeatFirst;      // element index of instance 0's root
        [HideInInspector] public int[] repeatStride;     // elements per instance
        [HideInInspector] public int[] repeatMax;
        [HideInInspector] public GameObject[] repeatEmpty;

        [Header("Selects")]
        [HideInInspector] public int[] selectElem;       // header element (button)
        [HideInInspector] public int[] selectPopupElem;  // popup root element (has CanvasGroup)
        [HideInInspector] public int[] selectOptionFirst;
        [HideInInspector] public int[] selectOptionCount;  // CAPACITY: authored options plus the rows `max` reserved
        [HideInInspector] public int[] selectScrimSig;
        // Element-indexed stable identities. Existing int bindings and handlers are unchanged.
        [HideInInspector] public string[] selectOptionIdentity;

        // Resizing a popup when the row count changes. selectOptionShown is how many rows were
        // baked active, selectOptionH one row's height, and selectPopupEdge the edge that stays
        // put as it grows: its top when it hangs below the header, its bottom when it opens up.
        [HideInInspector] public int[] selectOptionShown;
        [HideInInspector] public float[] selectOptionH;
        [HideInInspector] public bool[] selectPopupUp;
        [HideInInspector] public float[] selectPopupEdge;

        [Header("Written by AuiInputPanel")]
        [HideInInspector] public string inputResult;
        [HideInInspector] public int inputResultId = -1;
        /// <summary>&lt;input maxlength&gt; per element, -1 when unlimited (BuilderVersion 18; older prefabs have no table).</summary>
        [HideInInspector] public int[] elemInputMax;
        public const int INPUT_TEXT = 0, INPUT_URL = 1;
        /// <summary>&lt;input type&gt; per element, INPUT_* (BuilderVersion 19).</summary>
        [HideInInspector] public int[] elemInputType;
        /// <summary>Default-language or literal input hints, also available without a scene language service.</summary>
        [HideInInspector] public string[] elemInputPlaceholder;
        /// <summary>The VRCUrl a url input submitted, written by AuiInputPanel next to inputResult (its text). Udon cannot build one from a string; this is the loadable form.</summary>
        [HideInInspector] public VRCUrl inputResultUrl;

        [Header("Written by AuiColorPicker")]
        /// <summary>The &lt;colorpicker&gt; behaviour per element, null elsewhere (BuilderVersion 23; older prefabs have no table).</summary>
        [HideInInspector] public AuiColorPicker[] elemColorPickers;
        [HideInInspector] public Color colorResult = Color.white;
        [HideInInspector] public int colorResultElem = -1;
        /// <summary>True for the value a released press settled on; false for a frame of a drag.</summary>
        [HideInInspector] public bool colorResultFinal;

        [Header("Nesting (baked)")]
        [Tooltip("The view this one is embedded in, if any. Emit() reports to it.")]
        [HideInInspector] public AuiView parentView;

        // ---- runtime
        private bool[] _hover, _press, _selected, _disabled, _toggleOn;
        private VRCTweenHandle _fadeH, _scaleH, _slideH;
        private int _seq, _snapSeq;
        // Distinguish a settled surface from an immediate (time zero) deadline.
        private const float NoMotionDeadline = -1e20f;
        private float _viewSnapAt = NoMotionDeadline;
        private bool _reducedMotion;
        private float _motionDistance = -1f, _motionScale = -1f;
        private int _motionOrigin = -1, _motionDirection = -1, _motionInEase = -1, _motionOutEase = -1;

        protected void ConfigureRuntimeMotion(float distance, float scale, int origin, int direction, int inEase, int outEase,
            float inDuration, float outDuration, float pageDuration, float modalDuration, bool reduced)
        {
            _motionDistance = distance;
            _motionScale = scale;
            _motionOrigin = origin;
            _motionDirection = direction;
            _motionInEase = inEase;
            _motionOutEase = outEase;
            if (inDuration >= 0f) showDur = inDuration;
            if (outDuration >= 0f) hideDur = outDuration;
            if (pageDuration >= 0f) pageDur = pageDuration;
            if (modalDuration >= 0f) modalDur = modalDuration;
            SetReducedMotion(reduced);
        }

        public bool IsReducedMotion() { EnsureStarted(); return _reducedMotion; }

        // Application accessibility setting. No polling or extra animator. Enabling
        // it completes the current logical destinations and disables future tweens.
        public void SetReducedMotion(bool enabled)
        {
            enabled = EnsureStartedB(enabled);
            if (_reducedMotion == enabled) return;
            _reducedMotion = enabled;
            if (!enabled) return;
            if (_viewSnapAt != NoMotionDeadline)
            {
                _viewSnapAt = 0f;
                _snapSeq = _seq;
                _SnapView();
            }
            if (_pagePending != null && pageGroupStart != null)
            {
                for (int g = 0; g < _pagePending.Length; g++)
                {
                    _pagePending[g] = -1;
                    _pageSnapAt[g] = 0f;
                    int page = _pageCur[g];
                    if (page >= 0) PageEnter(pageGroupStart[g] + page);
                }
                _PageSnap();
            }
            FinishModalMotion();
            FinishBoundVisibilityMotion();
            CloseSelect();
            for (int id = 0; id < _signalCount; id++)
            {
                int e = sigElem[id];
                if (elemObjects[e] != null) VRCTween.KillAllTweens(elemObjects[e]);
                ApplyState(id);
            }
        }

        private VRCTweenEase MotionEase(bool enter, VRCTweenEase fallback)
        {
            int value = enter ? _motionInEase : _motionOutEase;
            return value >= 0 ? (VRCTweenEase)value : fallback;
        }

        private float MotionScale(float fallback) { return _motionScale >= 0f ? _motionScale : fallback; }

        // Preserve layout anchors and pivots. Moving the visual pose compensates
        // for scaling around an arbitrary normalized origin.
        private Vector2 MotionScaleOffset(RectTransform rect, float scale)
        {
            if (_motionOrigin < 0 || rect == null) return Vector2.zero;
            float x = .5f, y = .5f;
            if (_motionOrigin == 3 || _motionOrigin == 5 || _motionOrigin == 7) x = 0;
            else if (_motionOrigin == 4 || _motionOrigin == 6 || _motionOrigin == 8) x = 1;
            if (_motionOrigin == 1 || _motionOrigin == 5 || _motionOrigin == 6) y = 1;
            else if (_motionOrigin == 2 || _motionOrigin == 7 || _motionOrigin == 8) y = 0;
            return Vector2.Scale(new Vector2(x, y) - rect.pivot, rect.rect.size) * (1f - scale);
        }
        private bool _visible;
        /// <summary>Set at the top of _AuiStart; generated setters read it to park a pre-start write.</summary>
        protected bool _started;
        /// <summary>Set after OnStart returned: OnRetranslate is an author hook for a language SWITCH, not for the start-up paint.</summary>
        private bool _startDone;
        private int _signalCount;
        private int[] _pageCur, _pagePending, _pageSeq;
        /// <summary>When the snap trailing a group's latest page change is due; an earlier snap that fires before it leaves the group alone.</summary>
        private float[] _pageSnapAt, _pageEnterAt;
        private int[] _repeatCount;
        private int[] _repeatPageStart, _repeatDataCount;
        private int _repeatPageStash;
        [HideInInspector] public ScrollRect[] repeatVirtualScroll;
        [HideInInspector] public LayoutElement[] repeatVirtualBefore;
        [HideInInspector] public LayoutElement[] repeatVirtualAfter;
        [HideInInspector] public float[] repeatVirtualPitch;
        [HideInInspector] public float[] repeatVirtualGap;
        private bool[] _repeatVirtualActive;
        private const float VirtualExtentLimit = 1000000f;
        private int[] _selectValue;
        /// <summary>Keys already warned about once (class names, variable names) so a binding fed a typo does not log every frame.</summary>
        private string _warnedKeys = "";

        /// <summary>How many of each select's rows are showing. Starts at what the builder baked
        /// active and follows SetSelectOptionCount; the value is clamped to it, not to capacity.</summary>
        private int[] _selectShown;
        private int _openSelect = -1;
        private bool _nativeSelectFollowPending;
        private int _selectSeq;
        private bool _tweensCached, _tweensOk;
        private string[] _inputValue;
        /// <summary>The last VRCUrl each url input submitted, handed back to the field on the next click so the player edits rather than retypes.</summary>
        private VRCUrl[] _inputUrl;
        private bool _broken;

        // ================================================================ lifecycle

        private void Start()
        {
            _AuiStart();
        }

        /// <summary>Idempotent; a parent view may call it before Start to wire a child early.</summary>
        public void _AuiStart()
        {
            if (_started) return;
            _started = true;

            int n = elemObjects == null ? 0 : elemObjects.Length;
            _signalCount = sigElem == null ? 0 : sigElem.Length;

            // The runtime arrays are allocated BEFORE the tables are validated. A view that
            // failed validation used to return with every one of them null while _started was
            // already true, so the next public call from a parent (SetEnabledElem, Hide, GetPage)
            // indexed a null array and halted the parent's start chain along with this view.
            _inputValue = new string[n];
            for (int i = 0; i < n; i++) _inputValue[i] = "";
            _inputUrl = new VRCUrl[n];
            _hover = new bool[_signalCount];
            _press = new bool[_signalCount];
            _selected = new bool[_signalCount];
            _disabled = new bool[_signalCount];
            _toggleOn = new bool[n];

            int groups = pageGroupStart == null ? 0 : pageGroupStart.Length;
            _pageCur = new int[groups];
            _pagePending = new int[groups];
            _pageSeq = new int[groups];
            _pageSnapAt = new float[groups];
            _pageEnterAt = new float[groups];
            for (int g = 0; g < groups; g++)
            {
                _pageCur[g] = -1; _pagePending[g] = -1;
                _pageSnapAt[g] = NoMotionDeadline;
            }

            int repeats = repeatFirst == null ? 0 : repeatFirst.Length;
            _repeatCount = new int[repeats];
            _repeatPageStart = new int[repeats];
            _repeatDataCount = new int[repeats];
            for (int r = 0; r < repeats; r++) _repeatDataCount[r] = _repeatCount[r] = repeatMax[r];

            int selects = selectElem == null ? 0 : selectElem.Length;
            _selectValue = new int[selects];
            _selectShown = new int[selects];

            // ARRAYS FROM THE UDON HEAP ARE EMPTY, NOT NULL. Every elem* table must be exactly
            // n long or an index below silently reads garbage; a builder that skipped one is
            // the only way that happens, so say so once and refuse to run.
            if (Bad(elemRects == null ? -1 : elemRects.Length, n) || Bad(elemGroups == null ? -1 : elemGroups.Length, n) ||
                Bad(elemBg == null ? -1 : elemBg.Length, n) || Bad(elemBorder == null ? -1 : elemBorder.Length, n) ||
                Bad(elemIcon == null ? -1 : elemIcon.Length, n) || Bad(elemText == null ? -1 : elemText.Length, n) ||
                Bad(elemButtons == null ? -1 : elemButtons.Length, n) || Bad(elemSliders == null ? -1 : elemSliders.Length, n) ||
                Bad(elemBasePos == null ? -1 : elemBasePos.Length, n) || Bad(elemSignal == null ? -1 : elemSignal.Length, n) ||
                Bad(elemKey == null ? -1 : elemKey.Length, n) || Bad(elemKind == null ? -1 : elemKind.Length, n))
            {
                Debug.LogError("[AUI] " + name + ": element tables are not all " + n + " long. Rebuild the view (AUI/Rebuild All Views).");
                _broken = true;
                // Nothing below may run, and the per-count arrays must not be indexed either.
                _signalCount = 0;
                _pageCur = new int[0]; _pagePending = new int[0]; _pageSeq = new int[0]; _pageSnapAt = new float[0]; _pageEnterAt = new float[0];
                _repeatCount = new int[0];
                _repeatPageStart = new int[0]; _repeatDataCount = new int[0];
                _selectValue = new int[0]; _selectShown = new int[0];
                return;
            }
            bool hasShown = selectOptionShown != null && selectOptionShown.Length == selects;
            for (int s = 0; s < selects; s++)
            {
                _selectValue[s] = 0;
                // A prefab built before the reserved-row tables existed has no selectOptionShown;
                // every one of its rows is a real one, so capacity IS the shown count.
                _selectShown[s] = hasShown ? selectOptionShown[s] : selectOptionCount[s];
                if (elemObjects[selectPopupElem[s]] != null) elemObjects[selectPopupElem[s]].SetActive(false);
            }
            _AuiLayoutInit();
            _AuiStylesInit();
            _AuiModalsInit();
            _AuiCreateInit();

            // A PREFAB CANNOT REFERENCE SCENE OBJECTS, so a view placed from its prefab arrives with
            // lang and inputPanel null. Both live on well-known, always-active objects; Find once.
            if (lang == null)
            {
                GameObject svc = GameObject.Find("AUI Language Service");
                if (svc != null) lang = svc.GetComponent<AuiLanguageService>();
            }
            if (inputPanel == null)
            {
                GameObject ip = GameObject.Find("AUI Input Panel");
                if (ip != null) inputPanel = ip.GetComponent<AuiInputPanel>();
            }
            if (lang != null)
            {
                lang.Register(this);
                // Theme variables set through the service before this view started: apply them now, instantly.
                int vc = lang.StyleVariableCount();
                _instantResolve = true;
                for (int k = 0; k < vc; k++) _ApplyStyleVariable(lang.StyleVariableName(k), lang.StyleVariableValue(k));
                FlushStyleVariables();   // one pass for the whole list, no tween into the start look
                _instantResolve = false;
            }
            _Retranslate();

            for (int s = 0; s < _signalCount; s++) ApplyState(s);
            for (int g = 0; g < groups; g++)
            {
                for (int p = 0; p < pageGroupCount[g]; p++) PageHideInstant(pageElem[pageGroupStart[g] + p]);
                SelectPage(g, pageGroupDefault[g], false);
            }
            for (int s = 0; s < selects; s++) RenderSelect(s);

            if (startHidden) HideInstant(); else ShowInstant();
            _AfterStart();
            OnStart();
            _startDone = true;
            // The prefab is baked for the widest translation; the first solve lays the current
            // language and the initial binding values out before the first frame is drawn.
            if (_layoutReady)
            {
                _layoutDirty = true;
                _AuiSolveLayout();
            }
        }

        /// <summary>
        /// A view on a non-default page (or any inactive object) has not had its Start yet when a
        /// parent writes to it, and its runtime arrays are still null. Every public entry and every
        /// generated setter starts the view first; _AuiStart is idempotent, so the later Start is a no-op.
        ///
        /// UDON HAS NO CALL STACK FOR PARAMETERS. A method's arguments live in heap slots, so when
        /// _AuiStart runs OnStart and OnStart writes the same property, the outer call's `value`
        /// is overwritten by the inner one. The EnsureStartedX helpers park the outer value in a
        /// field before starting and hand it back after; the field is only written while the view
        /// is not yet started, which is exactly once, so the inner calls cannot touch it. The
        /// outcome is the intuitive one: a write made before Start survives OnStart's defaults.
        /// </summary>
        public void EnsureStarted()
        {
            if (!_started) _AuiStart();
        }

        protected int _auiStashI, _auiStashI2;
        protected bool _auiStashB;
        protected float _auiStashF;
        protected string _auiStashS, _auiStashS2;
        protected Color _auiStashC;
        protected Texture _auiStashT;
        protected Rect _auiStashR;

        protected string EnsureStartedS(string v) { if (_started) return v; _auiStashS = v; _AuiStart(); return _auiStashS; }
        protected Color EnsureStartedC(Color v) { if (_started) return v; _auiStashC = v; _AuiStart(); return _auiStashC; }
        protected int EnsureStartedI(int v) { if (_started) return v; _auiStashI = v; _AuiStart(); return _auiStashI; }
        protected float EnsureStartedF(float v) { if (_started) return v; _auiStashF = v; _AuiStart(); return _auiStashF; }
        protected bool EnsureStartedB(bool v) { if (_started) return v; _auiStashB = v; _AuiStart(); return _auiStashB; }
        protected Texture EnsureStartedT(Texture v) { if (_started) return v; _auiStashT = v; _AuiStart(); return _auiStashT; }
        protected Rect EnsureStartedR(Rect v) { if (_started) return v; _auiStashR = v; _AuiStart(); return _auiStashR; }

        /// <summary>Generated code applies initial binding values here.</summary>
        protected virtual void _AfterStart()
        {
        }

        /// <summary>Author hook: runs once after the view is wired and its initial values applied.</summary>
        protected virtual void OnStart()
        {
        }

        /// <summary>Author hook: runs whenever the language changes (after the keyed texts repaint).</summary>
        protected virtual void OnRetranslate()
        {
        }

        private bool Bad(int length, int n)
        {
            return length != n;
        }

        private bool Tweens()
        {
            if (_reducedMotion) return false;
            if (_tweensCached) return _tweensOk;
            if (lang == null || !lang.ProbeDone()) return false; // not decided yet: instant, do not cache
            _tweensOk = lang.TweensAvailable();
            _tweensCached = true;
            return _tweensOk;
        }

        // ================================================================ visibility

        public void Show()
        {
            EnsureStarted();
            _seq++;
            if (content == null) return;
            bool resume = content.activeSelf;
            content.SetActive(true);
            if (contentGroup != null) { contentGroup.blocksRaycasts = true; contentGroup.interactable = true; }
            _visible = true;
            Enter(contentGroup, contentRect, showKind, showDur, slideFrom, scaleFrom, contentRect != null ? BasePos(contentRect) : Vector2.zero, resume, true, ref _fadeH, ref _scaleH, ref _slideH);
            ScheduleSnap(showDur);
            MarkLayoutDirty();
            StartNativeFitGrids();
            StartModalPopupFollow();
            WakeChildViews(0);
            if (attach != null) attach._OnViewShown();
            OnShown();
        }

        public void Hide()
        {
            EnsureStarted();
            // A repeated Hide must not invalidate the pending exit callback.
            if (content == null || !_visible) return;
            _seq++;
            if (contentGroup != null) { contentGroup.blocksRaycasts = false; contentGroup.interactable = false; }
            _visible = false;
            CloseSelect();
            ResetPointerStates();
            FinishBoundVisibilityMotion();
            Exit(contentGroup, contentRect, showKind, hideDur, slideFrom, scaleFrom, contentRect != null ? BasePos(contentRect) : Vector2.zero, ref _fadeH, ref _scaleH, ref _slideH);
            ScheduleSnap(hideDur);
            if (attach != null) attach._OnViewHidden();
            OnHidden();
        }

        public void ShowInstant()
        {
            EnsureStarted();   // _AuiStart calls this itself with _started already true, so no re-entry
            _seq++;
            _viewSnapAt = NoMotionDeadline;
            if (content == null) return;
            KillViewTweens();
            content.SetActive(true);
            SnapShown(contentGroup, contentRect, contentRect != null ? BasePos(contentRect) : Vector2.zero);
            _visible = true;
            MarkLayoutDirty();
            StartNativeFitGrids();
            StartModalPopupFollow();
            WakeChildViews(0);
            if (attach != null) attach._OnViewShown();
            OnShown();
        }

        public void HideInstant()
        {
            EnsureStarted();
            _seq++;
            _viewSnapAt = NoMotionDeadline;
            if (content == null) return;
            KillViewTweens();
            FinishBoundVisibilityMotion();
            CloseSelect();
            ResetPointerStates();
            SnapHidden(contentGroup);
            content.SetActive(false);
            _visible = false;
            if (attach != null) attach._OnViewHidden();
            OnHidden();
        }

        // ================================================================ attach

        /// <summary>
        /// Change how the view follows the local player: ATTACH_*. Needs &lt;view attach="..."&gt; in the
        /// markup (attach="none" is enough), because the component that does the moving is baked.
        /// </summary>
        public void SetAttach(int mode)
        {
            if (!HasAttach()) return;
            if (mode < ATTACH_NONE || mode > ATTACH_FRONT) { WarnOnce("attach-mode", "SetAttach(" + mode + ") is not an ATTACH_* value."); return; }
            attach.mode = mode;
            attach._OnChanged();
        }

        /// <summary>ATTACH_*, or ATTACH_NONE for a view built without attach.</summary>
        public int GetAttach()
        {
            return attach != null ? attach.mode : ATTACH_NONE;
        }

        /// <summary>CORNER_*: where a corner view, or a wrist view on desktop, sits.</summary>
        public void SetAttachCorner(int corner)
        {
            if (!HasAttach()) return;
            if (corner < CORNER_BOTTOM_LEFT || corner > CORNER_TOP_RIGHT) { WarnOnce("attach-corner", "SetAttachCorner(" + corner + ") is not a CORNER_* value."); return; }
            attach.corner = corner;
            attach._OnChanged();
        }

        /// <summary>Metres from the head for corner, follow and front.</summary>
        public void SetAttachDistance(float metres)
        {
            if (!HasAttach()) return;
            attach.distance = Mathf.Clamp(metres, 0.2f, 3f);
            attach._OnChanged();
        }

        /// <summary>Wrist mode: metres from the hand (x right, y up to the view's lower edge, z toward the head).</summary>
        public void SetAttachOffset(Vector3 offset)
        {
            if (!HasAttach()) return;
            attach.wristOffset = offset;
        }

        private bool HasAttach()
        {
            if (attach != null) return true;
            WarnOnce("attach-missing", "this view was built without attach; add attach=\"none\" to its <view> to set one from code.");
            return false;
        }

        public void Toggle()
        {
            if (_visible) Hide(); else Show();
        }

        public bool IsVisible()
        {
            return _visible;
        }

        protected virtual void OnShown()
        {
        }

        protected virtual void OnHidden()
        {
        }

        private void ScheduleSnap(float delay)
        {
            _snapSeq = _seq;
            _viewSnapAt = Time.time + delay + .02f;
            if (!Tweens() || delay <= 0f || showKind == TRANS_NONE) { _viewSnapAt = 0f; _SnapView(); }
            else SendCustomEventDelayedSeconds(nameof(_SnapView), delay + 0.02f);
        }

        /// <summary>Trails every view transition: the final state is applied whether or not the tween ran.</summary>
        public void _SnapView()
        {
            if (_snapSeq != _seq || _viewSnapAt == NoMotionDeadline) return;
            float left = _viewSnapAt - Time.time;
            if (left > .005f) { SendCustomEventDelayedSeconds(nameof(_SnapView), left + .02f); return; }
            _viewSnapAt = NoMotionDeadline;
            KillViewTweens();
            if (content == null) return;
            if (_visible) SnapShown(contentGroup, contentRect, contentRect != null ? BasePos(contentRect) : Vector2.zero);
            else
            {
                SnapHidden(contentGroup);
                content.SetActive(false);
            }
        }

        private void KillViewTweens()
        {
            _fadeH.Kill();
            _scaleH.Kill();
            _slideH.Kill();
        }

        private Vector2 BasePos(RectTransform r)
        {
            // The content rect's baked position is its authoring position; the builder leaves it at zero.
            return Vector2.zero;
        }

        // ================================================================ transitions (shared primitives)

        private void Enter(CanvasGroup g, RectTransform r, int kind, float dur, Vector2 slide, float scale, Vector2 basePos,
                           bool resume, bool profile, ref VRCTweenHandle fadeH, ref VRCTweenHandle scaleH, ref VRCTweenHandle slideH)
        {
            fadeH.Kill(); scaleH.Kill(); slideH.Kill();
            if (g != null) VRCTween.KillAllTweens(g.gameObject);
            if (kind == TRANS_NONE || dur <= 0f || !Tweens() || g == null)
            {
                SnapShown(g, r, basePos);
                return;
            }
            Vector2 from = SlideVector(kind, slide, profile);
            if (!resume) g.alpha = 0f;
            g.blocksRaycasts = true;
            g.interactable = true;
            fadeH = VRCTween.TweenFade(g, 1f, dur, profile ? MotionEase(true, VRCTweenEase.OutQuad) : VRCTweenEase.OutQuad);
            if (r != null && (kind == TRANS_FADE_SCALE || kind == TRANS_SCALE))
            {
                scale = profile ? MotionScale(scale) : scale;
                if (!resume)
                {
                    r.localScale = new Vector3(scale, scale, 1f);
                    if (profile) r.anchoredPosition = basePos + MotionScaleOffset(r, scale);
                }
                VRCTweenEase ease = profile ? MotionEase(true, VRCTweenEase.OutBack) : VRCTweenEase.OutBack;
                scaleH = VRCTween.TweenScale(r, Vector3.one, dur, ease);
                if (profile && _motionOrigin >= 0) slideH = VRCTween.TweenAnchorPos(r, basePos, dur, ease);
            }
            if (r != null && (kind == TRANS_FADE_SLIDE || kind >= TRANS_SLIDE_LEFT && kind <= TRANS_SLIDE_DOWN))
            {
                if (!resume) r.anchoredPosition = basePos + from;
                slideH = VRCTween.TweenAnchorPos(r, basePos, dur, profile ? MotionEase(true, VRCTweenEase.OutCubic) : VRCTweenEase.OutCubic);
            }
        }

        private void Exit(CanvasGroup g, RectTransform r, int kind, float dur, Vector2 slide, float scale, Vector2 basePos,
                          ref VRCTweenHandle fadeH, ref VRCTweenHandle scaleH, ref VRCTweenHandle slideH)
        {
            fadeH.Kill(); scaleH.Kill(); slideH.Kill();
            if (g != null) VRCTween.KillAllTweens(g.gameObject);
            if (kind == TRANS_NONE || dur <= 0f || !Tweens() || g == null)
            {
                SnapHidden(g);
                return;
            }
            fadeH = VRCTween.TweenFade(g, 0f, dur, MotionEase(false, VRCTweenEase.InQuad));
            if (r != null && (kind == TRANS_FADE_SCALE || kind == TRANS_SCALE))
            {
                scale = MotionScale(scale);
                VRCTweenEase ease = MotionEase(false, VRCTweenEase.InQuad);
                scaleH = VRCTween.TweenScale(r, new Vector3(scale, scale, 1f), dur, ease);
                if (_motionOrigin >= 0) slideH = VRCTween.TweenAnchorPos(r, basePos + MotionScaleOffset(r, scale), dur, ease);
            }
            if (r != null && (kind == TRANS_FADE_SLIDE || kind >= TRANS_SLIDE_LEFT && kind <= TRANS_SLIDE_DOWN))
                slideH = VRCTween.TweenAnchorPos(r, basePos + SlideVector(kind, slide, true), dur, MotionEase(false, VRCTweenEase.InCubic));
        }

        private Vector2 SlideVector(int kind, Vector2 configured, bool profile)
        {
            Vector2 direction = configured;
            if (kind == TRANS_SLIDE_LEFT) direction = new Vector2(40f, 0f);
            else if (kind == TRANS_SLIDE_RIGHT) direction = new Vector2(-40f, 0f);
            else if (kind == TRANS_SLIDE_UP) direction = new Vector2(0f, -40f);
            else if (kind == TRANS_SLIDE_DOWN) direction = new Vector2(0f, 40f);
            else if (profile)
            {
                float length = configured.magnitude;
                if (_motionDirection == 1) direction = new Vector2(length, 0);
                else if (_motionDirection == 2) direction = new Vector2(-length, 0);
                else if (_motionDirection == 3) direction = new Vector2(0, -length);
                else if (_motionDirection == 4) direction = new Vector2(0, length);
            }
            return profile && _motionDistance >= 0f ? direction.normalized * _motionDistance : direction;
        }

        private void SnapShown(CanvasGroup g, RectTransform r, Vector2 basePos)
        {
            if (g != null) { g.alpha = 1f; g.blocksRaycasts = true; g.interactable = true; }
            if (r != null) { r.localScale = Vector3.one; r.anchoredPosition = basePos; }
        }

        private void SnapHidden(CanvasGroup g)
        {
            if (g != null) { g.alpha = 0f; g.blocksRaycasts = false; g.interactable = false; }
        }

        // ================================================================ signals

        /// <summary>Called by AuiSignal. Pointer kinds update state styles; click/value go to generated dispatch.</summary>
        public void _OnSignal(int id, int kind)
        {
            if (_broken || id < 0 || id >= _signalCount) return;
            int previousState = ResolveState(id);
            if (kind == SIG_ENTER) _hover[id] = true;
            else if (kind == SIG_EXIT) { _hover[id] = false; _press[id] = false; }
            else if (kind == SIG_DOWN) _press[id] = true;
            else if (kind == SIG_UP) _press[id] = false;

            if (kind != SIG_CLICK && kind != SIG_VALUE)
            {
                if(kind==SIG_ENTER) BeginTooltip(id);
                else if(kind==SIG_EXIT||kind==SIG_DOWN) _CancelTooltip(id);
                ApplyStateDelta(id,previousState);
                _Dispatch(id, kind);
                return;
            }
            if (_disabled[id]) return;

            int e = sigElem[id];
            int k = elemKind != null && e < elemKind.Length ? elemKind[e] : KIND_NONE;
            if (kind == SIG_CLICK)
            {
                if (k == KIND_TOGGLE) { _toggleOn[e] = !_toggleOn[e]; SetSelected(id, _toggleOn[e]); }
                else if (k == KIND_TAB) { ClickTab(id); }
                else if (k == KIND_OPTION) { ClickOption(e); }
                else if (k == KIND_INPUT) { ArmInput(e); }
                else if (k == KIND_SELECT) { ToggleSelect(e); }
                else if (k == KIND_SCRIM) { CloseSelect(); }
                else if (k == KIND_MODAL_SCRIM) { ClickModalScrim(e); }
            }
            _Dispatch(id, kind);
        }

        /// <summary>Generated: maps a signal to the author's handler.</summary>
        protected virtual void _Dispatch(int id, int kind)
        {
        }

        private void ResetPointerStates()
        {
            _CancelTooltip(_tooltipOwner);
            for (int i = 0; i < _signalCount; i++)
            {
                if (!_hover[i] && !_press[i]) continue;
                int previous = ResolveState(i);
                _hover[i] = false;
                _press[i] = false;
                ApplyStateDelta(i,previous);
            }
        }

        // ================================================================ contextual tooltips
        private bool TooltipValid(int id)
        {
            if(id<0||id>=_signalCount||tooltipElem==null||id>=tooltipElem.Length||tooltipElem[id]<0||
                tooltipDelay==null||id>=tooltipDelay.Length||tooltipViewport==null||id>=tooltipViewport.Length)return false;
            int e=tooltipElem[id], owner=sigElem[id];
            return e<elemObjects.Length&&owner>=0&&owner<elemObjects.Length&&elemObjects[e]!=null&&elemObjects[owner]!=null;
        }

        private bool TooltipCanShow(int id)
        {
            return TooltipValid(id)&&_visible&&_openSelect<0&&_hover[id]&&!_press[id]&&!_disabled[id]&&
                elemObjects[sigElem[id]].activeInHierarchy;
        }

        private void BeginTooltip(int id)
        {
            if(!TooltipCanShow(id)||_tooltipOwner==id)return;
            _CancelTooltip(_tooltipOwner);
            _tooltipOwner=id;
            _tooltipAt=Time.time+tooltipDelay[id];
            if(tooltipDelay[id]<=0f)_TooltipDue();
            else SendCustomEventDelayedSeconds(nameof(_TooltipDue), tooltipDelay[id]);
        }

        // A delayed Udon event has no argument. Ignore early callbacks left by
        // a previous hover; the new trigger has scheduled its own due event.
        public void _TooltipDue()
        {
            int id=_tooltipOwner;
            if(!TooltipCanShow(id)){_CancelTooltip(id);return;}
            if(Time.time+0.001f<_tooltipAt)return;
            int e=tooltipElem[id];
            if(elemObjects[e].activeSelf)return;
            elemRects[e].anchoredPosition=elemBasePos[e];
            elemObjects[e].SetActive(true);
            if(tooltipViewport[id])
            {
                FitTooltip(e);
                if(!_tooltipFollowPending)
                {
                    _tooltipFollowPending=true;
                    SendCustomEventDelayedFrames(nameof(_TooltipFollow), 1);
                }
            }
        }

        public void _CancelTooltip(int id)
        {
            if(id<0||id!=_tooltipOwner)return;
            _tooltipOwner=-1;
            if(!TooltipValid(id))return;
            int e=tooltipElem[id];
            elemObjects[e].SetActive(false);
            elemRects[e].anchoredPosition=elemBasePos[e];
        }

        private void CancelTooltipUnder(int root)
        {
            if(!TooltipValid(_tooltipOwner)||elemSubtreeEnd==null||root<0||root>=elemSubtreeEnd.Length)return;
            int owner=sigElem[_tooltipOwner];
            if(owner>=root&&owner<elemSubtreeEnd[root])_CancelTooltip(_tooltipOwner);
        }

        // Only an open viewport-fitted tooltip follows layout. No idle Update.
        public void _TooltipFollow()
        {
            _tooltipFollowPending=false;
            int id=_tooltipOwner;
            if(!TooltipCanShow(id)){_CancelTooltip(id);return;}
            if(!tooltipViewport[id]||!elemObjects[tooltipElem[id]].activeSelf)return;
            FitTooltip(tooltipElem[id]);
            _tooltipFollowPending=true;
            SendCustomEventDelayedFrames(nameof(_TooltipFollow), 1);
        }

        private void FitTooltip(int e)
        {
            RectTransform rt=elemRects[e];
            if(rt==null||contentRect==null||rt.parent==null)return;
            rt.anchoredPosition=elemBasePos[e];
            Rect box=rt.rect, bounds=contentRect.rect;
            Vector3 a=contentRect.InverseTransformPoint(rt.TransformPoint(new Vector3(box.xMin,box.yMin,0)));
            Vector3 b=contentRect.InverseTransformPoint(rt.TransformPoint(new Vector3(box.xMin,box.yMax,0)));
            Vector3 c=contentRect.InverseTransformPoint(rt.TransformPoint(new Vector3(box.xMax,box.yMin,0)));
            Vector3 d=contentRect.InverseTransformPoint(rt.TransformPoint(new Vector3(box.xMax,box.yMax,0)));
            float left=Mathf.Min(Mathf.Min(a.x,b.x),Mathf.Min(c.x,d.x));
            float right=Mathf.Max(Mathf.Max(a.x,b.x),Mathf.Max(c.x,d.x));
            float bottom=Mathf.Min(Mathf.Min(a.y,b.y),Mathf.Min(c.y,d.y));
            float top=Mathf.Max(Mathf.Max(a.y,b.y),Mathf.Max(c.y,d.y));
            float x=right-left>bounds.width?bounds.center.x-(left+right)*.5f:Mathf.Max(0,bounds.xMin-left)+Mathf.Min(0,bounds.xMax-right);
            float y=top-bottom>bounds.height?bounds.center.y-(bottom+top)*.5f:Mathf.Max(0,bounds.yMin-bottom)+Mathf.Min(0,bounds.yMax-top);
            Vector3 offset=rt.parent.InverseTransformVector(contentRect.TransformVector(new Vector3(x,y,0)));
            rt.anchoredPosition=elemBasePos[e]+new Vector2(offset.x,offset.y);
        }

        // ================================================================ state styles

        public bool GetToggle(int elem)
        {
            elem = EnsureStartedI(elem);
            return elem >= 0 && elem < _toggleOn.Length && _toggleOn[elem];
        }

        public void SetToggle(int elem, bool on)
        {
            if (!_started) { _auiStashI = elem; _auiStashB = on; _AuiStart(); elem = _auiStashI; on = _auiStashB; }
            if (elem < 0 || elem >= _toggleOn.Length) return;
            _toggleOn[elem] = on;
            int id = elemSignal[elem];
            if (id >= 0) SetSelected(id, on);
        }

        public void SetSelected(int id, bool on)
        {
            if (!_started) { _auiStashI = id; _auiStashB = on; _AuiStart(); id = _auiStashI; on = _auiStashB; }
            if (id < 0 || id >= _signalCount) return;
            SetSelectedCore(id,on,ResolveState(id));
        }

        private void SetSelectedCore(int id, bool on, int previousState)
        {
            _selected[id] = on;
            int e=sigElem[id];
            if(elemSelectionMark!=null&&e>=0&&e<elemSelectionMark.Length&&elemSelectionMark[e]!=null&&
                elemSelectionMark[e].enabled!=on) elemSelectionMark[e].enabled=on;
            ApplyStateDelta(id,previousState);
        }

        public bool IsSelected(int id)
        {
            id = EnsureStartedI(id);
            return id >= 0 && id < _signalCount && _selected[id];
        }

        public void SetEnabled(int id, bool on)
        {
            if (!_started) { _auiStashI = id; _auiStashB = on; _AuiStart(); id = _auiStashI; on = _auiStashB; }
            if (id < 0 || id >= _signalCount) return;
            int previousState = ResolveState(id);
            _disabled[id] = !on;
            if(!on)_CancelTooltip(id);
            int e = sigElem[id];
            if (elemButtons != null && elemButtons[e] != null && elemButtons[e].interactable != on) elemButtons[e].interactable = on;
            if (elemSliders != null && elemSliders[e] != null && elemSliders[e].interactable != on) elemSliders[e].interactable = on;
            ApplyStateDelta(id,previousState);
        }

        public void SetEnabledElem(int elem, bool on)
        {
            if (elem < 0 || elemSignal == null || elem >= elemSignal.Length) return;
            // A colorpicker has no signal; its own behaviour refuses presses while disabled.
            if (elemColorPickers != null && elem < elemColorPickers.Length && elemColorPickers[elem] != null)
                elemColorPickers[elem].SetInteractable(on);
            SetEnabled(elemSignal[elem], on);
        }

        private Transform NativeFlowTransform(int e)
        {
            if(nativeFlowSlots!=null&&e>=0&&e<nativeFlowSlots.Length&&nativeFlowSlots[e]!=null)
                return nativeFlowSlots[e].transform;
            return elemObjects[e].transform;
        }

        private void SetFlowActive(int e,bool on)
        {
            GameObject slot=nativeFlowSlots!=null&&e>=0&&e<nativeFlowSlots.Length?nativeFlowSlots[e]:null;
            if(on&&slot!=null&&!slot.activeSelf)slot.SetActive(true);
            if(elemObjects[e].activeSelf!=on)elemObjects[e].SetActive(on);
            if(!on&&slot!=null&&slot.activeSelf)slot.SetActive(false);
            if(nativeBetweenGaps!=null&&e>=0&&e<nativeBetweenGaps.Length&&nativeBetweenGaps[e]!=null&&layParent!=null&&e<layParent.Length)
                RefreshNativeBetween(layParent[e]);
        }

        // Unity owns measurement, shrink and surplus distribution. Only gap
        // participation changes, using the existing linked children.
        private void RefreshNativeBetween(int parent)
        {
            if(parent<0||nativeBetweenGaps==null||nativeBetweenGaps.Length!=elemObjects.Length||
                layFirstChild==null||parent>=layFirstChild.Length||layNextSibling==null||
                layGrow==null||layFlags==null)return;
            bool distribute=true;
            for(int c=layFirstChild[parent];c>=0;c=layNextSibling[c])
                if(nativeBetweenGaps[c]!=null&&elemObjects[c]!=null&&elemObjects[c].activeSelf&&layGrow[c]>0)
                    {distribute=false;break;}
            bool seen=false,row=(layFlags[parent]&LF_ROW)!=0;
            float flex=distribute?1f:0f;
            for(int c=layFirstChild[parent];c>=0;c=layNextSibling[c])
            {
                LayoutElement gap=nativeBetweenGaps[c];
                if(gap==null)continue;
                bool visible=elemObjects[c]!=null&&elemObjects[c].activeSelf;
                bool active=visible&&seen;
                if(gap.gameObject.activeSelf!=active)gap.gameObject.SetActive(active);
                if(row){if(gap.flexibleWidth!=flex)gap.flexibleWidth=flex;}
                else if(gap.flexibleHeight!=flex)gap.flexibleHeight=flex;
                if(visible)seen=true;
            }
        }

        public void SetActiveElem(int elem, bool on)
        {
            // Before the start, _AuiLayoutInit would reset _shown from the baked flags and the
            // solver would keep reserving the space of an element the author just hid.
            if (!_started) { _auiStashI = elem; _auiStashB = on; _AuiStart(); elem = _auiStashI; on = _auiStashB; }
            if (elemObjects == null || elem < 0 || elem >= elemObjects.Length || elemObjects[elem] == null) return;
            if(!on)CancelTooltipUnder(elem);
            SetFlowActive(elem,on);
            _AuiLayoutShown(elem, on);
        }

        // State resolution and application live in AuiView.Styles.cs (runtime cascade).

        // ================================================================ pages

        private void ClickTab(int id)
        {
            if (pageTabSig == null) return;
            for (int p = 0; p < pageTabSig.Length; p++)
            {
                if (pageTabSig[p] != id) continue;
                int g = GroupOfPage(p);
                if (g >= 0) SelectPage(g, p - pageGroupStart[g], true);
                return;
            }
        }

        private int GroupOfPage(int pageIndex)
        {
            for (int g = 0; g < pageGroupStart.Length; g++)
                if (pageIndex >= pageGroupStart[g] && pageIndex < pageGroupStart[g] + pageGroupCount[g]) return g;
            return -1;
        }

        public int GetPage(int group)
        {
            group = EnsureStartedI(group);
            return group >= 0 && group < _pageCur.Length ? _pageCur[group] : -1;
        }

        /// <summary>Show one page of a group. <paramref name="notify"/> = call the generated hook (false when set from code).</summary>
        public void SelectPage(int group, int page, bool notify)
        {
            if (!_started) { _auiStashI = group; _auiStashI2 = page; _auiStashB = notify; _AuiStart(); group = _auiStashI; page = _auiStashI2; notify = _auiStashB; }
            if (pageGroupStart == null || group < 0 || group >= pageGroupStart.Length) return;
            if (page < 0 || page >= pageGroupCount[group]) return;
            if (page == _pageCur[group]) return;
            _CancelTooltip(_tooltipOwner);
            int old = _pageCur[group];
            _pageCur[group] = page;
            _pageSeq[group]++;
            int start = pageGroupStart[group];
            if (old >= 0)
            {
                if (pageTabSig[start + old] >= 0) SetSelected(pageTabSig[start + old], false);
                if (_pagePending[group] != old) PageExit(start + old);
            }
            _pagePending[group] = -1;
            if (pageTabSig[start + page] >= 0) SetSelected(pageTabSig[start + page], true);
            // The snap trails the ENTER, so in sequential mode it is two durations out: the exit,
            // then the enter. Scheduled at one duration it fired 20 ms into the enter fade and
            // snapped the page to full alpha while the tween was still climbing from zero, a
            // visible flash on every sequential page change in the live client.
            float snapIn = pageDur + 0.02f;
            if (pageGroupMode[group] == PAGE_SEQUENTIAL && old >= 0 && pageDur > 0f && Tweens())
            {
                _pagePending[group] = page;
                _pageEnterAt[group] = Time.time + pageDur;
                SendCustomEventDelayedSeconds(nameof(_PageEnterPending), pageDur);
                snapIn += pageDur;
            }
            else PageEnter(start + page);
            // A delayed event carries no arguments: the due time per group is the guard. Two tab
            // clicks 100 ms apart schedule two snaps; the first fires before the second one's due
            // time and skips the group instead of snapping a half-run tween to its end state.
            _pageSnapAt[group] = Time.time + snapIn;
            if (_reducedMotion || pageDur <= 0f) { _pageSnapAt[group] = 0f; _PageSnap(); }
            else SendCustomEventDelayedSeconds(nameof(_PageSnap), snapIn);
            if (notify) _OnPageChanged(group, page);
        }

        /// <summary>Generated: forwards to the author's tabs onchange handler and updates the binding.</summary>
        protected virtual void _OnPageChanged(int group, int page)
        {
        }

        public void _PageEnterPending()
        {
            float rearm = 0f;
            for (int g = 0; g < _pagePending.Length; g++)
            {
                int p = _pagePending[g];
                if (p < 0) continue;
                float left = _pageEnterAt[g] - Time.time;
                if (left > .005f) { if (rearm == 0f || left < rearm) rearm = left; continue; }
                _pagePending[g] = -1;
                if (_pageCur[g] == p)
                {
                    PageEnter(pageGroupStart[g] + p);
                    _pageSnapAt[g] = Time.time + pageDur + .02f;
                    SendCustomEventDelayedSeconds(nameof(_PageSnap), pageDur + .02f);
                }
            }
            if (rearm > 0f) SendCustomEventDelayedSeconds(nameof(_PageEnterPending), rearm);
        }

        public void _PageSnap()
        {
            if (_broken || _pageSnapAt == null) return;
            // Books another snap for a group that is not due, because this may be its last one, fired
            // early: a tab click is booked one frame behind Time.time (see _ModalSnap). Skipping left
            // the old page active and faded out for good.
            float rearm = 0f;
            for (int g = 0; g < pageGroupStart.Length; g++)
            {
                if (_pagePending[g] >= 0 || _pageSnapAt[g] == NoMotionDeadline) continue;
                float left = _pageSnapAt[g] - Time.time;
                if (left > 0.005f) // a change is still in flight
                {
                    if (rearm == 0f || left < rearm) rearm = left;
                    continue;
                }
                _pageSnapAt[g] = NoMotionDeadline;
                int start = pageGroupStart[g];
                for (int p = 0; p < pageGroupCount[g]; p++)
                {
                    int e = pageElem[start + p];
                    bool cur = p == _pageCur[g];
                    if (cur)
                    {
                        if (elemObjects[e] != null) VRCTween.KillAllTweens(elemObjects[e]);
                        SnapShown(elemGroups[e], elemRects[e], elemBasePos[e]);
                    }
                    else PageHideInstant(e);
                }
            }
            if (rearm > 0f) SendCustomEventDelayedSeconds(nameof(_PageSnap), rearm);
        }

        private void PageEnter(int pageIndex)
        {
            int e = pageElem[pageIndex];
            bool resume = elemObjects[e] != null && elemObjects[e].activeSelf;
            if (elemObjects[e] != null) elemObjects[e].SetActive(true);
            VRCTweenHandle a = new VRCTweenHandle(), b = new VRCTweenHandle(), c = new VRCTweenHandle();
            Enter(elemGroups[e], elemRects[e], pageKind[pageIndex], pageDur, new Vector2(0f, -24f), 0.96f, elemBasePos[e], resume, true, ref a, ref b, ref c);
            MarkLayoutDirty();   // texts on the page that changed while it was inactive get measured now
            WakeChildViews(e);   // and nested views on the page measure theirs
        }

        private void PageExit(int pageIndex)
        {
            int e = pageElem[pageIndex];
            if (elemSubtreeEnd != null && e >= 0 && e < elemSubtreeEnd.Length)
                InvalidateModalPopupOwners(e, elemSubtreeEnd[e]);
            if (elemGroups[e] != null) { elemGroups[e].blocksRaycasts = false; elemGroups[e].interactable = false; }
            VRCTweenHandle a = new VRCTweenHandle(), b = new VRCTweenHandle(), c = new VRCTweenHandle();
            Exit(elemGroups[e], elemRects[e], pageKind[pageIndex], pageDur, new Vector2(0f, -24f), 0.96f, elemBasePos[e], ref a, ref b, ref c);
        }

        private void PageHideInstant(int e)
        {
            if (elemObjects[e] != null) VRCTween.KillAllTweens(elemObjects[e]);
            SnapHidden(elemGroups[e]);
            if (elemRects[e] != null) { elemRects[e].localScale = Vector3.one; elemRects[e].anchoredPosition = elemBasePos[e]; }
            if (elemObjects[e] != null) elemObjects[e].SetActive(false);
        }

        // ================================================================ repeats

        public int GetRepeatCount(int repeat)
        {
            repeat = EnsureStartedI(repeat);
            return repeat >= 0 && repeat < _repeatCount.Length ? _repeatCount[repeat] : 0;
        }

        public void SetRepeatCount(int repeat, int count)
        {
            if (!_started) { _auiStashI = repeat; _auiStashI2 = count; _AuiStart(); repeat = _auiStashI; count = _auiStashI2; }
            if (!CanPageRepeat(repeat)) return;
            StopVirtualRepeat(repeat);
            int countClamped = Mathf.Clamp(count, 0, repeatMax[repeat]);
            bool remapped = _repeatPageStart[repeat] != 0;
            _repeatPageStart[repeat] = 0;
            _repeatDataCount[repeat] = countClamped;
            ApplyRepeatCount(repeat, countClamped, remapped);
        }

        private bool CanPageRepeat(int repeat)
        {
            return _repeatCount != null && repeatFirst != null && repeatMax != null &&
                repeat >= 0 && repeat < _repeatCount.Length && repeat < repeatFirst.Length &&
                repeat < repeatMax.Length && repeatMax[repeat] > 0 && !IsTemplate(repeat);
        }

        /// <summary>Find the repeat index using its generated E_ID constant, without depending on declaration order.</summary>
        public int RepeatIndexForElement(int elem)
        {
            if (elem < 0 || repeatElem == null) return -1;
            for (int r = 0; r < repeatElem.Length; r++)
                if (repeatElem[r] == elem) return r;
            return -1;
        }

        /// <summary>
        /// Display a page of a data set using the repeat's existing max slots. Returns the first
        /// data index, or -1 for an invalid repeat. A page is zero-based; requests are clamped.
        /// Generated setters and handler row arguments remain slot-local. Bind each visible slot
        /// with its new data and use RepeatDataIndex to resolve a click to the data set.
        /// The view/controller retains ownership of data, stable IDs and item state.
        /// </summary>
        public int SetRepeatPage(int repeat, int total, int page)
        {
            if (!_started)
            {
                _auiStashI = repeat; _auiStashI2 = total; _repeatPageStash = page;
                _AuiStart(); repeat = _auiStashI; total = _auiStashI2; page = _repeatPageStash;
            }
            if (!CanPageRepeat(repeat)) return -1;
            StopVirtualRepeat(repeat);
            int capacity = repeatMax[repeat];
            total = Mathf.Max(0, total);
            // Integer ceiling avoids float precision loss and overflow for large catalogs.
            int last = total == 0 ? 0 : (total - 1) / capacity;
            page = Mathf.Clamp(page, 0, last);
            int first = page * capacity;
            bool remapped = first != _repeatPageStart[repeat];
            _repeatPageStart[repeat] = first;
            _repeatDataCount[repeat] = total;
            ApplyRepeatCount(repeat, Mathf.Min(capacity, total - first), remapped);
            return first;
        }

        /// <summary>Current zero-based page. Empty lists have page zero.</summary>
        public int GetRepeatPage(int repeat)
        {
            repeat = EnsureStartedI(repeat);
            return CanPageRepeat(repeat) && !VirtualRepeatActive(repeat) ? _repeatPageStart[repeat] / repeatMax[repeat] : -1;
        }

        /// <summary>Number of pages; an empty list has one empty page for navigation.</summary>
        public int GetRepeatPageCount(int repeat)
        {
            repeat = EnsureStartedI(repeat);
            if (!CanPageRepeat(repeat) || VirtualRepeatActive(repeat)) return 0;
            int total = _repeatDataCount[repeat];
            return total == 0 ? 1 : 1 + (total - 1) / repeatMax[repeat];
        }

        /// <summary>Map a visible slot to its current data index, or -1 for an inactive slot.</summary>
        public int RepeatDataIndex(int repeat, int row)
        {
            if (!_started) { _auiStashI = repeat; _auiStashI2 = row; _AuiStart(); repeat = _auiStashI; row = _auiStashI2; }
            if (!CanPageRepeat(repeat) || row < 0 || row >= _repeatCount[repeat]) return -1;
            return _repeatPageStart[repeat] + row;
        }

        /// <summary>Retire transient interactions before replacing records in existing
        /// physical slots (for example filtering or sorting without changing the count).
        /// Does not modify bindings, selection, visibility or data indices. The controller
        /// still owns data and must call this before rebinding affected slots.</summary>
        public void InvalidateRepeatRows(int repeat, int firstSlot, int count)
        {
            if (!_started) return; // no interactions can have started
            if (!CanPageRepeat(repeat) || firstSlot < 0 || firstSlot >= repeatMax[repeat] || count <= 0) return;
            int length = Mathf.Min(count, repeatMax[repeat] - firstSlot);
            int stride = repeatStride[repeat];
            for (int i = 0; i < length; i++)
                InvalidateRepeatRow(repeatFirst[repeat] + (firstSlot + i) * stride, stride);
        }

        private void InvalidateRepeatRow(int elem, int stride)
        {
            int end = elem + stride;
            if (inputPanel != null) inputPanel.InvalidateRange(this, elem, stride);
            if (_openSelect >= 0)
            {
                int header = selectElem[_openSelect];
                if (header >= elem && header < end) CloseSelect();
            }
            InvalidateModalPopupOwners(elem, end);
            ResetPointerStatesUnder(elem);
        }

        private void ApplyRepeatCount(int repeat, int count, bool remapped)
        {
            int max = repeatMax[repeat], previous = _repeatCount[repeat];
            int first = repeatFirst[repeat], stride = repeatStride[repeat];
            bool changed = previous != count || remapped;
            _repeatCount[repeat] = count;
            // Still check the reserved roots: author code may have changed
            // activeSelf directly. Preserve that repair behavior without
            // invalidating layout on an otherwise unchanged count refresh.
            for (int i = 0; i < max; i++)
            {
                int elem = first + i * stride;
                GameObject go = elemObjects[elem];
                if (go == null) continue;
                bool on = i < count;
                bool active = go.activeSelf;
                // Retire a slot even if its root was independently hidden.
                // Never carry the old record's pointer/edit session onto a new one.
                if (remapped || (!on && (active || i < previous)))
                {
                    InvalidateRepeatRow(elem, stride);
                    active = go.activeSelf;
                }
                if (active != on)
                {
                    go.SetActive(on);
                    changed = true;
                }
            }
            if (repeatEmpty != null && repeatEmpty[repeat] != null && repeatEmpty[repeat].activeSelf != (count == 0))
            {
                repeatEmpty[repeat].SetActive(count == 0);
                changed = true;
            }
            if (changed) MarkLayoutDirty();
        }

        // ================================================================ native repeat virtualization

        private bool CanVirtualRepeat(int repeat)
        {
            return !layoutEnabled && CanPageRepeat(repeat) && repeatVirtualScroll != null &&
                repeatVirtualBefore != null && repeatVirtualAfter != null && repeatVirtualPitch != null && repeatVirtualGap != null &&
                repeat < repeatVirtualScroll.Length && repeat < repeatVirtualBefore.Length && repeat < repeatVirtualAfter.Length &&
                repeat < repeatVirtualPitch.Length && repeat < repeatVirtualGap.Length &&
                repeatVirtualScroll[repeat] != null && repeatVirtualScroll[repeat].content != null &&
                repeatVirtualScroll[repeat].viewport != null && repeatVirtualBefore[repeat] != null &&
                repeatVirtualAfter[repeat] != null && repeatVirtualPitch[repeat] > 0f;
        }

        private bool VirtualRepeatActive(int repeat)
        {
            return _repeatVirtualActive != null && repeat >= 0 && repeat < _repeatVirtualActive.Length && _repeatVirtualActive[repeat];
        }

        /// <summary>Configure a virtual=true repeat for total records and scroll to the beginning.
        /// The window callback fills the existing local rows. No data or objects are allocated per record.
        /// False leaves the previous window intact (invalid repeat or excessive physical extent).</summary>
        public bool SetVirtualRepeatCount(int repeat, int total)
        {
            if (!_started) { _auiStashI = repeat; _auiStashI2 = total; _AuiStart(); repeat = _auiStashI; total = _auiStashI2; }
            return ConfigureVirtualRepeat(repeat, total, true);
        }

        private bool ConfigureVirtualRepeat(int repeat, int total, bool notify)
        {
            if (!CanVirtualRepeat(repeat)) return false;
            total = Mathf.Max(0, total);
            if (total * repeatVirtualPitch[repeat] > VirtualExtentLimit) return false;
            if (_repeatVirtualActive == null) _repeatVirtualActive = new bool[_repeatCount.Length];
            _repeatVirtualActive[repeat] = true;
            _repeatDataCount[repeat] = total;
            var scroll = repeatVirtualScroll[repeat];
            scroll.velocity = Vector2.zero;
            Vector2 at = scroll.content.anchoredPosition;
            if (at.x != 0f || at.y != 0f) scroll.content.anchoredPosition = Vector2.zero;
            UpdateVirtualRepeat(repeat, true, notify);
            return true;
        }

        /// <summary>Scroll a configured virtual repeat to a record (clamped to the scroll bounds).</summary>
        public bool ScrollVirtualRepeatTo(int repeat, int dataIndex)
        {
            if (!_started) { _auiStashI = repeat; _auiStashI2 = dataIndex; _AuiStart(); repeat = _auiStashI; dataIndex = _auiStashI2; }
            if (!CanVirtualRepeat(repeat) || !VirtualRepeatActive(repeat)) return false;
            int total = _repeatDataCount[repeat];
            var scroll = repeatVirtualScroll[repeat];
            float offset = Mathf.Clamp(dataIndex, 0, Mathf.Max(0,total-1)) * repeatVirtualPitch[repeat];
            scroll.velocity = Vector2.zero;
            float y = Mathf.Min(offset, VirtualMaxOffset(repeat));
            Vector2 at = scroll.content.anchoredPosition;
            if (at.x != 0f || at.y != y) scroll.content.anchoredPosition = new Vector2(0f, y);
            UpdateVirtualRepeat(repeat, false, true);
            return true;
        }

        private float VirtualMaxOffset(int repeat)
        {
            float extent = Mathf.Max(0f, _repeatDataCount[repeat] * repeatVirtualPitch[repeat] - repeatVirtualGap[repeat]);
            return Mathf.Max(0f, extent - repeatVirtualScroll[repeat].viewport.rect.height);
        }

        /// <summary>Persistent ScrollRect listener. Work is bounded by authored repeat count
        /// and only rebinds rows when their data window changes.</summary>
        public void _AuiVirtualScrollChanged()
        {
            if (!_started || _broken || _repeatVirtualActive == null) return;
            for (int r = 0; r < _repeatVirtualActive.Length; r++)
                if (_repeatVirtualActive[r] && CanVirtualRepeat(r) && repeatVirtualScroll[r].gameObject.activeInHierarchy)
                    UpdateVirtualRepeat(r, false, true);
        }

        private void UpdateVirtualRepeat(int repeat, bool force, bool notify)
        {
            int total = _repeatDataCount[repeat], capacity = repeatMax[repeat];
            float pitch = repeatVirtualPitch[repeat], gap = repeatVirtualGap[repeat];
            var scroll = repeatVirtualScroll[repeat];
            float offset = Mathf.Clamp(scroll.content.anchoredPosition.y, 0f, VirtualMaxOffset(repeat));
            // Keep an overscan row above the viewport, except at either end.
            int first = Mathf.Clamp(Mathf.FloorToInt(offset / pitch) - 1, 0, Mathf.Max(0, total - capacity));
            int count = Mathf.Min(capacity, total - first);
            if (!force && first == _repeatPageStart[repeat] && count == _repeatCount[repeat]) return;
            _repeatPageStart[repeat] = first;
            // Each spacer replaces hidden rows AND their intervening gaps. The native
            // VerticalLayoutGroup supplies the boundary gap itself.
            SetVirtualSpacer(repeatVirtualBefore[repeat], first, pitch, gap);
            SetVirtualSpacer(repeatVirtualAfter[repeat], total - first - count, pitch, gap);
            ApplyRepeatCount(repeat, count, true);
            if (notify) OnVirtualRepeatWindowChanged(repeat, first, count);
        }

        private void SetVirtualSpacer(LayoutElement item, int rows, float pitch, float gap)
        {
            float height = rows > 0 ? rows * pitch - gap : 0f;
            if (item.preferredHeight != height) item.preferredHeight = height;
            if (item.minHeight != height) item.minHeight = height;
            if (item.gameObject.activeSelf != (rows > 0)) item.gameObject.SetActive(rows > 0);
        }

        private void StopVirtualRepeat(int repeat)
        {
            if (!VirtualRepeatActive(repeat)) return;
            _repeatVirtualActive[repeat] = false;
            SetVirtualSpacer(repeatVirtualBefore[repeat], 0, 0, 0);
            SetVirtualSpacer(repeatVirtualAfter[repeat], 0, 0, 0);
            var scroll = repeatVirtualScroll[repeat];
            scroll.velocity = Vector2.zero;
            scroll.content.anchoredPosition = Vector2.zero;
        }

        /// <summary>Override in the view's controller. Rebind local slots 0..count-1 using
        /// the original generated item setters, with data indices first..first+count-1.
        /// Selection and data are controller-owned, as with paginated repeats.</summary>
        protected virtual void OnVirtualRepeatWindowChanged(int repeat, int first, int count) { }

        /// <summary>Element index of a template node in a given row.</summary>
        public int RowElem(int repeat, int row, int offset)
        {
            // -1 rather than an exception: a wrong index here used to halt the whole view for the session.
            if (repeatFirst == null || repeat < 0 || repeat >= repeatFirst.Length) return -1;
            if (row < 0 || row >= repeatMax[repeat] || offset < 0 || offset >= repeatStride[repeat]) return -1;
            return repeatFirst[repeat] + row * repeatStride[repeat] + offset;
        }

        // ================================================================ selects

        /// <summary>Find a visible option by stable identity scoped to a select element.
        /// Returns -1 if missing. Identity prefixes: id:, value:, key:, label:.
        /// This lookup does not dispatch onchange or start the view.</summary>
        public int FindSelectOptionByElement(int headerElem, string identity)
        {
            if (selectElem == null || selectOptionIdentity == null || string.IsNullOrEmpty(identity)) return -1;
            for (int s = 0; s < selectElem.Length; s++)
            {
                if (selectElem[s] != headerElem) continue;
                int count = _selectShown != null && s < _selectShown.Length ? _selectShown[s] :
                    selectOptionShown != null && s < selectOptionShown.Length ? selectOptionShown[s] : selectOptionCount[s];
                int first = selectOptionFirst[s];
                for (int i = 0; i < count; i++)
                    if (first+i < selectOptionIdentity.Length && selectOptionIdentity[first+i] == identity) return i;
                return -1;
            }
            return -1;
        }

        public int GetSelect(int select)
        {
            select = EnsureStartedI(select);
            return select >= 0 && select < _selectValue.Length ? _selectValue[select] : -1;
        }

        /// <summary>Set the chosen option without firing the handler.</summary>
        public void SetSelect(int select, int index)
        {
            if (!_started) { _auiStashI = select; _auiStashI2 = index; _AuiStart(); select = _auiStashI; index = _auiStashI2; }
            if (selectElem == null || select < 0 || select >= selectElem.Length) return;
            if (index < 0) index = 0;
            // Clamped to the rows that are SHOWING, not to capacity: a select that reserved
            // twenty rows and was given four cannot sit on row 17, which is hidden and blank.
            int shown = _selectShown[select];
            if (index >= shown) index = shown - 1;
            if (index < 0) index = 0;
            _selectValue[select] = index;
            RenderSelect(select);
        }

        private void RenderSelect(int select)
        {
            int first = selectOptionFirst[select];
            for (int i = 0; i < selectOptionCount[select]; i++)
            {
                int oe = first + i;
                int sid = elemSignal[oe];
                bool selected=i<_selectShown[select]&&i==_selectValue[select];
                if(sid>=0)
                {
                    // Relabeling or growing a select must not restart every row's tint tween.
                    if(_selected[sid]!=selected)SetSelected(sid,selected);
                    else if(elemSelectionMark!=null&&oe<elemSelectionMark.Length&&elemSelectionMark[oe]!=null&&
                        elemSelectionMark[oe].enabled!=selected)elemSelectionMark[oe].enabled=selected;
                }
            }
            RefreshSelectLabel(select);
        }

        // A label-only edit does not change selection. In particular, filling
        // N reserved options must not scan all N selection marks N times.
        private void RefreshSelectLabel(int select)
        {
            int header = selectElem[select];
            if (elemText[header] == null) return;
            if (_selectShown[select] <= 0)
            {
                if (elemText[header].text != "") elemText[header].text = "";
                return;
            }
            int chosen = selectOptionFirst[select] + _selectValue[select];
            if (elemText[chosen] != null)
            {
                string label = elemText[chosen].text;
                if (elemText[header].text != label) elemText[header].text = label;
            }
        }

        public void SetSelectOptionLabel(int select, int index, string label)
        {
            if (!_started) { _auiStashI = select; _auiStashI2 = index; _auiStashS = label; _AuiStart(); select = _auiStashI; index = _auiStashI2; label = _auiStashS; }
            if (selectElem == null || select < 0 || select >= selectElem.Length) return;
            if (index < 0 || index >= selectOptionCount[select]) return;
            int oe = selectOptionFirst[select] + index;
            if (elemText[oe] != null)
            {
                string escaped = Escape(label);
                if (elemText[oe].text != escaped) elemText[oe].text = escaped;
            }
            if (index < _selectShown[select] && index == _selectValue[select]) RefreshSelectLabel(select);
        }

        public void SetSelectOptionCount(int select, int count)
        {
            if (!_started) { _auiStashI = select; _auiStashI2 = count; _AuiStart(); select = _auiStashI; count = _auiStashI2; }
            if (selectElem == null || select < 0 || select >= selectElem.Length) return;
            int cap = selectOptionCount[select];
            if (count < 0) count = 0;
            if (count > cap) count = cap;
            int first = selectOptionFirst[select];
            for (int i = 0; i < cap; i++)
            {
                GameObject row = elemObjects[first + i];
                if (row != null && row.activeSelf != (i < count)) row.SetActive(i < count);
            }
            _selectShown[select] = count;
            if (_selectValue[select] >= count) SetSelect(select, count - 1);
            else RenderSelect(select); // Restore the first mark/label when an empty select grows.

            // Grow or shrink the popup to the rows that are actually showing. The rows never
            // move (each is baked at its own y), so only the well behind them changes, and it
            // keeps whichever edge it was placed against. Without this a select that reserved
            // twenty rows for four would open a well with sixteen empty rows in it.
            ResizeSelectPopup(select, count);
        }

        private void ResizeSelectPopup(int select, int count)
        {
            if (selectOptionH == null || select >= selectOptionH.Length) return;      // a prefab built before this table existed
            float rowH = selectOptionH[select];
            if (rowH <= 0f) return;
            int pe = selectPopupElem[select];
            if (elemRects == null || pe < 0 || pe >= elemRects.Length) return;
            RectTransform prt = elemRects[pe];
            if (prt == null) return;

            float h = count * rowH + 8f;
            Vector2 size = prt.sizeDelta;
            if (size.y != h) prt.sizeDelta = new Vector2(size.x, h);
            if (!layoutEnabled)
            {
                if (!_AuiPlaceNativeSelect(select) && _openSelect == select) CloseSelect();
                return;
            }
            // Once the solver has placed the header, IT owns the popup's position (PlacePopups
            // follows the live header rect every solve). Placing from the baked edge here as well
            // put the well back where the header was at bake time after a relayout had moved it.
            if (_layoutReady && _solveCount > 0) { PlacePopups(); return; }
            float top = selectPopupUp[select] ? selectPopupEdge[select] - h : selectPopupEdge[select];
            Vector2 at = new Vector2(prt.anchoredPosition.x, -(top + h * 0.5f));
            prt.anchoredPosition = at;
            // The transitions tween from the resting position, so it has to move with the popup
            // or an opened dropdown snaps back to where it used to be.
            elemBasePos[pe] = at;
        }

        private void ToggleSelect(int headerElem)
        {
            int s = SelectOfHeader(headerElem);
            if (s < 0) return;
            if (_openSelect == s) { CloseSelect(); return; }
            CloseSelect();
            if (!layoutEnabled && !_AuiPlaceNativeSelect(s)) return;
            _CancelTooltip(_tooltipOwner);
            _openSelect = s;
            _selectSeq++;
            int pe = selectPopupElem[s];
            if (elemObjects[pe] != null) elemObjects[pe].SetActive(true);
            VRCTweenHandle a = new VRCTweenHandle(), b = new VRCTweenHandle(), c = new VRCTweenHandle();
            Enter(elemGroups[pe], elemRects[pe], TRANS_FADE_SLIDE, 0.12f, new Vector2(0f, 8f), 1f, elemBasePos[pe], false, false, ref a, ref b, ref c);
            if (!layoutEnabled && !_nativeSelectFollowPending)
            {
                _nativeSelectFollowPending = true;
                SendCustomEventDelayedFrames(nameof(_AuiFollowNativeSelect), 1);
            }
        }

        // Only an open native popup follows layout. One pending chain survives rapid reopen.
        public void _AuiFollowNativeSelect()
        {
            _nativeSelectFollowPending = false;
            if (layoutEnabled || _openSelect < 0) return;
            if (!_AuiPlaceNativeSelect(_openSelect)) { CloseSelect(); return; }
            _nativeSelectFollowPending = true;
            SendCustomEventDelayedFrames(nameof(_AuiFollowNativeSelect), 1);
        }

        public void CloseSelect()
        {
            EnsureStarted();
            if (_openSelect < 0) return;
            int pe = selectPopupElem[_openSelect];
            _openSelect = -1;
            _selectSeq++;
            if (elemObjects[pe] != null) VRCTween.KillAllTweens(elemObjects[pe]);
            SnapHidden(elemGroups[pe]);
            if (elemRects[pe] != null) elemRects[pe].anchoredPosition = elemBasePos[pe];
            if (elemObjects[pe] != null) elemObjects[pe].SetActive(false);
        }

        private int SelectOfHeader(int headerElem)
        {
            for (int s = 0; s < selectElem.Length; s++) if (selectElem[s] == headerElem) return s;
            return -1;
        }

        private void ClickOption(int optionElem)
        {
            for (int s = 0; s < selectElem.Length; s++)
            {
                int first = selectOptionFirst[s];
                if (optionElem < first || optionElem >= first + _selectShown[s]) continue;
                _selectValue[s] = optionElem - first;
                RenderSelect(s);
                CloseSelect();
                _OnSelectChanged(s, _selectValue[s]);
                return;
            }
        }

        /// <summary>Generated: forwards to the author's select onchange handler and updates the binding.</summary>
        protected virtual void _OnSelectChanged(int select, int index)
        {
        }

        // ================================================================ input

        /// <summary>AuiInputPanel writes inputResult / inputResultId then calls this.</summary>
        public virtual void _OnInputResult()
        {
        }

        /// <summary>
        /// A &lt;colorpicker&gt; reported: colorResult, colorResultElem and colorResultFinal (released,
        /// versus a frame of a drag) are set. The generated override stores the binding and calls
        /// the element's onchange / oninput.
        /// </summary>
        public virtual void _OnColorResult()
        {
        }

        public virtual void _OnInputCancelled()
        {
        }

        /// <summary>The input's maxlength, or -1 (also for a prefab built before the table existed).</summary>
        public int InputMaxLength(int elem)
        {
            return elemInputMax != null && elem >= 0 && elem < elemInputMax.Length ? elemInputMax[elem] : -1;
        }

        /// <summary>INPUT_TEXT or INPUT_URL for an input element (text for a prefab built before the table existed).</summary>
        public int InputType(int elem)
        {
            return elemInputType != null && elem >= 0 && elem < elemInputType.Length ? elemInputType[elem] : INPUT_TEXT;
        }

        /// <summary>The VRCUrl a url input last submitted, or null. The loadable form of the bound string.</summary>
        public VRCUrl GetInputUrl(int elem)
        {
            return _inputUrl != null && elem >= 0 && elem < _inputUrl.Length ? _inputUrl[elem] : null;
        }

        /// <summary>Set what a url input reopens with (a baked VRCUrl, or one from another field); null clears it.</summary>
        public void SetInputUrl(int elem, VRCUrl url)
        {
            if (!_started) { _auiStashI = elem; _AuiStart(); elem = _auiStashI; }
            if (_inputUrl != null && elem >= 0 && elem < _inputUrl.Length) _inputUrl[elem] = url;
        }

        /// <summary>
        /// Author hook: the VRCUrl a url input opens with. <paramref name="last"/> is what it last
        /// submitted (null at first). Override to seed the field from something else, such as a
        /// baked URL the player types onto the end of; a VRCUrl cannot be built from a string.
        /// </summary>
        protected virtual VRCUrl InputUrlSeed(int elem, VRCUrl last)
        {
            return last;
        }

        /// <summary>
        /// Arm the keyboard panel for an input element from code, exactly as a click on it would:
        /// for a Go button beside the box, or a shortcut that opens the search. Nothing opens
        /// VRChat's keyboard by itself; the player's next click on the armed panel does.
        /// </summary>
        public void OpenInput(int elem)
        {
            if (!_started) { _auiStashI = elem; _AuiStart(); elem = _auiStashI; }
            if (elemKind == null || elem < 0 || elem >= elemKind.Length || elemKind[elem] != KIND_INPUT) return;
            int signal=elemSignal[elem];
            if(signal>=0&&signal<_signalCount&&_disabled[signal])return;
            ArmInput(elem);
        }

        /// <summary>Input adapters report accepted edit sessions through the existing selection cascade.
        /// Legacy fields retain their original styling; this does not commit a value or dispatch a handler.</summary>
        public void SetInputEditing(int elem, bool editing)
        {
            if (!_started || elemKind == null || elemSignal == null ||
                elem < 0 || elem >= elemKind.Length || elem >= elemSignal.Length ||
                elemKind[elem] != KIND_INPUT || !IsProcedural(elem)) return;
            int id=elemSignal[elem];
            if(id<0||id>=_signalCount)return;
            if(editing&&_disabled[id])return;
            int previousState=ResolveState(id);
            if(!editing){_press[id]=false;_hover[id]=false;}
            SetSelectedCore(id,editing,previousState);
        }

        private void ArmInput(int e)
        {
            if (inputPanel == null) return;
            // The stored value is the ESCAPED one (a zero-width space after every '<'). The
            // keyboard gets the raw text back, or every round trip through the bound setter
            // would add one more space: "<3" became "<​3", then "<​​3".
            if (InputType(e) == INPUT_URL) inputPanel.OpenUrl(InputUrlSeed(e, _inputUrl[e]), this, e);
            else inputPanel.OpenTextMax(_inputValue[e].Replace("​", ""), this, e, InputMaxLength(e));
        }

        /// <summary>AuiInputPanel's url submit: inputResultUrl / inputResult / inputResultId are set; remember the url, then the generated _OnInputResult runs.</summary>
        public void _OnInputResultUrl()
        {
            if (_inputUrl != null && inputResultId >= 0 && inputResultId < _inputUrl.Length) _inputUrl[inputResultId] = inputResultUrl;
            _OnInputResult();
        }

        /// <summary>Whether a submitted raw text value differs from the currently committed value.</summary>
        protected bool _AuiInputValueChanged(int elem, string raw)
        {
            return _inputValue[elem] != Escape(raw);
        }

        /// <summary>Shows a bound value in an input box, or its translated placeholder when empty.</summary>
        protected void RenderInput(int e, string value)
        {
            if (value == null) value = "";
            _inputValue[e] = value;
            if (elemText[e] == null) return;
            string display = value.Length == 0 ? GetInputPlaceholder(e) : value;
            if (elemText[e].text != display) elemText[e].text = display;
        }

        /// <summary>Translated input hint, falling back to the imported default-language text.</summary>
        public string GetInputPlaceholder(int e)
        {
            if (lang != null && elemKey != null && e >= 0 && e < elemKey.Length && elemKey[e] >= 0)
                return lang.Get(elemKey[e]);
            return elemInputPlaceholder != null && e >= 0 && e < elemInputPlaceholder.Length
                ? elemInputPlaceholder[e] ?? "" : "";
        }

        // ================================================================ nesting

        // PAYLOADS CROSS THE BEHAVIOUR BOUNDARY THROUGH PUBLIC SERIALIZED FIELDS (the same rule as
        // inputResult): the parent reads child.emitS after _OnChildEvent, so these must be exported.
        [HideInInspector] public string emitS;
        [HideInInspector] public int emitI;
        [HideInInspector] public float emitF;
        [HideInInspector] public bool emitB;

        /// <summary>Author code in a nested view raises a named event; the parent's on-&lt;name&gt; handler runs.</summary>
        protected void Emit(string eventName)
        {
            if (parentView != null) parentView._OnChildEvent(this, eventName);
        }

        /// <summary>Emit with a payload; the host's handler for an &lt;event name type="string"/&gt; receives it.</summary>
        protected void EmitString(string eventName, string value) { emitS = value; Emit(eventName); }
        protected void EmitInt(string eventName, int value) { emitI = value; Emit(eventName); }
        protected void EmitFloat(string eventName, float value) { emitF = value; Emit(eventName); }
        protected void EmitBool(string eventName, bool value) { emitB = value; Emit(eventName); }

        /// <summary>Generated in the parent: routes a child's Emit to the author's handler.</summary>
        public virtual void _OnChildEvent(AuiView child, string eventName)
        {
        }

        // ================================================================ i18n

        /// <summary>Repaints every keyed text. Generated overrides re-render texts with placeholders after calling base.</summary>
        public virtual void _Retranslate()
        {
            // An input's committed value is runtime state, not a translation. Refresh
            // every slot's hint without losing edits, including unbound/repeated inputs.
            if (_inputValue != null && elemKind != null && elemText != null)
                for (int e = 0; e < _inputValue.Length; e++)
                    if (e < elemKind.Length && e < elemText.Length && elemKind[e] == KIND_INPUT)
                        RenderInput(e, _inputValue[e]);
            if (lang == null || elemKey == null || elemText == null) return;
            // Before any text is written: the generated renders that run after base call Fill*,
            // which reverse their values only while this is true.
            _rtl = lang.IsRtl();
            for (int e = 0; e < elemKey.Length; e++)
            {
                if (elemKey[e] < 0 || elemText[e] == null) continue;
                int k = elemKind != null ? elemKind[e] : KIND_NONE;
                // An input's box shows what the player typed once there is any, so it stays
                // left to right; everything else keyed follows the language.
                if (k != KIND_INPUT)
                {
                    ((TMP_Text)elemText[e]).isRightToLeftText = _rtl;
                    ApplyDirAlign(e);
                }
                if (k == KIND_INPUT || k == KIND_SLIDER) continue; // input refreshed above; slider rendered by generated code
                elemText[e].text = lang.Get(elemKey[e]);
            }
            if (selectElem != null && _selectValue != null)
                for (int s = 0; s < selectElem.Length; s++) RenderSelect(s);
            _AuiLayoutLanguageChanged();
            // Only after OnStart: _started is already true INSIDE _AuiStart (it is set on the first
            // line), so guarding on it ran the author's hook before OnStart had allocated anything.
            if (_startDone) OnRetranslate();
        }

        /// <summary>Log a warning once per key for this view; binding-driven paths would otherwise log every frame.</summary>
        protected void WarnOnce(string key, string message)
        {
            string token = "|" + key + "|";
            if (_warnedKeys.IndexOf(token) >= 0) return;
            _warnedKeys += token;
            Debug.LogWarning("[AUI] " + name + ": " + message);
        }

        /// <summary>Insert a zero-width space after every '&lt;' so untrusted text can never open a rich-text tag.
        /// TextMeshProUGUI.richText is not exposed to Udon, and &lt;noparse&gt; can be closed from inside.</summary>
        public string Escape(string s)
        {
            if (s == null) return "";
            if (s.IndexOf("<", 0) < 0) return s;
            return s.Replace("<", "<​");
        }

        // ---------------------------------------------------------------- right to left
        //
        // A right-to-left language's strings were shaped at bake (Core AuiRtl) and are drawn by a
        // label with isRightToLeftText on, which places characters from the right in logical order.
        // Two things only the runtime knows are fixed here: a value filled into a {placeholder}
        // (a player name, a number) would read backwards, so it goes in reversed; and a label the
        // stylesheet aligns left reads from the wrong edge, so it is drawn right-aligned instead.

        private bool _rtl;

        /// <summary>The style's horizontal alignment per element (0 left, 1 centre, 2 right); -1 not read yet.</summary>
        private int[] _alignBase;

        /// <summary>Whether this view is drawing a right-to-left language.</summary>
        public bool IsRtl() { return _rtl; }

        /// <summary>A value for a keyed label: reversed while the language is right to left.</summary>
        public string RtlArg(string v)
        {
            if (v == null) return "";
            if (!_rtl || v.Length < 2) return v;
            // Not System.Array.Reverse: built by hand from ToCharArray (String's indexer is not exposed).
            char[] a = v.ToCharArray();
            char[] r = new char[a.Length];
            for (int i = 0; i < a.Length; i++) r[a.Length - 1 - i] = a[i];
            return new string(r);
        }

        private void EnsureAlignBase()
        {
            if (_alignBase != null || elemText == null) return;
            _alignBase = new int[elemText.Length];
            for (int i = 0; i < _alignBase.Length; i++) _alignBase[i] = -1;
        }

        /// <summary>The cascade's text-align for an element; the direction is applied on top.</summary>
        private void SetAlignBase(int e, int align)
        {
            EnsureAlignBase();
            if (_alignBase == null || e < 0 || e >= _alignBase.Length) return;
            _alignBase[e] = align;
            ApplyDirAlign(e);
        }

        private void ApplyDirAlign(int e)
        {
            EnsureAlignBase();
            if (_alignBase == null || e < 0 || e >= _alignBase.Length || elemText[e] == null) return;
            TMP_Text t = (TMP_Text)elemText[e];
            int b = _alignBase[e];
            if (b < 0)
            {
                // Not set by the cascade since the bake: read what the builder baked.
                int h = ((int)t.alignment) & 0xFF;
                b = h == 2 ? 1 : h == 4 ? 2 : h == 1 ? 0 : -2;
                _alignBase[e] = b;
            }
            if (b < 0) return;   // justified, flush: left alone
            bool keyed = elemKey != null && e < elemKey.Length && elemKey[e] >= 0;
            int a = (b == 0 && _rtl && keyed) ? 2 : b;
            t.alignment = a == 2 ? TextAlignmentOptions.Right : a == 1 ? TextAlignmentOptions.Center : TextAlignmentOptions.Left;
        }

        // A null template (a halted language service answers null across the behaviour boundary)
        // must render as nothing, not halt this view as well.
        public string Fill1(string t, string n0, string v0)
        {
            if (t == null) return "";
            return t.Replace(n0, RtlArg(v0));
        }

        public string Fill2(string t, string n0, string v0, string n1, string v1)
        {
            if (t == null) return "";
            return t.Replace(n0, RtlArg(v0)).Replace(n1, RtlArg(v1));
        }

        public string Fill3(string t, string n0, string v0, string n1, string v1, string n2, string v2)
        {
            if (t == null) return "";
            return t.Replace(n0, RtlArg(v0)).Replace(n1, RtlArg(v1)).Replace(n2, RtlArg(v2));
        }

        public string Fill4(string t, string n0, string v0, string n1, string v1, string n2, string v2, string n3, string v3)
        {
            if (t == null) return "";
            return t.Replace(n0, RtlArg(v0)).Replace(n1, RtlArg(v1)).Replace(n2, RtlArg(v2)).Replace(n3, RtlArg(v3));
        }

        /// <summary>
        /// A number with a fixed count of decimals (0..3) and a '.' whatever the player's locale.
        /// ToString("0.0") follows the client's culture, and "12,5" written into a style binding
        /// fails ParseLength and is dropped without a word.
        /// </summary>
        public string FormatNumber(float v, int decimals)
        {
            if (decimals <= 0) return Mathf.RoundToInt(v).ToString();
            if (decimals > 3) decimals = 3;
            bool neg = v < 0f;
            if (neg) v = -v;
            int scale = decimals == 1 ? 10 : decimals == 2 ? 100 : 1000;
            int total = Mathf.RoundToInt(v * scale);
            int whole = total / scale;
            int frac = total - whole * scale;
            string f = frac.ToString();
            while (f.Length < decimals) f = "0" + f;
            string s = whole.ToString() + "." + f;
            return neg ? "-" + s : s;
        }

        private void OnDestroy()
        {
            if (content != null) VRCTween.KillAllTweens(content);
            KillViewTweens();
        }
    }
}
