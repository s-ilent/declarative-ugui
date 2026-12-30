// SPDX-License-Identifier: MPL-2.0
using System;
using System.Collections.Generic;
using System.Linq;
using Armagan.AUI.Core;
using UnityEditor.AssetImporters;
using UnityEditor.Events;
using UnityEngine;
using UnityEngine.UI;

namespace DeclarativeUGUI.Editor
{
    public sealed class DisclosurePlan
    {
        public Toggle Header;
        public RectTransform Body;
        public LayoutElement Item;
        public CanvasGroup Gate;
        public float Duration;
    }

    internal static class DisclosureBaker
    {
        internal static void Bake(AssetImportContext ctx,AuiCompileResult r,Dictionary<int,GameObject> objects,PresentationBackend backend)
        {
            // Build and connect first; apply initial active states only after the
            // ToggleGroup members have been registered, including nested sections.
            var headers=NativeDisclosure.Headers(r).ToArray();
            foreach(var n in headers)
            {
                var header=objects[n.Index].GetComponent<Toggle>();
                var body=objects[NativeDisclosure.Body(r,n).Index];
                var group=NativeDisclosure.Group(r,n);
                if(group!=null)
                {
                    var owner=objects[group.Index];
                    var toggles=owner.GetComponent<ToggleGroup>()??owner.AddComponent<ToggleGroup>();
                    toggles.allowSwitchOff=true;
                    header.group=toggles;
                }
                float duration=NativeLifecycle.EffectiveSeconds(n,NativeDisclosure.Duration(n));
                if(duration==0)
                {
                    UnityEventTools.AddPersistentListener(header.onValueChanged,body.SetActive);
                    continue;
                }
                if(backend==PresentationBackend.Animator)
                    throw new InvalidOperationException("Animated disclosure requires LitMotion or VRCTween. Set disclosure-duration=0 for native instant disclosure.");
                var adapter=ViewLifecycleBackend.Find(backend);
                if(adapter==null)throw new InvalidOperationException("Install the optional "+backend+" presentation backend package.");
                var item=body.GetComponent<LayoutElement>();
                if(item==null||item.ignoreLayout)throw new InvalidOperationException("Disclosure body needs a normal flow LayoutElement.");
                if(body.GetComponent<RectMask2D>()==null)body.AddComponent<RectMask2D>();
                var gate=body.GetComponent<CanvasGroup>()??body.AddComponent<CanvasGroup>();
                adapter.BakeDisclosure(ctx,new DisclosurePlan{Header=header,Body=(RectTransform)body.transform,Item=item,Gate=gate,Duration=duration});
            }
            // The serialized preview matches the toggles, not an animation's first frame.
            foreach(var n in headers)
            {
                var header=objects[n.Index].GetComponent<Toggle>();
                objects[NativeDisclosure.Body(r,n).Index].SetActive(header.isOn);
            }
        }
    }
}
