// SPDX-License-Identifier: MPL-2.0
using System.Linq;
using Armagan.AUI.Core;
using NUnit.Framework;

namespace Armagan.AUI.Tests
{
    public class ManagedCodegenTests
    {
        private const string Markup = "<view name=\"Demo\" width=\"400\" height=\"300\"><text text=\"{status}\"/><button onclick=\"Go\">Go</button><repeat id=\"rows\" max=\"3\" onselect=\"Pick\"><panel><text text=\"{item.label}\"/></panel></repeat><modal id=\"confirm\"><text>Confirm</text></modal></view>";

        private static AuiCompileResult Compile(string source, AuiRuntimeTarget target)
        {
            return AuiCompiler.Compile(source, "Demo.aui", new AuiCompileOptions { RuntimeTarget = target, ReadFile = _ => null });
        }

        [Test]
        public void TargetChangesOnlyControllerPlatformShell()
        {
            var udon = Compile(Markup, AuiRuntimeTarget.Udon);
            var managed = Compile(Markup, AuiRuntimeTarget.Managed);
            Assert.IsFalse(udon.HasErrors, string.Join("\n", udon.Diagnostics.Items));
            Assert.IsFalse(managed.HasErrors, string.Join("\n", managed.Diagnostics.Items));
            StringAssert.Contains("namespace Armagan.AUI.Managed.Generated", managed.GeneratedSource);
            StringAssert.DoesNotContain("UdonSharp", managed.GeneratedSource);
            StringAssert.DoesNotContain("VRC.SDKBase", managed.GeneratedSource);
            StringAssert.DoesNotContain("AuiInspectorBridge", managed.GeneratedSource);
            Assert.AreEqual(udon.Map.ElementCount, managed.Map.ElementCount);
            Assert.AreEqual(udon.Map.SignalCount, managed.Map.SignalCount);
            foreach (string member in new[] { "Status", "SetRowsLabel(int row, string value)", "OpenConfirm()", "Pick(row)", "Go()" })
            {
                StringAssert.Contains(member, udon.GeneratedSource);
                StringAssert.Contains(member, managed.GeneratedSource);
            }
            var defaultTarget = AuiCompiler.Compile(Markup, "Demo.aui", new AuiCompileOptions { ReadFile = _ => null });
            Assert.AreEqual(udon.GeneratedSource, defaultTarget.GeneratedSource);
            Assert.AreNotEqual(udon.GeneratedSource, managed.GeneratedSource);
        }

        [Test]
        public void InputEventsAndVisualEditsShareStableController()
        {
            const string source = "<view name=\"Demo\" width=\"400\" height=\"300\"><input id=\"query\" bind=\"{queryText}\" onchange=\"Changed\" onsubmit=\"Submitted\" maxlength=\"16\" style=\"height: 36\"/></view>";
            foreach (var target in new[] { AuiRuntimeTarget.Udon, AuiRuntimeTarget.Managed })
            {
                var result = Compile(source, target);
                var visual = Compile(source.Replace("height: 36", "height: 44; padding: 8"), target);
                Assert.IsFalse(result.HasErrors, string.Join("\n", result.Diagnostics.Items));
                Assert.IsFalse(visual.HasErrors, string.Join("\n", visual.Diagnostics.Items));
                StringAssert.Contains("_AuiInputValueChanged(inputResultId, inputResult)", result.GeneratedSource);
                StringAssert.Contains("if (changed) Changed(submitted);", result.GeneratedSource);
                StringAssert.Contains("Submitted(submitted);", result.GeneratedSource);
                Assert.AreEqual(result.GeneratedSource, visual.GeneratedSource);
                Assert.AreNotEqual(result.Hash, visual.Hash);
            }
        }

        [TestCase(AuiRuntimeTarget.Udon)]
        [TestCase(AuiRuntimeTarget.Managed)]
        public void RuntimePresentationActionsShareTypedDispatch(AuiRuntimeTarget target)
        {
            const string markup = "<view name=\"Demo\" backend=\"native\" width=\"400\" height=\"300\">" +
                "<button id=\"library\" page-link=\"catalogue\">Library</button>" +
                "<button id=\"open\" open-modal=\"details\" onclick=\"Prepare\">Inspect</button>" +
                "<tabs for=\"sections\" bind=\"{sectionIndex}\" onchange=\"SectionChanged\"><tab page=\"home\">Home</tab><tab page=\"catalogue\">Catalogue</tab></tabs>" +
                "<pages id=\"sections\" default=\"catalogue\"><page id=\"home\"><text>Home</text></page><page id=\"catalogue\"><text>Browse</text></page></pages>" +
                "<repeat id=\"albums\" max=\"3\"><panel><button id=\"inspect\" open-modal=\"details\" onclick=\"ChooseAlbum\"><text text=\"{item.title}\"/></button></panel></repeat>" +
                "<toggle id=\"detailsToggle\" bind=\"{detailsVisible}\">Details</toggle><panel id=\"indicator\" if=\"{detailsVisible}\"/>" +
                "<modal id=\"details\" enabled=\"{detailsVisible}\" onopen=\"Opened\" onclose=\"Closed\">" +
                "<text text=\"{selectedTitle}\"/><button close-modal=\"details\">Close</button></modal></view>";
            var result = Compile(markup, target);
            Assert.IsFalse(result.HasErrors, string.Join("\n", result.Diagnostics.Items));
            string src = result.GeneratedSource;
            StringAssert.Contains("SelectPage(0, 1, true);", src);
            StringAssert.Contains("Prepare(); SetModal(0, true, true);", src);
            StringAssert.Contains("ChooseAlbum(row); SetModal(0, true, true);", src);
            StringAssert.Contains("SetModal(0, false, true);", src);
            StringAssert.Contains("private int _sectionIndex = 1;", src);
            StringAssert.Contains("SectionIndex = _sectionIndex;", src);
            StringAssert.Contains("_sectionIndex = page;", src);
            StringAssert.Contains("if (page >= 0 && page < 2) SectionIndex = page;", src);
            StringAssert.Contains("DetailsVisible = open;", src);
            StringAssert.Contains("DetailsVisible = GetToggle(", src);
            StringAssert.Contains("if (open) Opened();", src);
            StringAssert.Contains("if (!open) Closed();", src);
            StringAssert.Contains("private bool _detailsVisible = false;", src);
            StringAssert.Contains("DetailsVisible = _detailsVisible;", src);
        }

        [TestCase(AuiRuntimeTarget.Udon)]
        [TestCase(AuiRuntimeTarget.Managed)]
        public void ReusedControlsPublishSharedTypedStateWithoutRequiringHandlers(AuiRuntimeTarget target)
        {
            const string markup = "<view name=\"Demo\" backend=\"native\" width=\"500\" height=\"400\">" +
                "<prop name=\"gain\" type=\"float\" default=\"0.65\"/>" +
                "<component name=\"GainControl\"><slider bind=\"{gain}\" min=\"0\" max=\"1\"/></component>" +
                "<GainControl id=\"compact\"/><GainControl id=\"expanded\"/>" +
                "<slider id=\"main\" bind=\"{gain}\" min=\"0\" max=\"1\" onchange=\"GainChanged\"/>" +
                "<slider id=\"solo\" bind=\"{solo}\" min=\"0\" max=\"1\"/>" +
                "<progress id=\"meter\" bind=\"{gain}\" min=\"0\" max=\"1\"/>" +
                "<select id=\"first\" bind=\"{quality}\"><option>Low</option><option>High</option></select>" +
                "<select id=\"second\" bind=\"{quality}\" onchange=\"QualityChanged\"><option>Low</option><option>High</option></select></view>";
            var r = Compile(markup, target);
            Assert.IsFalse(r.HasErrors, string.Join("\n", r.Diagnostics.Items));
            string src = r.GeneratedSource;
            foreach (string id in new[] { "compact", "expanded", "solo" })
            {
                var n = r.Doc.FindById(id);
                int elem = r.Map.Elem(n, 0), signal = r.Map.Signal(n, 0);
                string property = id == "solo" ? "Solo" : "Gain";
                StringAssert.Contains("if (id == " + signal + ") { " + property + " = elemSliders[" + elem + "].value; return; }", src);
            }
            int main = r.Map.Elem(r.Doc.FindById("main"), 0);
            StringAssert.Contains("float changedValue = elemSliders[" + main + "].value; Gain = changedValue; GainChanged(changedValue);", src);
            StringAssert.Contains("private float _gain = 0.65f;", src);
            StringAssert.Contains("Gain = _gain;", src);
            StringAssert.DoesNotContain("_gain = elemSliders[", src);
            StringAssert.Contains("Quality = index;", src);
            StringAssert.Contains("SetSelect(0, _quality);", src);
            StringAssert.Contains("SetSelect(1, _quality);", src);
        }

        [TestCase(AuiRuntimeTarget.Udon)]
        [TestCase(AuiRuntimeTarget.Managed)]
        public void ReusedDialogsKeepIndependentTypedBindingsAndLocalDismissActions(AuiRuntimeTarget target)
        {
            const string markup = "<view name=\"Demo\" backend=\"native\" width=\"400\" height=\"300\">" +
                "<component name=\"Confirmation\"><prop name=\"visible\" type=\"bool\"/><prop name=\"caption\"/><prop name=\"action\"/>" +
                "<modal id=\"dialog\" enabled=\"{visible}\" show=\"fade-scale\" style=\"anchor: center; width: 240; height: 130\">" +
                "<text id=\"caption\">{caption}</text><button id=\"accept\" onclick=\"{action}\" close-modal=\"dialog\">Accept</button></modal></component>" +
                "<button open-modal=\"albumDialog\">Album</button><button open-modal=\"stationDialog\">Station</button>" +
                "<Confirmation id=\"albumDialog\" visible=\"{albumOpen}\" caption=\"{albumTitle}\" action=\"AcceptAlbum\"/>" +
                "<Confirmation id=\"stationDialog\" visible=\"{stationOpen}\" caption=\"{stationTitle}\" action=\"AcceptStation\"/></view>";
            var result = Compile(markup, target);
            Assert.IsFalse(result.HasErrors, string.Join("\n", result.Diagnostics.Items));
            Assert.AreEqual("albumDialog", result.Doc.FindById("albumDialog_accept").Get("close-modal"));
            Assert.AreEqual("stationDialog", result.Doc.FindById("stationDialog_accept").Get("close-modal"));
            Assert.AreEqual(AuiBindingType.Bool, result.Info.FindBinding("albumOpen", null).Type);
            Assert.AreEqual(AuiBindingType.Bool, result.Info.FindBinding("stationOpen", null).Type);
            Assert.AreEqual(AuiBindingType.String, result.Info.FindBinding("albumTitle", null).Type);
            Assert.AreEqual(AuiBindingType.String, result.Info.FindBinding("stationTitle", null).Type);
            StringAssert.Contains("AcceptAlbum(); SetModal(0, false, true);", result.GeneratedSource);
            StringAssert.Contains("AcceptStation(); SetModal(1, false, true);", result.GeneratedSource);
            StringAssert.Contains("AlbumOpen = open;", result.GeneratedSource);
            StringAssert.Contains("StationOpen = open;", result.GeneratedSource);
        }

        [TestCase("page-link=\"missing\"")]
        [TestCase("open-modal=\"missing\"")]
        [TestCase("open-modal=\"dialog\" close-modal=\"dialog\"")]
        public void InvalidRuntimePresentationActionsReportDiagnostics(string attributes)
        {
            var result = Compile("<view name=\"Demo\" backend=\"native\"><button " + attributes +
                ">Action</button><modal id=\"dialog\"><text>Dialog</text></modal></view>", AuiRuntimeTarget.Managed);
            Assert.IsTrue(result.HasErrors, string.Join("\n", result.Diagnostics.Items));
            Assert.IsTrue(result.Diagnostics.Items.Any(x => x.Code == AuiCodes.BadAttributeValue &&
                (x.Message.Contains("must name one") || x.Message.Contains("exactly one"))));
        }

        [TestCase(AuiRuntimeTarget.Udon)]
        [TestCase(AuiRuntimeTarget.Managed)]
        public void BoundRuntimeAccordionAndNoticeUseOrdinaryProperties(AuiRuntimeTarget target)
        {
            const string markup = "<view name=\"Demo\" backend=\"native\" width=\"500\" height=\"400\">" +
                "<prop name=\"firstOpen\" type=\"bool\" default=\"true\"/>" +
                "<panel id=\"sections\" style=\"align: stretch\"><panel id=\"firstSection\" style=\"align: stretch\">" +
                "<toggle id=\"firstHeader\" bind=\"{firstOpen}\" disclosure=\"firstBody\" disclosure-group=\"sections\">First</toggle>" +
                "<panel id=\"firstBody\"><text>First body</text></panel></panel>" +
                "<panel id=\"secondSection\" style=\"align: stretch\"><toggle id=\"secondHeader\" bind=\"{secondOpen}\" disclosure=\"secondBody\" disclosure-group=\"sections\" onchange=\"Expanded\">Second</toggle>" +
                "<panel id=\"secondBody\"><text>Second body</text></panel></panel></panel>" +
                "<button id=\"save\" show-notice=\"saved\" onclick=\"Save\">Save</button>" +
                "<panel id=\"messages\"><panel id=\"saved\" notice=\"true\" if=\"{savedVisible}\">" +
                "<text text=\"{message}\"/><button hide-notice=\"saved\">Dismiss</button></panel></panel></view>";
            var result = Compile(markup, target);
            Assert.IsFalse(result.HasErrors, string.Join("\n", result.Diagnostics.Items));
            string src = result.GeneratedSource;
            int first = result.Map.Elem(result.Doc.FindById("firstBody"), 0);
            int second = result.Map.Elem(result.Doc.FindById("secondBody"), 0);
            int notice = result.Map.Elem(result.Doc.FindById("saved"), 0);
            StringAssert.Contains("private bool _firstOpen = true;", src);
            StringAssert.Contains("private bool _secondOpen = false;", src);
            StringAssert.Contains("private bool _savedVisible = false;", src);
            StringAssert.Contains("FirstOpen = _firstOpen;", src);
            StringAssert.Contains("SecondOpen = _secondOpen;", src);
            StringAssert.Contains("SavedVisible = _savedVisible;", src);
            StringAssert.Contains("SetActiveElem(" + first + ", _firstOpen);", src);
            StringAssert.Contains("SetActiveElem(" + second + ", _secondOpen);", src);
            StringAssert.Contains("SetActiveElem(" + notice + ", _savedVisible);", src);
            StringAssert.Contains("if (_firstOpen)", src);
            StringAssert.Contains("_secondOpen = false;", src);
            StringAssert.Contains("if (_secondOpen)", src);
            StringAssert.Contains("_firstOpen = false;", src);
            StringAssert.Contains("FirstOpen = GetToggle(", src);
            StringAssert.Contains("SecondOpen = GetToggle(", src);
            StringAssert.Contains("Save(); SavedVisible = true;", src);
            StringAssert.Contains("SavedVisible = false;", src);
            StringAssert.DoesNotContain("SecondOpen = false;", src);
            StringAssert.DoesNotContain("FirstOpen = false;", src);
        }

        [TestCase("<panel><toggle disclosure=\"body\">Open</toggle><panel id=\"body\"/></panel>", "bound toggle")]
        [TestCase("<panel><toggle bind=\"{open}\" disclosure=\"body\">Open</toggle><panel id=\"body\" if=\"{open}\"/></panel>", "second if")]
        [TestCase("<panel id=\"notice\" notice=\"true\"/>", "if={boolBinding}")]
        [TestCase("<panel id=\"notice\" notice=\"true\" if=\"{shown}\" notice-timeout=\"121\"/>", "takes zero")]
        [TestCase("<button show-notice=\"missing\">Show</button>", "fixed notice panel")]
        public void InvalidRuntimeVisibilityReportsDiagnostics(string content, string expected)
        {
            var result = Compile("<view name=\"Demo\" backend=\"native\">" + content + "</view>", AuiRuntimeTarget.Udon);
            Assert.IsTrue(result.HasErrors);
            Assert.IsTrue(result.Diagnostics.Items.Any(x => x.Message.Contains(expected)), string.Join("\n", result.Diagnostics.Items));
        }

        [TestCase(AuiRuntimeTarget.Udon)]
        [TestCase(AuiRuntimeTarget.Managed)]
        public void RuntimeHistoryAndAlternateNavigationSharePageDispatch(AuiRuntimeTarget target)
        {
            const string markup = "<view name=\"Demo\" backend=\"native\">" +
                "<panel><select id=\"navigation\" bind=\"{sectionIndex}\"><option value=\"home\">Home</option><option value=\"library\">Library</option><option value=\"nowPlaying\">Playing</option></select>" +
                "<button id=\"back\" page-back=\"sections\">Back</button><button id=\"forward\" page-forward=\"sections\">Forward</button>" +
                "<pages id=\"sections\" page-select=\"navigation\" page-history=\"4\" default=\"library\" onchange=\"Changed\"><page id=\"home\"/><page id=\"library\"/><page id=\"nowPlaying\"/></pages></panel>" +
                "<panel><panel id=\"menu\"><button id=\"oneLink\" page-link=\"one\">One</button><button id=\"twoLink\" page-link=\"two\">Two</button></panel>" +
                "<pages id=\"secondary\" page-nav=\"menu\" page-history=\"2\"><page id=\"one\"/><page id=\"two\"/></pages></panel></view>";
            var result = Compile(markup, target);
            Assert.IsFalse(result.HasErrors, string.Join("\n", result.Diagnostics.Items));
            string src = result.GeneratedSource;
            StringAssert.Contains("private int _sectionIndex = 1;", src);
            StringAssert.Contains("private int[] _pageVisits0 = new int[6];", src);
            StringAssert.Contains("private int[] _pageVisits1 = new int[4];", src);
            StringAssert.Contains("if (requested < 0 || requested >= 3) return;", src);
            StringAssert.Contains("SelectPage(0, index, true);", src);
            StringAssert.Contains("SetSelect(0, page);", src);
            StringAssert.Contains("Changed(page);", src);
            StringAssert.Contains("_SyncPage0(GetPage(0));", src);
            StringAssert.Contains("_SyncPage1(GetPage(1));", src);
            StringAssert.Contains("_RecordPageVisit(_pageVisits0, page);", src);
            StringAssert.Contains("_RecordPageVisit(_pageVisits1, page);", src);
            StringAssert.Contains("if (count > 0 && history[cursor + 2] == page) return;", src);
            StringAssert.Contains("count = count == 0 ? 0 : cursor + 1;", src);
            StringAssert.Contains("history[i + 1] = history[i + 2];", src);
            StringAssert.Contains("GoBackSections();", src);
            StringAssert.Contains("GoForwardSections();", src);
            StringAssert.Contains("SetEnabled(" + result.Map.Signal(result.Doc.FindById("back"), 0) + ", _pageVisits0[0] > 0);", src);
            StringAssert.Contains("SetSelected(" + result.Map.Signal(result.Doc.FindById("twoLink"), 0) + ", page == 1);", src);
        }

        [TestCase("page-history=\"1\"", "visit capacity")]
        [TestCase("page-select=\"missing\"", "sibling select")]
        [TestCase("page-nav=\"missing\"", "sibling panel")]
        public void InvalidRuntimeNavigationProfilesAreDiagnosed(string attributes, string expected)
        {
            var result = Compile("<view name=\"Demo\" backend=\"native\"><pages id=\"main\" " + attributes +
                "><page id=\"one\"/><page id=\"two\"/></pages></view>", AuiRuntimeTarget.Managed);
            Assert.IsTrue(result.HasErrors);
            Assert.IsTrue(result.Diagnostics.Items.Any(x => x.Message.Contains(expected)), string.Join("\n", result.Diagnostics.Items));
        }

        [TestCase(AuiRuntimeTarget.Udon)]
        [TestCase(AuiRuntimeTarget.Managed)]
        public void SharedRuntimePopupUsesTriggerGeometryAndTypedState(AuiRuntimeTarget target)
        {
            const string source = "<view name=\"Demo\" backend=\"native\" width=\"400\" height=\"300\">" +
                "<button id=\"first\" open-modal=\"menu\" onclick=\"PrepareFirst\">First</button>" +
                "<button id=\"second\" open-modal=\"menu\" onclick=\"PrepareSecond\">Second</button>" +
                "<modal id=\"menu\" modal-presentation=\"popup\" popup-side=\"below\" popup-align=\"start\" popup-gap=\"8\" modal-margin=\"12\" enabled=\"{menuOpen}\" show=\"fade\" style=\"anchor: center; width: 180; height: 90\">" +
                "<text text=\"{menuTitle}\"/><button close-modal=\"menu\">Dismiss</button></modal></view>";
            var result = Compile(source, target);
            Assert.IsFalse(result.HasErrors, string.Join("\n", result.Diagnostics.Items));
            int first = result.Map.Elem(result.Doc.FindById("first"), 0);
            int second = result.Map.Elem(result.Doc.FindById("second"), 0);
            StringAssert.Contains("ConfigureModalPopup(0, " + first + ", 0, 8f, 1, true, 12f, 0f);", result.GeneratedSource);
            StringAssert.Contains("PrepareFirst(); OpenModalPopup(0, " + first + ");", result.GeneratedSource);
            StringAssert.Contains("PrepareSecond(); OpenModalPopup(0, " + second + ");", result.GeneratedSource);
            StringAssert.Contains("_menuOpen = IsModalOpen(0);", result.GeneratedSource);
            StringAssert.Contains("_menuOpen = open;", result.GeneratedSource);
        }

        [TestCase("modal-fit=\"viewport\"", "fixed size")]
        [TestCase("popup-align=\"middle\"", "Invalid popup")]
        [TestCase("popup-gap=\"-1\"", "Invalid popup")]
        public void InvalidRuntimePopupOptionsReportDiagnostics(string options, string message)
        {
            var result = Compile("<view name=\"Demo\" backend=\"native\"><button open-modal=\"menu\">Open</button>" +
                "<modal id=\"menu\" modal-presentation=\"popup\" popup-side=\"right\" " + options +
                " style=\"anchor: center; width: 100; height: 90\"/></view>", AuiRuntimeTarget.Managed);
            Assert.IsTrue(result.HasErrors);
            Assert.IsTrue(result.Diagnostics.Items.Any(x => x.Message.Contains(message)));
        }

        [TestCase(AuiRuntimeTarget.Udon)]
        [TestCase(AuiRuntimeTarget.Managed)]
        public void RepeatPopupAndSubmenuShareTypedBranch(AuiRuntimeTarget target)
        {
            const string source = "<view name=\"Demo\" backend=\"native\" width=\"400\" height=\"300\">" +
                "<repeat id=\"albums\" max=\"3\" onselect=\"Pick\"><panel><button id=\"details\" open-modal=\"actions\" onclick=\"Prepare\">Actions</button></panel></repeat>" +
                "<modal id=\"actions\" modal-presentation=\"popup\" popup-side=\"below\" enabled=\"{actionsOpen}\" style=\"anchor: center; width: 180; height: 90\"><button id=\"more\" open-modal=\"submenu\">More</button></modal>" +
                "<modal id=\"submenu\" modal-presentation=\"popup\" popup-side=\"right\" enabled=\"{submenuOpen}\" style=\"anchor: center; width: 100; height: 80\"><button close-modal=\"submenu\">Back</button></modal></view>";
            var result = Compile(source, target);
            Assert.IsFalse(result.HasErrors, string.Join("\n", result.Diagnostics.Items));
            int anchor = result.Map.Elem(result.Doc.FindById("details"), 0);
            int stride = result.Map.Stride[result.Doc.FindById("details").Index];
            StringAssert.Contains("ConfigureModalPopup(0, -1, 0,", result.GeneratedSource);
            StringAssert.Contains("ConfigureModalPopupParent(1, 0);", result.GeneratedSource);
            StringAssert.Contains("int popupDataIndex = RepeatDataIndex(0, row); Prepare(row);", result.GeneratedSource);
            StringAssert.Contains("popupDataIndex != RepeatDataIndex(0, row)", result.GeneratedSource);
            StringAssert.Contains("OpenModalPopup(0, " + anchor + " + row * " + stride + ");", result.GeneratedSource);
        }

        [Test]
        public void RuntimePopupRejectsMixedBranchesAndCycles()
        {
            const string head = "<view name=\"Demo\" backend=\"native\">";
            const string style = " modal-presentation=\"popup\" popup-side=\"right\" style=\"anchor: center; width: 100; height: 80\"";
            var mixed = Compile(head + "<button open-modal=\"child\">Root</button><modal id=\"parent\"><button open-modal=\"child\">Nested</button></modal><modal id=\"child\"" + style + "/></view>", AuiRuntimeTarget.Managed);
            Assert.IsTrue(mixed.Diagnostics.Items.Any(x => x.Message.Contains("same modal branch")));
            var cycle = Compile(head + "<modal id=\"a\"" + style + "><button open-modal=\"b\">B</button></modal><modal id=\"b\"" + style + "><button open-modal=\"a\">A</button></modal></view>", AuiRuntimeTarget.Managed);
            Assert.IsTrue(cycle.Diagnostics.Items.Any(x => x.Message.Contains("Cyclic runtime popup ownership")));
        }

        [TestCase(AuiRuntimeTarget.Udon)]
        [TestCase(AuiRuntimeTarget.Managed)]
        public void RuntimeMotionProfileLowersToOneSharedConfiguration(AuiRuntimeTarget target)
        {
            var result = Compile("<view name=\"Demo\" backend=\"native\" motion-distance=\"48\" motion-scale=\"0.85\" motion-origin=\"top-right\" motion-direction=\"left\" motion-in-ease=\"out-cubic\" motion-out-ease=\"in-sine\" motion-in-duration=\"0.2\" motion-page-duration=\"0.4\" reduced-motion=\"true\"><text>Hello</text></view>", target);
            Assert.IsFalse(result.HasErrors, string.Join("\n", result.Diagnostics.Items));
            StringAssert.Contains("ConfigureRuntimeMotion(48f, 0.85f, 6, 1, 5, 10, 0.2f, -1f, 0.4f, -1f, true);", result.GeneratedSource);
        }

        [TestCase("motion-distance=\"-1\"")]
        [TestCase("motion-origin=\"corner\"")]
        [TestCase("motion-in-ease=\"wobbly\"")]
        [TestCase("motion-scale=\"0\"")]
        [TestCase("motion-modal-duration=\"11\"")]
        [TestCase("reduced-motion=\"maybe\"")]
        public void InvalidRuntimeMotionProfileIsDiagnosed(string attribute)
        {
            var result = Compile("<view name=\"Demo\" " + attribute + "><text>Hello</text></view>", AuiRuntimeTarget.Managed);
            Assert.IsTrue(result.HasErrors);
        }

        [TestCase(AuiRuntimeTarget.Udon)]
        [TestCase(AuiRuntimeTarget.Managed)]
        public void AnimatedDisclosureAndNoticeTimeoutUseTypedBinding(AuiRuntimeTarget target)
        {
            const string markup = "<view name=\"Demo\" backend=\"native\"><panel style=\"align: stretch\">" +
                "<toggle bind=\"{expanded}\" disclosure=\"body\" disclosure-duration=\"0.2\">Information</toggle>" +
                "<panel id=\"body\" clip=\"true\"><text>Body</text></panel></panel>" +
                "<button show-notice=\"saved\">Save</button><panel id=\"saved\" notice=\"true\" if=\"{shown}\" notice-timeout=\"3\" notice-duration=\"0.15\"><text>Saved</text></panel></view>";
            var result = Compile(markup, target);
            Assert.IsFalse(result.HasErrors, string.Join("\n", result.Diagnostics.Items));
            string src = result.GeneratedSource;
            int body = result.Map.Elem(result.Doc.FindById("body"), 0);
            int notice = result.Map.Elem(result.Doc.FindById("saved"), 0);
            StringAssert.Contains("InitBoundVisibility(2);", src);
            StringAssert.Contains("ConfigureBoundVisibility(0, " + body + ", 0.2f, 0f, true);", src);
            StringAssert.Contains("ConfigureBoundVisibility(1, " + notice + ", 0.15f, 3f, false);", src);
            StringAssert.Contains("SetBoundVisibility(0, _expanded);", src);
            StringAssert.Contains("SetBoundVisibility(1, _shown);", src);
            StringAssert.Contains("if (track == 1) { Shown = false; return; }", src);
        }

        [Test]
        public void RuntimeActionsRejectCompetingRepeatRootSelection()
        {
            var result = Compile("<view name=\"Demo\" backend=\"native\"><repeat id=\"rows\" max=\"2\" onselect=\"Pick\">" +
                "<button open-modal=\"dialog\">Inspect</button></repeat><modal id=\"dialog\"><text>Dialog</text></modal></view>", AuiRuntimeTarget.Udon);
            Assert.IsTrue(result.HasErrors);
            Assert.IsTrue(result.Diagnostics.Items.Any(x => x.Message.Contains("row root with onselect")));
        }

        [TestCase("<view name=\"Demo\" width=\"300\" height=\"200\" attach=\"wrist-left\"/>")]
        [TestCase("<view name=\"Demo\" width=\"300\" height=\"200\"><input type=\"url\" bind=\"{url}\"/></view>")]
        public void RejectsVrchatOnlyMarkup(string source)
        {
            var managed = Compile(source, AuiRuntimeTarget.Managed);
            Assert.IsTrue(managed.HasErrors);
            StringAssert.DoesNotContain("VRCUrl", managed.GeneratedSource ?? "");
        }
    }
}
