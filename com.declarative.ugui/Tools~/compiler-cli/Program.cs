// SPDX-License-Identifier: MPL-2.0
using System;
using System.IO;
using System.Linq;
using Armagan.AUI.Core;

// No Unity assemblies or external NuGet packages. This exercises the actual shared compiler,
// not the Unity asset resolver or the hierarchy writer.
if(args.Length==0){Console.Error.WriteLine("Usage: dui-compiler <view.aui> [more views]");return 2;}
int failures=0;
foreach(string arg in args)
{
    try
    {
        string path=Path.GetFullPath(arg);
        var r=AuiCompiler.Compile(File.ReadAllText(path),path,new AuiCompileOptions{AuthoringOnly=true});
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
