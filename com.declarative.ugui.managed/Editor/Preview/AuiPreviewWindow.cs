// SPDX-License-Identifier: MPL-2.0
// Generated from com.declarative.ugui.vrchat/Editor/Preview/AuiPreviewWindow.cs by Tools~/sync-runtime.mjs. Edit the canonical source, not this projection.
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Armagan.AUI.Core;
using UnityEditor;
using UnityEngine;

namespace Armagan.AUI.Managed.Editor
{
    /// <summary>
    /// The control panel for <see cref="AuiPreview"/>: which view, live or not, which language,
    /// which page of each group and which popups are open, the diagnostics of the last compile,
    /// and the two buttons that reach the real pipeline (Build prefab, Auto-build).
    /// </summary>
    public sealed class AuiPreviewWindow : EditorWindow
    {
        private const string FollowSelectionKey = "AUI.Managed.Preview.FollowSelection";
        private Vector2 _scroll;
        private string[] _viewNames;
        private string[] _viewPaths;
        private AuiLanguageTable _table;
        private double _viewsScannedAt = -1;
        private bool _showSdf;
        private DeclarativeUGUI.Editor.SdfPanelReport _sdfReport;
        private GameObject _sdfRoot;
        private System.DateTime _sdfBuilt;

        [MenuItem("AUI Managed/Preview", false, 0)]
        public static void Open()
        {
            var w = GetWindow<AuiPreviewWindow>("AUI Managed Preview");
            w.minSize = new Vector2(280, 200);
            w.Show();
        }

        private void OnEnable()
        {
            AuiPreview.Changed += Repaint;
            Selection.selectionChanged += OnSelectionChanged;
        }

        private void OnDisable()
        {
            AuiPreview.Changed -= Repaint;
            Selection.selectionChanged -= OnSelectionChanged;
        }

        private void OnSelectionChanged()
        {
            if (!SessionState.GetBool(FollowSelectionKey, false)) return;
            string p = AuiPreview.PathFromSelection();
            if (p != null && (AuiPreview.ViewPath == null || Path.GetFullPath(AuiPreview.ViewPath) != p)) AuiPreview.Start(p);
        }

        private void RefreshViews()
        {
            if (_viewNames != null && EditorApplication.timeSinceStartup - _viewsScannedAt < 2.0) return;
            AuiSettings settings = AuiEditorEnv.FindSettings();
            AuiWorkspace ws = AuiEditorEnv.Scan(settings);
            try { _table = AuiEditorEnv.LanguageTable(settings, ws, null); } catch { _table = null; }
            var names = new List<string>(ws.Views.Keys);
            names.Sort(string.CompareOrdinal);
            _viewNames = names.ToArray();
            _viewPaths = new string[_viewNames.Length];
            for (int i = 0; i < _viewNames.Length; i++) _viewPaths[i] = Path.GetFullPath(ws.Views[_viewNames[i]]);
            _viewsScannedAt = EditorApplication.timeSinceStartup;
        }

        private void OnGUI()
        {
            RefreshViews();
            _scroll = EditorGUILayout.BeginScrollView(_scroll);

            // ---- which view
            int current = -1;
            if (AuiPreview.ViewPath != null)
                for (int i = 0; i < _viewPaths.Length; i++)
                    if (string.Equals(_viewPaths[i], Path.GetFullPath(AuiPreview.ViewPath), System.StringComparison.OrdinalIgnoreCase)) current = i;
            using (new EditorGUILayout.HorizontalScope())
            {
                int pick = EditorGUILayout.Popup("View", current, _viewNames);
                if (pick != current && pick >= 0) AuiPreview.Start(_viewPaths[pick]);
                bool follow = GUILayout.Toggle(SessionState.GetBool(FollowSelectionKey, false), "Follow selection", "Button", GUILayout.Width(110));
                if (follow != SessionState.GetBool(FollowSelectionKey, false)) { SessionState.SetBool(FollowSelectionKey, follow); if (follow) OnSelectionChanged(); }
            }

            // ---- live, language, actions
            using (new EditorGUILayout.HorizontalScope())
            {
                bool live = GUILayout.Toggle(AuiPreview.Live, AuiPreview.Live ? "Live" : "Off", "Button", GUILayout.Width(60));
                if (live != AuiPreview.Live)
                {
                    if (live) { if (AuiPreview.ViewPath != null) AuiPreview.Start(AuiPreview.ViewPath); else if (_viewPaths.Length > 0) AuiPreview.Start(_viewPaths[0]); }
                    else AuiPreview.Stop();
                }
                using (new EditorGUI.DisabledScope(!AuiPreview.Live))
                {
                    if (GUILayout.Button("Rebuild now")) AuiPreview.Rebuild();
                    if (GUILayout.Button("Frame")) AuiPreview.Frame();
                }
            }

            if(AuiPreview.NativeSizeAvailable)
            {
                var size=AuiPreview.NativePreviewSize;
                EditorGUILayout.LabelField("Native preview size (layout units)",EditorStyles.miniLabel);
                float width=EditorGUILayout.DelayedFloatField("Width",size.x);
                float height=EditorGUILayout.DelayedFloatField("Height",size.y);
                if(width!=size.x||height!=size.y)AuiPreview.SetNativePreviewSize(new Vector2(width,height));
                if(GUILayout.Button("Reset preview size"))AuiPreview.SetNativePreviewSize(Vector2.zero);
                EditorGUILayout.LabelField("Preview only — no asset or generated C# changes.",EditorStyles.miniLabel);
            }

            AuiLanguageTable table = _table;
            if (table != null && table.LanguageCount > 0)
            {
                string[] codes = table.Codes();
                string[] names = table.Names();
                var labels = new string[codes.Length + 1];
                labels[0] = "Default (" + codes[table.DefaultLanguage] + ")";
                for (int i = 0; i < codes.Length; i++) labels[i + 1] = codes[i] + (string.IsNullOrEmpty(names[i]) ? "" : "  " + names[i]);
                int cur = 0;
                if (AuiPreview.LangCode != null) { int idx = table.IndexOfLanguage(AuiPreview.LangCode); if (idx >= 0) cur = idx + 1; }
                int pick = EditorGUILayout.Popup("Language", cur, labels);
                if (pick != cur) AuiPreview.LangCode = pick == 0 ? null : codes[pick - 1];
            }

            using (new EditorGUILayout.HorizontalScope())
            {
                bool fe = GUILayout.Toggle(AuiPreview.FollowEdits, "Follow edits");
                if (fe != AuiPreview.FollowEdits) AuiPreview.FollowEdits = fe;
                bool pk = GUILayout.Toggle(AuiPreview.Pickable, "Pickable in scene");
                if (pk != AuiPreview.Pickable) AuiPreview.Pickable = pk;
            }

            // ---- pages and popups
            if (AuiPreview.Live && AuiPreview.LastResult != null)
            {
                // Copies: picking a page rebuilds the preview, which refills these lists mid-draw.
                var groups = AuiPreview.LastPageGroups.ToArray();
                var selects = AuiPreview.LastSelects.ToArray();
                var modals = AuiPreview.LastModals.ToArray();
                if (groups.Length > 0 || selects.Length > 0 || modals.Length > 0)
                {
                    EditorGUILayout.Space(4);
                    EditorGUILayout.LabelField("Shown", EditorStyles.boldLabel);
                }
                foreach (KeyValuePair<string, AuiPageGroup> kv in groups)
                {
                    AuiPageGroup g = kv.Value;
                    var labels = new string[g.Pages.Count + 1];
                    labels[0] = "default";
                    for (int i = 0; i < g.Pages.Count; i++) labels[i + 1] = g.Pages[i].Id ?? ("page " + i);
                    string cur = AuiPreview.PageFor(kv.Key, g.Id);
                    int curIdx = cur == null ? 0 : g.IndexOfPage(cur) + 1;
                    string label = (kv.Key == AuiPreview.ViewName ? "" : kv.Key + ".") + "pages#" + g.Id;
                    int pick = EditorGUILayout.Popup(label, curIdx, labels);
                    if (pick != curIdx) AuiPreview.SetPage(kv.Key, g.Id, pick == 0 ? null : g.Pages[pick - 1].Id);
                }
                foreach (KeyValuePair<string, AuiNode> kv in selects)
                {
                    AuiNode n = kv.Value;
                    string label = (kv.Key == AuiPreview.ViewName ? "" : kv.Key + ".") + "select" + (n.Id != null ? "#" + n.Id : " (line " + n.Line + ")") + " popup";
                    bool open = AuiPreview.IsSelectOpen(kv.Key,n);
                    bool pick = EditorGUILayout.Toggle(label, open);
                    if (pick != open) AuiPreview.SetSelectOpen(kv.Key,n,pick);
                }
                foreach (KeyValuePair<string, AuiNode> kv in modals)
                {
                    AuiNode n = kv.Value;
                    string label = (kv.Key == AuiPreview.ViewName ? "" : kv.Key + ".") + "modal" + (n.Id != null ? "#" + n.Id : " (line " + n.Line + ")");
                    bool open = AuiPreview.IsModalOpen(kv.Key,n);
                    bool pick = EditorGUILayout.Toggle(label, open);
                    if (pick != open) AuiPreview.SetModalOpen(kv.Key,n,pick);
                }
            }

            if(AuiPreview.Live)
            {
                bool tips=EditorGUILayout.Toggle("Show contextual tooltips",AuiPreview.ShowTooltips);
                if(tips!=AuiPreview.ShowTooltips)AuiPreview.ShowTooltips=tips;
            }

            // ---- ScrollRect inspection, without entering Play Mode or rebuilding.
            var scrolls=AuiPreview.PreviewScrolls();
            if(scrolls.Length>0)
            {
                EditorGUILayout.Space(4);
                EditorGUILayout.LabelField("Scroll positions",EditorStyles.boldLabel);
                foreach(var scroll in scrolls)
                {
                    if(scroll==null)continue;
                    EditorGUILayout.LabelField(AuiPreview.ScrollLabel(scroll),EditorStyles.wordWrappedMiniLabel);
                    bool overflow=AuiPreview.ScrollOverflows(scroll);
                    using(new EditorGUI.DisabledScope(!overflow))
                    {
                        float currentPosition=AuiPreview.ScrollPosition(scroll);
                        float position=EditorGUILayout.Slider(scroll.horizontal?"Left to right":"Top to bottom",currentPosition,0f,1f);
                        if(position!=currentPosition)AuiPreview.SetScrollPosition(scroll,position);
                    }
                    if(!overflow)EditorGUILayout.LabelField("Content fits viewport.",EditorStyles.miniLabel);
                }
            }

            if(AuiPreview.Live&&AuiPreview.Root!=null)
            {
                _showSdf=EditorGUILayout.Foldout(_showSdf,"Procedural graphics and materials",true);
                if(_showSdf)
                {
                    bool refresh=GUILayout.Button("Refresh graphics report");
                    if(refresh||_sdfReport==null||_sdfRoot!=AuiPreview.Root||_sdfBuilt!=AuiPreview.LastBuilt)
                    {
                        _sdfRoot=AuiPreview.Root;_sdfBuilt=AuiPreview.LastBuilt;
                        _sdfReport=DeclarativeUGUI.Editor.SdfPanelReport.Inspect(_sdfRoot);
                    }
                    if(AuiPreview.RetainingLastGood)
                        EditorGUILayout.LabelField("Report describes the retained preview.",EditorStyles.miniLabel);
                    _sdfReport.Draw();
                }
            }
            else{_sdfReport=null;_sdfRoot=null;}

            // ---- the real pipeline
            EditorGUILayout.Space(6);
            EditorGUILayout.LabelField("Prefab", EditorStyles.boldLabel);
            using (new EditorGUILayout.HorizontalScope())
            {
                using (new EditorGUI.DisabledScope(AuiPreview.ViewPath == null))
                {
                    if (GUILayout.Button("Build prefab"))
                    {
                        string ap = AuiEditorEnv.AssetPath(AuiPreview.ViewPath);
                        if (ap != null) AuiBuildQueue.RebuildOne(ap);
                    }
                }
                bool auto = GUILayout.Toggle(AuiBuildQueue.AutoBuild, "Auto-build prefabs");
                if (auto != AuiBuildQueue.AutoBuild) AuiBuildQueue.AutoBuild = auto;
            }
            if (!AuiBuildQueue.AutoBuild)
            {
                int pending = AuiBuildQueue.Pending().Count;
                EditorGUILayout.HelpBox("Auto-build is off: saved views are queued" + (pending > 0 ? " (" + pending + " waiting)" : "") + ". Build prefab, Rebuild All Views or turning auto-build on drains them.", MessageType.Info);
            }

            // ---- status and diagnostics
            EditorGUILayout.Space(6);
            if (AuiPreview.LastResult != null)
            {
                string status = "Last successful preview: " + (AuiPreview.LastBuilt==default(System.DateTime)?"none":AuiPreview.LastBuilt.ToString("HH:mm:ss")) + ", " + AuiPreview.LastCompileMs + " ms compile, " + AuiPreview.LastBuildMs + " ms build";
                if(AuiPreview.RetainingLastGood)EditorGUILayout.HelpBox("Showing the last successful preview. Fix the current diagnostics to refresh it.",MessageType.Warning);
                EditorGUILayout.LabelField(status, EditorStyles.miniLabel);
            }
            List<AuiDiagnostic> diags = AuiPreview.LastDiagnostics;
            if (diags != null && diags.Count > 0)
            {
                EditorGUILayout.LabelField("Diagnostics", EditorStyles.boldLabel);
                foreach (AuiDiagnostic d in diags)
                {
                    MessageType mt = d.Severity == AuiSeverity.Error ? MessageType.Error : d.Severity == AuiSeverity.Warning ? MessageType.Warning : MessageType.Info;
                    string where = string.IsNullOrEmpty(d.File) ? "" : Path.GetFileName(d.File) + (d.Line > 0 ? ":" + d.Line : "") + "  ";
                    EditorGUILayout.HelpBox(where + d.Code + ": " + d.Message, mt);
                    Rect r = GUILayoutUtility.GetLastRect();
                    if (!string.IsNullOrEmpty(d.File) && Event.current.type == EventType.MouseDown && r.Contains(Event.current.mousePosition))
                    {
                        OpenAt(d.File, d.Line);
                        Event.current.Use();
                    }
                }
            }
            else if (AuiPreview.LastResult != null) EditorGUILayout.LabelField("No diagnostics.", EditorStyles.miniLabel);

            EditorGUILayout.EndScrollView();
        }

        private static void OpenAt(string file, int line)
        {
            string ap = AuiEditorEnv.AssetPath(file);
            Object asset = ap != null ? AssetDatabase.LoadMainAssetAtPath(ap) : null;
            if (asset != null && AssetDatabase.OpenAsset(asset, System.Math.Max(1, line))) return;
            if (File.Exists(file)) EditorUtility.OpenWithDefaultApp(file);
        }
    }
}
