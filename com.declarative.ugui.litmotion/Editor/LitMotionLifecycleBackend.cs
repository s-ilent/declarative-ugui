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
        public override void BakeModal(AssetImportContext ctx,ModalPlan p)
        {
            var driver=p.Root.AddComponent<AuiLitModal>();
            driver.dialog=p.Dialog;driver.backdrop=p.Backdrop;driver.underlying=p.Underlying;
            driver.underlyingInteractable=p.UnderlyingInteractable;driver.underlyingRaycasts=p.UnderlyingRaycasts;
            driver.startOpen=p.StartOpen;driver.duration=p.Duration;
            driver.popupAnchor=p.PopupAnchor;driver.popupSide=p.PopupSide;driver.popupGap=p.PopupGap;
            foreach(var button in p.OpenButtons)UnityEventTools.AddPersistentListener(button.onClick,driver.Open);
            foreach(var button in p.CloseButtons)UnityEventTools.AddPersistentListener(button.onClick,driver.Close);
        }
        public override void BakePages(AssetImportContext ctx,PageGroupPlan p)
        {
            var driver=p.Root.AddComponent<AuiLitPages>();
            driver.pages=p.Pages;driver.tabs=p.Tabs;driver.strip=p.Strip;
            driver.defaultIndex=p.DefaultIndex;driver.duration=p.Duration;driver.sequential=p.Sequential;
            for(int i=0;i<p.Tabs.Length;i++)
                UnityEventTools.AddIntPersistentListener(p.Tabs[i].onClick,driver.Request,i);
        }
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
