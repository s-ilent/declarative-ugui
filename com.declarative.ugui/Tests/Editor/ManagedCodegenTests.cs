// SPDX-License-Identifier: MPL-2.0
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
