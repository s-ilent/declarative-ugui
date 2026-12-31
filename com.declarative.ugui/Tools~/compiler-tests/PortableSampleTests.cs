// SPDX-License-Identifier: MPL-2.0
using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using Armagan.AUI.Core;
using DeclarativeUGUI.Tools;
using NUnit.Framework;

namespace DeclarativeUGUI.Tests
{
    public sealed class PortableSampleTests
    {
        private static readonly string Root = AppContext.BaseDirectory;

        public static IEnumerable<TestCaseData> NativeSources()
        {
            foreach (var folder in new[] { "Native", "Presentation" })
            {
                string root = Path.Combine(Root, "Samples~", folder);
                if (!Directory.Exists(root))
                    throw new DirectoryNotFoundException(root);
                var files = Directory.GetFiles(root, "*", SearchOption.AllDirectories)
                    .Where(p => p.EndsWith(".aui", StringComparison.Ordinal) ||
                                p.EndsWith(".aui.txt", StringComparison.Ordinal))
                    .OrderBy(p => p, StringComparer.Ordinal).ToArray();
                if (files.Length == 0) throw new InvalidOperationException("No sample sources in " + root);
                foreach (string file in files)
                    yield return new TestCaseData(file).SetName("NativeSample_" +
                        Path.GetRelativePath(root, file).Replace('\\', '/'));
            }
        }

        [TestCaseSource(nameof(NativeSources))]
        public void NativeSampleCompiles(string file)
        {
            string path = file.EndsWith(".txt", StringComparison.Ordinal)
                ? file.Substring(0, file.Length - 4) : file;
            var result = AuiCompiler.Compile(File.ReadAllText(file), path,
                new AuiCompileOptions { AuthoringOnly = true });
            Assert.IsFalse(result.HasErrors, string.Join("\n", result.Diagnostics.Items));
        }

        [TestCase("Managed", "ManagedSignalDeskDemo.aui", AuiRuntimeTarget.Managed)]
        [TestCase("Udon", "SignalDeskDemo.aui", AuiRuntimeTarget.Udon)]
        public void IntegratedTypedSampleCompilesDeterministically(string folder, string name, AuiRuntimeTarget target)
        {
            var host = Host(folder, target);
            string path = host.Workspace.Views[Path.GetFileNameWithoutExtension(name)];
            AuiCompileResult Compile() => host.Compile(path);
            var first = Compile();
            Assert.IsFalse(first.HasErrors, string.Join("\n", first.Diagnostics.Items));
            Assert.IsNotEmpty(first.GeneratedSource);
            StringAssert.Contains("public float Gain", first.GeneratedSource);
            StringAssert.Contains("public float Seek", first.GeneratedSource);
            StringAssert.Contains("public bool ReduceMotion", first.GeneratedSource);
            // Run the same pure layout validators used by the runtime importer;
            // a compiler-only success did not previously guarantee stack lowering.
            foreach(var n in first.Doc.Nodes)
            {
                NativeAuthoring.ValidateStack(first,n,true);
                NativeAuthoring.ValidateFitGrid(first,n,true);
                if(n.HasAttribute("clip"))
                    Assert.That(n.Tag,Is.EqualTo("panel").Or.EqualTo("div"),"Runtime clipping is supported on panel/div, not page groups.");
            }
            Assert.IsFalse(first.HasErrors,string.Join("\n",first.Diagnostics.Items.Where(d=>d.Severity==AuiSeverity.Error)));
            foreach(string id in new[]{"heroRow","playerHero","transport"})
                Assert.IsTrue(NativeAuthoring.Stack(first.Doc.FindById(id)),id);
            foreach(string id in new[]{"discoverScroll","libraryScroll","playerScroll"})
            {
                var scroll=first.Doc.FindById(id);
                Assert.AreEqual("scroll",scroll.Tag);
                Assert.AreEqual("page",scroll.Parent.Tag);
                Assert.Greater(first.Styles[scroll.Index].Grow,0);
            }
            Assert.AreEqual(first.GeneratedSource, Compile().GeneratedSource);
        }

        private static RuntimeWorkspaceCompiler Host(string folder, AuiRuntimeTarget target)
            => new RuntimeWorkspaceCompiler(Path.Combine(Root, "RuntimeSamples", folder),
                Path.Combine(Root, "RuntimeHost", folder), target);

        public static IEnumerable<TestCaseData> RuntimeSources()
        {
            foreach (var folder in new[] { "Managed", "Udon" })
            {
                var target = folder == "Managed" ? AuiRuntimeTarget.Managed : AuiRuntimeTarget.Udon;
                string root = Path.Combine(Root, "RuntimeSamples", folder);
                var paths = Directory.GetFiles(root, "*.aui", SearchOption.AllDirectories)
                    .OrderBy(p => p, StringComparer.Ordinal).ToArray();
                if (paths.Length == 0) throw new InvalidOperationException("Missing runtime sample sources: " + root);
                foreach (string file in paths)
                    yield return new TestCaseData(folder, target, file)
                        .SetName("RuntimeSample_" + folder + "_" + Path.GetFileNameWithoutExtension(file));
            }
        }

        [TestCaseSource(nameof(RuntimeSources))]
        public void RuntimeSampleCompilesWithWorkspace(string folder, AuiRuntimeTarget target, string file)
        {
            var host = Host(folder, target);
            Assert.IsFalse(host.Diagnostics.HasErrors, string.Join("\n", host.Diagnostics.Items));
            var result = host.Compile(file);
            Assert.IsFalse(result.HasErrors, string.Join("\n", result.Diagnostics.Items.Where(d => d.Severity == AuiSeverity.Error)));
            Assert.IsNotEmpty(result.GeneratedSource);
            foreach (var nested in result.Info.NestedViews)
            {
                Assert.IsNotNull(nested.ChildInfo, "Unresolved typed child " + nested.ViewName);
                var repeat = result.Info.RepeatContaining(nested.Node);
                if (repeat != null && repeat.IsTemplate)
                {
                    // Parked slot copies are created through their template API,
                    // rather than sharing one serialized child field.
                    string method = "public " + (repeat.SlotView != null ? "AuiView" : "int") +
                        " Create" + repeat.PascalId + "(int parent)";
                    StringAssert.Contains(method, result.GeneratedSource);
                }
                else
                    StringAssert.Contains("public " + nested.ViewName + " " + nested.FieldName + ";", result.GeneratedSource);
            }
            Assert.AreEqual(result.GeneratedSource, host.Compile(file).GeneratedSource);
        }

        [TestCase(true, AuiRuntimeTarget.Managed)]
        [TestCase(false, AuiRuntimeTarget.Managed)]
        [TestCase(false, AuiRuntimeTarget.Udon)]
        public void FeatheredPanelContract(bool authoring, AuiRuntimeTarget target)
        {
            const string source = @"<view name=""Test"" id=""root"" width=""300"" height=""160"" backend=""native"">
<panel id=""dialogue"" style=""width: 160; height: 70; background: rgba(0,0,0,.8); border-radius: 12; background-feather: 12 36 18 6"">
<text id=""message"">Dialogue</text></panel></view>";
            var opts = new AuiCompileOptions { AuthoringOnly = authoring, RuntimeTarget = target, ReadFile = _ => null };
            var result = AuiCompiler.Compile(source, "Test.aui", opts);
            Assert.IsFalse(result.HasErrors, string.Join("\n", result.Diagnostics.Items));
            Assert.IsTrue(AuiSdfStyle.HasFeather(result.Styles[result.Doc.FindById("dialogue").Index], out _));
            var invalid = AuiCompiler.Compile(source.Replace("id=\"dialogue\"", "id=\"dialogue\" clip=\"true\""), "Test.aui", opts);
            Assert.IsTrue(invalid.Diagnostics.Items.Any(d => d.Code == "DUI310"));
        }
    }
}
