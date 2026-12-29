// SPDX-License-Identifier: MPL-2.0
using System;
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
        public override bool NeedsPreparation => true;
        public override void Prepare(string path)
        {
            AuiProgramAssets.Ensure(ScriptPath);
            string stateScript="Packages/com.declarative.ugui.vrchat/Runtime/AuiVrcStateMotion.cs";
            AuiProgramAssets.Ensure(stateScript);
            UdonSharp.Compiler.UdonSharpCompilerV1.CompileSync(new UdonSharp.Compiler.UdonSharpCompileOptions());
            AuiProgramAssets.ForgetPrograms();
            if(!AuiProgramAssets.HasProgram(AuiProgramAssets.Find(ScriptPath))||!AuiProgramAssets.HasProgram(AuiProgramAssets.Find(stateScript)))throw new InvalidOperationException("UdonSharp compilation did not produce the VRCTween program. Check the Unity Console.");
            PrefabAuthoring.Reimport(path);
        }
        public override void Bake(AssetImportContext ctx,LifecyclePlan p)
        {
            string source=ScriptPath;
            ctx.DependsOnArtifact(Path.ChangeExtension(source,".asset"));
            var program=AuiProgramAssets.Find(source);
            if(program==null||!AuiProgramAssets.HasProgram(program))throw new InvalidOperationException("VRCTween Udon program is not compiled. Select the .aui Inspector and click Prepare VRCTween runtime program.");
            var driver=(AuiVrcPresentation)UdonSharpUndo.AddComponent(p.Root,typeof(AuiVrcPresentation));
            driver.gate=p.Gate;driver.gateAlpha=p.GateAlpha;driver.targets=p.Targets;driver.alpha=p.Alpha;driver.scale=p.Scale;
            driver.enterDuration=p.EnterDuration;driver.exitDuration=p.ExitDuration;driver.enterDelay=p.EnterDelay;driver.exitDelay=p.ExitDelay;
            driver.enterScale=p.EnterScale;driver.exitScale=p.ExitScale;driver.enterEase=p.EnterEase;driver.exitEase=p.ExitEase;driver.enterTime=p.EnterTime;driver.exitTime=p.ExitTime;
            AuiProgramAssets.ApplySyncMode(driver);
            UdonSharpEditorUtility.CopyProxyToUdon(driver);
            var ub=UdonSharpEditorUtility.GetBackingUdonBehaviour(driver);
            if(ub==null||!ub.publicVariables.TryGetVariableValue("targets",out object value)||!(value is CanvasGroup[] groups)||groups.Length!=p.Targets.Length)
                throw new InvalidOperationException("VRCTween program did not receive presentation targets; recompile the package Udon program.");
            foreach(var button in p.ExitButtons)UnityEventTools.AddStringPersistentListener(button.onClick,ub.SendCustomEvent,nameof(AuiVrcPresentation.Exit));
        }
    }
}
