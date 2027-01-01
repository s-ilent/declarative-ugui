using System.Collections.Generic;
using System.IO;
using Armagan.AUI.Core;
using TMPro;
using UdonSharp;
using UdonSharpEditor;
using UnityEditor;
using UnityEditor.Events;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using VRC.SDK3.Components;

namespace Armagan.AUI.Editor
{
    /// <summary>
    /// Turns a compiled view into Foo.prefab: a world-space canvas whose children are plain
    /// uGUI objects at the rectangles the layout solver produced, with the generated view
    /// class on the root and one AuiSignal per interactive element, every table on the view
    /// filled to the index map's element count.
    ///
    /// BUILT IN THE OPEN SCENE, THEN SAVED OUT. UdonSharpUndo.AddComponent (the only way to add
    /// a U# component that gets a program) works against scene objects, so the tree is built
    /// under a temporary root, saved with PrefabUtility.SaveAsPrefabAsset and destroyed.
    ///
    /// THE WALK ORDER IS THE INDEX MAP'S. Every element index written into a table comes from
    /// AuiIndexMap.Elem(node, row); the builder never counts on its own, so the generated
    /// constants and the baked arrays can only agree.
    ///
    /// A PREFAB CANNOT REFERENCE SCENE OBJECTS: lang and inputPanel stay null here and are found
    /// by name at runtime (AuiView._AuiStart).
    /// </summary>
    public static class AuiPrefabBuilder
    {
        private const float CanvasScale = 0.001f;
        private const float IconSize = 18f;

        /// <summary>Bumped whenever the builder's output changes for the same input, so existing prefabs rebuild.</summary>
        // 4: Middle vertical alignment (TMP's Midline moves with descenders: "Language" sat 2 mm above "Audio").
        // 5: labels no longer inset vertically (TMP renders nothing in a rect shorter than one line).
        // 6: circular slider thumb.
        // 8: rebuilds inside the existing prefab contents so scene overrides survive.
        // 12: runtime layout tables; every element placed with a centre pivot (no text widen/fitter hacks).
        // 13: cascade tables replace the per-signal style rows.
        // 16: <select max="N"> finally bakes its reserved rows, and a popup resizes to the rows
        //     that are showing (selectOptionShown / selectOptionH / selectPopupUp / selectPopupEdge).
        // 17: every select row is baked at the tallest row's height, so the well the runtime
        //     resizes to count * selectOptionH ends where the last row does.
        // 18: <text max-lines>, <text runtime>, <input maxlength> (elemInputMax) finally do something;
        //     the compile hash covers the rule table and the per-language widths.
        // 19: <input type="url"> (elemInputType): armed on the panel's VRCUrlInputField.
        // 20: <rawimage> (elemRaw): a RawImage outside the cascade's elemBg.
        // 21: <view attach>: an AuiAttach on the root (AuiView.attach), kept across rebuilds like the view itself.
        // 22: <icon size> reaches the runtime layout tables; it used to bake right and be re-solved to the sheet's 18.
        // 23: <colorpicker> (elemColorPickers, AuiColorPicker); every view gets the (empty) table.
        // 24: <text rich> bakes TMP richText on; <rawimage mask="circle"> gets a material of its own
        //     (elemRawMat), re-homed per host when the view is nested. Every view gets the table.
        // 25: <colorpicker> reads the pointer from invisible uGUI sliders (AuiColorPicker.rows /
        //     hueSlider, ROWS strips over the square), not from a ray: the VR laser is not the hand's
        //     forward. The root's EventTrigger is gone.
        public const int BuilderVersion = 58;

        /// <summary>While the queue batches a level's saves, the prefabs whose scene-instance size overrides wait for the import (see AuiBuildQueue).</summary>
        internal static List<string> DeferredReverts;

        public static string BakeStamp(AuiCompileResult r)
        {
            return r.Hash + ":" + BuilderVersion;
        }

        private sealed class Ctx
        {
            public AuiCompileResult R;
            public AuiSettings Settings;
            public AuiWorkspace Ws;
            public AuiLanguageTable Lang;
            public AuiFontSet Fonts;
            public AuiView View;
            public UnityEditor.AssetImporters.AssetImportContext ImportContext;
            public bool ComponentOutput;
            public DeclarativeUGUI.Editor.Typography Typography;
            public Dictionary<string,Material> OwnedShaders=new Dictionary<string,Material>();
            public Dictionary<GameObject,RectTransform> ScrollContent=new Dictionary<GameObject,RectTransform>();
            public AuiAttach Attach;
            public int N;
            public GameObject[] Objects;
            public RectTransform[] Rects;
            public CanvasGroup[] Groups;
            public Image[] Bg, Border, Icon;
            public bool[] Procedural;
            public int[] SliderParts;
            public Image[] ToggleBox, SelectionMark;
            public DeclarativeUGUI.Editor.SdfPanelMaterials Sdf;
            public TextMeshProUGUI[] Text;
            public Button[] Buttons;
            public Slider[] Sliders;
            public RawImage[] Raw;
            // <rawimage mask="circle">: the element's own material (null elsewhere), the asset paths
            // this build used (anything else in the view's mask folder is stale), and the nested
            // views whose masks were re-homed into this view's folder (their proxies need copying).
            public Material[] RawMat;
            public HashSet<string> MaskPaths = new HashSet<string>();
            public List<AuiView> MaskViews = new List<AuiView>();
            public AuiColorPicker[] ColorPickers;
            public Vector2[] BasePos;
            public int[] Signal, Key, Kind;
            public AuiSignal[] Signals;
            public int[] SigElem;
            public AuiView[] ChildView;
            public readonly List<GameObject> NativeNested = new List<GameObject>();
            public List<AuiNestedView> Nested = new List<AuiNestedView>();
            public Dictionary<AuiNestedView, AuiView> NestedInstances = new Dictionary<AuiNestedView, AuiView>();
            public Transform Content;
            public RectTransform ContentRect;
            public List<GameObject> Popups = new List<GameObject>();

            // Per SELECT NODE index, so SetSelectOptionCount can resize a popup at runtime:
            // one option row's height, whether the popup opens upward, and the edge that stays
            // put while it grows (its top when it hangs below the header, its bottom when up).
            public float[] SelectRowH;
            public bool[] SelectUp;
            public float[] SelectEdge;

            // PREVIEW MODE: the same tree with nothing that needs UdonSharp. No view component,
            // no signals, no tables, no prefab; nested views are compiled from source and built
            // inline; hidden pages and popups can be forced visible; texts use a chosen language.
            public bool Preview;
            public bool PreviewNested;
            public AuiPreviewOptions Opt;
            public int Depth;
        }

        /// <summary>What the live preview wants shown that the prefab hides at rest.</summary>
        public sealed class AuiPreviewOptions
        {
            /// <summary>Language code for every baked text; null = the table's default.</summary>
            public string LangCode;
            /// <summary>Native preview-only root dimensions. Zero uses the declaration.</summary>
            public Vector2 NativeSize;
            public bool ShowTooltips;
            internal readonly Dictionary<GridLayoutGroup,Vector4> FitGrids=new Dictionary<GridLayoutGroup,Vector4>();
            internal readonly List<System.Action> FitStacks=new List<System.Action>();
            // One validated compile per nested source, shared across its instances.
            public readonly Dictionary<string,AuiCompileResult> NestedResults=new Dictionary<string,AuiCompileResult>(System.StringComparer.OrdinalIgnoreCase);
            /// <summary>"ViewName/groupId" -> page id to show instead of the group's default.</summary>
            public readonly Dictionary<string, string> Pages = new Dictionary<string, string>();
            // Use authored identity when available, rather than document order.
            public static string NodeKey(string viewName,AuiNode node)
                =>viewName+"/"+(string.IsNullOrEmpty(node.Id)?"@"+node.Index:"#"+node.Id);
            /// <summary>Stable keys for open selects. Anonymous nodes fall back to document index.</summary>
            public readonly HashSet<string> OpenSelects = new HashSet<string>();
            /// <summary>Stable keys for open modals.</summary>
            public readonly HashSet<string> OpenModals = new HashSet<string>();
        }

        // ================================================================ entry

        /// <summary>
        /// Build the view as plain uGUI under <paramref name="root"/> (a RectTransform object the
        /// caller owns), from the compile result alone. Nothing here touches Undo, the prefab or
        /// UdonSharp, so it runs at typing speed and never dirties the scene.
        /// </summary>
        public static void BuildPreview(AuiCompileResult r, AuiSettings settings, AuiWorkspace ws, AuiPreviewOptions opt, GameObject root)
        {
            opt=opt??new AuiPreviewOptions();
            opt.FitGrids.Clear();
            opt.FitStacks.Clear();
            try
            {
                BuildPreviewTree(r, settings, ws, opt, root, false, 0);
                // Parent layout now allocated nested preview view widths too.
                foreach(var fit in opt.FitStacks)fit();
                foreach(var pair in opt.FitGrids)
                    AuiView.FitNativeGrid(pair.Key,(RectTransform)pair.Key.transform,pair.Value);
                if(opt.FitGrids.Count>0||opt.FitStacks.Count>0)
                    LayoutRebuilder.ForceRebuildLayoutImmediate((RectTransform)root.transform);
            }
            finally{opt.FitGrids.Clear();opt.FitStacks.Clear();}
        }

        private static void BuildPreviewTree(AuiCompileResult r, AuiSettings settings, AuiWorkspace ws, AuiPreviewOptions opt, GameObject root, bool nested, int depth)
        {
            var c = new Ctx { R = r, Settings = settings, Ws = ws, Fonts = settings != null ? settings.fontSet : null, Preview = true, PreviewNested = nested, Opt = opt, Depth = depth };
            c.Lang = AuiEditorEnv.LanguageTable(settings, ws, null);
            c.N = r.Map.ElementCount;
            Alloc(c);
            BuildTree(c, null, root);
            string path=AuiEditorEnv.AssetPath(r.FilePath);
            var importer=AssetImporter.GetAtPath(path) as DeclarativeUGUI.Editor.ViewImporter;
            if(importer!=null)
            {
                var typography=new DeclarativeUGUI.Editor.Typography(path,r,importer.defaultFont);
                for(int e=0;e<c.Text.Length;e++)
                {
                    int ni=r.Rules.ElemNode[e];
                    if(c.Text[e]==null||ni<0||ni>=r.Doc.Nodes.Count)continue;
                    var n=r.Doc.Nodes[ni];var style=r.Styles[ni];
                    if(AuiTextMeasurer.UsesTypography(n,style,importer.defaultFont))typography.Apply(c.Text[e],n,style);
                }
            }
            if(r.Doc.Root.Get("backend")=="native") ApplyNativeFlow(c);
        }

        /// <summary>
        /// Build (or skip, when the bake hash matches and <paramref name="force"/> is off) one view's
        /// prefab. True when the prefab is current afterwards; <paramref name="rec"/>, when given, is
        /// told whether it was built or skipped and how long each phase took.
        /// </summary>
        // Import path: no Undo, no project asset writes, no prefab sidecars.
        public static GameObject BuildImported(AuiCompileResult r, AuiSettings settings, AuiWorkspace ws,
            System.Type type, DeclarativeUGUI.Editor.ViewImporter options, UnityEditor.AssetImporters.AssetImportContext ctx)
        {
            var c = new Ctx { R=r, Settings=settings, Ws=ws, Fonts=settings!=null?settings.fontSet:null,
                ImportContext=ctx, ComponentOutput=options.output==DeclarativeUGUI.Editor.ViewOutput.Component,
                Typography=new DeclarativeUGUI.Editor.Typography(ctx.assetPath,r,options.defaultFont) };
            c.Lang=AuiEditorEnv.LanguageTable(settings,ws,null);
            c.N=r.Map.ElementCount; Alloc(c);
            var root=new GameObject(r.ViewName,typeof(RectTransform));
            try
            {
                BuildTree(c,type,root);
                for(int e=0;e<c.Text.Length;e++)
                {
                    int ni=r.Rules.ElemNode[e];
                    if(c.Text[e]!=null && ni>=0 && ni<r.Doc.Nodes.Count)
                    {
                        var node=r.Doc.Nodes[ni]; var style=r.Styles[ni];
                        if(AuiTextMeasurer.UsesTypography(node,style,options.defaultFont))
                            c.Typography.Apply(c.Text[e],node,style);
                    }
                }
                FillTables(c);
                bool native=r.Doc.Root.Get("backend")=="native";
                if(native) ApplyNativeFlow(c);
                // Explicitly undersized baked rows need author action; report the real
                // safe line height instead of suggesting arbitrary minimum heights.
                if(!native)for(int e=0;e<c.Text.Length;e++)
                {
                    var t=c.Text[e];int ni=r.Rules.ElemNode[e];
                    if(t==null||ni<0||ni>=r.Doc.Nodes.Count||t.enableWordWrapping||t.font==null||!t.gameObject.activeInHierarchy)continue;
                    float need=AuiTextMeasurer.SafeLineHeight(t);
                    if(t.rectTransform.rect.height+.01f<need)
                    {
                        var node=r.Doc.Nodes[ni];
                        r.Diagnostics.Warning("DUI305","Label height "+t.rectTransform.rect.height.ToString("0.##")+" is below the font's safe line height "+need+"; remove a fixed height or increase the containing row height.",node.Line,node.Column,node.Tag.Length+1);
                    }
                }
                if(!c.ComponentOutput) root.transform.localScale=Vector3.one*options.worldScale;
                Finish(c,root);
                if(!c.ComponentOutput)
                {
                    var wrapper=new GameObject(r.ViewName+" World");
                    // Explicit opt-in only: changing imported child paths can change local fileIDs.
                    if(!string.IsNullOrWhiteSpace(options.runtimeCanvasName))root.name=options.runtimeCanvasName.Trim();
                    root.transform.SetParent(wrapper.transform,false);
                    return wrapper;
                }
                return root;
            }
            catch { Object.DestroyImmediate(root); throw; }
        }

        // Native layout shares the same runtime element and signal arrays. Only the geometry owner changes.
        // Native flow owns geometry; the original runtime owns the linked tree and pools.
        private static void ApplyNativeFlow(Ctx c)
        {
            var r=c.R; var nodes=r.Doc.Nodes;
            var fitGrids=new List<GridLayoutGroup>();
            var fitRects=new List<RectTransform>();
            var fitSpecs=new List<Vector4>();
            // Synthetic backdrop elements have no document node, so the normal flow pass
            // would otherwise never visit them. Do this even for inactive modal pairs.
            foreach(var popup in c.Popups)
                if(popup!=null) Ensure<LayoutElement>(popup).ignoreLayout=true;
            var elementObjects=new HashSet<GameObject>(c.Objects);
            bool hasParking=false;
            foreach(var rep in r.Info.Repeats) if(rep.IsTemplate){hasParking=true;break;}
            if(c.View!=null && hasParking)
            {
                c.View.nativeCreateHosts=new Transform[c.Objects.Length];
                c.View.nativeCreateItems=new LayoutElement[c.Objects.Length];
            }
            for(int e=0;e<c.Objects.Length;e++)
            {
                int ni=r.Rules.ElemNode[e];
                if(ni<0 || ni>=nodes.Count || c.Objects[e]==null) continue;
                var n=nodes[ni]; var s=r.Styles[ni]; var go=c.Objects[e];
                // Option rows live under the popup, not the header's native flow.
                if(n.Tag=="option"||NativeTooltip.IsTooltip(n)) continue; // tooltip anchor is already baked
                if(n.Tag=="template")
                {
                    Ensure<LayoutElement>(go).ignoreLayout=true;
                    if(c.View!=null && hasParking)c.View.layKind[e]=AuiView.LK_IGNORE;
                    continue;
                }
                bool parked=false, repeated=false;
                for(var p=n.Parent;p!=null;p=p.Parent)
                {
                    if(p.Tag=="template")parked=true;
                    if(p.Tag=="repeat")repeated=true;
                }
                if(n.Tag=="view" || n.Tag=="panel" || n.Tag=="div" || n.Tag=="repeat" || n.Tag=="empty" || n.Tag=="tabs" || n.Tag=="scroll" || n.Tag=="page" || n.Tag=="modal")
                {
                    // Preserve layered graphics and the upstream label/icon chrome outside flow.
                    var host=c.ScrollContent.TryGetValue(go,out var scrollContent)?scrollContent.gameObject:go;
                    if(c.View!=null&&hasParking&&!parked&&!repeated&&!s.Wrap&&!NativeAuthoring.Stack(n)&&s.Justify!="space-between"&&!NativeAuthoring.PercentFlowHost(r,n)&&(n.Tag=="view"||n.Tag=="panel"||n.Tag=="div"||n.Tag=="scroll"||n.Tag=="page"||n.Tag=="modal")&&
                        !(n.Tag=="scroll"&&n.Children.Count==1&&n.Children[0].Tag=="repeat"&&Flag(n.Children[0],"virtual")))
                        c.View.nativeCreateHosts[e]=host.transform;
                    foreach(Transform child in host.transform)
                        if(!elementObjects.Contains(child.gameObject))
                            Ensure<LayoutElement>(child.gameObject).ignoreLayout=true;
                    if(NativeAuthoring.Stack(n))
                    {
                        var bridge=Ensure<VerticalLayoutGroup>(host);
                        DeclarativeUGUI.Editor.HorizonLayout.Flow(bridge,s);
                        bridge.padding=new RectOffset();bridge.spacing=0;
                        bridge.childAlignment=TextAnchor.UpperLeft;
                    }
                    else if(s.Wrap&&!NativeAuthoring.FixedWrapHost(r,n))
                    {
                        NativeAuthoring.UniformWrap(r,n,out float width,out float height);
                        var grid=Ensure<GridLayoutGroup>(host);
                        DeclarativeUGUI.Editor.HorizonLayout.Grid(grid,s,new Vector2(width,height));
                        if(NativeAuthoring.FitGrid(n))
                        {
                            int count=0;
                            foreach(var child in n.Children)
                                if(NativeAuthoring.SpaceBetweenItem(child,r.Styles[child.Index]))count++;
                            grid.constraint=GridLayoutGroup.Constraint.FixedColumnCount;
                            var rect=(RectTransform)host.transform;
                            var spec=new Vector4(width,s.Gap,s.Padding.Horizontal,count);
                            fitGrids.Add(grid);fitRects.Add(rect);fitSpecs.Add(spec);
                            if(c.Preview)c.Opt.FitGrids[grid]=spec;
                        }
                    }
                    else
                    {
                        var group=s.IsRow?(HorizontalOrVerticalLayoutGroup)Ensure<HorizontalLayoutGroup>(host):Ensure<VerticalLayoutGroup>(host);
                        DeclarativeUGUI.Editor.HorizonLayout.Flow(group,s);
                    }
                }
                if(n.Parent==null) continue;
                if(n.Parent.Tag=="button" || n.Parent.Tag=="toggle" || n.Parent.Tag=="tab" || n.Parent.Tag=="option") continue;
                var parent=r.Styles[n.Parent.Index];
                var le=Ensure<LayoutElement>(go);
                if(c.View!=null&&hasParking&&n.Parent.Tag=="template")c.View.nativeCreateItems[e]=le;
                if(n.Tag=="page")
                {
                    var rect=(RectTransform)go.transform;
                    rect.pivot=new Vector2(.5f,.5f);
                    DeclarativeUGUI.Editor.HorizonLayout.FillOverlay(rect,le,parent);
                    continue;
                }
                if(n.Tag=="modal")
                {
                    // Anchor at the center of the root content box. The original modal
                    // transition owns anchoredPosition; its base remains constant on resize.
                    var rect=(RectTransform)go.transform;
                    var p=parent.Padding;
                    le.ignoreLayout=true;
                    rect.anchorMin=rect.anchorMax=rect.pivot=new Vector2(.5f,.5f);
                    rect.sizeDelta=new Vector2(s.Width.Value,s.Height.Value);
                    rect.anchoredPosition=new Vector2((p.Left-p.Right)*.5f,(p.Bottom-p.Top)*.5f);
                    continue;
                }
                if(NativeAuthoring.FixedWrapItem(r,n))
                {
                    DeclarativeUGUI.Editor.HorizonLayout.FixedWrap((RectTransform)go.transform,le,r,n);
                    continue;
                }
                if(NativeAuthoring.PercentFlowItem(r,n))
                {
                    DeclarativeUGUI.Editor.HorizonLayout.PercentFlow((RectTransform)go.transform,le,r,n);
                    continue;
                }
                if(s.IsAbsolute||s.Anchor!="none")
                {
                    var rect=(RectTransform)go.transform;
                    if(NativeAuthoring.FillOverlay(n,s,parent))
                        DeclarativeUGUI.Editor.HorizonLayout.FillOverlay(rect,le,parent);
                    else DeclarativeUGUI.Editor.HorizonLayout.Overlay(rect,le,s,parent);
                    continue;
                }
                var w=s.Width; var h=s.Height;
                float pw=w.IsSet&&!w.IsAuto?w.Value:-1, ph=h.IsSet&&!h.IsAuto?h.Value:-1;
                // Label-based button preferred size is measured by the original solver.
                if(c.Buttons[e]!=null || n.Tag=="button" || n.Tag=="toggle" || n.Tag=="tab" || n.Tag=="option" || n.Tag=="slider" || n.Tag=="progress" || n.Tag=="colorpicker" || n.Tag=="input" || n.Tag=="icon" || n.Tag=="prefab" || n.Tag=="image" || n.Tag=="rawimage" || n.Tag=="spacer")
                {
                    // The solved rect already includes allocated grow/stretch. Using
                    // it as Unity's preferred basis allocates the same surplus twice
                    // and makes a wide authored view refuse to shrink. Use AUI's
                    // measured pre-flow dimensions instead, including parked nodes.
                    var ln=r.Layout[ni];
                    if(pw<0)pw=ln.IntrinsicW;
                    if(ph<0)ph=ln.IntrinsicH;
                    // Explicit auto overrides can remove the theme's slider size.
                    // Match ordinary Unity's native control minimums, not a zero
                    // intrinsic thumb or the previous parent-dependent rectangle.
                    if(n.Tag=="slider")
                    {
                        if(!w.IsSet||w.IsAuto)pw=Mathf.Max(pw,20f);
                        if(!h.IsSet||h.IsAuto)ph=Mathf.Max(ph,20f);
                    }
                }
                if(n.Parent.Tag=="repeat"&&Flag(n.Parent,"virtual")&&n.Tag!="empty")
                    pw=-1; // virtual rows follow the live scroll content width, not the baked button width
                // An intrinsic preferred size does not make an auto axis fixed.
                bool stretchW=!parent.IsRow&&parent.Align=="stretch"&&(!w.IsSet||w.IsAuto);
                bool stretchH=parent.IsRow&&parent.Align=="stretch"&&(!h.IsSet||h.IsAuto);
                float fw=parent.IsRow?s.Grow:(stretchW?1:0);
                float fh=!parent.IsRow?s.Grow:(stretchH?1:0);
                if(n.Tag=="pages")
                {
                    // No LayoutGroup on a pages host: its overlapping page children are
                    // sized by anchors, not counted as sequential items. Use upstream
                    // intrinsic measurements only when the axis isn't allocated by flow.
                    if(pw<0&&fw<=0)pw=r.Layout[ni].IntrinsicW;
                    if(ph<0&&fh<=0)ph=r.Layout[ni].IntrinsicH;
                }
                bool responsiveChild=n.IsComponentTag&&!parked&&c.NativeNested.Contains(go);
                if(n.IsComponentTag)
                {
                    // Explicit auto uses the wrapper's native measurement bridge.
                    // An omitted dimension retains the declared component size.
                    if(pw<0&&!(responsiveChild&&NativeAuthoring.ExplicitAuto(w)))pw=r.Layout[ni].IntrinsicW;
                    if(ph<0&&!(responsiveChild&&NativeAuthoring.ExplicitAuto(h)))ph=r.Layout[ni].IntrinsicH;
                }
                if(n.IsComponentTag&&!responsiveChild)
                {
                    // Baked solvers and parked slots still own their original size.
                    ((RectTransform)go.transform).sizeDelta=new Vector2(pw,ph);
                    DeclarativeUGUI.Editor.HorizonLayout.SetLayoutSize(le,pw,ph,pw,ph,0,0);
                }
                else
                {
                    bool shrink=s.Number("shrink",0)==1;
                    float minW=s.MinWidth.IsSet?s.MinWidth.Value:stretchW||shrink?0:pw;
                    float minH=s.MinHeight.IsSet?s.MinHeight.Value:stretchH||shrink?0:ph;
                    // Explicit shrink and cross stretch may reduce a control to
                    // its authored minimum. Preserve a usable thumb/hit area in
                    // the absence of an explicit override.
                    if(n.Tag=="slider")
                    {
                        if(!s.MinWidth.IsSet&&(!w.IsSet||w.IsAuto||shrink))minW=Mathf.Max(minW,20f);
                        if(!s.MinHeight.IsSet&&(!h.IsSet||h.IsAuto||shrink))minH=Mathf.Max(minH,20f);
                    }
                    DeclarativeUGUI.Editor.HorizonLayout.LimitFlowAxis(w,s.MinWidth,s.MaxWidth,parent.IsRow,parent.Align,shrink,ref minW,ref pw,ref fw);
                    DeclarativeUGUI.Editor.HorizonLayout.LimitFlowAxis(h,s.MinHeight,s.MaxHeight,!parent.IsRow,parent.Align,shrink,ref minH,ref ph,ref fh);
                    DeclarativeUGUI.Editor.HorizonLayout.SetLayoutSize(le,minW,minH,pw,ph,fw,fh);
                    if(n.Tag=="text")
                        DeclarativeUGUI.Editor.HorizonLayout.NativeTextHeight(le,c.Text[e],s);
                }
            }
            // Wrap after ordinary flow sizing. The actual element retains
            // its registered identity, graphics, controls and events.
            for(int e=0;e<c.Objects.Length;e++)
            {
                int ni=r.Rules.ElemNode[e];
                if(ni<0||ni>=nodes.Count||c.Objects[e]==null)continue;
                var style=r.Styles[ni];
                if(NativeTooltip.IsTooltip(nodes[ni])||!NativeAuthoring.NeedsFlowSlot(style))continue;
                var n=nodes[ni];var go=c.Objects[e];
                if(NativeAuthoring.PercentFlowItem(r,n)||NativeAuthoring.FixedWrapItem(r,n))continue;
                var rect=(RectTransform)go.transform;
                var host=rect.parent;
                int sibling=rect.GetSiblingIndex();
                var slot=Child(host,"Flow Slot "+go.name);
                slot.SetSiblingIndex(sibling);
                rect.SetParent(slot,false);
                var slotItem=Ensure<LayoutElement>(slot.gameObject);
                // Keep recursive layout passes connected through the host;
                // the anchored child ignores the empty native group.
                Ensure<HorizontalLayoutGroup>(slot.gameObject);
                var parent=r.Styles[n.Parent.Index];
                var item=Ensure<LayoutElement>(go);
                if(NativeAuthoring.UsesMeasuredWidthSlot(style,parent))
                {
                    var leading=Child(slot,"Measure Leading");
                    var trailing=Child(slot,"Measure Trailing");
                    leading.SetAsFirstSibling();
                    trailing.SetAsLastSibling();
                    DeclarativeUGUI.Editor.HorizonLayout.MeasuredWidthSlot(rect,item,slotItem,
                        Ensure<LayoutElement>(leading.gameObject),Ensure<LayoutElement>(trailing.gameObject),style,parent);
                }
                else DeclarativeUGUI.Editor.HorizonLayout.FlowSlot(rect,item,slotItem,style,parent);
                slot.gameObject.SetActive(go.activeSelf);
                if(c.View!=null)
                {
                    if(c.View.nativeFlowSlots==null)c.View.nativeFlowSlots=new GameObject[c.N];
                    c.View.nativeFlowSlots[e]=slot.gameObject;
                }
            }
            ApplyNativeBetween(c);
            var fitStacks=ConfigureNativeStacks(c);
            for(int i=0;i<fitGrids.Count;i++)
            {
                // Do not let the grid's preferred width influence the width
                // allocated by the parent. Height is still measured by uGUI.
                var le=Ensure<LayoutElement>(fitGrids[i].gameObject);
                le.minWidth=0;le.preferredWidth=0;le.flexibleWidth=1;
            }
            if(c.View!=null)
            {
                c.View.layoutEnabled=false;
                ConfigureVirtualRepeats(c);
                if(fitGrids.Count>0)
                {
                    c.View.nativeFitGrids=fitGrids.ToArray();
                    c.View.nativeFitGridRects=fitRects.ToArray();
                    c.View.nativeFitGridSpecs=fitSpecs.ToArray();
                }
            }
            LayoutRebuilder.ForceRebuildLayoutImmediate(c.ContentRect);
            if(fitGrids.Count>0||fitStacks.Count>0)
            {
                foreach(var fit in fitStacks)fit();
                for(int i=0;i<fitGrids.Count;i++)
                    AuiView.FitNativeGrid(fitGrids[i],fitRects[i],fitSpecs[i]);
                LayoutRebuilder.ForceRebuildLayoutImmediate(c.ContentRect);
            }
            // Component wrappers separate layout roots. Rebuild their content
            // after the parent allocates their rectangles, rather than freezing
            // the child's geometry to its declaration.
            foreach(var nested in c.NativeNested)
            {
                var childContent=nested.transform.Find("Content") as RectTransform;
                if(childContent!=null&&childContent.gameObject.activeInHierarchy)
                {
                    LayoutRebuilder.ForceRebuildLayoutImmediate(childContent);
                    var childView=nested.GetComponent<AuiView>();
                    if(childView!=null)
                    {
                        bool changed=childView.RefreshNativeStacks();
                        if(childView.RefreshNativeFitGrids())changed=true;
                        if(changed)LayoutRebuilder.ForceRebuildLayoutImmediate(childContent);
                    }
                }
            }
            for(int e=0;e<c.Rects.Length;e++) if(c.Rects[e]!=null)c.BasePos[e]=c.Rects[e].anchoredPosition;
            if(c.View!=null)
                for(int i=0;i<r.Info.Selects.Count;i++) c.View._AuiPlaceNativeSelect(i);
            else
                foreach(var sel in r.Info.Selects) PositionNativeSelectPreview(c,sel);
        }

        // Create two ordinary uGUI hosts under the measured outer panel.
        // Do this after native item sizing, so the row recipe is exactly the
        // usual native sizing path, not a second implementation.
        private static List<System.Action> ConfigureNativeStacks(Ctx c)
        {
            var r=c.R;
            var hosts=new List<RectTransform>();var rows=new List<RectTransform>();var cols=new List<RectTransform>();
            var thresholds=new List<float>();var starts=new List<int>{0};
            var items=new List<LayoutElement>();var widths=new List<Vector4>();
            for(int e=0;e<c.Objects.Length;e++)
            {
                int ni=r.Rules.ElemNode[e];
                if(ni<0||ni>=r.Doc.Nodes.Count||c.Objects[e]==null)continue;
                var n=r.Doc.Nodes[ni];if(!NativeAuthoring.Stack(n))continue;
                var s=r.Styles[ni];
                var host=(RectTransform)c.Objects[e].transform;
                var row=Child(host,"Responsive Row");
                var column=Child(host,"Responsive Column");
                DeclarativeUGUI.Editor.HorizonLayout.Flow(Ensure<HorizontalLayoutGroup>(row.gameObject),s);
                DeclarativeUGUI.Editor.HorizonLayout.Flow(Ensure<VerticalLayoutGroup>(column.gameObject),s);
                foreach(var rt in new[]{row,column})
                    DeclarativeUGUI.Editor.HorizonLayout.SetLayoutSize(Ensure<LayoutElement>(rt.gameObject),0,-1,0,-1,1,0);
                var outer=Ensure<LayoutElement>(host.gameObject);
                outer.minWidth=0;outer.preferredWidth=0;outer.flexibleWidth=1;
                // Source order comes from the already constructed direct
                // members; no duplicated controls or per-mode event tables.
                foreach(var child in n.Children)
                {
                    int index=r.Map.Elem(child,0);
                    if(index<0||c.Objects[index]==null)throw new System.InvalidOperationException("Missing responsive stack member");
                    var item=Ensure<LayoutElement>(c.Objects[index]);
                    var cs=r.Styles[child.Index];
                    bool auto=!cs.Width.IsSet||cs.Width.IsAuto;
                    float min=auto?(cs.MinWidth.IsSet?cs.MinWidth.Value:0):item.minWidth;
                    items.Add(item);widths.Add(new Vector4(item.minWidth,item.flexibleWidth,min,auto?1:0));
                    item.transform.SetParent(row,false);
                    item.transform.SetAsLastSibling();
                }
                column.gameObject.SetActive(false);
                hosts.Add(host);rows.Add(row);cols.Add(column);
                thresholds.Add(NativeAuthoring.StackBelow(n));starts.Add(items.Count);
            }
            var h=hosts.ToArray();var a=rows.ToArray();var b=cols.ToArray();
            var t=thresholds.ToArray();var offsets=starts.ToArray();var members=items.ToArray();var recipes=widths.ToArray();
            if(c.View!=null&&h.Length>0)
            {
                c.View.nativeStackHosts=h;c.View.nativeStackRows=a;c.View.nativeStackColumns=b;
                c.View.nativeStackBreakpoints=t;c.View.nativeStackStarts=offsets;
                c.View.nativeStackItems=members;c.View.nativeStackWidths=recipes;
            }
            var callbacks=new List<System.Action>();
            for(int i=0;i<h.Length;i++)
            {
                int index=i;
                System.Action fit=()=>AuiView.FitNativeStack(h[index],a[index],b[index],t[index],members,recipes,offsets[index],offsets[index+1]);
                callbacks.Add(fit);
                if(c.Preview)c.Opt.FitStacks.Add(fit);
            }
            return callbacks;
        }

        // Build a gap before each direct flow item, including initially
        // hidden/first items. Preview uses the identical native lowering.
        private static void ApplyNativeBetween(Ctx c)
        {
            var r=c.R;
            for(int e=0;e<c.Objects.Length;e++)
            {
                int ni=r.Rules.ElemNode[e];
                if(ni<0||ni>=r.Doc.Nodes.Count||c.Objects[e]==null)continue;
                var n=r.Doc.Nodes[ni];
                var s=r.Styles[ni];
                if(s.Justify!="space-between"||NativeAuthoring.PercentFlowHost(r,n))continue;
                var host=c.Objects[e].transform;
                var members=new List<int>();
                bool distribute=true;
                foreach(var child in n.Children)
                {
                    var style=r.Styles[child.Index];
                    if(!NativeAuthoring.SpaceBetweenItem(child,style))continue;
                    int i=r.Map.Elem(child,0);
                    if(i<0||i>=c.Objects.Length||c.Objects[i]==null)continue;
                    var actual=c.Objects[i].transform;
                    if(actual.parent!=host)actual=actual.parent; // optional flow slot
                    if(actual==null||actual.parent!=host)continue;
                    members.Add(i);
                    if(actual.gameObject.activeSelf&&style.Grow>0)distribute=false;
                }
                bool seen=false;
                foreach(int i in members)
                {
                    var actual=c.Objects[i].transform;
                    if(actual.parent!=host)actual=actual.parent;
                    var gap=Child(host,"Between Gap "+c.Objects[i].name);
                    gap.SetSiblingIndex(actual.GetSiblingIndex());
                    var layout=Ensure<LayoutElement>(gap.gameObject);
                    bool visible=actual.gameObject.activeSelf;
                    DeclarativeUGUI.Editor.HorizonLayout.BetweenGap(layout,s,visible&&seen,distribute);
                    if(visible)seen=true;
                    if(c.View!=null)
                    {
                        if(c.View.nativeBetweenGaps==null)c.View.nativeBetweenGaps=new LayoutElement[c.N];
                        c.View.nativeBetweenGaps[i]=layout;
                    }
                }
            }
        }

        private static void ConfigureVirtualRepeats(Ctx c)
        {
            var repeats=c.R.Info.Repeats;
            bool any=false;
            foreach(var rep in repeats) if(!rep.IsTemplate&&Flag(rep.Node,"virtual")) { any=true;break; }
            if(!any)return;
            var v=c.View;int count=repeats.Count;
            v.repeatVirtualScroll=new ScrollRect[count];
            v.repeatVirtualBefore=new LayoutElement[count];
            v.repeatVirtualAfter=new LayoutElement[count];
            v.repeatVirtualPitch=new float[count];
            v.repeatVirtualGap=new float[count];
            var ub=UdonSharpEditorUtility.GetBackingUdonBehaviour(v);
            for(int i=0;i<count;i++)
            {
                var rep=repeats[i];if(rep.IsTemplate||!Flag(rep.Node,"virtual"))continue;
                var node=rep.Node;
                var scroll=c.Objects[c.R.Map.Elem(node.Parent,0)].GetComponent<ScrollRect>();
                var holder=c.Objects[c.R.Map.Elem(node,0)].transform;
                var before=Child(holder,"Virtual Before");var after=Child(holder,"Virtual After");
                before.SetAsFirstSibling();after.SetAsLastSibling();
                var leading=before.gameObject.AddComponent<LayoutElement>();
                var trailing=after.gameObject.AddComponent<LayoutElement>();
                foreach(var item in new[]{leading,trailing})
                {
                    item.minHeight=0;item.preferredHeight=0;item.flexibleHeight=0;
                    item.gameObject.SetActive(false);
                }
                var gap=c.R.Styles[node.Index].Gap;
                v.repeatVirtualScroll[i]=scroll;v.repeatVirtualBefore[i]=leading;v.repeatVirtualAfter[i]=trailing;
                v.repeatVirtualGap[i]=gap;v.repeatVirtualPitch[i]=c.R.Styles[rep.Template.Index].Height.Value+gap;
                // A direct existing Udon event target: no per-row runtime behaviour and
                // no polling when the native ScrollRect has not changed its bounds.
                UnityEventTools.AddStringPersistentListener(scroll.onValueChanged,ub.SendCustomEvent,"_AuiVirtualScrollChanged");
            }
        }

        private static void PositionNativeSelectPreview(Ctx c,AuiSelectInfo sel)
        {
            var header=c.Rects[c.R.Map.Elem(sel.Node,0)];
            var popup=c.Rects[c.R.Map.PopupElem[sel.Node.Index]];
            if(header==null||popup==null||!header.gameObject.activeInHierarchy)return;
            Rect root=c.ContentRect.rect,hr=header.rect;
            Vector3 tl=c.ContentRect.InverseTransformPoint(header.TransformPoint(new Vector3(hr.xMin,hr.yMax,0)));
            Vector3 br=c.ContentRect.InverseTransformPoint(header.TransformPoint(new Vector3(hr.xMax,hr.yMin,0)));
            float hx=tl.x-root.xMin,hy=root.yMax-tl.y,hw=Mathf.Min(br.x-tl.x,root.width-8f),hh=tl.y-br.y;
            float h=popup.sizeDelta.y;
            if(hw<=8f||hh<=0f||h>root.height-8f)return;
            float y=hy+hh+4f;if(y+h>root.height-4f)y=hy-4f-h;y=Mathf.Max(4f,y);
            float x=Mathf.Clamp(hx,4f,Mathf.Max(4f,root.width-hw-4f));
            popup.sizeDelta=new Vector2(hw,h);popup.anchoredPosition3D=new Vector3(x+hw*.5f,-(y+h*.5f),-1);
            foreach(var option in sel.Options)
            {
                var row=c.Rects[c.R.Map.Elem(option,0)];if(row==null)continue;
                row.sizeDelta=new Vector2(hw-8f,row.sizeDelta.y);
                row.anchoredPosition=new Vector2(hw*.5f,row.anchoredPosition.y);
            }
        }

        private static void Alloc(Ctx c)
        {
            int n = c.N;
            c.Objects = new GameObject[n];
            c.Rects = new RectTransform[n];
            c.Groups = new CanvasGroup[n];
            c.Bg = new Image[n];
            c.Procedural=new bool[n];
            c.SliderParts=new int[n];
            c.ToggleBox=new Image[n];c.SelectionMark=new Image[n];
            c.Sdf=new DeclarativeUGUI.Editor.SdfPanelMaterials(AuiEditorEnv.AssetPath(c.R.FilePath),c.ImportContext,c.Preview);
            c.Border = new Image[n];
            c.Icon = new Image[n];
            c.Text = new TextMeshProUGUI[n];
            c.Buttons = new Button[n];
            c.Sliders = new Slider[n];
            c.Raw = new RawImage[n];
            c.RawMat = new Material[n];
            c.ColorPickers = new AuiColorPicker[n];
            c.BasePos = new Vector2[n];
            c.Signal = new int[n];
            c.Key = new int[n];
            c.Kind = new int[n];
            c.ChildView = new AuiView[n];
            for (int i = 0; i < n; i++) { c.Signal[i] = c.R.Map.SignalOf[i]; c.Key[i] = -1; c.Kind[i] = c.R.Map.KindOf[i]; }
            // Indexed by DOC NODE, not element: BuildSelect fills them and the table pass reads
            // them back per select.
            int nodes = c.R.Doc.Nodes.Count;
            c.SelectRowH = new float[nodes];
            c.SelectUp = new bool[nodes];
            c.SelectEdge = new float[nodes];
            c.Signals = new AuiSignal[c.R.Map.SignalCount];
            c.SigElem = new int[c.R.Map.SignalCount];
            for (int e = 0; e < n; e++) if (c.Signal[e] >= 0) c.SigElem[c.Signal[e]] = e;
        }

        // ================================================================ tree

        private static T Ensure<T>(GameObject go) where T : Component
        {
            var comp = go.GetComponent<T>();
            return comp != null ? comp : go.AddComponent<T>();
        }

        private static GameObject BuildTree(Ctx c, System.Type type, GameObject reuse)
        {
            AuiCompileResult r = c.R;
            float W = r.Info.Width, H = r.Info.Height;
            if(c.Preview&&!c.PreviewNested&&r.Doc.Root.Get("backend")=="native"&&c.Opt.NativeSize.x>0&&c.Opt.NativeSize.y>0)
            { W=c.Opt.NativeSize.x; H=c.Opt.NativeSize.y; }
            GameObject root = reuse;
            if (root == null)
            {
                root = new GameObject(r.ViewName, typeof(RectTransform));
                Undo.RegisterCreatedObjectUndo(root, "Build AUI view " + r.ViewName);
            }
            if (!c.Preview) root.name = r.ViewName;   // the preview names its own root
            var rrt = (RectTransform)root.transform;
            rrt.sizeDelta = new Vector2(W, H);
            if (reuse == null) rrt.localScale = Vector3.one * CanvasScale;
            if (!c.PreviewNested && !c.ComponentOutput)
            {
                var canvas = Ensure<Canvas>(root);
                canvas.renderMode = RenderMode.WorldSpace;
            }
            // 1 unit = 1 mm everywhere. uGUI divides a sprite's PPU by the canvas reference (100)
            // when slicing, so the package sprites are imported at 100 PPU; setting the reference to
            // 1 here was measured NOT to survive into the saved prefab.
            if (!c.Preview)
            {
                if(!c.ComponentOutput) Ensure<GraphicRaycaster>(root);
                // Without VRCUiShape the laser passes straight through and nothing can be pressed, with no symptom in the editor.
                if(!c.ComponentOutput) Ensure<VRCUiShape>(root);
                var bc = c.ComponentOutput ? null : Ensure<BoxCollider>(root);
                if(bc!=null) { bc.isTrigger = true; bc.center = Vector3.zero; bc.size = new Vector3(W, H, 10f); }

                c.View = root.GetComponent(type) as AuiView;
                if (c.View == null) c.View = (AuiView)UdonSharpUndo.AddComponent(root, type);

                // <view attach>. Present at all (attach="none" included) means the component exists, so
                // SetAttach has something to drive. UdonSharpEditorUtility.DestroyImmediate, NOT
                // Object.DestroyImmediate: the latter leaves the backing UdonBehaviour on the root,
                // running a program with no proxy.
                var attach = root.GetComponent<AuiAttach>();
                if (r.Info.HasAttach && attach == null) attach = (AuiAttach)UdonSharpUndo.AddComponent(root, typeof(AuiAttach));
                else if (!r.Info.HasAttach && attach != null) { UdonSharpEditorUtility.DestroyImmediate(attach); attach = null; }
                c.Attach = attach;
                // A display-only attached view never takes a laser: an enabled trigger strapped to the
                // player's arm swallows every click aimed past it.
                if(bc!=null) bc.enabled = attach == null || r.Map.SignalCount > 0;
            }

            // Content: what Show/Hide fades and deactivates. Element 0 (the <view>) lives on it.
            var content = new GameObject("Content", typeof(RectTransform));
            content.transform.SetParent(root.transform, false);
            var crt = (RectTransform)content.transform;
            crt.anchorMin = Vector2.zero; crt.anchorMax = Vector2.one; crt.offsetMin = Vector2.zero; crt.offsetMax = Vector2.zero;
            crt.localScale = Vector3.one;
            var cg = content.AddComponent<CanvasGroup>();
            c.Content = content.transform;
            c.ContentRect = crt;
            if (c.View != null)
            {
                c.View.content = content;
                c.View.contentGroup = cg;
                c.View.contentRect = crt;
            }

            AuiNode rootNode = r.Doc.Root;
            int e0 = r.Map.Elem(rootNode, 0);
            Register(c, e0, content, crt, new Vector2(0, 0));
            c.Groups[e0] = cg;
            ApplyBackground(c, rootNode, e0, content.transform, false);
            foreach (AuiNode child in rootNode.Children) BuildNode(c, child, content.transform, 0, rootNode);
            foreach (GameObject popup in c.Popups) popup.transform.SetAsLastSibling();
            return root;
        }

        private static void Register(Ctx c, int e, GameObject go, RectTransform rt, Vector2 basePos)
        {
            c.Objects[e] = go;
            c.Rects[e] = rt;
            c.BasePos[e] = basePos;
        }

        /// <summary>Create the objects of one node (and its subtree) for one repeat row. Mirrors AuiIndexMap.Walk.</summary>
        private static void BuildNode(Ctx c, AuiNode n, Transform parent, int row, AuiNode parentNode)
        {
            if (n.Tag == "repeat" || n.Tag == "template") { BuildRepeat(c, n, parent); return; }
            if (n.IsComponentTag) { BuildNested(c, n, parent, row); return; }

            int e = c.R.Map.Elem(n, row);
            AuiLayoutNode ln = c.R.Layout[n.Index];
            AuiResolvedStyle s = c.R.Styles[n.Index];
            AuiRect local = ln.Local;
            // Chrome inside parked templates needs meaningful dimensions before activation.
            if(c.R.Doc.Root.Get("backend")=="native")
            {
                for(var p=n.Parent;p!=null;p=p.Parent)
                    if(p.Tag=="template")
                    {
                        local=new AuiRect(0,0,ln.IntrinsicW,ln.IntrinsicH);
                        break;
                    }
            }
            if (row > 0 && c.R.Map.Stride[n.Index] > 0 && n.Parent != null && n.Parent.Tag == "repeat")
            {
                AuiLayoutNode rl = c.R.Layout[n.Parent.Index];
                if (rl.Instances != null && row < rl.Instances.Count)
                {
                    AuiRect r0 = rl.Instances[0], ri = rl.Instances[row];
                    local = new AuiRect(local.X + ri.X - r0.X, local.Y + ri.Y - r0.Y, ri.W, ri.H);
                }
            }

            // A modal's backdrop is its own element, baked just before the body so the body draws over it.
            GameObject scrimGo = n.Tag == "modal" ? BuildModalScrim(c, n, parent, s) : null;

            var go = new GameObject(Name(n) + (row>0 && c.R.Map.Stride[n.Index]>0 ? " ["+row+"]" : ""), typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var rt = (RectTransform)go.transform;
            AuiLayoutNode pl = parentNode != null ? c.R.Layout[parentNode.Index] : null;
            float pw = pl != null ? pl.Local.W : c.R.Info.Width, ph = pl != null ? pl.Local.H : c.R.Info.Height;
            // Never stretch anchors: the runtime solver writes sizeDelta / anchoredPosition, which
            // only mean the same thing as the baked rect under top-left anchors and a centre pivot.
            Place(rt, local, false, pw, ph);
            Register(c, e, go, rt, rt.anchoredPosition);
            if (ln.Hidden || (n.HasAttribute("hidden") && n.Get("hidden") != "false")) go.SetActive(false);
            // Built-in rectangular clipping works identically in both runtime
            // integrations and in the component-free preview. It introduces no
            // stencil material copies or per-element Udon behaviour.
            if ((n.Tag=="panel"||n.Tag=="div")&&n.Get("clip")=="true")
                go.AddComponent<RectMask2D>();

            bool interactive = AuiIndexMap.KindOfTag(n.Tag) != AuiIndexMap.KIND_NONE || c.Signal[e] >= 0;
            switch (n.Tag)
            {
                case "text": BuildText(c, n, e, go, s, local, parentNode); break;
                case "icon": BuildIcon(c, n, e, go, s); break;
                case "image": BuildImage(c, n, e, go, s); break;
                case "rawimage": BuildRawImage(c, n, e, go, s); break;
                case "spacer": break;
                case "scroll":
                {
                    ApplyBackground(c,n,e,go.transform,false);
                    var viewport=Child(go.transform,"Viewport"); Stretch(viewport);
                    viewport.gameObject.AddComponent<RectMask2D>();
                    var scrollContent=Child(viewport,"Content");
                    scrollContent.sizeDelta=Vector2.zero;
                    var fitter=scrollContent.gameObject.AddComponent<ContentSizeFitter>();
                    var scroll = go.AddComponent<ScrollRect>();
                    // A transparent raycast surface keeps wheel/drag working in list gaps.
                    if(go.GetComponent<Image>()==null)go.AddComponent<Image>().color=Color.clear;
                    go.GetComponent<Image>().raycastTarget=true;
                    DeclarativeUGUI.Editor.HorizonLayout.Scroll(scroll,viewport,scrollContent,fitter,s.IsRow);
                    if(n.Get("scrollbar","auto")!="hidden")
                    {
                        var track=Child(go.transform,s.IsRow?"Scrollbar Horizontal":"Scrollbar Vertical");
                        var sliding=Child(track,"Sliding Area");
                        var handle=Child(sliding,"Handle");
                        DeclarativeUGUI.Editor.HorizonLayout.ScrollbarChrome(scroll,track,track.gameObject.AddComponent<Image>(),
                            sliding,handle,handle.gameObject.AddComponent<Image>(),track.gameObject.AddComponent<Scrollbar>(),true,true,c.Sdf,s);
                    }
                    else DeclarativeUGUI.Editor.HorizonLayout.ConfigureScrollbar(scroll,null);
                    c.ScrollContent[go]=scrollContent;
                    break;
                }
                case "prefab":
                {
                    var ap=DeclarativeUGUI.Editor.AuthoringCompiler.AssetPath(AuiEditorEnv.AssetPath(c.R.FilePath),n.Get("src"));
                    var prefab=AssetDatabase.LoadAssetAtPath<GameObject>(ap);
                    if(prefab==null||!(prefab.transform is RectTransform))throw new System.InvalidOperationException("Invalid native control prefab: "+ap);
                    var inst=Object.Instantiate(prefab,go.transform,false);inst.name="Control";Stretch((RectTransform)inst.transform);
                    break;
                }
                case "slider": BuildSlider(c, n, e, go, s, local); break;
                case "progress": BuildProgress(c, n, e, go, s); break;
                case "colorpicker": BuildColorPicker(c, n, e, go, s, local); break;
                case "input": BuildInput(c, n, e, go, s, local); break;
                case "select": BuildSelect(c, n, e, go, s, local, row); return; // options handled inside
                case "page":
                {
                    ApplyBackground(c, n, e, go.transform, false);
                    c.Groups[e] = go.AddComponent<CanvasGroup>();
                    // Bake the default page's visibility so the prefab previews the way it starts.
                    AuiPageGroup grp = null;
                    foreach (AuiPageGroup pg in c.R.Info.PageGroups) if (pg.Pages.Contains(n)) grp = pg;
                    if (grp != null && grp.IndexOfPage(n.Id) != ShownPage(c, grp))
                    {
                        c.Groups[e].alpha = 0f;
                        c.Groups[e].blocksRaycasts = false;
                        c.Groups[e].interactable = false;
                        go.SetActive(false);
                    }
                    break;
                }
                case "modal":
                    // The body swallows clicks (raycast) so nothing behind it reacts; it fades with its own group.
                    ApplyBackground(c, n, e, go.transform, true, s);
                    c.Groups[e] = go.AddComponent<CanvasGroup>();
                    c.Popups.Add(scrimGo);
                    c.Popups.Add(go);
                    break;
                default:
                    // panel/div, button, toggle, tab, tabs, pages, option, empty
                    if (c.Preview && n.Tag == "tab") s = PreviewTabStyle(c, n, s);
                    ApplyBackground(c, n, e, go.transform, interactive, s);
                    if (n.Tag == "button" || n.Tag == "toggle" || n.Tag == "tab" || n.Tag == "option")
                        BuildClickableContent(c, n, e, go, s, local);
                    break;
            }

            // An id means "scriptable": it gets a CanvasGroup so SetOpacity works on it.
            if ((NeedsGroup(s) || (n.Id != null && !c.Preview)) && c.Groups[e] == null)
            {
                c.Groups[e] = go.AddComponent<CanvasGroup>();
                c.Groups[e].alpha = s.Opacity;
            }
            if (s.Scale != 1f) rt.localScale = new Vector3(s.Scale, s.Scale, 1f);

            if (c.Signal[e] >= 0) AddSignal(c, n, e, go, s, interactive);

            foreach (AuiNode child in n.Children) BuildNode(c, child, c.ScrollContent.TryGetValue(go,out var scrollHost)?scrollHost:go.transform, row, n);

            if(NativeTooltip.IsTooltip(n))
            {
                DeclarativeUGUI.Editor.HorizonLayout.Tooltip(rt,Ensure<LayoutElement>(go),n,s);
                c.BasePos[e]=rt.anchoredPosition;
                var gate=c.Groups[e]!=null?c.Groups[e]:go.AddComponent<CanvasGroup>();
                gate.blocksRaycasts=false;gate.interactable=false;
                c.Groups[e]=gate;
                // Draw above ordinary siblings but below the select popup.
                // No raycaster: the tooltip cannot steal its trigger's hover.
                go.SetActive(c.Preview&&c.Opt.ShowTooltips);
                DeclarativeUGUI.Editor.HorizonLayout.ConfigureOverlayCanvas(go,false);
            }

            if (n.Tag == "modal" && !ModalShownAtRest(c, n))
            {
                go.SetActive(false);
                if (scrimGo != null) scrimGo.SetActive(false);
            }
        }

        /// <summary>A modal is baked open when enabled="true", or when the preview asks for it.</summary>
        private static bool ModalShownAtRest(Ctx c, AuiNode n)
        {
            if (c.Preview && c.Opt.OpenModals.Contains(AuiPreviewOptions.NodeKey(c.R.ViewName,n))) return true;
            foreach (AuiModalInfo m in c.R.Info.Modals) if (m.Node == n) return m.StartOpen;
            return false;
        }

        /// <summary>The dimming scrim behind a modal: a full-size image under Content that closes the modal on click.</summary>
        private static GameObject BuildModalScrim(Ctx c, AuiNode n, Transform parent, AuiResolvedStyle s)
        {
            var scrim = new GameObject(Name(n) + " backdrop", typeof(RectTransform));
            scrim.transform.SetParent(parent, false);
            var srt = (RectTransform)scrim.transform;
            Stretch(srt);
            var img = scrim.AddComponent<Image>();
            AuiBackground bg = s.Backdrop != null ? s.Backdrop.Background : new AuiBackground { IsNone = true };
            img.color = bg.IsNone ? new Color(0f, 0f, 0f, 0.6f) : ToColor(bg.Color);
            if (bg.Sprite != null) { img.sprite = NamedSprite(c, bg.Sprite); img.type = Image.Type.Sliced; img.pixelsPerUnitMultiplier = 1f; }
            img.raycastTarget = true;
            int se;
            if (!c.R.Map.ModalScrimElem.TryGetValue(n.Index, out se)) return scrim;
            Register(c, se, scrim, srt, Vector2.zero);
            c.Kind[se] = AuiIndexMap.KIND_MODAL_SCRIM;
            var cg = scrim.AddComponent<CanvasGroup>();
            c.Groups[se] = cg;
            if (s.Backdrop != null && s.Backdrop.Opacity < 1f) cg.alpha = s.Backdrop.Opacity;
            if (!c.Preview)
            {
                var btn = scrim.AddComponent<Button>();
                btn.transition = Selectable.Transition.None;
                var nav = btn.navigation; nav.mode = Navigation.Mode.None; btn.navigation = nav;
                c.Buttons[se] = btn;
                AuiSignal sig = MakeSignal(c, scrim, c.Signal[se]);
                Wire(btn.onClick, sig, "_Click");
            }
            return scrim;
        }

        private static string Name(AuiNode n)
        {
            return n.Id != null ? n.Tag + "#" + n.Id : n.Tag;
        }

        /// <summary>The page a group shows at rest: its default, or the preview's pick for it.</summary>
        private static int ShownPage(Ctx c, AuiPageGroup grp)
        {
            if (c.Preview && grp.Id != null)
            {
                string ov;
                if (c.Opt.Pages.TryGetValue(c.R.ViewName + "/" + grp.Id, out ov))
                {
                    int i = grp.IndexOfPage(ov);
                    if (i >= 0) return i;
                }
            }
            return grp.DefaultIndex;
        }

        private static readonly string[] SelectedProps = { "background", "color", "border", "icon-color", "opacity", "scale" };

        /// <summary>The tab of the shown page drawn in its :selected look, so a preview reads like the panel with that tab pressed.</summary>
        private static AuiResolvedStyle PreviewTabStyle(Ctx c, AuiNode tab, AuiResolvedStyle s)
        {
            AuiPageGroup grp = null;
            foreach (AuiPageGroup pg in c.R.Info.PageGroups) if (pg.TabNodes.Contains(tab)) grp = pg;
            if (grp == null) return s;
            int shown = ShownPage(c, grp);
            if (shown < 0 || shown >= grp.Pages.Count || grp.Pages[shown].Id != tab.Get("page")) return s;
            Dictionary<string, string> sel;
            if (!s.States.TryGetValue("selected", out sel)) return s;
            var merged = new AuiResolvedStyle();
            foreach (KeyValuePair<string, string> kv in s.Values) merged.Values[kv.Key] = kv.Value;
            foreach (string p in SelectedProps) { string v; if (sel.TryGetValue(p, out v)) merged.Values[p] = v; }
            foreach (KeyValuePair<string, Dictionary<string, string>> st in s.States) merged.States[st.Key] = st.Value;
            return merged;
        }

        private static bool NeedsGroup(AuiResolvedStyle s)
        {
            if (s.Opacity < 1f) return true;
            foreach (KeyValuePair<string, Dictionary<string, string>> st in s.States)
                if (st.Value.ContainsKey("opacity")) return true;
            return false;
        }

        /// <summary>Anchors top-left, pivot centre (so scale tweens grow from the middle), position from the layout rect.</summary>
        private static void Place(RectTransform rt, AuiRect local, bool fill, float parentW, float parentH)
        {
            rt.localScale = Vector3.one;
            rt.localRotation = Quaternion.identity;
            if (fill)
            {
                rt.anchorMin = Vector2.zero;
                rt.anchorMax = Vector2.one;
                rt.pivot = new Vector2(0.5f, 0.5f);
                float left = local.X, top = local.Y, right = parentW - local.X - local.W, bottom = parentH - local.Y - local.H;
                rt.offsetMin = new Vector2(left, bottom);
                rt.offsetMax = new Vector2(-right, -top);
                return;
            }
            rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = new Vector2(local.W, local.H);
            rt.anchoredPosition = new Vector2(local.X + local.W * 0.5f, -(local.Y + local.H * 0.5f));
        }

        private static RectTransform Child(Transform parent, string name)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var rt = (RectTransform)go.transform;
            rt.localScale = Vector3.one;
            return rt;
        }

        private static void Stretch(RectTransform rt, float left = 0, float top = 0, float right = 0, float bottom = 0)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.offsetMin = new Vector2(left, bottom);
            rt.offsetMax = new Vector2(-right, -top);
        }

        // ================================================================ pieces

        // SPRITE LOOKUPS ARE CACHED. A named sprite outside the package cost a project-wide
        // FindAssets per element per build; at a preview rebuild per save that was the slowest
        // step. Entries are dropped when a sprite or icon is imported (the postprocessor calls
        // ClearSpriteCache) and a destroyed object is treated as a miss.
        private static readonly Dictionary<string, Sprite> SpriteCache = new Dictionary<string, Sprite>();

        public static void ClearSpriteCache()
        {
            SpriteCache.Clear();
            MaterialCache.Clear();
        }

        private static Sprite CachedSprite(string key, System.Func<Sprite> load)
        {
            Sprite s;
            if (SpriteCache.TryGetValue(key, out s) && s != null) return s;
            s = load();
            SpriteCache[key] = s;
            return s;
        }

        private static Sprite PackageSprite(string name)
        {
            return CachedSprite("pkg:" + name, () => DeclarativeUGUI.Editor.AuiChrome.LoadSprite(name));
        }

        private static Sprite RoundedSprite(Ctx c, float radius, bool border)
        {
            return PackageSprite(DeclarativeUGUI.Editor.AuiChrome.RoundedName(radius,border));
        }

        private static Sprite NamedSprite(Ctx c, string name)
        {
            // background: sprite(Name) -> package Sprites first, then any sprite asset with that name in the project
            var local=DeclarativeUGUI.Editor.AuthoringCompiler.Load<Sprite>(AuiEditorEnv.AssetPath(c.R.FilePath),name);
            if(local!=null){if(c.ImportContext!=null)c.ImportContext.DependsOnArtifact(AssetDatabase.GetAssetPath(local));return local;}
            var s = PackageSprite(name);
            if (s != null) return s;
            s = CachedSprite("named:" + name, () =>
            {
                foreach (string guid in AssetDatabase.FindAssets(name + " t:Sprite"))
                {
                    string p = AssetDatabase.GUIDToAssetPath(guid);
                    if (Path.GetFileNameWithoutExtension(p) == name) return AssetDatabase.LoadAssetAtPath<Sprite>(p);
                }
                return null;
            });
            if (s == null) AuiLog.Warn("sprite '" + name + "' not found");
            else if(c.ImportContext!=null)c.ImportContext.DependsOnArtifact(AssetDatabase.GetAssetPath(s));
            return s;
        }

        private static Color ToColor(AuiColor c)
        {
            return new Color(c.R, c.G, c.B, c.A);
        }

        private static readonly Dictionary<string, Material> MaterialCache = new Dictionary<string, Material>();
        public const string GeneratedMaterialDir = "Assets/AUI/Generated/Materials";

        /// <summary>background: material(Name) -> any Material asset of that name in the project.</summary>
        private static Material NamedMaterial(Ctx c, string name)
        {
            Material m=DeclarativeUGUI.Editor.AuthoringCompiler.Load<Material>(AuiEditorEnv.AssetPath(c.R.FilePath),name);
            if(m!=null){if(c.ImportContext!=null)c.ImportContext.DependsOnArtifact(AssetDatabase.GetAssetPath(m));return m;}
            if (MaterialCache.TryGetValue("named:" + name, out m) && m != null) return m;
            foreach (string guid in AssetDatabase.FindAssets(name + " t:Material"))
            {
                string p = AssetDatabase.GUIDToAssetPath(guid);
                if (Path.GetFileNameWithoutExtension(p) == name) { m = AssetDatabase.LoadAssetAtPath<Material>(p); break; }
            }
            if (m == null) AuiLog.Warn("material '" + name + "' not found");
            else if(c.ImportContext!=null)c.ImportContext.DependsOnArtifact(AssetDatabase.GetAssetPath(m));
            MaterialCache["named:" + name] = m;
            return m;
        }

        /// <summary>background: shader(Name) -> one Material asset per shader under Assets/AUI/Generated/Materials, created on first use.</summary>
        private static Material ShaderMaterial(Ctx c, string shaderName)
        {
            Material m;
            
            Shader sh = Shader.Find(shaderName);
            if (sh == null) { AuiLog.Warn("shader '" + shaderName + "' not found"); return null; }
            if(c.ImportContext==null) return new Material(sh) { hideFlags=HideFlags.HideAndDontSave };
            if(c.OwnedShaders.TryGetValue(shaderName,out m))return m;
            m=new Material(sh){name=shaderName};
            c.ImportContext.AddObjectToAsset("shader-"+shaderName,m);
            c.OwnedShaders[shaderName]=m;
            return m;
        }

        private static Material BackgroundMaterial(Ctx c, AuiBackground bg)
        {
            if (bg.Material != null) return NamedMaterial(c, bg.Material);
            if (bg.Shader != null) return ShaderMaterial(c, bg.Shader);
            return null;
        }

        /// <summary>Background image on the element itself (elemBg) and an optional Border child (elemBorder).</summary>
        private static void ApplyBackground(Ctx c, AuiNode n, int e, Transform t, bool raycast, AuiResolvedStyle s = null)
        {
            if (s == null) s = c.R.Styles[n.Index];
            AuiBackground bg = s.Background;
            bool needsRaycast = raycast || c.Signal[e] >= 0;
            var shapeStyle=c.R.Styles[n.Index];
            if(AuiSdfStyle.Uses(shapeStyle))
            {
                var image=t.gameObject.AddComponent<Image>();
                c.Sdf.Paint(image,shapeStyle);image.color=bg.IsNone?Color.clear:ToColor(bg.Color);image.raycastTarget=needsRaycast;
                c.Bg[e]=image;c.Procedural[e]=true;
                if(DeclarativeUGUI.Editor.SdfPanelMaterials.Outer(shapeStyle,out var shadow))
                {
                    var rect=Child(t,"SDF shadow");
                    var le=rect.gameObject.AddComponent<LayoutElement>();le.ignoreLayout=true;
                    c.Sdf.PaintOuter(rect.gameObject.AddComponent<Image>(),shapeStyle,shadow);
                    rect.SetAsFirstSibling();
                }
                return;
            }
            if (!bg.IsNone || needsRaycast)
            {
                var img = t.gameObject.AddComponent<Image>();
                if (bg.IsNone)
                {
                    // Transparent, but shaped by the element's radius: a state that later paints a
                    // colour (.ghost:hover) must get the same corners as a button that had one at rest.
                    img.color = new Color(0, 0, 0, 0);
                    img.sprite = RoundedSprite(c, s.Radius, false);
                    img.type = Image.Type.Sliced;
                    img.pixelsPerUnitMultiplier = 1f;
                }
                else
                {
                    img.sprite = bg.Sprite != null ? NamedSprite(c, bg.Sprite) : RoundedSprite(c, s.Radius, false);
                    img.type = Image.Type.Sliced;
                    img.pixelsPerUnitMultiplier = 1f;
                    img.color = ToColor(bg.Color);
                    // material() / shader(): the image keeps its (radius) sprite as _MainTex and its colour as the vertex tint.
                    if (bg.HasMaterial) img.material = BackgroundMaterial(c, bg);
                }
                img.raycastTarget = needsRaycast;
                c.Bg[e] = img;
            }
            AuiColor bc;
            if (s.Color("border", out bc) && !bc.IsTransparent)
            {
                RectTransform brt = Child(t, "Border");
                Stretch(brt);
                var bimg = brt.gameObject.AddComponent<Image>();
                bimg.sprite = RoundedSprite(c, s.Radius, true);
                bimg.type = Image.Type.Sliced;
                bimg.color = ToColor(bc);
                bimg.raycastTarget = false;
                c.Border[e] = bimg;
            }
        }

        private static TextMeshProUGUI MakeLabel(Ctx c, Transform parent, string name, AuiResolvedStyle s, string initial, TextAlignmentOptions align, bool wrap, bool ellipsis)
        {
            RectTransform rt = Child(parent, name);
            Stretch(rt);
            var t = rt.gameObject.AddComponent<TextMeshProUGUI>();
            t.font = AuiTextMeasurer.FontFor(c.Fonts, s.FontWeight);
            t.fontSize = s.FontSize;
            AuiColor col;
            t.color = s.Color("color", out col) ? ToColor(col) : Color.white;
            t.alignment = align;
            t.enableWordWrapping = wrap;
            t.overflowMode = ellipsis ? TextOverflowModes.Ellipsis : TextOverflowModes.Overflow;
            t.richText = false;
            t.raycastTarget = false;
            if (s.LineHeight > 0) t.lineSpacing = (s.LineHeight - 1f) * 100f;
            t.text = initial ?? "";
            return t;
        }

        private static TextAlignmentOptions Align(string h)
        {
            if (h == "center") return TextAlignmentOptions.Center;
            if (h == "right") return TextAlignmentOptions.Right;
            return TextAlignmentOptions.Left;
        }

        private static string Preview(Ctx c, string key, string fallback)
        {
            if (key == null) return fallback;
            if (c.Lang == null) return key;
            int lang = c.Lang.DefaultLanguage;
            if (c.Preview && c.Opt.LangCode != null)
            {
                int i = c.Lang.IndexOfLanguage(c.Opt.LangCode);
                if (i >= 0) lang = i;
            }
            return c.Lang.GetWithFallback(lang, key) ?? key;
        }

        private static int KeyIndex(Ctx c, string key)
        {
            return key == null || c.Lang == null ? -1 : c.Lang.IndexOfKey(key);
        }

        /// <param name="local">The element's rect for THIS row (a repeat row is offset from the template's).</param>
        private static void BuildText(Ctx c, AuiNode n, int e, GameObject go, AuiResolvedStyle s, AuiRect local, AuiNode parentNode)
        {
            bool wrap = Flag(n, "wrap");
            // A single-line text never overflows its box: keyed or bound, it ellipsises.
            bool ellipsis = Flag(n, "ellipsis") || !wrap;
            string key = n.Get("key");
            string initial = key != null ? Preview(c, key, key) : (n.Get("text") != null ? "" : n.Text);
            var t = go.AddComponent<TextMeshProUGUI>();
            t.font = AuiTextMeasurer.FontFor(c.Fonts, s.FontWeight);
            t.fontSize = s.FontSize;
            AuiColor col;
            t.color = s.Color("color", out col) ? ToColor(col) : Color.white;
            t.alignment = Align(s.TextAlign);
            t.enableWordWrapping = wrap;
            t.overflowMode = ellipsis ? TextOverflowModes.Ellipsis : TextOverflowModes.Overflow;
            // RICH TEXT IS DECIDED HERE AND NOWHERE ELSE: TextMeshProUGUI.richText is not exposed to
            // Udon, so a label cannot be switched in-world. Off unless the markup says rich="true";
            // an unescaped string reaching a label baked off shows its tags as typed, never as markup.
            t.richText = AuiAnalyzer.IsRichText(n);
            t.raycastTarget = false;
            if (s.LineHeight > 0) t.lineSpacing = (s.LineHeight - 1f) * 100f;
            // max-lines: a wrapped label stops after this many lines (TMP's own cap; with Ellipsis it ends in "...").
            int maxLines;
            if (wrap && int.TryParse(n.Get("max-lines") ?? "", out maxLines) && maxLines > 0) t.maxVisibleLines = maxLines;
            t.text = initial ?? "";
            c.Text[e] = t;
            c.Key[e] = KeyIndex(c, key);
            // RUNTIME TEXT IS RE-MEASURED IN-WORLD. The box baked here is the solver's sample width;
            // AuiView.Layout measures the real string through LayoutUtility and re-solves the row,
            // so no widen-to-parent or ContentSizeFitter hack is needed any more.
        }

        private static bool Flag(AuiNode n, string attr)
        {
            string v = n.Get(attr);
            return v != null && v != "false";
        }

        private static Sprite IconSprite(Ctx c, string name)
        {
            if (string.IsNullOrEmpty(name)) return null;
            Sprite s = CachedSprite("icon:" + name, () =>
            {
                foreach (string p in c.Ws.IconPaths)
                {
                    if (Path.GetFileNameWithoutExtension(p) != name) continue;
                    string ap = AuiEditorEnv.AssetPath(p);
                    if (ap == null) continue;
                    var sp = AssetDatabase.LoadAssetAtPath<Sprite>(ap);
                    if (sp != null) return sp;
                }
                return null;
            });
            if (s == null) AuiLog.Warn("icon '" + name + "' has no sprite (is the SVG imported as a Textured Sprite?)");
            return s;
        }

        private static Image MakeIcon(Ctx c, Transform parent, string name, string icon, AuiResolvedStyle s, float size)
        {
            RectTransform rt = Child(parent, name);
            rt.anchorMin = rt.anchorMax = new Vector2(0f, 0.5f);
            rt.pivot = new Vector2(0f, 0.5f);
            rt.sizeDelta = new Vector2(size, size);
            var img = rt.gameObject.AddComponent<Image>();
            img.sprite = IconSprite(c, icon);
            img.preserveAspect = true;
            img.raycastTarget = false;
            AuiColor col;
            img.color = s.Color("icon-color", out col) ? ToColor(col) : Color.white;
            return img;
        }

        private static void BuildIcon(Ctx c, AuiNode n, int e, GameObject go, AuiResolvedStyle s)
        {
            var img = go.AddComponent<Image>();
            AuiColor col;
            Color tint=s.Color("icon-color",out col)?ToColor(col):Color.white;
            if(AuiSdfStyle.IsSymbolIcon(n))
                c.Sdf.PaintSymbol(img,n.Get("name"),tint,n.Get("mode")=="procedural-uv");
            else
            {
                img.sprite=IconSprite(c,n.Get("name"));
                img.preserveAspect=true;
                img.color=tint;
                img.raycastTarget=false;
            }
            c.Icon[e] = img;
        }

        private static void BuildImage(Ctx c, AuiNode n, int e, GameObject go, AuiResolvedStyle s)
        {
            var img = go.AddComponent<Image>();
            string src = n.Get("src");
            string p = DeclarativeUGUI.Editor.AuthoringCompiler.AssetPath(AuiEditorEnv.AssetPath(c.R.FilePath),src);
            img.sprite = p != null ? AssetDatabase.LoadAssetAtPath<Sprite>(p) : null;
            if (img.sprite == null) AuiLog.Warn("image '" + src + "' not found or not a Sprite");
            string mode = n.Get("mode", "simple");
            img.type = mode == "sliced" ? Image.Type.Sliced : Image.Type.Simple;
            img.preserveAspect = mode == "fit";
            img.raycastTarget = false;
            c.Bg[e] = img;
        }

        private static void BuildRawImage(Ctx c, AuiNode n, int e, GameObject go, AuiResolvedStyle s)
        {
            // THE RAWIMAGE GOES INTO c.Raw, NEVER c.Bg. The cascade writes sprite, material and
            // colour into elemBg on every state change; a texture a script set would be lost.
            // The tint stays white: `color` is inherited text colour, and taking it would dim
            // every thumbnail to the muted grey of the label beside it.
            var raw = go.AddComponent<RawImage>();
            raw.texture = n.HasAttribute("src") ? DeclarativeUGUI.Editor.AuthoringCompiler.Load<Texture>(AuiEditorEnv.AssetPath(c.R.FilePath),n.Get("src")) : null;
            raw.uvRect = new Rect(0f, 0f, 1f, 1f);
            raw.raycastTarget = false;
            raw.color = Color.white;
            // A RawImage with no texture draws a solid white quad; bake it off until a texture arrives
            // (SetRawTexture toggles it), so a parent's background shows through as the placeholder.
            raw.enabled = raw.texture != null;
            c.Raw[e] = raw;
            // mask="circle": a shader, never a Mask / RectMask2D (both copy a material per masked
            // graphic, the cost this package exists to avoid). The material is this element's
            // alone because the shader needs this element's uvRect (see AuiCircleMask.shader).
            if (AuiAnalyzer.IsCircleMask(n))
            {
                Material m = CircleMaskMaterial(c, e.ToString());
                if (m != null) { raw.material = m; c.RawMat[e] = m; }
            }
        }

        // ---------------------------------------------------------------- circle masks

        public const string CircleMaskDir = GeneratedMaterialDir + "/CircleMask";
        private static readonly Vector4 WholeUvRect = new Vector4(0f, 0f, 1f, 1f);

        private static Material CircleMaskTemplate()
        {
            Material t;
            if (MaterialCache.TryGetValue("mask:template", out t) && t != null) return t;
            t = AssetDatabase.LoadAssetAtPath<Material>(AuiEditorEnv.PackageAssetRoot + "/Runtime/Shaders/AuiCircleMask.mat");
            if (t == null)
            {
                // The shipped material is only a template; the shader alone is enough to make one.
                Shader sh = Shader.Find("AUI/CircleMask");
                if (sh != null) t = new Material(sh) { name = "AuiCircleMask", hideFlags = HideFlags.DontSave };
            }
            if (t == null) AuiLog.Warn("mask=\"circle\": neither Runtime/Shaders/AuiCircleMask.mat nor the AUI/CircleMask shader was found; the image is baked unmasked.");
            MaterialCache["mask:template"] = t;
            return t;
        }

        /// <summary>
        /// ONE MATERIAL PER MASKED ELEMENT, as an asset under CircleMask/&lt;View&gt;/&lt;name&gt;.mat.
        /// AuiView.SetRawUv writes the element's uvRect into it, and a uGUI Graphic has no
        /// per-instance material (Graphic.material is the asset itself, and a CanvasRenderer ignores
        /// MaterialPropertyBlocks), so two elements sharing one would draw each other's circle.
        /// Baked rather than copied in-world because Material's constructor is not something this
        /// package has verified Udon exposes, and SetVector is. The name is stable across rebuilds
        /// (element index, or node and row for a nested copy), so the asset and its GUID survive and
        /// the prefab diff stays empty. The preview writes no assets: it shares the template, which
        /// is right because the preview never sets a uv.
        /// </summary>
        private static Material CircleMaskMaterial(Ctx c, string name)
        {
            Material template = CircleMaskTemplate();
            if (template == null) return null;
            if (c.Preview) return template;
            if(c.ImportContext!=null)
            {
                var owned=new Material(template) { name=name, hideFlags=HideFlags.None };
                c.ImportContext.AddObjectToAsset("mask-"+name,owned);
                return owned;
            }
            throw new System.InvalidOperationException("Circle mask requires an import context.");
        }

        /// <summary>
        /// A NESTED VIEW'S MASKS ARE COPIED INTO THE HOST. The child prefab carries one material per
        /// masked element, and every instance of that prefab references the same files: two copies
        /// of a card in one host (two nested tags, or a slot's parked copies) would move each
        /// other's circle with every SetRawUv. Each AuiView in the instance (the child and any view
        /// nested in it) gets host-owned materials named by the host node, row and view, set on both
        /// the RawImage and the view's elemRawMat, as prefab-instance overrides the host saves.
        /// </summary>
        private static void RehomeCircleMasks(Ctx c, GameObject inst, AuiNode n, int row)
        {
            AuiView[] views = inst.GetComponentsInChildren<AuiView>(true);
            for (int k = 0; k < views.Length; k++)
            {
                AuiView v = views[k];
                if (v.elemRawMat == null || v.elemRaw == null) continue;
                bool any = false;
                for (int i = 0; i < v.elemRawMat.Length && i < v.elemRaw.Length; i++)
                {
                    if (v.elemRawMat[i] == null || v.elemRaw[i] == null) continue;
                    Material m = CircleMaskMaterial(c, "n" + n.Index + "r" + row + "_" + k + "_" + i);
                    if (m == null) continue;
                    v.elemRawMat[i] = m;
                    v.elemRaw[i].material = m;
                    
                    any = true;
                }
                if (!any) continue;
                EditorUtility.SetDirty(v);
                
                c.MaskViews.Add(v);
            }
        }

        /// <summary>Icon + label inside a button-like element, laid out left to right inside the padding.</summary>
        private static void BuildClickableContent(Ctx c, AuiNode n, int e, GameObject go, AuiResolvedStyle s, AuiRect local)
        {
            AuiBox p = s.Padding;
            string icon = n.Get("icon");
            string key = n.Get("key");
            bool hasLabel = key != null || (n.Text != null && !NativeTooltip.HasContentChildren(n));
            float x = p.Left;
            bool checkbox=AuiSdfStyle.HasToggleParts(n,s);
            if(checkbox)
            {
                float size=AuiSdfStyle.ToggleBoxSize;
                var box=Child(go.transform,"Check Box");
                box.anchorMin=box.anchorMax=new Vector2(0f,.5f);
                box.pivot=new Vector2(0f,.5f);
                box.sizeDelta=new Vector2(size,size);
                box.anchoredPosition=new Vector2(x,0f);
                var boxImage=box.gameObject.AddComponent<Image>();
                boxImage.sprite=RoundedSprite(c,4,false);boxImage.type=Image.Type.Sliced;
                boxImage.color=new Color(.18f,.23f,.3f,1f);
                var boxStyle=AuiSdfStyle.Part(s,"box");
                if(boxStyle!=null)c.Sdf.Paint(boxImage,boxStyle);
                boxImage.raycastTarget=false;c.ToggleBox[e]=boxImage;

                var mark=Child(box,"Check Mark");
                Stretch(mark,4f,4f,4f,4f);
                var markImage=mark.gameObject.AddComponent<Image>();
                var markStyle=AuiSdfStyle.Part(s,"mark");
                if(markStyle!=null)c.Sdf.Paint(markImage,markStyle);
                else if(AuiSdfStyle.ProceduralSymbols(s))
                    c.Sdf.PaintSymbol(markImage,"check",s.Color("color",out var checkTint)?ToColor(checkTint):Color.white);
                else{markImage.sprite=IconSprite(c,"check");markImage.preserveAspect=true;}
                markImage.raycastTarget=false;
                markImage.enabled=false;c.SelectionMark[e]=markImage;
                x+=size+AuiSdfStyle.ToggleLabelGap;
            }
            if (icon != null)
            {
                Image img = MakeIcon(c, go.transform, "Icon", icon, s, IconSize);
                float ix = hasLabel || NativeTooltip.HasContentChildren(n) ? x : (local.W - IconSize) * 0.5f;
                ((RectTransform)img.transform).anchoredPosition = new Vector2(ix, 0f);
                c.Icon[e] = img;
                x += IconSize + s.Gap;
            }
            if (hasLabel)
            {
                TextMeshProUGUI t = MakeLabel(c, go.transform, "Label", s, key != null ? Preview(c, key, key) : n.Text,
                    checkbox || icon != null || s.Justify != "center" ? TextAlignmentOptions.Left : TextAlignmentOptions.Center, false, true);
                // No vertical inset: a TMP rect shorter than one line renders NOTHING under Ellipsis
                // overflow, and padding 8 on a 36 mm control leaves 20 mm for an 18 pt line.
                Stretch((RectTransform)t.transform, x, 0f, p.Right, 0f);
                c.Text[e] = t;
                c.Key[e] = KeyIndex(c, key);
            }
        }

        private static void PaintSliderPart(Ctx c,int e,Image image,AuiResolvedStyle s,string role,int flag)
        {
            var part=AuiSdfStyle.Part(s,role);
            if(part==null)return;
            c.Sdf.Paint(image,part);c.SliderParts[e]|=flag;
        }

        // A progress indicator shares Slider's native normalized-fill geometry, but never
        // participates in pointer dispatch, navigation, or value-change events.
        private static void BuildProgress(Ctx c, AuiNode n, int e, GameObject go, AuiResolvedStyle s)
        {
            ApplyBackground(c,n,e,go.transform,false,s);
            // Unlike the interactive slider, progress has no thumb inset or
            // independent hit area. Slider drives the fill against its parent
            // directly, just as in the SDK-free native authoring writer.
            RectTransform fill=Child(go.transform,"Fill");Stretch(fill);
            var image=fill.gameObject.AddComponent<Image>();
            image.sprite=RoundedSprite(c,4,false);
            image.type=Image.Type.Sliced;
            image.color=s.Color("color",out var color)?ToColor(color):Color.white;
            image.raycastTarget=false;
            PaintSliderPart(c,e,image,s,"fill",1);

            var meter=go.AddComponent<Slider>();
            meter.interactable=false;
            meter.transition=Selectable.Transition.None;
            var nav=meter.navigation;nav.mode=Navigation.Mode.None;meter.navigation=nav;
            meter.direction=Slider.Direction.LeftToRight;
            AuiNum.TryParse(n.Get("min","0"),out float min);
            AuiNum.TryParse(n.Get("max","1"),out float max);
            AuiNum.TryParse(n.Get("value",n.Get("min","0")),out float value);
            meter.minValue=min;meter.maxValue=max;
            meter.fillRect=fill;
            meter.SetValueWithoutNotify(value);
            c.Sliders[e]=meter;
        }

        private static void BuildSlider(Ctx c, AuiNode n, int e, GameObject go, AuiResolvedStyle s, AuiRect local)
        {
            AuiColor fillCol;
            AuiBackground bg = s.Background;
            Color track = !bg.IsNone ? ToColor(bg.Color) : new Color(1, 1, 1, 0.2f);
            Color fill = s.Color("color", out fillCol) ? ToColor(fillCol) : Color.white;
            string fmt = n.Get("format-key");
            float labelW = fmt != null ? Mathf.Min(72f, local.W * 0.35f) : 0f;
            float trackH = 6f, handle = c.R.Doc.Root.Get("backend")=="native"?20f:Mathf.Max(0,Mathf.Min(local.H,20f));
            // The entire control is a hit region, not just the painted track.
            var hit=go.AddComponent<Image>();hit.color=Color.clear;hit.raycastTarget=true;

            var slider = go.AddComponent<Slider>();
            RectTransform trackRt = Child(go.transform, "Track");
            trackRt.anchorMin = new Vector2(0f, 0.5f); trackRt.anchorMax = new Vector2(1f, 0.5f); trackRt.pivot = new Vector2(0.5f, 0.5f);
            trackRt.offsetMin = new Vector2(handle * 0.5f, -trackH * 0.5f); trackRt.offsetMax = new Vector2(-(handle * 0.5f + labelW + (labelW > 0 ? s.Gap : 0)), trackH * 0.5f);
            var trackImg = trackRt.gameObject.AddComponent<Image>();
            trackImg.sprite = RoundedSprite(c, 4, false); trackImg.type = Image.Type.Sliced; trackImg.color = track; trackImg.raycastTarget = true;
            c.Bg[e] = trackImg;
            if(AuiSdfStyle.Uses(s)){c.Sdf.Paint(trackImg,s);c.Procedural[e]=true;}

            RectTransform fillArea = Child(go.transform, "Fill Area");
            fillArea.anchorMin = new Vector2(0f, 0.5f); fillArea.anchorMax = new Vector2(1f, 0.5f); fillArea.pivot = new Vector2(0.5f, 0.5f);
            fillArea.offsetMin = new Vector2(handle * 0.5f, -trackH * 0.5f); fillArea.offsetMax = new Vector2(-(handle * 0.5f + labelW + (labelW > 0 ? s.Gap : 0)), trackH * 0.5f);
            RectTransform fillRt = Child(fillArea, "Fill");
            Stretch(fillRt);
            var fillImg = fillRt.gameObject.AddComponent<Image>();
            fillImg.sprite = RoundedSprite(c, 4, false); fillImg.type = Image.Type.Sliced; fillImg.color = fill; fillImg.raycastTarget = false;

            RectTransform handleArea = Child(go.transform, "Handle Slide Area");
            handleArea.anchorMin = new Vector2(0f, .5f); handleArea.anchorMax = new Vector2(1f, .5f); handleArea.pivot = new Vector2(0.5f, 0.5f);
            handleArea.offsetMin = new Vector2(handle * 0.5f, -handle*.5f); handleArea.offsetMax = new Vector2(-(handle * 0.5f + labelW + (labelW > 0 ? s.Gap : 0)), handle*.5f);
            RectTransform handleRt = Child(handleArea, "Handle");
            // Unity Slider drives both handle anchors, including its cross axis.
            handleRt.anchorMin = Vector2.zero;handleRt.anchorMax=new Vector2(0,1);
            handleRt.pivot = new Vector2(0.5f, 0.5f);
            handleRt.sizeDelta = new Vector2(handle, 0);
            handleRt.anchoredPosition=Vector2.zero;
            var handleImg = handleRt.gameObject.AddComponent<Image>();
            // A dot: the unsliced circle sprite drawn square, never the 9-slice (its corners exceed a 20 mm box).
            handleImg.sprite = PackageSprite("Circle");
            // The handle is the slider's "icon": icon-color when the sheet sets one, else the fill colour.
            AuiColor handleCol;
            handleImg.type = Image.Type.Simple; handleImg.preserveAspect = true; handleImg.raycastTarget = true;
            handleImg.color = s.Color("icon-color", out handleCol) && !handleCol.IsTransparent ? ToColor(handleCol) : fill;
            c.Icon[e] = handleImg; // icon-color rows tint legacy handles
            PaintSliderPart(c,e,fillImg,s,"fill",1);
            PaintSliderPart(c,e,handleImg,s,"thumb",2);

            slider.fillRect = fillRt;
            slider.handleRect = handleRt;
            slider.targetGraphic = handleImg;
            slider.transition = Selectable.Transition.None;
            var nav = slider.navigation; nav.mode = Navigation.Mode.None; slider.navigation = nav;
            slider.direction = Slider.Direction.LeftToRight;
            float min, max, step;
            AuiNum.TryParse(n.Get("min", "0"), out min);
            AuiNum.TryParse(n.Get("max", "1"), out max);
            AuiNum.TryParse(n.Get("step", "0"), out step);
            slider.minValue = min;
            slider.maxValue = max;
            slider.wholeNumbers = step >= 1f;
            slider.value = min;
            c.Sliders[e] = slider;

            if (fmt != null)
            {
                RectTransform lrt = Child(go.transform, "Value");
                lrt.anchorMin = new Vector2(1f, 0f); lrt.anchorMax = new Vector2(1f, 1f); lrt.pivot = new Vector2(1f, 0.5f);
                lrt.offsetMin = new Vector2(-labelW, 0f); lrt.offsetMax = new Vector2(0f, 0f);
                var t = lrt.gameObject.AddComponent<TextMeshProUGUI>();
                t.font = AuiTextMeasurer.FontFor(c.Fonts, s.FontWeight);
                t.fontSize = s.FontSize;
                AuiColor col;
                t.color = s.Color("color", out col) ? ToColor(col) : Color.white;
                t.alignment = TextAlignmentOptions.Right;
                t.richText = false;
                t.raycastTarget = false;
                t.text = Preview(c, fmt, fmt).Replace("{value}", "0");
                c.Text[e] = t;
                c.Key[e] = KeyIndex(c, fmt);
            }
        }

        /// <summary>
        /// &lt;colorpicker&gt;: a saturation/brightness square (a base tinted to the hue, SatRamp and
        /// ValRamp over it, which compose HSV exactly) and a hue bar on the right, each with a
        /// committed cursor and a hover dot, and over each the invisible pointer sliders that are
        /// the only raycast targets besides the background. A cursor that ate the press would leave
        /// the picker unable to move off the spot it is on, so none of the drawn parts takes one.
        /// </summary>
        private static void BuildColorPicker(Ctx c, AuiNode n, int e, GameObject go, AuiResolvedStyle s, AuiRect local)
        {
            ApplyBackground(c, n, e, go.transform, true, s);
            float minValue;
            if (!AuiNum.TryParse(n.Get("min-value", "0"), out minValue)) minValue = 0f;
            minValue = Mathf.Clamp(minValue, 0f, 0.95f);

            float gap = s.Gap > 0f ? s.Gap : 8f;
            float barW = Mathf.Clamp(local.H * 0.12f, 14f, 28f);
            AuiBox p = s.Padding;

            RectTransform square = Child(go.transform, "Square");
            Stretch(square, p.Left, p.Top, p.Right + barW + gap, p.Bottom);
            Image baseImg = RampImage(square, "Base", null, Color.red);
            RampImage(square, "Saturation", PackageSprite("SatRamp"), Color.white);
            RampImage(square, "Value", PackageSprite("ValRamp"), new Color(1f, 1f, 1f, 1f - minValue));
            RectTransform squareCursor = Marker(c, square, "Cursor", 18f, 18f, true);
            RectTransform squareHover = Marker(c, square, "Hover", 8f, 8f, false);

            RectTransform hue = Child(go.transform, "Hue");
            hue.anchorMin = new Vector2(1f, 0f); hue.anchorMax = new Vector2(1f, 1f); hue.pivot = new Vector2(0.5f, 0.5f);
            hue.offsetMin = new Vector2(-(p.Right + barW), p.Bottom); hue.offsetMax = new Vector2(-p.Right, -p.Top);
            RampImage(hue, "Bar", PackageSprite("HueBar"), Color.white);
            RectTransform hueCursor = Marker(c, hue, "Cursor", barW + 8f, 10f, true);
            RectTransform hueHover = Marker(c, hue, "Hover", barW, 4f, false);
            if (PackageSprite("HueBar") == null) AuiLog.Warn("the colorpicker ramps are missing from the package Sprites; run AUI/Generate Sprites.");

            if (c.Preview) return;
            var picker = (AuiColorPicker)UdonSharpUndo.AddComponent(go, typeof(AuiColorPicker));
            picker.view = c.View;
            picker.elem = e;
            picker.square = square;
            picker.hueBar = hue;
            picker.squareBase = baseImg;
            picker.squareCursor = squareCursor;
            picker.squareHover = squareHover;
            picker.hueCursor = hueCursor;
            picker.hueHover = hueHover;
            picker.minValue = minValue;
            picker.interactable = n.Get("disabled") != "true";
            c.ColorPickers[e] = picker;

            // WHERE THE POINTER IS comes from uGUI, not from a ray (BuilderVersion 25): invisible
            // sliders over the two parts, whose own OnPointerDown / OnDrag read the event's position.
            // The VR laser does not leave the hand along TrackingData's forward, so a computed ray
            // only met the picker where the player's finger touched it. See AuiColorPicker.
            // The picker takes the raw events itself: it has no AuiSignal, because the view would
            // only have to hand every one of them straight back.
            var ub = UdonSharpEditorUtility.GetBackingUdonBehaviour(picker);
            int rowCount = AuiColorPicker.ROWS;
            var rows = new Slider[rowCount];
            for (int i = 0; i < rowCount; i++)
            {
                // Bottom row first: row i covers [i/N, (i+1)/N] of the square's height.
                Slider row = PointerSlider(square, "Row " + i, Slider.Direction.LeftToRight,
                                           new Vector2(0f, (float)i / rowCount), new Vector2(1f, (float)(i + 1) / rowCount));
                PointerEvents(row.gameObject, ub, "_R" + i);
                UnityEventTools.AddStringPersistentListener(row.onValueChanged, ub.SendCustomEvent, "_Moved");
                row.interactable = picker.interactable;
                rows[i] = row;
            }
            picker.rows = rows;

            Slider hueSlider = PointerSlider(hue, "Pointer", Slider.Direction.BottomToTop, Vector2.zero, Vector2.one);
            PointerEvents(hueSlider.gameObject, ub, "_HueEnter");
            UnityEventTools.AddStringPersistentListener(hueSlider.onValueChanged, ub.SendCustomEvent, "_Moved");
            hueSlider.interactable = picker.interactable;
            picker.hueSlider = hueSlider;
        }

        /// <summary>
        /// An invisible slider over part of a colorpicker, there only to turn the pointer into a
        /// 0..1 value. Its raycast target is a transparent image; its handle is an empty rect whose
        /// parent (the slider itself) is the area the value is measured across.
        /// </summary>
        private static Slider PointerSlider(RectTransform parent, string name, Slider.Direction dir, Vector2 anchorMin, Vector2 anchorMax)
        {
            RectTransform rt = Child(parent, name);
            rt.anchorMin = anchorMin; rt.anchorMax = anchorMax; rt.pivot = new Vector2(0.5f, 0.5f);
            rt.offsetMin = Vector2.zero; rt.offsetMax = Vector2.zero;
            var img = rt.gameObject.AddComponent<Image>();
            img.color = new Color(0f, 0f, 0f, 0f);
            img.raycastTarget = true;

            // The slider BEFORE the EventTrigger added by PointerEvents: uGUI calls a GameObject's
            // handlers in component order, so the value has moved when the picker's _Down reads it.
            var slider = rt.gameObject.AddComponent<Slider>();
            RectTransform handle = Child(rt, "Handle");
            handle.sizeDelta = Vector2.zero;
            slider.handleRect = handle;
            slider.targetGraphic = img;
            slider.transition = Selectable.Transition.None;
            var nav = slider.navigation; nav.mode = Navigation.Mode.None; slider.navigation = nav;
            slider.direction = dir;
            slider.minValue = 0f;
            slider.maxValue = 1f;
            slider.wholeNumbers = false;
            slider.value = 0f;
            return slider;
        }

        /// <summary>Enter (its own event, so the picker knows which part or row), Exit, Down and Up.</summary>
        private static void PointerEvents(GameObject go, VRC.Udon.UdonBehaviour ub, string enter)
        {
            var trigger = go.AddComponent<EventTrigger>();
            foreach (var pair in new[] { new { t = EventTriggerType.PointerEnter, m = enter }, new { t = EventTriggerType.PointerExit, m = "_Exit" },
                                         new { t = EventTriggerType.PointerDown, m = "_Down" }, new { t = EventTriggerType.PointerUp, m = "_Up" } })
            {
                var entry = new EventTrigger.Entry { eventID = pair.t, callback = new EventTrigger.TriggerEvent() };
                UnityEventTools.AddStringPersistentListener(entry.callback, ub.SendCustomEvent, pair.m);
                trigger.triggers.Add(entry);
            }
        }

        private static Image RampImage(RectTransform parent, string name, Sprite sprite, Color color)
        {
            RectTransform rt = Child(parent, name);
            Stretch(rt);
            var img = rt.gameObject.AddComponent<Image>();
            img.sprite = sprite;
            img.type = Image.Type.Simple;
            img.color = color;
            img.raycastTarget = false;
            return img;
        }

        /// <summary>A cursor (white ring over a dark one, readable on any colour) or a hover dot, centred in its parent.</summary>
        private static RectTransform Marker(Ctx c, RectTransform parent, string name, float w, float h, bool ring)
        {
            RectTransform rt = Child(parent, name);
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = new Vector2(w, h);
            var img = rt.gameObject.AddComponent<Image>();
            img.raycastTarget = false;
            if (ring)
            {
                img.sprite = RoundedSprite(c, Mathf.Min(w, h) * 0.5f, true);
                img.type = Image.Type.Sliced;
                img.color = new Color(0f, 0f, 0f, 0.55f);
                RectTransform inner = Child(rt, "Ring");
                Stretch(inner, 1.5f, 1.5f, 1.5f, 1.5f);
                var ii = inner.gameObject.AddComponent<Image>();
                ii.sprite = RoundedSprite(c, Mathf.Min(w, h) * 0.5f - 1.5f, true);
                ii.type = Image.Type.Sliced;
                ii.color = Color.white;
                ii.raycastTarget = false;
            }
            else
            {
                img.sprite = PackageSprite("Circle");
                img.color = new Color(1f, 1f, 1f, 0.8f);
                rt.gameObject.SetActive(false);
            }
            return rt;
        }

        private static void BuildInput(Ctx c, AuiNode n, int e, GameObject go, AuiResolvedStyle s, AuiRect local)
        {
            ApplyBackground(c, n, e, go.transform, true);
            AuiBox p = s.Padding;
            string ph = n.Get("placeholder-key");
            TextMeshProUGUI t = MakeLabel(c, go.transform, "Label", s, Preview(c, ph, n.Get("placeholder") ?? ""), TextAlignmentOptions.Left, false, true);
            Stretch((RectTransform)t.transform, p.Left, 0f, p.Right, 0f);
            c.Text[e] = t;
            c.Key[e] = KeyIndex(c, ph);
        }

        private static void BuildSelect(Ctx c, AuiNode n, int e, GameObject go, AuiResolvedStyle s, AuiRect local, int row)
        {
            ApplyBackground(c, n, e, go.transform, true);
            AuiBox p = s.Padding;
            Image chevron;
            if(AuiSdfStyle.ProceduralSymbols(s))
            {
                var rt=Child(go.transform,"Chevron");
                rt.sizeDelta=new Vector2(IconSize,IconSize);
                chevron=rt.gameObject.AddComponent<Image>();
                c.Sdf.PaintSymbol(chevron,"chevron-down",s.Color("icon-color",out var tint)?ToColor(tint):Color.white);
            }
            else chevron=MakeIcon(c, go.transform, "Chevron", "chevron-down", s, IconSize);
            ((RectTransform)chevron.transform).anchorMin = ((RectTransform)chevron.transform).anchorMax = new Vector2(1f, 0.5f);
            ((RectTransform)chevron.transform).pivot = new Vector2(1f, 0.5f);
            ((RectTransform)chevron.transform).anchoredPosition = new Vector2(-p.Right, 0f);
            c.Icon[e] = chevron;
            var options = n.Children.FindAll(child => child.Tag == "option");
            string firstLabel = options.Count > 0 ? Preview(c, options[0].Get("key"), options[0].Text ?? "") : "";
            TextMeshProUGUI t = MakeLabel(c, go.transform, "Label", s, firstLabel, TextAlignmentOptions.Left, false, true);
            Stretch((RectTransform)t.transform, p.Left, 0f, p.Right + IconSize + s.Gap, 0f);
            c.Text[e] = t;
            if (c.Signal[e] >= 0) AddSignal(c, n, e, go, s, true);
            if (NeedsGroup(s)) { c.Groups[e] = go.AddComponent<CanvasGroup>(); c.Groups[e].alpha = s.Opacity; }

            // ---- popup: a sibling of everything, last under Content so it draws on top
            int pe = c.R.Map.PopupElem[n.Index];
            int se = c.R.Map.ScrimElem[n.Index];
            AuiLayoutNode hl = c.R.Layout[n.Index];

            // The RESTING height is the author's own options. Rows reserved by `max` are baked
            // inactive and the popup grows to them when SetSelectOptionCount says so; sizing it
            // for max here would leave a four-option filter standing in a twenty-row well.
            int authored = n.ReservedFrom >= 0 ? n.ReservedFrom : options.Count;
            // ONE ROW HEIGHT FOR EVERY ROW, the tallest the solver measured. The rows do NOT all
            // measure the same: a reserved row carries no key, so it measures at the option's
            // min-height, shorter than an authored row whose label sets the height. The runtime
            // resizes the well to count * selectOptionH, so a row baked shorter than that leaves
            // the well running past the last row (a twenty-row popup drew 270 mm of empty
            // background under its options), and a runtime label written into a min-height row
            // would sit in a shorter chip than the row above it.
            float rowH = 0f;
            foreach (AuiNode o in options)
            {
                float h = c.R.Layout[o.Index].Local.H;
                if (h > rowH) rowH = h;
            }
            float optH = authored * rowH;
            var popup = new GameObject(Name(n) + " popup", typeof(RectTransform));
            popup.transform.SetParent(c.Content, false);
            var prt = (RectTransform)popup.transform;
            // INSIDE THE VIEW, ALWAYS. The laser only reaches what the root BoxCollider covers, so a
            // popup hanging below the panel is visible and unclickable. Open upward when there is no
            // room below, and clamp horizontally.
            float popupH = optH + 8f;
            float viewW = c.R.Info.Width, viewH = c.R.Info.Height;
            float py = hl.Absolute.Y + hl.Absolute.H + 4f;
            // Which EDGE stays put when the row count changes: the top when the popup hangs below
            // the header, the bottom when it had to open upward. The runtime re-derives y from it.
            bool openUp = false;
            if (py + popupH > viewH - 4f) { py = hl.Absolute.Y - 4f - popupH; openUp = true; }
            if (py < 4f) py = 4f;
            c.SelectRowH[n.Index] = rowH;
            c.SelectUp[n.Index] = openUp;
            c.SelectEdge[n.Index] = openUp ? py + popupH : py;
            float px = Mathf.Clamp(hl.Absolute.X, 4f, Mathf.Max(4f, viewW - hl.Absolute.W - 4f));
            var popupRect = new AuiRect(px, py, hl.Absolute.W, popupH);
            Place(prt, popupRect, false, viewW, viewH);
            // Toward the viewer, and on its own sorting layer: whatever is built after it (nested
            // views, later rows) must never draw over an open dropdown.
            prt.anchoredPosition3D = new Vector3(prt.anchoredPosition.x, prt.anchoredPosition.y, -1f);
            Register(c, pe, popup, prt, prt.anchoredPosition);
            c.Kind[pe] = AuiIndexMap.KIND_NONE;
            var pg = popup.AddComponent<CanvasGroup>();
            c.Groups[pe] = pg;
            var pimg = popup.AddComponent<Image>();
            AuiBackground bg = s.Background;
            // Same corners as the header: the theme shapes a select with sprite(Rounded8), not radius,
            // so a popup shaped by radius alone came out square.
            pimg.sprite = bg.Sprite != null ? NamedSprite(c, bg.Sprite) : RoundedSprite(c, s.Radius, false);
            pimg.type = Image.Type.Sliced;
            pimg.pixelsPerUnitMultiplier = 1f;
            pimg.color = bg.IsNone ? new Color(0.1f, 0.1f, 0.1f, 1f) : ToColor(bg.Color);
            var popupStyle=AuiSdfStyle.Part(s,"popup");
            if(popupStyle==null&&AuiSdfStyle.Uses(s))popupStyle=s;
            if(popupStyle!=null)
            {
                c.Sdf.Paint(pimg,popupStyle);
                c.Procedural[pe]=true;
            }
            pimg.raycastTarget = true;
            c.Bg[pe] = pimg;
            c.Popups.Add(popup);

            // scrim: a click anywhere outside closes the popup. Child of the popup so it shows/hides with it.
            var scrim = new GameObject("Scrim", typeof(RectTransform));
            scrim.transform.SetParent(popup.transform, false);
            scrim.transform.SetAsFirstSibling();
            var srt = (RectTransform)scrim.transform;
            srt.anchorMin = srt.anchorMax = new Vector2(0.5f, 0.5f);
            srt.pivot = new Vector2(0.5f, 0.5f);
            srt.sizeDelta = new Vector2(c.R.Info.Width * 3f, c.R.Info.Height * 3f);
            srt.anchoredPosition = Vector2.zero;
            var simg = scrim.AddComponent<Image>();
            simg.color = new Color(0, 0, 0, 0);
            simg.raycastTarget = true;
            Register(c, se, scrim, srt, Vector2.zero);
            c.Kind[se] = AuiIndexMap.KIND_SCRIM;
            if (!c.Preview)
            {
                var sbtn = scrim.AddComponent<Button>();
                sbtn.transition = Selectable.Transition.None;
                var snav = sbtn.navigation; snav.mode = Navigation.Mode.None; sbtn.navigation = snav;
                c.Buttons[se] = sbtn;
                AuiSignal ssig = MakeSignal(c, scrim, c.Signal[se]);
                Wire(sbtn.onClick, ssig, "_Click");
            }

            // All rows, including reserved ones, share the select's immutable recipes.
            var optionStyle=AuiSdfStyle.Part(s,"option");
            var selectionStyle=AuiSdfStyle.Part(s,"selection");
            bool partPointer=optionStyle!=null&&(optionStyle.HasState("hover")||optionStyle.HasState("pressed"))||
                selectionStyle!=null&&(selectionStyle.HasState("hover")||selectionStyle.HasState("pressed"));
            float y = 4f;
            int built = 0;
            foreach (AuiNode o in options)
            {
                int oe = c.R.Map.Elem(o, row);
                AuiResolvedStyle os = c.R.Styles[o.Index];
                var ogo = new GameObject(AuiAnalyzer.OptionObjectName(n,o,built), typeof(RectTransform));
                ogo.transform.SetParent(popup.transform, false);
                var ort = (RectTransform)ogo.transform;
                // rowH, not this row's own measured height (see above).
                Place(ort, new AuiRect(4f, y, popupRect.W - 8f, rowH), false, popupRect.W, popupRect.H);
                Register(c, oe, ogo, ort, ort.anchoredPosition);
                if(optionStyle==null)ApplyBackground(c,o,oe,ogo.transform,true);
                else
                {
                    var image=ogo.AddComponent<Image>();
                    c.Sdf.Paint(image,optionStyle);
                    image.raycastTarget=true;
                    c.Bg[oe]=image;c.Procedural[oe]=true;
                }
                BuildClickableContent(c, o, oe, ogo, os, new AuiRect(0, 0, popupRect.W - 8f, rowH));
                // Reserved rows must have a label even when their authored text is absent.
                if(c.Text[oe]==null)
                {
                    var label=MakeLabel(c,ogo.transform,"Label",os,"",TextAlignmentOptions.Left,false,true);
                    Stretch((RectTransform)label.transform,os.Padding.Left,0f,os.Padding.Right,0f);
                    c.Text[oe]=label;
                }
                if(selectionStyle!=null||AuiSdfStyle.ProceduralSymbols(s))
                {
                    var mark=Child(ogo.transform,"Selection Mark");
                    mark.anchorMin=mark.anchorMax=new Vector2(1f,.5f);
                    mark.pivot=new Vector2(1f,.5f);
                    mark.sizeDelta=new Vector2(14f,14f);
                    mark.anchoredPosition=new Vector2(-os.Padding.Right,0f);
                    var image=mark.gameObject.AddComponent<Image>();
                    if(selectionStyle!=null)c.Sdf.Paint(image,selectionStyle);
                    else c.Sdf.PaintSymbol(image,"check",os.Color("color",out var selectionTint)?ToColor(selectionTint):Color.white);
                    image.raycastTarget=false;
                    image.enabled=built==0&&authored>0;
                    c.SelectionMark[oe]=image;
                    var labelRect=(RectTransform)c.Text[oe].transform;
                    var offset=labelRect.offsetMax;
                    offset.x-=20f;labelRect.offsetMax=offset;
                }
                if (c.Signal[oe] >= 0) AddSignal(c, o, oe, ogo, os, true, partPointer);
                // A reserved row is placed like the rest (its y never moves) but starts
                // inactive, so a select shows only the options it actually has until the view
                // calls SetSelectOptionCount.
                if (built++ >= authored) ogo.SetActive(false);
                y += rowH;
            }
            if (!(c.Preview && c.Opt.OpenSelects.Contains(AuiPreviewOptions.NodeKey(c.R.ViewName,n)))) popup.SetActive(false);
            DeclarativeUGUI.Editor.HorizonLayout.ConfigureOverlayCanvas(popup,true);
            // The tooltip is attached to the header, never an option or popup child.
            foreach (AuiNode child in n.Children)
                if (NativeTooltip.IsTooltip(child)) BuildNode(c, child, go.transform, row, n);
        }

        private static void BuildRepeat(Ctx c, AuiNode n, Transform parent)
        {
            AuiRepeatInfo r = null;
            foreach (AuiRepeatInfo ri in c.R.Info.Repeats) if (ri.Node == n) r = ri;
            int e = c.R.Map.Elem(n, 0);
            AuiLayoutNode ln = c.R.Layout[n.Index];
            var go = new GameObject(Name(n), typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var rt = (RectTransform)go.transform;
            AuiLayoutNode pl = c.R.Layout[n.Parent.Index];
            Place(rt, ln.Local, false, pl.Local.W, pl.Local.H);
            Register(c, e, go, rt, rt.anchoredPosition);
            if (r == null || r.Template == null) return;
            if (r.IsTemplate)
            {
                // Parked instances: an inactive holder at zero size, each row inactive until CreateElement moves it out.
                go.SetActive(false);
                for (int row = 0; row < r.Max; row++)
                {
                    BuildNode(c, r.Template, go.transform, row, n);
                    int re = c.R.Map.Elem(r.Template, row);
                    if (re >= 0 && c.Objects[re] != null) c.Objects[re].SetActive(false);
                }
                return;
            }
            ApplyBackground(c, n, e, go.transform, false);
            for (int row = 0; row < r.Max; row++) BuildNode(c, r.Template, go.transform, row, n);
            if (r.Empty != null) BuildNode(c, r.Empty, go.transform, 0, n);
        }

        private static void BuildNested(Ctx c, AuiNode n, Transform parent, int row)
        {
            AuiNestedView nv = null;
            foreach (AuiNestedView x in c.R.Info.NestedViews) if (x.Node == n) nv = x;
            string cp;
            if (nv == null || !c.Ws.Views.TryGetValue(n.Tag, out cp)) return;
            if (c.Preview) { BuildNestedPreview(c, n, cp, parent, row); return; }
            string prefabPath = AuiEditorEnv.AssetPath(cp);
            var prefab = prefabPath != null ? AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath) : null;
            if (prefab == null || !(prefab.transform is RectTransform)) throw new System.InvalidOperationException("Nested view "+n.Tag+" requires imported Component output at "+prefabPath);
            var importedChild=prefab.GetComponent<AuiView>();
            bool nativeChild=importedChild!=null&&!importedChild.layoutEnabled;
            if(c.R.Doc.Root.Get("backend")=="native")
            {
                if(nv.ChildInfo!=null&&nv.NativeLayout!=nativeChild)
                    throw new System.InvalidOperationException("Nested view "+n.Tag+" has a stale layout backend. Prepare "+prefabPath+" before importing its host.");
                var rep=c.R.Info.RepeatContaining(n);
                if(!nativeChild||(rep!=null&&rep.IsTemplate))
                {
                    var style=c.R.Styles[n.Index];var size=((RectTransform)prefab.transform).rect.size;
                    float expectedW=style.Width.IsSet?style.Width.Value:c.R.Layout[n.Index].IntrinsicW;
                    float expectedH=style.Height.IsSet?style.Height.Value:c.R.Layout[n.Index].IntrinsicH;
                    if(Mathf.Abs(size.x-expectedW)>.01f||Mathf.Abs(size.y-expectedH)>.01f)
                        throw new System.InvalidOperationException("Fixed nested view "+n.Tag+" must use its declared component dimensions ("+size.x+" x "+size.y+").");
                }
            }
            var inst = Object.Instantiate(prefab, parent, false);
            if(nativeChild)c.NativeNested.Add(inst);
            inst.name = Name(n);
            var rt = (RectTransform)inst.transform;
            AuiLayoutNode ln = c.R.Layout[n.Index];
            AuiLayoutNode pl = c.R.Layout[n.Parent.Index];
            Place(rt, ln.Local, false, pl.Local.W, pl.Local.H);
            // A nested view is not its own canvas: drop the pieces that only make sense on a root.
            foreach (var comp in new Component[] { inst.GetComponent<VRCUiShape>(), inst.GetComponent<BoxCollider>(), inst.GetComponent<GraphicRaycaster>(), inst.GetComponent<Canvas>() })
                if (comp != null) Object.DestroyImmediate(comp);
            // Its attach goes with them (AUI123 told the author). Left in place it would drag a piece of
            // this view's layout off to the player's wrist.
            var childAttach = inst.GetComponent<AuiAttach>();
            if (childAttach != null) UdonSharpEditorUtility.DestroyImmediate(childAttach);
            var child = inst.GetComponent<AuiView>();
            if (child == null) throw new System.InvalidOperationException("Imported nested runtime view has no AuiView: " + prefabPath);
            if (child != null)
            {
                child.attach = null;
                child.parentView = c.View;
                EditorUtility.SetDirty(child);
                // A slot's parked copies have no single generated field; only a plain nested view does.
                AuiRepeatInfo rep = c.R.Info.RepeatContaining(n);
                if (rep == null || !rep.IsTemplate) c.NestedInstances[nv] = child;
            }
            ConfigureNestedMeasurement(c,n,inst,child.contentRect,
                nativeChild,child.showKind==AuiView.TRANS_NONE||child.showKind==AuiView.TRANS_FADE);
            RehomeCircleMasks(c, inst, n, row);
            // Element index reserved by the map for the component node
            int e = c.R.Map.Elem(n, row);
            if (e >= 0)
            {
                Register(c, e, inst, rt, rt.anchoredPosition);
                c.ChildView[e] = child;
            }
        }

        /// <summary>A nested view in the preview: compiled from its source (cached) and built inline, so its edits are live too.</summary>
        private static void BuildNestedPreview(Ctx c, AuiNode n, string childPath, Transform parent, int row)
        {
            var go = new GameObject(Name(n), typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var rt = (RectTransform)go.transform;
            rt.localScale = Vector3.one;
            int e = c.R.Map.Elem(n, row);
            if(c.Depth>=8)throw new System.InvalidOperationException("Nested preview exceeds eight levels: "+childPath);
            bool nativeChild=false,alphaOnly=false;
            {
                string path=Path.GetFullPath(childPath);
                if(!c.Opt.NestedResults.TryGetValue(path,out AuiCompileResult cr))
                    cr=AuiEditorEnv.Compile(path,c.Settings,c.Ws,null);
                if(cr.HasErrors||cr.Doc?.Root==null||cr.Map==null||cr.Layout==null)
                    throw new System.InvalidOperationException("Nested preview cannot build "+path);
                nativeChild=cr.Doc.Root.Get("backend")=="native";
                if(nativeChild)c.NativeNested.Add(go);
                string show=cr.Doc.Root.Get("show")??cr.Styles[cr.Doc.Root.Index].Show;
                alphaOnly=show=="none"||show=="fade";
                BuildPreviewTree(cr, c.Settings, c.Ws, c.Opt, go, true, c.Depth + 1);
            }
            AuiLayoutNode ln = c.R.Layout[n.Index];
            AuiLayoutNode pl = c.R.Layout[n.Parent.Index];
            Place(rt, ln.Local, false, pl.Local.W, pl.Local.H);
            ConfigureNestedMeasurement(c,n,go,go.transform.Find("Content") as RectTransform,nativeChild,alphaOnly);
            if (e >= 0) Register(c, e, go, rt, rt.anchoredPosition);
        }

        private static void ConfigureNestedMeasurement(Ctx c,AuiNode n,GameObject root,RectTransform content,bool nativeChild,bool alphaOnly)
        {
            if(c.R.Doc.Root.Get("backend")!="native"||!NativeAuthoring.MeasuresNestedContent(c.R.Styles[n.Index]))return;
            if(!nativeChild||content==null||c.R.Info.RepeatContaining(n)!=null)
                throw new System.InvalidOperationException("Intrinsic component "+n.Tag+" requires an ordinary native child, outside repeats and pools.");
            if(!alphaOnly)
                throw new System.InvalidOperationException("Intrinsic component "+n.Tag+" requires show: none or fade on its child view; root transform transitions compete with layout.");
            if(root.transform.childCount!=1||content.parent!=root.transform)
                throw new System.InvalidOperationException("Intrinsic component "+n.Tag+" needs a single native Content root.");
            DeclarativeUGUI.Editor.HorizonLayout.NestedContentMeasurement(
                Ensure<VerticalLayoutGroup>(root),content,Ensure<LayoutElement>(content.gameObject));
        }

        // ================================================================ signals

        private static AuiSignal MakeSignal(Ctx c, GameObject go, int id)
        {
            var sig = (AuiSignal)UdonSharpUndo.AddComponent(go, typeof(AuiSignal));
            sig.view = c.View;
            sig.id = id;
            c.Signals[id] = sig;
            return sig;
        }

        private static void Wire(UnityEngine.Events.UnityEventBase ev, AuiSignal sig, string method)
        {
            var ub = UdonSharpEditorUtility.GetBackingUdonBehaviour(sig);
            UnityEventTools.AddStringPersistentListener(ev, ub.SendCustomEvent, method);
        }

        private static void AddSignal(Ctx c, AuiNode n, int e, GameObject go, AuiResolvedStyle s, bool clickable, bool partPointer=false)
        {
            if (c.Preview) return;   // nothing to wire: no view, no Udon
            int id = c.Signal[e];
            if (id < 0 || c.Signals[id] != null) return;
            AuiSignal sig = MakeSignal(c, go, id);
            if (c.Bg[e] == null && n.Tag != "slider")
            {
                // Pointer events need a raycast target under the cursor.
                var img = go.AddComponent<Image>();
                img.color = new Color(0, 0, 0, 0);
                img.raycastTarget = true;
                c.Bg[e] = img;
            }
            else if (c.Bg[e] != null) c.Bg[e].raycastTarget = true;

            if (n.Tag == "slider")
            {
                Wire(c.Sliders[e].onValueChanged, sig, "_ValueChanged");
            }
            else if (clickable)
            {
                var btn = go.AddComponent<Button>();
                btn.transition = Selectable.Transition.None;
                var nav = btn.navigation; nav.mode = Navigation.Mode.None; btn.navigation = nav;
                btn.targetGraphic = c.Bg[e];
                Wire(btn.onClick, sig, "_Click");
                c.Buttons[e] = btn;
            }

            bool pointer = partPointer || n.Children.Exists(NativeTooltip.IsTooltip) || s.HasState("hover") || s.HasState("pressed") ||
                           n.HasAttribute("onhover") || n.HasAttribute("onleave") || n.HasAttribute("onpress") || n.HasAttribute("onrelease");
            if (!pointer) return;
            var trigger = go.AddComponent<EventTrigger>();
            AddEntry(trigger, EventTriggerType.PointerEnter, sig, "_Enter");
            AddEntry(trigger, EventTriggerType.PointerExit, sig, "_Exit");
            AddEntry(trigger, EventTriggerType.PointerDown, sig, "_Down");
            AddEntry(trigger, EventTriggerType.PointerUp, sig, "_Up");
        }

        private static void AddEntry(EventTrigger trigger, EventTriggerType type, AuiSignal sig, string method)
        {
            var entry = new EventTrigger.Entry { eventID = type, callback = new EventTrigger.TriggerEvent() };
            Wire(entry.callback, sig, method);
            trigger.triggers.Add(entry);
        }

        // ================================================================ tables

        private static void FillTables(Ctx c)
        {
            AuiView v = c.View;
            AuiCompileResult r = c.R;
            v.elemObjects = c.Objects; v.elemRects = c.Rects; v.elemGroups = c.Groups; v.elemBg = c.Bg; v.elemBorder = c.Border; v.elemProcedural=c.Procedural;v.elemSliderParts=c.SliderParts;v.elemToggleBox=c.ToggleBox;v.elemSelectionMark=c.SelectionMark;
            v.elemIcon = c.Icon; v.elemText = c.Text; v.elemButtons = c.Buttons; v.elemSliders = c.Sliders; v.elemRaw = c.Raw; v.elemRawMat = c.RawMat; v.elemColorPickers = c.ColorPickers; v.elemBasePos = c.BasePos;
            v.elemSignal = c.Signal; v.elemKey = c.Key; v.elemKind = c.Kind;
            v.sigElem = c.SigElem; v.signals = c.Signals;
            v.auiBakeHash = BakeStamp(r);

            // Optional parallel tables reuse the trigger's existing signal.
            // Views without tooltips allocate none of these arrays.
            if(r.Doc.Nodes.Exists(NativeTooltip.IsTooltip))
            {
                v.tooltipElem=new int[c.Signals.Length];
                v.tooltipDelay=new float[c.Signals.Length];
                v.tooltipViewport=new bool[c.Signals.Length];
                v.elemTooltipRoot=new bool[c.N];
                for(int id=0;id<v.tooltipElem.Length;id++)v.tooltipElem[id]=-1;
                for(int e=0;e<c.N;e++)
                {
                    var node=r.Map.NodeOf[e];
                    if(node==null||!NativeTooltip.IsTooltip(node))continue;
                    int owner=r.Map.Elem(node.Parent,Mathf.Max(0,r.Map.RowOf[e]));
                    if(owner<0)continue;
                    int id=c.Signal[owner];
                    if(id<0)continue;
                    v.tooltipElem[id]=e;
                    v.tooltipDelay[id]=NativeTooltip.Delay(node);
                    v.tooltipViewport[id]=NativeTooltip.Viewport(node);
                    v.elemTooltipRoot[e]=true;
                }
            }

            // ---- <input maxlength> (-1 = no limit) and <input type> (0 text, 1 url), indexed like every elem* table.
            int[] inputMax = null, inputType = null;
            string[] inputPlaceholder = null;
            for (int e = 0; e < c.N; e++)
            {
                AuiNode node = e < r.Map.NodeOf.Length ? r.Map.NodeOf[e] : null;
                if (node == null || node.Tag != "input") continue;
                int ml;
                if (int.TryParse(node.Get("maxlength") ?? "", out ml) && ml > 0)
                {
                    if (inputMax == null)
                    {
                        inputMax = new int[c.N];
                        for (int i = 0; i < c.N; i++) inputMax[i] = -1;
                    }
                    inputMax[e] = ml;
                }
                string hint = Preview(c, node.Get("placeholder-key"), node.Get("placeholder") ?? "");
                if (!string.IsNullOrEmpty(hint))
                {
                    if (inputPlaceholder == null) inputPlaceholder = new string[c.N];
                    inputPlaceholder[e] = hint;
                }
                if (AuiAnalyzer.IsUrlInput(node))
                {
                    if (inputType == null) inputType = new int[c.N];
                    inputType[e] = AuiView.INPUT_URL;
                }
            }
            v.elemInputMax = inputMax ?? System.Array.Empty<int>();
            v.elemInputType = inputType ?? System.Array.Empty<int>();
            v.elemInputPlaceholder = inputPlaceholder ?? System.Array.Empty<string>();

            // ---- view transition
            AuiResolvedStyle rs = r.Styles[r.Doc.Root.Index];
            string show = r.Doc.Root.Get("show") ?? rs.Show;
            v.showKind = show == "none" ? AuiView.TRANS_NONE : show == "fade" ? AuiView.TRANS_FADE : show == "fade-slide" ? AuiView.TRANS_FADE_SLIDE : AuiView.TRANS_FADE_SCALE;
            v.startHidden = Flag(r.Doc.Root, "start-hidden");

            // ---- <view attach>: only what the markup says. Offsets, angles and speeds are the author's
            // to tune on the component and are left exactly as found.
            v.attach = c.Attach;
            if (c.Attach != null)
            {
                GameObject rootGo = v.gameObject;
                c.Attach.view = v;
                c.Attach.rootCanvas = rootGo.GetComponent<Canvas>();
                c.Attach.rootCollider = rootGo.GetComponent<BoxCollider>();
                c.Attach.interactive = r.Map.SignalCount > 0;
                c.Attach.mode = r.Info.Attach;
                c.Attach.corner = r.Info.AttachCorner;
                c.Attach.distance = r.Info.AttachDistance;
            }

            // ---- cascade tables (rules, declarations, class ids); the runtime re-resolves from these
            AuiRuleTable rt = r.Rules;
            v.classNames = rt.ClassNames; v.tagNames = rt.TagNames;
            v.ruleTag = rt.RuleTag; v.ruleClass = rt.RuleClass; v.ruleNode = rt.RuleNode; v.ruleState = rt.RuleState; v.ruleDeclStart = rt.RuleDeclStart; v.ruleDeclCount = rt.RuleDeclCount;
            v.declProp = rt.DeclProp; v.declRef = rt.DeclRef;
            var dv = new Vector4[rt.DeclProp.Length];
            for (int i = 0; i < dv.Length; i++) dv[i] = new Vector4(rt.DeclValue[4 * i], rt.DeclValue[4 * i + 1], rt.DeclValue[4 * i + 2], rt.DeclValue[4 * i + 3]);
            v.declValue = dv;
            var sprites = new Sprite[rt.RefNames.Length];
            var materials = new Material[rt.RefNames.Length];
            for (int i = 0; i < rt.RefNames.Length; i++)
            {
                int kind = rt.RefKind != null && i < rt.RefKind.Length ? rt.RefKind[i] : AuiRuleTable.REF_SPRITE;
                if (kind == AuiRuleTable.REF_SPRITE) sprites[i] = NamedSprite(c, rt.RefNames[i]);
                else if (kind == AuiRuleTable.REF_MATERIAL) materials[i] = NamedMaterial(c, rt.RefNames[i]);
                else materials[i] = ShaderMaterial(c, rt.RefNames[i]);
            }
            v.declSprite = sprites; v.declMaterial = materials;
            v.bucketStart = rt.BucketStart; v.bucketCount = rt.BucketCount; v.bucketRules = rt.BucketRules;
            v.tsStart = rt.TsStart; v.tsCount = rt.TsCount; v.tsProp = rt.TsProp; v.tsEase = rt.TsEase; v.tsDur = rt.TsDur;
            v.inheritedProps = rt.InheritedProps;
            v.elemTag = rt.ElemTag; v.elemNode = rt.ElemNode; v.elemSubtreeEnd = rt.ElemSubtreeEnd; v.elemClass0 = rt.ElemClass0; v.elemClass1 = rt.ElemClass1;
            v.classSlots = rt.ClassSlots;
            v.starNames = rt.StarNames; v.ruleStar = rt.RuleStar;
            // Missing static masks already mean zero at runtime, including
            // views that declare utilities solely for dynamic use.
            v.elemStar = System.Array.Exists(rt.ElemStar, word => word != 0) ? rt.ElemStar : System.Array.Empty<int>();
            v.refNames = rt.RefNames;
            // :root variables and the declarations built from them (SetStyleVariable re-encodes those in-world).
            v.varNames = rt.VarNames; v.varValues = rt.VarValues;
            var templates = new string[rt.DeclTemplate.Length];
            for (int i = 0; i < templates.Length; i++) templates[i] = rt.DeclTemplate[i] ?? "";   // Unity serialises a null string as "", so the runtime tests for empty
            v.declTemplate = templates;

            // ---- lookups for GetElement / SetIcon
            var idN = new List<string>(); var idE = new List<int>();
            foreach (AuiNode n in r.Doc.Nodes)
                if (n.Id != null && r.Map.Base[n.Index] >= 0) { idN.Add(n.Id); idE.Add(r.Map.Base[n.Index]); }
            v.idNames = idN.ToArray(); v.idElem = idE.ToArray();
            var icons = new List<string>();
            foreach (AuiNode n in r.Doc.Nodes)
            {
                string ic = n.Tag == "icon" ? (AuiSdfStyle.IsSymbolIcon(n)?null:n.Get("name")) : n.Get("icon");
                if (ic != null && !icons.Contains(ic)) icons.Add(ic);
            }
            string preload = r.Doc.Root.Get("icons");
            if (preload != null)
                foreach (string ic in preload.Split(new[] { ' ', ',' }, System.StringSplitOptions.RemoveEmptyEntries))
                    if (!icons.Contains(ic)) icons.Add(ic);
            var iconSprites = new Sprite[icons.Count];
            for (int i = 0; i < icons.Count; i++) iconSprites[i] = IconSprite(c, icons[i]);
            v.iconNames = icons.ToArray(); v.iconSprites = iconSprites;

            // ---- pages
            var gStart = new List<int>(); var gCount = new List<int>(); var gMode = new List<int>(); var gDefault = new List<int>();
            var pElem = new List<int>(); var pTab = new List<int>(); var pKind = new List<int>();
            foreach (AuiPageGroup g in r.Info.PageGroups)
            {
                gStart.Add(pElem.Count); gCount.Add(g.Pages.Count); gMode.Add(g.Mode == "sequential" ? AuiView.PAGE_SEQUENTIAL : AuiView.PAGE_CROSSFADE); gDefault.Add(g.DefaultIndex);
                foreach (AuiNode page in g.Pages)
                {
                    pElem.Add(r.Map.Elem(page, 0));
                    int tabSig = -1;
                    foreach (AuiNode tab in g.TabNodes) if (tab.Get("page") == page.Id) tabSig = r.Map.Signal(tab, 0);
                    pTab.Add(tabSig);
                    string pt = r.Styles[page.Index].PageTransition;
                    pKind.Add(pt == "none" ? AuiView.TRANS_NONE : pt == "slide-left" ? AuiView.TRANS_SLIDE_LEFT : pt == "slide-right" ? AuiView.TRANS_SLIDE_RIGHT : pt == "slide-up" ? AuiView.TRANS_SLIDE_UP : pt == "slide-down" ? AuiView.TRANS_SLIDE_DOWN : pt == "scale" ? AuiView.TRANS_SCALE : AuiView.TRANS_FADE);
                }
            }
            v.pageGroupStart = gStart.ToArray(); v.pageGroupCount = gCount.ToArray(); v.pageGroupMode = gMode.ToArray(); v.pageGroupDefault = gDefault.ToArray();
            v.pageElem = pElem.ToArray(); v.pageTabSig = pTab.ToArray(); v.pageKind = pKind.ToArray();

            // ---- repeats
            var rFirst = new List<int>(); var rStride = new List<int>(); var rMax = new List<int>(); var rEmpty = new List<GameObject>();
            var rTpl = new List<bool>(); var rElem = new List<int>();
            var pTag = new List<string>(); var pTpl = new List<int>();
            var sId = new List<string>(); var sView = new List<string>(); var sTpl = new List<int>();
            foreach (AuiRepeatInfo rep in r.Info.Repeats)
            {
                int ri = rFirst.Count;
                rFirst.Add(rep.Template != null ? r.Map.Elem(rep.Template, 0) : 0);
                rStride.Add(rep.Template != null ? r.Map.Stride[rep.Template.Index] : 1);
                rMax.Add(rep.Max);
                rEmpty.Add(rep.Empty != null ? c.Objects[r.Map.Elem(rep.Empty, 0)] : null);
                rTpl.Add(rep.IsTemplate);
                rElem.Add(r.Map.Elem(rep.Node, 0));
                if (rep.PoolTag != null) { pTag.Add(rep.PoolTag); pTpl.Add(ri); }
                if (rep.SlotId != null) { sId.Add(rep.SlotId); sView.Add(rep.SlotView); sTpl.Add(ri); }
            }
            v.repeatFirst = rFirst.ToArray(); v.repeatStride = rStride.ToArray(); v.repeatMax = rMax.ToArray(); v.repeatEmpty = rEmpty.ToArray();
            v.repeatIsTemplate = rTpl.ToArray(); v.repeatElem = rElem.ToArray();
            v.poolTag = pTag.ToArray(); v.poolTemplate = pTpl.ToArray();
            v.slotId = sId.ToArray(); v.slotView = sView.ToArray(); v.slotTemplate = sTpl.ToArray();

            // ---- selects
            var sElem = new List<int>(); var sPopup = new List<int>(); var sFirst = new List<int>(); var sCount = new List<int>(); var sScrim = new List<int>();
            var sShown = new List<int>(); var sRowH = new List<float>(); var sUp = new List<bool>(); var sEdge = new List<float>();
            v.selectOptionIdentity=new string[c.Objects.Length];
            foreach (AuiSelectInfo sel in r.Info.Selects)
            {
                for(int i=0;i<sel.Options.Count;i++)
                    v.selectOptionIdentity[r.Map.Elem(sel.Options[i],0)]=AuiAnalyzer.OptionIdentity(sel.Node,sel.Options[i],i);
                sElem.Add(r.Map.Elem(sel.Node, 0));
                sPopup.Add(r.Map.PopupElem[sel.Node.Index]);
                sFirst.Add(sel.Options.Count > 0 ? r.Map.Elem(sel.Options[0], 0) : 0);
                // CAPACITY, not the resting count: every row `max` reserved is baked, and
                // SetSelectOptionLabel refuses any index past this. The resting count is
                // selectOptionShown below.
                sCount.Add(sel.Options.Count);
                sShown.Add(sel.Authored);
                sRowH.Add(c.SelectRowH[sel.Node.Index]);
                sUp.Add(c.SelectUp[sel.Node.Index]);
                sEdge.Add(c.SelectEdge[sel.Node.Index]);
                sScrim.Add(c.Signal[r.Map.ScrimElem[sel.Node.Index]]);
            }
            v.selectElem = sElem.ToArray(); v.selectPopupElem = sPopup.ToArray(); v.selectOptionFirst = sFirst.ToArray(); v.selectOptionCount = sCount.ToArray(); v.selectScrimSig = sScrim.ToArray();
            v.selectOptionShown = sShown.ToArray(); v.selectOptionH = sRowH.ToArray(); v.selectPopupUp = sUp.ToArray(); v.selectPopupEdge = sEdge.ToArray();

            // ---- modals
            var mElem = new List<int>(); var mScrim = new List<int>(); var mSig = new List<int>(); var mKind = new List<int>(); var mDis = new List<bool>(); var mOpen = new List<bool>();
            foreach (AuiModalInfo m in r.Info.Modals)
            {
                int se;
                if (!r.Map.ModalScrimElem.TryGetValue(m.Node.Index, out se)) continue;
                mElem.Add(r.Map.Elem(m.Node, 0));
                mScrim.Add(se);
                mSig.Add(c.Signal[se]);
                string mshow = m.Node.Get("show") ?? r.Styles[m.Node.Index].Show;
                mKind.Add(mshow == "none" ? AuiView.TRANS_NONE : mshow == "fade" ? AuiView.TRANS_FADE : mshow == "fade-slide" ? AuiView.TRANS_FADE_SLIDE : AuiView.TRANS_FADE_SCALE);
                mDis.Add(m.Dismissable);
                mOpen.Add(m.StartOpen);
            }
            v.modalElem = mElem.ToArray(); v.modalScrimElem = mScrim.ToArray(); v.modalScrimSig = mSig.ToArray(); v.modalKind = mKind.ToArray(); v.modalDismissable = mDis.ToArray(); v.modalStartOpen = mOpen.ToArray();

            // ---- layout tables for the runtime solver
            bool native = r.Doc.Root.Get("backend") == "native";
            AuiLayoutTables lt = AuiLayoutTables.Build(r, includeSolverGeometry: !native);
            v.layoutEnabled = !native;
            v.layLangCount = lt.LangCount; v.layRootW = lt.RootW; v.layRootH = lt.RootH;
            v.layParent = lt.Parent; v.layFirstChild = lt.FirstChild; v.layNextSibling = lt.NextSibling; v.layKind = lt.Kind; v.layFlags = lt.Flags;
            v.layJustify = lt.Justify; v.layAlign = lt.Align; v.layAnchor = lt.Anchor; v.layRepeat = lt.Repeat; v.laySizeKind = lt.SizeKind; v.layEdgeKind = lt.EdgeKind;
            v.layGrow = lt.Grow; v.layGap = lt.Gap; v.layPad = lt.Pad; v.layMargin = lt.Margin; v.laySizeVal = lt.SizeVal; v.layEdgeVal = lt.EdgeVal;
            v.layIntrinsicW = lt.IntrinsicW; v.layIntrinsicH = lt.IntrinsicH; v.layLangW = lt.LangW; v.layLangH = lt.LangH; v.layContentW = lt.ContentW; v.layContentH = lt.ContentH;
            v.elemChildView = c.ChildView;

            // ---- nested view fields on the generated class
            foreach (KeyValuePair<AuiNestedView, AuiView> kv in c.NestedInstances)
            {
                var f = v.GetType().GetField(kv.Key.FieldName);
                if (f != null && f.FieldType.IsInstanceOfType(kv.Value)) f.SetValue(v, kv.Value);
                else AuiLog.Warn("could not assign nested view field '" + kv.Key.FieldName + "'");
            }
        }

        /// <summary>A destroyed or script-less component in the tree makes the prefab save throw from inside Odin; name it first.</summary>
        private static void AuditComponents(GameObject root)
        {
            foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
            {
                foreach (Component comp in t.GetComponents<Component>())
                {
                    if (comp == null) AuiLog.Warn("null/missing component on '" + t.name + "' (path " + HierarchyPath(t) + ")");
                }
                foreach (UdonSharpBehaviour ub in t.GetComponents<UdonSharpBehaviour>())
                {
                    if (ub == null) continue;
                    if (UdonSharpEditorUtility.GetBackingUdonBehaviour(ub) == null)
                        AuiLog.Warn("UdonSharp behaviour without a backing UdonBehaviour on '" + HierarchyPath(t) + "': " + ub.GetType().Name);
                }
            }
        }

        private static string HierarchyPath(Transform t)
        {
            string p = t.name;
            for (Transform x = t.parent; x != null; x = x.parent) p = x.name + "/" + p;
            return p;
        }

        // ================================================================ finish

        private static void Finish(Ctx c, GameObject root)
        {
            AuiView v = c.View;
            AuiProgramAssets.ApplySyncMode(v);
            EditorUtility.SetDirty(v);
            UdonSharpEditorUtility.CopyProxyToUdon(v);
            if (c.Attach != null)
            {
                AuiProgramAssets.ApplySyncMode(c.Attach);
                EditorUtility.SetDirty(c.Attach);
                UdonSharpEditorUtility.CopyProxyToUdon(c.Attach);
            }
            foreach (AuiSignal sig in c.Signals)
            {
                if (sig == null) continue;
                AuiProgramAssets.ApplySyncMode(sig);
                EditorUtility.SetDirty(sig);
                UdonSharpEditorUtility.CopyProxyToUdon(sig);
            }
            foreach (AuiColorPicker picker in c.ColorPickers)
            {
                if (picker == null) continue;
                AuiProgramAssets.ApplySyncMode(picker);
                EditorUtility.SetDirty(picker);
                UdonSharpEditorUtility.CopyProxyToUdon(picker);
            }
            // Every nested instance has a parentView reference, including parked template
            // copies and repeated children that have no named generated child field.
            var copiedChildren = new HashSet<AuiView>();
            foreach (AuiView child in c.ChildView)
                if (child != null && copiedChildren.Add(child)) UdonSharpEditorUtility.CopyProxyToUdon(child);
            // Re-homed masks changed elemRawMat on nested views a slot parks too, which are not in
            // NestedInstances; without the copy the heap keeps the child prefab's shared materials.
            foreach (AuiView mv in c.MaskViews) if (mv != null && copiedChildren.Add(mv)) UdonSharpEditorUtility.CopyProxyToUdon(mv);
            foreach (Selectable sel in root.GetComponentsInChildren<Selectable>(true))
            {
                var nav = sel.navigation; nav.mode = Navigation.Mode.None; sel.navigation = nav;
            }
            // The heap is the only thing worth believing: a table that did not reach it means an inert view.
            var ub = UdonSharpEditorUtility.GetBackingUdonBehaviour(v);
            object probe;
            if (ub == null || !ub.publicVariables.TryGetVariableValue("elemObjects", out probe))
                throw new System.InvalidOperationException(AuiCodes.ExportMissing + " " + c.R.ViewName + ": element tables did not reach the Udon heap (CopyProxyToUdon failed?).");
            var program = ub != null ? ub.programSource as UdonSharpProgramAsset : null;
            HashSet<string> exports = AuiProgramAssets.ExportedSymbols(program);
            if (exports != null)
            {
                foreach (string must in new[] { "inputResult", "inputResultId", "elemObjects", "elemProcedural", "elemSliderParts", "elemToggleBox", "elemSelectionMark", "elemRaw", "elemRawMat", "auiBakeHash", "layParent", "layLangW", "elemChildView", "ruleTag", "classNames", "declValue", "idNames", "iconSprites", "modalElem", "selectOptionIdentity", "repeatIsTemplate", "poolTag", "nativeCreateHosts", "nativeCreateItems", "repeatVirtualScroll", "repeatVirtualBefore", "repeatVirtualAfter", "repeatVirtualPitch", "repeatVirtualGap", "ruleStar", "starNames", "varNames", "declTemplate", "elemColorPickers", "colorResult", "colorResultElem", "colorResultFinal" })
                    if (!exports.Contains(must)) throw new System.InvalidOperationException(AuiCodes.ExportMissing + " " + c.R.ViewName + ": '" + must + "' is not an exported symbol; a cross-behaviour write to it would be a silent no-op.");
            }
        }
    }
}
