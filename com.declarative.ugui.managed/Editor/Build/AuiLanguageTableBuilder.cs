// SPDX-License-Identifier: MPL-2.0
// Generated from com.declarative.ugui.vrchat/Editor/Build/AuiLanguageTableBuilder.cs by Tools~/sync-runtime.mjs. Edit the canonical source, not this projection.
using System.Collections.Generic;
using Armagan.AUI.Core;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Armagan.AUI.Managed.Editor
{
    /// <summary>
    /// Bakes the merged language table (project lang/*.json over the package's own) onto the
    /// scene's AuiLanguageService, creating the service object when the scene has none.
    /// Views carry key INDICES into this table, so the table and the views must be baked from
    /// the same files: the build queue calls this after every view build.
    /// </summary>
    public static class AuiLanguageTableBuilder
    {
        public const string ObjectName = "AUI Managed Language Service";

        public static AuiLanguageService FindOrCreate()
        {
            AuiLanguageService svc = Object.FindObjectOfType<AuiLanguageService>(true);
            if (svc != null) return svc;
            var go = new GameObject(ObjectName);
            Undo.RegisterCreatedObjectUndo(go, "Create " + ObjectName);
            svc = go.AddComponent<AuiLanguageService>();
            AuiLog.Info("created '" + ObjectName + "' in the scene.");
            return svc;
        }

        public static AuiLanguageTable LoadTable(AuiSettings settings, AuiWorkspace ws)
        {
            var diag = new AuiDiagnosticBag("lang");
            AuiLanguageTable table = ws.LoadLanguageTable(settings != null ? settings.defaultLanguage : "en", diag, null);
            AuiLog.Report(diag.Items);
            return table;
        }

        [MenuItem("AUI Managed/Rebuild Language Table")]
        public static void Rebuild()
        {
            AuiSettings settings = AuiEditorEnv.FindSettings();
            AuiWorkspace ws = AuiEditorEnv.Scan(settings);
            AuiLanguageTable table = LoadTable(settings, ws);
            AuiLanguageService svc = FindOrCreate();
            Apply(svc, table);
            AuiLog.Info("language table: " + table.LanguageCount + " language(s) [" + string.Join(", ", table.Codes()) + "], " + table.KeyCount + " key(s).");
        }

        /// <summary>
        /// Called by the build queue after every drain that built a prefab. Views bake key INDICES,
        /// so a table the views were compiled against but the scene's service does not carry
        /// renders every new key as "??". Cheap when nothing changed: one string compare per cell.
        /// Never creates the service: an unrelated scene may be open.
        /// </summary>
        public static void ApplyIfChanged(AuiSettings settings, AuiWorkspace ws)
        {
            AuiLanguageService svc = Object.FindObjectOfType<AuiLanguageService>(true);
            if (svc == null) return;
            AuiLanguageTable table = AuiEditorEnv.LanguageTable(settings, ws, null);
            if (Same(svc.langCodes, table.Codes()) && Same(svc.langNames, table.Names()) && svc.defaultLang == table.DefaultLanguage &&
                svc.keyCount == table.KeyCount && Same(svc.keys, table.Keys.ToArray()) && Same(svc.values, table.Flat()) &&
                SameB(svc.langRtl, table.Rtl()))
                return;
            Apply(svc, table);
            AuiLog.Info("language table rebaked onto '" + svc.name + "': " + table.KeyCount + " key(s).");
        }

        private static bool Same(string[] a, string[] b)
        {
            if (a == null || b == null || a.Length != b.Length) return false;
            for (int i = 0; i < a.Length; i++) if (a[i] != b[i]) return false;
            return true;
        }

        private static bool SameB(bool[] a, bool[] b)
        {
            if (a == null || b == null || a.Length != b.Length) return false;
            for (int i = 0; i < a.Length; i++) if (a[i] != b[i]) return false;
            return true;
        }

        public static void Apply(AuiLanguageService svc, AuiLanguageTable table)
        {
            if (svc == null) return;
            Undo.RecordObject(svc, "Bake language table");
            svc.langCodes = table.Codes();
            svc.langNames = table.Names();
            svc.langRtl = table.Rtl();
            svc.defaultLang = table.DefaultLanguage;
            svc.keyCount = table.KeyCount;
            svc.keys = table.Keys.ToArray();
            svc.values = table.Flat();
            EditorUtility.SetDirty(svc);
            if (!Application.isPlaying) EditorSceneManager.MarkSceneDirty(svc.gameObject.scene);
        }
    }
}
