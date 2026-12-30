// SPDX-License-Identifier: MPL-2.0
using System;
using System.Linq;
using Armagan.AUI.Core;
using UnityEditor;
using UnityEditor.AssetImporters;
using UnityEngine;

namespace DeclarativeUGUI.Editor
{
    [CustomEditor(typeof(ViewImporter))]
    public sealed class ViewSourceInspector:ScriptedImporterEditor
    {
        bool showErrors=true, showWarnings, showInfo, showMarkup, showBindings, showDeps;
        bool showSdf;
        SdfPanelReport sdfReport;
        Hash128 sdfDependencyHash;
        string sdfPath;
        public override void OnInspectorGUI()
        {
            serializedObject.Update();
            var mode=serializedObject.FindProperty("output");
            EditorGUILayout.PropertyField(mode,new GUIContent("Output hierarchy"));
            EditorGUILayout.HelpBox(mode.enumValueIndex==(int)ViewOutput.WorldCanvas
                ?"World Canvas: drag the whole view into a scene. Includes a world-space Canvas, raycaster and scale."
                :"Component: no standalone Canvas. Place beneath an existing Canvas or reference from another view.",MessageType.Info);
            if(mode.enumValueIndex==(int)ViewOutput.WorldCanvas)EditorGUILayout.PropertyField(serializedObject.FindProperty("worldScale"));
            EditorGUILayout.PropertyField(serializedObject.FindProperty("defaultFont"));
            var rt=serializedObject.FindProperty("auiRuntime");
            EditorGUILayout.PropertyField(rt);
            bool runtimeEnabled=rt.boolValue;
            var integration=serializedObject.FindProperty("runtimeIntegration");
            if(runtimeEnabled)EditorGUILayout.PropertyField(integration,new GUIContent("Runtime integration"));
            if(runtimeEnabled&&mode.enumValueIndex==(int)ViewOutput.WorldCanvas)
            {
                var canvasName=serializedObject.FindProperty("runtimeCanvasName");
                EditorGUILayout.PropertyField(canvasName,new GUIContent("Canvas child name (optional)"));
                EditorGUILayout.HelpBox(string.IsNullOrWhiteSpace(canvasName.stringValue)
                    ?"Existing Canvas child name is preserved; the wrapper is named <View> World. For a new view, use <View> Canvas for a unique child name."
                    :"Canvas child uses the authored name. Renaming an existing imported child may change fileIDs or break overrides.",MessageType.Info);
            }
            var motion=serializedObject.FindProperty("presentationBackend");
            if(!runtimeEnabled)EditorGUILayout.PropertyField(motion,new GUIContent("Presentation backend"));
            var presentation=(PresentationBackend)motion.enumValueIndex;
            serializedObject.ApplyModifiedProperties();
            EditorGUILayout.HelpBox("Drag the imported .aui into the scene. A Component belongs beneath a Canvas. Apply changes to import settings before placing.",MessageType.Info);
            ApplyRevertGUI();
            string path=((ViewImporter)target).assetPath;
            if(runtimeEnabled)
            {
                var backend=ViewRuntimeBackend.Find((AuiRuntimeIntegration)integration.enumValueIndex);
                if(backend==null)EditorGUILayout.HelpBox("Install the optional AUI runtime integration.",MessageType.Warning);
                else
                {
                    if(GUILayout.Button("Preview layout (no controller compilation)"))backend.Preview(path);
                    if(GUILayout.Button("Prepare AUI runtime"))backend.Prepare(path);
                    string status=backend.PreparationStatus(path);
                    if(!string.IsNullOrEmpty(status))EditorGUILayout.HelpBox(status,backend.PreparationFailed(path)?MessageType.Error:MessageType.Info);
                    if(!string.IsNullOrEmpty(status)&&!status.StartsWith("Ready")&&!backend.PreparationFailed(path))Repaint();
                }
            }
            if(!runtimeEnabled&&presentation!=PresentationBackend.Animator)
            {
                var adapter=ViewLifecycleBackend.Find(presentation);
                if(adapter==null)EditorGUILayout.HelpBox("Install the optional "+presentation+" adapter package.",MessageType.Warning);
                else if(adapter.NeedsPreparation&&GUILayout.Button("Prepare "+presentation+" runtime program"))
                {try{adapter.Prepare(path);}catch(Exception e){Debug.LogError("[DUI] "+e.Message);}}
            }
            var source=AssetDatabase.LoadAllAssetsAtPath(path).OfType<ViewSource>().FirstOrDefault();
            if(source==null)return;
            var diagnostics=(source.diagnostics??Array.Empty<ViewDiagnostic>()).Where(d=>d!=null).ToArray();
            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Diagnostics",EditorStyles.boldLabel);
            if(runtimeEnabled)
            {
                EditorGUILayout.LabelField("Imported phase",source.preparationPhase??"Not prepared");
                if(!string.IsNullOrEmpty(source.controllerSignature))EditorGUILayout.SelectableLabel(source.controllerSignature,EditorStyles.miniLabel,GUILayout.Height(16));
                if(diagnostics.Any(d=>d.code=="DUI304"))
                    EditorGUILayout.HelpBox("Preparation pending, not a compiler error. Preview remains available.",MessageType.Info);
                showBindings=EditorGUILayout.Foldout(showBindings,"Generated bindings and handlers",true);
                if(showBindings)
                {
                    foreach(var item in source.bindings??Array.Empty<string>())EditorGUILayout.LabelField(item);
                    foreach(var item in source.handlers??Array.Empty<string>())EditorGUILayout.LabelField(item);
                }
            }
            EditorGUILayout.LabelField("Last import",source.importMilliseconds+" ms");
            showSdf=EditorGUILayout.Foldout(showSdf,"Procedural graphics and materials",true);
            if(showSdf)
            {
                // Only scan expanded reports, and invalidate on imported artifact changes.
                var hash=AssetDatabase.GetAssetDependencyHash(path);
                bool refresh=GUILayout.Button("Refresh graphics report");
                if(refresh||sdfReport==null||sdfPath!=path||sdfDependencyHash!=hash)
                {
                    sdfReport=SdfPanelReport.Inspect(AssetDatabase.LoadAssetAtPath<GameObject>(path));
                    sdfPath=path;sdfDependencyHash=hash;
                }
                sdfReport.Draw();
            }
            var dependencies=source.dependencies??Array.Empty<string>();
            showDeps=EditorGUILayout.Foldout(showDeps,$"Dependencies ({dependencies.Length})",true);
            if(showDeps)foreach(var dep in dependencies)
            {
                var asset=AssetDatabase.LoadMainAssetAtPath(dep);
                if(asset!=null)
                {
                    if(GUILayout.Button(dep,EditorStyles.linkLabel))EditorGUIUtility.PingObject(asset);
                }
                else EditorGUILayout.LabelField(dep+" (not imported)",EditorStyles.wordWrappedMiniLabel);
            }
            if(diagnostics.Length==0)EditorGUILayout.LabelField("No diagnostics.",EditorStyles.miniLabel);
            else
            {
                DrawGroup(diagnostics,AuiSeverity.Error,"Errors",MessageType.Error,ref showErrors);
                DrawGroup(diagnostics,AuiSeverity.Warning,"Warnings",MessageType.Warning,ref showWarnings);
                DrawGroup(diagnostics,AuiSeverity.Info,"Information",MessageType.Info,ref showInfo);
            }
            showMarkup=EditorGUILayout.Foldout(showMarkup,"Source markup",true);
            if(showMarkup)EditorGUILayout.SelectableLabel(source.source??"",EditorStyles.textArea,GUILayout.MinHeight(100));
        }
        static void DrawGroup(ViewDiagnostic[] diagnostics,AuiSeverity severity,string label,MessageType type,ref bool expanded)
        {
            var entries=diagnostics.Where(d=>d.severity==severity).GroupBy(d=>d.ToString()).ToArray();
            if(entries.Length==0)return;
            expanded=EditorGUILayout.Foldout(expanded,$"{label} ({entries.Length})",true);
            if(!expanded)return;
            foreach(var group in entries)
            {
                var d=group.First();
                string position=d.line>0?$":{d.line}:{d.column}":"";
                string duplicates=group.Count()>1?$" ({group.Count()} occurrences)":"";
                EditorGUILayout.HelpBox($"{d.code}: {d.message}{duplicates}\n{d.file}{position}",type);
                if(!string.IsNullOrEmpty(d.file)&&GUILayout.Button("Open source",EditorStyles.linkLabel))
                {
                    var asset=AssetDatabase.LoadMainAssetAtPath(d.file);
                    if(asset!=null)AssetDatabase.OpenAsset(asset,Math.Max(1,d.line),Math.Max(1,d.column));
                }
            }
        }
        [MenuItem("Tools/Declarative uGUI/Reimport all views")]
        static void All()
        {
            try{PrefabAuthoring.BuildAllBatch();}catch(Exception e){Debug.LogError("[DUI] "+e.Message);}
        }
    }
}
