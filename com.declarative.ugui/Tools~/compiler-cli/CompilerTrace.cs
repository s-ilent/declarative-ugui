// SPDX-License-Identifier: MPL-2.0
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.Json;
using Armagan.AUI.Core;

namespace DeclarativeUGUI.Tools
{
    internal static class CompilerTrace
    {
        private sealed record Sample(string View,int Iteration,string Phase,double StartUs,double DurationUs,long Bytes);
        public static int Run(string output,int iterations,string[] paths,Func<string,Action<string>,AuiCompileResult> compile)
        {
            var events=new List<Sample>();
            var origin=Stopwatch.GetTimestamp();
            double Us(long ticks)=>ticks*1000000.0/Stopwatch.Frequency;
            string Number(double n)=>n.ToString("0.000",CultureInfo.InvariantCulture);
            double Median(IEnumerable<double> source)
            {
                var a=source.OrderBy(v=>v).ToArray();
                return (a[(a.Length-1)/2]+a[a.Length/2])*.5;
            }
            foreach(string source in paths)
            {
                string path=Path.GetFullPath(source),name=Path.GetFileName(path);
                // Warm JIT and host caches; retain no timings from these runs.
                for(int i=0;i<3;i++)
                {
                    var warm=compile(path,null);
                    if(warm.HasErrors)throw new InvalidOperationException(name+": "+string.Join("\n",warm.Diagnostics.Items));
                }
                string signature=null;
                var receipts=new List<Sample>();
                int nodes=0;
                for(int i=0;i<iterations;i++)
                {
                    int iteration=i;
                    // Buffer one measurement per known phase; no file I/O or console output
                    // in the timed loop. Allocations are managed current-thread bytes.
                    var spans=new List<Sample>(12);
                    long start=Stopwatch.GetTimestamp(),last=start;
                    long startBytes=GC.GetAllocatedBytesForCurrentThread(),lastBytes=startBytes;
                    void Phase(string phase)
                    {
                        long end=Stopwatch.GetTimestamp(),bytes=GC.GetAllocatedBytesForCurrentThread();
                        spans.Add(new Sample(name,iteration,phase,Us(last-origin),Us(end-last),bytes-lastBytes));
                        // Exclude the trace collector's allocation/time from subsequent phase spans.
                        last=Stopwatch.GetTimestamp();lastBytes=GC.GetAllocatedBytesForCurrentThread();
                    }
                    var result=compile(path,Phase);
                    long end=Stopwatch.GetTimestamp(),endBytes=GC.GetAllocatedBytesForCurrentThread();
                    if(result.HasErrors)throw new InvalidOperationException(name+": "+string.Join("\n",result.Diagnostics.Items));
                    string current=result.GeneratedSource;
                    if(signature!=null&&signature!=current)throw new InvalidOperationException(name+": non-deterministic generated code");
                    signature=current;nodes=result.Doc.Nodes.Count;
                    spans.Add(new Sample(name,i,"finalize",Us(last-origin),Us(end-last),endBytes-lastBytes));
                    // Total wall time includes callback overhead; total allocation sums phase intervals.
                    spans.Add(new Sample(name,i,"compile_total",Us(start-origin),Us(end-start),spans.Sum(x=>x.Bytes)));
                    receipts.AddRange(spans);
                }
                events.AddRange(receipts);
                Console.WriteLine($"TRACE {name}: {nodes} expanded nodes; {iterations} measured warm runs");
                foreach(var group in receipts.GroupBy(x=>x.Phase))
                    Console.WriteLine($"TRACE {name} {group.Key}: median_ms={Number(Median(group.Select(x=>x.DurationUs))/1000)} median_KiB={Number(Median(group.Select(x=>(double)x.Bytes))/1024)}");
            }
            string full=Path.GetFullPath(output);
            Directory.CreateDirectory(Path.GetDirectoryName(full));
            var json=new
            {
                displayTimeUnit="ms",
                traceEvents=events.Select(x=>new {name=x.Phase,cat=x.View,ph="X",pid=1,tid=1,ts=x.StartUs,dur=x.DurationUs,
                    args=new {view=x.View,iteration=x.Iteration,allocated_bytes=x.Bytes}}),
                metadata=new {scope="portable compiler only; no Unity/TMP, Canvas rebuild, GPU or Udon execution",warmup_iterations=3,measured_iterations=iterations}
            };
            File.WriteAllText(full,JsonSerializer.Serialize(json));
            Console.WriteLine("TRACE saved "+Path.GetFileName(full));
            return 0;
        }
    }
}
