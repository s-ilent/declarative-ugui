// SPDX-License-Identifier: MPL-2.0
using System;
using UnityEditor;
using UnityEngine;

namespace DeclarativeUGUI.Editor
{
    // Scene operations live here, never in the asset importer/inspector. The target is
    // resolved from current scene selection; no scene object reference is serialized.
    public sealed class SceneAuthoringWindow:EditorWindow
    {
        GameObject sourceAsset;

        [MenuItem("Tools/Declarative uGUI/Scene authoring")]
        static void Open()
        {
            GetWindow<SceneAuthoringWindow>(true,"Declarative UI — Scene",true).Show();
        }
        void OnSelectionChange()=>Repaint();
        internal static Canvas SelectedCanvas()
        {
            var selected=Selection.activeGameObject;
            if(selected==null || EditorUtility.IsPersistent(selected) || !selected.scene.IsValid() || !selected.scene.isLoaded)return null;
            return selected.GetComponentInParent<Canvas>(true);
        }
        void OnGUI()
        {
            var canvas=SelectedCanvas();
            EditorGUILayout.LabelField("Scene Canvas",canvas!=null?canvas.name:"None selected");
            if(canvas==null)EditorGUILayout.HelpBox("Select a Canvas (or one of its children) in the Hierarchy.",MessageType.Info);
            sourceAsset=(GameObject)EditorGUILayout.ObjectField("Imported .aui",sourceAsset,typeof(GameObject),false);
            string path=sourceAsset!=null?AssetDatabase.GetAssetPath(sourceAsset):null;
            var importer=string.IsNullOrEmpty(path)?null:AssetImporter.GetAtPath(path) as ViewImporter;
            bool valid=importer!=null && sourceAsset==AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if(sourceAsset!=null&&!valid)EditorGUILayout.HelpBox("Choose a successfully imported .aui prefab asset.",MessageType.Warning);
            using(new EditorGUI.DisabledScope(!valid||canvas==null))
            {
                using(new EditorGUI.DisabledScope(importer==null||importer.output!=ViewOutput.Component))
                    if(GUILayout.Button("Place component instance"))Run(()=>PrefabAuthoring.PlacePrefabOnCanvas(sourceAsset,canvas));
                if(GUILayout.Button("Apply to editable scene hierarchy"))Run(()=>PrefabAuthoring.ApplyToCanvas(path,canvas));
            }
            EditorGUILayout.HelpBox("Prefab instances follow source reimports. Editable scene hierarchies are updated explicitly with Undo. World Canvas output can be dragged directly from the Project window.",MessageType.Info);
        }
        static void Run(Func<GameObject> action)
        {
            try{Selection.activeGameObject=action();}catch(Exception e){Debug.LogError("[DUI] "+e.Message);}
        }
    }
}
