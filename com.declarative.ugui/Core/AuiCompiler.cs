using System.Collections.Generic;
using System.IO;
using System.Text;

namespace Armagan.AUI.Core
{
    /// <summary>What the host supplies to compile one view: the theme, how to read files, the language table, metrics.</summary>
    public sealed class AuiCompileOptions
    {
        // Modified for Declarative uGUI: do not generate Udon code for editor-only hosts.
        public bool AuthoringOnly;
        /// <summary>Editor-only: defer baked geometry until the host has validated assets and supplied final text metrics.</summary>
        public bool DeferAuthoringLayout;
        /// <summary>Optional observer of completed sequential compile phases; never part of output hashes.</summary>
        public System.Action<string> PhaseCompleted;
        public AuiRuntimeTarget RuntimeTarget;
        public AuiStyleSheet Theme;
        /// <summary>Reads a file by absolute path; null = File.ReadAllText. Hosts use it to record dependencies.</summary>
        public System.Func<string, string> ReadFile;
        public AuiLanguageTable Lang;
        public IAuiTextMeasurer Measurer;
        /// <summary>Optional runtime host metrics selected after style resolution, before the
        /// single layout solve. Return null to use Measurer. The host owns its lifetime.</summary>
        public System.Func<AuiCompileResult,IAuiTextMeasurer> RuntimeMeasurer;
        public System.Func<string, bool> ViewExists;
        public System.Func<string, bool> IconExists;
        public AuiImageSizeLookup ImageSize;
        /// <summary>Analyzed model of a nested view by name (for typed child properties).</summary>
        public System.Func<string, AuiViewInfo> ChildInfo;
        public string BoundTextSample = "Mmmmmmmmmmm日";
    }

    public sealed class AuiCompileResult
    {
        public string FilePath;
        public string SourceText;
        public AuiMarkupDocument Doc;
        public readonly List<AuiStyleSheet> Sheets = new List<AuiStyleSheet>();
        public AuiResolvedStyle[] Styles;
        public AuiViewInfo Info;
        public AuiIndexMap Map;
        public AuiLayoutNode[] Layout;
        /// <summary>The cascade as runtime tables (rules, declarations, class ids, per-element tags and masks).</summary>
        public AuiRuleTable Rules;
        public string GeneratedSource;
        /// <summary>Hash of everything the prefab depends on; equal hashes mean an identical prefab.</summary>
        public string Hash;
        public AuiDiagnosticBag Diagnostics;
        /// <summary>Absolute paths of every file this compile read besides the source (theme, linked sheets).</summary>
        public readonly List<string> Dependencies = new List<string>();

        public bool HasErrors
        {
            get { return Diagnostics != null && Diagnostics.HasErrors; }
        }

        public string ViewName
        {
            get { return Info != null ? Info.Name : null; }
        }
    }

    /// <summary>
    /// The one pipeline both hosts run: parse, cascade, analyze, check keys, map indices, lay
    /// out, generate. The Unity importer and the language server differ only in what they pass
    /// in (a TMP measurer vs a heuristic, dependency-recording file reads vs plain ones) and in
    /// what they do with the result.
    /// </summary>
    public static class AuiCompiler
    {
        public static AuiCompileResult Compile(string text, string filePath, AuiCompileOptions opt)
        {
            if (opt == null) opt = new AuiCompileOptions();
            var r = new AuiCompileResult { FilePath = filePath, SourceText = text };
            string stem = Path.GetFileNameWithoutExtension(filePath);
            r.Doc = AuiParser.Parse(text, filePath);
            r.Diagnostics = new AuiDiagnosticBag(filePath);
            r.Diagnostics.AddRange(r.Doc.Diagnostics);
            opt.PhaseCompleted?.Invoke("parse");

            // ---- sheets in tier order
            if (opt.Theme != null) r.Sheets.Add(opt.Theme);
            r.Sheets.Add(AuiUtilityClasses.Sheet());
            string dir = Path.GetDirectoryName(filePath) ?? "";
            bool linked = false;
            foreach (AuiLink link in r.Doc.Links)
            {
                if (string.IsNullOrEmpty(link.Href)) continue; // parser already reports the missing href
                string p = Path.GetFullPath(Path.Combine(dir, link.Href));
                if(opt.AuthoringOnly) r.Dependencies.Add(p);
                string content = Read(opt, p);
                if (content == null)
                {
                    r.Diagnostics.Error(AuiCodes.StylesheetNotFound, "Stylesheet '" + link.Href + "' not found.", link.Line, link.Column, link.Href.Length + 6);
                    continue;
                }
                if(!opt.AuthoringOnly) r.Dependencies.Add(p);
                AuiStyleSheet s = AuiStyleParser.Parse(content, p, AuiStyleTier.Linked);
                r.Diagnostics.AddRange(s.Diagnostics);
                r.Sheets.Add(s);
                linked = true;
            }
            if (!linked)
            {
                string sibling = Path.Combine(dir, stem + ".auis");
                if(opt.AuthoringOnly) r.Dependencies.Add(Path.GetFullPath(sibling));
                string content = Read(opt, sibling);
                if (content != null)
                {
                    if(!opt.AuthoringOnly) r.Dependencies.Add(Path.GetFullPath(sibling));
                    AuiStyleSheet s = AuiStyleParser.Parse(content, sibling, AuiStyleTier.Linked);
                    r.Diagnostics.AddRange(s.Diagnostics);
                    r.Sheets.Add(s);
                }
            }
            foreach (AuiStyleBlock b in r.Doc.Styles)
            {
                AuiStyleSheet s = AuiStyleParser.Parse(b.Text, filePath, AuiStyleTier.Inline, b.Line, b.Column);
                r.Diagnostics.AddRange(s.Diagnostics);
                r.Sheets.Add(s);
            }

            opt.PhaseCompleted?.Invoke("stylesheets");

            // ---- cascade, semantics, keys
            // Inline components become ordinary elements before anything looks at the tree;
            // pools and slots become templates.
            AuiTemplateExpander.Expand(r.Doc, r.Diagnostics);
            if (!opt.AuthoringOnly) AuiPoolSynthesizer.Synthesize(r.Doc, r.Diagnostics);
            opt.PhaseCompleted?.Invoke("expand");
            var resolver = new AuiStyleResolver(r.Sheets);
            r.Styles = resolver.Resolve(r.Doc, r.Diagnostics, opt.AuthoringOnly);
            ApplyIconSizes(r);
            opt.PhaseCompleted?.Invoke("cascade");
            r.Info = AuiAnalyzer.Analyze(r.Doc, new AuiAnalysisContext { AuthoringOnly = opt.AuthoringOnly, FileStem = stem, ViewExists = opt.ViewExists, IconExists = opt.IconExists, ChildInfo = opt.ChildInfo, InlineStyle = a => resolver.InlineRule(a,r.Doc.File) }, r.Diagnostics);
            if (opt.Lang != null) opt.Lang.Check(r.Info, r.Diagnostics);
            if (r.Doc.Root == null) return r;
            AuiSdfStyle.Validate(r,opt.AuthoringOnly);
            if (opt.AuthoringOnly)
            {
                NativeAuthoring.Validate(r);
                opt.PhaseCompleted?.Invoke("analyze_validate");
                if (!opt.DeferAuthoringLayout)
                    CompleteAuthoringLayout(r,opt.Measurer,opt.ImageSize);
                opt.PhaseCompleted?.Invoke("layout");
                r.GeneratedSource = "// Editor-only authoring: no generated runtime code.\n";
                return r;
            }

            NativeTooltip.Resolve(r,r.Doc.Root.Get("backend")!="native",true);
            ValidateRuntimePopups(r);
            ValidateRuntimeVisibilityMotion(r);
            opt.PhaseCompleted?.Invoke("analyze_validate");
            // ---- indices, layout, code
            r.Map = AuiIndexMap.Build(r.Doc, r.Info, r.Styles);
            r.Rules = AuiRuleTable.Build(resolver, r.Doc, r.Map, r.Diagnostics, r.Styles);
            opt.PhaseCompleted?.Invoke("indices_rules");
            var lctx = new AuiLayoutContext
            {
                Measurer = opt.RuntimeMeasurer?.Invoke(r) ?? opt.Measurer ?? new AuiApproxTextMeasurer(),
                Translations = opt.Lang != null ? (System.Func<string, IEnumerable<string>>)(k => opt.Lang.AllTranslations(k)) : null,
                ImageSize = opt.ImageSize,
                BoundTextSample = opt.BoundTextSample,
                ChildInfo = opt.ChildInfo,
                LanguageCount = opt.Lang != null ? opt.Lang.LanguageCount : 0,
                TranslationAt = opt.Lang != null ? (System.Func<string, int, string>)((k, l) => opt.Lang.IndexOfKey(k) < 0 ? null : opt.Lang.GetWithFallback(l, k)) : null,
            };
            r.Layout = new AuiLayoutSolver(r.Doc, r.Styles, r.Info, lctx, r.Diagnostics).Solve();
            opt.PhaseCompleted?.Invoke("layout");

            // ONE CODEGEN PASS. The header carries a hash of the SOURCE ONLY: the prefab stamp
            // (r.Hash) also covers layout and styles, and putting that in the header would rewrite
            // Foo.g.cs, and so force a script reload, for a change that only moves a rectangle.
            // The text is emitted once with an empty hash and the header line patched afterwards.
            var cg = new AuiCodegenContext { Hash = "", ChildInfo = opt.ChildInfo, ClassNames = r.Rules.ClassNames, Target = opt.RuntimeTarget };
            string unhashed = AuiCodegen.Emit(r.Info, r.Map, cg, r.Diagnostics);
            r.Hash = ComputeHash(r, unhashed);
            r.GeneratedSource = AuiCodegen.WithHeaderHash(unhashed, Sha1(unhashed));
            opt.PhaseCompleted?.Invoke("codegen_hash");
            return r;
        }

        /// <summary>Finish a deferred editor-only baked compile without parsing, resolving
        /// or analyzing a second time. Diagnostics from the final solve are appended once.
        /// A native-flow view deliberately has no baked geometry.</summary>
        public static void CompleteAuthoringLayout(AuiCompileResult r,IAuiTextMeasurer measurer=null,AuiImageSizeLookup imageSize=null)
        {
            if (r==null||r.HasErrors||r.Doc?.Root==null||r.Doc.Root.Get("backend")!="baked"||r.Layout!=null)return;
            r.Layout=new AuiLayoutSolver(r.Doc,r.Styles,r.Info,new AuiLayoutContext
                { Measurer=measurer??new AuiApproxTextMeasurer(),ImageSize=imageSize },r.Diagnostics).Solve();
        }

        /// <summary>
        /// &lt;icon size="40"&gt; BEATS A SHEET THAT SIZES ICONS. The attribute sits on the element, so it is more
        /// specific than any rule, and the default theme sizes every icon (icon { width: 18; height: 18 }):
        /// an explicit width wins over an element's intrinsic size everywhere in the solver, which made
        /// size= a no-op in any themed view. Rewriting the resolved value, rather than teaching each reader
        /// about icons, keeps the Core solver, the baked runtime tables and the prefab builder in agreement
        /// for free: they all read this object.
        ///
        /// Only where the sheet set a fixed width or height. An icon the sheet leaves unsized keeps size= as
        /// its intrinsic size, so align: stretch still widens its box as before; a percentage is left alone.
        /// </summary>
        private static void ApplyIconSizes(AuiCompileResult r)
        {
            if (r.Doc == null || r.Styles == null) return;
            foreach (AuiNode n in r.Doc.Nodes)
            {
                float size;
                if (n.Tag != "icon" || n.Index < 0 || n.Index >= r.Styles.Length || r.Styles[n.Index] == null) continue;
                if (!AuiNum.TryParse(n.Get("size") ?? "", out size) || size <= 0) continue;
                AuiResolvedStyle s = r.Styles[n.Index];
                // An inline style="width: .." is the author being even more specific than size=; leave it.
                string[] inline = (n.Get("style") ?? "").Split(';');
                foreach (string prop in new[] { "width", "height" })
                {
                    AuiLength l = s.Length(prop);
                    if (!l.IsSet || l.IsAuto || l.IsPercent) continue;
                    bool inlined = false;
                    // The declaration's own name, so max-width / min-width do not count as width.
                    foreach (string decl in inline)
                    {
                        int colon = decl.IndexOf(':');
                        if (colon > 0 && decl.Substring(0, colon).Trim() == prop) inlined = true;
                    }
                    if (!inlined) s.Values[prop] = AuiNum.Fmt(size);
                }
            }
        }

        private static string Read(AuiCompileOptions opt, string path)
        {
            try
            {
                if (opt.ReadFile != null) return opt.ReadFile(path);
                return File.Exists(path) ? File.ReadAllText(path) : null;
            }
            catch
            {
                return null;
            }
        }

        /// <summary>
        /// Everything that shapes the prefab: generated code, layout rects (including the
        /// per-language rows), resolved styles, key indices, the node tree and the runtime rule
        /// table. The builder skips a prefab whose baked hash matches, so anything it copies onto
        /// the view and is NOT in here silently never reaches the prefab. Two such holes shipped:
        /// a rule that matches no resting element (`.warn { color }` behind a class binding) and a
        /// translation edit that did not change the widest language.
        /// </summary>
        private static string ComputeHash(AuiCompileResult r, string generated)
        {
            using var sb = new HashInput();
            sb.Append(generated);
            foreach (AuiLayoutNode ln in r.Layout)
            {
                sb.Append(ln.Local.ToString()).Append(ln.AnchorFill ? "F" : "").Append(ln.ContentSized ? "C" : "").Append(ln.Hidden ? "H" : "").Append(ln.OutOfFlow ? "A" : "").Append('|');
                if (ln.Instances != null) foreach (AuiRect i in ln.Instances) sb.Append(i.ToString());
                if (ln.LangW != null) foreach (float f in ln.LangW) sb.Append(f.ToString("R", System.Globalization.CultureInfo.InvariantCulture)).Append(',');
                if (ln.LangH != null) foreach (float f in ln.LangH) sb.Append(f.ToString("R", System.Globalization.CultureInfo.InvariantCulture)).Append(',');
            }
            // The child declaration determines the native layout element, even when
            // the generated controller and initial rectangle have not changed.
            foreach (AuiNestedView child in r.Info.NestedViews)
            {
                if (child.ChildInfo == null) continue;
                sb.Append("#child-layout:").Append(child.Node.Index).Append(':')
                    .Append(child.NativeLayout ? "native" : "baked").Append(':')
                    .Append(AuiNum.Fmt(child.ChildInfo.Width)).Append(':')
                    .Append(AuiNum.Fmt(child.ChildInfo.Height));
            }
            AppendRules(sb, r.Rules);
            // Reuse sorting scratch space rather than allocating several lists per element.
            var keys = new List<string>();
            var states = new List<string>();
            foreach (AuiResolvedStyle s in r.Styles)
            {
                AppendStyleValues(sb,s.Values,keys);
                states.Clear();
                states.AddRange(s.States.Keys);
                states.Sort(string.CompareOrdinal);
                foreach (string st in states)
                {
                    sb.Append(':').Append(st).Append('{');
                    AppendStyleValues(sb,s.States[st],keys);
                    sb.Append('}');
                }
                sb.Append('|');
            }
            foreach (AuiKeyUse k in r.Info.Keys) sb.Append(k.Key).Append(',');
            foreach (AuiNode n in r.Doc.Nodes)
            {
                sb.Append(n.Tag);
                foreach (AuiAttribute a in n.Attributes) sb.Append(' ').Append(a.Name).Append('=').Append(a.Value);
                sb.Append('>').Append(n.Text).Append('|');
            }
            return sb.Finish();
        }

        private static void AppendStyleValues(HashInput sb,Dictionary<string,string> values,List<string> keys)
        {
            keys.Clear();
            keys.AddRange(values.Keys);
            keys.Sort(string.CompareOrdinal);
            foreach(string k in keys)sb.Append(k).Append('=').Append(values[k]).Append(';');
        }

        private static void AppendRules(HashInput sb, AuiRuleTable t)
        {
            if (t == null) return;
            sb.Append("#rules");
            AppendInts(sb, t.RuleTag); AppendInts(sb, t.RuleClass); AppendInts(sb, t.RuleStar); AppendInts(sb, t.RuleNode); AppendInts(sb, t.RuleState);
            AppendInts(sb, t.RuleDeclStart); AppendInts(sb, t.RuleDeclCount);
            AppendInts(sb, t.DeclProp); AppendInts(sb, t.DeclRef);
            if (t.DeclValue != null) foreach (float f in t.DeclValue) sb.Append(f.ToString("R", System.Globalization.CultureInfo.InvariantCulture)).Append(',');
            AppendStrings(sb, t.DeclTemplate);
            AppendStrings(sb, t.RefNames); AppendInts(sb, t.RefKind);
            AppendInts(sb, t.TsStart); AppendInts(sb, t.TsCount); AppendInts(sb, t.TsProp); AppendInts(sb, t.TsEase);
            if (t.TsDur != null) foreach (float f in t.TsDur) sb.Append(f.ToString("R", System.Globalization.CultureInfo.InvariantCulture)).Append(',');
            AppendStrings(sb, t.VarNames); AppendStrings(sb, t.VarValues);
            AppendStrings(sb, t.ClassNames); AppendStrings(sb, t.StarNames); AppendStrings(sb, t.TagNames);
            AppendInts(sb, t.ElemTag); AppendInts(sb, t.ElemNode); AppendInts(sb, t.ElemClass0); AppendInts(sb, t.ElemClass1); AppendInts(sb, t.ElemClassSlots); AppendInts(sb, t.ElemStar);
            AppendInts(sb, t.InheritedProps);
        }

        private static void AppendInts(HashInput sb, int[] a)
        {
            sb.Append('[');
            if (a != null) foreach (int i in a) sb.Append(i).Append(',');
            sb.Append(']');
        }

        private static void AppendStrings(HashInput sb, string[] a)
        {
            sb.Append('[');
            if (a != null) foreach (string s in a) sb.Append(s).Append('');
            sb.Append(']');
        }

        // Typed runtime popups reuse the modal stack, not an additional presentation driver.
        private static void ValidateRuntimePopups(AuiCompileResult r)
        {
            foreach (AuiModalInfo m in r.Info.Modals)
            {
                AuiNode n = m.Node;
                bool hasOptions = n.HasAttribute("modal-presentation") || n.HasAttribute("popup-side") ||
                    n.HasAttribute("popup-gap") || n.HasAttribute("modal-fit") || n.HasAttribute("modal-margin") ||
                    n.HasAttribute("popup-align") || n.HasAttribute("popup-flip") || n.HasAttribute("modal-dim");
                if (!hasOptions) continue;
                string error = null;
                if (r.Doc.Root.Get("backend") != "native" || !NativeModal.Popup(m) || !NativeModal.Anchored(m) || NativeModal.Side(m) < 0)
                    error = "Typed runtime popup placement requires native layout, modal-presentation=popup and popup-side below/above/left/right.";
                else if (n.Get("modal-fit", "fixed") != "fixed")
                    error = "Typed runtime popups currently retain their fixed size; modal-fit=viewport is not supported.";
                else if (!PopupRange(n, "popup-gap", 6, 128) || !PopupRange(n, "modal-margin", 0, 128) || !PopupRange(n, "modal-dim", 0, 1) ||
                    (n.Get("popup-align", "center") != "center" && n.Get("popup-align") != "start" && n.Get("popup-align") != "end") ||
                    (n.Get("popup-flip", "true") != "true" && n.Get("popup-flip", "true") != "false"))
                    error = "Invalid popup gap, margin, dim, alignment or flip option.";
                else if (m.StartOpen || m.Binding != null && (m.Binding.IsItem || m.Binding.Default == "true"))
                    error = "A trigger-relative popup must start closed.";
                else if (r.Styles[n.Index].Anchor != "center" || !NativeAuthoring.Fixed(r.Styles[n.Index].Width) ||
                    !NativeAuthoring.Fixed(r.Styles[n.Index].Height) || r.Styles[n.Index].Width.Value <= 0 || r.Styles[n.Index].Height.Value <= 0 ||
                    (n.Get("show") ?? r.Styles[n.Index].Show) == "fade-slide")
                    error = "A typed runtime popup needs anchor:center, positive fixed dimensions and a non-sliding modal show transition.";
                else
                {
                    int openers = 0;
                    AuiModalInfo parent = null;
                    foreach (AuiNode button in r.Doc.Nodes)
                    {
                        if (button.Get("open-modal") != m.Id) continue;
                        AuiModalInfo owner = RuntimePopupParent(r, button);
                        if (openers == 0) parent = owner;
                        else if (owner != parent) error = "All popup openers must belong to the same modal branch.";
                        openers++;
                        var repeat = r.Info.RepeatContaining(button);
                        if (button.Tag != "button" || repeat != null && repeat.IsTemplate || owner == m ||
                            button.HasAttribute("hidden") || button.HasAttribute("keep"))
                            error = "Use fixed or repeat-row child buttons as popup openers, not pooled templates or a popup's own contents.";
                    }
                    if (openers == 0) error = "A typed runtime popup needs at least one open-modal button.";
                    // Reject cycles even if a branch would be unreachable from the root.
                    var visited = new System.Collections.Generic.HashSet<AuiModalInfo>();
                    for (AuiModalInfo ancestor = m; ancestor != null; ancestor = RuntimePopupParent(r, ancestor))
                        if (!visited.Add(ancestor)) { error = "Cyclic runtime popup ownership."; break; }
                    if (parent != null && parent.Binding != null)
                        foreach (AuiModalInfo other in r.Info.Modals)
                            if (other != parent && other.Binding == parent.Binding) error = "A popup parent needs its own modal visibility binding.";
                    if (m.Binding != null)
                        foreach (AuiModalInfo other in r.Info.Modals)
                            if (other != m && other.Binding == m.Binding) error = "A typed popup needs its own modal visibility binding.";
                }
                if (error != null) r.Diagnostics.Error(AuiCodes.BadAttributeValue, error, n.Line, n.Column, n.Tag.Length + 1);
            }
        }

        // The nearest view-level modal containing an opener is its logical parent,
        // even though modal surfaces are siblings in the rendered hierarchy.
        private static AuiModalInfo RuntimePopupParent(AuiCompileResult r, AuiNode opener)
        {
            for (AuiNode p = opener.Parent; p != null; p = p.Parent)
                foreach (AuiModalInfo modal in r.Info.Modals)
                    if (modal.Node == p) return modal;
            return null;
        }

        private static AuiModalInfo RuntimePopupParent(AuiCompileResult r, AuiModalInfo modal)
        {
            if (!NativeModal.Popup(modal) || !NativeModal.Anchored(modal)) return null;
            foreach (AuiNode n in r.Doc.Nodes)
                if (n.Get("open-modal") == modal.Id) return RuntimePopupParent(r, n);
            return null;
        }

        // The runtime uses Unity's native layout measurement and the existing
        // flow visibility API. Restrict height tracks to simple flow items so
        // an animated LayoutElement cannot fight a separate sizing owner.
        private static void ValidateRuntimeVisibilityMotion(AuiCompileResult r)
        {
            var timed = new System.Collections.Generic.HashSet<AuiBinding>();
            foreach (AuiNode n in r.Doc.Nodes)
            {
                bool notice = n.Get("notice") == "true";
                float duration = notice ? NativeNotice.Seconds(n, "notice-duration") : NativeDisclosure.Duration(n);
                float timeout = notice ? NativeNotice.Seconds(n, "notice-timeout") : 0;
                if (duration <= 0 && timeout <= 0) continue;
                AuiNode body = notice ? n : NativeDisclosure.Body(r, n);
                if (body == null || body.Parent == null) continue;
                var s = r.Styles[body.Index]; var parent = r.Styles[body.Parent.Index];
                string error = null;
                if (duration > 0 && (s.IsDisplayNone || s.IsAbsolute || s.Anchor != "none" || s.Has("opacity") ||
                    NativeMotion.UsesMotion(body) || NativeLifecycle.Uses(body, s)))
                    error = "Animated visibility owns body opacity and requires an ordinary visible flow panel.";
                if (!notice && duration > 0 &&
                    (parent.IsRow || parent.Wrap || parent.Align != "stretch" || parent.Justify != "start" ||
                    s.Grow != 0 || s.Height.IsPercent || s.Width.IsPercent || s.Has("margin") || s.Has("shrink") ||
                    s.Has("max-height") || NativeAuthoring.NeedsFlowSlot(s) || NativeAuthoring.PercentFlowHost(r, body.Parent) ||
                    body.Get("clip") != "true"))
                    error = "Animated disclosure needs clip=true on an ordinary body in a vertical stretch/start section without margins, grow or competing height constraints.";
                if (notice && timeout > 0)
                {
                    string token = n.Get("if");
                    if (token != null && token.StartsWith("{") && token.EndsWith("}"))
                    {
                        AuiBinding b = r.Info.FindBinding(token.Substring(1, token.Length - 2), null);
                        if (b != null && !timed.Add(b)) error = "Each timed notice needs a distinct timeout-owned boolean binding.";
                    }
                }
                if (error != null) r.Diagnostics.Error(AuiCodes.BadAttributeValue, error, n.Line, n.Column, n.Tag.Length + 1);
            }
        }

        private static bool PopupRange(AuiNode n, string key, float fallback, float max)
        {
            string value = n.Get(key);
            if (value == null) return fallback >= 0 && fallback <= max;
            return AuiNum.TryParse(value, out var number) && number >= 0 && number <= max;
        }

        public static string Sha1(string s)
        {
            if(s.Length>=HashInput.ChunkSize)
            {
                using var input=new HashInput();
                input.Append(s);
                return input.Finish();
            }
            using (var sha = System.Security.Cryptography.SHA1.Create())
                return Hex(sha.ComputeHash(Encoding.UTF8.GetBytes(s)));
        }

        private static string Hex(byte[] h)
        {
            var sb=new StringBuilder(40);
            for(int i=0;i<h.Length;i++)sb.Append(h[i].ToString("x2"));
            return sb.ToString();
        }

        // Feed the exact historical UTF-8 byte stream to SHA-1 in bounded chunks.
        // The encoder carries surrogate pairs across chunk boundaries. This
        // avoids materializing a large composite prefab fingerprint as both a
        // UTF-16 string and a second full UTF-8 byte array. The serialization,
        // delimiters, culture and signature format above are unchanged.
        private sealed class HashInput : System.IDisposable
        {
            public const int ChunkSize=4096;
            private readonly System.Security.Cryptography.SHA1 sha=System.Security.Cryptography.SHA1.Create();
            private readonly Encoder encoder=Encoding.UTF8.GetEncoder();
            private readonly char[] chars=new char[ChunkSize];
            private readonly byte[] bytes=new byte[Encoding.UTF8.GetMaxByteCount(ChunkSize)];
            private readonly StringBuilder pending=new StringBuilder(ChunkSize);

            private void Feed(int count,bool final=false)
            {
                int used=encoder.GetBytes(chars,0,count,bytes,0,final);
                if(used!=0)sha.TransformBlock(bytes,0,used,bytes,0);
            }

            private void Flush()
            {
                for(int at=0;at<pending.Length;at+=ChunkSize)
                {
                    int count=System.Math.Min(ChunkSize,pending.Length-at);
                    pending.CopyTo(at,chars,0,count);
                    Feed(count);
                }
                pending.Clear();
            }

            public HashInput Append(string value)
            {
                if(string.IsNullOrEmpty(value))return this;
                if(value.Length>=ChunkSize)
                {
                    Flush();
                    for(int at=0;at<value.Length;at+=ChunkSize)
                    {
                        int count=System.Math.Min(ChunkSize,value.Length-at);
                        value.CopyTo(at,chars,0,count);
                        Feed(count);
                    }
                }
                else
                {
                    if(pending.Length+value.Length>ChunkSize)Flush();
                    pending.Append(value);
                }
                return this;
            }

            public HashInput Append(char value)
            {
                if(pending.Length>=ChunkSize)Flush();
                pending.Append(value);
                return this;
            }

            public HashInput Append(int value)
            {
                // Preserve StringBuilder's original integer formatting.
                if(pending.Length>=ChunkSize)Flush();
                pending.Append(value);
                return this;
            }

            public string Finish()
            {
                Flush();
                Feed(0,true);
                sha.TransformFinalBlock(bytes,0,0);
                return Hex(sha.Hash);
            }

            public void Dispose()=>sha.Dispose();
        }
    }
}
