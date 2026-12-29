// SPDX-License-Identifier: MPL-2.0
using System;
using UnityEditor;
using UnityEditor.AssetImporters;
using UnityEditor.Events;
using UnityEngine;
using DeclarativeUGUI.Editor;


namespace DeclarativeUGUI.LitMotionBackend.Editor
{
    public sealed class LitMotionLifecycleBackend : ViewLifecycleBackend
    {
        public override PresentationBackend Kind => PresentationBackend.LitMotion;
        public override void Bake(AssetImportContext ctx,LifecyclePlan p)
        {
            var driver=p.Root.AddComponent<AuiLitPresentation>();
            driver.gate=p.Gate;driver.gateAlpha=p.GateAlpha;driver.targets=p.Targets;driver.alpha=p.Alpha;driver.scale=p.Scale;
            driver.enterDuration=p.EnterDuration;driver.exitDuration=p.ExitDuration;driver.enterDelay=p.EnterDelay;driver.exitDelay=p.ExitDelay;
            driver.enterScale=p.EnterScale;driver.exitScale=p.ExitScale;driver.enterEase=p.EnterEase;driver.exitEase=p.ExitEase;driver.enterTime=p.EnterTime;driver.exitTime=p.ExitTime;
            foreach(var button in p.ExitButtons)UnityEventTools.AddPersistentListener(button.onClick,driver.Exit);
        }
    }
}
