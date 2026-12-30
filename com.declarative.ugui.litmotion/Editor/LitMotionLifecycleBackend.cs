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
        static AuiLitFocusRelay Relay(GameObject go)
        {
            var relay=go.GetComponent<AuiLitFocusRelay>();
            return relay!=null?relay:go.AddComponent<AuiLitFocusRelay>();
        }
        static Selectable[] FocusItems(Transform scope)=>scope.GetComponentsInChildren<Selectable>(true)
            .Where(item=>item.navigation.mode!=Navigation.Mode.None&&!AuiLitFocusRelay.IsDropdownTemplate(item)).ToArray();
        public override void BakeNotice(AssetImportContext ctx,NoticePlan p)
        {
            var driver=p.Owner.AddComponent<AuiLitNotice>();
            driver.surface=p.Surface;driver.timeout=p.Timeout;driver.duration=p.Duration;
            driver.authoredAlpha=p.Surface.alpha;driver.authoredInteractable=p.Surface.interactable;driver.authoredRaycasts=p.Surface.blocksRaycasts;
            foreach(var button in p.ShowButtons)UnityEventTools.AddPersistentListener(button.onClick,driver.Show);
            foreach(var button in p.HideButtons)UnityEventTools.AddPersistentListener(button.onClick,driver.Hide);
        }
        public override void BakeDisclosure(AssetImportContext ctx,DisclosurePlan p)
        {
            var driver=p.Header.gameObject.AddComponent<AuiLitDisclosure>();
            driver.header=p.Header;driver.body=p.Body;driver.item=p.Item;driver.gate=p.Gate;
            driver.measureRoot=(RectTransform)p.Body.parent;driver.duration=p.Duration;
            driver.naturalMin=p.Item.minHeight;driver.naturalPreferred=p.Item.preferredHeight;driver.naturalFlexible=p.Item.flexibleHeight;
            driver.naturalInteractable=p.Gate.interactable;driver.naturalRaycasts=p.Gate.blocksRaycasts;
            UnityEventTools.AddPersistentListener(p.Header.onValueChanged,driver.Changed);
        }
        public override void BakeModal(AssetImportContext ctx,ModalPlan p)
        {
            if(p.Contents!=null)Bake(ctx,p.Contents);
            var driver=p.Root.AddComponent<AuiLitModal>();
            if(p.Contents!=null)
            {
                driver.contents=p.Contents.Root.GetComponent<AuiLitPresentation>();
                driver.contentEnterTime=p.Contents.EnterTime;driver.contentExitTime=p.Contents.ExitTime;
            }
            driver.dialog=p.Dialog;driver.backdrop=p.Backdrop;driver.underlying=p.Underlying;
            driver.underlyingInteractable=p.UnderlyingInteractable;driver.underlyingRaycasts=p.UnderlyingRaycasts;
            driver.startOpen=p.StartOpen;driver.duration=p.Duration;
            driver.enterDuration=p.EnterDuration;driver.exitDuration=p.ExitDuration;
            driver.scaleFactor=p.ScaleFactor;driver.slideOffset=p.SlideOffset;driver.scaleOrigin=p.ScaleOrigin;
            driver.enterEffect=p.EnterEffect;driver.exitEffect=p.ExitEffect;
            driver.enterEase=p.EnterEase;driver.exitEase=p.ExitEase;
            driver.popupAnchor=p.PopupAnchor;driver.popupAnchors=p.PopupAnchors??Array.Empty<RectTransform>();driver.popupSide=p.PopupSide;driver.popupGap=p.PopupGap;
            driver.fitViewport=p.FitViewport;driver.preferredSize=p.PreferredSize;
            driver.margin=p.Margin;driver.popupAlignment=p.Alignment;driver.popupFlip=p.Flip;
            driver.cascade=p.Cascade;driver.parentDialog=p.ParentDialog;driver.peerDialogs=p.PeerDialogs;
            driver.contextOpeners=p.TextTargets!=null?p.OpenButtons:Array.Empty<UnityEngine.UI.Button>();
            driver.textTargets=p.TextTargets??Array.Empty<TMPro.TMP_Text>();
            driver.textSources=p.TextSources??Array.Empty<TMPro.TMP_Text>();
            if(p.OpenButtons.Length==1)driver.focusTrigger=p.OpenButtons[0].gameObject;
            driver.dismissable=p.Dismissable;driver.initialFocus=p.InitialFocus;
            driver.focusItems=FocusItems(p.Dialog.transform);
            Relay(p.Dialog.gameObject).modal=driver;
            foreach(var item in driver.focusItems)
            {
                // Keep native selection and value adjustment. The relay performs spatial
                // navigation with live eligible candidates; null links prevent a second move.
                var nav=item.navigation;nav.mode=Navigation.Mode.Explicit;
                nav.selectOnUp=nav.selectOnDown=nav.selectOnLeft=nav.selectOnRight=null;
                item.navigation=nav;
                var relay=Relay(item.gameObject);relay.control=item;relay.modal=driver;
            }
            foreach(var button in p.OpenButtons)
                if(p.OpenButtons.Length==1)UnityEventTools.AddPersistentListener(button.onClick,driver.Open);
                else UnityEventTools.AddObjectPersistentListener<GameObject>(button.onClick,driver.OpenFrom,button.gameObject);
            foreach(var button in p.CloseButtons)UnityEventTools.AddPersistentListener(button.onClick,driver.Close);
        }
        public override void BakePages(AssetImportContext ctx,PageGroupPlan p)
        {
            if(p.Contents!=null)foreach(var content in p.Contents)if(content!=null)Bake(ctx,content);
            var driver=p.Root.AddComponent<AuiLitPages>();
            if(p.Contents!=null)
            {
                driver.contents=p.Contents.Select(x=>x==null?null:x.Root.GetComponent<AuiLitPresentation>()).ToArray();
                driver.contentEnterTime=p.Contents.Select(x=>x==null?0:x.EnterTime).ToArray();
                driver.contentExitTime=p.Contents.Select(x=>x==null?0:x.ExitTime).ToArray();
            }
            driver.pages=p.Pages;driver.tabs=p.Tabs;driver.strip=p.Strip;driver.selector=p.Selector;
            driver.ancestorPages=p.AncestorPages;
            driver.historyCapacity=p.HistoryCapacity;driver.backButtons=p.BackButtons;driver.forwardButtons=p.ForwardButtons;
            if(p.AncestorPages!=null&&p.AncestorPages.Length>0)
            {
                var parent=p.AncestorPages[0];
                driver.parentPages=parent.GetComponentInParent<AuiLitPages>(true);
                if(driver.parentPages==null)throw new InvalidOperationException("Nested page group has no enclosing driver.");
                driver.parentPageIndex=Array.IndexOf(driver.parentPages.pages,parent);
                if(driver.parentPageIndex<0)throw new InvalidOperationException("Nested page group is outside the enclosing driver's page table.");
            }
            driver.defaultIndex=p.DefaultIndex;driver.duration=p.Duration;driver.sequential=p.Sequential;
            driver.enterDuration=p.EnterDuration;driver.exitDuration=p.ExitDuration;
            driver.scaleFactor=p.ScaleFactor;driver.slideOffset=p.SlideOffset;driver.scaleOrigin=p.ScaleOrigin;
            driver.enterEffect=p.EnterEffect;driver.exitEffect=p.ExitEffect;driver.enterEase=p.EnterEase;driver.exitEase=p.ExitEase;
            driver.initialFocus=p.InitialFocus;
            for(int i=0;i<p.Pages.Length;i++)
                foreach(var item in FocusItems(p.Pages[i].transform))
                {
                    var relay=Relay(item.gameObject);relay.control=item;relay.pages=driver;relay.pageIndex=i;
                }
            if(p.Selector!=null)UnityEventTools.AddPersistentListener(p.Selector.onValueChanged,driver.SelectPage);
            for(int i=0;i<p.Tabs.Length;i++)
                UnityEventTools.AddIntPersistentListener(p.Tabs[i].onClick,driver.Request,i);
            for(int i=0;i<p.Links.Length;i++)
                UnityEventTools.AddIntPersistentListener(p.Links[i].onClick,driver.Request,p.LinkDestinations[i]);
            foreach(var button in p.BackButtons)UnityEventTools.AddPersistentListener(button.onClick,driver.Back);
            foreach(var button in p.ForwardButtons)UnityEventTools.AddPersistentListener(button.onClick,driver.Forward);
        }
        public override void Bake(AssetImportContext ctx,LifecyclePlan p)
        {
            var driver=p.Root.AddComponent<AuiLitPresentation>();
            driver.scoped=p.Scoped;
            driver.gate=p.Gate;driver.gateAlpha=p.GateAlpha;driver.targets=p.Targets;driver.alpha=p.Alpha;driver.scale=p.Scale;driver.scaleFactor=p.ScaleFactor;
            driver.enterDuration=p.EnterDuration;driver.exitDuration=p.ExitDuration;driver.enterDelay=p.EnterDelay;driver.exitDelay=p.ExitDelay;
            driver.enterScale=p.EnterScale;driver.exitScale=p.ExitScale;driver.enterEase=p.EnterEase;driver.exitEase=p.ExitEase;driver.enterTime=p.EnterTime;driver.exitTime=p.ExitTime;
            foreach(var button in p.ExitButtons)UnityEventTools.AddPersistentListener(button.onClick,driver.Exit);
        }
    }
}
