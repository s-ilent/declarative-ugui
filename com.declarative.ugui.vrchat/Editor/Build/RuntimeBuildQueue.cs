// SPDX-License-Identifier: MPL-2.0
// Adaptation of AUI's delayed source/program build queue for ScriptedImporter-owned prefab output.
using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using DeclarativeUGUI.Editor;
namespace Armagan.AUI.Editor
{
    [InitializeOnLoad]
    public static class AuiBuildQueue
    {
        const string QueueKey="DUI.AuiRuntime.PrepareQueue";
        static bool draining;
        static bool discoverOnLoad=true;
        public static bool AutoBuild { get=>EditorPrefs.GetBool("DUI.AuiRuntime.AutoPrepare",true); set { EditorPrefs.SetBool("DUI.AuiRuntime.AutoPrepare",value); if(value) Kick(); } }
        static AuiBuildQueue(){EditorApplication.update+=Tick;}
        static void Tick()
        {
            if(!AutoBuild||draining||EditorApplication.isCompiling||EditorApplication.isUpdating||EditorApplication.isPlayingOrWillChangePlaymode)return;
            // The first import of a sample can occur before the postprocessor assembly is loaded.
            // Recover pending assets after reload, without rebuilding already complete prefabs.
            if(discoverOnLoad)
            {
                discoverOnLoad=false;
                foreach(var path in AssetDatabase.GetAllAssetPaths())
                {
                    if(!Eligible(path))continue;
                    var meta=AssetDatabase.LoadAllAssetsAtPath(path).OfType<ViewSource>().FirstOrDefault();
                    if(meta?.diagnostics!=null&&meta.diagnostics.Any(d=>d.code=="DUI303"))Enqueue(path);
                }
            }
            if(Pending().Count>0)DrainNow();
        }
        public static List<string> Pending()=>SessionState.GetString(QueueKey,"").Split(new[]{'\n'},StringSplitOptions.RemoveEmptyEntries).Distinct().ToList();
        static void Save(IEnumerable<string> p)=>SessionState.SetString(QueueKey,string.Join("\n",p.Distinct()));
        internal static bool Eligible(string p)=>p!=null&&p.EndsWith(".aui",StringComparison.OrdinalIgnoreCase)&&(AssetImporter.GetAtPath(p) as ViewImporter)?.auiRuntime==true;
        public static void Enqueue(string path){if(!Eligible(path))return;var p=Pending();if(!p.Contains(path)){p.Add(path);Save(p);}}
        public static void EnqueueAll(bool force=false){foreach(var path in AssetDatabase.GetAllAssetPaths())if(Eligible(path))Enqueue(path);Kick();}
        public static void RebuildViews(IEnumerable<string> paths){foreach(var p in paths)Enqueue(p);DrainNow();}
        public static void RebuildOne(string path){if(Path.IsPathRooted(path))path=AuiEditorEnv.AssetPath(path);if(!Eligible(path)){AuiLog.Warn("Enable AUI Runtime on the .aui importer and Apply before preparing it.");return;}Enqueue(path);DrainNow();}
        public static void Kick(){EditorApplication.delayCall-=Tick;EditorApplication.delayCall+=Tick;}
        public static void DrainNow()
        {
            if(draining||EditorApplication.isCompiling||EditorApplication.isUpdating||EditorApplication.isPlayingOrWillChangePlaymode)return;
            draining=true;
            var pending=Pending();Save(Array.Empty<string>());
            AuiProgramAssets.ForgetPrograms();
            try
            {
                var ready=new List<KeyValuePair<string,Armagan.AUI.Core.AuiCompileResult>>();
                bool wrote=false;
                var seen=new HashSet<string>(StringComparer.Ordinal);
                for(int index=0;index<pending.Count;index++)
                {
                    var path=pending[index];
                    if(!seen.Add(path))continue;
                    if(!Eligible(path))continue;
                    try
                    {
                        var imp=(ViewImporter)AssetImporter.GetAtPath(path);
                        var r=ImportedRuntimeBackend.Compile(path,imp,out var settings,out var ws);
                        if(r.HasErrors){AuiEditorEnv.Report(r);continue;}
                        string cs=ImportedRuntimeBackend.ScriptPath(path,r);
                        if(path.StartsWith("Assets/",StringComparison.Ordinal))wrote|=AuiSourceWriter.Write(r,settings);
                        else if(!File.Exists(ImportedRuntimeBackend.Physical(Path.ChangeExtension(cs,".g.cs"))))throw new InvalidOperationException("Package views require pre-generated C# sources.");
                        ready.Add(new KeyValuePair<string,Armagan.AUI.Core.AuiCompileResult>(path,r));
                        foreach(var child in r.Info.NestedViews)
                            if(ws.Views.TryGetValue(child.ViewName,out var cp))
                            {
                                var ap=AuiEditorEnv.AssetPath(cp);
                                if(Eligible(ap)&&!seen.Contains(ap))pending.Add(ap);
                            }
                    }
                    catch(Exception e){AuiLog.Error(path+": "+e);}
                }
                if(wrote)
                {
                    // SessionState survives script reload. Only changed source is written by the upstream writer.
                    Save(Pending().Concat(ready.Select(x=>x.Key)));
                    AssetDatabase.Refresh();return;
                }
                if(ready.Count==0)return;
                AuiProgramAssets.EnsurePackageRuntime();
                bool compile=false;
                foreach(var pair in ready)
                {
                    string cs=ImportedRuntimeBackend.ScriptPath(pair.Key,pair.Value);
                    if(pair.Key.StartsWith("Assets/",StringComparison.Ordinal))compile|=AuiProgramAssets.Ensure(cs);
                    compile|=!AuiProgramAssets.HasProgram(AuiProgramAssets.Find(cs));
                }
                if(compile||ready.Count>0)
                {
                    UdonSharp.Compiler.UdonSharpCompilerV1.CompileSync(new UdonSharp.Compiler.UdonSharpCompileOptions());
                    AuiProgramAssets.ForgetPrograms();
                }
                // Child views before parents. Artifact dependencies also trigger parent reimport on future edits.
                var done=new HashSet<string>();var visiting=new HashSet<string>();var builtPaths=new List<string>();var builtNames=new List<string>();
                void Build(KeyValuePair<string,Armagan.AUI.Core.AuiCompileResult> pair)
                {
                    if(done.Contains(pair.Key))return;
                    if(!visiting.Add(pair.Key))throw new InvalidOperationException("Nested view cycle at "+pair.Key);
                    foreach(var nv in pair.Value.Info.NestedViews)
                        foreach(var child in ready.Where(x=>x.Value.ViewName==nv.ViewName))Build(child);
                    visiting.Remove(pair.Key);
                    AssetDatabase.ImportAsset(pair.Key,ImportAssetOptions.ForceUpdate|ImportAssetOptions.ForceSynchronousImport);
                    if(AssetDatabase.LoadAssetAtPath<GameObject>(pair.Key)==null)
                        throw new InvalidOperationException("Runtime import did not produce a prefab: "+pair.Key+". Inspect its diagnostics.");
                    done.Add(pair.Key);builtPaths.Add(pair.Key);builtNames.Add(pair.Value.ViewName);
                }
                foreach(var pair in ready)try{Build(pair);}catch(Exception e){AuiLog.Error(e.ToString());}
                if(builtPaths.Count>0)
                {
                    // Restore upstream's table synchronization, but never create scene objects implicitly.
                    var settings=AuiEditorEnv.FindSettings();
                    AuiEditorEnv.InvalidateWorkspace("runtime preparation complete");
                    AuiLanguageTableBuilder.ApplyIfChanged(settings,AuiEditorEnv.Scan(settings));
                    AuiBuildHooks.Run(new AuiBuildReport(builtNames,builtPaths));
                }
            }
            finally{draining=false;}
        }
        internal static bool IsDraining=>draining;
    }
    internal sealed class ImportedRuntimePostprocessor:AssetPostprocessor
    {
        static void OnPostprocessAllAssets(string[] imported,string[] deleted,string[] moved,string[] movedFrom)
        {
            if(AuiBuildQueue.IsDraining)return;
            // Re-prepare only when the generated source/program is stale, not every prefab reimport.
            foreach(var path in imported)
            {
                if(!AuiBuildQueue.Eligible(path))continue;
                var meta=AssetDatabase.LoadAllAssetsAtPath(path).OfType<ViewSource>().FirstOrDefault();
                if(meta?.diagnostics!=null&&meta.diagnostics.Any(d=>d.code=="DUI303"))AuiBuildQueue.Enqueue(path);
            }
        }
    }
    public sealed class RuntimeBuildQueueWindow:EditorWindow
    {
        public static void Open()=>GetWindow<RuntimeBuildQueueWindow>("AUI preparation");
        void OnGUI()
        {
            AuiBuildQueue.AutoBuild=EditorGUILayout.Toggle("Auto prepare",AuiBuildQueue.AutoBuild);
            foreach(var path in AuiBuildQueue.Pending())EditorGUILayout.LabelField(path);
            if(GUILayout.Button("Prepare pending views"))AuiBuildQueue.DrainNow();
        }
    }
}
