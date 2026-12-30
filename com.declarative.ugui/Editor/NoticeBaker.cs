// SPDX-License-Identifier: MPL-2.0
using System;
using System.Linq;
using System.Collections.Generic;
using Armagan.AUI.Core;
using UnityEditor.AssetImporters;
using UnityEditor.Events;
using UnityEngine;
using UnityEngine.UI;

namespace DeclarativeUGUI.Editor
{
    public sealed class NoticePlan
    {
        public GameObject Owner;
        public CanvasGroup Surface;
        public Button[] ShowButtons,HideButtons;
        public float Timeout,Duration;
    }
    internal static class NoticeBaker
    {
        internal static void Bake(AssetImportContext ctx,AuiCompileResult r,Dictionary<int,GameObject> objects,PresentationBackend backend)
        {
            foreach(var n in NativeNotice.Notices(r))
            {
                var body=objects[n.Index];
                var show=NativeNotice.Buttons(r,n,true).Select(b=>objects[b.Index].GetComponent<Button>()).ToArray();
                var hide=NativeNotice.Buttons(r,n,false).Select(b=>objects[b.Index].GetComponent<Button>()).ToArray();
                var timeout=NativeNotice.Seconds(n,"notice-timeout");
                var duration=NativeLifecycle.EffectiveSeconds(n,NativeNotice.Seconds(n,"notice-duration"));
                if(timeout==0&&duration==0)
                {
                    foreach(var button in show)UnityEventTools.AddBoolPersistentListener(button.onClick,body.SetActive,true);
                    foreach(var button in hide)UnityEventTools.AddBoolPersistentListener(button.onClick,body.SetActive,false);
                }
                else
                {
                    if(backend==PresentationBackend.Animator)
                        throw new InvalidOperationException("Timed or fading notices require LitMotion or VRCTween. Use zero timeout and duration for instant manual notices.");
                    var adapter=ViewLifecycleBackend.Find(backend);
                    if(adapter==null)throw new InvalidOperationException("Install the optional "+backend+" presentation backend package.");
                    // The timer lives beside the surface, not on the inactive surface.
                    // The plain Transform is not a native layout participant.
                    var owner=new GameObject("DUIPART|"+n.Id+"|notice-driver");
                    owner.transform.SetParent(body.transform.parent,false);
                    var surface=body.GetComponent<CanvasGroup>()??body.AddComponent<CanvasGroup>();
                    adapter.BakeNotice(ctx,new NoticePlan{Owner=owner,Surface=surface,ShowButtons=show,HideButtons=hide,Timeout=timeout,Duration=duration});
                }
                body.SetActive(false);
            }
        }
    }
}
