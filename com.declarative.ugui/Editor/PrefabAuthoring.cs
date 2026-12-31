// SPDX-License-Identifier: MPL-2.0
using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using Armagan.AUI.Core;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using TMPro;
using Object=UnityEngine.Object;

namespace DeclarativeUGUI.Editor
{
    public static class PrefabAuthoring
    {
        // The imported asset is the prefab. No writes beside the source.
        public static GameObject Reimport(string path)
        {
            AssetDatabase.ImportAsset(path,ImportAssetOptions.ForceUpdate|ImportAssetOptions.ForceSynchronousImport);
            var root=AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if(root==null)throw new InvalidOperationException("View import failed: "+path);
            return root;
        }
        static AuiCompileResult Compile(string path,TMP_FontAsset font)
        {
            var text=AuthoringCompiler.ReadSource(path);
            var r=FinishCompile(path,text,AuthoringCompiler.Compile(path,text,deferLayout:true),font);
            if(r.HasErrors)throw new InvalidOperationException(string.Join("\n",r.Diagnostics.Items.Select(d=>d.ToString())));
            return r;
        }
        internal static AuiCompileResult FinishCompile(string path,string text,AuiCompileResult r,TMP_FontAsset font)
        {
            AuthoringCompiler.ValidateAssets(path,r,font);
            if(!r.HasErrors && r.Doc.Root.Get("backend")=="baked")
            {
                using(var metrics=new TmpMetrics(path,r,font,true))
                {
                    // The importer deferred the approximate solve; complete the same
                    // resolved tree with real TMP metrics. Keep the fallback for callers
                    // that explicitly supplied an already-solved result.
                    if(r.Layout==null)AuiCompiler.CompleteAuthoringLayout(r,metrics);
                    else
                    {
                        r=AuthoringCompiler.Compile(path,text,metrics);
                        AuthoringCompiler.ValidateAssets(path,r,font);
                    }
                }
            }
            return r;
        }
        public sealed class TmpMetrics:IAuiRichTextMeasurer,IDisposable
        {
            readonly GameObject go;
            readonly TextMeshProUGUI tmp;
            readonly Typography typography;
            readonly AuiCompileResult first;
            public bool MeasuresRichText { get; }
            // Preserve the optional original AUI runtime host's existing measurement policy.
            public TmpMetrics(string path,AuiCompileResult first,TMP_FontAsset font,bool measureRichText=false)
            {
                MeasuresRichText=measureRichText;
                this.first=first;typography=new Typography(path,first,font);
                go=new GameObject("DUI metrics",typeof(RectTransform));go.hideFlags=HideFlags.HideAndDontSave;
                tmp=go.AddComponent<TextMeshProUGUI>();tmp.richText=false;
            }
            public void Measure(AuiNode node,AuiResolvedStyle style,string text,float fontSize,int weight,float maxWidth,bool wrap,out float width,out float height)
            {
                // First pass has identical expanded IDs and retains original declaration provenance.
                var n=first.Doc.Nodes[node.Index];
                typography.Apply(tmp,n,first.Styles[n.Index]);
                if(MeasuresRichText)typography.ApplyRichText(tmp,n,first.Styles[n.Index],n.Tag=="button");
                Measure(text,fontSize,weight,maxWidth,wrap,out width,out height);
            }
            public void Measure(string text,float fontSize,int weight,float maxWidth,bool wrap,out float width,out float height)
            {
                tmp.fontSize=fontSize;tmp.enableWordWrapping=wrap;
                var size=tmp.GetPreferredValues(text??"",wrap&&maxWidth>0?maxWidth:Mathf.Infinity,Mathf.Infinity);
                width=size.x;height=size.y;
            }
            public void Dispose(){Object.DestroyImmediate(go);}
        }
        // Reusable component output intentionally has no Canvas: it can participate in any
        // existing Canvas. For standalone scene placement, create an actual world Canvas.
        public static Canvas CreateWorldCanvas(Vector2 size, Vector3 position, Quaternion rotation)
        {
            var go=new GameObject("DUI World Canvas",typeof(RectTransform),typeof(Canvas),typeof(CanvasScaler),typeof(GraphicRaycaster));
            Undo.RegisterCreatedObjectUndo(go,"Create DUI world Canvas");
            var canvas=go.GetComponent<Canvas>(); canvas.renderMode=RenderMode.WorldSpace;
            var rect=(RectTransform)go.transform;
            rect.anchorMin=rect.anchorMax=rect.pivot=new Vector2(.5f,.5f);
            rect.sizeDelta=size; rect.localScale=Vector3.one*.001f;
            rect.SetPositionAndRotation(position,rotation);
            go.layer=0;
            EditorSceneManager.MarkSceneDirty(go.scene);
            return canvas;
        }
        public static GameObject PlacePrefabOnCanvas(GameObject asset,Canvas canvas)
        {
            if(asset==null || !(asset.transform is RectTransform) || !PrefabUtility.IsPartOfPrefabAsset(asset) || RootIsNotView(asset))
                throw new InvalidOperationException("Select an imported component .aui asset.");
            if(canvas==null || EditorUtility.IsPersistent(canvas)) throw new InvalidOperationException("Select a scene Canvas.");
            var instance=(GameObject)PrefabUtility.InstantiatePrefab(asset,canvas.transform);
            if(instance==null)throw new InvalidOperationException("Could not instantiate the generated view prefab.");
            Undo.RegisterCreatedObjectUndo(instance,"Place DUI prefab on Canvas");
            var rect=(RectTransform)instance.transform;
            Undo.RecordObject(rect,"Position DUI prefab");
            rect.localScale=Vector3.one; rect.localRotation=Quaternion.identity;
            var sourceRect=(RectTransform)asset.transform;
            rect.anchorMin=sourceRect.anchorMin; rect.anchorMax=sourceRect.anchorMax; rect.pivot=sourceRect.pivot;
            rect.sizeDelta=sourceRect.sizeDelta; rect.anchoredPosition3D=Vector3.zero;
            rect.ForceUpdateRectTransforms();
            PrefabUtility.RecordPrefabInstancePropertyModifications(rect);
            LayoutRebuilder.ForceRebuildLayoutImmediate(rect);
            Canvas.ForceUpdateCanvases();
            EditorSceneManager.MarkSceneDirty(instance.scene);
            return instance;
        }
        static bool RootIsNotView(GameObject asset)=>HierarchyWriter.RootGuid(asset)==null || asset.GetComponent<Canvas>()!=null;
        public static GameObject ApplyToCanvas(string path,Canvas canvas)
        {
            if(canvas==null || EditorUtility.IsPersistent(canvas)) throw new InvalidOperationException("Select a Canvas in a scene or prefab stage.");
            var guid=AssetDatabase.AssetPathToGUID(path);
            var matches=Enumerable.Range(0,canvas.transform.childCount).Select(i=>canvas.transform.GetChild(i).gameObject).Where(go=>HierarchyWriter.RootGuid(go)==guid).ToArray();
            if(matches.Length>1) throw new InvalidOperationException("Multiple generated roots of the same source under this Canvas.");
            var existing=matches.FirstOrDefault();
            if(existing!=null && PrefabUtility.IsAnyPrefabInstanceRoot(existing)) throw new InvalidOperationException("This root is a prefab instance; regenerate its source prefab instead.");
            return ApplyScene(path,existing,canvas.transform);
        }
        internal static GameObject ApplyScene(string path,GameObject root,Transform parent)
        {
            var settings=AssetImporter.GetAtPath(path) as ViewImporter;
            if(settings!=null&&settings.auiRuntime) throw new InvalidOperationException("Runtime views are authored through the imported prefab; direct scene regeneration is static-only.");
            var r=Compile(path,settings!=null?settings.defaultFont:null);
            if(NativeNotice.Notices(r).Any()||NativeDisclosure.Headers(r).Any()||r.Info.Modals.Count!=0||r.Info.PageGroups.Count!=0||r.Doc.Nodes.Any(n=>NativeMotion.UsesMotion(n)||NativeLifecycle.Uses(n,r.Styles[n.Index])))throw new InvalidOperationException("Animated views must use the imported prefab; direct scene regeneration cannot own imported presentation runtime or animation assets.");
            var writer=new HierarchyWriter(path,r,true,settings!=null?settings.defaultFont:null); writer.Preflight(root);
            Undo.IncrementCurrentGroup(); int group=Undo.GetCurrentGroup(); Undo.SetCurrentGroupName("Regenerate declarative UI");
            try
            {
                root=writer.Apply(root,parent); Undo.FlushUndoRecordObjects(); Undo.CollapseUndoOperations(group);
                EditorSceneManager.MarkSceneDirty(root.scene); return root;
            }
            catch { Undo.FlushUndoRecordObjects(); Undo.RevertAllDownToGroup(group); throw; }
        }
        // Batch: Unity -batchmode -projectPath ... -executeMethod DeclarativeUGUI.Editor.PrefabAuthoring.BuildAllBatch -quit
        public static void BuildAllBatch()
        {
            int errors=0;
            foreach(var path in AssetDatabase.GetAllAssetPaths().Where(p=>p.StartsWith("Assets/")&&p.EndsWith(".aui",StringComparison.OrdinalIgnoreCase)).OrderBy(p=>p,StringComparer.Ordinal))
                try{Reimport(path);}catch(Exception e){errors++;Debug.LogError("[DUI] "+path+": "+e.Message);}
            if(errors>0)throw new InvalidOperationException("Declarative UI generation failed for "+errors+" view(s).");
        }
    }
}
