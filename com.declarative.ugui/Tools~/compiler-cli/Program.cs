// SPDX-License-Identifier: MPL-2.0
using System;
using System.IO;
using System.Linq;
using Armagan.AUI.Core;
using DeclarativeUGUI.Tools;

// No Unity assemblies or external NuGet packages. This exercises the actual shared compiler,
// not the Unity asset resolver or the hierarchy writer.
void Usage()
{
    Console.Error.WriteLine("Usage: dui-compiler [--trace <trace.json> <iterations>] <view.aui> [more views]");
    Console.Error.WriteLine("       dui-compiler [--trace <trace.json> <iterations>] --runtime managed|udon <workspace> <runtime-package> <view.aui> [more views]");
}
RuntimeWorkspaceCompiler host=null;
string tracePath=null;
int iterations=0;
if(args.Length>0&&args[0]=="--trace")
{
    if(args.Length<4||!int.TryParse(args[2],out iterations)||iterations<3||iterations>1000){Usage();return 2;}
    tracePath=args[1]; args=args.Skip(3).ToArray();
}
if(args.Length==0){Usage();return 2;}
if(args[0]=="--runtime")
{
    if(args.Length<5 || (args[1]!="managed" && args[1]!="udon")){Usage();return 2;}
    try
    {
        host=new RuntimeWorkspaceCompiler(args[2],args[3],args[1]=="managed"?AuiRuntimeTarget.Managed:AuiRuntimeTarget.Udon);
        foreach(var d in host.Diagnostics.Items)Console.WriteLine(d);
        if(host.Diagnostics.HasErrors)return 1;
    }
    catch(Exception e){Console.Error.WriteLine(e.Message);return 1;}
    args=args.Skip(4).ToArray();
}
if(tracePath!=null)
{
    try { return CompilerTrace.Run(tracePath,iterations,args,(path,phase)=>host!=null
        ? host.Compile(path,phase)
        : AuiCompiler.Compile(File.ReadAllText(path),path,new AuiCompileOptions{AuthoringOnly=true,PhaseCompleted=phase})); }
    catch(Exception e){Console.Error.WriteLine(e.Message);return 1;}
}
int failures=0;
foreach(string arg in args)
{
    try
    {
        string path=Path.GetFullPath(arg);
        var r=host!=null?host.Compile(path):AuiCompiler.Compile(File.ReadAllText(path),path,new AuiCompileOptions{AuthoringOnly=true});
        foreach(var d in r.Diagnostics.Items)Console.WriteLine(d);
        if(r.HasErrors){failures++;continue;}
        Console.WriteLine($"{path}: {r.Doc.Nodes.Count} elements; backend={r.Doc.Root.Get("backend","native")}");
        foreach(var n in r.Doc.Nodes)
        {
            string style=string.Join("; ",r.Styles[n.Index].Values.OrderBy(kv=>kv.Key).Select(kv=>kv.Key+": "+kv.Value));
            string rect=r.Layout!=null?" rect="+r.Layout[n.Index].Local:"";
            Console.WriteLine(new string(' ',n.Depth*2)+n.Tag+" #"+n.Id+" "+style+rect);
        }
    }
    catch(Exception e){failures++;Console.Error.WriteLine(arg+": "+e.Message);}
}
return failures==0?0:1;
