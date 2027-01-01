using System.Collections.Generic;
using System.Text;

namespace Armagan.AUI.Core
{
    public enum AuiRuntimeTarget { Udon, Managed }

    public sealed class AuiCodegenContext
    {
        /// <summary>Hash of the compiled IR, written into the header so the writer can skip unchanged output.</summary>
        public string Hash = "";
        /// <summary>Every generated class lives here, so view names can never collide with world code.</summary>
        public const string Namespace = "Armagan.AUI.Generated";
        public const string ManagedNamespace = "Armagan.AUI.Managed.Generated";
        public AuiRuntimeTarget Target;
        public static string NamespaceFor(AuiRuntimeTarget target) => target == AuiRuntimeTarget.Managed ? ManagedNamespace : Namespace;
        /// <summary>Analyzed model of a nested view by name, for typed child properties; null = unknown.</summary>
        public System.Func<string, AuiViewInfo> ChildInfo;
        /// <summary>Class names in id order (from the rule table), emitted as C_NAME constants.</summary>
        public string[] ClassNames;
    }

    /// <summary>
    /// Emits Foo.g.cs: the generated half of a view. It contains only what differs per view;
    /// every mechanism lives in Runtime/AuiView.cs. Deterministic: the same model gives the
    /// same text, byte for byte, so the source writer can compare and skip.
    ///
    /// Contract with the author's Foo.cs:
    ///   - every handler named in the markup must exist with the signature the analyzer derived
    ///     (a missing one is a plain C# error naming the method);
    ///   - bindings are properties (PlayerName = ...) and repeat rows are SetRowsName(row, v);
    ///   - string values are escaped once when set and stored escaped, except a binding that only
    ///     &lt;text rich="true"&gt; labels read (AuiBinding.IsRich), which is stored as given.
    /// </summary>
    public static class AuiCodegen
    {
        private static readonly HashSet<string> Reserved = new HashSet<string>
        {
            "Lang", "InputPanel", "Content", "ContentGroup", "ContentRect", "ParentView", "Show", "Hide", "Toggle",
            "IsVisible", "Escape", "Emit", "Start", "Update", "Name", "Enabled", "GameObject", "Transform",
            "AuiControllerSignature", "AuiControllerSourceSignature",
            // A binding {attach} becomes a property Attach, which C# allows next to the field `attach`
            // but makes every read of it ambiguous to the person writing the view; the setters are plain collisions.
            "Attach", "SetAttach", "GetAttach", "SetAttachCorner", "SetAttachDistance", "SetAttachOffset",
            "SetReducedMotion", "IsReducedMotion", "ConfigureRuntimeMotion",
        };

        public static string Emit(AuiViewInfo info, AuiIndexMap map, AuiCodegenContext ctx, AuiDiagnosticBag d)
        {
            var g = new Gen(info, map, ctx ?? new AuiCodegenContext(), d);
            return g.Run();
        }

        /// <summary>The header line that carries the hash, as written by <see cref="Emit"/> (the hash follows it).</summary>
        public const string HeaderPrefix = "//     AUI ";

        /// <summary>Text emitted with an empty hash, with <paramref name="hash"/> patched into its header line.</summary>
        public static string WithHeaderHash(string emitted, string hash)
        {
            int at = emitted.IndexOf(HeaderPrefix + "\n", System.StringComparison.Ordinal);
            if (at < 0) return emitted;
            // Locate both insertion points in the original source, then construct
            // the final controller once. The previous substring/concat/Insert
            // sequence copied most of a large controller several times.
            int header=at+HeaderPrefix.Length;
            int type=emitted.IndexOf(" : AuiView\n",System.StringComparison.Ordinal);
            if(type<0)return emitted.Insert(header,hash);
            int line=emitted.IndexOf('\n',emitted.IndexOf('{',type))+1;
            string fields="        public const string AuiControllerSourceSignature = \""+hash+"\";\n"+
                "        [HideInInspector] public string auiControllerSignature = \""+hash+"\";\n";
            var source=new StringBuilder(emitted.Length+hash.Length+fields.Length);
            source.Append(emitted,0,header).Append(hash);
            source.Append(emitted,header,line-header).Append(fields);
            source.Append(emitted,line,emitted.Length-line);
            return source.ToString();
        }

        private sealed class Gen
        {
            private readonly AuiViewInfo _info;
            private readonly AuiIndexMap _map;
            private readonly AuiCodegenContext _ctx;
            private readonly AuiDiagnosticBag _d;
            private readonly StringBuilder _sb = new StringBuilder();
            private int _indent;

            // text nodes that need a render method: elem (row 0) -> node
            private readonly List<AuiNode> _renderTexts = new List<AuiNode>();
            private readonly List<AuiNode> _sliders = new List<AuiNode>();
            private readonly List<AuiNode> _inputs = new List<AuiNode>();

            public Gen(AuiViewInfo info, AuiIndexMap map, AuiCodegenContext ctx, AuiDiagnosticBag d)
            {
                _info = info;
                _map = map;
                _ctx = ctx;
                _d = d;
            }

            // ------------------------------------------------------------ writer helpers

            private void L(string s = "")
            {
                if (s.Length == 0) { _sb.Append('\n'); return; }
                for (int i = 0; i < _indent; i++) _sb.Append("    ");
                _sb.Append(s).Append('\n');
            }

            private void Open(string s)
            {
                L(s);
                L("{");
                _indent++;
            }

            private void Close()
            {
                _indent--;
                L("}");
            }

            private static string Lit(string s)
            {
                var sb = new StringBuilder("\"");
                foreach (char c in s)
                {
                    if (c == '"') sb.Append("\\\"");
                    else if (c == '\\') sb.Append("\\\\");
                    else if (c == '\n') sb.Append("\\n");
                    else if (c < 32 || c > 126) sb.Append("\\u").Append(((int)c).ToString("X4"));
                    else sb.Append(c);
                }
                return sb.Append('"').ToString();
            }

            private int E(AuiNode n)
            {
                return _map.Base[n.Index];
            }

            private int Stride(AuiNode n)
            {
                return _map.Stride[n.Index];
            }

            /// <summary>Element index expression for a node, in row `row` when it is inside a repeat.</summary>
            private string Ex(AuiNode n, string row)
            {
                int b = E(n);
                int s = Stride(n);
                return s > 0 && row != null ? b + " + " + row + " * " + s : b.ToString();
            }

            private AuiRepeatInfo RepeatOf(AuiNode n)
            {
                return _info.RepeatContaining(n);
            }

            private int RepeatIndex(AuiRepeatInfo r)
            {
                return _info.Repeats.IndexOf(r);
            }

            private int GroupIndex(AuiPageGroup g)
            {
                return _info.PageGroups.IndexOf(g);
            }

            private int SelectIndex(AuiNode n)
            {
                for (int i = 0; i < _info.Selects.Count; i++) if (_info.Selects[i].Node == n) return i;
                return -1;
            }

            private string ConstName(string prefix, string id)
            {
                return prefix + AuiNaming.Identifier(id).ToUpperInvariant();
            }

            // ------------------------------------------------------------ main

            public string Run()
            {
                if (_ctx.Target == AuiRuntimeTarget.Managed)
                {
                    // Do not emit unresolved SDK types or silently inert controllers.
                    if (_info.HasAttach)
                        _d.Error(AuiCodes.BadAttributeValue, "Player attachment requires the VRChat runtime.", _info.Doc.Root.Line, _info.Doc.Root.Column, 1);
                    foreach (var node in _info.Doc.Nodes)
                        if (node.Tag == "input" && AuiAnalyzer.IsUrlInput(node))
                            _d.Error(AuiCodes.BadAttributeValue, "VRChat URL input requires the VRChat runtime.", node.Line, node.Column, 1);
                    if (_d.HasErrors) return "";
                }
                ResolveUnknownTypes();
                CheckNames();
                CollectRenderTargets();

                L("// <auto-generated>");
                L(HeaderPrefix + _ctx.Hash);
                L("//     Generated from " + _info.Name + ".aui. Do not edit; write your logic in " + _info.Name + ".cs.");
                L("// </auto-generated>");
                bool managed = _ctx.Target == AuiRuntimeTarget.Managed;
                if (!managed) L("using UdonSharp;");
                L("using UnityEngine;");
                if (!managed) L("using VRC.SDKBase;");
                L(managed ? "using Armagan.AUI.Managed;" : "using Armagan.AUI;");
                L();
                bool ns = true;
                Open("namespace " + AuiCodegenContext.NamespaceFor(_ctx.Target));
                if (!managed) L("[UdonBehaviourSyncMode(BehaviourSyncMode.None)]");
                Open("public partial class " + _info.Name + " : AuiView");

                EmitConstants();
                EmitNestedFields();
                EmitBindings();
                EmitRepeats();
                EmitPages();
                EmitSelects();
                EmitModals();
                EmitRenderMethods();
                EmitRetranslate();
                EmitAfterStart();
                EmitNoticeExpired();
                EmitInputResult();
                EmitColorResult();
                EmitDispatch();
                EmitChildEvents();

                Close();
                // UdonSharp's override editor claims every UdonSharpBehaviour by exact type, so a
                // base-class [CustomEditor] on AuiView is never picked. Each view gets its own.
                if (!managed)
                {
                    L();
                    L("#if !COMPILER_UDONSHARP && UNITY_EDITOR");
                    L("[UnityEditor.CustomEditor(typeof(" + _info.Name + "))]");
                    Open("internal sealed class " + _info.Name + "_AuiInspector : UnityEditor.Editor");
                    L("public override void OnInspectorGUI() { AuiInspectorBridge.Draw(this); }");
                    Close();
                    L("#endif");
                }
                if (ns) Close();
                return _sb.ToString();
            }

            private void ResolveUnknownTypes()
            {
                foreach (AuiBinding b in _info.Bindings)
                {
                    if (b.Type != AuiBindingType.Unknown) continue;
                    foreach (AuiBindingUse u in b.Uses)
                    {
                        if (!u.Node.IsComponentTag || _ctx.ChildInfo == null) continue;
                        AuiViewInfo child = _ctx.ChildInfo(u.Node.Tag);
                        AuiBinding cb = child != null ? child.FindBinding(u.Attribute, null) : null;
                        if (cb != null && cb.Type != AuiBindingType.Unknown) { b.Type = cb.Type; break; }
                    }
                    if (b.Type == AuiBindingType.Unknown) b.Type = AuiBindingType.String;
                }
            }

            /// <summary>Every member this file will declare, keyed by its C# name (methods carry a signature suffix), with the node it came from.</summary>
            private readonly Dictionary<string, AuiNode> _declared = new Dictionary<string, AuiNode>();

            /// <summary>
            /// Record a member about to be emitted; report a duplicate. Ids are mapped to C#
            /// names lossily (`save-all`, `saveall` and `SaveAll` all become E_SAVEALL), two
            /// &lt;Card/&gt; without ids share one `childCard` field, `{count}` and `{Count}` are
            /// one property, so without this check valid markup produced a .g.cs that failed
            /// with CS0102 and nothing pointing back at the markup.
            /// </summary>
            private void Declare(string name, AuiNode at, string what)
            {
                AuiNode first;
                if (_declared.TryGetValue(name, out first))
                {
                    int line = at != null ? at.Line : 1, col = at != null ? at.Column : 1;
                    _d.Error(AuiCodes.DuplicateId, what + " generates the member '" + name.Split('(')[0] + "', which is already generated" + (first != null ? " by line " + first.Line : "") + "; the ids or names differ only in characters that are dropped from C# names.", line, col, 1);
                    return;
                }
                _declared[name] = at;
            }

            private void CheckNames()
            {
                foreach (AuiBinding b in _info.Bindings)
                {
                    if (Reserved.Contains(b.PropertyName))
                    {
                        AuiBindingUse u = b.Uses[0];
                        _d.Error(AuiCodes.BadBindingSyntax, "Binding name '" + b.Name + "' collides with an AuiView member; pick another name.", u.Node.Line, u.Node.Column, 1);
                    }
                }

                // Walk everything the Emit* sections declare, in the same order, so a collision is
                // caught here with a position rather than by the C# compiler in the generated file.
                _declared.Clear();
                foreach (AuiNode n in _info.Doc.Nodes)
                {
                    if (n.Id == null || E(n) < 0) continue;
                    Declare(ConstName("E_", n.Id), n, "id '" + n.Id + "'");
                    if (_map.SignalOf[E(n)] >= 0) Declare(ConstName("S_", n.Id), n, "id '" + n.Id + "'");
                }
                foreach (AuiRepeatInfo r in _info.Repeats)
                {
                    Declare(ConstName("", r.Id) + "_MAX", r.Node, "<" + r.Node.Tag + " id=\"" + r.Id + "\">");
                    if (r.IsTemplate) Declare(ConstName("T_", r.Id), r.Node, "<template id=\"" + r.Id + "\">");
                    string P = r.PascalId;
                    if (r.IsTemplate) Declare("Create" + P + "(int)", r.Node, "<template id=\"" + r.Id + "\">");
                    else Declare(P + "Count", r.Node, "<repeat id=\"" + r.Id + "\">");
                    foreach (AuiBinding b in r.ItemBindings)
                    {
                        Declare("Set" + P + b.PropertyName + "(int," + b.CsType + ")", b.Uses.Count > 0 ? b.Uses[0].Node : r.Node, "item binding '" + b.Name + "' of '" + r.Id + "'");
                        if (b.Type == AuiBindingType.String && UsedByArgs(b)) Declare("_" + AuiNaming.Identifier(r.Id) + "_" + b.Name, r.Node, "item binding '" + b.Name + "' of '" + r.Id + "'");
                    }
                }
                foreach (AuiModalInfo m in _info.Modals)
                {
                    Declare(ConstName("M_", m.Id), m.Node, "<modal id=\"" + m.Id + "\">");
                    Declare("Open" + m.PascalId + "()", m.Node, "<modal id=\"" + m.Id + "\">");
                    Declare("Close" + m.PascalId + "()", m.Node, "<modal id=\"" + m.Id + "\">");
                    Declare("Is" + m.PascalId + "Open()", m.Node, "<modal id=\"" + m.Id + "\">");
                }
                if (_ctx.ClassNames != null)
                {
                    var seen = new Dictionary<string, string>();
                    for (int i = 0; i < _ctx.ClassNames.Length; i++)
                    {
                        string cn = ConstName("C_", _ctx.ClassNames[i]);
                        string firstClass;
                        if (seen.TryGetValue(cn, out firstClass))
                            _d.Warning(AuiCodes.DuplicateId, "Classes '" + firstClass + "' and '" + _ctx.ClassNames[i] + "' share the constant " + cn + ", which addresses only the first; rename one so AddClass/HasClass can reach the other.", 1, 1, 1);
                        else { seen[cn] = _ctx.ClassNames[i]; Declare(cn, null, "class '" + _ctx.ClassNames[i] + "'"); }
                    }
                }
                foreach (AuiNestedView nv in _info.NestedViews)
                    if (!InTemplate(nv.Node)) Declare(nv.FieldName, nv.Node, "<" + nv.Node.Tag + "/>" + (nv.Node.Id == null ? " without an id" : ""));
                foreach (AuiBinding b in _info.Bindings)
                {
                    AuiNode at = b.Uses.Count > 0 ? b.Uses[0].Node : null;
                    Declare(b.PropertyName, at, "binding '{" + b.Name + "}'");
                    Declare(AuiNaming.Field(b.Name), at, "binding '{" + b.Name + "}'");
                }
                foreach (AuiPageGroup g in _info.PageGroups)
                {
                    Declare(ConstName("", g.Id) + "_COUNT", g.Node, "<pages id=\"" + g.Id + "\">");
                    foreach (AuiNode p in g.Pages) if (p.Id != null) Declare(ConstName(ConstName("", g.Id) + "_", p.Id), p, "<page id=\"" + p.Id + "\">");
                    Declare("Get" + g.PascalId + "Page()", g.Node, "<pages id=\"" + g.Id + "\">");
                    Declare("Select" + g.PascalId + "Page(int)", g.Node, "<pages id=\"" + g.Id + "\">");
                    if (PagePresentation(g)) Declare(PageSync(g) + "(int)", g.Node, "page presentation");
                    if (NativePageGroups.HistoryCapacity(g) > 0)
                    {
                        Declare(HistoryField(g), g.Node, "page history");
                        foreach (string direction in new[] { "Back", "Forward" })
                        {
                            Declare("CanGo" + direction + g.PascalId + "()", g.Node, "page history");
                            Declare("Go" + direction + g.PascalId + "()", g.Node, "page history");
                        }
                    }
                }
                foreach (AuiSelectInfo s in _info.Selects)
                {
                    string P = s.Node.Id != null ? AuiNaming.Pascal(s.Node.Id) : "Select" + SelectIndex(s.Node);
                    Declare("Set" + P + "OptionLabel(int,string)", s.Node, "<select id=\"" + (s.Node.Id ?? "") + "\">");
                    Declare("Set" + P + "OptionCount(int)", s.Node, "<select id=\"" + (s.Node.Id ?? "") + "\">");
                }
            }

            private void CollectRenderTargets()
            {
                foreach (AuiNode n in _info.Doc.Nodes)
                {
                    // A text bound to {item.x} is written directly by SetRowsX; only view-level
                    // bindings and keyed texts with placeholders need a render method.
                    bool boundText = n.Get("text") != null && !(Stride(n) > 0 && AuiAnalyzer.IsItemBinding(n.Get("text")));
                    if (n.Tag == "text" && (boundText || (n.Get("key") != null && n.Get("args") != null))) _renderTexts.Add(n);
                    if (n.Tag == "slider") _sliders.Add(n);
                    if (n.Tag == "input") _inputs.Add(n);
                }
            }

            // ------------------------------------------------------------ sections

            private void EmitConstants()
            {
                L("// ---- element indices (row 0 for repeat rows) and signal ids of elements with an id");
                foreach (AuiNode n in _info.Doc.Nodes)
                {
                    if (n.Id == null || E(n) < 0) continue;
                    L("public const int " + ConstName("E_", n.Id) + " = " + E(n) + ";");
                    int sig = _map.SignalOf[E(n)];
                    if (sig >= 0) L("public const int " + ConstName("S_", n.Id) + " = " + sig + ";");
                }
                foreach (AuiRepeatInfo r in _info.Repeats)
                {
                    L("public const int " + ConstName("", r.Id) + "_MAX = " + r.Max + ";");
                    if (r.IsTemplate) L("public const int " + ConstName("T_", r.Id) + " = " + RepeatIndex(r) + ";");
                }
                for (int i = 0; i < _info.Modals.Count; i++)
                    L("public const int " + ConstName("M_", _info.Modals[i].Id) + " = " + i + ";");
                if (_ctx.ClassNames != null && _ctx.ClassNames.Length > 0)
                {
                    L("// ---- class ids for AddClass / RemoveClass / HasClass");
                    var seen = new HashSet<string>();
                    for (int i = 0; i < _ctx.ClassNames.Length; i++)
                    {
                        string cn = ConstName("C_", _ctx.ClassNames[i]);
                        if (seen.Add(cn)) L("public const int " + cn + " = " + i + ";");
                    }
                }
                L();
            }

            /// <summary>A nested view inside a &lt;template&gt; (a slot) has one prefab copy per parked instance; there is no single field for it.</summary>
            private bool InTemplate(AuiNode n)
            {
                AuiRepeatInfo r = RepeatOf(n);
                return r != null && r.IsTemplate;
            }

            private void EmitNestedFields()
            {
                bool any = false;
                foreach (AuiNestedView nv in _info.NestedViews) if (!InTemplate(nv.Node)) any = true;
                if (!any) return;
                L("// ---- nested views (assigned by the builder)");
                foreach (AuiNestedView nv in _info.NestedViews)
                    if (!InTemplate(nv.Node)) L("[HideInInspector] public " + nv.ViewName + " " + nv.FieldName + ";");
                L();
            }

            private string DefaultOf(AuiBinding b)
            {
                AuiBindingType t = b.Type;
                if (b.Default != null)
                {
                    switch (t)
                    {
                        case AuiBindingType.Bool: return b.Default == "true" ? "true" : "false";
                        case AuiBindingType.Float: { float f; return AuiNum.TryParse(b.Default, out f) ? f.ToString(System.Globalization.CultureInfo.InvariantCulture) + "f" : "0f"; }
                        case AuiBindingType.Int: { int i; return int.TryParse(b.Default, out i) ? i.ToString() : "0"; }
                        default: return Lit(b.Default);
                    }
                }
                switch (t)
                {
                    case AuiBindingType.Bool:
                        // A bound modal starts closed unless a declared prop supplies a default.
                        foreach (AuiModalInfo m in _info.Modals) if (m.Binding == b) return "false";
                        if (VisibilityPresentationBinding(b)) return "false";
                        // An if= element is baked active, so its binding starts true to match.
                        foreach (AuiBindingUse u in b.Uses) if (u.Attribute == "if") return "true";
                        return "false";
                    case AuiBindingType.Float: return "0f";
                    case AuiBindingType.Int:
                        foreach (AuiPageGroup g in _info.PageGroups) if (g.Binding == b) return g.DefaultIndex.ToString();
                        return "0";
                    case AuiBindingType.Color: return "Color.white";
                    case AuiBindingType.Texture: return "null";
                    case AuiBindingType.Rect: return "new Rect(0f, 0f, 1f, 1f)";
                    default: return "\"\"";
                }
            }

            private void EmitBindings()
            {
                if (_info.Bindings.Count == 0) return;
                L("// ---- bindings: one property each; the setter repaints every element that uses it");
                foreach (AuiBinding b in _info.Bindings)
                {
                    string f = AuiNaming.Field(b.Name);
                    string t = b.CsType;
                    L("private " + t + " " + f + " = " + DefaultOf(b) + ";");
                    Open("public " + t + " " + b.PropertyName);
                    L("get { return " + f + "; }");
                    Open("set");
                    // EnsureStartedX starts a not-yet-started view and returns the value the CALLER
                    // passed, even when OnStart wrote this same property meanwhile (see AuiView).
                    string started = "EnsureStarted" + StashSuffix(b.Type) + "(value)";
                    // A binding only rich labels read is stored as given, so its tags render
                    // (AuiBinding.IsRich); the comment makes the missing Escape visible in the .g.cs.
                    if (b.IsRich) L("// rich: stored WITHOUT Escape; only <text rich=\"true\"> labels read it");
                    int pageLimit = -1;
                    foreach (AuiPageGroup group in _info.PageGroups)
                        if (group.Binding == b && PagePresentation(group))
                            pageLimit = pageLimit < 0 ? group.Pages.Count : System.Math.Min(pageLimit, group.Pages.Count);
                    if (pageLimit >= 0)
                    {
                        L("int requested = " + started + ";");
                        L("if (requested < 0 || requested >= " + pageLimit + ") return;");
                        L(f + " = requested;");
                    }
                    else L(f + " = " + (b.Type == AuiBindingType.String && !b.IsRich ? "Escape(" + started + ")" : started) + ";");
                    // Opening may fail if the current trigger is unavailable. Publish the
                    // actual state before updating other consumers of the bool.
                    for (int i = 0; i < _info.Modals.Count; i++)
                        if (_info.Modals[i].Binding == b && NativeModal.Popup(_info.Modals[i]))
                        {
                            L("SetModal(" + i + ", " + f + ", false);");
                            L(f + " = IsModalOpen(" + i + ");");
                        }
                    EmitAccordionPeers(b, f);
                    foreach (AuiBindingUse u in b.Uses) EmitApplyUse(b, u, f, null);
                    Close();
                    Close();
                }
                L();
            }

            private bool HasVisibilityMotion(AuiNode node)
            {
                return node.Get("notice") == "true"
                    ? NativeNotice.Seconds(node, "notice-duration") > 0 || NativeNotice.Seconds(node, "notice-timeout") > 0
                    : node.Tag == "toggle" && node.HasAttribute("disclosure") && NativeDisclosure.Duration(node) > 0;
            }

            private int VisibilityTrack(AuiNode node)
            {
                int index = 0;
                foreach (AuiNode n in _info.Doc.Nodes)
                {
                    if (!HasVisibilityMotion(n)) continue;
                    if (n == node) return index;
                    index++;
                }
                return -1;
            }

            private void EmitNoticeExpired()
            {
                bool started = false;
                foreach (AuiNode n in _info.Doc.Nodes)
                {
                    if (n.Get("notice") != "true" || NativeNotice.Seconds(n, "notice-timeout") <= 0) continue;
                    AuiBinding b = BindingFor(n, n.Get("if"));
                    if (b == null || b.IsItem || b.Type != AuiBindingType.Bool) continue;
                    if (!started) { Open("protected override void _OnNoticeExpired(int track)"); started = true; }
                    L("if (track == " + VisibilityTrack(n) + ") { " + b.PropertyName + " = false; return; }");
                }
                if (started) { Close(); L(); }
            }

            private static bool VisibilityPresentationBinding(AuiBinding b)
            {
                foreach (AuiBindingUse u in b.Uses)
                    if (u.Attribute == "bind" && u.Node.Tag == "toggle" && u.Node.HasAttribute("disclosure") ||
                        u.Attribute == "if" && u.Node.Get("notice") == "true") return true;
                return false;
            }

            // Apply sibling bindings directly, rather than calling their public setters:
            // Udon must not require recursive property methods for an exclusive group.
            private void EmitAccordionPeers(AuiBinding b, string field)
            {
                if (b.Type != AuiBindingType.Bool) return;
                var peers = new HashSet<AuiBinding>();
                foreach (AuiBindingUse u in b.Uses)
                {
                    AuiNode header = u.Node;
                    string group = header.Get("disclosure-group");
                    if (u.Attribute != "bind" || header.Tag != "toggle" || group == null) continue;
                    foreach (AuiNode n in _info.Doc.Nodes)
                    {
                        if (n == header || n.Tag != "toggle" || n.Get("disclosure-group") != group) continue;
                        AuiBinding peer = BindingFor(n, n.Get("bind"));
                        if (peer != null && peer != b && !peer.IsItem && peer.Type == AuiBindingType.Bool)
                            peers.Add(peer);
                    }
                }
                if (peers.Count == 0) return;
                Open("if (" + field + ")");
                // Iterate the model's stable binding order, not the HashSet order.
                foreach (AuiBinding peer in _info.Bindings)
                {
                    if (!peers.Contains(peer)) continue;
                    string f = AuiNaming.Field(peer.Name);
                    L(f + " = false;");
                    foreach (AuiBindingUse u in peer.Uses) EmitApplyUse(peer, u, f, null);
                }
                Close();
            }

            /// <summary>The statements that push a binding's value into one element use. row = null outside repeats.</summary>
            private void EmitApplyUse(AuiBinding b, AuiBindingUse u, string valueExpr, string row)
            {
                AuiNode n = u.Node;
                bool inRepeat = Stride(n) > 0;
                // A non-item binding used inside a template applies to every row.
                if (inRepeat && row == null)
                {
                    AuiRepeatInfo r = RepeatOf(n);
                    Open("for (int row = 0; row < " + r.Max + "; row++)");
                    EmitApplyUse(b, u, valueExpr, "row");
                    Close();
                    return;
                }
                string ex = Ex(n, row);
                if (n.IsComponentTag)
                {
                    AuiNestedView nv = null;
                    foreach (AuiNestedView x in _info.NestedViews) if (x.Node == n) nv = x;
                    if (nv == null) return;
                    // A view inside a template has one parked copy per row, reached through elemChildView.
                    if (InTemplate(n)) L("if (elemChildView[" + ex + "] != null) ((" + nv.ViewName + ")elemChildView[" + ex + "])." + AuiNaming.Pascal(u.Attribute) + " = " + valueExpr + ";");
                    else L("if (" + nv.FieldName + " != null) " + nv.FieldName + "." + AuiNaming.Pascal(u.Attribute) + " = " + valueExpr + ";");
                    return;
                }
                switch (u.Attribute)
                {
                    case "text":
                    case "args":
                        L(RenderName(n) + "(" + (row ?? "") + ");");
                        break;
                    case "if":
                        if (n.Get("notice") == "true" && HasVisibilityMotion(n))
                            L("SetBoundVisibility(" + VisibilityTrack(n) + ", " + valueExpr + ");");
                        else L("SetActiveElem(" + ex + ", " + valueExpr + ");");
                        break;
                    case "class":
                        L("SetClassSlot(" + ex + ", " + u.Slot + ", " + valueExpr + ");");
                        break;
                    case "style":
                    {
                        int prop = AuiRuleTable.PropId(u.StyleProp);
                        if (prop < 0) break;
                        string setter = b.Type == AuiBindingType.Float ? "SetStyleBindingF" : b.Type == AuiBindingType.Color ? "SetStyleBindingC" : "SetStyleBindingS";
                        L(setter + "(" + ex + ", " + prop + ", " + u.StyleIndex + ", " + valueExpr + ");");
                        break;
                    }
                    case "icon":
                    case "name":
                        L("SetIcon(" + ex + ", " + valueExpr + ");");
                        break;
                    case "texture":
                        L("SetRawTexture(" + ex + ", " + valueExpr + ");");
                        break;
                    case "uv":
                        L("SetRawUv(" + ex + ", " + valueExpr + ");");
                        break;
                    case "enabled":
                    {
                        int mi = -1;
                        for (int i = 0; i < _info.Modals.Count; i++) if (_info.Modals[i].Node == n) mi = i;
                        if (mi >= 0) L("SetModal(" + mi + ", " + valueExpr + ", false);");
                        break;
                    }
                    case "disabled":
                        L("SetEnabledElem(" + ex + ", !" + valueExpr + ");");
                        break;
                    case "selected":
                        L("SetSelected(elemSignal[" + ex + "], " + valueExpr + ");");
                        break;
                    case "bind":
                        switch (n.Tag)
                        {
                            case "toggle":
                                L("SetToggle(" + ex + ", " + valueExpr + ");");
                                if (n.HasAttribute("disclosure") && !inRepeat)
                                {
                                    AuiNode body = _info.Doc.FindById(n.Get("disclosure"));
                                    if (body != null && E(body) >= 0)
                                    {
                                        if (HasVisibilityMotion(n)) L("SetBoundVisibility(" + VisibilityTrack(n) + ", " + valueExpr + ");");
                                        else L("SetActiveElem(" + E(body) + ", " + valueExpr + ");");
                                    }
                                }
                                break;
                            case "progress":
                                L("if (elemSliders[" + ex + "] != null) elemSliders[" + ex + "].SetValueWithoutNotify(" + valueExpr + ");");
                                break;
                            case "slider":
                                L("if (elemSliders[" + ex + "] != null) elemSliders[" + ex + "].SetValueWithoutNotify(" + valueExpr + ");");
                                L(RenderName(n) + "(" + (row ?? "") + ");");
                                break;
                            case "select":
                                L("SetSelect(" + SelectIndex(n) + ", " + valueExpr + ");");
                                AuiPageGroup selectorGroup = PageSelectorGroup(n);
                                if (selectorGroup != null) EmitPageSelection(selectorGroup, valueExpr);
                                break;
                            case "tabs":
                            {
                                AuiPageGroup grp = null;
                                foreach (AuiPageGroup pg in _info.PageGroups) if (pg.Tabs == n) grp = pg;
                                if (grp != null) EmitPageSelection(grp, valueExpr);
                                break;
                            }
                            case "input": L("RenderInput(" + ex + ", " + valueExpr + ");"); break;
                            case "colorpicker": L("SetColorPicker(" + ex + ", " + valueExpr + ");"); break;
                        }
                        break;
                }
            }

            private string RenderName(AuiNode n)
            {
                return "Render_" + E(n);
            }

            private void EmitRepeats()
            {
                foreach (AuiRepeatInfo r in _info.Repeats)
                {
                    int ri = RepeatIndex(r);
                    string P = r.PascalId;
                    if (r.IsTemplate)
                    {
                        L("// ---- template '" + r.Id + "'");
                        if (r.SlotView != null)
                            L("public AuiView Create" + P + "(int parent) { return CreateView(" + ri + ", parent, -1); }");
                        else
                            L("public int Create" + P + "(int parent) { return CreateElement(" + ri + ", parent, -1); }");
                    }
                    else
                    {
                        L("// ---- repeat '" + r.Id + "'");
                        Open("public int " + P + "Count");
                        L("get { return GetRepeatCount(" + ri + "); }");
                        L("set { SetRepeatCount(" + ri + ", value); }");
                        Close();
                    }
                    foreach (AuiBinding b in r.ItemBindings)
                    {
                        // Values that feed a placeholder are kept so a language switch can re-render the row.
                        bool stored = b.Type == AuiBindingType.String && UsedByArgs(b);
                        if (stored) L("private string[] _" + AuiNaming.Identifier(r.Id) + "_" + b.Name + " = new string[" + r.Max + "];");
                        // A template setter takes the created element (what CreateElement returned) and finds its row.
                        Open("public void Set" + P + b.PropertyName + "(int " + (r.IsTemplate ? "elem" : "row") + ", " + b.CsType + " value)");
                        string stash = "_auiStash" + StashSuffix(b.Type);
                        if (r.IsTemplate)
                        {
                            L("if (!_started) { _auiStashI = elem; " + stash + " = value; _AuiStart(); elem = _auiStashI; value = " + stash + "; }");
                            L("int row = InstanceRow(" + ri + ", elem);");
                        }
                        else L("if (!_started) { _auiStashI = row; " + stash + " = value; _AuiStart(); row = _auiStashI; value = " + stash + "; }");
                        L("if (row < 0 || row >= " + r.Max + ") return;");
                        // A rich item binding goes into its labels as given (AuiBinding.IsRich); it is
                        // never `stored`, since a stored one feeds args= and is therefore not rich.
                        bool escape = b.Type == AuiBindingType.String && !b.IsRich;
                        if (b.IsRich) L("// rich: written WITHOUT Escape; only <text rich=\"true\"> labels read it");
                        string val = escape ? "Escape(value)" : "value";
                        if (stored)
                        {
                            L("_" + AuiNaming.Identifier(r.Id) + "_" + b.Name + "[row] = " + val + ";");
                            val = "_" + AuiNaming.Identifier(r.Id) + "_" + b.Name + "[row]";
                        }
                        else if (escape)
                        {
                            L("string v = Escape(value);");
                            val = "v";
                        }
                        foreach (AuiBindingUse u in b.Uses)
                        {
                            if (u.Attribute == "text")
                                L("SetElemText(" + Ex(u.Node, "row") + ", " + val + ");");
                            else EmitApplyUse(b, u, val, "row");
                        }
                        Close();
                    }
                    L();
                }
            }

            /// <summary>Which AuiView stash slot / EnsureStartedX overload a binding type uses.</summary>
            private static string StashSuffix(AuiBindingType t)
            {
                switch (t)
                {
                    case AuiBindingType.Bool: return "B";
                    case AuiBindingType.Float: return "F";
                    case AuiBindingType.Int: return "I";
                    case AuiBindingType.Color: return "C";
                    case AuiBindingType.Texture: return "T";
                    case AuiBindingType.Rect: return "R";
                    default: return "S";
                }
            }

            private bool UsedByArgs(AuiBinding b)
            {
                foreach (AuiBindingUse u in b.Uses) if (u.Attribute == "args") return true;
                return false;
            }

            private static bool PagePresentation(AuiPageGroup g)
                => NativePageGroups.HistoryCapacity(g) > 0 || g.Node.HasAttribute("page-nav") || g.Node.HasAttribute("page-select");

            private AuiPageGroup PageSelectorGroup(AuiNode n)
            {
                if (n.Id == null) return null;
                foreach (AuiPageGroup g in _info.PageGroups)
                    if (g.Node.Get("page-select") == n.Id) return g;
                return null;
            }

            private string PageSync(AuiPageGroup g) => "_SyncPage" + GroupIndex(g);
            private string HistoryField(AuiPageGroup g) => "_pageVisits" + GroupIndex(g);

            private void EmitPageSelection(AuiPageGroup g, string page)
            {
                L("SelectPage(" + GroupIndex(g) + ", " + page + ", false);");
                if (PagePresentation(g)) L(PageSync(g) + "(" + page + ");");
            }

            // One bounded visit algorithm shared by all generated groups in this view.
            // history[0]=cursor, history[1]=count, visits begin at index two.
            private void EmitHistoryRecorder()
            {
                Open("private void _RecordPageVisit(int[] history, int page)");
                L("int cursor = history[0], count = history[1];");
                L("if (count > 0 && history[cursor + 2] == page) return;");
                L("count = count == 0 ? 0 : cursor + 1;");
                Open("if (count == history.Length - 2)");
                L("for (int i = 1; i < count; i++) history[i + 1] = history[i + 2];");
                L("count--;");
                Close();
                L("history[count + 2] = page;");
                L("history[0] = count;");
                L("history[1] = count + 1;");
                Close();
                L();
            }

            private void EmitPagePresentation(AuiPageGroup g)
            {
                int gi = GroupIndex(g), capacity = NativePageGroups.HistoryCapacity(g);
                string history = HistoryField(g), p = g.PascalId;
                if (capacity > 0)
                {
                    L("private int[] " + history + " = new int[" + (capacity + 2) + "];");
                    L("public bool CanGoBack" + p + "() { EnsureStarted(); return " + history + "[0] > 0; }");
                    L("public bool CanGoForward" + p + "() { EnsureStarted(); return " + history + "[0] + 1 < " + history + "[1]; }");
                    foreach (bool forward in new[] { false, true })
                    {
                        string direction = forward ? "Forward" : "Back";
                        Open("public void Go" + direction + p + "()");
                        L("if (!CanGo" + direction + p + "()) return;");
                        L(history + "[0] " + (forward ? "++" : "--") + ";");
                        L("SelectPage(" + gi + ", " + history + "[" + history + "[0] + 2], true);");
                        Close();
                    }
                }
                Open("private void " + PageSync(g) + "(int page)");
                L("if (page < 0 || page >= " + g.Pages.Count + ") return;");
                if (capacity > 0)
                {
                    L("_RecordPageVisit(" + history + ", page);");
                    foreach (AuiNode n in _info.Doc.Nodes)
                    {
                        if (n.Tag != "button" || E(n) < 0 || Stride(n) != 0) continue;
                        if (n.Get("page-back") == g.Id)
                            L("SetEnabled(" + _map.SignalOf[E(n)] + ", " + history + "[0] > 0);");
                        else if (n.Get("page-forward") == g.Id)
                            L("SetEnabled(" + _map.SignalOf[E(n)] + ", " + history + "[0] + 1 < " + history + "[1]);");
                    }
                }
                if (g.Node.HasAttribute("page-nav"))
                {
                    AuiNode menu = _info.Doc.FindById(g.Node.Get("page-nav"));
                    foreach (AuiNode n in _info.Doc.Nodes)
                    {
                        if (n.Tag != "button" || E(n) < 0 || Stride(n) != 0 || !n.HasAttribute("page-link")) continue;
                        bool within = false;
                        for (AuiNode at = n.Parent; at != null; at = at.Parent) if (at == menu) within = true;
                        int index = g.IndexOfPage(n.Get("page-link"));
                        if (within && index >= 0) L("SetSelected(" + _map.SignalOf[E(n)] + ", page == " + index + ");");
                    }
                }
                Close();
                L();
            }

            private void EmitPages()
            {
                foreach (AuiPageGroup g in _info.PageGroups)
                {
                    int gi = GroupIndex(g);
                    string P = g.PascalId;
                    L("// ---- pages '" + g.Id + "'");
                    L("public const int " + ConstName("", g.Id) + "_COUNT = " + g.Pages.Count + ";");
                    for (int i = 0; i < g.Pages.Count; i++)
                        if (g.Pages[i].Id != null) L("public const int " + ConstName(ConstName("", g.Id) + "_", g.Pages[i].Id) + " = " + i + ";");
                    L("public int Get" + P + "Page() { return GetPage(" + gi + "); }");
                    if (g.Binding == null && PagePresentation(g))
                    {
                        Open("public void Select" + P + "Page(int page)");
                        L("page = EnsureStartedI(page);");
                        L("if (page < 0 || page >= " + g.Pages.Count + ") return;");
                        EmitPageSelection(g, "page");
                        Close();
                    }
                    else if (g.Binding == null)
                        L("public void Select" + P + "Page(int page) { SelectPage(" + gi + ", page, false); }");
                    else
                        L("public void Select" + P + "Page(int page) { if (page >= 0 && page < " + g.Pages.Count + ") " + g.Binding.PropertyName + " = page; }");
                    if (PagePresentation(g)) EmitPagePresentation(g);
                    L();
                }
                if (_info.PageGroups.Count == 0) return;
                foreach (AuiPageGroup g in _info.PageGroups)
                    if (NativePageGroups.HistoryCapacity(g) > 0) { EmitHistoryRecorder(); break; }
                Open("protected override void _OnPageChanged(int group, int page)");
                foreach (AuiPageGroup g in _info.PageGroups)
                {
                    int gi = GroupIndex(g);
                    Open("if (group == " + gi + ")");
                    if (g.Binding != null)
                    {
                        // The originating group has already changed. Publish other consumers without
                        // calling SelectPage again through its own property from inside the hook.
                        string field = AuiNaming.Field(g.Binding.Name);
                        L(field + " = page;");
                        foreach (AuiBindingUse u in g.Binding.Uses)
                        {
                            if (u.Attribute == "bind" && u.Node == g.Tabs) continue;
                            if (u.Attribute == "bind" && PageSelectorGroup(u.Node) == g)
                            {
                                L("SetSelect(" + SelectIndex(u.Node) + ", page);");
                                continue;
                            }
                            EmitApplyUse(g.Binding, u, field, null);
                        }
                    }
                    if (PagePresentation(g)) L(PageSync(g) + "(page);");
                    string h = g.Tabs != null ? g.Tabs.Get("onchange") : null;
                    if (h == null) h = g.Node.Get("onchange");
                    if (h != null) L(h + "(page);");
                    L("return;");
                    Close();
                }
                Close();
                L();
            }

            private void EmitSelects()
            {
                if (_info.Selects.Count == 0) return;
                foreach (AuiSelectInfo s in _info.Selects)
                {
                    int si = SelectIndex(s.Node);
                    string P = s.Node.Id != null ? AuiNaming.Pascal(s.Node.Id) : "Select" + si;
                    L("// ---- select '" + (s.Node.Id ?? si.ToString()) + "'");
                    L("public void Set" + P + "OptionLabel(int index, string label) { SetSelectOptionLabel(" + si + ", index, label); }");
                    L("public void Set" + P + "OptionCount(int count) { SetSelectOptionCount(" + si + ", count); }");
                }
                Open("protected override void _OnSelectChanged(int select, int index)");
                foreach (AuiSelectInfo s in _info.Selects)
                {
                    int si = SelectIndex(s.Node);
                    Open("if (select == " + si + ")");
                    AuiPageGroup group = PageSelectorGroup(s.Node);
                    if (group != null) L("SelectPage(" + GroupIndex(group) + ", index, true);");
                    else if (s.Binding != null) L((HasSharedConsumers(s.Binding) ? s.Binding.PropertyName : AuiNaming.Field(s.Binding.Name)) + " = index;");
                    string h = s.Node.Get("onchange");
                    if (h != null) L(h + "(index);");
                    L("return;");
                    Close();
                }
                Close();
                L();
            }

            private void EmitModals()
            {
                if (_info.Modals.Count == 0) return;
                for (int i = 0; i < _info.Modals.Count; i++)
                {
                    AuiModalInfo m = _info.Modals[i];
                    string P = m.PascalId;
                    L("// ---- modal '" + m.Id + "'");
                    L("public void Open" + P + "() { SetModal(" + i + ", true, true); }");
                    L("public void Close" + P + "() { SetModal(" + i + ", false, true); }");
                    L("public bool Is" + P + "Open() { return IsModalOpen(" + i + "); }");
                }
                Open("protected override void _OnModalChanged(int modal, bool open)");
                for (int i = 0; i < _info.Modals.Count; i++)
                {
                    AuiModalInfo m = _info.Modals[i];
                    Open("if (modal == " + i + ")");
                    if (m.Binding != null)
                    {
                        if (!NativeModal.Popup(m)) L(m.Binding.PropertyName + " = open;");
                        else
                        {
                            string field = AuiNaming.Field(m.Binding.Name);
                            L(field + " = open;");
                            foreach (AuiBindingUse use in m.Binding.Uses)
                                if (use.Node != m.Node || use.Attribute != "enabled") EmitApplyUse(m.Binding, use, field, null);
                        }
                    }
                    string onOpen = m.Node.Get("onopen"), onClose = m.Node.Get("onclose");
                    if (onOpen != null) L("if (open) " + onOpen + "();");
                    if (onClose != null) L("if (!open) " + onClose + "();");
                    L("return;");
                    Close();
                }
                Close();
                L();
            }

            private void EmitRenderMethods()
            {
                if (_renderTexts.Count + _sliders.Count + _inputs.Count == 0) return;
                L("// ---- render: push current values into elements");
                foreach (AuiNode n in _renderTexts)
                {
                    bool inRow = Stride(n) > 0;
                    string ex = Ex(n, inRow ? "row" : null);
                    Open("private void " + RenderName(n) + "(" + (inRow ? "int row" : "") + ")");
                    L("if (elemText[" + ex + "] == null) return;");
                    string text = n.Get("text");
                    if (text != null)
                    {
                        AuiBinding b = BindingFor(n, text);
                        if (b != null) L("SetElemText(" + ex + ", " + ValueExpr(b, n) + ");");
                    }
                    else
                    {
                        // key + args
                        var args = new List<AuiBinding>();
                        foreach (AuiKeyUse ku in _info.Keys) if (ku.Node == n && ku.Attribute.Name == "key") args = ku.Args;
                        L("if (lang == null || elemKey[" + ex + "] < 0) return;");
                        if (args.Count == 0) L("SetElemText(" + ex + ", lang.Get(elemKey[" + ex + "]));");
                        else
                        {
                            int count = System.Math.Min(4, args.Count);
                            var sb = new StringBuilder("SetElemText(" + ex + ", Fill" + count + "(lang.Get(elemKey[" + ex + "])");
                            for (int i = 0; i < count; i++)
                                sb.Append(", ").Append(Lit("{" + args[i].Name + "}")).Append(", ").Append(ValueExpr(args[i], n));
                            sb.Append("));");
                            L(sb.ToString());
                            if (args.Count > 4)
                                _d.Warning(AuiCodes.PlaceholderMismatch, "Only the first four args are substituted.", n.Line, n.Column, 5);
                        }
                    }
                    Close();
                }
                foreach (AuiNode n in _sliders)
                {
                    bool inRow = Stride(n) > 0;
                    string ex = Ex(n, inRow ? "row" : null);
                    int decimals = 0;
                    int.TryParse(n.Get("decimals") ?? "0", out decimals);
                    Open("private void " + RenderName(n) + "(" + (inRow ? "int row" : "") + ")");
                    L("if (elemText[" + ex + "] == null || elemSliders[" + ex + "] == null || lang == null || elemKey[" + ex + "] < 0) return;");
                    // RtlArg: a right-to-left label draws the number from the right, so it goes in reversed.
                    L("elemText[" + ex + "].text = lang.Get(elemKey[" + ex + "]).Replace(\"{value}\", RtlArg(FormatNumber(elemSliders[" + ex + "].value, " + decimals + ")));");
                    Close();
                }
                L();
            }

            private AuiBinding BindingFor(AuiNode n, string attrValue)
            {
                if (!AuiAnalyzer.IsBindingValue(attrValue)) return null;
                string name = AuiAnalyzer.BindingName(attrValue);
                bool item = AuiAnalyzer.IsItemBinding(attrValue);
                return _info.FindBinding(name, item ? RepeatOf(n) : null);
            }

            /// <summary>Expression that yields a binding's current value where a render method runs (row in scope inside repeats).</summary>
            private string ValueExpr(AuiBinding b, AuiNode at)
            {
                if (!b.IsItem) return AuiNaming.Field(b.Name);
                if (UsedByArgs(b)) return "_" + AuiNaming.Identifier(b.Repeat.Id) + "_" + b.Name + "[row]";
                // A text-only item binding is written straight into the label; nothing to re-render.
                return "elemText[" + Ex(at, "row") + "].text";
            }

            private void EmitRetranslate()
            {
                var lines = new List<string>();
                foreach (AuiNode n in _renderTexts)
                {
                    if (n.Get("key") == null) continue; // plain text bindings do not change with language
                    lines.Add(RenderCall(n));
                }
                foreach (AuiNode n in _sliders) lines.Add(RenderCall(n));
                // Base _Retranslate refreshes all input hints from the committed values.
                if (lines.Count == 0) return;
                Open("public override void _Retranslate()");
                L("base._Retranslate();");
                foreach (string s in lines) L(s);
                Close();
                L();
            }

            private string RenderCall(AuiNode n)
            {
                if (Stride(n) == 0) return RenderName(n) + "();";
                AuiRepeatInfo r = RepeatOf(n);
                return "for (int row = 0; row < " + r.Max + "; row++) " + RenderName(n) + "(row);";
            }

            private void EmitAfterStart()
            {
                var lines = new List<string>();
                // A child on a hidden page is inactive and has not had its Start. Start every child
                // now, before this view's OnStart can write to it, so an author never meets a child
                // whose OnStart defaults land after their own writes.
                foreach (AuiNestedView nv in _info.NestedViews)
                    if (!InTemplate(nv.Node)) lines.Add("if (" + nv.FieldName + " != null) " + nv.FieldName + ".EnsureStarted();");
                // The profile is instance-local and configured before OnStart or bound overlays.
                AuiNode root = _info.Doc.Root;
                var motionKeys = new[] { "motion-distance", "motion-scale", "motion-origin", "motion-direction",
                    "motion-in-ease", "motion-out-ease", "motion-in-duration", "motion-out-duration",
                    "motion-page-duration", "motion-modal-duration", "reduced-motion" };
                if (System.Array.Exists(motionKeys, key => root.HasAttribute(key)))
                {
                    string MotionNumber(string key) => AuiNum.TryParse(root.Get(key), out var value) ? FloatLiteral(value) : "-1f";
                    lines.Add("ConfigureRuntimeMotion(" + MotionNumber("motion-distance") + ", " + MotionNumber("motion-scale") + ", " +
                        AuiSchema.IndexOf(AuiSchema.MotionOrigins, root.Get("motion-origin")) + ", " +
                        AuiSchema.IndexOf(AuiSchema.MotionDirections, root.Get("motion-direction")) + ", " +
                        AuiSchema.IndexOf(AuiSchema.Eases, root.Get("motion-in-ease")) + ", " +
                        AuiSchema.IndexOf(AuiSchema.Eases, root.Get("motion-out-ease")) + ", " +
                        MotionNumber("motion-in-duration") + ", " + MotionNumber("motion-out-duration") + ", " +
                        MotionNumber("motion-page-duration") + ", " + MotionNumber("motion-modal-duration") + ", " +
                        (root.Get("reduced-motion") == "true" ? "true" : "false") + ");");
                }
                int visibilityTracks = 0;
                foreach (AuiNode n in _info.Doc.Nodes) if (HasVisibilityMotion(n)) visibilityTracks++;
                if (visibilityTracks > 0)
                {
                    lines.Add("InitBoundVisibility(" + visibilityTracks + ");");
                    foreach (AuiNode n in _info.Doc.Nodes)
                    {
                        if (!HasVisibilityMotion(n)) continue;
                        bool notice = n.Get("notice") == "true";
                        AuiNode body = notice ? n : _info.Doc.FindById(n.Get("disclosure"));
                        if (body == null || E(body) < 0) continue;
                        float duration = notice ? NativeNotice.Seconds(n, "notice-duration") : NativeDisclosure.Duration(n);
                        float timeout = notice ? NativeNotice.Seconds(n, "notice-timeout") : 0;
                        lines.Add("ConfigureBoundVisibility(" + VisibilityTrack(n) + ", " + E(body) + ", " +
                            FloatLiteral(duration) + ", " + FloatLiteral(timeout) + ", " + (notice ? "false" : "true") + ");");
                    }
                }
                // Configure placement before any bound modal visibility is applied.
                for (int i = 0; i < _info.Modals.Count; i++)
                {
                    AuiModalInfo m = _info.Modals[i];
                    if (!NativeModal.Popup(m) || !NativeModal.Anchored(m)) continue;
                    AuiNode first = null, fixedOpener = null;
                    foreach (AuiNode n in _info.Doc.Nodes)
                    {
                        if (n.Get("open-modal") != m.Id || E(n) < 0) continue;
                        if (first == null) first = n;
                        if (fixedOpener == null && Stride(n) == 0) fixedOpener = n;
                    }
                    if (first == null) continue;
                    int parent = -1;
                    for (AuiNode at = first.Parent; at != null; at = at.Parent)
                        for (int j = 0; j < _info.Modals.Count; j++)
                            if (_info.Modals[j].Node == at) parent = j;
                    lines.Add("ConfigureModalPopup(" + i + ", " + (fixedOpener == null ? -1 : E(fixedOpener)) + ", " + NativeModal.Side(m) +
                        ", " + FloatLiteral(NativeModal.Gap(m)) + ", " + NativeModal.Alignment(m) +
                        ", " + (NativeModal.Flip(m) ? "true" : "false") + ", " + FloatLiteral(NativeModal.Margin(m)) +
                        ", " + FloatLiteral(NativeModal.Dim(m)) + ");");
                    if (parent >= 0) lines.Add("ConfigureModalPopupParent(" + i + ", " + parent + ");");
                }
                // Publish each initial presentation property through the same silent setter used
                // by controllers. This also initializes dependent visibility and selected controls.
                var presentationBindings = new HashSet<AuiBinding>();
                foreach (AuiPageGroup g in _info.PageGroups)
                    if (g.Binding != null && presentationBindings.Add(g.Binding))
                        lines.Add(g.Binding.PropertyName + " = " + AuiNaming.Field(g.Binding.Name) + ";");
                foreach (AuiPageGroup g in _info.PageGroups)
                    if (PagePresentation(g)) lines.Add(PageSync(g) + "(GetPage(" + GroupIndex(g) + "));");
                foreach (AuiModalInfo m in _info.Modals)
                    if (m.Binding != null && presentationBindings.Add(m.Binding))
                        lines.Add(m.Binding.PropertyName + " = " + AuiNaming.Field(m.Binding.Name) + ";");
                foreach (AuiBinding b in _info.Bindings)
                    if (b.Type == AuiBindingType.Bool && VisibilityPresentationBinding(b) && presentationBindings.Add(b))
                        lines.Add(b.PropertyName + " = " + AuiNaming.Field(b.Name) + ";");
                foreach (AuiNode n in _renderTexts) if (n.Get("text") != null && Stride(n) == 0) lines.Add(RenderName(n) + "();");
                // A shared slider binding has one initial value, not one per component.
                // Prefer an explicit typed default; otherwise use the first fixed slider.
                var initializedSliders = new HashSet<AuiBinding>();
                var sharedSliders = new List<AuiBinding>();
                foreach (AuiNode n in _sliders)
                {
                    AuiBinding b = BindingFor(n, n.Get("bind") ?? "");
                    if (b != null && !b.IsItem && Stride(n) == 0)
                    {
                        if (initializedSliders.Add(b))
                        {
                            if (b.Default == null)
                                lines.Add("if (elemSliders[" + E(n) + "] != null) " + AuiNaming.Field(b.Name) + " = elemSliders[" + E(n) + "].value;");
                            if (HasSharedConsumers(b) || b.Default != null) sharedSliders.Add(b);
                        }
                    }
                    lines.Add(RenderCall(n));
                }
                foreach (AuiBinding b in sharedSliders)
                    lines.Add(b.PropertyName + " = " + AuiNaming.Field(b.Name) + ";");
                // A read-only meter consumes the binding, never initializes the binding from its baked value.
                foreach (AuiNode n in _info.Doc.Nodes)
                {
                    if (n.Tag != "progress" || E(n) < 0) continue;
                    AuiBinding b = BindingFor(n, n.Get("bind") ?? "");
                    if (b == null || b.IsItem) continue;
                    bool inRow = Stride(n) > 0;
                    string ex = Ex(n, inRow ? "row" : null);
                    string apply = "if (elemSliders[" + ex + "] != null) elemSliders[" + ex + "].SetValueWithoutNotify(" + AuiNaming.Field(b.Name) + ");";
                    if (inRow) apply = "for (int row = 0; row < " + RepeatOf(n).Max + "; row++) " + apply;
                    lines.Add(apply);
                }
                foreach (AuiNode n in _inputs)
                {
                    if (Stride(n) > 0) continue;
                    AuiBinding b = BindingFor(n, n.Get("bind") ?? "");
                    if (b != null) lines.Add("RenderInput(" + E(n) + ", " + AuiNaming.Field(b.Name) + ");");
                }
                // A colorpicker is baked on its default hue; show the binding's starting value instead.
                foreach (AuiNode n in _info.Doc.Nodes)
                {
                    if (n.Tag != "colorpicker" || E(n) < 0 || Stride(n) > 0) continue;
                    AuiBinding b = BindingFor(n, n.Get("bind") ?? "");
                    if (b != null) lines.Add("SetColorPicker(" + E(n) + ", " + AuiNaming.Field(b.Name) + ");");
                }
                foreach (AuiNestedView nv in _info.NestedViews)
                {
                    if (InTemplate(nv.Node)) continue;   // slot instances are configured after CreateView
                    AuiViewInfo child = _ctx.ChildInfo != null ? _ctx.ChildInfo(nv.ViewName) : null;
                    foreach (AuiAttribute a in nv.Node.Attributes)
                    {
                        if (AuiSchema.IsCommonAttribute(a.Name) || a.Name.StartsWith("on-")) continue;
                        if (AuiAnalyzer.IsBindingValue(a.Value))
                        {
                            AuiBinding b = BindingFor(nv.Node, a.Value);
                            if (b != null) lines.Add("if (" + nv.FieldName + " != null) " + nv.FieldName + "." + AuiNaming.Pascal(a.Name) + " = " + AuiNaming.Field(b.Name) + ";");
                            continue;
                        }
                        AuiBinding cb = child != null ? child.FindBinding(a.Name, null) : null;
                        string lit;
                        if (cb == null) { _d.Warning(AuiCodes.UnknownAttribute, "<" + nv.ViewName + "> has no binding '" + a.Name + "'.", a.Line, a.Column, a.Name.Length); continue; }
                        switch (cb.Type)
                        {
                            case AuiBindingType.Bool: lit = a.Value == "true" ? "true" : "false"; break;
                            case AuiBindingType.Float: lit = a.Value + "f"; break;
                            case AuiBindingType.Int: lit = a.Value; break;
                            default: lit = Lit(a.Value); break;
                        }
                        lines.Add("if (" + nv.FieldName + " != null) " + nv.FieldName + "." + cb.PropertyName + " = " + lit + ";");
                    }
                }
                if (lines.Count == 0) return;
                Open("protected override void _AfterStart()");
                foreach (string s in lines) L(s);
                Close();
                L();
            }

            private void EmitInputResult()
            {
                if (_inputs.Count == 0) return;
                Open("public override void _OnInputResult()");
                foreach (AuiNode n in _inputs)
                {
                    AuiBinding b = BindingFor(n, n.Get("bind") ?? "");
                    string h = n.Get("onsubmit"), change = n.Get("onchange");
                    bool inRow = Stride(n) > 0;
                    // A url input's bound string is the URL's text (for display); its handler gets
                    // the VRCUrl the panel read off VRChat's field, which is the only loadable form.
                    bool url = AuiAnalyzer.IsUrlInput(n);
                    if (!inRow)
                    {
                        Open("if (inputResultId == " + E(n) + ")");
                        if (change != null) L("bool changed = _AuiInputValueChanged(inputResultId, inputResult);");
                        if (b != null) L(b.PropertyName + " = inputResult;");
                        else L("RenderInput(" + E(n) + ", Escape(inputResult));");
                        string payload = url ? "inputResultUrl" : b != null ? AuiNaming.Field(b.Name) : "Escape(inputResult)";
                        if (change != null)
                        {
                            L((url ? "VRCUrl" : "string") + " submitted = " + payload + ";");
                            L("if (changed) " + change + "(submitted);");
                            if (h != null) L(h + "(submitted);");
                        }
                        else if (h != null) L(h + "(" + payload + ");");
                        L("return;");
                        Close();
                    }
                    else
                    {
                        AuiRepeatInfo r = RepeatOf(n);
                        int b0 = E(n), st = Stride(n);
                        Open("if (inputResultId >= " + b0 + " && inputResultId < " + (b0 + st * r.Max) + " && (inputResultId - " + b0 + ") % " + st + " == 0)");
                        L("int row = (inputResultId - " + b0 + ") / " + st + ";");
                        if (change != null) L("bool changed = _AuiInputValueChanged(inputResultId, inputResult);");
                        L("string v = Escape(inputResult);");
                        L("RenderInput(inputResultId, v);");
                        if (change != null)
                        {
                            if (url) L("VRCUrl submitted = inputResultUrl;");
                            L("if (changed) " + change + "(row, " + (url ? "submitted" : "v") + ");");
                        }
                        if (h != null) L(h + "(row, " + (url ? change != null ? "submitted" : "inputResultUrl" : "v") + ");");
                        L("return;");
                        Close();
                    }
                }
                Close();
                L();
            }

            /// <summary>
            /// A &lt;colorpicker&gt; reports through the view's colorResult fields (written by
            /// AuiColorPicker, which has no signal). The bound value is stored and every OTHER use
            /// of the binding repainted; the picker itself is not written back, because its own
            /// hue would be lost on a round trip through RGB at zero saturation.
            /// </summary>
            private void EmitColorResult()
            {
                var pickers = new List<AuiNode>();
                foreach (AuiNode n in _info.Doc.Nodes) if (n.Tag == "colorpicker" && E(n) >= 0 && Stride(n) == 0) pickers.Add(n);
                if (pickers.Count == 0) return;
                Open("public override void _OnColorResult()");
                foreach (AuiNode n in pickers)
                {
                    AuiBinding b = BindingFor(n, n.Get("bind") ?? "");
                    string change = n.Get("onchange"), input = n.Get("oninput");
                    Open("if (colorResultElem == " + E(n) + ")");
                    if (b != null)
                    {
                        L(AuiNaming.Field(b.Name) + " = colorResult;");
                        foreach (AuiBindingUse u in b.Uses)
                            if (u.Node != n) EmitApplyUse(b, u, AuiNaming.Field(b.Name), null);
                    }
                    if (change != null) L("if (colorResultFinal) " + change + "(colorResult);");
                    if (input != null) L("if (!colorResultFinal) " + input + "(colorResult);");
                    L("return;");
                    Close();
                }
                Close();
                L();
            }

            private void EmitDispatch()
            {
                // Group handlers by kind.
                var click = new List<AuiHandler>();
                var value = new List<AuiHandler>();
                var pointer = new List<AuiHandler>();
                foreach (AuiHandler h in _info.Handlers)
                {
                    if (h.Node.IsComponentTag) continue;
                    switch (h.Event)
                    {
                        case "onclick": case "onselect": click.Add(h); break;
                        case "onchange":
                            if (h.Node.Tag == "toggle") click.Add(h);
                            else if (h.Node.Tag == "slider") value.Add(h);
                            break; // select/tabs go through their own overrides, a colorpicker through _OnColorResult
                        case "oninput": break; // colorpicker: _OnColorResult
                        case "onsubmit": break; // input result path
                        case "onclose": case "onopen": break; // modal path (_OnModalChanged)
                        default: pointer.Add(h); break;
                    }
                }
                // Toggles without a handler still need their binding field refreshed on click.
                var toggleBindings = new List<AuiNode>();
                foreach (AuiNode n in _info.Doc.Nodes) if (n.Tag == "toggle" && n.Get("bind") != null) toggleBindings.Add(n);

                // Bound sliders are writable controls even without a user handler.
                var boundSliders = new List<AuiNode>();
                foreach (AuiNode n in _sliders)
                {
                    AuiBinding b = BindingFor(n, n.Get("bind") ?? "");
                    if (!n.HasAttribute("onchange") && b != null && !b.IsItem) boundSliders.Add(n);
                }
                var presentationActions = new List<AuiNode>();
                foreach (AuiNode n in _info.Doc.Nodes)
                    if (PresentationAction(n) != null) presentationActions.Add(n);
                if (click.Count + value.Count + pointer.Count + toggleBindings.Count + boundSliders.Count + presentationActions.Count == 0) return;
                Open("protected override void _Dispatch(int id, int kind)");
                Open("if (kind == SIG_CLICK)");
                EmitClickDispatch(click, toggleBindings, presentationActions);
                L("return;");
                Close();
                if (value.Count + boundSliders.Count > 0)
                {
                    Open("if (kind == SIG_VALUE)");
                    foreach (AuiHandler h in value) EmitValueCase(h);
                    foreach (AuiNode n in boundSliders)
                    {
                        AuiBinding b = BindingFor(n, n.Get("bind"));
                        string ex = Ex(n, Stride(n) > 0 ? "row" : null);
                        EmitSignalCase(n, null, b.PropertyName + " = elemSliders[" + ex + "].value", null);
                    }
                    L("return;");
                    Close();
                }
                if (pointer.Count > 0)
                {
                    foreach (AuiHandler h in pointer)
                    {
                        string sigKind = h.Event == "onhover" ? "SIG_ENTER" : h.Event == "onleave" ? "SIG_EXIT" : h.Event == "onpress" ? "SIG_DOWN" : "SIG_UP";
                        EmitSignalCase(h.Node, "kind == " + sigKind, h.Name + "(" + (h.HasRow ? "row" : "") + ")", null);
                    }
                }
                Close();
                L();
            }

            // These calls deliberately use notify=true: the current page/modal hook
            // publishes typed state and invokes its normal lifecycle handler exactly once.
            private static string FloatLiteral(float value)
                => value.ToString("R", System.Globalization.CultureInfo.InvariantCulture) + "f";

            private string PresentationAction(AuiNode n)
            {
                if (n.Tag != "button") return null;
                string historyGroup = n.Get("page-back") ?? n.Get("page-forward");
                if (historyGroup != null)
                    foreach (AuiPageGroup g in _info.PageGroups)
                        if (g.Id == historyGroup && NativePageGroups.HistoryCapacity(g) > 0)
                            return "Go" + (n.HasAttribute("page-forward") ? "Forward" : "Back") + g.PascalId + "()";
                string page = n.Get("page-link");
                if (page != null)
                {
                    foreach (AuiPageGroup g in _info.PageGroups)
                    {
                        int p = g.IndexOfPage(page);
                        if (p >= 0) return "SelectPage(" + GroupIndex(g) + ", " + p + ", true)";
                    }
                }
                string notice = n.Get("show-notice") ?? n.Get("hide-notice");
                if (notice != null)
                {
                    AuiNode panel = _info.Doc.FindById(notice);
                    if (panel != null && panel.Get("notice") == "true")
                    {
                        AuiBinding b = BindingFor(panel, panel.Get("if"));
                        if (b != null && !b.IsItem && b.Type == AuiBindingType.Bool)
                            return b.PropertyName + " = " + (n.HasAttribute("show-notice") ? "true" : "false");
                    }
                }
                string modal = n.Get("open-modal") ?? n.Get("close-modal");
                if (modal != null)
                    for (int i = 0; i < _info.Modals.Count; i++)
                        if (_info.Modals[i].Id == modal)
                        {
                            if (n.HasAttribute("open-modal") && NativeModal.Popup(_info.Modals[i]) && NativeModal.Anchored(_info.Modals[i]))
                                return "OpenModalPopup(" + i + ", " + Ex(n, Stride(n) > 0 ? "row" : null) + ")";
                            return "SetModal(" + i + ", " + (n.HasAttribute("open-modal") ? "true" : "false") + ", true)";
                        }
                return null;
            }

            private void EmitClickDispatch(List<AuiHandler> click, List<AuiNode> toggleBindings, List<AuiNode> presentationActions)
            {
                var done = new HashSet<AuiNode>();
                foreach (AuiHandler h in click)
                {
                    AuiNode n = h.Event == "onselect" ? (h.Repeat != null ? h.Repeat.Template : null) : h.Node;
                    if (n == null) continue;
                    string call;
                    if (h.Node.Tag == "toggle")
                    {
                        AuiBinding b = BindingFor(h.Node, h.Node.Get("bind") ?? "");
                        string bind = b != null && !b.IsItem ? (b.Uses.Count > 1 || VisibilityPresentationBinding(b) ? b.PropertyName : AuiNaming.Field(b.Name)) + " = GetToggle(" + Ex(h.Node, Stride(h.Node) > 0 ? "row" : null) + "); " : "";
                        call = bind + h.Name + "(" + (h.HasRow ? "row, " : "") + "GetToggle(" + Ex(h.Node, Stride(h.Node) > 0 ? "row" : null) + "))";
                        done.Add(h.Node);
                    }
                    else call = h.Name + "(" + (h.HasRow ? "row" : "") + ")";
                    if (h.Event == "onclick")
                    {
                        string action = PresentationAction(n);
                        // Let the application prepare the bound content before the overlay opens.
                        if (action != null)
                        {
                            // A row handler may replace the visible window before returning. Do
                            // not attach the prepared context to a different record in that slot.
                            if (Stride(n) > 0 && action.StartsWith("OpenModalPopup("))
                            {
                                int repeat = RepeatIndex(RepeatOf(n));
                                string index = "RepeatDataIndex(" + repeat + ", row)";
                                call = "int popupDataIndex = " + index + "; " + call +
                                    "; if (popupDataIndex < 0 || popupDataIndex != " + index + ") return; " + action;
                            }
                            else call += "; " + action;
                            done.Add(n);
                        }
                    }
                    EmitSignalCase(n, null, call, null);
                }
                foreach (AuiNode n in toggleBindings)
                {
                    if (done.Contains(n) || Stride(n) > 0) continue;
                    AuiBinding b = BindingFor(n, n.Get("bind"));
                    if (b == null) continue;
                    EmitSignalCase(n, null, (b.Uses.Count > 1 || VisibilityPresentationBinding(b) ? b.PropertyName : AuiNaming.Field(b.Name)) + " = GetToggle(" + E(n) + ")", null);
                }
                foreach (AuiNode n in presentationActions)
                    if (!done.Contains(n)) EmitSignalCase(n, null, PresentationAction(n), null);
            }

            private static bool HasSharedConsumers(AuiBinding b)
                => b != null && !b.IsItem && b.Uses.Count > 1;

            private void EmitValueCase(AuiHandler h)
            {
                AuiNode n = h.Node;
                AuiBinding b = BindingFor(n, n.Get("bind") ?? "");
                string ex = Ex(n, Stride(n) > 0 ? "row" : null);
                var sb = new StringBuilder();
                bool shared = HasSharedConsumers(b);
                if (shared)
                {
                    // Snapshot the input before publishing to other controls. The setter is
                    // silent, so handlers observe the new shared state without recursive events.
                    sb.Append("float changedValue = elemSliders[").Append(ex).Append("].value; ");
                    sb.Append(b.PropertyName).Append(" = changedValue; ");
                }
                else
                {
                    if (b != null && !b.IsItem) sb.Append(AuiNaming.Field(b.Name)).Append(" = elemSliders[").Append(ex).Append("].value; ");
                    sb.Append(RenderName(n)).Append("(").Append(Stride(n) > 0 ? "row" : "").Append("); ");
                }
                sb.Append(h.Name).Append("(").Append(h.HasRow ? "row, " : "");
                if (shared) sb.Append("changedValue)");
                else sb.Append("elemSliders[").Append(ex).Append("].value)");
                EmitSignalCase(n, null, sb.ToString(), null);
            }

            /// <summary>Emit `if (id == S) { call; return; }`, or the row arithmetic when the node sits in a repeat.</summary>
            private void EmitSignalCase(AuiNode n, string extraCondition, string call, string unused)
            {
                int e = E(n);
                if (e < 0) return;
                int sig = _map.SignalOf[e];
                if (sig < 0)
                {
                    _d.Error(AuiCodes.HandlerNotIdentifier, "<" + n.Tag + "> has a handler but no signal; this is a compiler bug.", n.Line, n.Column, 1);
                    return;
                }
                string cond = extraCondition != null ? extraCondition + " && " : "";
                if (Stride(n) == 0)
                {
                    L("if (" + cond + "id == " + sig + ") { " + call + "; return; }");
                    return;
                }
                AuiRepeatInfo r = RepeatOf(n);
                int sigBase = _map.RepeatSignalBase[r.Node.Index];
                int sigStride = _map.RepeatSignalStride[r.Node.Index];
                int off = sig - sigBase;
                Open("if (" + cond + "id >= " + sigBase + " && id < " + (sigBase + sigStride * r.Max) + " && (id - " + sigBase + ") % " + sigStride + " == " + off + ")");
                L("int row = (id - " + sigBase + ") / " + sigStride + ";");
                L("if (row >= GetRepeatCount(" + RepeatIndex(r) + ")) return;");
                L(call + ";");
                L("return;");
                Close();
            }

            private void EmitChildEvents()
            {
                var lines = new List<string>();
                foreach (AuiNestedView nv in _info.NestedViews)
                {
                    AuiViewInfo child = _ctx.ChildInfo != null ? _ctx.ChildInfo(nv.ViewName) : null;
                    foreach (AuiAttribute a in nv.Node.Attributes)
                    {
                        if (!a.Name.StartsWith("on-") || !AuiSchema.IsIdentifier(a.Value)) continue;
                        AuiEventDecl ev = child != null ? child.FindEvent(a.Name.Substring(3)) : null;
                        // A typed event hands the payload the child parked in its emit field.
                        string arg = ev == null || ev.Type == null ? "" : ev.Type == "string" ? "child.emitS" : ev.Type == "int" ? "child.emitI" : ev.Type == "float" ? "child.emitF" : "child.emitB";
                        // A view inside a template has one copy per instance: match by template, and pass the instance element first.
                        AuiRepeatInfo tr = RepeatOf(nv.Node);
                        if (tr != null && tr.IsTemplate)
                            lines.Add("if (eventName == " + Lit(a.Name.Substring(3)) + " && InstanceRowOfView(" + RepeatIndex(tr) + ", child) >= 0) { " + a.Value + "(InstanceElemOfView(" + RepeatIndex(tr) + ", child)" + (arg.Length > 0 ? ", " + arg : "") + "); return; }");
                        else
                            lines.Add("if (child == " + nv.FieldName + " && eventName == " + Lit(a.Name.Substring(3)) + ") { " + a.Value + "(" + arg + "); return; }");
                    }
                }
                if (lines.Count == 0) return;
                Open("public override void _OnChildEvent(AuiView child, string eventName)");
                foreach (string s in lines) L(s);
                Close();
                L();
            }
        }
    }
}
