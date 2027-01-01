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
        static double nextDrainAt;
        const long AssemblyWaitTicks=15*TimeSpan.TicksPerSecond;
        const string Prefix="DUI.AuiRuntime.";
        const string ManualKey=Prefix+"ManualRequest";
        static ViewSource Metadata(string p)=>AssetDatabase.LoadAllAssetsAtPath(p).OfType<ViewSource>().FirstOrDefault();
        static string Key(string p,string part)=>Prefix+part+"."+p;
        public static string Status(string p)=>SessionState.GetString(Key(p,"Status"),"");
        public static bool Failed(string p)
        {
            string stamp=SessionState.GetString(Key(p,"Failed"),"");
            return stamp.Length>0&&stamp==(Metadata(p)?.preparationKey??"unknown");
        }
        static void SetStatus(string p,string status)=>SessionState.SetString(Key(p,"Status"),status);
        static void Fail(string p,string reason,bool stale=false)
        {
            SessionState.SetString(Key(p,"Failed"),Metadata(p)?.preparationKey??"unknown");
            SessionState.EraseString(Key(p,"AssemblyWait"));
            SessionState.EraseString(Key(p,"Start"));
            SessionState.SetBool(Key(p,"WroteSource"),false);
            SetStatus(p,(stale?"DUI303: ":"Preparation failed: ")+reason+" Fix the Console errors/dependencies, then Prepare again.");
            AuiLog.Error(p+": "+Status(p));
        }
        static void Request(string p)
        {
            SessionState.SetBool(ManualKey,true);
            if(Pending().Contains(p))return; // preserve an in-flight request
            SessionState.EraseString(Key(p,"Failed"));
            SessionState.EraseString(Key(p,"Start"));
            SessionState.EraseString(Key(p,"AssemblyWait"));
            SessionState.SetBool(Key(p,"WroteSource"),false);
            Enqueue(p);
        }
        static bool PendingImport(ViewSource m)=>m?.diagnostics!=null&&m.diagnostics.Any(d=>d.code=="DUI304");
        static void Discover(string p)
        {
            if(Eligible(p)&&PendingImport(Metadata(p))&&!Failed(p))Enqueue(p);
        }
        public static bool AutoBuild { get=>EditorPrefs.GetBool("DUI.AuiRuntime.AutoPrepare",true); set { if(value==AutoBuild)return; EditorPrefs.SetBool("DUI.AuiRuntime.AutoPrepare",value); if(value) Kick(); } }
        // Session counters survive domain reload and distinguish actual Unity script
        // compilation from explicit AUI Udon preparation batches.
        public static int CSharpCompilations => SessionState.GetInt(Prefix+"CSharpCompilations",0);
        public static int UdonBatches => SessionState.GetInt(Prefix+"UdonBatches",0);
        static AuiBuildQueue()
        {
            EditorApplication.update+=Tick;
            UnityEditor.Compilation.CompilationPipeline.compilationStarted+=_ =>
                SessionState.SetInt(Prefix+"CSharpCompilations",CSharpCompilations+1);
        }
        static void Tick()
        {
            if((!AutoBuild&&!SessionState.GetBool(ManualKey,false))||draining||EditorApplication.isCompiling||EditorApplication.isUpdating||EditorApplication.isPlayingOrWillChangePlaymode)return;
            // The first import of a sample can occur before the postprocessor assembly is loaded.
            // Recover pending assets after reload, without rebuilding already complete prefabs.
            if(discoverOnLoad)
            {
                discoverOnLoad=false;
                foreach(var path in AssetDatabase.GetAllAssetPaths())
                {
                    Discover(path);
                }
            }
            if(Pending().Count>0){if(EditorApplication.timeSinceStartup>=nextDrainAt)DrainNow();}
            else SessionState.SetBool(ManualKey,false);
        }
        public static List<string> Pending()=>SessionState.GetString(QueueKey,"").Split(new[]{'\n'},StringSplitOptions.RemoveEmptyEntries).Distinct().ToList();
        static void Save(IEnumerable<string> p)=>SessionState.SetString(QueueKey,string.Join("\n",p.Distinct()));
        internal static bool Eligible(string p)=>p!=null&&p.EndsWith(".aui",StringComparison.OrdinalIgnoreCase)&&ViewRuntimeBackend.Uses(AssetImporter.GetAtPath(p) as ViewImporter,AuiRuntimeIntegration.VRChat);
        public static void Enqueue(string path)
        {
            if(!Eligible(path)||Failed(path))return;
            var p=Pending();if(p.Contains(path))return;
            p.Add(path);Save(p);SetStatus(path,"Queued");
            if(string.IsNullOrEmpty(SessionState.GetString(Key(path,"Start"),"")))SessionState.SetString(Key(path,"Start"),DateTime.UtcNow.Ticks.ToString());
        }
        public static void EnqueueAll(bool force=false){foreach(var path in AssetDatabase.GetAllAssetPaths())if(Eligible(path))Request(path);Kick();}
        public static void RebuildViews(IEnumerable<string> paths){foreach(var p in paths)Request(p);DrainNow();Kick();}
        public static void RebuildOne(string path){if(Path.IsPathRooted(path))path=AuiEditorEnv.AssetPath(path);if(!Eligible(path)){AuiLog.Warn("Enable AUI Runtime on the .aui importer and Apply before preparing it.");return;}Request(path);DrainNow();Kick();}
        public static void Kick(){EditorApplication.delayCall-=Tick;EditorApplication.delayCall+=Tick;}
        public static void DrainNow()
        {
            if(draining||EditorApplication.isCompiling||EditorApplication.isUpdating||EditorApplication.isPlayingOrWillChangePlaymode)return;
            draining=true;
            // Keep persisted requests until their work is finished, including during
            // script generation. A domain reload can resume the original request.
            var pending=Pending();
            AuiProgramAssets.ForgetPrograms();
            try
            {
                // This synchronous analysis batch only writes controller
                // sources. Refresh/import happens after analysis, so all its
                // views can share one fresh workspace/theme/language scan.
                // Individual ScriptedImporter transactions remain isolated.
                AuiEditorEnv.InvalidateWorkspace("runtime preparation batch");
                AuiEditorEnv.ForgetAllCompiles();
                AuiPrefabBuilder.ClearSpriteCache();
                var ready=new List<KeyValuePair<string,Armagan.AUI.Core.AuiCompileResult>>();
                bool wrote=false;
                var seen=new HashSet<string>(StringComparer.Ordinal);
                var scheduled=new HashSet<string>(pending,StringComparer.Ordinal);
                for(int index=0;index<pending.Count;index++)
                {
                    var path=pending[index];
                    if(!seen.Add(path))continue;
                    if(!Eligible(path)||Failed(path))continue;
                    try
                    {
                        SetStatus(path,"Analyzing markup and dependencies");
                        var analyze=System.Diagnostics.Stopwatch.StartNew();
                        var imp=(ViewImporter)AssetImporter.GetAtPath(path);
                        var r=ImportedRuntimeBackend.Compile(path,imp,out var settings,out var ws,isolated:false);
                        SessionState.SetString(Key(path,"AnalyzeMs"),analyze.ElapsedMilliseconds.ToString());
                        if(r.HasErrors){AuiEditorEnv.Report(r);SetStatus(path,"Markup or dependency errors; see diagnostics.");continue;}
                        string cs=ImportedRuntimeBackend.ScriptPath(path,r);
                        if(path.StartsWith("Assets/",StringComparison.Ordinal))
                        {
                            bool changed=AuiSourceWriter.Write(r,settings);wrote|=changed;
                            if(changed)SessionState.SetBool(Key(path,"WroteSource"),true);
                        }
                        else if(!ImportedRuntimeBackend.SourceMatches(path,r))throw new InvalidOperationException("Package view's pre-generated C# does not match the controller. Update the package source.");
                        ready.Add(new KeyValuePair<string,Armagan.AUI.Core.AuiCompileResult>(path,r));
                        foreach(var child in r.Info.NestedViews)
                            if(ws.Views.TryGetValue(child.ViewName,out var cp))
                            {
                                var ap=AuiEditorEnv.AssetPath(cp);
                                if(Eligible(ap)&&scheduled.Add(ap))pending.Add(ap);
                            }
                    }
                    catch(Exception e){Fail(path,e.Message);}
                }
                Save(Pending().Where(p=>!seen.Contains(p)).Concat(ready.Select(x=>x.Key)));
                if(wrote)
                {
                    // SessionState survives script reload. Only changed source is written by the upstream writer.
                    foreach(var pair in ready)
                    {
                        SetStatus(pair.Key,"Waiting for Unity C# compilation / reload");
                        SessionState.SetString(Key(pair.Key,"AssemblyWait"),DateTime.UtcNow.Ticks.ToString());
                    }
                    Save(Pending().Concat(ready.Select(x=>x.Key)));
                    nextDrainAt=EditorApplication.timeSinceStartup+.5;
                    AssetDatabase.Refresh();return;
                }
                if(ready.Count==0)return;
                // A reload may have occurred, or Unity may have rejected the C# source.
                // Do not compile Udon against the previous loaded controller.
                bool waitForAssembly=false,requestCompilation=false;
                foreach(var pair in ready.ToArray())
                {
                    string cs=ImportedRuntimeBackend.ScriptPath(pair.Key,pair.Value);
                    if(ImportedRuntimeBackend.LoadedControllerMatches(cs,ImportedRuntimeBackend.ControllerSignature(pair.Value)))continue;
                    // A matching source file can still be waiting for Unity to load its assembly.
                    // Request compilation only once, then allow bounded reload/resume.
                    if(!long.TryParse(SessionState.GetString(Key(pair.Key,"AssemblyWait"),""),out long since))
                    {
                        SessionState.SetString(Key(pair.Key,"AssemblyWait"),DateTime.UtcNow.Ticks.ToString());
                        requestCompilation=true;waitForAssembly=true;
                    }
                    else if(DateTime.UtcNow.Ticks-since<AssemblyWaitTicks)waitForAssembly=true;
                    else
                    {
                        Fail(pair.Key,"The C# assembly does not contain the generated controller signature. Resolve C# compilation errors.");
                        ready.Remove(pair);continue;
                    }
                    SetStatus(pair.Key,"Waiting for Unity C# compilation / reload");
                }
                Save(Pending().Where(p=>!seen.Contains(p)).Concat(ready.Select(x=>x.Key)));
                if(waitForAssembly)
                {
                    Save(Pending().Concat(ready.Select(x=>x.Key)));
                    nextDrainAt=EditorApplication.timeSinceStartup+.5;
                    if(requestCompilation)UnityEditor.Compilation.CompilationPipeline.RequestScriptCompilation();
                    return;
                }
                if(ready.Count==0)return;
                bool compile=AuiProgramAssets.EnsurePackageRuntime();
                foreach(var pair in ready)
                {
                    string cs=ImportedRuntimeBackend.ScriptPath(pair.Key,pair.Value);
                    if(pair.Key.StartsWith("Assets/",StringComparison.Ordinal))compile|=AuiProgramAssets.Ensure(cs);
                    compile|=!AuiProgramAssets.MatchesController(AuiProgramAssets.Find(cs),ImportedRuntimeBackend.ControllerSignature(pair.Value));
                }
                long udonMs=0;
                if(compile)
                {
                    foreach(var pair in ready)SetStatus(pair.Key,"Compiling Udon programs");
                    var clock=System.Diagnostics.Stopwatch.StartNew();
                    string error=null;
                    Application.LogCallback capture=(message,stack,kind)=>{if(error==null&&(kind==LogType.Error||kind==LogType.Exception||kind==LogType.Assert))error=message;};
                    Application.logMessageReceived+=capture;
                    SessionState.SetInt(Prefix+"UdonBatches",UdonBatches+1);
                    try { UdonSharp.Compiler.UdonSharpCompilerV1.CompileSync(new UdonSharp.Compiler.UdonSharpCompileOptions()); }
                    catch(Exception e){error=e.Message;}
                    finally{Application.logMessageReceived-=capture;}
                    udonMs=clock.ElapsedMilliseconds;
                    AuiProgramAssets.ForgetPrograms();
                    if(error!=null)
                    {
                        foreach(var pair in ready)Fail(pair.Key,error);
                        var finished=new HashSet<string>(ready.Select(x=>x.Key));
                        Save(Pending().Where(p=>!finished.Contains(p)));return;
                    }
                }
                foreach(var pair in ready)
                {
                    string cs=ImportedRuntimeBackend.ScriptPath(pair.Key,pair.Value);
                    if(!AuiProgramAssets.MatchesController(AuiProgramAssets.Find(cs),ImportedRuntimeBackend.ControllerSignature(pair.Value)))
                        Fail(pair.Key,"Compiled program is missing or does not match generated controller.",true);
                }
                // Child views before parents. Artifact dependencies also trigger parent reimport on future edits.
                var done=new HashSet<string>();var visiting=new HashSet<string>();var builtPaths=new List<string>();var builtNames=new List<string>();
                var readyByName=ready.ToLookup(x=>x.Value.ViewName,StringComparer.Ordinal);
                var rebuiltNames=new HashSet<string>(StringComparer.Ordinal);
                void Build(KeyValuePair<string,Armagan.AUI.Core.AuiCompileResult> pair)
                {
                    if(done.Contains(pair.Key))return;
                    if(!visiting.Add(pair.Key))throw new InvalidOperationException("Nested view cycle at "+pair.Key);
                    foreach(var nv in pair.Value.Info.NestedViews)
                        foreach(var child in readyByName[nv.ViewName])Build(child);
                    visiting.Remove(pair.Key);
                    if(Failed(pair.Key))throw new InvalidOperationException("Preparation failed: "+pair.Key);
                    var timer=System.Diagnostics.Stopwatch.StartNew();
                    // A visual edit can already have produced the current imported prefab.
                    // Do not run an identical import again just because Prepare was pressed.
                    var metadata=Metadata(pair.Key);
                    bool rebuiltChild=pair.Value.Info.NestedViews.Any(nv=>rebuiltNames.Contains(nv.ViewName));
                    bool current=!compile&&!rebuiltChild&&metadata!=null&&!metadata.hasErrors&&
                        metadata.preparationPhase=="Ready"&&metadata.preparationKey==pair.Value.Hash&&
                        metadata.controllerSignature==ImportedRuntimeBackend.ControllerSignature(pair.Value)&&
                        AssetDatabase.LoadMainAssetAtPath(pair.Key) is GameObject;
                    if(!current)
                    {
                        SetStatus(pair.Key,"Importing prefab");
                        AssetDatabase.ImportAsset(pair.Key,ImportAssetOptions.ForceUpdate|ImportAssetOptions.ForceSynchronousImport);
                        metadata=Metadata(pair.Key);
                        if(metadata==null||metadata.hasErrors||metadata.preparationPhase!="Ready"||
                            metadata.preparationKey!=pair.Value.Hash||
                            metadata.controllerSignature!=ImportedRuntimeBackend.ControllerSignature(pair.Value)||
                            !(AssetDatabase.LoadMainAssetAtPath(pair.Key) is GameObject))
                            throw new InvalidOperationException("Runtime import did not produce the current prepared view: "+pair.Key+". "+
                                (metadata?.preparationPhase??"Missing import metadata")+". Inspect its diagnostics.");
                        builtPaths.Add(pair.Key);builtNames.Add(pair.Value.ViewName);rebuiltNames.Add(pair.Value.ViewName);
                    }
                    done.Add(pair.Key);
                    SessionState.EraseString(Key(pair.Key,"Failed"));
                    bool changed=SessionState.GetBool(Key(pair.Key,"WroteSource"),false);
                    long elapsed=long.TryParse(SessionState.GetString(Key(pair.Key,"Start"),""),out long start)
                        ?(DateTime.UtcNow.Ticks-start)/TimeSpan.TicksPerMillisecond:timer.ElapsedMilliseconds;
                    string report="Ready — source "+(changed?"written":"unchanged")+"; analysis "+SessionState.GetString(Key(pair.Key,"AnalyzeMs"),"?")+" ms; Udon "+(compile?udonMs+" ms (batch)":"skipped")+"; import "+(current?"already current":timer.ElapsedMilliseconds+" ms")+"; request "+elapsed+" ms.";
                    SetStatus(pair.Key,report); AuiLog.Info(pair.Key+": "+report);
                    SessionState.EraseString(Key(pair.Key,"Start"));SessionState.EraseString(Key(pair.Key,"AssemblyWait"));SessionState.SetBool(Key(pair.Key,"WroteSource"),false);
                }
                foreach(var pair in ready)
                {
                    try{Build(pair);}catch(Exception e){if(!Failed(pair.Key))Fail(pair.Key,e.Message);}
                    finally{Save(Pending().Where(p=>p!=pair.Key));}
                }
                if(builtPaths.Count>0)
                {
                    // Restore upstream's table synchronization, but never create scene objects implicitly.
                    var settings=AuiEditorEnv.FindSettings();
                    AuiEditorEnv.InvalidateWorkspace("runtime preparation complete");
                    AuiLanguageTableBuilder.ApplyIfChanged(settings,AuiEditorEnv.Scan(settings));
                    AuiBuildHooks.Run(new AuiBuildReport(builtNames,builtPaths));
                }
            }
            catch(Exception e)
            {
                foreach(var p in pending)if(!Failed(p))Fail(p,e.Message);
                Save(Pending().Where(p=>!pending.Contains(p)));
            }
            finally{draining=false;if(Pending().Count==0)SessionState.SetBool(ManualKey,false);}
        }
        internal static bool IsDraining=>draining;
    }
    internal sealed class ImportedRuntimePostprocessor:AssetPostprocessor
    {
        static void OnPostprocessAllAssets(string[] imported,string[] deleted,string[] moved,string[] movedFrom)
        {
            if(imported.Concat(deleted).Concat(moved).Concat(movedFrom).Any(p=>
                p.EndsWith(".asset",StringComparison.OrdinalIgnoreCase)||p.EndsWith(".ttf",StringComparison.OrdinalIgnoreCase)||
                p.EndsWith(".otf",StringComparison.OrdinalIgnoreCase)||p.EndsWith(".mat",StringComparison.OrdinalIgnoreCase)))
                AuiTextMeasurer.InvalidateCache();
            if(imported.Any(p=>p.EndsWith(".asset",StringComparison.OrdinalIgnoreCase)&&
                AssetDatabase.LoadAssetAtPath<TMPro.TMP_Settings>(p)!=null))
            {
                EditorApplication.delayCall-=RetryMissingTmpFonts;
                EditorApplication.delayCall+=RetryMissingTmpFonts;
            }
            if(AuiBuildQueue.IsDraining)return;
            // Re-prepare only when the generated source/program is stale, not every prefab reimport.
            foreach(var path in imported)
            {
                if(!AuiBuildQueue.Eligible(path))continue;
                var meta=AssetDatabase.LoadAllAssetsAtPath(path).OfType<ViewSource>().FirstOrDefault();
                if(meta?.diagnostics!=null&&meta.diagnostics.Any(d=>d.code=="DUI304"))AuiBuildQueue.Enqueue(path);
            }
        }

        static void RetryMissingTmpFonts()
        {
            if(EditorApplication.isCompiling||EditorApplication.isUpdating||EditorApplication.isPlayingOrWillChangePlaymode)
            {
                EditorApplication.delayCall+=RetryMissingTmpFonts;
                return;
            }
            foreach(var path in AssetDatabase.GetAllAssetPaths())
            {
                if(!AuiBuildQueue.Eligible(path))continue;
                var metadata=AssetDatabase.LoadAllAssetsAtPath(path).OfType<ViewSource>().FirstOrDefault();
                if(metadata?.diagnostics!=null&&metadata.diagnostics.Any(d=>
                    d.code=="DUI305"&&d.message.StartsWith("Default TMP font is unavailable",StringComparison.Ordinal)))
                    AssetDatabase.ImportAsset(path,ImportAssetOptions.ForceUpdate);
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
