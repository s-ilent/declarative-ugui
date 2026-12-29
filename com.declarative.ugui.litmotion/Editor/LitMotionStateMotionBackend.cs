// SPDX-License-Identifier: MPL-2.0
using System;
using UnityEditor.AssetImporters;
using UnityEngine;
using DeclarativeUGUI.Editor;


namespace DeclarativeUGUI.LitMotionBackend.Editor
{
    public sealed class LitMotionStateMotionBackend:ViewTweenMotionBackend
    {
        public override PresentationBackend Kind=>PresentationBackend.LitMotion;
        public override void Bake(AssetImportContext ctx,TweenMotionPlan p)
        {
            var driver=p.Root.AddComponent<AuiLitStateMotion>();
            driver.buttons=p.Buttons;driver.signals=p.Signals;driver.stateSprites=p.StateSprites;driver.duration=p.Duration;driver.firstTarget=p.FirstTarget;
            driver.alphaTargets=p.AlphaTargets;driver.scaleTargets=p.ScaleTargets;driver.tintTargets=p.TintTargets;driver.textTargets=p.TextTargets;driver.spriteTargets=p.SpriteTargets;
            driver.tooltipRow=p.TooltipRow;driver.tooltipSide=p.TooltipSide;driver.tooltipDelay=p.TooltipDelay;driver.tooltipGap=p.TooltipGap;driver.tooltipViewport=p.TooltipViewport;
            driver.alpha=p.Alpha;driver.scale=p.Scale;driver.tint=p.Tint;driver.text=p.Text;driver.sprites=p.Sprites;
            driver.frameImages=p.FrameImages;driver.frameOwner=p.FrameOwner;driver.frameOffset=p.FrameOffset;driver.frameCount=p.FrameCount;driver.frameState=p.FrameState;driver.frameRate=p.FrameRate;driver.frameBase=p.FrameBase;driver.frames=p.Frames;
        }
    }
}
