// SPDX-License-Identifier: MPL-2.0
using System;
using UnityEditor;
using UnityEditor.AssetImporters;
using UnityEditor.Events;
using UnityEngine;
using UnityEngine.UI;
using System.Linq;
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
            driver.enterDuration=p.EnterDuration;driver.exitDuration=p.ExitDuration;
            driver.enterEffect=p.EnterEffect;driver.exitEffect=p.ExitEffect;
            driver.enterEase=p.EnterEase;driver.exitEase=p.ExitEase;
            driver.popupAnchor=p.PopupAnchor;driver.popupAnchors=p.PopupAnchors??Array.Empty<RectTransform>();driver.popupSide=p.PopupSide;driver.popupGap=p.PopupGap;
            driver.cascade=p.Cascade;driver.parentDialog=p.ParentDialog;driver.peerDialogs=p.PeerDialogs;
            driver.contextOpeners=p.TextTargets!=null?p.OpenButtons:Array.Empty<UnityEngine.UI.Button>();
            driver.textTargets=p.TextTargets??Array.Empty<TMPro.TMP_Text>();
            driver.textSources=p.TextSources??Array.Empty<TMPro.TMP_Text>();
            if(p.OpenButtons.Length==1)driver.focusTrigger=p.OpenButtons[0].gameObject;
            if(p.Cascade)
            {
                // Explicit vertical navigation stays inside the active surface.
                var items=p.Dialog.GetComponentsInChildren<Selectable>(true).Where(item=>item.interactable&&item.navigation.mode!=Navigation.Mode.None).ToArray();
                for(int i=0;i<items.Length;i++)
                {
                    var nav=items[i].navigation;nav.mode=Navigation.Mode.Explicit;
                    nav.selectOnUp=items[(i+items.Length-1)%items.Length];nav.selectOnDown=items[(i+1)%items.Length];
                    nav.selectOnLeft=null;nav.selectOnRight=null;items[i].navigation=nav;
                }
            }
            foreach(var button in p.OpenButtons)
                if(p.OpenButtons.Length==1)UnityEventTools.AddPersistentListener(button.onClick,driver.Open);
                else UnityEventTools.AddObjectPersistentListener<GameObject>(button.onClick,driver.OpenFrom,button.gameObject);
            foreach(var button in p.CloseButtons)UnityEventTools.AddPersistentListener(button.onClick,driver.Close);
        }
        public override void BakePages(AssetImportContext ctx,PageGroupPlan p)
        {
            var driver=p.Root.AddComponent<AuiLitPages>();
            driver.pages=p.Pages;driver.tabs=p.Tabs;driver.strip=p.Strip;driver.selector=p.Selector;
            driver.defaultIndex=p.DefaultIndex;driver.duration=p.Duration;driver.sequential=p.Sequential;
            if(p.Selector!=null)UnityEventTools.AddPersistentListener(p.Selector.onValueChanged,driver.SelectPage);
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
