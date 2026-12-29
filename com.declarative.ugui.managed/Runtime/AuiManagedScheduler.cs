// SPDX-License-Identifier: MPL-2.0
using System;
using System.Collections.Generic;
using UnityEngine;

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
            instance.entries.RemoveAll(entry => entry.Owner == owner || entry.Owner == null);
            if (instance.entries.Count == 0) instance.enabled = false;
        }

        private void Update()
        {
            // Remove before dispatch: callbacks may enqueue another event or destroy their
            // owner. New entries always target a later frame.
            for (int i = 0; i < entries.Count;)
            {
                var entry = entries[i];
                if (entry.Owner == null) { entries.RemoveAt(i); continue; }
                if (entry.Frame > Time.frameCount || entry.Time > Time.time) { i++; continue; }
                entries.RemoveAt(i);
                try { entry.Callback(); }
                catch (Exception e) { Debug.LogException(e, entry.Owner); }
                i = 0;
            }
            if (entries.Count == 0) enabled = false;
        }

        private void OnDestroy() { if (instance == this) instance = null; }
    }
}
