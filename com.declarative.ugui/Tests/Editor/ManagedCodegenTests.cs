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
            StringAssert.Contains("SectionIndex = page;", src);
            StringAssert.Contains("if (page >= 0 && page < 2) SectionIndex = page;", src);
            StringAssert.Contains("DetailsVisible = open;", src);
            StringAssert.Contains("DetailsVisible = GetToggle(", src);
            StringAssert.Contains("if (open) Opened();", src);
            StringAssert.Contains("if (!open) Closed();", src);
            StringAssert.Contains("private bool _detailsVisible = false;", src);
            StringAssert.Contains("DetailsVisible = _detailsVisible;", src);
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
