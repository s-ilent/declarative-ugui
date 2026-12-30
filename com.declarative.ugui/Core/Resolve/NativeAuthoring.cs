// SPDX-License-Identifier: MPL-2.0
// Declarative uGUI: authoring profile on the upstream AUI compiler.
using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;

namespace Armagan.AUI.Core
{
    public static class NativeAuthoring
    {
        static readonly HashSet<string> Tags = new HashSet<string> { "view", "panel", "div", "text", "button", "image", "icon", "scroll", "prefab", "spacer", "toggle", "slider", "progress", "rawimage", "input", "select", "option", "pages", "page", "tabs", "tab", "modal" };
        static readonly HashSet<string> Common = new HashSet<string> { "id", "class", "style", "hidden", "keep", "font-asset", "material", "clip", "motion-action" };
        static readonly HashSet<string> NativeProps = new HashSet<string> { "width", "height", "min-width", "min-height", "max-width", "max-height", "padding", "margin", "gap", "flex-direction", "justify", "align", "grow", "shrink", "wrap", "display", "color", "background", "font", "font-size", "font-weight", "font-family", "font-style", "font-material", "letter-spacing", "line-spacing", "text-align", "position", "anchor", "top", "right", "bottom", "left", "opacity", "scale", "transition", "enter", "exit", "stagger", "enter-delay", "exit-delay", "motion-scale-factor", "motion-scale-origin", "motion-slide-x", "motion-slide-y", "radius", "border", "border-radius", "corner-curve", "border-width", "border2-color", "border2-width", "box-shadow", "bevel", "radial-overlay", "hsv-gradient", "background-feather", "shader-properties", "icon-color", "control-symbols" };
        static readonly HashSet<string> BakedProps = new HashSet<string>(NativeProps) { "position", "anchor", "top", "right", "bottom", "left", "margin" };
        public static bool Fixed(AuiLength l) => l.IsSet && !l.IsAuto && !l.IsPercent;
        // Absent component dimensions retain the declaration's preview size.
        // Explicit auto opts an ordinary native component into live measurement.
        public static bool ExplicitAuto(AuiLength l) => l.IsSet && l.IsAuto;
        public static bool MeasuresNestedContent(AuiResolvedStyle s)
            => ExplicitAuto(s.Width)||ExplicitAuto(s.Height);
        public static bool Flag(AuiNode n, string attr) => n.HasAttribute(attr) && n.Get(attr) != "false";
        public static bool Keep(AuiNode n, string group) => Array.IndexOf((n.Get("keep") ?? "").Split(new[] {' ', ','}, StringSplitOptions.RemoveEmptyEntries), group) >= 0;
        // The simple fill fast path also serves page roots; other overlays use native anchors.
        public static bool FillOverlay(AuiNode n, AuiResolvedStyle s, AuiResolvedStyle parent)
        {
            return n.Parent != null && (n.Parent.Tag == "panel" || n.Parent.Tag == "div" || n.Parent.Tag == "view") &&
                parent != null && !parent.Wrap && s.Anchor == "fill" && !s.IsAbsolute &&
                !s.Width.IsSet && !s.Height.IsSet && !s.MinWidth.IsSet && !s.MinHeight.IsSet && !s.MaxWidth.IsSet && !s.MaxHeight.IsSet &&
                !s.Top.IsSet && !s.Right.IsSet && !s.Bottom.IsSet && !s.Left.IsSet && !s.Has("grow") && !s.Has("shrink") && !s.Has("margin");
        }
        public static bool IsButton(AuiNode n) => n.Tag=="button" || n.Tag=="tab";
        public static bool HasLabel(AuiNode n) => n.Tag=="text" || IsButton(n) || n.Tag=="toggle" || n.Tag=="input" || n.Tag=="select";
        public static bool Container(AuiNode n) => n.Tag == "view" || n.Tag == "panel" || n.Tag == "div" || n.Tag == "scroll" || IsButton(n) || n.Tag == "toggle" || n.Tag=="tabs" || n.Tag=="pages" || n.Tag=="page" || n.Tag=="modal";
        public static void Validate(AuiCompileResult r)
        {
            var root = r.Doc.Root;
            foreach(var sheet in r.Sheets)
                foreach(var face in sheet.FontFaces)
                {
                    string family=face.Find("font-family")?.Value, src=face.Find("src")?.Value;
                    string style=face.Find("font-style")?.Value??"normal";
                    if(string.IsNullOrWhiteSpace(family)||string.IsNullOrWhiteSpace(src)||AuiNum.ParseWeight(face.Find("font-weight")?.Value??"400")==0||(style!="normal"&&style!="italic"))
                        r.Diagnostics.Items.Add(new AuiDiagnostic(AuiSeverity.Error,"DUI101","@font-face requires font-family, local src, supported font-weight and normal/italic font-style.",sheet.File,face.Line,face.Column,10));
                }
            var baked = root.Get("backend") == "baked";
            NativeTooltip.Resolve(r,baked);
            if (root.Get("backend", "native") != "native" && !baked) Error(r, root, "DUI001", "backend must be native or baked.");
            if (r.Doc.Props.Count != 0 || r.Doc.Events.Count != 0) Error(r, root, "DUI002", "Runtime props/events require a separate runtime adapter; use UnityEvents in the inspector.");
            if (r.Info.Width <= 0 || r.Info.Height <= 0) Error(r, root, "DUI003", "View width and height must be positive.");
            foreach (var n in r.Doc.Nodes)
            {
                if ((n.Tag!="option"||n.Id!=null) && (string.IsNullOrEmpty(n.Id) || !Regex.IsMatch(n.Id, "^[A-Za-z_][A-Za-z0-9_-]*$"))) Error(r, n, "DUI004", "Every emitted element needs a stable explicit id (letters, digits, underscores or hyphens).");
                if (!Tags.Contains(n.Tag) || (baked && (n.Tag == "scroll" || n.Tag == "prefab" || n.Tag == "slider" || n.Tag=="progress" || n.Tag == "toggle" || n.Tag=="input" || n.Tag=="select" || n.Tag=="option"))) Error(r, n, "DUI005", "Element <" + n.Tag + "> is not supported by this backend.");
                if(n.Tag=="icon"&&!AuiSdfStyle.IsSymbolIcon(n))
                    Error(r,n,"DUI005","Native authoring supports icon mode=procedural or procedural-uv; use image for sprite assets.");
                if(n.Tag=="icon"&&n.HasAttribute("material"))
                    Error(r,n,"DUI009","Procedural icons own their generated material.");
                // Options are dropdown data, not generated GameObjects.
                if(n.Tag=="option")
                {
                    if(n.Parent==null||n.Parent.Tag!="select"||string.IsNullOrWhiteSpace(n.Text)) Error(r,n,"DUI027","Native option needs a literal label and a select parent.");
                    foreach(var a in n.Attributes) if(a.Name!="id"&&a.Name!="value") Error(r,n,"DUI027","Style native options through their parent select.");
                    var os=r.Styles[n.Index];
                    if(os!=null&&(os.HasStateRules||NativeLifecycle.Uses(n,os))) Error(r,n,"DUI027","Option has no independent presentation target.");
                    continue;
                }
                if (n.Tag == "view" && n != root) Error(r, n, "DUI005", "Nested views must be referenced as prefabs.");
                if (IsButton(n) && n.Children.Count != 0 && !string.IsNullOrEmpty(n.Text)) Error(r, n, "DUI005", "Use either a literal button caption or explicit child elements, not both.");
                if (IsButton(n) || n.Tag == "toggle" || n.Tag == "slider" || n.Tag=="input" || n.Tag=="select") for(var ancestor=n.Parent;ancestor!=null;ancestor=ancestor.Parent)
                    if(IsButton(ancestor)) Error(r,n,"DUI005","Nested clickable buttons are not supported.");
                if(n.HasAttribute("clip")&&(!Container(n)||n.Tag=="scroll"||n.Get("clip")!="true"&&n.Get("clip")!="false")) Error(r,n,"DUI022","clip must be true or false on a non-scroll container.");
                if (n.Tag == "toggle" && n.Children.Count != 0) Error(r,n,"DUI005","Native toggles support literal labels only.");
                if (n.Tag == "text" && string.IsNullOrEmpty(n.Text)) Error(r, n, "DUI006", "Use literal text inside <text>.");
                foreach (var a in n.Attributes)
                {
                    bool allowed = Array.IndexOf(NativeMotion.Attributes,a.Name)>=0 || Common.Contains(a.Name) || (n.Tag == "view" && (a.Name == "name" || a.Name == "width" || a.Name == "height" || a.Name == "backend" || a.Name == "reduced-motion")) ||
                        (n.Tag == "text" && (a.Name == "wrap" || a.Name == "ellipsis" || a.Name == "rich" || a.Name == "sprite-asset" || a.Name == "valign")) ||
                        ((n.Tag=="panel"||n.Tag=="div") && (a.Name=="tooltip-side"||a.Name=="tooltip-gap"||a.Name=="tooltip-delay"||a.Name=="tooltip-viewport"||a.Name=="grid-fit"||a.Name=="stack-below"||a.Name=="notice"||a.Name=="notice-timeout"||a.Name=="notice-duration")) ||
                        (n.Tag=="modal" && (a.Name=="enabled"||a.Name=="dismissable"||a.Name=="modal-duration"||a.Name=="modal-presentation"||a.Name=="popup-side"||a.Name=="popup-gap"||a.Name=="modal-fit"||a.Name=="modal-margin"||a.Name=="popup-align"||a.Name=="popup-flip"||a.Name=="modal-dim"||a.Name=="modal-text-to"||a.Name=="initial-focus")) || (n.Tag=="button" && (a.Name=="open-modal"||a.Name=="close-modal"||a.Name=="click-sound"||a.Name=="modal-text-from"||a.Name=="page-link"||a.Name=="page-back"||a.Name=="page-forward"||a.Name=="show-notice"||a.Name=="hide-notice")) ||
                        (n.Tag=="pages" && (a.Name=="mode"||a.Name=="default"||a.Name=="page-duration"||a.Name=="page-select"||a.Name=="page-nav"||a.Name=="page-history")) || (n.Tag=="page" && a.Name=="initial-focus") || (n.Tag=="tabs" && a.Name=="for") || (n.Tag=="tab" && a.Name=="page") ||
                        (n.Tag == "scroll" && a.Name == "scrollbar") || ((n.Tag == "button" || n.Tag == "toggle" || n.Tag == "slider" || n.Tag=="input" || n.Tag=="select") && a.Name == "disabled") || (n.Tag=="input" && (a.Name=="type"||a.Name=="placeholder"||a.Name=="maxlength"||a.Name=="value")) || (n.Tag=="select" && a.Name=="value") || (n.Tag=="toggle" && (a.Name=="checked"||a.Name=="disclosure"||a.Name=="disclosure-group"||a.Name=="disclosure-duration")) || ((n.Tag=="slider" || n.Tag=="progress") && (a.Name=="min" || a.Name=="max" || a.Name=="value" || n.Tag=="slider" && a.Name=="step")) || (n.Tag == "spacer" && a.Name == "size") ||
                        ((n.Tag == "image" || n.Tag == "rawimage" || n.Tag == "prefab") && a.Name == "src") || (n.Tag == "image" && a.Name == "mode") ||
                        (n.Tag=="icon"&&(a.Name=="name"||a.Name=="size"||a.Name=="mode"));
                    if (!allowed || (a.Name != "style" && a.Value.Contains("{"))) r.Diagnostics.Error("DUI007", "Unsupported authoring attribute or runtime binding: " + a.Name, a.Line, a.Column, a.Name.Length);
                }
                foreach (var k in (n.Get("keep") ?? "").Split(new[] {' ', ','}, StringSplitOptions.RemoveEmptyEntries))
                    if (k != "layout" && k != "visual" && k != "text" && k != "active" && k != "control") Error(r, n, "DUI008", "Unknown keep group: " + k);
                if ((n.Tag == "image" || n.Tag == "rawimage" || n.Tag == "prefab") && string.IsNullOrEmpty(n.Get("src"))) Error(r, n, "DUI009", "src must reference a local asset.");
                if (n.Tag == "text")
                {
                    if (n.HasAttribute("sprite-asset") && (!Flag(n,"rich") || string.IsNullOrWhiteSpace(n.Get("sprite-asset"))))
                        Error(r,n,"DUI103","sprite-asset requires rich text and a local TMP Sprite Asset path or default.");
                    string valign=n.Get("valign","middle");
                    if (valign!="top" && valign!="middle" && valign!="bottom")
                        Error(r,n,"DUI103","valign must be top, middle or bottom.");
                }
                if (n.HasAttribute("font-asset") && !HasLabel(n)) Error(r, n, "DUI009", "font-asset applies to text and control labels.");
                if (n.HasAttribute("material") && (n.Tag == "spacer" || n.Tag == "prefab")) Error(r, n, "DUI009", "material is unsupported on a spacer or opaque prefab wrapper.");
                var s = r.Styles[n.Index];
                if (s == null) continue;
                if (s.Bound.Count > 0) Error(r, n, "DUI010", "Runtime bindings require the AUI Runtime backend.");
                NativeMotion.Validate(r,n,s);
                if(NativeMotion.Owner(n)==null) ValidatePresentation(r,n,s);
                if(s.Has("opacity")&&(s.Opacity<0||s.Opacity>1||n.Tag=="spacer")) Error(r,n,"DUI022","opacity must be between 0 and 1 on a visual element.");
                foreach (var kv in s.Values)
                    if (!(baked ? BakedProps : NativeProps).Contains(kv.Key) && (baked||!AuiSdfStyle.PartProperty(kv.Key,out _,out _))) StyleError(r,n,s,kv.Key,"Unsupported " + (baked ? "baked" : "native") + " property: " + kv.Key);
                if (n.Tag=="toggle" && n.Get("checked","false")!="true" && n.Get("checked","false")!="false") Error(r,n,"DUI023","checked must be true or false.");
                if(n.Tag=="progress")ValidateSlider(r,n);
                if (n.Tag=="slider")
                {
                    ValidateSlider(r,n);
                    if((Fixed(s.Width)&&s.Width.Value<20)||(Fixed(s.Height)&&s.Height.Value<20))Error(r,n,"DUI023","Native slider width and height must accommodate its 20-unit thumb.");
                }
                if(n.Tag=="input")
                {
                    if(n.Get("type","text")!="text") Error(r,n,"DUI027","Native input supports text; VRChat URL input requires the original runtime.");
                    if(!int.TryParse(n.Get("maxlength","0"),out int limit)||limit<0) Error(r,n,"DUI027","maxlength must be a nonnegative integer (0 means unlimited).");
                    else if(limit>0&&n.Get("value","").Length>limit) Error(r,n,"DUI027","Initial value exceeds maxlength.");
                    if(n.Get("value","").IndexOfAny(new[]{'\r','\n'})>=0) Error(r,n,"DUI027","Native input is single-line.");
                }
                if(n.Tag=="select"&&(!int.TryParse(n.Get("value","0"),out int selected)||selected<0||selected>=n.Children.Count))
                    Error(r,n,"DUI027","Select value must be an index into literal options.");
                if((n.Tag=="input"||n.Tag=="select")&&((Fixed(s.Width)&&s.Width.Value<64)||(Fixed(s.Height)&&s.Height.Value<24)))
                    Error(r,n,"DUI027","Native text and select controls require at least 64 x 24 units.");
                if (n.Tag == "scroll" && n.Get("scrollbar", "auto") != "auto" && n.Get("scrollbar", "auto") != "hidden") Error(r,n,"DUI017","scrollbar must be auto or hidden.");
                if ((s.Has("radius") || s.Has("border")) && (n.Tag == "text" || n.Tag == "spacer" || n.Tag == "prefab" || n.Tag == "image" || n.Tag == "rawimage" || n.Tag == "slider"&&!AuiSdfStyle.Uses(s))) Error(r,n,"DUI011","Radius/border apply to panels, scrolls and buttons; wrap this element in a panel.");
                if (s.Has("radius") && (s.Length("radius").IsAuto || s.Length("radius").IsPercent || s.Radius < 0)) Error(r,n,"DUI011","Radius must be a nonnegative absolute length.");
                if ((n.Tag == "image" || n.Tag == "rawimage") && s.Background.Sprite != null) Error(r,n,"DUI011","Use src for the image sprite, not a background sprite.");
                if (baked && n.Tag == "image" && (!Fixed(s.Width) || !Fixed(s.Height))) Error(r,n,"DUI011","Baked images need explicit width and height.");
                if (!Container(n) || IsButton(n) && n.Children.Count==0)
                    foreach (var prop in new[] {"gap","flex-direction","justify","align","wrap"})
                        if(s.Has(prop)) StyleError(r,n,s,prop,"Container-only property on leaf element: "+prop);
                if(n.Tag=="toggle") foreach(var prop in new[]{"flex-direction","justify","align","wrap"})
                    if(s.Has(prop))StyleError(r,n,s,prop,"Native toggle has fixed internal row layout: "+prop);
                if (s.Background.Shader != null) Error(r, n, "DUI011", "shader() is unsupported; use a local material asset.");
                if ((n.Tag == "text" || n.Tag == "spacer" || n.Tag == "prefab" || n.Tag == "rawimage") && !s.Background.IsNone) Error(r, n, "DUI011", "Background is unsupported on this element; wrap it in a panel.");
                if (s.Has("padding") && !Container(n) && n.Tag!="input" && n.Tag!="select") Error(r, n, "DUI011", "Padding is unsupported here.");
                if (n == root && (s.Has("width") || s.Has("height") || s.Has("min-width") || s.Has("min-height") || s.Has("max-width") || s.Has("max-height") || s.Has("grow") || s.Has("shrink") || s.IsDisplayNone || Flag(n,"hidden") || s.IsAbsolute || s.Anchor!="none" || HasEdges(s))) Error(r,n,"DUI012","Use root width/height attributes; root sizing and visibility cannot use flow properties.");
                if (s.Has("shrink") && (baked || (s.Number("shrink", 0) != 0 && s.Number("shrink", 0) != 1))) Error(r,n,"DUI013","shrink is native-only and accepts 0 or 1.");
                ValidateFitGrid(r,n,false);
                ValidateStack(r,n,false);
                if (baked) continue;
                foreach (var key in new[] { "min-width", "min-height", "max-width", "max-height", "gap", "font-size" })
                    if(s.Length(key).IsPercent||s.Length(key).IsAuto)Error(r,n,"DUI014","Native "+key+" must be an absolute number.");
                bool percentFlow=PercentFlowHost(r,n);
                if(percentFlow)ValidatePercentFlow(r,n);
                if(!PercentFlowItem(r,n)&&!WrapItem(r,n)&&(HasMargin(s)||(!(s.IsAbsolute||s.Anchor!="none")&&(s.Width.IsPercent||s.Height.IsPercent))))
                    ValidateFlowSlot(r,n,s);
                var pad = s.Padding;
                if (pad.Top != Math.Round(pad.Top) || pad.Right != Math.Round(pad.Right) || pad.Bottom != Math.Round(pad.Bottom) || pad.Left != Math.Round(pad.Left)) Error(r,n,"DUI015","Native RectOffset padding requires integral units.");
                if (s.Justify == "space-between"&&!percentFlow) ValidateSpaceBetween(r,n,s);
                if(n.Parent!=null)
                {
                    var parent=r.Styles[n.Parent.Index];
                    if(s.IsAbsolute||s.Anchor!="none") ValidateOverlay(r,n,s);
                    else
                    {
                        if(HasEdges(s)) Error(r,n,"DUI023","Edges require position: absolute or an anchor.");
                        ValidateFlowSizing(r,n,s,parent);
                    }
                }
                if (n.Tag == "scroll" && (s.Wrap || s.Justify != "start")) Error(r,n,"DUI017","Scroll supports a single non-wrapping row or column with justify:start.");
                if(s.Wrap)ValidateWrap(r,n,false);
                if (n.Tag == "spacer" && n.HasAttribute("size") && (s.Width.IsSet || s.Height.IsSet || s.Grow > 0)) Error(r,n,"DUI019","A fixed spacer size cannot be combined with width, height or grow.");
                if (n.Parent != null && n.Parent.Tag == "scroll" && (s.Grow > 0 || n.Tag=="spacer" && !n.HasAttribute("size") && !s.Width.IsSet && !s.Height.IsSet && !s.Has("grow"))) Error(r,n,"DUI020","A scroll content child cannot grow on the unconstrained scrolling axis; give it an intrinsic or explicit size.");
            }
            NativeMotion.ValidateOwners(r);
            NativeLifecycle.Validate(r);
            NativePageGroups.Validate(r,baked);
            NativeModal.Validate(r,baked);
            NativeDisclosure.Validate(r,baked);
            NativeNotice.Validate(r,baked);
        }
        // Only ordinary direct flow items take part; overlays and parked
        // holders must not introduce invisible extra gaps.
        public static bool SpaceBetweenItem(AuiNode n,AuiResolvedStyle s)
            => !s.IsAbsolute&&s.Anchor=="none"&&n.Tag!="modal"&&n.Tag!="page"&&
                n.Tag!="template"&&n.Tag!="option"&&n.Tag!="empty"&&!NativeTooltip.IsTooltip(n);

        public static void ValidateSpaceBetween(AuiCompileResult r,AuiNode n,AuiResolvedStyle s)
        {
            if(!(n.Tag=="view"||n.Tag=="panel"||n.Tag=="div"||n.Tag=="page"||n.Tag=="modal")||
                s.Wrap||Keep(n,"layout")||s.Gap<0)
            {
                Error(r,n,"DUI016","Native space-between needs a generated, non-wrapping view, panel, div, page or modal flow with nonnegative gap.");
                return;
            }
            for(var p=n.Parent;p!=null;p=p.Parent)
                if(p.Tag=="repeat"||p.Tag=="template")
                {Error(r,n,"DUI016","Native space-between is not supported inside repeat or parked template subtrees.");break;}
            foreach(var child in n.Children)
            {
                var cs=r.Styles[child.Index];
                if(!SpaceBetweenItem(child,cs))continue;
                if(child.Tag=="repeat"||Keep(child,"layout")||Keep(child,"active")||
                    NativeLifecycle.Uses(child,cs)||
                    (child.Tag=="spacer"&&!child.HasAttribute("size")&&!cs.Has("grow")&&!cs.Width.IsSet&&!cs.Height.IsSet))
                    Error(r,child,"DUI016","Space-between needs ordinary source-owned flow children; put repeats or lifecycle targets in a containing panel and use explicit spacer sizes or grow.");
            }
        }

        // A native wrapping grid owns uniform OUTER footprints, not necessarily
        // uniform visible controls. The fixed-size heterogeneous case instead
        // uses the original AUI row breaker and native top-left anchors.
        public static bool WrapItem(AuiCompileResult r,AuiNode n)
            =>n.Parent!=null&&r.Styles[n.Parent.Index].Wrap&&SpaceBetweenItem(n,r.Styles[n.Index]);

        public static bool UniformWrap(AuiCompileResult r,AuiNode n,out float width,out float height)
        {
            width=height=-1;
            bool equal=true;
            foreach(var child in n.Children)
            {
                var s=r.Styles[child.Index];
                if(!SpaceBetweenItem(child,s))continue;
                var m=s.Margin;
                float w=s.Width.Value+m.Horizontal,h=s.Height.Value+m.Vertical;
                if(width<0){width=w;height=h;}
                else if(Math.Abs(width-w)>.0001f||Math.Abs(height-h)>.0001f)equal=false;
            }
            return equal&&width>0&&height>0;
        }

        // Fitted grids use the ordinary native wrapping cells as minimum widths.
        // The enclosing stretched column owns width; the grid reports row height.
        public static bool FitGrid(AuiNode n)=>n.Get("grid-fit")=="true";

        // The horizontal and vertical hosts share the actual authored children.
        // Width is allocated by the surrounding column, not by the active host.
        public static bool Stack(AuiNode n)=>n.HasAttribute("stack-below");
        public static float StackBelow(AuiNode n)
            =>AuiNum.TryParse(n.Get("stack-below"),out float value)?value:0;

        public static void ValidateStack(AuiCompileResult r,AuiNode n,bool runtime)
        {
            if(!Stack(n))return;
            float threshold=StackBelow(n);
            if(!runtime||r.Doc.Root.Get("backend")!="native"||!(threshold>0)||float.IsInfinity(threshold))
            {Error(r,n,"DUI033","stack-below requires a positive finite width in a native AUI runtime view.");return;}
            var s=r.Styles[n.Index];
            var parent=n.Parent==null?null:r.Styles[n.Parent.Index];
            if(!(n.Tag=="panel"||n.Tag=="div")||parent==null||parent.IsRow||parent.Wrap||parent.Align!="stretch"||
                !(n.Parent.Tag=="view"||n.Parent.Tag=="panel"||n.Parent.Tag=="div"||n.Parent.Tag=="page"||n.Parent.Tag=="scroll")||
                !AllocatedAxis(r,n,true)||!s.IsRow||s.Wrap||FitGrid(n)||s.Align!="start"||s.Justify!="start"||
                s.Width.IsSet&&!s.Width.IsAuto||s.Height.IsSet&&!s.Height.IsAuto||s.MinWidth.IsSet||s.MaxWidth.IsSet||
                s.MinHeight.IsSet||s.MaxHeight.IsSet||s.Grow!=0||s.Has("shrink")||s.IsOutOfFlow||s.Anchor!="none"||
                HasMargin(s)||Keep(n,"layout")||NativeTooltip.IsTooltip(n)||n.HasAttribute("notice")||
                n.Children.Count==0||s.Gap<0||s.Padding.Horizontal<0||s.Padding.Vertical<0)
                Error(r,n,"DUI033","stack-below needs an auto-sized ordinary row (align:start; justify:start) in an allocated stretch column, without host flex, margins, wrap or overlays.");
            for(var ancestor=n.Parent;ancestor!=null;ancestor=ancestor.Parent)
                if(Stack(ancestor)||FitGrid(ancestor)||ancestor.Tag=="repeat"||ancestor.Tag=="template")
                {Error(r,n,"DUI033","Responsive stacks cannot nest in a stack, fitted grid, repeat or pool.");break;}
            foreach(var child in n.Children)
            {
                var cs=r.Styles[child.Index];
                if(!(child.Tag=="panel"||child.Tag=="div"||child.Tag=="text"||child.Tag=="button"||
                    child.Tag=="slider"||child.Tag=="toggle"||child.Tag=="input"||child.Tag=="select"||
                    child.Tag=="progress"||child.Tag=="image"||child.Tag=="rawimage"||child.Tag=="icon")||
                    !SpaceBetweenItem(child,cs)||HasMargin(cs)||cs.Width.IsPercent||cs.Height.IsPercent||
                    cs.MaxWidth.IsSet||cs.MaxHeight.IsSet||cs.Number("shrink",0)!=0||
                    Keep(child,"layout")||NativeMotion.UsesMotion(child)||NativeLifecycle.Uses(child,cs)||
                    Stack(child)||FitGrid(child)||child.HasAttribute("notice"))
                    Error(r,child,"DUI033","Stack children need ordinary intrinsic or fixed flow sizes; no margins, percentages, max sizes, shrink, overlays or special ownership. Use grow for wide-row distribution.");
            }
        }

        public static void ValidateFitGrid(AuiCompileResult r,AuiNode n,bool runtime)
        {
            if(!n.HasAttribute("grid-fit"))return;
            if(n.Get("grid-fit")!="true"&&n.Get("grid-fit")!="false")
            {Error(r,n,"DUI032","grid-fit must be true or false.");return;}
            if(!FitGrid(n))return;
            if(!runtime||r.Doc.Root.Get("backend")!="native")
            {Error(r,n,"DUI032","grid-fit requires a native AUI runtime view.");return;}
            var s=r.Styles[n.Index];
            var parent=n.Parent!=null?r.Styles[n.Parent.Index]:null;
            if(!(n.Tag=="panel"||n.Tag=="div")||parent==null||parent.IsRow||parent.Wrap||parent.Align!="stretch"||
                !(n.Parent.Tag=="view"||n.Parent.Tag=="panel"||n.Parent.Tag=="div"||n.Parent.Tag=="page"||n.Parent.Tag=="scroll")||
                !s.Wrap||!s.IsRow||s.Align!="start"||s.Justify!="start"||!AllocatedAxis(r,n,true)||
                s.Width.IsSet&&!s.Width.IsAuto||s.Height.IsSet&&!s.Height.IsAuto||s.MinWidth.IsSet||s.MaxWidth.IsSet||
                s.MinHeight.IsSet||s.MaxHeight.IsSet||s.Grow!=0||s.Has("shrink")||
                s.IsOutOfFlow||s.Anchor!="none"||HasMargin(s)||Keep(n,"layout")||
                !UniformWrap(r,n,out _,out _))
                Error(r,n,"DUI032","grid-fit needs an auto-sized uniform wrapping row in an allocated stretch column; no host margins, fixed dimensions or flex constraints.");
            for(var p=n.Parent;p!=null;p=p.Parent)
                if(p.Tag=="repeat"||p.Tag=="template"||FitGrid(p)||Stack(p))
                {Error(r,n,"DUI032","Fitted grids cannot be repeated, pooled or nested inside another fitted grid.");break;}
            foreach(var child in n.Children)
            {
                var cs=r.Styles[child.Index];
                if(!SpaceBetweenItem(child,cs))continue;
                if(HasMargin(cs)||child.Tag=="repeat"||child.Tag=="template"||child.IsComponentTag||
                    NativeMotion.UsesMotion(child)||NativeLifecycle.Uses(child,cs))
                    Error(r,child,"DUI032","Fitted cells require ordinary equal fixed sizes without margins, component instances or independent layout motion.");
            }
        }

        public static bool FixedWrapHost(AuiCompileResult r,AuiNode n)
            =>r.Styles[n.Index].Wrap&&!UniformWrap(r,n,out _,out _);

        public static bool FixedWrapItem(AuiCompileResult r,AuiNode n)
            =>WrapItem(r,n)&&FixedWrapHost(r,n.Parent);

        public static void ValidateWrap(AuiCompileResult r,AuiNode n,bool runtime)
        {
            var s=r.Styles[n.Index];
            bool container=n.Tag=="view"||n.Tag=="panel"||n.Tag=="div"||n.Tag=="page"||n.Tag=="modal"||
                runtime&&n.Tag=="repeat"||!runtime&&IsButton(n)&&n.Children.Count>0;
            if(!container||!s.IsRow||s.Align!="start"||s.Justify!="start"||s.Gap<0||Keep(n,"layout"))
                Error(r,n,"DUI018","Native wrap requires a source-owned row with align:start, justify:start and nonnegative gap.");
            if(n.Tag=="repeat")
                foreach(var child in n.Children)
                    if(child.Tag=="empty")Error(r,child,"DUI018","A native wrapping repeat cannot contain a separate empty-state cell; use an external conditional status.");
            var padding=s.Padding;
            if(padding.Left!=Math.Round(padding.Left)||padding.Right!=Math.Round(padding.Right)||
                padding.Top!=Math.Round(padding.Top)||padding.Bottom!=Math.Round(padding.Bottom))
                Error(r,n,"DUI018","Native wrap padding requires integral RectOffset units.");
            bool uniform=UniformWrap(r,n,out float width,out float height);
            bool repeated=n.Tag=="repeat"||n.Tag=="template";
            for(var p=n.Parent;p!=null;p=p.Parent)
                if(p.Tag=="repeat"||p.Tag=="template")repeated=true;
            if(width<=0||height<=0)
                Error(r,n,"DUI018","Native wrap requires at least one positive fixed-size flow cell.");
            foreach(var child in n.Children)
            {
                var cs=r.Styles[child.Index];
                if(!SpaceBetweenItem(child,cs))continue;
                var m=cs.Margin;
                if(!Fixed(cs.Width)||!Fixed(cs.Height)||cs.Width.Value<=0||cs.Height.Value<=0||
                    cs.Grow!=0||cs.Has("shrink")||cs.MaxWidth.IsSet||cs.MaxHeight.IsSet||
                    cs.MinWidth.IsSet&&(!Fixed(cs.MinWidth)||cs.MinWidth.Value<0||cs.MinWidth.Value>cs.Width.Value)||
                    cs.MinHeight.IsSet&&(!Fixed(cs.MinHeight)||cs.MinHeight.Value<0||cs.MinHeight.Value>cs.Height.Value)||
                    Keep(child,"layout")||child.Tag=="repeat"||child.Tag=="pages"||child.Tag=="tabs"||child.Tag=="tab"||
                    child.Tag=="spacer"&&child.HasAttribute("size")||m.Left<0||m.Right<0||m.Top<0||m.Bottom<0)
                    Error(r,child,"DUI018","Wrap cells need positive fixed width/height and nonnegative margins, without flex, size-changing constraints or special layout ownership.");
                if(HasMargin(cs)&&uniform&&(repeated||child.IsComponentTag||Keep(child,"active")||
                    NativeMotion.UsesMotion(child)||NativeLifecycle.Uses(child,cs)))
                    Error(r,child,"DUI018","Margined native grid cells require ordinary source-owned children outside repeat/parked templates.");
                if(!uniform&&(child.HasAttribute("if")||Flag(child,"hidden")||cs.IsDisplayNone||Keep(child,"active")||
                    NativeMotion.UsesMotion(child)||NativeLifecycle.Uses(child,cs)))
                    Error(r,child,"DUI018","Unequal-footprint wrapping requires fixed membership; put conditional content inside a cell.");
            }
            if(!uniform)
            {
                if(n.Parent==null||!(n.Tag=="panel"||n.Tag=="div")||repeated||!Fixed(s.Width)||!Fixed(s.Height)||
                    s.Width.Value<=0||s.Height.Value<=0||s.Grow!=0||s.Number("shrink",0)!=0||
                    s.MinWidth.IsSet||s.MaxWidth.IsSet||s.MinHeight.IsSet||s.MaxHeight.IsSet)
                    Error(r,n,"DUI018","Unequal outer wrap footprints require a non-repeated panel with fixed width and height and no flex/min/max. Use equal outer footprints for responsive native wrapping.");
            }
        }

        // Native percentage flows are fixed-membership, explicitly sized partitions.
        // Their main-axis geometry is affine in the live content extent; ordinary
        // native flow remains responsible for intrinsic/flexible layouts.
        public static bool PercentFlowHost(AuiCompileResult r,AuiNode n)
        {
            if(n==null)return false;
            var s=r.Styles[n.Index];
            foreach(var child in n.Children)
            {
                var cs=r.Styles[child.Index];
                if(SpaceBetweenItem(child,cs)&&(s.IsRow?cs.Width:cs.Height).IsPercent)return true;
            }
            return false;
        }

        public static bool PercentFlowItem(AuiCompileResult r,AuiNode n)
            =>n.Parent!=null&&SpaceBetweenItem(n,r.Styles[n.Index])&&PercentFlowHost(r,n.Parent);

        // An anchor-only partition cannot contribute intrinsic size to its parent.
        // Follow the allocated axes upward, rather than treating an auto ancestor
        // as an independent source of available space.
        static bool AllocatedAxis(AuiCompileResult r,AuiNode n,bool width)
        {
            if(n.Parent==null)return true;
            var s=r.Styles[n.Index];
            var size=width?s.Width:s.Height;
            if(Fixed(size))return size.Value>0;
            var parent=r.Styles[n.Parent.Index];
            if(size.IsPercent||s.Anchor=="fill"||n.Tag=="page")
                return AllocatedAxis(r,n.Parent,width);
            if(s.IsAbsolute||s.Anchor!="none"||parent.Wrap)return false;
            bool main=parent.IsRow==width;
            if(n.Parent.Tag=="scroll"&&main)return false;
            return (main?s.Grow>0:parent.Align=="stretch")&&AllocatedAxis(r,n.Parent,width);
        }

        public static void ValidatePercentFlow(AuiCompileResult r,AuiNode n)
        {
            var s=r.Styles[n.Index];
            if(!(n.Tag=="view"||n.Tag=="panel"||n.Tag=="div"||n.Tag=="page"||n.Tag=="modal")||
                s.Wrap||Keep(n,"layout")||s.Gap<0||
                !AllocatedAxis(r,n,true)||!AllocatedAxis(r,n,false))
            {
                Error(r,n,"DUI029","Native main-axis percentages need a non-wrapping, source-owned panel with allocated width and height, not intrinsic or scrolling geometry.");
                return;
            }
            for(var p=n.Parent;p!=null;p=p.Parent)
                if(p.Tag=="repeat"||p.Tag=="template")
                {Error(r,n,"DUI029","Native percentage partitions cannot be inside repeat or parked template subtrees.");break;}
            float percent=0,fixedCost=0;
            int count=0;
            foreach(var child in n.Children)
            {
                var cs=r.Styles[child.Index];
                if(!SpaceBetweenItem(child,cs))continue;
                var main=s.IsRow?cs.Width:cs.Height;
                var cross=s.IsRow?cs.Height:cs.Width;
                if(child.Tag=="repeat"||child.Tag=="pages"||child.Tag=="tabs"||child.Tag=="tab"||
                    Keep(child,"layout")||Keep(child,"active")||child.HasAttribute("if")||Flag(child,"hidden")||cs.IsDisplayNone||
                    NativeMotion.UsesMotion(child)||NativeLifecycle.Uses(child,cs)||
                    cs.Grow!=0||cs.Number("shrink",0)!=0||cs.MinWidth.IsSet||cs.MaxWidth.IsSet||cs.MinHeight.IsSet||cs.MaxHeight.IsSet||
                    child.Tag=="spacer"&&child.HasAttribute("size"))
                    Error(r,child,"DUI029","Percentage partitions need fixed membership and explicit dimensions, without flex, min/max, independent motion or conditional visibility. Put dynamic content inside a partition panel.");
                if(!main.IsSet||main.IsAuto||main.Value<=0||main.IsPercent&&main.Value>100)
                    Error(r,child,"DUI029","Every in-flow sibling needs a positive fixed or percentage main-axis size.");
                if(cross.IsSet&&!cross.IsAuto&&(cross.Value<=0||cross.IsPercent&&cross.Value>100)||
                    (!cross.IsSet||cross.IsAuto)&&s.Align!="stretch")
                    Error(r,child,"DUI029","Use a positive fixed/percentage cross-axis size or stretch alignment.");
                var m=cs.Margin;
                if(m.Left<0||m.Right<0||m.Top<0||m.Bottom<0)
                    Error(r,child,"DUI029","Percentage partition margins must be nonnegative.");
                if(main.IsPercent)percent+=main.Value;else if(Fixed(main))fixedCost+=main.Value;
                fixedCost+=s.IsRow?m.Horizontal:m.Vertical;
                count++;
            }
            fixedCost+=Math.Max(0,count-1)*s.Gap;
            if(percent>100.0001f||percent>=100f&&fixedCost>0)
                Error(r,n,"DUI029","Main-axis percentages must leave room for fixed siblings, margins and gaps within the content box.");
            if(s.Justify!="start"&&fixedCost>0)
                Error(r,n,"DUI029","Mixed fixed/percentage partitions require justify:start. Other justification modes require percentage-only main sizes and zero fixed main-axis margins/gaps.");
        }

        public static bool HasMargin(AuiResolvedStyle s)
        {
            var m=s.Margin;
            return m.Left!=0||m.Right!=0||m.Top!=0||m.Bottom!=0;
        }
        public static bool NeedsFlowSlot(AuiResolvedStyle s)
            => !s.IsAbsolute&&s.Anchor=="none"&&(HasMargin(s)||s.Width.IsPercent||s.Height.IsPercent);

        // A transparent native layout slot can absorb fixed margins and express
        // a percentage of its allocated cross axis using ordinary anchors.
        // It is not a general flexbox solver: no main-axis percentages, grids,
        // structural roots, or independently animated/parked slot geometry.
        // A single-child native group forwards intrinsic measurements with
        // integral RectOffset margins. Percentage slots still need anchors.
        // A vertical flow can allocate an exact percentage width before
        // measuring the child's preferred height in Unity's vertical pass.
        public static bool UsesMeasuredWidthSlot(AuiResolvedStyle s,AuiResolvedStyle parent)
            =>!parent.IsRow&&s.Width.IsPercent&&(!s.Height.IsSet||s.Height.IsAuto);

        public static bool UsesIntrinsicMarginSlot(AuiResolvedStyle s,AuiResolvedStyle parent)
        {
            if(!HasMargin(s)||s.Width.IsPercent||s.Height.IsPercent)return false;
            var m=s.Margin;
            if(m.Left<0||m.Right<0||m.Top<0||m.Bottom<0||
                m.Left!=Math.Round(m.Left)||m.Right!=Math.Round(m.Right)||
                m.Top!=Math.Round(m.Top)||m.Bottom!=Math.Round(m.Bottom))return false;
            var main=parent.IsRow?s.Width:s.Height;
            var cross=parent.IsRow?s.Height:s.Width;
            return !Fixed(main)||(!Fixed(cross)&&parent.Align!="stretch");
        }

        public static void ValidateFlowSlot(AuiCompileResult r,AuiNode n,AuiResolvedStyle s)
        {
            var host=n.Parent;
            if(host==null||s.IsAbsolute||s.Anchor!="none"||n.IsComponentTag||
                !(host.Tag=="view"||host.Tag=="panel"||host.Tag=="div"||host.Tag=="page"||host.Tag=="modal"||host.Tag=="scroll")||
                n.Tag=="page"||n.Tag=="modal"||n.Tag=="pages"||n.Tag=="tabs"||n.Tag=="tab"||n.Tag=="repeat"||n.Tag=="template"||n.Tag=="empty"||n.Tag=="option"||n.Tag=="spacer")
            {Error(r,n,"DUI028","Native margins and flow percentages require an ordinary flow item inside a view, panel, div, page, modal or scroll.");return;}
            var parent=r.Styles[host.Index];
            for(var p=n.Parent;p!=null;p=p.Parent)
                if(p.Tag=="repeat"||p.Tag=="template")
                    {Error(r,n,"DUI028","Native flow slots are not supported inside repeated or parked templates.");break;}
            if(parent.Wrap||Keep(n,"layout")||Keep(n,"active")||NativeMotion.UsesMotion(n)||NativeLifecycle.Uses(n,s))
                Error(r,n,"DUI028","Native flow slots require ordinary non-wrapping layout and generated geometry/visibility.");
            var m=s.Margin;
            if(m.Left<0||m.Right<0||m.Top<0||m.Bottom<0)
                Error(r,n,"DUI028","Native margins must be nonnegative.");
            var main=parent.IsRow?s.Width:s.Height;
            var cross=parent.IsRow?s.Height:s.Width;
            bool intrinsic=UsesIntrinsicMarginSlot(s,parent);
            bool measured=UsesMeasuredWidthSlot(s,parent);
            if(main.IsPercent||Fixed(main)&&main.Value<=0||!Fixed(main)&&!intrinsic&&!measured)
                Error(r,n,"DUI028","Native flow slots need a positive fixed main-axis basis, integral intrinsic margins or a percentage-width auto-height item in a column.");
            if(measured)
            {
                if(!(n.Tag=="text"||n.Tag=="panel"||n.Tag=="div")||
                    s.Grow!=0||s.Number("shrink",0)!=0||s.MaxHeight.IsSet||
                    m.Left!=0||m.Right!=0||m.Top!=Math.Round(m.Top)||m.Bottom!=Math.Round(m.Bottom)||
                    !AllocatedAxis(r,host,true)||s.Has("offset"))
                    Error(r,n,"DUI028","Percentage-width auto-height slots need text or a panel in an allocated column, no horizontal margins, integral vertical margins, and no grow/shrink or maximum height.");
                if(n.Tag=="panel"||n.Tag=="div")
                    foreach(var child in n.Children)
                    {
                        var cs=r.Styles[child.Index];
                        if(SpaceBetweenItem(child,cs)&&!s.IsRow&&(cs.Height.IsPercent||cs.Grow>0))
                            Error(r,child,"DUI028","An auto-height percentage-width panel cannot derive its height from a percentage-height or growing child.");
                    }
            }
            if(cross.IsPercent)
            {
                if(cross.Value<=0||cross.Value>100||
                    (parent.IsRow?s.MinHeight.IsSet||s.MaxHeight.IsSet:s.MinWidth.IsSet||s.MaxWidth.IsSet))
                    Error(r,n,"DUI028","Cross-axis percentage must be in (0,100] without min/max constraints on that axis.");
                // Percentages refer to the live allocated content box. An
                // unconstrained auto parent cannot derive its size from a fraction.
                if(host.Parent!=null)
                {
                    var outer=r.Styles[host.Parent.Index];
                    var size=parent.IsRow?parent.Height:parent.Width;
                    bool axisIsMain=outer.IsRow!=parent.IsRow;
                    bool allocated=Fixed(size)||size.IsPercent||(axisIsMain?parent.Grow>0:outer.Align=="stretch")||parent.Anchor=="fill";
                    if(!allocated)Error(r,n,"DUI028","A percentage needs an allocated parent cross axis (fixed size, stretch, or growth).");
                }
            }
            else if(!Fixed(cross)&&parent.Align!="stretch"&&!intrinsic)
                Error(r,n,"DUI028","Fractional native margins need a fixed cross size or stretch alignment; use integral margins for intrinsic cross sizing.");
        }
        static bool HasEdges(AuiResolvedStyle s)=>s.Left.IsSet||s.Right.IsSet||s.Top.IsSet||s.Bottom.IsSet;
        static bool Concrete(AuiLength length)=>length.IsSet&&!length.IsAuto;

        // Both native authoring and the optional runtime lower the same supported
        // subset of AUI absolute geometry to RectTransform anchors.
        public static void ValidateOverlay(AuiCompileResult r,AuiNode n,AuiResolvedStyle s)
        {
            if(n.Parent==null||n.Parent.Tag=="scroll") Error(r,n,"DUI023","Place overlays inside a content panel, not at the root or directly inside scroll.");
            foreach(var edge in new[]{s.Left,s.Right,s.Top,s.Bottom})
                if(edge.IsSet&&edge.IsAuto) Error(r,n,"DUI023","Native overlay offsets must be absolute numbers or percentages, not auto.");
            if(s.Grow!=0||s.Has("shrink")||s.MinWidth.IsSet||s.MaxWidth.IsSet||s.MinHeight.IsSet||s.MaxHeight.IsSet)
                Error(r,n,"DUI023","Overlay geometry cannot use flex or min/max constraints.");
            bool fill=s.Anchor=="fill";
            if(!Concrete(s.Width)&&!(fill||Concrete(s.Left)&&Concrete(s.Right))) Error(r,n,"DUI023","Overlay width requires a number, percentage, opposing edges or anchor: fill.");
            if(!Concrete(s.Height)&&!(fill||Concrete(s.Top)&&Concrete(s.Bottom))) Error(r,n,"DUI023","Overlay height requires a number, percentage, opposing edges or anchor: fill.");
            if((Concrete(s.Width)&&s.Width.Value<=0)||(Concrete(s.Height)&&s.Height.Value<=0))
                Error(r,n,"DUI023","Explicit overlay sizes must be positive.");
            if(!Concrete(s.Width)&&s.Left.IsPercent&&s.Right.IsPercent&&s.Left.Value+s.Right.Value>=100)
                Error(r,n,"DUI023","Opposing percentage edges must leave positive overlay width.");
            if(!Concrete(s.Height)&&s.Top.IsPercent&&s.Bottom.IsPercent&&s.Top.Value+s.Bottom.Value>=100)
                Error(r,n,"DUI023","Opposing percentage edges must leave positive overlay height.");
        }
        // Native Selectable supports exactly one transition mode. Reuse the upstream
        // resolved state dictionaries; reject changes that cannot be represented faithfully.
        public static bool SpriteStates(AuiResolvedStyle s)
        {
            var normal=s.Background;
            foreach(var state in s.States.Values)
                if(state.TryGetValue("background",out var v)&&AuiBackground.TryParse(v,out var bg)&&bg.Sprite!=normal.Sprite)return true;
            return false;
        }
        static bool SameColor(AuiColor a,AuiColor b)=>a.R==b.R&&a.G==b.G&&a.B==b.B&&a.A==b.A;
        static void ValidatePresentation(AuiCompileResult r,AuiNode n,AuiResolvedStyle s)
        {
            if(!s.HasStateRules&&(!s.Has("transition")||s.Get("transition")=="none"))return;
            if(AuiSdfStyle.IsNativeControl(n))
            {
                foreach(var state in s.States.Values)
                    foreach(var kv in state)
                    {
                        var part=kv.Key=="background"?s:
                            AuiSdfStyle.PartProperty(kv.Key,out var role,out _)?AuiSdfStyle.Part(s,role):null;
                        if(!AuiSdfStyle.SupportsControlState(n,kv.Key)||part==null||
                            !part.Background.IsSet||part.Background.IsNone||part.Background.HasMaterial||part.Background.Sprite!=null||
                            n.HasAttribute("material")||!AuiBackground.TryParse(kv.Value,out var tint)||
                            tint.IsNone||tint.Gradient!=null||tint.Sprite!=null||tint.HasMaterial)
                            Error(r,n,"DUI024","Native control states require a plain color on the slider thumb, toggle box, select header/option or input background.");
                    }
                foreach(var tr in s.Transitions)
                    if((tr.Property!="all"&&!AuiSdfStyle.SupportsControlState(n,tr.Property))||tr.Duration<0||tr.Ease!="linear")
                        Error(r,n,"DUI024","Native control transitions support linear background tint only.");
                if(!s.HasStateRules&&s.Get("transition")!="none")Error(r,n,"DUI024","A control transition needs a state rule.");
                return;
            }
            if(!IsButton(n)) { Error(r,n,"DUI010","Native state rules and transitions apply to a button's background only; use AUI Runtime for other state targets.");return; }
            var normal=s.Background; bool sprite=SpriteStates(s);
            if(!normal.IsSet||normal.IsNone||normal.HasMaterial||n.HasAttribute("material")) Error(r,n,"DUI024","Stateful buttons require an explicit background without a custom material.");
            foreach(var state in s.States.Values)
                foreach(var kv in state)
                {
                    if(kv.Key!="background"||!AuiBackground.TryParse(kv.Value,out var bg)||bg.IsNone||bg.HasMaterial)
                    { Error(r,n,"DUI024","Native Selectable state supports only background color or sprite, not other properties/materials/none.");continue; }
                    if(sprite&&(normal.Sprite==null||bg.Sprite==null||!SameColor(normal.Color,bg.Color))) Error(r,n,"DUI024","SpriteSwap states require a sprite for every specified state and identical tint; use ColorTint or AUI Runtime for mixed changes.");
                }
            foreach(var tr in s.Transitions)
                if(tr.Property!="background"||tr.Duration<0||tr.Ease!="linear"||sprite&&tr.Duration>0) Error(r,n,"DUI024","Native transition supports linear background color fading only; sprite swaps are instantaneous.");
            if(s.Has("transition")&&!s.HasStateRules&&s.Get("transition")!="none") Error(r,n,"DUI024","A native background transition needs at least one button state rule.");
        }
        static void ValidateSlider(AuiCompileResult r,AuiNode n)
        {
            bool ok=AuiNum.TryParse(n.Get("min","0"),out float min);
            ok &= AuiNum.TryParse(n.Get("max","1"),out float max);
            ok &= AuiNum.TryParse(n.Get("step","0"),out float step);
            ok &= AuiNum.TryParse(n.Get("value",n.Get("min","0")),out float value);
            if(!ok || float.IsNaN(min)||float.IsNaN(max)||float.IsNaN(value)||float.IsInfinity(min)||float.IsInfinity(max)||float.IsInfinity(value)||min>=max||value<min||value>max||(step!=0&&step!=1)||step==1&&(min!=Math.Round(min)||max!=Math.Round(max)||value!=Math.Round(value)))
                Error(r,n,"DUI023","Native slider requires finite min < max, value in range, and step 0 (continuous) or 1 (integer bounds and value). Use original runtime for other steps.");
        }
        // Unity's ordinary groups clamp non-flexible cross-axis sizes between min
        // and preferred. A capped stretch is therefore representable without an
        // additional component. A cap on distribution of main-axis surplus is not.
        public static void ValidateFlowSizing(AuiCompileResult r,AuiNode n,AuiResolvedStyle s,AuiResolvedStyle parent,bool capsOnly=false)
        {
            if(!capsOnly||s.MaxWidth.IsSet)Axis(r,n,s,s.Width,s.MinWidth,s.MaxWidth,parent.IsRow,parent.Align,"width");
            if(!capsOnly||s.MaxHeight.IsSet)Axis(r,n,s,s.Height,s.MinHeight,s.MaxHeight,!parent.IsRow,parent.Align,"height");
        }
        static void Axis(AuiCompileResult r,AuiNode n,AuiResolvedStyle s,AuiLength size,AuiLength min,AuiLength max,bool main,string align,string axis)
        {
            if(min.IsSet&&!Fixed(min)||max.IsSet&&!Fixed(max))
                Error(r,n,"DUI021","Native min/max-"+axis+" require absolute lengths.");
            if(Fixed(min)&&min.Value<0||Fixed(max)&&max.Value<=0)
                Error(r,n,"DUI021","Native minimum must be nonnegative and maximum must be positive.");
            if(Fixed(min)&&Fixed(max)&&min.Value>max.Value) Error(r,n,"DUI021","Minimum "+axis+" exceeds maximum.");
            bool cappedStretch=!main&&align=="stretch"&&(!size.IsSet||size.IsAuto);
            if(Fixed(max)&&((!Fixed(size)&&!cappedStretch)||(main&&s.Grow>0)))
                Error(r,n,"DUI021","Native max-"+axis+" requires a fixed preferred size without growth, or an auto-sized stretched cross axis. Use baked for other constraints.");
            if(Fixed(size)&&Fixed(min)&&min.Value>size.Value) Error(r,n,"DUI021","Minimum "+axis+" exceeds preferred size.");
        }
        static void StyleError(AuiCompileResult r,AuiNode n,AuiResolvedStyle s,string prop,string message)
        {
            if (s.Sources.TryGetValue(prop,out var decl))
            {
                string file=r.FilePath;
                foreach(var sheet in r.Sheets)
                    foreach(var rule in sheet.Rules)
                        if(rule.Declarations.Contains(decl)) file=sheet.File;
                r.Diagnostics.Items.Add(new AuiDiagnostic(AuiSeverity.Error,"DUI011",message,file,decl.Line,decl.Column,prop.Length));
            }
            else Error(r,n,"DUI011",message);
        }
        static void Error(AuiCompileResult r,AuiNode n,string code,string message) => r.Diagnostics.Error(code,message,n.Line,n.Column,n.Tag.Length+1);
    }
}
