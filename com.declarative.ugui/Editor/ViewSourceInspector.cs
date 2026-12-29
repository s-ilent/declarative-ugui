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
        bool showErrors=true, showWarnings, showInfo, showMarkup;
        public override void OnInspectorGUI()
        {
            serializedObject.Update();
            var mode=serializedObject.FindProperty("output");
            EditorGUILayout.PropertyField(mode);
            if(mode.enumValueIndex==(int)ViewOutput.WorldCanvas)EditorGUILayout.PropertyField(serializedObject.FindProperty("worldScale"));
            EditorGUILayout.PropertyField(serializedObject.FindProperty("defaultFont"));
            var rt=serializedObject.FindProperty("auiRuntime");
            EditorGUILayout.PropertyField(rt);
            bool runtimeEnabled=rt.boolValue;
            var motion=serializedObject.FindProperty("presentationBackend");
            if(!runtimeEnabled)EditorGUILayout.PropertyField(motion,new GUIContent("Presentation backend"));
            var presentation=(PresentationBackend)motion.enumValueIndex;
            serializedObject.ApplyModifiedProperties();
            EditorGUILayout.HelpBox("Drag the imported .aui into the scene. A Component belongs beneath a Canvas. Apply changes to import settings before placing.",MessageType.Info);
            ApplyRevertGUI();
            string path=((ViewImporter)target).assetPath;
            if(runtimeEnabled)
            {
                var backend=ViewRuntimeBackend.Find();
                if(backend==null)EditorGUILayout.HelpBox("Install the optional AUI runtime integration.",MessageType.Warning);
                else if(GUILayout.Button("Prepare AUI runtime code and programs")) backend.Prepare(path);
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
            if(diagnostics.Any(d=>d.code=="DUI303"))
                EditorGUILayout.HelpBox("Runtime preparation pending. This asset is not placeable until its compiled prefab is available.",MessageType.Info);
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
            }
        }
        [MenuItem("Tools/Declarative uGUI/Reimport all views")]
        static void All()
        {
            try{PrefabAuthoring.BuildAllBatch();}catch(Exception e){Debug.LogError("[DUI] "+e.Message);}
        }
    }
}
