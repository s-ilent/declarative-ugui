using System.Collections.Generic;
using System.Text;

namespace Armagan.AUI.Core
{
    /// <summary>
    /// Runs the cascade for every element of a document. Inputs are the sheets in tier order
    /// (theme, linked, inline); the element's own style="" attribute is read here. Output is
    /// one <see cref="AuiResolvedStyle"/> per node, indexed by <c>node.Index</c>.
    ///
    /// Rules of the cascade, in the order they are applied:
    ///   1. tier (theme &lt; linked &lt; inline &lt; attribute)
    ///   2. specificity (tag 1, class 2, tag.class 3; +10 for a state)
    ///   3. source order (later wins)
    /// Variables are collected from every :root in tier order and substituted before values are
    /// typed. Only color, font*, icon-color, text-align and line-height inherit.
    /// </summary>
    public sealed class AuiStyleResolver
    {
        private readonly List<AuiStyleSheet> _sheets = new List<AuiStyleSheet>();
        private readonly Dictionary<string, AuiVariable> _vars = new Dictionary<string, AuiVariable>();
        private readonly HashSet<AuiDeclaration> _reported = new HashSet<AuiDeclaration>();
        private readonly List<AuiStyleRule> _rules = new List<AuiStyleRule>();
        private readonly HashSet<string> _usedClasses = new HashSet<string>();
        // These caches belong to one resolution and its subsequent runtime table
        // lowering. Never share resolved element dictionaries or cache errors
        // (their source positions and state restrictions remain per declaration).
        private readonly Dictionary<(string property,string raw),string> _validValues =
            new Dictionary<(string,string),string>();
        private readonly Dictionary<string,List<Candidate>> _classRules = new Dictionary<string,List<Candidate>>();
        private readonly Dictionary<string,List<Candidate>> _tagRules = new Dictionary<string,List<Candidate>>();
        private readonly List<Candidate> _universalRules = new List<Candidate>();
        private readonly Dictionary<(string tag,string classes),MatchSet> _matches =
            new Dictionary<(string,string),MatchSet>();
        private readonly List<string> _inherited = new List<string>();
        private readonly Dictionary<(AuiAttribute attribute,string file,string value,int line,int column),AuiStyleRule> _inlineRules =
            new Dictionary<(AuiAttribute,string,string,int,int),AuiStyleRule>();

        // A parsed attribute carries its original positions and diagnostics.
        // Reuse it in analysis and table lowering, without re-reporting errors.
        internal AuiStyleRule InlineRule(AuiAttribute attribute,string file)
        {
            var key=(attribute,file,attribute.Value,attribute.ValueLine,attribute.ValueColumn);
            if(!_inlineRules.TryGetValue(key,out var rule))
            {
                rule=AuiStyleParser.ParseDeclarations(attribute.Value,file,attribute.ValueLine,attribute.ValueColumn,null);
                _inlineRules.Add(key,rule);
            }
            return rule;
        }

        public AuiStyleResolver(IEnumerable<AuiStyleSheet> sheetsInTierOrder)
        {
            int order = 0;
            foreach (AuiStyleSheet s in sheetsInTierOrder)
            {
                if (s == null) continue;
                _sheets.Add(s);
                foreach (AuiVariable v in s.Variables) _vars[v.Name] = v;
                foreach (AuiStyleRule r in s.Rules)
                {
                    r.Order = order++;
                    _rules.Add(r);
                }
            }
        }

        public IEnumerable<AuiVariable> Variables
        {
            get { return _vars.Values; }
        }

        /// <summary>Every sheet rule in cascade input order (Order assigned), for the runtime rule table.</summary>
        public IEnumerable<AuiStyleRule> Rules
        {
            get { return _rules; }
        }

        /// <summary>Classes that appear literally in a class attribute of the resolved document.</summary>
        public HashSet<string> UsedClasses
        {
            get { return _usedClasses; }
        }

        /// <summary>Substitute variables and validate one declaration without reporting (its problems were reported by Resolve). False = unusable.</summary>
        public bool TryResolveValue(AuiDeclaration decl, out string value)
        {
            value = null;
            AuiPropDef def = AuiSchema.FindProp(decl.Property);
            if (def == null || IsBoundValue(decl.Value)) return false;
            return TryValidatedValue(def,decl,null,"",out value);
        }

        public AuiVariable FindVariable(string name)
        {
            AuiVariable v;
            return _vars.TryGetValue(name, out v) ? v : null;
        }

        /// <summary>Every class any sheet defines (for completion and unknown-class checks).</summary>
        public HashSet<string> DefinedClasses()
        {
            var set = new HashSet<string>();
            foreach (AuiStyleSheet s in _sheets) foreach (string c in s.ClassNames()) set.Add(c);
            return set;
        }

        public AuiResolvedStyle[] Resolve(AuiMarkupDocument doc, AuiDiagnosticBag diagnostics, bool authoringOnly = false)
        {
            _reported.Clear();
            _usedClasses.Clear();
            _validValues.Clear();
            _matches.Clear();
            _inlineRules.Clear();
            BuildIndex();
            _inherited.Clear();
            foreach(var p in AuiSchema.Props) if(p.Inherited) _inherited.Add(p.Name);
            var result = new AuiResolvedStyle[doc.Nodes.Count];
            for (int i = 0; i < doc.Nodes.Count; i++)
            {
                AuiNode n = doc.Nodes[i];
                AuiResolvedStyle parent = n.Parent != null ? result[n.Parent.Index] : null;
                result[i] = ResolveNode(n, parent, doc, diagnostics, authoringOnly);
            }
            ReportClassUsage(doc, diagnostics, authoringOnly);
            return result;
        }

        private struct Candidate
        {
            public AuiStyleRule Rule;
            public AuiSelector Selector;
            public int Tier, Sequence;
        }

        private sealed class MatchSet
        {
            public readonly List<Candidate> Normal = new List<Candidate>();
            public readonly Dictionary<string,List<Candidate>> States = new Dictionary<string,List<Candidate>>();
            public readonly List<Candidate> Backdrop = new List<Candidate>();
        }

        private static string NormalizeTag(string tag) => tag=="div"?"panel":tag;

        private static void AddBucket(Dictionary<string,List<Candidate>> buckets,string key,Candidate candidate)
        {
            if(!buckets.TryGetValue(key,out var bucket)) buckets[key]=bucket=new List<Candidate>();
            bucket.Add(candidate);
        }

        private void BuildIndex()
        {
            _classRules.Clear();_tagRules.Clear();_universalRules.Clear();
            int sequence=0;
            foreach(var rule in _rules)
                foreach(var selector in rule.Selectors)
                {
                    // Pseudo-element matches use the same element selector, but
                    // must never contribute to the host's normal/state cascade.
                    if(selector.Pseudo!=null?selector.Pseudo!="backdrop":selector.IsRoot) continue;
                    var candidate=new Candidate { Rule=rule,Selector=selector,Tier=(int)rule.Sheet.Tier,Sequence=sequence++ };
                    if(selector.Class!=null) AddBucket(_classRules,selector.Class,candidate);
                    else if(selector.Tag!=null) AddBucket(_tagRules,NormalizeTag(selector.Tag),candidate);
                    else _universalRules.Add(candidate);
                }
        }

        private static int Compare(Candidate a, Candidate b)
        {
            if (a.Tier != b.Tier) return a.Tier.CompareTo(b.Tier);
            int sa = a.Selector.Specificity, sb = b.Selector.Specificity;
            if (sa != sb) return sa.CompareTo(sb);
            int order=a.Rule.Order.CompareTo(b.Rule.Order);
            return order!=0?order:a.Sequence.CompareTo(b.Sequence);
        }

        private MatchSet Match(AuiNode node)
        {
            var key=(NormalizeTag(node.Tag),node.Get("class")??"");
            if(_matches.TryGetValue(key,out var cached))return cached;
            string[] classes=node.Classes;
            foreach(string c in classes)_usedClasses.Add(c);
            var candidates=new List<Candidate>(_universalRules);
            if(key.Item1!=null&&_tagRules.TryGetValue(key.Item1,out var tagged))candidates.AddRange(tagged);
            for(int i=0;i<classes.Length;i++)
            {
                // Repeated class tokens do not cause a rule to apply twice.
                bool duplicate=false;
                for(int j=0;j<i;j++)if(classes[j]==classes[i]){duplicate=true;break;}
                if(!duplicate&&_classRules.TryGetValue(classes[i],out var bucket))
                    candidates.AddRange(bucket);
            }
            // Preserve the original source-order discovery of state groups and
            // diagnostics, independently of class token order in the markup.
            candidates.Sort((a,b)=>a.Sequence.CompareTo(b.Sequence));
            var result=new MatchSet();
            foreach(var c in candidates)
            {
                var selector=c.Selector;
                if(!selector.MatchesElement(node.Tag,classes))continue;
                if(selector.Pseudo!=null)
                {
                    if(node.Tag=="modal")result.Backdrop.Add(c);
                }
                else if(selector.State==null)result.Normal.Add(c);
                else
                {
                    if(!result.States.TryGetValue(selector.State,out var list))
                        result.States[selector.State]=list=new List<Candidate>();
                    list.Add(c);
                }
            }
            result.Normal.Sort(Compare);
            foreach(var state in result.States.Values)state.Sort(Compare);
            result.Backdrop.Sort(Compare);
            _matches.Add(key,result);
            return result;
        }

        private AuiResolvedStyle ResolveNode(AuiNode node, AuiResolvedStyle parent, AuiMarkupDocument doc, AuiDiagnosticBag d, bool authoringOnly)
        {
            var rs = new AuiResolvedStyle();
            var matches=Match(node);

            // ---- inherit first, so declared values override
            if (parent != null)
            {
                foreach (string p in _inherited)
                {
                    string v = parent.Get(p);
                    if (v != null) { rs.Values[p] = v; AuiDeclaration src; if (parent.Sources.TryGetValue(p, out src)) rs.Sources[p] = src; }
                }
                // "font" shorthand inherits as a unit; a child that sets only font-size wins over
                // the inherited shorthand through the getters' precedence, and a child that sets
                // the shorthand drops the inherited longhands in ApplyRule.
            }

            // ---- normal state
            foreach (Candidate c in matches.Normal) ApplyRule(c.Rule, rs.Values, rs.Sources, d, false);

            string inline = node.Get("style");
            if (!string.IsNullOrEmpty(inline))
            {
                AuiAttribute a = node.FindAttribute("style");
                AuiStyleRule rule = InlineRule(a,doc.File);
                d.AddRange(rule.Sheet.Diagnostics);
                ApplyRule(rule, rs.Values, rs.Sources, d, false, rs.Bound);
            }

            // ---- states
            // Procedural chrome depends only on the completed normal style,
            // not on each matching state declaration.
            bool procedural=matches.States.Count!=0&&AuiSdfStyle.Uses(rs);
            bool control=procedural&&(node.Tag=="select"||node.Tag=="input");
            foreach (KeyValuePair<string, List<Candidate>> kv in matches.States)
            {
                var values = new Dictionary<string, string>();
                var sources = new Dictionary<string, AuiDeclaration>();
                foreach (Candidate c in kv.Value)
                    ApplyRule(c.Rule, values, sources, d, true, proceduralStates:authoringOnly,
                        omitLegacyBorder:control&&c.Tier==(int)AuiStyleTier.Theme,
                        proceduralThemeTint:procedural&&c.Tier==(int)AuiStyleTier.Theme);
                if (values.Count > 0) rs.States[kv.Key] = values;
            }

            // ---- modal::backdrop: the scrim's own cascade (no inheritance, no states)
            if (node.Tag == "modal")
            {
                rs.Backdrop = new AuiResolvedStyle();
                foreach (Candidate c in matches.Backdrop) ApplyRule(c.Rule, rs.Backdrop.Values, rs.Backdrop.Sources, d, false);
            }

            return rs;
        }

        /// <summary>A style value made of {binding} tokens (style="width: {w}").</summary>
        public static bool IsBoundValue(string v)
        {
            return v != null && v.IndexOf('{') >= 0;
        }

        /// <summary>
        /// Check a bound value: every whitespace-separated token must be a {binding}; Number,
        /// Length, Color, Background, Enum and Font-size take one, Offset two, Box one to four.
        /// Returns null when fine, else the error text.
        /// </summary>
        public static string CheckBoundValue(AuiPropDef def, string v)
        {
            string[] toks = v.Split(new[] { ' ', '\t' }, System.StringSplitOptions.RemoveEmptyEntries);
            foreach (string t in toks)
            {
                if (!AuiAnalyzer.IsBindingValue(t) || !AuiSchema.IsIdentifier(AuiAnalyzer.BindingName(t)))
                    return "a bound value is made of {binding} tokens only (no literal parts): '" + v + "'";
            }
            switch (def.Kind)
            {
                case AuiPropKind.Offset: return toks.Length == 2 ? null : "offset takes two bindings: {x} {y}";
                case AuiPropKind.Box: return toks.Length >= 1 && toks.Length <= 4 ? null : "padding/margin take one to four bindings";
                case AuiPropKind.Transition: case AuiPropKind.Font: case AuiPropKind.FontWeight:
                    return "'" + def.Name + "' cannot be bound";
            }
            if (def.BakeOnly) return "'" + def.Name + "' is applied at bake only and cannot be bound";
            return toks.Length == 1 ? null : "'" + def.Name + "' takes one binding";
        }

        private void ApplyRule(AuiStyleRule rule, Dictionary<string, string> values, Dictionary<string, AuiDeclaration> sources, AuiDiagnosticBag d, bool isState, Dictionary<string, string> bound = null, bool proceduralStates = false, bool omitLegacyBorder = false, bool proceduralThemeTint=false)
        {
            foreach (AuiDeclaration decl in rule.Declarations)
            {
                AuiPropDef def = AuiSchema.FindProp(decl.Property);
                if (def == null) continue; // already reported by the parser
                if (omitLegacyBorder && decl.Property=="border") continue; // procedural fields have no legacy border Image
                if (isState && !def.Animatable && !(proceduralStates && AuiSdfMorph.IsProperty(def.Name)))
                {
                    Report(decl, d, AuiCodes.NonAnimatableTransition, "'" + decl.Property + "' cannot change in a state rule; states may change color, background, border, icon-color, opacity, scale and offset.", rule.Sheet.File);
                    continue;
                }
                if (IsBoundValue(decl.Value))
                {
                    // style="prop: {binding}": the bake keeps the property's default; the runtime writes the binding.
                    if (bound == null) { Report(decl, d, AuiCodes.BadBoundValue, "Only a style=\"\" attribute may bind a value; a stylesheet rule cannot.", rule.Sheet.File); continue; }
                    string err = CheckBoundValue(def, decl.Value);
                    if (err != null) { Report(decl, d, AuiCodes.BadBoundValue, err + ".", rule.Sheet.File); continue; }
                    bound[decl.Property] = decl.Value;
                    sources[decl.Property] = decl;
                    continue;
                }
                if (!TryValidatedValue(def,decl,d,rule.Sheet.File,out string v)) continue;
                // The legacy theme's selected tab uses a rounded sprite. A
                // procedural Image ignores sprite changes in the runtime;
                // resolve its tint alone here so validation and preview agree.
                // Explicit user-authored sprite states still produce an error.
                if(proceduralThemeTint&&decl.Property=="background"&&v.StartsWith("sprite(",System.StringComparison.Ordinal)&&
                    AuiBackground.TryParse(v,out var legacy)&&legacy.Sprite!=null)
                {
                    int end=v.IndexOf(')');
                    if(end>=0){v=v.Substring(end+1).Trim();if(v.Length==0)v="#ffffff";}
                }
                if (decl.Property == "font")
                {
                    // The shorthand resets the longhands, as in CSS: a later (or more specific)
                    // `font: 500 18` must beat an earlier or inherited `font-size: 15`. The
                    // getters prefer the longhand when both are present, so without this the
                    // shorthand could never win. Mirrored in the Udon cascade (AuiView.Styles.cs ResolveElem).
                    values.Remove("font-size"); sources.Remove("font-size");
                    values.Remove("font-weight"); sources.Remove("font-weight");
                }
                values[decl.Property] = v;
                sources[decl.Property] = decl;
            }
        }

        private bool TryValidatedValue(AuiPropDef def,AuiDeclaration decl,AuiDiagnosticBag d,string file,out string value)
        {
            var key=(decl.Property,decl.Value);
            if(_validValues.TryGetValue(key,out value))return true;
            string v=Substitute(decl,d,file);
            if(v==null||!Validate(def,v,decl,d,file)){value=null;return false;}
            _validValues.Add(key,v);
            value=v;
            return true;
        }

        private void Report(AuiDeclaration decl, AuiDiagnosticBag d, string code, string message, string file)
        {
            // Quiet rule-table queries must not consume a diagnostic or clone
            // the entire set of previously reported declarations.
            if (d==null||!_reported.Add(decl)) return;
            // Diagnostics for a sheet belong to that sheet's file, not the view being resolved.
            d.Items.Add(new AuiDiagnostic(AuiSeverity.Error, code, message, file, decl.Line, decl.Column, decl.Property.Length));
        }

        /// <summary>
        /// Replace var(--x) and var(--x, fallback); null when a variable is undefined. The closing
        /// paren is the one that MATCHES, not the first one after "var(" (a fallback such as
        /// rgba(0,0,0,1) has its own), and the replacement is spliced back into the text and
        /// rescanned, so a fallback that is itself a var() resolves too. Same loop as
        /// AuiRuleTable.Substitute and the Udon SubstituteVars.
        /// </summary>
        private string Substitute(AuiDeclaration decl, AuiDiagnosticBag d, string file)
        {
            string v = decl.Value;
            int guard = 0;
            while (true)
            {
                int at = v.IndexOf("var(", System.StringComparison.Ordinal);
                if (at < 0) break;
                int close = AuiRuleTable.MatchingParen(v, at + 3);
                if (close < 0)
                {
                    Report(decl, d, AuiCodes.BadStyleValue, "Unterminated var() in '" + decl.Property + "'.", file);
                    return null;
                }
                string inner = v.Substring(at + 4, close - at - 4);
                string name = inner, fallback = null;
                int comma = inner.IndexOf(',');
                if (comma >= 0) { name = inner.Substring(0, comma).Trim(); fallback = inner.Substring(comma + 1).Trim(); }
                name = name.Trim();
                string rep;
                AuiVariable var;
                if (_vars.TryGetValue(name, out var)) rep = var.Value;
                else if (fallback != null) rep = fallback;
                else
                {
                    var names = new List<string>(_vars.Keys);
                    string hint = AuiSchema.Suggest(name, names);
                    Report(decl, d, AuiCodes.UndefinedVariable, "Undefined variable '" + name + "'." + (hint != null ? " Did you mean '" + hint + "'?" : ""), file);
                    return null;
                }
                v = v.Substring(0, at) + rep + v.Substring(close + 1);
                if (++guard > 64)
                {
                    Report(decl, d, AuiCodes.BadStyleValue, "var() in '" + decl.Property + "' does not resolve (circular or too deeply nested).", file);
                    return null;
                }
            }
            return v;
        }

        private bool Validate(AuiPropDef def, string v, AuiDeclaration decl, AuiDiagnosticBag d, string file)
        {
            string err = null;
            if(!AuiSdfStyle.Valid(def.Name,v))
            {
                Report(decl,d,AuiCodes.BadStyleValue,"Bad procedural style '"+def.Name+"': "+v,file);
                return false;
            }
            switch (def.Kind)
            {
                case AuiPropKind.Length:
                {
                    AuiLength l;
                    if (!AuiLength.TryParse(v, out l)) err = "expected a length (12, 12mm, 50%, auto)";
                    else if (l.IsSet && !l.IsAuto && l.Value < 0 && !AllowsNegative(def.Name))
                    {
                        Report(decl, d, AuiCodes.LayoutNegativeSize, "'" + def.Name + "' cannot be negative (" + v + "). Only top, right, bottom, left, margin and offset may be.", file);
                        return false;
                    }
                    break;
                }
                case AuiPropKind.Box:
                {
                    AuiBox b;
                    if (!AuiBox.TryParse(v, out b)) err = "expected 1 to 4 lengths";
                    else if (def.Name != "margin" && (b.Top < 0 || b.Right < 0 || b.Bottom < 0 || b.Left < 0))
                    {
                        Report(decl, d, AuiCodes.LayoutNegativeSize, "'" + def.Name + "' cannot be negative (" + v + "). Only margin may be.", file);
                        return false;
                    }
                    break;
                }
                case AuiPropKind.Number:
                {
                    float f;
                    if (!AuiNum.TryParse(v, out f)) err = "expected a number";
                    else if (f < 0 && (def.Name == "grow" || def.Name == "opacity" || def.Name == "scale" || def.Name == "line-height")) err = "'" + def.Name + "' cannot be negative";
                    break;
                }
                case AuiPropKind.Color:
                {
                    AuiColor c;
                    if (!AuiColor.TryParse(v, out c))
                        err = v.StartsWith("material(") || v.StartsWith("shader(") || v.StartsWith("sprite(")
                            ? "material(), shader() and sprite() are only valid in background; text is coloured by a plain color"
                            : "expected a color (#RRGGBB, #RRGGBBAA, rgba(), transparent)";
                    break;
                }
                case AuiPropKind.Background: { AuiBackground b; if (!AuiBackground.TryParse(v, out b)) err = "expected none | color | sprite(Name) color | material(Name) color | shader(Name) color | linear-gradient(angledeg, color stop%, ...)"; break; }
                case AuiPropKind.FontWeight: if (AuiNum.ParseWeight(v) == 0) err = "expected regular | medium | semibold | bold | 400..700"; break;
                case AuiPropKind.Font:
                {
                    string[] parts = v.Split(new[] { ' ' }, System.StringSplitOptions.RemoveEmptyEntries);
                    float size;
                    if (parts.Length != 2 || AuiNum.ParseWeight(parts[0]) == 0 || !AuiNum.TryParse(parts[1], out size)) err = "expected 'weight size', e.g. 600 18";
                    break;
                }
                case AuiPropKind.Enum:
                {
                    bool ok = false;
                    foreach (string e in def.EnumValues) if (e == v) { ok = true; break; }
                    if (!ok)
                    {
                        string hint = AuiSchema.Suggest(v, def.EnumValues);
                        err = "expected one of " + string.Join(" | ", def.EnumValues) + (hint != null ? ". Did you mean '" + hint + "'?" : "");
                    }
                    break;
                }
                case AuiPropKind.Offset:
                {
                    string[] parts = v.Split(new[] { ' ' }, System.StringSplitOptions.RemoveEmptyEntries);
                    float x, y;
                    if (parts.Length != 2 || !AuiNum.TryParse(parts[0], out x) || !AuiNum.TryParse(parts[1], out y)) err = "expected 'x y'";
                    break;
                }
                case AuiPropKind.Transition:
                {
                    if (v == "none") break;
                    foreach (string item in v.Split(','))
                    {
                        AuiTransition t;
                        string e;
                        if (!AuiTransition.TryParse(item, out t, out e)) { err = e; break; }
                        AuiPropDef target = AuiSchema.FindProp(t.Property);
                        if (t.Property != "all" && (target == null || !target.Animatable)) { err = "'" + t.Property + "' is not an animatable property"; break; }
                    }
                    break;
                }
            }
            if (err == null) return true;
            Report(decl, d, AuiCodes.BadStyleValue, "Bad value '" + v + "' for '" + def.Name + "': " + err + ".", file);
            return false;
        }

        private static bool AllowsNegative(string prop)
        {
            return prop == "top" || prop == "right" || prop == "bottom" || prop == "left";
        }

        private void ReportClassUsage(AuiMarkupDocument doc, AuiDiagnosticBag d, bool authoringOnly)
        {
            HashSet<string> defined = DefinedClasses();
            foreach (AuiNode n in doc.Nodes)
            {
                AuiAttribute a = n.FindAttribute("class");
                if (a == null) continue;
                foreach (string c in n.Classes)
                {
                    if (defined.Contains(c)) continue;
                    string hint = AuiSchema.Suggest(c, defined);
                    d.Warning(AuiCodes.UnknownClass, "No stylesheet defines class '" + c + "'." + (hint != null ? " Did you mean '" + hint + "'?" : ""), a.ValueLine, a.ValueColumn, a.Value.Length);
                }
            }
            // Declarative uGUI: shared stylesheets are not scoped to one view, and
            // editor-only output has no runtime class mutation or Udon font setter.
            // Unknown classes above remain actionable warnings in both profiles.
            if (authoringOnly) return;
            foreach (AuiStyleSheet s in _sheets)
            {
                if (s.Tier == AuiStyleTier.Theme || s.Tier == AuiStyleTier.Utility) continue;   // theme classes are documented as bake-only where they set a weight
                foreach (AuiStyleRule r in s.Rules)
                    foreach (AuiSelector sel in r.Selectors)
                    {
                        if (sel.Class == null || _usedClasses.Contains(sel.Class)) continue;
                        // Info, not a warning: a class may exist only for AddClass / class="{x}" at runtime.
                        d.Items.Add(new AuiDiagnostic(AuiSeverity.Info, AuiCodes.UnusedClass, "Class '." + sel.Class + "' is not used in the markup (fine if it is added at runtime).", s.File, r.Line, r.Column, sel.Class.Length + 1));
                        // A class only reachable at runtime (AddClass, class="{x}") cannot change the font
                        // weight: Udon has no font setter. Its size half still applies.
                        foreach (AuiDeclaration decl in r.Declarations)
                        {
                            if (decl.Property != "font-weight" && decl.Property != "font") continue;
                            if (decl.Property == "font" && !SetsWeight(decl.Value)) continue;
                            d.Items.Add(new AuiDiagnostic(AuiSeverity.Warning, AuiCodes.BakeOnlyProperty, "'." + sel.Class + "' sets the font weight, which is applied at bake only; an element that gains '." + sel.Class + "' at runtime keeps its baked weight.", s.File, decl.Line, decl.Column, decl.Property.Length));
                        }
                    }
            }
        }

        private static bool SetsWeight(string fontValue)
        {
            string[] parts = (fontValue ?? "").Split(new[] { ' ' }, System.StringSplitOptions.RemoveEmptyEntries);
            return parts.Length >= 1 && AuiNum.ParseWeight(parts[0]) > 0 && AuiNum.ParseWeight(parts[0]) != 400;
        }
    }
}
