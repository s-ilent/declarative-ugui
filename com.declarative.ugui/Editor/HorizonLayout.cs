// SPDX-License-Identifier: Apache-2.0
// Adapted from Ibirtem, Horizon GUI, Editor/HorizonGUIFactory.cs
// Stretch, SetLayoutSize, CreateRow/Column/Grid, CreateScrollableColumn.
// Scrollbar construction adapted from HorizonGUIFactory.CreateScrollableColumn; uses shared AUI sprites,
// stable caller-owned parts, Undo-aware components and a non-overlapping scrollbar gutter.
// CreateSlider (factory) and BuildToggle (compiler) are adapted for stable parts and AUI styles.
// Modified: operate on existing objects/components, caller supplies Undo and resolved AUI values.
using UnityEngine;
using UnityEngine.UI;
using Armagan.AUI.Core;

namespace DeclarativeUGUI.Editor
{
    public static class HorizonLayout
    {
        public static void Stretch(RectTransform rect, float padding = 0)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = new Vector2(padding, padding);
            rect.offsetMax = new Vector2(-padding, -padding);
        }
        // Adapted from HorizonCompiler.ApplyLayoutStyles' ignore-layout branch. The existing AUI
        // anchor:fill refers to the content box, so use its parent padding instead of the outer rect.
        public static void FillOverlay(RectTransform rect, LayoutElement layout, AuiResolvedStyle parent)
        {
            layout.ignoreLayout = true;
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            var padding = parent.Padding;
            rect.offsetMin = new Vector2(padding.Left, padding.Bottom);
            rect.offsetMax = new Vector2(-padding.Right, -padding.Top);
        }
        public static void SetLayoutSize(LayoutElement le, float minW, float minH, float prefW, float prefH, float flexW, float flexH)
        {
            le.ignoreLayout = false;
            le.minWidth = minW; le.minHeight = minH;
            le.preferredWidth = prefW; le.preferredHeight = prefH;
            le.flexibleWidth = flexW; le.flexibleHeight = flexH;
        }
        public static RectOffset Padding(AuiResolvedStyle s)
        {
            var p = s.Padding;
            return new RectOffset(Mathf.RoundToInt(p.Left), Mathf.RoundToInt(p.Right), Mathf.RoundToInt(p.Top), Mathf.RoundToInt(p.Bottom));
        }
        static int Alignment(string v) => v == "center" ? 1 : v == "end" ? 2 : 0;
        public static TextAnchor Anchor(AuiResolvedStyle s)
        {
            int main = Alignment(s.Justify), cross = Alignment(s.Align);
            return (TextAnchor)(s.IsRow ? cross * 3 + main : main * 3 + cross);
        }
        public static void Flow(HorizontalOrVerticalLayoutGroup group, AuiResolvedStyle s)
        {
            group.spacing = s.Gap;
            group.padding = Padding(s);
            group.childAlignment = Anchor(s);
            group.childControlWidth = true;
            group.childControlHeight = true;
            group.childForceExpandWidth = false;
            group.childForceExpandHeight = false;
            group.childScaleWidth = false;
            group.childScaleHeight = false;
            var serialized = new UnityEditor.SerializedObject(group);
            var reverse = serialized.FindProperty("m_ReverseArrangement");
            if (reverse != null && reverse.boolValue) { reverse.boolValue = false; serialized.ApplyModifiedProperties(); }
        }
        public static void Grid(GridLayoutGroup grid, AuiResolvedStyle s, Vector2 cell)
        {
            grid.cellSize = cell;
            grid.spacing = Vector2.one * s.Gap;
            grid.padding = Padding(s);
            grid.startCorner = GridLayoutGroup.Corner.UpperLeft;
            grid.startAxis = GridLayoutGroup.Axis.Horizontal;
            grid.childAlignment = TextAnchor.UpperLeft;
            grid.constraint = GridLayoutGroup.Constraint.Flexible;
        }
        // The upstream factory builds these three objects for a new hierarchy. Here the caller
        // supplies them so scene regeneration keeps object/component identity and UnityEvents.
        public static void ScrollbarChrome(ScrollRect scroll, RectTransform track, Image trackImg,
            RectTransform slidingArea, RectTransform handle, Image handleImg, Scrollbar bar, bool visible, bool visual=true)
        {
            track.anchorMin = new Vector2(1, 0);
            track.anchorMax = new Vector2(1, 1);
            track.pivot = new Vector2(1, 1);
            track.offsetMin = new Vector2(-20, 4);
            track.offsetMax = new Vector2(-4, -4);
            Stretch(slidingArea, 2);
            // Scrollbar drives both handle anchors, not its size or position offsets.
            // Clear the default 100x100 RectTransform dimensions before assigning the handle.
            handle.pivot = new Vector2(.5f, .5f);
            handle.sizeDelta = Vector2.zero;
            handle.anchoredPosition = Vector2.zero;
            if(visual)
            {
                trackImg.sprite = AuiChrome.Rounded(8, false);
                trackImg.type = Image.Type.Sliced;
                trackImg.color = new Color(1, 1, 1, .10f);
                trackImg.raycastTarget = true;
                handleImg.sprite = AuiChrome.Rounded(8, false);
                handleImg.type = Image.Type.Sliced;
                handleImg.color = new Color(1, 1, 1, .55f);
                handleImg.raycastTarget = true;
            }
            bar.direction = Scrollbar.Direction.BottomToTop;
            bar.handleRect = handle;
            bar.targetGraphic = handleImg;
            scroll.verticalScrollbar = visible ? bar : null;
            scroll.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.AutoHideAndExpandViewport;
            scroll.verticalScrollbarSpacing = 4;
            track.gameObject.SetActive(visible);
        }
        // Native Slider from HorizonGUIFactory.CreateSlider, with AUI's filled track and shared
        // Circle thumb. The whole input is still a normal Unity Slider, not a runtime adapter.
        public static void SliderChrome(Slider slider, RectTransform track, Image trackImg,
            RectTransform fillArea, RectTransform fill, Image fillImg,
            RectTransform handleArea, RectTransform handle, Image handleImg, AuiResolvedStyle style, bool layout, bool visual, bool control)
        {
            const float thumb=20f, thickness=6f;
            if(layout)
            {
                track.anchorMin=new Vector2(0,.5f); track.anchorMax=new Vector2(1,.5f); track.pivot=new Vector2(.5f,.5f);
                track.offsetMin=new Vector2(thumb/2,-thickness/2); track.offsetMax=new Vector2(-thumb/2,thickness/2);
                fillArea.anchorMin=track.anchorMin; fillArea.anchorMax=track.anchorMax; fillArea.pivot=track.pivot;
                fillArea.offsetMin=track.offsetMin; fillArea.offsetMax=track.offsetMax;
                if(slider.fillRect!=fill)Stretch(fill);
                // Slider drives both handle anchors: it stretches the perpendicular axis.
                // As in the upstream factory, give the handle zero extra height; constrain
                // the slide area itself to the intended thumb diameter, centered on the track.
                handleArea.anchorMin=new Vector2(0,.5f); handleArea.anchorMax=new Vector2(1,.5f);
                handleArea.pivot=new Vector2(.5f,.5f);
                handleArea.offsetMin=new Vector2(thumb/2,-thumb/2); handleArea.offsetMax=new Vector2(-thumb/2,thumb/2);
                handle.pivot=new Vector2(.5f,.5f); handle.sizeDelta=new Vector2(thumb,0); handle.anchoredPosition=Vector2.zero;
                if(slider.handleRect!=handle){handle.anchorMin=Vector2.zero; handle.anchorMax=new Vector2(0,1);}
            }
            if(visual)
            {
                // Procedural materials require full-quad UV0, not a sliced sprite.
                if(!AuiSdfStyle.Uses(style))
                {
                    if(trackImg.sprite==null)trackImg.sprite=AuiChrome.Rounded(4,false);
                    trackImg.type=Image.Type.Sliced;
                    if(style.Background.IsNone)trackImg.color=new Color(1,1,1,.2f);
                }
                trackImg.raycastTarget=true;
                fillImg.material=null; handleImg.material=null;
                fillImg.sprite=AuiChrome.Rounded(4,false); fillImg.type=Image.Type.Sliced;
                Color tint=style.Color("color",out var c)?new Color(c.R,c.G,c.B,c.A):Color.white;
                fillImg.color=tint; fillImg.raycastTarget=false;
                handleImg.sprite=AuiChrome.LoadSprite("Circle"); handleImg.type=Image.Type.Simple;
                handleImg.color=tint; handleImg.preserveAspect=true; handleImg.raycastTarget=true;
            }
            if(control || slider.fillRect==null || slider.handleRect==null)
            {
                slider.direction=Slider.Direction.LeftToRight; slider.fillRect=fill; slider.handleRect=handle;
                slider.targetGraphic=handleImg;
            }
            else if(layout) slider.SetValueWithoutNotify(slider.value);
        }
        // HorizonCompiler.BuildToggle's ordinary row/checkbox/mark hierarchy, using the shared
        // AUI 9-slice art instead of Horizon's missing checkmark.png resource.
        public static void ToggleChrome(Toggle toggle, HorizontalLayoutGroup row, LayoutElement boxSize,
            Image box, RectTransform mark, Image checkedImage, AuiResolvedStyle style, bool layout, bool visual, bool control)
        {
            if(layout)
            {
                row.spacing=style.Has("gap")?style.Gap:8f; row.padding=Padding(style); row.childAlignment=TextAnchor.MiddleLeft;
                row.childControlWidth=true; row.childControlHeight=true; row.childForceExpandWidth=false; row.childForceExpandHeight=false;
                row.childScaleWidth=false; row.childScaleHeight=false;
                SetLayoutSize(boxSize,24,24,24,24,0,0);
                mark.anchorMin=new Vector2(.2f,.2f); mark.anchorMax=new Vector2(.8f,.8f); mark.offsetMin=mark.offsetMax=Vector2.zero;
            }
            if(visual)
            {
                box.material=null;checkedImage.material=null;
                box.sprite=AuiChrome.Rounded(4,false); box.type=Image.Type.Sliced; box.color=new Color(1,1,1,.2f); box.raycastTarget=true;
                checkedImage.sprite=AuiChrome.Rounded(4,false); checkedImage.type=Image.Type.Sliced;
                checkedImage.color=style.Color("color",out var c)?new Color(c.R,c.G,c.B,c.A):Color.white;
                checkedImage.raycastTarget=false;
            }
            if(control || toggle.graphic==null){toggle.targetGraphic=box; toggle.graphic=checkedImage;}
        }
        public static void Scroll(ScrollRect scroll, RectTransform viewport, RectTransform content, ContentSizeFitter fitter)
        {
            scroll.viewport = viewport;
            scroll.content = content;
            scroll.horizontal = false;
            scroll.vertical = true;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = 25f; // Horizon factory default, in authored layout units.
            fitter.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
            fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
        }
    }
}
