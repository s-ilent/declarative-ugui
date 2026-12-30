// SPDX-License-Identifier: MPL-2.0
using System;
using System.Linq;
using UnityEditor;
using UnityEditor.AssetImporters;
using UnityEditor.Events;
using UnityEngine;
using DeclarativeUGUI.Editor;
using UdonSharpEditor;
using System.IO;

namespace Armagan.AUI.Editor
{
    public sealed class VRCTweenLifecycleBackend : ViewLifecycleBackend
    {
        public override PresentationBackend Kind => PresentationBackend.VRCTween;
        static string ScriptPath => "Packages/com.declarative.ugui.vrchat/Runtime/AuiVrcPresentation.cs";
        static string PagesScriptPath => "Packages/com.declarative.ugui.vrchat/Runtime/AuiVrcPages.cs";
        static string ModalScriptPath => "Packages/com.declarative.ugui.vrchat/Runtime/AuiVrcModal.cs";
        static string DisclosureScriptPath => "Packages/com.declarative.ugui.vrchat/Runtime/AuiVrcDisclosure.cs";
        static string NoticeScriptPath => "Packages/com.declarative.ugui.vrchat/Runtime/AuiVrcNotice.cs";
        public override bool NeedsPreparation => true;
        public override void Prepare(string path)
        {
            AuiProgramAssets.Ensure(ScriptPath);
            string stateScript="Packages/com.declarative.ugui.vrchat/Runtime/AuiVrcStateMotion.cs";
            AuiProgramAssets.Ensure(stateScript);
            AuiProgramAssets.Ensure(PagesScriptPath);
            AuiProgramAssets.Ensure(ModalScriptPath);
            AuiProgramAssets.Ensure(DisclosureScriptPath);
            AuiProgramAssets.Ensure(NoticeScriptPath);
            UdonSharp.Compiler.UdonSharpCompilerV1.CompileSync(new UdonSharp.Compiler.UdonSharpCompileOptions());
            AuiProgramAssets.ForgetPrograms();
            if(!AuiProgramAssets.HasProgram(AuiProgramAssets.Find(ScriptPath))||!AuiProgramAssets.HasProgram(AuiProgramAssets.Find(stateScript))||!AuiProgramAssets.HasProgram(AuiProgramAssets.Find(PagesScriptPath))||!AuiProgramAssets.HasProgram(AuiProgramAssets.Find(ModalScriptPath))||!AuiProgramAssets.HasProgram(AuiProgramAssets.Find(DisclosureScriptPath))||!AuiProgramAssets.HasProgram(AuiProgramAssets.Find(NoticeScriptPath)))throw new InvalidOperationException("UdonSharp compilation did not produce the VRCTween program. Check the Unity Console.");
            PrefabAuthoring.Reimport(path);
        }
        public override void BakeNotice(AssetImportContext ctx,NoticePlan p)
        {
            string source=NoticeScriptPath;
            ctx.DependsOnArtifact(Path.ChangeExtension(source,".asset"));
            if(!AuiProgramAssets.HasProgram(AuiProgramAssets.Find(source)))
                throw new InvalidOperationException("VRCTween notice program is not compiled. Prepare VRCTween runtime programs in the .aui Inspector.");
            var driver=(AuiVrcNotice)UdonSharpUndo.AddComponent(p.Owner,typeof(AuiVrcNotice));
            driver.surface=p.Surface;driver.timeout=p.Timeout;driver.duration=p.Duration;
            driver.authoredAlpha=p.Surface.alpha;driver.authoredInteractable=p.Surface.interactable;driver.authoredRaycasts=p.Surface.blocksRaycasts;
            AuiProgramAssets.ApplySyncMode(driver);
            UdonSharpEditorUtility.CopyProxyToUdon(driver);
            var ub=UdonSharpEditorUtility.GetBackingUdonBehaviour(driver);
            if(ub==null||!ub.publicVariables.TryGetVariableValue("surface",out object surface)||!Equals(surface,p.Surface)||
                !ub.publicVariables.TryGetVariableValue("timeout",out object timeout)||!Equals(timeout,p.Timeout)||
                !ub.publicVariables.TryGetVariableValue("duration",out object duration)||!Equals(duration,p.Duration))
                throw new InvalidOperationException("VRCTween notice program did not receive its configuration; recompile the package Udon program.");
            foreach(var button in p.ShowButtons)UnityEventTools.AddStringPersistentListener(button.onClick,ub.SendCustomEvent,nameof(AuiVrcNotice.Show));
            foreach(var button in p.HideButtons)UnityEventTools.AddStringPersistentListener(button.onClick,ub.SendCustomEvent,nameof(AuiVrcNotice.Hide));
        }
        public override void BakeDisclosure(AssetImportContext ctx,DisclosurePlan p)
        {
            string source=DisclosureScriptPath;
            ctx.DependsOnArtifact(Path.ChangeExtension(source,".asset"));
            var program=AuiProgramAssets.Find(source);
            if(program==null||!AuiProgramAssets.HasProgram(program))
                throw new InvalidOperationException("VRCTween disclosure program is not compiled. Prepare VRCTween runtime programs in the .aui Inspector.");
            var driver=(AuiVrcDisclosure)UdonSharpUndo.AddComponent(p.Header.gameObject,typeof(AuiVrcDisclosure));
            driver.header=p.Header;driver.body=p.Body;driver.item=p.Item;driver.gate=p.Gate;
            driver.measureRoot=(RectTransform)p.Body.parent;driver.duration=p.Duration;
            driver.naturalMin=p.Item.minHeight;driver.naturalPreferred=p.Item.preferredHeight;driver.naturalFlexible=p.Item.flexibleHeight;
            driver.naturalInteractable=p.Gate.interactable;driver.naturalRaycasts=p.Gate.blocksRaycasts;
            AuiProgramAssets.ApplySyncMode(driver);
            UdonSharpEditorUtility.CopyProxyToUdon(driver);
            var ub=UdonSharpEditorUtility.GetBackingUdonBehaviour(driver);
            if(ub==null||!ub.publicVariables.TryGetVariableValue("header",out object header)||!Equals(header,p.Header)||
                !ub.publicVariables.TryGetVariableValue("body",out object body)||!Equals(body,p.Body)||
                !ub.publicVariables.TryGetVariableValue("item",out object item)||!Equals(item,p.Item)||
                !ub.publicVariables.TryGetVariableValue("gate",out object gate)||!Equals(gate,p.Gate))
                throw new InvalidOperationException("VRCTween disclosure program did not receive its targets; recompile the package Udon program.");
            UnityEventTools.AddStringPersistentListener(p.Header.onValueChanged,ub.SendCustomEvent,nameof(AuiVrcDisclosure.Changed));
        }
        public override void BakeModal(AssetImportContext ctx,ModalPlan p)
        {
            string source=ModalScriptPath;
            ctx.DependsOnArtifact(Path.ChangeExtension(source,".asset"));
            var program=AuiProgramAssets.Find(source);
            if(program==null||!AuiProgramAssets.HasProgram(program))
                throw new InvalidOperationException("VRCTween modal program is not compiled. Select the .aui Inspector and click Prepare VRCTween runtime program.");
            if(p.Contents!=null)Bake(ctx,p.Contents);
            var driver=(AuiVrcModal)UdonSharpUndo.AddComponent(p.Root,typeof(AuiVrcModal));
            if(p.Contents!=null)
            {
                driver.contents=p.Contents.Root.GetComponent<AuiVrcPresentation>();
                driver.contentEnterTime=p.Contents.EnterTime;driver.contentExitTime=p.Contents.ExitTime;
            }
            driver.dialog=p.Dialog;driver.backdrop=p.Backdrop;driver.underlying=p.Underlying;
            driver.underlyingInteractable=p.UnderlyingInteractable;driver.underlyingRaycasts=p.UnderlyingRaycasts;
            driver.startOpen=p.StartOpen;driver.duration=p.Duration;driver.dismissable=p.Dismissable;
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
            // VRChat cascades are pointer/submit driven; do not bind movement to menu navigation.
            if(p.Cascade)
                foreach(var item in p.Dialog.GetComponentsInChildren<UnityEngine.UI.Selectable>(true))
                {var nav=item.navigation;nav.mode=UnityEngine.UI.Navigation.Mode.None;item.navigation=nav;}
            AuiProgramAssets.ApplySyncMode(driver);
            UdonSharpEditorUtility.CopyProxyToUdon(driver);
            var ub=UdonSharpEditorUtility.GetBackingUdonBehaviour(driver);
            if(ub==null||!ub.publicVariables.TryGetVariableValue("underlying",out object value)||!(value is CanvasGroup[] groups)||groups.Length!=p.Underlying.Length
                ||!ub.publicVariables.TryGetVariableValue("dialog",out object dialog)||!Equals(dialog,p.Dialog))
                throw new InvalidOperationException("VRCTween program did not receive modal targets; recompile the package Udon program.");
            if(!ub.publicVariables.TryGetVariableValue("dismissable",out object dismissable)||!Equals(dismissable,p.Dismissable))
                throw new InvalidOperationException("VRCTween program did not receive the dismissal policy; recompile the package Udon program.");
            if(!ub.publicVariables.TryGetVariableValue("enterDuration",out object enterDuration)||!Equals(enterDuration,p.EnterDuration)||
               !ub.publicVariables.TryGetVariableValue("exitEffect",out object exitEffect)||!Equals(exitEffect,p.ExitEffect))
                throw new InvalidOperationException("VRCTween program did not receive overlay transition settings; recompile the package Udon program.");
            if(p.Contents!=null&&(!ub.publicVariables.TryGetVariableValue("contents",out object contentRef)||
               !Equals(contentRef,UdonSharpEditorUtility.GetBackingUdonBehaviour(driver.contents))||
               !ub.publicVariables.TryGetVariableValue("contentEnterTime",out object contentEnter)||!Equals(contentEnter,p.Contents.EnterTime)||
               !ub.publicVariables.TryGetVariableValue("contentExitTime",out object contentExit)||!Equals(contentExit,p.Contents.ExitTime)))
                throw new InvalidOperationException("VRCTween program did not receive modal contents schedule; recompile the package Udon program.");
            if(!ub.publicVariables.TryGetVariableValue("fitViewport",out object fit)||!Equals(fit,p.FitViewport)||
               !ub.publicVariables.TryGetVariableValue("preferredSize",out object preferred)||!Equals(preferred,p.PreferredSize)||
               !ub.publicVariables.TryGetVariableValue("margin",out object margin)||!Equals(margin,p.Margin)||
               !ub.publicVariables.TryGetVariableValue("popupAlignment",out object alignment)||!Equals(alignment,p.Alignment)||
               !ub.publicVariables.TryGetVariableValue("popupFlip",out object flip)||!Equals(flip,p.Flip))
                throw new InvalidOperationException("VRCTween program did not receive responsive overlay settings; recompile the package Udon program.");
            if(p.PopupAnchor!=null&&(!ub.publicVariables.TryGetVariableValue("popupAnchor",out object anchor)||!Equals(anchor,p.PopupAnchor)))
                throw new InvalidOperationException("VRCTween program did not receive the popup anchor; recompile the package Udon program.");
            if(p.Cascade&&(!ub.publicVariables.TryGetVariableValue("cascade",out object cascade)||!Equals(cascade,true)
                ||!ub.publicVariables.TryGetVariableValue("parentDialog",out object parent)||!Equals(parent,p.ParentDialog)
                ||!ub.publicVariables.TryGetVariableValue("peerDialogs",out object peers)||!(peers is CanvasGroup[] peerGroups)||peerGroups.Length!=p.PeerDialogs.Length))
                throw new InvalidOperationException("VRCTween program did not receive cascade targets; recompile the package Udon program.");
            if(p.TextTargets!=null)
            {
                if(!ub.publicVariables.TryGetVariableValue("textTargets",out object targetTexts)||!(targetTexts is TMPro.TMP_Text[] targetArray)||targetArray.Length!=p.TextTargets.Length||
                   !ub.publicVariables.TryGetVariableValue("textSources",out object sourceTexts)||!(sourceTexts is TMPro.TMP_Text[] sourceArray)||sourceArray.Length!=p.TextSources.Length||
                   !ub.publicVariables.TryGetVariableValue("contextOpeners",out object openerButtons)||!(openerButtons is UnityEngine.UI.Button[] openerArray)||openerArray.Length!=p.OpenButtons.Length)
                    throw new InvalidOperationException("VRCTween program did not receive contextual text references; recompile the package Udon program.");
            }
            if(p.PopupAnchors!=null&&p.PopupAnchors.Length>1)
            {
                if(!ub.publicVariables.TryGetVariableValue("popupAnchors",out object anchors)||!(anchors is RectTransform[] rects)||rects.Length!=p.PopupAnchors.Length)
                    throw new InvalidOperationException("VRCTween program did not receive shared popup anchors; recompile the package Udon program.");
                for(int i=0;i<p.OpenButtons.Length;i++)
                    UnityEventTools.AddStringPersistentListener(p.OpenButtons[i].onClick,ub.SendCustomEvent,"Open"+i);
            }
            else if(p.TextTargets!=null)
            {
                for(int i=0;i<p.OpenButtons.Length;i++)
                    UnityEventTools.AddStringPersistentListener(p.OpenButtons[i].onClick,ub.SendCustomEvent,"Open"+i);
            }
            else foreach(var button in p.OpenButtons)UnityEventTools.AddStringPersistentListener(button.onClick,ub.SendCustomEvent,nameof(AuiVrcModal.Open));
            foreach(var button in p.CloseButtons)UnityEventTools.AddStringPersistentListener(button.onClick,ub.SendCustomEvent,nameof(AuiVrcModal.Close));
        }
        public override void BakePages(AssetImportContext ctx,PageGroupPlan p)
        {
            string source=PagesScriptPath;
            ctx.DependsOnArtifact(Path.ChangeExtension(source,".asset"));
            var program=AuiProgramAssets.Find(source);
            if(program==null||!AuiProgramAssets.HasProgram(program))
                throw new InvalidOperationException("VRCTween page program is not compiled. Select the .aui Inspector and click Prepare VRCTween runtime program.");
            if(p.Contents!=null)foreach(var content in p.Contents)if(content!=null)Bake(ctx,content);
            var driver=(AuiVrcPages)UdonSharpUndo.AddComponent(p.Root,typeof(AuiVrcPages));
            if(p.Contents!=null)
            {
                driver.contents=p.Contents.Select(x=>x==null?null:x.Root.GetComponent<AuiVrcPresentation>()).ToArray();
                driver.contentEnterTime=p.Contents.Select(x=>x==null?0:x.EnterTime).ToArray();
                driver.contentExitTime=p.Contents.Select(x=>x==null?0:x.ExitTime).ToArray();
            }
            driver.pages=p.Pages;driver.tabs=p.Tabs;driver.strip=p.Strip;driver.selector=p.Selector;
            driver.ancestorPages=p.AncestorPages;
            driver.historyCapacity=p.HistoryCapacity;driver.backButtons=p.BackButtons;driver.forwardButtons=p.ForwardButtons;
            driver.defaultIndex=p.DefaultIndex;driver.duration=p.Duration;driver.sequential=p.Sequential;
            driver.enterDuration=p.EnterDuration;driver.exitDuration=p.ExitDuration;
            driver.scaleFactor=p.ScaleFactor;driver.slideOffset=p.SlideOffset;driver.scaleOrigin=p.ScaleOrigin;
            driver.enterEffect=p.EnterEffect;driver.exitEffect=p.ExitEffect;driver.enterEase=p.EnterEase;driver.exitEase=p.ExitEase;
            AuiProgramAssets.ApplySyncMode(driver);
            UdonSharpEditorUtility.CopyProxyToUdon(driver);
            var ub=UdonSharpEditorUtility.GetBackingUdonBehaviour(driver);
            if(ub==null||!ub.publicVariables.TryGetVariableValue("pages",out object value)||!(value is CanvasGroup[] groups)||groups.Length!=p.Pages.Length)
                throw new InvalidOperationException("VRCTween program did not receive page targets; recompile the package Udon program.");
            if(p.HistoryCapacity>0&&(!ub.publicVariables.TryGetVariableValue("historyCapacity",out object capacity)||!Equals(capacity,p.HistoryCapacity)||
                !ub.publicVariables.TryGetVariableValue("backButtons",out object back)||!(back is UnityEngine.UI.Button[] backs)||!backs.SequenceEqual(p.BackButtons)||
                !ub.publicVariables.TryGetVariableValue("forwardButtons",out object forward)||!(forward is UnityEngine.UI.Button[] forwards)||!forwards.SequenceEqual(p.ForwardButtons)))
                throw new InvalidOperationException("VRCTween program did not receive page history; recompile the package Udon program.");
            if(p.AncestorPages!=null&&p.AncestorPages.Length>0&&
                (!ub.publicVariables.TryGetVariableValue("ancestorPages",out object ancestors)||!(ancestors is CanvasGroup[] ancestorGroups)||!ancestorGroups.SequenceEqual(p.AncestorPages)))
                throw new InvalidOperationException("VRCTween program did not receive ancestor page gates; recompile the package Udon program.");
            if(p.Contents!=null&&(!ub.publicVariables.TryGetVariableValue("contents",out object contentRefs)||!(contentRefs is VRC.Udon.UdonBehaviour[] contentArray)||
               !contentArray.SequenceEqual(driver.contents.Select(x=>x==null?null:UdonSharpEditorUtility.GetBackingUdonBehaviour(x)))||
               !ub.publicVariables.TryGetVariableValue("contentEnterTime",out object contentEnter)||!(contentEnter is float[] enterTimes)||!enterTimes.SequenceEqual(driver.contentEnterTime)||
               !ub.publicVariables.TryGetVariableValue("contentExitTime",out object contentExit)||!(contentExit is float[] exitTimes)||!exitTimes.SequenceEqual(driver.contentExitTime)))
                throw new InvalidOperationException("VRCTween program did not receive page contents schedules; recompile the package Udon program.");
            if(!ub.publicVariables.TryGetVariableValue("enterDuration",out object enterDuration)||!(enterDuration is float[] enters)||!enters.SequenceEqual(p.EnterDuration)||
               !ub.publicVariables.TryGetVariableValue("exitDuration",out object exitDuration)||!(exitDuration is float[] exits)||!exits.SequenceEqual(p.ExitDuration)||
               !ub.publicVariables.TryGetVariableValue("enterEffect",out object enterEffect)||!(enterEffect is int[] enterEffects)||!enterEffects.SequenceEqual(p.EnterEffect)||
               !ub.publicVariables.TryGetVariableValue("exitEffect",out object exitEffect)||!(exitEffect is int[] exitEffects)||!exitEffects.SequenceEqual(p.ExitEffect)||
               !ub.publicVariables.TryGetVariableValue("enterEase",out object enterEase)||!(enterEase is int[] enterEases)||!enterEases.SequenceEqual(p.EnterEase)||
               !ub.publicVariables.TryGetVariableValue("exitEase",out object exitEase)||!(exitEase is int[] exitEases)||!exitEases.SequenceEqual(p.ExitEase))
                throw new InvalidOperationException("VRCTween program did not receive page motion tables; recompile the package Udon program.");
            if(p.Selector!=null)
            {
                if(!ub.publicVariables.TryGetVariableValue("selector",out object select)||!Equals(select,p.Selector))
                    throw new InvalidOperationException("VRCTween program did not receive page selector; recompile the package Udon program.");
                UnityEventTools.AddStringPersistentListener(p.Selector.onValueChanged,ub.SendCustomEvent,nameof(AuiVrcPages.SelectPage));
            }
            // Udon UnityEvents use parameterless custom events. Page count is bounded by the compiler.
            for(int i=0;i<p.Tabs.Length;i++)
                UnityEventTools.AddStringPersistentListener(p.Tabs[i].onClick,ub.SendCustomEvent,"Page"+i);
            for(int i=0;i<p.Links.Length;i++)
                UnityEventTools.AddStringPersistentListener(p.Links[i].onClick,ub.SendCustomEvent,"Page"+p.LinkDestinations[i]);
            foreach(var button in p.BackButtons)UnityEventTools.AddStringPersistentListener(button.onClick,ub.SendCustomEvent,nameof(AuiVrcPages.Back));
            foreach(var button in p.ForwardButtons)UnityEventTools.AddStringPersistentListener(button.onClick,ub.SendCustomEvent,nameof(AuiVrcPages.Forward));
        }
        public override void Bake(AssetImportContext ctx,LifecyclePlan p)
        {
            string source=ScriptPath;
            ctx.DependsOnArtifact(Path.ChangeExtension(source,".asset"));
            var program=AuiProgramAssets.Find(source);
            if(program==null||!AuiProgramAssets.HasProgram(program))throw new InvalidOperationException("VRCTween Udon program is not compiled. Select the .aui Inspector and click Prepare VRCTween runtime program.");
            var driver=(AuiVrcPresentation)UdonSharpUndo.AddComponent(p.Root,typeof(AuiVrcPresentation));
            driver.scoped=p.Scoped;
            driver.gate=p.Gate;driver.gateAlpha=p.GateAlpha;driver.targets=p.Targets;driver.alpha=p.Alpha;driver.scale=p.Scale;driver.scaleFactor=p.ScaleFactor;
            driver.enterDuration=p.EnterDuration;driver.exitDuration=p.ExitDuration;driver.enterDelay=p.EnterDelay;driver.exitDelay=p.ExitDelay;
            driver.enterScale=p.EnterScale;driver.exitScale=p.ExitScale;driver.enterEase=p.EnterEase;driver.exitEase=p.ExitEase;driver.enterTime=p.EnterTime;driver.exitTime=p.ExitTime;
            AuiProgramAssets.ApplySyncMode(driver);
            UdonSharpEditorUtility.CopyProxyToUdon(driver);
            var ub=UdonSharpEditorUtility.GetBackingUdonBehaviour(driver);
            if(ub==null||!ub.publicVariables.TryGetVariableValue("targets",out object value)||!(value is CanvasGroup[] groups)||groups.Length!=p.Targets.Length)
                throw new InvalidOperationException("VRCTween program did not receive presentation targets; recompile the package Udon program.");
            if(p.Scoped&&(!ub.publicVariables.TryGetVariableValue("scoped",out object scoped)||!Equals(scoped,true)))
                throw new InvalidOperationException("VRCTween program did not receive scoped lifecycle mode; recompile the package Udon program.");
            foreach(var button in p.ExitButtons)UnityEventTools.AddStringPersistentListener(button.onClick,ub.SendCustomEvent,nameof(AuiVrcPresentation.Exit));
        }
    }
}
