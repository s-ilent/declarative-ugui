// Modified for Declarative uGUI: package-local test fixture resolution.
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Armagan.AUI.Core;
using NUnit.Framework;

namespace Armagan.AUI.Tests
{
    public class AuiCodegenTests
    {
        public const string Demo =
            "<view name=\"Demo\" width=\"400\" height=\"300\">\n" +
            "  <text id=\"title\" key=\"demo.title\" class=\"title\"/>\n" +
            "  <text id=\"greeting\" key=\"demo.greeting\" args=\"{playerName}\"/>\n" +
            "  <text text=\"{status}\" class=\"muted\"/>\n" +
            "  <button id=\"greet\" onclick=\"Greet\" key=\"demo.greet\" disabled=\"{busy}\" onhover=\"GreetHover\"/>\n" +
            "  <repeat id=\"rows\" max=\"3\" onselect=\"RowClick\">\n" +
            "    <panel class=\"row\"><text text=\"{item.name}\"/><button onclick=\"RowBuy\" key=\"demo.buy\"/><toggle bind=\"{item.fav}\" onchange=\"RowFav\"/></panel>\n" +
            "    <empty><text key=\"demo.empty\"/></empty>\n" +
            "  </repeat>\n" +
            "  <tabs bind=\"{page}\" onchange=\"PageChanged\"><tab page=\"first\" key=\"demo.tab1\"/><tab page=\"second\" key=\"demo.tab2\"/></tabs>\n" +
            "  <pages id=\"main\" default=\"second\">\n" +
            "    <page id=\"first\"><slider id=\"vol\" bind=\"{volume}\" onchange=\"VolumeChanged\" format-key=\"demo.volfmt\" decimals=\"1\"/></page>\n" +
            "    <page id=\"second\"><toggle id=\"mute\" bind=\"{muted}\" onchange=\"MuteChanged\" key=\"demo.mute\"/><input id=\"nick\" bind=\"{nick}\" onsubmit=\"NickSubmitted\" placeholder-key=\"demo.nickph\"/><panel if=\"{isVip}\"/></page>\n" +
            "  </pages>\n" +
            "  <select id=\"quality\" bind=\"{quality}\" onchange=\"QualityChanged\"><option value=\"low\" key=\"q.low\"/><option value=\"high\" key=\"q.high\"/></select>\n" +
            "  <LanguagePicker id=\"lp\" title=\"{playerName}\" compact=\"true\" on-picked=\"Picked\"/>\n" +
            "</view>";

        private static AuiViewInfo ChildInfo(string name)
        {
            if (name != "LanguagePicker") return null;
            var doc = AuiParser.Parse("<view name=\"LanguagePicker\"><text text=\"{title}\"/><panel if=\"{compact}\"/></view>", "LanguagePicker.aui");
            return AuiAnalyzer.Analyze(doc, new AuiAnalysisContext(), new AuiDiagnosticBag("LanguagePicker.aui"));
        }

        public static string Generate(string markup, out AuiDiagnosticBag bag, out AuiIndexMap map)
        {
            var doc = AuiParser.Parse(markup, "Demo.aui");
            bag = new AuiDiagnosticBag("Demo.aui");
            bag.AddRange(doc.Diagnostics);
            var sheets = new List<AuiStyleSheet> { AuiStyleParser.Parse(File.ReadAllText(Path.Combine(TestPaths.PackageRoot, "Tests/Editor/Fixtures~/Default.auis")), "Default.auis", AuiStyleTier.Theme) };
            var styles = new AuiStyleResolver(sheets).Resolve(doc, bag);
            var info = AuiAnalyzer.Analyze(doc, new AuiAnalysisContext { FileStem = "Demo", ViewExists = n => n == "LanguagePicker" }, bag);
            map = AuiIndexMap.Build(doc, info, styles);
            return AuiCodegen.Emit(info, map, new AuiCodegenContext { Hash = "test", ChildInfo = ChildInfo }, bag);
        }

        [Test]
        public void IndexMapAssignsRowsAndSignals()
        {
            AuiDiagnosticBag bag; AuiIndexMap map;
            Generate(Demo, out bag, out map);
            Assert.IsFalse(bag.HasErrors, string.Join("\n", bag.Items.Where(x => x.Severity == AuiSeverity.Error)));
            // view0 title1 greeting2 status3 greet4 repeat5 then 3 rows x (panel,text,button,toggle)=4 -> 6..17, empty18 emptytext19, tabs20 ...
            Assert.AreEqual(5, map.Base[5]);
            Assert.AreEqual(6, map.Base[6]);       // row template panel, instance 0
            Assert.AreEqual(4, map.Stride[6]);
            Assert.AreEqual(3, map.Copies[6]);
            Assert.AreEqual(18, map.Base[10]);     // <empty>
            Assert.AreEqual(0, map.SignalOf[4]);   // greet button is the first signal (view/title/greeting/status have none)
            Assert.IsTrue(map.SignalOf[6] >= 0);   // row root has a signal because of onselect
            Assert.AreEqual(map.SignalOf[6] + 3, map.SignalOf[10]);  // next row root, 3 signals per row (root, button, toggle)
            Assert.AreEqual(3, map.RepeatSignalStride[5]);
            Assert.IsTrue(map.PopupElem.Count == 1 && map.ScrimElem.Count == 1);
            Assert.AreEqual(AuiIndexMap.KIND_SCRIM, map.KindOf[map.ScrimElem.Values.First()]);
        }

        [Test]
        public void VirtualRepeatRetainsOriginalGeneratedRowSurface()
        {
            const string markup = "<view name=\"Demo\" backend=\"native\"><scroll><repeat id=\"rows\" max=\"10\" virtual=\"true\" onselect=\"Pick\"><panel><text text=\"{item.label}\"/></panel></repeat></scroll></view>";
            AuiDiagnosticBag bag; AuiIndexMap map;
            string src = Generate(markup, out bag, out map);
            Assert.IsFalse(bag.HasErrors, string.Join("\n", bag.Items.Where(x => x.Severity == AuiSeverity.Error)));
            StringAssert.Contains("public int RowsCount", src);
            StringAssert.Contains("public void SetRowsLabel(int row, string value)", src);
            StringAssert.Contains("Pick(row)", src);
            Generate(markup.Replace("backend=\"native\"","backend=\"baked\""),out bag,out map);
            Assert.IsTrue(bag.HasErrors,"The baked solver must not silently ignore virtual=true.");
        }

        [Test]
        public void OutputIsDeterministic()
        {
            AuiDiagnosticBag b1, b2; AuiIndexMap m1, m2;
            string a = Generate(Demo, out b1, out m1);
            string b = Generate(Demo, out b2, out m2);
            Assert.AreEqual(a, b);
        }

        [Test]
        public void OutputHasTheTypedSurface()
        {
            AuiDiagnosticBag bag; AuiIndexMap map;
            string src = Generate(Demo, out bag, out map);
            Assert.IsFalse(bag.HasErrors, string.Join("\n", bag.Items.Where(x => x.Severity == AuiSeverity.Error)));
            StringAssert.Contains("public partial class Demo : AuiView", src);
            StringAssert.Contains("public string PlayerName", src);
            StringAssert.Contains("public bool Busy", src);
            StringAssert.Contains("public float Volume", src);
            StringAssert.Contains("public int Page", src);
            StringAssert.Contains("public int Quality", src);
            StringAssert.Contains("public string Nick", src);
            StringAssert.Contains("public bool IsVip", src);
            StringAssert.Contains("public int RowsCount", src);
            StringAssert.Contains("public void SetRowsName(int row, string value)", src);
            StringAssert.Contains("public void SetRowsFav(int row, bool value)", src);
            StringAssert.Contains("public const int E_TITLE = 1;", src);
            StringAssert.Contains("public const int ROWS_MAX = 3;", src);
            StringAssert.Contains("public const int MAIN_SECOND = 1;", src);
            StringAssert.Contains("public LanguagePicker childLanguagePickerLp;", src);
            StringAssert.Contains("Greet();", src);
            StringAssert.Contains("RowBuy(row);", src);
            StringAssert.Contains("RowClick(row);", src);
            StringAssert.Contains("RowFav(row, GetToggle(", src);
            StringAssert.Contains("VolumeChanged(elemSliders[", src);
            StringAssert.Contains("MuteChanged(GetToggle(", src);
            StringAssert.Contains("NickSubmitted(_nick);", src);
            StringAssert.Contains("PageChanged(page);", src);
            StringAssert.Contains("QualityChanged(index);", src);
            StringAssert.Contains("Picked();", src);
            StringAssert.Contains("GreetHover();", src);
            StringAssert.Contains("childLanguagePickerLp.Title = _playerName;", src);
            StringAssert.Contains("childLanguagePickerLp.Compact = true;", src);
            StringAssert.Contains("Fill1(lang.Get(elemKey[2]), \"{playerName}\", _playerName)", src);
            StringAssert.DoesNotContain("partial void", src);
            StringAssert.DoesNotContain("[NonSerialized]", src);
        }

        [Test]
        public void RawImageBindsTextureAndUv()
        {
            const string markup =
                "<view name=\"Demo\" width=\"400\" height=\"300\">\n" +
                "  <rawimage id=\"cover\" texture=\"{cover}\" uv=\"{coverUv}\"/>\n" +
                "  <repeat id=\"results\" max=\"4\">\n" +
                "    <panel><rawimage texture=\"{item.thumb}\" uv=\"{item.uv}\"/><text text=\"{item.title}\"/></panel>\n" +
                "  </repeat>\n" +
                "</view>";
            AuiDiagnosticBag bag; AuiIndexMap map;
            string src = Generate(markup, out bag, out map);
            Assert.IsFalse(bag.HasErrors, string.Join("\n", bag.Items.Where(x => x.Severity == AuiSeverity.Error)));
            StringAssert.Contains("public Texture Cover", src);
            StringAssert.Contains("private Texture _cover = null;", src);
            StringAssert.Contains("public Rect CoverUv", src);
            StringAssert.Contains("private Rect _coverUv = new Rect(0f, 0f, 1f, 1f);", src);
            StringAssert.Contains("EnsureStartedT(value)", src);
            StringAssert.Contains("EnsureStartedR(value)", src);
            StringAssert.Contains("SetRawTexture(1, _cover);", src);
            StringAssert.Contains("public void SetResultsThumb(int row, Texture value)", src);
            StringAssert.Contains("public void SetResultsUv(int row, Rect value)", src);
            StringAssert.Contains("_auiStashT = value", src);
            StringAssert.Contains("_auiStashR = value", src);
            StringAssert.Contains("SetRawUv(", src);
        }

        [Test]
        public void ColorPickerBindsColorAndReportsBothEvents()
        {
            const string markup =
                "<view name=\"Demo\" width=\"400\" height=\"300\">\n" +
                "  <text text=\"{label}\" style=\"color: {tint}\"/>\n" +
                "  <colorpicker id=\"pick\" bind=\"{tint}\" min-value=\"0.3\" onchange=\"TintChanged\" oninput=\"TintDragged\"/>\n" +
                "</view>";
            AuiDiagnosticBag bag; AuiIndexMap map;
            string src = Generate(markup, out bag, out map);
            Assert.IsFalse(bag.HasErrors, string.Join("\n", bag.Items.Where(x => x.Severity == AuiSeverity.Error)));
            StringAssert.Contains("public Color Tint", src);
            StringAssert.Contains("SetColorPicker(2, _tint);", src);
            StringAssert.Contains("public override void _OnColorResult()", src);
            StringAssert.Contains("if (colorResultElem == 2)", src);
            StringAssert.Contains("_tint = colorResult;", src);
            StringAssert.Contains("if (colorResultFinal) TintChanged(colorResult);", src);
            StringAssert.Contains("if (!colorResultFinal) TintDragged(colorResult);", src);
            // The other use of the binding repaints; the picker is not written back from its own report.
            int report = src.IndexOf("_OnColorResult()");
            StringAssert.Contains("SetStyleBindingC(1", src.Substring(report));
            StringAssert.DoesNotContain("SetColorPicker", src.Substring(report, src.IndexOf("return;", report) - report));
        }

        [Test]
        public void ColorPickerRejectsARepeatAndABadMinValue()
        {
            AuiDiagnosticBag bag; AuiIndexMap map;
            Generate("<view name=\"Demo\" width=\"400\" height=\"300\"><repeat id=\"r\" max=\"2\"><panel><colorpicker bind=\"{item.c}\"/></panel></repeat></view>", out bag, out map);
            Assert.IsTrue(bag.Items.Any(x => x.Code == AuiCodes.ElementNotAllowedHere), string.Join("\n", bag.Items));
            Generate("<view name=\"Demo\" width=\"400\" height=\"300\"><colorpicker bind=\"{c}\" min-value=\"1\"/></view>", out bag, out map);
            Assert.IsTrue(bag.Items.Any(x => x.Code == AuiCodes.BadAttributeValue), string.Join("\n", bag.Items));
        }

        [Test]
        public void RawImageRejectsLiteralTexture()
        {
            AuiDiagnosticBag bag; AuiIndexMap map;
            Generate("<view name=\"Demo\" width=\"400\" height=\"300\"><rawimage texture=\"logo.png\"/></view>", out bag, out map);
            Assert.IsTrue(bag.Items.Any(x => x.Code == AuiCodes.BadBindingSyntax), string.Join("\n", bag.Items));
        }

        [Test]
        public void RichTextBindingIsNotEscaped()
        {
            const string markup =
                "<view name=\"Demo\" width=\"400\" height=\"300\">\n" +
                "  <text rich=\"true\" text=\"{bio}\"/>\n" +
                "  <text text=\"{status}\"/>\n" +
                "  <repeat id=\"rows\" max=\"2\"><panel><text rich=\"true\" text=\"{item.line}\"/></panel></repeat>\n" +
                "</view>";
            AuiDiagnosticBag bag; AuiIndexMap map;
            string src = Generate(markup, out bag, out map);
            Assert.IsFalse(bag.HasErrors, string.Join("\n", bag.Items.Where(x => x.Severity == AuiSeverity.Error)));
            Assert.IsFalse(bag.Items.Any(x => x.Code == AuiCodes.RichBindingShared), string.Join("\n", bag.Items));
            StringAssert.Contains("public string Bio", src);
            StringAssert.Contains("_bio = EnsureStartedS(value);", src);
            // A plain binding beside it keeps the old contract.
            StringAssert.Contains("_status = Escape(EnsureStartedS(value));", src);
            int set = src.IndexOf("public void SetRowsLine(int row, string value)");
            Assert.IsTrue(set >= 0, src);
            int next = src.IndexOf("public ", set + 1);
            string body = next > set ? src.Substring(set, next - set) : src.Substring(set);
            StringAssert.DoesNotContain("Escape(", body);
            StringAssert.Contains(", value);", body);
        }

        [Test]
        public void RichTextBindingSharedWithAPlainUseStaysEscaped()
        {
            const string markup =
                "<view name=\"Demo\" width=\"400\" height=\"300\">\n" +
                "  <text rich=\"true\" text=\"{bio}\"/>\n" +
                "  <text text=\"{bio}\"/>\n" +
                "</view>";
            AuiDiagnosticBag bag; AuiIndexMap map;
            string src = Generate(markup, out bag, out map);
            Assert.IsTrue(bag.Items.Any(x => x.Code == AuiCodes.RichBindingShared), string.Join("\n", bag.Items));
            StringAssert.Contains("_bio = Escape(EnsureStartedS(value));", src);
        }

        [Test]
        public void RawImageMaskTakesCircleOrNone()
        {
            AuiDiagnosticBag bag; AuiIndexMap map;
            Generate("<view name=\"Demo\" width=\"400\" height=\"300\"><rawimage texture=\"{t}\" mask=\"circle\"/><rawimage texture=\"{u}\" mask=\"none\"/></view>", out bag, out map);
            Assert.IsFalse(bag.Items.Any(x => x.Code == AuiCodes.BadAttributeValue || x.Code == AuiCodes.UnknownAttribute), string.Join("\n", bag.Items));
            Generate("<view name=\"Demo\" width=\"400\" height=\"300\"><rawimage texture=\"{t}\" mask=\"rounded\"/></view>", out bag, out map);
            Assert.IsTrue(bag.Items.Any(x => x.Code == AuiCodes.BadAttributeValue), string.Join("\n", bag.Items));
        }

        [TestCase(AuiRuntimeTarget.Managed)]
        [TestCase(AuiRuntimeTarget.Udon)]
        public void StreamedPrefabFingerprintMatchesLegacySerialization(AuiRuntimeTarget target)
        {
            // Enough authored data to cross several hash-buffer boundaries,
            // including supplementary Unicode, repeats, a dynamic class and
            // per-state styles. Compare the original byte-stream algorithm.
            string markup="<view name=\"Demo\" width=\"400\" height=\"800\">"+
                "<style>:root { --accent: #abc } .row { background: var(--accent); gap: 4 } .row:hover { color: #def } .dynamic { color: #123 }</style>"+
                "<repeat id=\"rows\" max=\"3\"><panel class=\"row\"><text text=\"{item.label}\"/></panel></repeat>"+
                string.Concat(Enumerable.Range(0,60).Select(i=>"<text id=\"t"+i+"\">日本語 😀 "+new string('a',160)+"</text>"))+"</view>";
            var result=AuiCompiler.Compile(markup,"Demo.aui",new AuiCompileOptions{RuntimeTarget=target,ReadFile=_=>null});
            Assert.IsFalse(result.HasErrors,string.Join("\n",result.Diagnostics.Items));
            string emitted=AuiCodegen.Emit(result.Info,result.Map,new AuiCodegenContext{Target=target,ClassNames=result.Rules.ClassNames},new AuiDiagnosticBag("Demo.aui"));
            Assert.Greater(emitted.Length+markup.Length,8192);
            Assert.AreEqual(LegacyPrefabHash(result,emitted),result.Hash);
            string hash=LegacySha1(emitted);
            string header=AuiCodegen.HeaderPrefix;
            int at=emitted.IndexOf(header+"\n",System.StringComparison.Ordinal)+header.Length;
            string patched=emitted.Substring(0,at)+hash+emitted.Substring(at);
            int type=patched.IndexOf(" : AuiView\n",System.StringComparison.Ordinal);
            int line=patched.IndexOf('\n',patched.IndexOf('{',type));
            patched=patched.Insert(line+1,"        public const string AuiControllerSourceSignature = \""+hash+"\";\n"+
                "        [HideInInspector] public string auiControllerSignature = \""+hash+"\";\n");
            Assert.AreEqual(patched,result.GeneratedSource);
        }

        [Test]
        public void StreamedSha1PreservesUnicodeAtChunkBoundaries()
        {
            foreach(string value in new[]{
                "", "short", new string('a',4095)+"😀"+new string('漢',4094)+"😀",
                new string('x',4095)+"\uD800"+new string('y',4096)+"\uDC00",
                new string('z',8192)
            })
                Assert.AreEqual(LegacySha1(value),AuiCompiler.Sha1(value));
        }

        private static string LegacySha1(string value)
        {
            using var sha=System.Security.Cryptography.SHA1.Create();
            return System.BitConverter.ToString(sha.ComputeHash(Encoding.UTF8.GetBytes(value))).Replace("-","").ToLowerInvariant();
        }

        // Frozen reference serialization, intentionally not routed through the
        // streaming implementation. Any future fingerprint format change must
        // update this compatibility test deliberately.
        private static string LegacyPrefabHash(AuiCompileResult r, string generated)
        {
            var sb = new StringBuilder();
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
            foreach (AuiResolvedStyle s in r.Styles)
            {
                var keys = new List<string>(s.Values.Keys);
                keys.Sort(string.CompareOrdinal);
                foreach (string k in keys) sb.Append(k).Append('=').Append(s.Values[k]).Append(';');
                var states = new List<string>(s.States.Keys);
                states.Sort(string.CompareOrdinal);
                foreach (string st in states)
                {
                    sb.Append(':').Append(st).Append('{');
                    var sk = new List<string>(s.States[st].Keys);
                    sk.Sort(string.CompareOrdinal);
                    foreach (string k in sk) sb.Append(k).Append('=').Append(s.States[st][k]).Append(';');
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
            return LegacySha1(sb.ToString());
        }

        private static void AppendRules(StringBuilder sb, AuiRuleTable t)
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

        private static void AppendInts(StringBuilder sb, int[] a)
        {
            sb.Append('[');
            if (a != null) foreach (int i in a) sb.Append(i).Append(',');
            sb.Append(']');
        }

        private static void AppendStrings(StringBuilder sb, string[] a)
        {
            sb.Append('[');
            if (a != null) foreach (string s in a) sb.Append(s).Append('');
            sb.Append(']');
        }


        [Test]
        public void GoldenFile()
        {
            AuiDiagnosticBag bag; AuiIndexMap map;
            string src = Generate(Demo, out bag, out map);
            string dir = Path.Combine(TestPaths.PackageRoot, "Tests/Editor/Golden");
            string path = Path.Combine(dir, "Demo.g.cs.txt");
            // Declarative uGUI: leave installed fixtures immutable; write review output to the project Temp folder.
            Assert.IsTrue(File.Exists(path), "Missing reviewed golden fixture: " + path);
            string expected = File.ReadAllText(path).Replace("\r\n", "\n");
            string actual = src.Replace("\r\n", "\n");
            if (expected != actual)
            {
#if DUI_STANDALONE_TESTS
                string outputDir = System.Environment.GetEnvironmentVariable("DUI_TEST_ARTIFACTS")
                    ?? TestContext.CurrentContext.WorkDirectory;
#else
                string outputDir = Path.Combine(UnityEngine.Application.dataPath, "../Temp/DeclarativeUGUI");
#endif
                Directory.CreateDirectory(outputDir);
                string actualPath = Path.Combine(outputDir, "Demo.g.cs.actual.txt");
                File.WriteAllText(actualPath, src);
                Assert.Fail("Generated code differs from the reviewed golden fixture. Review " + actualPath);
            }
        }

        [Test]
        public void ReservedBindingNameIsReported()
        {
            AuiDiagnosticBag bag; AuiIndexMap map;
            Generate("<view name=\"Demo\"><text text=\"{content}\"/></view>", out bag, out map);
            Assert.IsTrue(bag.Items.Any(x => x.Code == AuiCodes.BadBindingSyntax && x.Message.Contains("collides")));
        }
    }
}
