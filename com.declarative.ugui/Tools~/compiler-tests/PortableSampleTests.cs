// SPDX-License-Identifier: MPL-2.0
using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using Armagan.AUI.Core;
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
            string path = Path.Combine(Root, "RuntimeSamples", folder, name);
            string source = File.ReadAllText(path);
            AuiCompileResult Compile() => AuiCompiler.Compile(source, path, new AuiCompileOptions
            {
                RuntimeTarget = target,
                Theme = AuiStyleParser.Parse(File.ReadAllText(Path.Combine(Root, "Tests", "Editor", "Fixtures~", "Default.auis")),
                    "Default.auis", AuiStyleTier.Theme)
            });
            var first = Compile();
            Assert.IsFalse(first.HasErrors, string.Join("\n", first.Diagnostics.Items));
            Assert.IsNotEmpty(first.GeneratedSource);
            StringAssert.Contains("public float Gain", first.GeneratedSource);
            StringAssert.Contains("public float Seek", first.GeneratedSource);
            StringAssert.Contains("public bool ReduceMotion", first.GeneratedSource);
            Assert.AreEqual(first.GeneratedSource, Compile().GeneratedSource);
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
