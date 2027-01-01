// SPDX-License-Identifier: MPL-2.0
using System;
using System.Collections.Generic;
using UnityEngine;
using Unity.Profiling;

namespace Armagan.AUI.Managed
{
    /// <summary>Platform bridge for AUI's delayed Udon events. A single lazy scheduler
    /// handles inactive child views as well as active views, preserving the original
    /// frame/seconds guards. It is disabled when there are no pending events.</summary>
    public sealed class AuiManagedScheduler : MonoBehaviour
    {
        private struct Entry
        {
            public MonoBehaviour Owner;
            public Action Callback;
            public int Frame;
            public float Time;
        }

        private static AuiManagedScheduler instance;
        private readonly List<Entry> entries = new List<Entry>();
        private bool dispatching, needsCompact;
        private static readonly ProfilerMarker DispatchMarker = new ProfilerMarker("DuGUI.Managed.Scheduler.Dispatch");
        private static readonly ProfilerMarker CompactMarker = new ProfilerMarker("DuGUI.Managed.Scheduler.Compact");

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() { instance = null; }

        private static AuiManagedScheduler Instance()
        {
            if (instance != null) return instance;
            var go = new GameObject("AUI Managed Scheduler");
            DontDestroyOnLoad(go);
            instance = go.AddComponent<AuiManagedScheduler>();
            return instance;
        }

        public static void Frames(MonoBehaviour owner, Action callback, int frames)
        {
            if (!Application.isPlaying || owner == null) return;
            Enqueue(owner, callback, Time.frameCount + Mathf.Max(1, frames), float.NegativeInfinity);
        }

        public static void Seconds(MonoBehaviour owner, Action callback, float seconds)
        {
            if (!Application.isPlaying || owner == null) return;
            Enqueue(owner, callback, Time.frameCount + 1, Time.time + Mathf.Max(0, seconds));
        }

        private static void Enqueue(MonoBehaviour owner, Action callback, int frame, float time)
        {
            var scheduler = Instance();
            scheduler.entries.Add(new Entry { Owner = owner, Callback = callback, Frame = frame, Time = time });
            scheduler.enabled = true;
        }

        public static void Cancel(MonoBehaviour owner)
        {
            if (instance == null) return;
            var scheduler=instance;
            // Cancellation during a callback must not shift the dispatch cursor.
            // Tombstones also release references to cancelled callbacks immediately.
            for(int i=0;i<scheduler.entries.Count;i++)
            {
                var entry=scheduler.entries[i];
                if(entry.Owner==owner||entry.Owner==null)
                {
                    scheduler.entries[i]=default;
                    scheduler.needsCompact=true;
                }
            }
            if(!scheduler.dispatching)
            {
                scheduler.Compact();
                if(scheduler.entries.Count==0)scheduler.enabled=false;
            }
        }

        private void Update()
        {
            using(DispatchMarker.Auto())
            {
                // Time is constant within a Unity frame. New entries always
                // target at least the next frame, so scan only the original
                // prefix once, in insertion order. Mark an entry consumed
                // before invoking it, as callbacks may cancel or enqueue work.
                int limit=entries.Count,frame=Time.frameCount;
                float now=Time.time;
                dispatching=true;
                try
                {
                    for(int i=0;i<limit;i++)
                    {
                        var entry=entries[i];
                        if(entry.Owner==null)
                        {
                            entries[i]=default;
                            needsCompact=true;
                            continue;
                        }
                        if(entry.Frame>frame||entry.Time>now)continue;
                        entries[i]=default;
                        needsCompact=true;
                        try { entry.Callback(); }
                        catch(Exception e) { Debug.LogException(e,entry.Owner); }
                    }
                }
                finally
                {
                    dispatching=false;
                    Compact();
                    if(entries.Count==0)enabled=false;
                }
            }
        }

        private void Compact()
        {
            if(!needsCompact)return;
            using(CompactMarker.Auto())
            {
                int write=0;
                for(int read=0;read<entries.Count;read++)
                {
                    var entry=entries[read];
                    if(entry.Owner==null)continue;
                    if(write!=read)entries[write]=entry;
                    write++;
                }
                if(write<entries.Count)entries.RemoveRange(write,entries.Count-write);
                needsCompact=false;
            }
        }

        private void OnDestroy() { if (instance == this) instance = null; }
    }
}
