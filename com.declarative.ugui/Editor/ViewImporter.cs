// SPDX-License-Identifier: MPL-2.0
using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.AssetImporters;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using Armagan.AUI.Core;

namespace DeclarativeUGUI.Editor
{
    public enum ViewOutput { WorldCanvas = 0, Component = 1 }
    public enum AuiRuntimeIntegration { Auto = 0, VRChat = 1, Managed = 2 }

    [ScriptedImporter(55,"aui", 100)]
    public sealed class ViewImporter : ScriptedImporter
    {
        [Tooltip("World Canvas can be placed directly into a scene. Component belongs under an existing Canvas.")]
        public ViewOutput output = ViewOutput.WorldCanvas;
        [Tooltip("World units per layout unit. Only applies to World Canvas output.")]
        [Min(.000001f)] public float worldScale=.001f;
        [Tooltip("Optional runtime Canvas child name. Empty preserves existing hierarchy names and prefab overrides.")]
        public string runtimeCanvasName="";
        [Tooltip("Optional default TextMeshPro font. Styles and font-asset attributes take precedence.")]
        public TMP_FontAsset defaultFont;
        [Tooltip("Enable the original AUI runtime through an installed runtime integration.")]
        public bool auiRuntime;
        [Tooltip("Auto preserves VRChat when both integrations are installed; otherwise uses Managed if available.")]
        public AuiRuntimeIntegration runtimeIntegration;
        [Tooltip("Presentation backend for entrance/exit, animated button states, sprite sequences, page navigation, overlays and contextual tooltips.")]
        public PresentationBackend presentationBackend=PresentationBackend.Animator;

        static string[] GatherDependenciesFromSourceFile(string path)
        {
            try
            {
                return AuthoringCompiler.EarlyArtifactDependencies(path,AuthoringCompiler.ReadSource(path))
                    .OrderBy(dep=>dep,StringComparer.Ordinal).ToArray();
            }
            catch(IOException){return Array.Empty<string>();} // normal import reports unreadable source
            catch(ArgumentException){return Array.Empty<string>();}
        }

        public override void OnImportAsset(AssetImportContext ctx)
        {
            var clock=System.Diagnostics.Stopwatch.StartNew();
            var metadata=ScriptableObject.CreateInstance<ViewSource>();
            metadata.name="Source and diagnostics";
            GameObject root=null;
            bool hasPrefab=false;
            try
            {
                metadata.source=AuthoringCompiler.ReadSource(ctx.assetPath);
                var runtime=auiRuntime ? ViewRuntimeBackend.Find(runtimeIntegration) : null;
                if(auiRuntime && runtime==null) throw new InvalidOperationException("AUI runtime requested but no runtime integration is installed.");
                if(runtime!=null)
                {
                    root=runtime.Import(ctx,this,metadata);
                    if(root!=null && !metadata.hasErrors)
                    {
                        ctx.AddObjectToAsset("view-prefab",root); ctx.SetMainObject(root); hasPrefab=true; root=null;
                    }
                }
                else
                {
                var r=AuthoringCompiler.Compile(ctx.assetPath,metadata.source);
                // Register dependencies even on failure so missing/repaired inputs trigger another import.
                metadata.dependencies=AuthoringCompiler.Dependencies(ctx.assetPath,r,defaultFont)
                    .Where(dep=>dep!=ctx.assetPath).OrderBy(dep=>dep,StringComparer.Ordinal).ToArray();
                // Keep source tracking even on failure. Only explicit imported objects
                // need artifact declarations here; the scheduler knows prefab/audio inputs,
                // and normal asset reads track actual chrome.
                var explicitAssets=new System.Collections.Generic.HashSet<string>(
                    AuthoringCompiler.Dependencies(ctx.assetPath,r,defaultFont,false),StringComparer.Ordinal);
                var earlyAssets=new System.Collections.Generic.HashSet<string>(
                    AuthoringCompiler.EarlyArtifactDependencies(ctx.assetPath,metadata.source),StringComparer.Ordinal);
                foreach(var dep in metadata.dependencies)
                {
                    ctx.DependsOnSourceAsset(dep);
                    if(!r.HasErrors&&explicitAssets.Contains(dep)&&!earlyAssets.Contains(dep)&&
                        !dep.EndsWith(".auis",StringComparison.OrdinalIgnoreCase)&&
                        !string.IsNullOrEmpty(AssetDatabase.AssetPathToGUID(dep,AssetPathToGUIDOptions.OnlyExistingAssets)))
                        ctx.DependsOnArtifact(dep);
                }
                // TMP caches its defaults globally: source tracking avoids declaring
                // an artifact that this particular importer may never load.
                var settings=Resources.Load<TMP_Settings>("TMP Settings");
                if(settings!=null&&!string.IsNullOrEmpty(AssetDatabase.GetAssetPath(settings)))ctx.DependsOnSourceAsset(AssetDatabase.GetAssetPath(settings));
                r=PrefabAuthoring.FinishCompile(ctx.assetPath,metadata.source,r,defaultFont);
                metadata.diagnostics=r.Diagnostics.Items.Select(d=>ViewDiagnostic.From(d,ctx.assetPath)).ToArray();
                metadata.hasErrors=r.HasErrors;
                if(!r.HasErrors)
                {
                    var writer=new HierarchyWriter(ctx.assetPath,r,false,defaultFont,importContext:ctx);
                    root=new GameObject(writer.RootObjectName,typeof(RectTransform));
                    writer.Apply(root,null,true);
                    TweenMotionBaker.Bake(ctx,r,writer.BuiltNodes,presentationBackend);
                    LifecycleBaker.Bake(ctx,r,writer.BuiltNodes,presentationBackend);
                    PageGroupBaker.Bake(ctx,r,writer.BuiltNodes,presentationBackend);
                    ModalBaker.Bake(ctx,r,writer.BuiltNodes,presentationBackend);
                    DisclosureBaker.Bake(ctx,r,writer.BuiltNodes,presentationBackend);
                    NoticeBaker.Bake(ctx,r,writer.BuiltNodes,presentationBackend);
                    TweenMotionBaker.BakeSounds(ctx.assetPath,r,writer.BuiltNodes);
                    if(output==ViewOutput.WorldCanvas)
                        root=WorldPrefabAuthoring.Wrap(root,r.Doc.Root.Get("backend")=="baked",new Vector2(r.Info.Width,r.Info.Height),worldScale);
                    ctx.AddObjectToAsset("view-prefab",root);
                    ctx.SetMainObject(root); hasPrefab=true;
                    root=null; // ownership transferred to the importer
                }
                }
            }
            catch(Exception e)
            {
                metadata.hasErrors=true;
                metadata.diagnostics=(metadata.diagnostics??Array.Empty<ViewDiagnostic>()).Concat(new[]{new ViewDiagnostic
                { severity=AuiSeverity.Error, code="DUI999", file=ctx.assetPath, message=e.Message + (string.IsNullOrEmpty(e.StackTrace) ? "" : "\n" + e.StackTrace) }}).ToArray();
            }
            finally { if(root!=null)DestroyImmediate(root); }
            metadata.importMilliseconds=clock.ElapsedMilliseconds;
            ctx.AddObjectToAsset("view",metadata);
            if(!hasPrefab) ctx.SetMainObject(metadata);
            if(metadata.hasErrors)
            {
                foreach(var d in (metadata.diagnostics??Array.Empty<ViewDiagnostic>()).Where(d=>d.severity==AuiSeverity.Error))
                    ctx.LogImportError(d.ToString());
            }
        }
    }
}
