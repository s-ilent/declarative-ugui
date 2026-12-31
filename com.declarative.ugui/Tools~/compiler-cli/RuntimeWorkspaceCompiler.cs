// SPDX-License-Identifier: MPL-2.0
using System;
using System.Collections.Generic;
using System.IO;
using Armagan.AUI.Core;

namespace DeclarativeUGUI.Tools
{
    /// <summary>A portable host for the real compiler. Unity supplies actual font/image
    /// measurements and validates the imported hierarchy separately.</summary>
    internal sealed class RuntimeWorkspaceCompiler
    {
        public readonly AuiWorkspace Workspace;
        public readonly AuiDiagnosticBag Diagnostics;
        private readonly AuiStyleSheet theme;
        private readonly AuiLanguageTable language;
        private readonly AuiRuntimeTarget target;
        private readonly Dictionary<string, AuiViewInfo> children = new Dictionary<string, AuiViewInfo>();

        public RuntimeWorkspaceCompiler(string project, string package, AuiRuntimeTarget target)
        {
            this.target = target;
            Workspace = AuiWorkspace.Scan(Path.GetFullPath(project), Path.GetFullPath(package));
            Diagnostics = new AuiDiagnosticBag(project);
            theme = Workspace.LoadTheme();
            if (theme == null) throw new InvalidOperationException("Missing runtime theme: " + package);
            language = Workspace.LoadLanguageTable("en", Diagnostics);
            if (Workspace.DuplicateViews.Count != 0)
                throw new InvalidOperationException("Ambiguous nested views: " + string.Join("\n", Workspace.DuplicateViews));
        }

        private AuiViewInfo Child(string name)
        {
            if (children.TryGetValue(name, out var child)) return child;
            if (!Workspace.Views.TryGetValue(name, out string path)) return null;
            // Match the editor host's child contract: analyze the declaration without
            // recursively compiling an entire dependent view graph.
            var doc = AuiParser.Parse(File.ReadAllText(path), path);
            child = AuiAnalyzer.Analyze(doc, new AuiAnalysisContext { FileStem = name, ViewExists = Workspace.ViewExists },
                new AuiDiagnosticBag(path));
            children.Add(name, child);
            return child;
        }

        public AuiCompileResult Compile(string path,Action<string> phaseCompleted=null)
        {
            path = Path.GetFullPath(path);
            return AuiCompiler.Compile(File.ReadAllText(path), path, new AuiCompileOptions
            {
                RuntimeTarget = target,
                PhaseCompleted = phaseCompleted,
                Theme = theme,
                Lang = language,
                Measurer = new AuiApproxTextMeasurer(),
                ViewExists = Workspace.ViewExists,
                IconExists = Workspace.IconExists,
                ChildInfo = Child
            });
        }
    }
}
