// SPDX-License-Identifier: MPL-2.0
using System;
using UnityEditor.AssetImporters;
using UnityEngine;
using DeclarativeUGUI.Editor;
using UdonSharpEditor;
using System.IO;
using UnityEngine.UI;

namespace Armagan.AUI.Editor
{
    public sealed class VRCTweenStateMotionBackend:ViewTweenMotionBackend
    {
        public override PresentationBackend Kind=>PresentationBackend.VRCTween;
        public override void Bake(AssetImportContext ctx,TweenMotionPlan p)
        {
            string source="Packages/com.declarative.ugui.vrchat/Runtime/AuiVrcStateMotion.cs";
            ctx.DependsOnArtifact(Path.ChangeExtension(source,".asset"));
            var program=AuiProgramAssets.Find(source);
            if(program==null||!AuiProgramAssets.HasProgram(program))throw new InvalidOperationException("VRCTween state program is not compiled. Select the .aui Inspector and click Prepare VRCTween runtime program.");
            var driver=(AuiVrcStateMotion)UdonSharpUndo.AddComponent(p.Root,typeof(AuiVrcStateMotion));
            driver.buttons=p.Buttons;driver.signals=p.Signals;driver.stateSprites=p.StateSprites;driver.duration=p.Duration;driver.firstTarget=p.FirstTarget;
            driver.alphaTargets=p.AlphaTargets;driver.scaleTargets=p.ScaleTargets;driver.tintTargets=p.TintTargets;driver.textTargets=p.TextTargets;driver.spriteTargets=p.SpriteTargets;
            driver.tooltipRow=p.TooltipRow;driver.tooltipSide=p.TooltipSide;driver.tooltipDelay=p.TooltipDelay;driver.tooltipGap=p.TooltipGap;driver.tooltipViewport=p.TooltipViewport;
            driver.alpha=p.Alpha;driver.scale=p.Scale;driver.tint=p.Tint;driver.text=p.Text;driver.sprites=p.Sprites;
            driver.frameImages=p.FrameImages;driver.frameOwner=p.FrameOwner;driver.frameOffset=p.FrameOffset;driver.frameCount=p.FrameCount;driver.frameState=p.FrameState;driver.frameRate=p.FrameRate;driver.frameBase=p.FrameBase;driver.frames=p.Frames;
            AuiProgramAssets.ApplySyncMode(driver);
            UdonSharpEditorUtility.CopyProxyToUdon(driver);
            var ub=UdonSharpEditorUtility.GetBackingUdonBehaviour(driver);
            if(ub==null||!ub.publicVariables.TryGetVariableValue("buttons",out object value)||!(value is Button[] controls)||controls.Length!=p.Buttons.Length||
                !ub.publicVariables.TryGetVariableValue("frames",out object frames)||!(frames is Sprite[] frameArray)||frameArray.Length!=p.Frames.Length||
                !ub.publicVariables.TryGetVariableValue("tooltipRow",out object tips)||!(tips is int[] tooltipRows)||tooltipRows.Length!=p.TooltipRow.Length)
                throw new InvalidOperationException("VRCTween state program did not receive the imported motion plan. Recompile the package Udon program.");
        }
    }
}
