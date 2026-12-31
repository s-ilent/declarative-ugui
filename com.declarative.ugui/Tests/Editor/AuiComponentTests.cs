using System.Collections.Generic;
using System.Linq;
using Armagan.AUI.Core;
using NUnit.Framework;

namespace Armagan.AUI.Tests
{
    public class AuiComponentTests
    {
        private static AuiCompileResult Compile(string markup, string sheet = "", System.Func<string, AuiViewInfo> childInfo = null, bool authoringOnly = false)
        {
            var opt = new AuiCompileOptions
            {
                AuthoringOnly = authoringOnly,
                Measurer = new AuiApproxTextMeasurer(),
                ReadFile = p => p.EndsWith("V.auis") ? sheet : null,
                ViewExists = n => childInfo != null && childInfo(n) != null,
                ChildInfo = childInfo,
            };
            return AuiCompiler.Compile(markup, "C:/tmp/V.aui", opt);
        }

        [Test]
        public void InlineComponentExpandsWithPropSubstitution()
        {
            AuiCompileResult r = Compile(
                "<view name=\"V\" width=\"300\" height=\"200\">" +
                "<component name=\"Card\"><prop name=\"title\"/><prop name=\"tone\" default=\"muted\"/><prop name=\"icon\" type=\"string\" default=\"zap\"/>" +
                "<panel class=\"card {tone}\"><text id=\"label\">{title}</text><button id=\"go\" icon=\"{icon}\" onclick=\"Go\"/></panel></component>" +
                "<Card id=\"a\" title=\"First\"/><Card id=\"b\" title=\"Second\" tone=\"title\" class=\"row\" style=\"gap: 3\"/><Card title=\"{bound}\"/>" +
                "</view>",
                ".card { padding: 4 } .muted { color: #888 } .title { font: 600 26 } .row { gap: 1 }");
            Assert.IsFalse(r.HasErrors, string.Join("\n", r.Diagnostics.Items));
            Assert.AreEqual(0, r.Doc.Nodes.Count(n => n.Tag == "component" || n.Tag == "prop"), "declarations are lifted");
            Assert.AreEqual(3, r.Doc.Root.Children.Count);
            AuiNode a = r.Doc.FindById("a");
            Assert.AreEqual("panel", a.Tag);
            Assert.AreEqual("card muted", a.Get("class"));
            Assert.AreEqual("First", r.Doc.FindById("a_label").Text);
            Assert.AreEqual("zap", r.Doc.FindById("a_go").Get("icon"));
            AuiNode b = r.Doc.FindById("b");
            Assert.AreEqual("card title row", b.Get("class"));
            Assert.AreEqual("gap: 3", b.Get("style"));
            Assert.AreEqual("Second", r.Doc.FindById("b_label").Text);
            // a {binding} passed through a prop reaches the clone as a host binding
            AuiBinding bound = r.Info.FindBinding("bound", null);
            Assert.IsNotNull(bound);
            Assert.AreEqual(AuiBindingType.String, bound.Type);
            // indices are contiguous after expansion
            for (int i = 0; i < r.Doc.Nodes.Count; i++) Assert.AreEqual(i, r.Doc.Nodes[i].Index);
            Assert.IsTrue(r.Doc.Nodes.Any(n => n.ExpandedFrom != null));
            // the handler is the host's: one use per clone, all with the same signature
            Assert.AreEqual(3, r.Info.Handlers.Count(h => h.Name == "Go"));
            Assert.IsTrue(r.Info.Handlers.Where(h => h.Name == "Go").All(h => h.Signature == "void Go()"));
        }

        [TestCase(false)]
        [TestCase(true)]
        public void RepeatedPageComponentsKeepTheirOwnNavigation(bool authoringOnly)
        {
            var r = Compile("<view name=\"V\" id=\"root\" width=\"500\" height=\"400\" style=\"align: stretch; gap: 8\">" +
                "<component name=\"Library\"><prop name=\"caption\"/>" +
                "<panel style=\"height: 160; align: stretch\"><tabs id=\"nav\" for=\"pages\" style=\"height: 32\">" +
                "<tab id=\"firstTab\" page=\"first\">{caption}</tab><tab id=\"secondTab\" page=\"second\">Details</tab></tabs>" +
                "<pages id=\"pages\" default=\"second\" style=\"grow: 1\"><page id=\"first\"><text id=\"browseCopy\">Browse</text></page>" +
                "<page id=\"second\"" + (authoringOnly ? " initial-focus=\"play\"" : "") +
                "><button id=\"play\">Play</button></page></pages></panel></component>" +
                "<Library id=\"left\" caption=\"Albums\"/><Library id=\"right\" caption=\"Radio\"/></view>",
                authoringOnly: authoringOnly);
            Assert.IsFalse(r.HasErrors, string.Join("\n", r.Diagnostics.Items));
            foreach (string id in new[] { "left", "right" })
            {
                Assert.AreEqual(id + "_pages", r.Doc.FindById(id + "_nav").Get("for"));
                Assert.AreEqual(id + "_first", r.Doc.FindById(id + "_firstTab").Get("page"));
                Assert.AreEqual(id + "_second", r.Doc.FindById(id + "_pages").Get("default"));
                // Focus is a native-only presentation action, not a typed-runtime feature.
                Assert.AreEqual(authoringOnly ? id + "_play" : null, r.Doc.FindById(id + "_second").Get("initial-focus"));
                Assert.AreEqual(1, r.Info.PageGroups.Single(g => g.Id == id + "_pages").DefaultIndex);
            }
        }

        [Test]
        public void DialogRootAliasAndContextReferencesAreScoped()
        {
            var r = Compile("<view name=\"V\" id=\"root\" width=\"500\" height=\"400\">" +
                "<component name=\"Dialog\"><prop name=\"caption\"/><modal id=\"dialog\" enabled=\"false\" dismissable=\"true\" " +
                "initial-focus=\"close\" modal-text-to=\"title detail\" style=\"anchor: center; width: 200; height: 150\">" +
                "<text id=\"title\">{caption}</text><text id=\"detail\">Details</text>" +
                "<button id=\"close\" close-modal=\"dialog\">Close</button></modal></component>" +
                "<text id=\"source\">Album</text><text id=\"detail\">Artist</text>" +
                "<button id=\"openA\" open-modal=\"a\" modal-text-from=\"source detail\">A</button>" +
                "<button id=\"openB\" open-modal=\"b\" modal-text-from=\"source detail\">B</button>" +
                "<Dialog id=\"a\" caption=\"Album A\"/><Dialog id=\"b\" caption=\"Album B\"/></view>",
                authoringOnly: true);
            Assert.IsFalse(r.HasErrors, string.Join("\n", r.Diagnostics.Items));
            foreach (string id in new[] { "a", "b" })
            {
                Assert.AreEqual(id, r.Doc.FindById(id + "_close").Get("close-modal"));
                Assert.AreEqual(id + "_close", r.Doc.FindById(id).Get("initial-focus"));
                Assert.AreEqual(id + "_title " + id + "_detail", r.Doc.FindById(id).Get("modal-text-to"));
            }
            Assert.AreEqual("source detail", r.Doc.FindById("openA").Get("modal-text-from"));
        }

        [Test]
        public void NestedComponentCanForwardExplicitOuterReferenceWithoutRenamingTextOrBindings()
        {
            var r = Compile("<view name=\"V\" id=\"root\" width=\"500\" height=\"400\">" +
                "<component name=\"Dismiss\"><prop name=\"target\"/><button close-modal=\"{target}\">Done</button></component>" +
                "<component name=\"Dialog\"><prop name=\"caption\"/><modal id=\"dialog\" enabled=\"false\" dismissable=\"false\" " +
                "style=\"anchor: center; width: 200; height: 150\">" +
                "<text id=\"caption\">{caption}</text><Dismiss id=\"done\" target=\"@dialog\"/></modal></component>" +
                "<button id=\"open\" open-modal=\"a\">Open</button><Dialog id=\"a\" caption=\"dialog\"/></view>",
                authoringOnly: true);
            Assert.IsFalse(r.HasErrors, string.Join("\n", r.Diagnostics.Items));
            Assert.AreEqual("a", r.Doc.FindById("a_done").Get("close-modal"));
            Assert.AreEqual("dialog", r.Doc.FindById("a_caption").Text);
        }

        [Test]
        public void LocalSelectValuesAreScopedOnlyForPageNavigation()
        {
            var r = Compile("<view name=\"V\" id=\"root\" width=\"500\" height=\"400\"><component name=\"Shelf\">" +
                "<panel style=\"width: 250; height: 200; align: stretch\">" +
                "<select id=\"nav\"><option value=\"one\">One</option><option value=\"two\">Two</option></select>" +
                "<pages id=\"pages\" page-select=\"nav\" default=\"one\" style=\"grow: 1\">" +
                "<page id=\"one\"><select id=\"filter\"><option value=\"one\">One</option></select></page>" +
                "<page id=\"two\"><text id=\"twoCopy\">Two</text></page></pages></panel></component>" +
                "<Shelf id=\"s\"/></view>", authoringOnly: true);
            Assert.IsFalse(r.HasErrors, string.Join("\n", r.Diagnostics.Items));
            Assert.AreEqual("s_nav", r.Doc.FindById("s_pages").Get("page-select"));
            Assert.AreEqual("s_one", r.Doc.FindById("s_nav").Children[0].Get("value"));
            Assert.AreEqual("s_two", r.Doc.FindById("s_nav").Children[1].Get("value"));
            Assert.AreEqual("one", r.Doc.FindById("s_filter").Children[0].Get("value"));
        }

        [Test]
        public void ReusedDisclosureAndNoticeTargetsAreScoped()
        {
            var r = Compile("<view name=\"V\" id=\"root\" width=\"500\" height=\"400\"><component name=\"Section\">" +
                "<panel id=\"group\" style=\"align: stretch; gap: 4\">" +
                "<panel id=\"sectionOne\" style=\"align: stretch\"><toggle id=\"header\" disclosure=\"body\" disclosure-group=\"group\" checked=\"true\">Details</toggle>" +
                "<panel id=\"body\" style=\"align: stretch\"><text id=\"bodyCopy\">Details</text></panel></panel>" +
                "<panel id=\"sectionTwo\" style=\"align: stretch\"><toggle id=\"other\" disclosure=\"otherBody\" disclosure-group=\"group\">More</toggle>" +
                "<panel id=\"otherBody\" style=\"align: stretch\"><text id=\"otherCopy\">More</text></panel></panel>" +
                "<button id=\"save\" show-notice=\"saved\">Save</button><panel id=\"saved\" notice=\"true\" style=\"align: stretch\">" +
                "<button id=\"dismiss\" hide-notice=\"saved\">Dismiss</button></panel></panel></component>" +
                "<Section id=\"a\"/><Section id=\"b\"/></view>", authoringOnly: true);
            Assert.IsFalse(r.HasErrors, string.Join("\n", r.Diagnostics.Items));
            foreach (string id in new[] { "a", "b" })
            {
                Assert.AreEqual(id + "_body", r.Doc.FindById(id + "_header").Get("disclosure"));
                Assert.AreEqual(id, r.Doc.FindById(id + "_header").Get("disclosure-group"));
                Assert.AreEqual(id + "_saved", r.Doc.FindById(id + "_save").Get("show-notice"));
                Assert.AreEqual(id + "_saved", r.Doc.FindById(id + "_dismiss").Get("hide-notice"));
            }
        }

        [Test]
        public void UnknownPropAndChildrenAreErrors()
        {
            AuiCompileResult r = Compile("<view name=\"V\" width=\"300\" height=\"200\"><component name=\"Chip\"><prop name=\"label\"/><text>{label}</text></component><Chip labl=\"x\"><text>no</text></Chip></view>");
            Assert.IsTrue(r.Diagnostics.Items.Any(x => x.Code == AuiCodes.UnknownComponentProp && x.Message.Contains("Did you mean 'label'")), string.Join("\n", r.Diagnostics.Items));
            Assert.IsTrue(r.Diagnostics.Items.Any(x => x.Code == AuiCodes.ElementNotAllowedHere));
        }

        [Test]
        public void ComponentsCanUseComponents()
        {
            AuiCompileResult r = Compile("<view name=\"V\" width=\"300\" height=\"200\"><component name=\"Inner\"><prop name=\"t\"/><text>{t}</text></component><component name=\"Outer\"><prop name=\"t\"/><panel><Inner t=\"{t}\"/><Inner t=\"fixed\"/></panel></component><Outer id=\"o\" t=\"hello\"/></view>");
            Assert.IsFalse(r.HasErrors, string.Join("\n", r.Diagnostics.Items));
            AuiNode o = r.Doc.FindById("o");
            Assert.AreEqual(2, o.Children.Count);
            Assert.AreEqual("hello", o.Children[0].Text);
            Assert.AreEqual("fixed", o.Children[1].Text);
        }

        [Test]
        public void DeclaredPropsBecomeTypedBindingsWithDefaults()
        {
            AuiCompileResult r = Compile("<view name=\"V\" width=\"300\" height=\"200\"><prop name=\"title\" default=\"Hi\"/><prop name=\"count\" type=\"int\" default=\"3\"/><prop name=\"ratio\" type=\"float\" default=\"0.5\"/><prop name=\"on\" type=\"bool\" default=\"true\"/><event name=\"picked\" type=\"int\"/><event name=\"done\"/><text text=\"{title}\"/></view>");
            Assert.IsFalse(r.HasErrors, string.Join("\n", r.Diagnostics.Items));
            Assert.AreEqual(AuiBindingType.Int, r.Info.FindBinding("count", null).Type);
            Assert.IsTrue(r.Info.FindBinding("count", null).IsProp);
            Assert.AreEqual(2, r.Info.Events.Count);
            Assert.AreEqual("int", r.Info.FindEvent("picked").Type);
            Assert.IsNull(r.Info.FindEvent("done").Type);
            StringAssert.Contains("private string _title = \"Hi\";", r.GeneratedSource);
            StringAssert.Contains("private int _count = 3;", r.GeneratedSource);
            StringAssert.Contains("private float _ratio = 0.5f;", r.GeneratedSource);
            StringAssert.Contains("private bool _on = true;", r.GeneratedSource);
            StringAssert.Contains("public int Count", r.GeneratedSource);
        }

        [Test]
        public void HostValidatesPropsAndTypesEventHandlers()
        {
            AuiViewInfo child = Compile("<view name=\"Child\" width=\"100\" height=\"50\"><prop name=\"title\"/><prop name=\"count\" type=\"int\"/><event name=\"picked\" type=\"int\"/><event name=\"done\"/></view>").Info;
            System.Func<string, AuiViewInfo> lookup = n => n == "Child" ? child : null;
            AuiCompileResult r = Compile("<view name=\"V\" width=\"300\" height=\"200\"><Child id=\"c\" title=\"x\" count=\"{n}\" on-picked=\"Picked\" on-done=\"Done\" on-other=\"Other\" bogus=\"1\"/></view>", "", lookup);
            Assert.IsTrue(r.Diagnostics.Items.Any(x => x.Code == AuiCodes.UnknownComponentProp && x.Message.Contains("'bogus'")), string.Join("\n", r.Diagnostics.Items));
            Assert.IsTrue(r.Diagnostics.Items.Any(x => x.Code == AuiCodes.UnknownComponentProp && x.Message.Contains("'other'")));
            AuiHandler picked = r.Info.FindHandler("Picked");
            Assert.AreEqual("int", picked.ParamType);
            Assert.AreEqual("void Picked(int value)", picked.Signature);
            Assert.IsNull(r.Info.FindHandler("Done").ParamType);
            Assert.AreEqual(AuiBindingType.Int, r.Info.FindBinding("n", null).Type, "a bound prop takes the child's declared type");
            StringAssert.Contains("eventName == \"picked\") { Picked(child.emitI); return; }", r.GeneratedSource);
            StringAssert.Contains("eventName == \"done\") { Done(); return; }", r.GeneratedSource);
        }

        /// <summary>
        /// `max` on a select used to reserve nothing. The row count came from the authored
        /// options, so SetSelectOptionLabel refused every index past the last one written in the
        /// markup and said nothing about it.
        /// </summary>
        [Test]
        public void SelectMaxReservesRealOptionRows()
        {
            AuiCompileResult r = Compile(
                "<view name=\"V\" width=\"300\" height=\"200\">" +
                "<select id=\"s\" bind=\"{q}\" max=\"6\"><option value=\"a\" key=\"q.a\"/></select>" +
                "</view>");

            Assert.AreEqual(0, r.Diagnostics.Items.Count(x => x.Severity == AuiSeverity.Error),
                string.Join("\n", r.Diagnostics.Items));

            AuiSelectInfo sel = r.Info.Selects.Single();
            Assert.AreEqual(6, sel.Options.Count, "max=\"6\" must bake six rows, not the one that was authored");
            Assert.AreEqual(1, sel.Authored, "only the first row came from the markup");

            // Every reserved row is an element of its own, or they would all be the same object.
            for (int i = 1; i < 6; i++)
                Assert.AreNotEqual(r.Map.Elem(sel.Options[0], 0), r.Map.Elem(sel.Options[i], 0),
                    "reserved row " + i + " must have an element of its own");

            // A reserved row carries an empty label so the builder gives it a TMP to write into,
            // and an empty literal must not be reported as untranslated text.
            Assert.AreEqual("", sel.Options[1].Text);
            Assert.IsFalse(r.Diagnostics.Items.Any(x => x.Code == AuiCodes.LiteralTextInTranslatedView),
                "an empty label is not a translatable string");
        }

        /// <summary>A select with no max keeps exactly the rows it authored.</summary>
        [Test]
        public void InlineSelectInstancesReserveIndependentRowsAfterPropExpansion()
        {
            var r = Compile("<view name=\"V\" width=\"300\" height=\"200\">" +
                "<component name=\"Choice\"><prop name=\"capacity\" type=\"int\"/><prop name=\"selection\"/>" +
                "<select id=\"selector\" max=\"{capacity}\" bind=\"{selection}\"><option id=\"initial\" value=\"first\">First</option></select></component>" +
                "<Choice id=\"albums\" capacity=\"4\" selection=\"{albumIndex}\"/>" +
                "<Choice id=\"stations\" capacity=\"6\" selection=\"{stationIndex}\"/></view>");
            Assert.IsFalse(r.HasErrors, string.Join("\n", r.Diagnostics.Items));
            foreach (var entry in new[] { new { Id = "albums", Count = 4, Binding = "albumIndex" },
                                          new { Id = "stations", Count = 6, Binding = "stationIndex" } })
            {
                var select = r.Info.Selects.Single(s => s.Node.Id == entry.Id);
                Assert.AreEqual(entry.Count, select.Options.Count);
                Assert.AreEqual(1, select.Authored);
                Assert.AreEqual(entry.Id + "_initial", select.Options[0].Id);
                Assert.AreEqual(AuiBindingType.Int, r.Info.FindBinding(entry.Binding, null).Type);
                Assert.AreEqual(entry.Count, select.Options.Select(o => r.Map.Elem(o, 0)).Distinct().Count());
                for (int i = 1; i < entry.Count; i++)
                {
                    Assert.IsNull(select.Options[i].Id);
                    Assert.AreEqual("", select.Options[i].Text);
                    Assert.AreEqual("option@reserved-" + (i - 1), AuiAnalyzer.OptionObjectName(select.Node, select.Options[i], i));
                }
            }
        }

        [TestCase(8, false)]
        [TestCase(9, true)]
        public void ComponentDepthLimitCountsActualUnexpandedTemplates(int depth, bool tooDeep)
        {
            var markup = new System.Text.StringBuilder("<view name=\"V\" width=\"300\" height=\"200\">");
            for (int i = 0; i < depth; i++)
            {
                markup.Append("<component name=\"Layer").Append(i).Append("\">");
                if (i + 1 == depth) markup.Append("<text>Leaf</text>");
                else markup.Append("<Layer").Append(i + 1).Append("/>");
                markup.Append("</component>");
            }
            markup.Append("<Layer0 id=\"instance\"/></view>");
            var r = Compile(markup.ToString());
            Assert.AreEqual(tooDeep, r.Diagnostics.Items.Any(x => x.Code == AuiCodes.NestedViewCycle));
            if (!tooDeep)
            {
                Assert.IsFalse(r.HasErrors, string.Join("\n", r.Diagnostics.Items));
                Assert.AreEqual("Leaf", r.Doc.FindById("instance").Text);
            }
        }

        [Test]
        public void SelectWithoutMaxIsUnchanged()
        {
            AuiCompileResult r = Compile(
                "<view name=\"V\" width=\"300\" height=\"200\">" +
                "<select bind=\"{q}\"><option value=\"a\" key=\"q.a\"/><option value=\"b\" key=\"q.b\"/></select>" +
                "</view>");
            AuiSelectInfo sel = r.Info.Selects.Single();
            Assert.AreEqual(2, sel.Options.Count);
            Assert.AreEqual(2, sel.Authored);
        }
    }
}
