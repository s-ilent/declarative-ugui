// SPDX-License-Identifier: Apache-2.0
// Adapted from Ibirtem, Horizon GUI, Editor/HorizonGUIFactory.cs
// Stretch, SetLayoutSize, CreateRow/Column/Grid, CreateScrollableColumn.
// Scrollbar construction adapted from HorizonGUIFactory.CreateScrollableColumn; uses shared AUI sprites,
// stable caller-owned parts, Undo-aware components and a non-overlapping scrollbar gutter.
// CreateSlider (factory) and BuildToggle (compiler) are adapted for stable parts and AUI styles.
// Modified: operate on existing objects/components, caller supplies Undo and resolved AUI values.
using UnityEngine;
using UnityEngine.UI;
using TMPro;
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
        // AUI LayoutAbsolute's fixed/percentage edge and size precedence, expressed
        // as an affine function of the parent's content size. Unity then updates it
        // on resize using anchors alone; there is no runtime solver or component.
        public static void Overlay(RectTransform rect, LayoutElement layout, AuiResolvedStyle style, AuiResolvedStyle parent)
        {
            layout.ignoreLayout=true;
            var p=parent.Padding;
            bool fill=style.Anchor=="fill";
            Axis(style.Width,style.Left,style.Right,p.Left,p.Right,fill,
                style.Anchor=="top"||style.Anchor=="bottom"||style.Anchor=="center",style.Anchor=="right",
                out float ax0,out float ax1,out float x0,out float x1);
            Axis(style.Height,style.Top,style.Bottom,p.Top,p.Bottom,fill,
                style.Anchor=="left"||style.Anchor=="right"||style.Anchor=="center",style.Anchor=="bottom",
                out float ay0,out float ay1,out float y0,out float y1);
            rect.anchorMin=new Vector2(ax0,1-ay1);
            rect.anchorMax=new Vector2(ax1,1-ay0);
            rect.pivot=new Vector2(.5f,.5f);
            rect.offsetMin=new Vector2(x0,-y1);
            rect.offsetMax=new Vector2(x1,-y0);
            rect.localScale=Vector3.one;
            rect.localRotation=Quaternion.identity;
            var pos=rect.anchoredPosition3D;pos.z=0;rect.anchoredPosition3D=pos;
        }

        // A pair (fraction, units) denotes fraction * contentSize + units.
        static Vector2 Affine(AuiLength length)
        {
            if(!length.IsSet||length.IsAuto)return Vector2.zero;
            return length.IsPercent?new Vector2(length.Value/100f,0):new Vector2(0,length.Value);
        }

        static void Axis(AuiLength size,AuiLength start,AuiLength end,float padStart,float padEnd,
            bool fill,bool center,bool atEnd,out float a0,out float a1,out float o0,out float o1)
        {
            var whole=new Vector2(1,0);
            bool hasStart=fill||start.IsSet&&!start.IsAuto,hasEnd=fill||end.IsSet&&!end.IsAuto;
            var l=Affine(start);var r=Affine(end);
            var span=size.IsSet&&!size.IsAuto?Affine(size):whole-l-r;
            Vector2 first=hasStart?l:hasEnd||atEnd?whole-r-span:center?(whole-span)*.5f:Vector2.zero;
            Vector2 last=first+span;
            // Convert from content coordinates to parent coordinates, accounting for
            // asymmetric padding even for percentage sizes and centered anchors.
            a0=first.x;a1=last.x;
            o0=padStart+first.y-first.x*(padStart+padEnd);
            o1=padStart+last.y-last.x*(padStart+padEnd);
        }

        // Fixed-membership percentage flow: solve the same prefix sum as AUI
        // once, symbolically (fraction of content + absolute units). Unity
        // evaluates the resulting anchors whenever the parent is resized.
        public static void PercentFlow(RectTransform rect,LayoutElement layout,AuiCompileResult r,AuiNode n)
        {
            var parent=r.Styles[n.Parent.Index];
            var style=r.Styles[n.Index];
            bool row=parent.IsRow;
            var whole=new Vector2(1,0);
            Vector2 prefix=Vector2.zero,total=Vector2.zero,span=Vector2.zero;
            int count=0,index=0;
            foreach(var child in n.Parent.Children)
            {
                var cs=r.Styles[child.Index];
                if(!NativeAuthoring.SpaceBetweenItem(child,cs))continue;
                var m=cs.Margin;
                if(count>0)total.y+=parent.Gap;
                var size=Affine(row?cs.Width:cs.Height);
                if(child==n){prefix=total+new Vector2(0,row?m.Left:m.Top);span=size;index=count;}
                total+=size+new Vector2(0,row?m.Horizontal:m.Vertical);
                count++;
            }
            var free=whole-total;
            // Validation guarantees nonnegative affine surplus for non-start
            // justification. Start alignment does not depend on free space.
            if(parent.Justify=="center")prefix+=free*.5f;
            else if(parent.Justify=="end")prefix+=free;
            else if(parent.Justify=="space-between"&&count>1)prefix+=free*((float)index/(count-1));
            var margin=style.Margin;
            float before=row?margin.Top:margin.Left,after=row?margin.Bottom:margin.Right;
            var cross=row?style.Height:style.Width;
            var crossSpan=cross.IsSet&&!cross.IsAuto?Affine(cross):whole-new Vector2(0,before+after);
            float align=parent.Align=="center"?.5f:parent.Align=="end"?1:0;
            var crossStart=new Vector2(0,before)+(whole-crossSpan-new Vector2(0,before+after))*align;
            var x0=row?prefix:crossStart;var x1=x0+(row?span:crossSpan);
            var y0=row?crossStart:prefix;var y1=y0+(row?crossSpan:span);
            var p=parent.Padding;
            layout.ignoreLayout=true;
            rect.anchorMin=new Vector2(x0.x,1-y1.x);
            rect.anchorMax=new Vector2(x1.x,1-y0.x);
            rect.pivot=new Vector2(.5f,.5f);
            rect.offsetMin=new Vector2(ContentOffset(x0,p.Left,p.Right),-ContentOffset(y1,p.Top,p.Bottom));
            rect.offsetMax=new Vector2(ContentOffset(x1,p.Left,p.Right),-ContentOffset(y0,p.Top,p.Bottom));
            rect.localScale=Vector3.one;rect.localRotation=Quaternion.identity;
            var pos=rect.anchoredPosition3D;pos.z=0;rect.anchoredPosition3D=pos;
        }

        static float ContentOffset(Vector2 edge,float start,float end)
            =>start+edge.y-edge.x*(start+end);

        // Heterogeneous wrapping at a declared fixed panel width. Reuse the
        // core AUI cursor, rather than implementing a second row breaker.
        public static void FixedWrap(RectTransform rect,LayoutElement layout,AuiCompileResult r,AuiNode n)
        {
            var parent=r.Styles[n.Parent.Index];
            var p=parent.Padding;
            float available=Mathf.Max(0,parent.Width.Value-p.Horizontal);
            var cursor=new AuiLayoutSolver.WrapCursor();
            foreach(var child in n.Parent.Children)
            {
                var s=r.Styles[child.Index];
                if(!NativeAuthoring.WrapItem(r,child))continue;
                var m=s.Margin;
                var outer=cursor.Place(s.Width.Value+m.Horizontal,s.Height.Value+m.Vertical,available,parent.Gap);
                if(child!=n)continue;
                layout.ignoreLayout=true;
                rect.anchorMin=rect.anchorMax=new Vector2(0,1);
                rect.pivot=new Vector2(.5f,.5f);
                rect.sizeDelta=new Vector2(s.Width.Value,s.Height.Value);
                rect.anchoredPosition3D=new Vector3(p.Left+outer.X+m.Left+s.Width.Value*.5f,
                    -(p.Top+outer.Y+m.Top+s.Height.Value*.5f),0);
                rect.localScale=Vector3.one;rect.localRotation=Quaternion.identity;
                return;
            }
        }

        public const int TooltipSortingOrder=90;
        public const int DropdownSortingOrder=100;

        // Unity's Canvas.overrideSorting setter can ignore writes while the
        // Canvas or any ancestor is inactive. Imported component views may
        // also have no enclosing Canvas yet. Author the same serialized fields
        // as Unity's Canvas inspector, without activating a hidden subtree.
        // Both overlay paths use this contract, including the managed preview.
        public static Canvas ConfigureOverlayCanvas(GameObject overlay,bool interactive)
        {
            var canvas=overlay.GetComponent<Canvas>();
            if(canvas==null)canvas=overlay.AddComponent<Canvas>();
            var serialized=new UnityEditor.SerializedObject(canvas);
            var sorting=serialized.FindProperty("m_OverrideSorting");
            var order=serialized.FindProperty("m_SortingOrder");
            if(sorting==null||order==null)
                throw new System.InvalidOperationException("Cannot configure overlay Canvas sorting on "+overlay.name);
            sorting.boolValue=true;
            order.intValue=interactive?DropdownSortingOrder:TooltipSortingOrder;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            if(interactive&&overlay.GetComponent<GraphicRaycaster>()==null)
                overlay.AddComponent<GraphicRaycaster>();
            return canvas;
        }

        // Shared anchor placement for the editor and the original runtime.
        public static void Tooltip(RectTransform rect,LayoutElement layout,AuiNode n,AuiResolvedStyle s)
        {
            layout.ignoreLayout=true;
            float gap=NativeTooltip.Gap(n);
            Vector2 anchor,pivot,offset;
            switch(n.Get("tooltip-side"))
            {
                case "above":anchor=new Vector2(.5f,1);pivot=new Vector2(.5f,0);offset=new Vector2(0,gap);break;
                case "left":anchor=new Vector2(0,.5f);pivot=new Vector2(1,.5f);offset=new Vector2(-gap,0);break;
                case "right":anchor=new Vector2(1,.5f);pivot=new Vector2(0,.5f);offset=new Vector2(gap,0);break;
                default:anchor=new Vector2(.5f,0);pivot=new Vector2(.5f,1);offset=new Vector2(0,-gap);break;
            }
            rect.anchorMin=rect.anchorMax=anchor;rect.pivot=pivot;
            rect.sizeDelta=new Vector2(s.Width.Value,s.Height.Value);rect.anchoredPosition3D=new Vector3(offset.x,offset.y,0);
            rect.localScale=Vector3.one;rect.localRotation=Quaternion.identity;
        }

        public static void SetLayoutSize(LayoutElement le, float minW, float minH, float prefW, float prefH, float flexW, float flexH)
        {
            le.ignoreLayout = false;
            le.minWidth = minW; le.minHeight = minH;
            le.preferredWidth = prefW; le.preferredHeight = prefH;
            le.flexibleWidth = flexW; le.flexibleHeight = flexH;
        }
        // Lower a representable native max into the standard LayoutElement
        // inputs. In Unity's cross-axis calculation, flexible=0 selects
        // clamp(available, minimum, preferred). No runtime scripts needed.
        public static void LimitFlowAxis(AuiLength size,AuiLength min,AuiLength max,bool main,string align,
            bool shrink,ref float minimum,ref float preferred,ref float flexible)
        {
            if(!NativeAuthoring.Fixed(max))return;
            bool cappedStretch=!main&&align=="stretch"&&(!size.IsSet||size.IsAuto);
            if(cappedStretch)
            {
                preferred=max.Value;
                minimum=NativeAuthoring.Fixed(min)?min.Value:Mathf.Clamp(minimum,0,preferred);
                flexible=0;
                return;
            }
            // The validator has excluded flexible growth and unknown preferred
            // sizes; clamp the explicit basis and preserve authored shrink.
            if(!NativeAuthoring.Fixed(size))return;
            preferred=Mathf.Min(size.Value,max.Value);
            minimum=NativeAuthoring.Fixed(min)?min.Value:shrink?Mathf.Max(0,Mathf.Min(minimum,preferred)):preferred;
            flexible=0;
        }

        // A nested runtime view's Content is normally a stretched RectTransform,
        // which does not forward layout inputs through the outer view object.
        // Only explicit auto component instances opt into this native bridge.
        // The top-left pivot keeps the resting anchoredPosition at zero, as
        // required by AuiView's existing ShowInstant/SnapShown contract.
        public static void NestedContentMeasurement(VerticalLayoutGroup bridge,RectTransform content,LayoutElement item)
        {
            bridge.padding=new RectOffset();bridge.spacing=0;
            bridge.childAlignment=TextAnchor.UpperLeft;
            bridge.childControlWidth=bridge.childControlHeight=true;
            bridge.childForceExpandWidth=bridge.childForceExpandHeight=true;
            bridge.childScaleWidth=bridge.childScaleHeight=false;
            // Let the native content group report its preferred dimensions.
            // The host's authored constraints, rather than an inner minimum,
            // govern how far the wrapper can be compressed.
            SetLayoutSize(item,0,0,-1,-1,1,1);
            var size=((RectTransform)bridge.transform).rect.size;
            content.anchorMin=content.anchorMax=content.pivot=new Vector2(0,1);
            content.sizeDelta=size;
            content.anchoredPosition3D=Vector3.zero;
            content.localScale=Vector3.one;content.localRotation=Quaternion.identity;
        }

        // Preserve a safe single-line minimum but leave the actual preferred
        // height to TMP. A baked preferredHeight masks later multiline, rich,
        // translated or bound text measurements.
        public static void NativeTextHeight(LayoutElement item,TextMeshProUGUI label,AuiResolvedStyle style)
        {
            if(label==null||label.font==null||item.ignoreLayout||
                style.Height.IsSet&&!style.Height.IsAuto||style.MaxHeight.IsSet)return;
            float floor=Mathf.Ceil(label.GetPreferredValues("Mg",Mathf.Infinity,Mathf.Infinity).y+1f);
            item.minHeight=Mathf.Max(item.minHeight,floor);
            item.preferredHeight=-1;
        }

        // Three flexible children with zero width bases split the allocated
        // content width exactly. The horizontal group then forwards the
        // measured vertical preferred size to the outer column.
        public static void MeasuredWidthSlot(RectTransform rect,LayoutElement item,LayoutElement slot,
            LayoutElement leading,LayoutElement trailing,AuiResolvedStyle s,AuiResolvedStyle parent)
        {
            var group=slot.GetComponent<HorizontalLayoutGroup>();
            Flow(group,parent);
            group.padding=new RectOffset(0,0,(int)s.Margin.Top,(int)s.Margin.Bottom);
            group.spacing=0;
            group.childAlignment=TextAnchor.UpperLeft;
            float fraction=s.Width.Value/100f;
            float align=parent.Align=="center"?.5f:parent.Align=="end"?1f:0f;
            float before=(1-fraction)*align;
            SetLayoutSize(leading,0,0,0,0,before,0);
            SetLayoutSize(trailing,0,0,0,0,1-fraction-before,0);
            SetLayoutSize(slot,0,-1,0,-1,1,-1);
            item.ignoreLayout=false;
            item.minWidth=item.preferredWidth=0;
            item.flexibleWidth=fraction;
            item.flexibleHeight=0;
            rect.anchorMin=rect.anchorMax=new Vector2(0,1);
            rect.pivot=new Vector2(.5f,.5f);
            rect.localRotation=Quaternion.identity;rect.localScale=Vector3.one;
            var pos=rect.anchoredPosition3D;pos.z=0;rect.anchoredPosition3D=pos;
        }

        // The outer layout element owns flow; the original control retains its
        // identity, graphics and events. Anchors give the inner rect the exact
        // margin or cross-axis percentage of the allocated content box.
        public static void FlowSlot(RectTransform rect,LayoutElement item,LayoutElement slot,AuiResolvedStyle s,AuiResolvedStyle parent)
        {
            var margin=s.Margin;
            // Both writers already emit this group to keep nested layout passes
            // connected. Delegate intrinsic measurements instead of freezing them.
            var group=slot.GetComponent<HorizontalLayoutGroup>();
            if(group!=null)
            {
                Flow(group,parent);
                group.padding=new RectOffset();
                group.spacing=0;
                group.childAlignment=TextAnchor.UpperLeft;
            }
            if(NativeAuthoring.UsesIntrinsicMarginSlot(s,parent))
            {
                if(group==null)throw new System.InvalidOperationException("Intrinsic margin slot requires a native layout group.");
                group.padding=new RectOffset((int)margin.Left,(int)margin.Right,(int)margin.Top,(int)margin.Bottom);
                // Negative LayoutElement values defer to the layout group,
                // which measures the actual child on every native layout pass.
                SetLayoutSize(slot,-1,-1,-1,-1,-1,-1);
                item.ignoreLayout=false;
                rect.anchorMin=rect.anchorMax=new Vector2(0,1);
                rect.pivot=new Vector2(.5f,.5f);
                rect.localRotation=Quaternion.identity;rect.localScale=Vector3.one;
                var p=rect.anchoredPosition3D;p.z=0;rect.anchoredPosition3D=p;
                LayoutRebuilder.MarkLayoutForRebuild((RectTransform)slot.transform);
                return;
            }
            float minW=Mathf.Max(0,item.minWidth)+margin.Horizontal;
            float minH=Mathf.Max(0,item.minHeight)+margin.Vertical;
            float prefW=Mathf.Max(0,item.preferredWidth)+margin.Horizontal;
            float prefH=Mathf.Max(0,item.preferredHeight)+margin.Vertical;
            float flexW=Mathf.Max(0,item.flexibleWidth),flexH=Mathf.Max(0,item.flexibleHeight);
            bool row=parent.IsRow;
            var cross=row?s.Height:s.Width;
            if(cross.IsPercent)
            {
                if(row){minH=prefH=0;flexH=1;}
                else{minW=prefW=0;flexW=1;}
            }
            SetLayoutSize(slot,minW,minH,prefW,prefH,flexW,flexH);
            item.ignoreLayout=true;
            var a=Vector2.zero;var b=Vector2.one;
            var low=new Vector2(margin.Left,margin.Bottom);
            var high=new Vector2(-margin.Right,-margin.Top);
            if(cross.IsPercent)
            {
                float f=cross.Value/100f;
                float alignment=parent.Align=="center"?.5f:parent.Align=="end"?1f:0f;
                float start=(1-f)*alignment;
                if(row)
                {
                    a.y=1-start-f;b.y=1-start;
                    float offset=margin.Top-alignment*margin.Vertical;
                    low.y=high.y=-offset;
                }
                else
                {
                    a.x=start;b.x=start+f;
                    float offset=margin.Left-alignment*margin.Horizontal;
                    low.x=high.x=offset;
                }
            }
            rect.anchorMin=a;rect.anchorMax=b;rect.pivot=new Vector2(.5f,.5f);
            rect.offsetMin=low;rect.offsetMax=high;
            rect.localRotation=Quaternion.identity;rect.localScale=Vector3.one;
            var position=rect.anchoredPosition3D;position.z=0;rect.anchoredPosition3D=position;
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
            group.spacing = s.Justify=="space-between"?0:s.Gap;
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
        // Native groups share spare main-axis space among equally flexible gaps.
        // An inactive first gap avoids leading space; authored gap is the minimum.
        public static void BetweenGap(LayoutElement gap,AuiResolvedStyle parent,bool active,bool distribute)
        {
            float size=parent.Gap, flex=distribute?1:0;
            SetLayoutSize(gap,parent.IsRow?size:0,parent.IsRow?0:size,
                parent.IsRow?size:0,parent.IsRow?0:size,parent.IsRow?flex:0,parent.IsRow?0:flex);
            gap.gameObject.SetActive(active);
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
            RectTransform slidingArea, RectTransform handle, Image handleImg, Scrollbar bar, bool visible, bool visual=true,
            SdfPanelMaterials sdf=null,AuiResolvedStyle style=null)
        {
            bool horizontal=scroll.horizontal&&!scroll.vertical;
            track.anchorMin = horizontal ? Vector2.zero : new Vector2(1, 0);
            track.anchorMax = horizontal ? new Vector2(1, 0) : Vector2.one;
            track.pivot = horizontal ? new Vector2(0, 0) : Vector2.one;
            track.offsetMin = horizontal ? new Vector2(4, 4) : new Vector2(-20, 4);
            track.offsetMax = horizontal ? new Vector2(-4, 20) : new Vector2(-4, -4);
            Stretch(slidingArea, 2);
            // Scrollbar drives both handle anchors, not its size or position offsets.
            // Clear the default 100x100 RectTransform dimensions before assigning the handle.
            handle.pivot = new Vector2(.5f, .5f);
            handle.sizeDelta = Vector2.zero;
            handle.anchoredPosition = Vector2.zero;
            if(visual)PaintScrollbarChrome(trackImg,handleImg,sdf,style);
            bar.direction = horizontal ? Scrollbar.Direction.LeftToRight : Scrollbar.Direction.BottomToTop;
            bar.handleRect = handle;
            bar.targetGraphic = handleImg;
            ConfigureScrollbar(scroll,visible?bar:null);
            track.gameObject.SetActive(visible);
        }

        // Hidden scrollbars need no chrome or disabled Scrollbar component.
        // Share the attachment recipe with the visible path so the scroll
        // axis, viewport expansion and spacing are identical on regeneration.
        public static void ConfigureScrollbar(ScrollRect scroll,Scrollbar bar)
        {
            bool horizontal=scroll.horizontal&&!scroll.vertical;
            scroll.horizontalScrollbar = horizontal ? bar : null;
            scroll.verticalScrollbar = horizontal ? null : bar;
            scroll.horizontalScrollbarVisibility = ScrollRect.ScrollbarVisibility.AutoHideAndExpandViewport;
            scroll.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.AutoHideAndExpandViewport;
            scroll.horizontalScrollbarSpacing = 4;
            scroll.verticalScrollbarSpacing = 4;
        }
        public static void PaintScrollbarChrome(Image trackImg,Image handleImg,SdfPanelMaterials sdf,AuiResolvedStyle style)
        {
            // Only load the legacy sprite for a part that has no recipe.
            // Reset the entire visual contract when returning to sprite chrome.
            void Paint(Image image,string role,float opacity)
            {
                var recipe=style!=null?AuiSdfStyle.Part(style,role):null;
                if(recipe!=null&&sdf!=null)sdf.Paint(image,recipe);
                else
                {
                    image.material=null;
                    image.overrideSprite=null;
                    image.sprite=AuiChrome.Rounded(8,false);
                    image.type=Image.Type.Sliced;
                    image.preserveAspect=false;
                    image.color=new Color(1,1,1,opacity);
                }
                image.raycastTarget=true;
            }
            Paint(trackImg,"scrollbar-track",.10f);
            Paint(handleImg,"scrollbar-thumb",.55f);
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
                box.overrideSprite=null;checkedImage.overrideSprite=null;
                box.sprite=AuiSdfStyle.Part(style,"box")==null?AuiChrome.Rounded(4,false):null;
                box.type=Image.Type.Sliced; box.color=new Color(1,1,1,.2f); box.raycastTarget=true;
                checkedImage.sprite=AuiSdfStyle.Part(style,"mark")==null&&!AuiSdfStyle.ProceduralSymbols(style)?AuiChrome.Rounded(4,false):null;
                checkedImage.type=Image.Type.Sliced;
                box.preserveAspect=false;checkedImage.preserveAspect=false;
                checkedImage.color=style.Color("color",out var c)?new Color(c.R,c.G,c.B,c.A):Color.white;
                checkedImage.raycastTarget=false;
            }
            if(control || toggle.graphic==null){toggle.targetGraphic=box; toggle.graphic=checkedImage;}
        }
        public static void Scroll(ScrollRect scroll, RectTransform viewport, RectTransform content, ContentSizeFitter fitter, bool horizontal=false)
        {
            // One unconstrained content axis, one stretched viewport axis.
            // Keep the leading edge as the pivot so fitting never shifts the origin.
            content.anchorMin = horizontal ? Vector2.zero : new Vector2(0,1);
            content.anchorMax = horizontal ? new Vector2(0,1) : Vector2.one;
            content.pivot = horizontal ? new Vector2(0,.5f) : new Vector2(.5f,1);
            content.anchoredPosition = Vector2.zero;
            content.sizeDelta = horizontal ? new Vector2(Mathf.Max(0,content.sizeDelta.x),0) : new Vector2(0,Mathf.Max(0,content.sizeDelta.y));
            scroll.viewport = viewport;
            scroll.content = content;
            scroll.StopMovement();
            scroll.horizontal = horizontal;
            scroll.vertical = !horizontal;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = 25f; // Horizon factory default, in authored layout units.
            fitter.horizontalFit = horizontal ? ContentSizeFitter.FitMode.PreferredSize : ContentSizeFitter.FitMode.Unconstrained;
            fitter.verticalFit = horizontal ? ContentSizeFitter.FitMode.Unconstrained : ContentSizeFitter.FitMode.PreferredSize;
        }
    }
}
