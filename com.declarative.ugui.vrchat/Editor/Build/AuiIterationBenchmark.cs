// SPDX-License-Identifier: MPL-2.0
using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using DeclarativeUGUI.Editor;
using Armagan.AUI.Core;

namespace Armagan.AUI.Editor
{
    // Opt-in, reload-resumable editor benchmark. The original sample is never edited.
    [InitializeOnLoad]
    public static class AuiIterationBenchmark
    {
        const string K="DUI.Iteration.";
        static readonly string[] Stages={"Cold preparation","Text/style edit","Layout edit","Binding edit"};
        static AuiIterationBenchmark(){EditorApplication.update+=Tick;}

        [MenuItem("AUI/Benchmark atmosphere control iteration",false,33)]
        public static void Start()
        {
            if(SessionState.GetString(K+"Path","").Length!=0){Debug.LogWarning("[AUI benchmark] A benchmark is already active.");return;}
            var sample=AssetDatabase.FindAssets("AtmosphereControlsDemo",new[]{"Assets"}).Select(AssetDatabase.GUIDToAssetPath)
                .FirstOrDefault(p=>p.EndsWith("/AtmosphereControlsDemo.aui",StringComparison.Ordinal));
            if(sample==null){Debug.LogError("[AUI benchmark] Import the Demo sample first.");return;}
            string template=Path.ChangeExtension(sample,".cs.txt");
            if(!File.Exists(template)){Debug.LogError("[AUI benchmark] Missing controller template.");return;}
            string name="AtmosphereIteration"+Guid.NewGuid().ToString("N").Substring(0,8);
            string folder="Assets/"+name;AssetDatabase.CreateFolder("Assets",name);
            string path=folder+"/"+name+".aui";
            string markup=File.ReadAllText(sample).Replace("AtmosphereControlsDemo",name);
            File.WriteAllText(Path.ChangeExtension(path,".cs.txt"),File.ReadAllText(template).Replace("AtmosphereControlsDemo",name));
            string meta=File.ReadAllText(sample+".meta");
            meta=System.Text.RegularExpressions.Regex.Replace(meta,@"(?m)^guid: [a-f0-9]+$","guid: "+Guid.NewGuid().ToString("N"));
            File.WriteAllText(path+".meta",meta.Replace("AtmosphereControlsDemo",name));
            SessionState.SetString(K+"Path",path);SessionState.SetString(K+"Report","");
            Begin(path,markup,0);
        }

        static void Begin(string path,string markup,int stage)
        {
            SessionState.SetInt(K+"Stage",stage);SessionState.SetString(K+"Start",DateTime.UtcNow.Ticks.ToString());
            File.WriteAllText(path,markup);
            AssetDatabase.ImportAsset(path,ImportAssetOptions.ForceUpdate|ImportAssetOptions.ForceSynchronousImport);
            AuiBuildQueue.RebuildOne(path);
        }

        static void Tick()
        {
            string path=SessionState.GetString(K+"Path","");
            if(path.Length==0||EditorApplication.isCompiling||EditorApplication.isUpdating||EditorApplication.isPlayingOrWillChangePlaymode||AuiBuildQueue.IsDraining)return;
            if(!File.Exists(path)){Stop("Scratch view removed.");return;}
            var metadata=AssetDatabase.LoadAllAssetsAtPath(path).OfType<ViewSource>().FirstOrDefault();
            string status=AuiBuildQueue.Status(path);
            if(AuiBuildQueue.Failed(path)||metadata?.hasErrors==true){Stop(status+"; inspect "+path);return;}
            if(!status.StartsWith("Ready",StringComparison.Ordinal)||metadata?.preparationPhase!="Ready")
            {
                if(long.TryParse(SessionState.GetString(K+"Start",""),out long start)&&DateTime.UtcNow.Ticks-start>TimeSpan.FromMinutes(5).Ticks)
                    Stop("Timed out waiting for preparation; inspect Console.");
                return;
            }
            int stage=SessionState.GetInt(K+"Stage",0);
            string gen=Path.ChangeExtension(path,".g.cs");
            string hash=AuiCompiler.Sha1(File.ReadAllText(gen)),time=File.GetLastWriteTimeUtc(gen).Ticks.ToString();
            bool same=hash==SessionState.GetString(K+"Hash","")&&time==SessionState.GetString(K+"WriteTime","");
            long elapsed=(DateTime.UtcNow.Ticks-long.Parse(SessionState.GetString(K+"Start","0")))/TimeSpan.TicksPerMillisecond;
            string result=Stages[stage]+": "+elapsed+" ms wall; "+status+"; generated file "+(stage==0?"created":same?"unchanged":"changed");
            string report=SessionState.GetString(K+"Report","")+result+"\n";SessionState.SetString(K+"Report",report);
            Debug.Log("[AUI benchmark] "+result);
            if((stage==1||stage==2)&&!same){Stop("Visual-only edit unexpectedly rewrote controller.");return;}
            if(stage==3&&same){Stop("Binding edit did not change controller.");return;}
            if(stage==3){Stop("Finished. Scratch assets retained at "+Path.GetDirectoryName(path)+".\n"+report);return;}
            SessionState.SetString(K+"Hash",hash);SessionState.SetString(K+"WriteTime",time);
            string markup=File.ReadAllText(path);
            if(stage==0)markup=markup.Replace("Atmosphere controls","Atmosphere controls revised").Replace("#9CC5D6","#B6E0ED");
            else if(stage==1)markup=markup.Replace("gap: 9","gap: 13");
            else markup=markup.Replace("class=\"note\">Iteration note</text>","class=\"note\" text=\"{weatherNote}\"/>");
            Begin(path,markup,stage+1);
        }

        [MenuItem("AUI/Stop atmosphere iteration benchmark",false,34)]
        public static void Cancel()=>Stop("Stopped. Scratch assets retained.");
        static void Stop(string reason)
        {
            SessionState.EraseString(K+"Path");
            Debug.Log("[AUI benchmark] "+reason);
        }
    }
}
