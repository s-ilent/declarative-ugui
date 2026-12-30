// SPDX-License-Identifier: MPL-2.0
using System.Linq;
using Armagan.AUI.Core;
using NUnit.Framework;

namespace DeclarativeUGUI.Tests
{
    public sealed class NativeCompilerTests
    {
        static AuiCompileResult Compile(string markup)=>AuiCompiler.Compile(markup,"Test.aui",new AuiCompileOptions{AuthoringOnly=true,ReadFile=_=>null});
        [TestCase(true)]
        [TestCase(false)]
        public void OverlaySortingIsSerializedEvenUnderInactiveAncestors(bool ownerActive)
        {
            var root=new UnityEngine.GameObject("World Canvas",typeof(UnityEngine.RectTransform),typeof(UnityEngine.Canvas));
            try
            {
                root.GetComponent<UnityEngine.Canvas>().renderMode=UnityEngine.RenderMode.WorldSpace;
                var owner=new UnityEngine.GameObject("Select",typeof(UnityEngine.RectTransform));
                owner.transform.SetParent(root.transform,false);
                owner.SetActive(ownerActive);
                var tip=new UnityEngine.GameObject("Tooltip",typeof(UnityEngine.RectTransform));
                tip.transform.SetParent(owner.transform,false);
                tip.SetActive(false);
                var popup=new UnityEngine.GameObject("Dropdown",typeof(UnityEngine.RectTransform));
                popup.transform.SetParent(root.transform,false);
                popup.SetActive(false);
                var tc=DeclarativeUGUI.Editor.HorizonLayout.ConfigureOverlayCanvas(tip,false);
                var pc=DeclarativeUGUI.Editor.HorizonLayout.ConfigureOverlayCanvas(popup,true);
                Assert.AreEqual(ownerActive,owner.activeSelf);
                Assert.IsFalse(tip.activeSelf);Assert.IsFalse(popup.activeSelf);
                Assert.IsTrue(tc.overrideSorting);Assert.IsTrue(pc.overrideSorting);
                Assert.AreEqual(90,tc.sortingOrder);Assert.AreEqual(100,pc.sortingOrder);
                Assert.IsTrue(new UnityEditor.SerializedObject(tc).FindProperty("m_OverrideSorting").boolValue);
                Assert.IsTrue(new UnityEditor.SerializedObject(pc).FindProperty("m_OverrideSorting").boolValue);
                Assert.IsNull(tip.GetComponent<UnityEngine.UI.GraphicRaycaster>());
                Assert.IsNotNull(popup.GetComponent<UnityEngine.UI.GraphicRaycaster>());
                owner.SetActive(true);tip.SetActive(true);popup.SetActive(true);
                UnityEngine.Canvas.ForceUpdateCanvases();
                Assert.IsTrue(tc.overrideSorting);Assert.IsTrue(pc.overrideSorting);
                Assert.Less(tc.sortingOrder,pc.sortingOrder);
            }
            finally{UnityEngine.Object.DestroyImmediate(root);}
        }

        [Test]
        public void NativeWrappingUsesOuterFootprintsOrFixedAuiRowBreaks()
        {
            const string cells=@"<panel id=""a"" style=""width: 100; height: 40""/><panel id=""b"" style=""width: 90; height: 34; margin: 2 5 4""/><panel id=""c"" style=""width: 100; height: 40""/>";
            const string prefix=@"<view name=""Test"" id=""root"" width=""400"" height=""300""><panel id=""grid"" style=""width: 220; height: 150; flex-direction: row; wrap: true; align: start; gap: 8; padding: 4"">";
            var r=Compile(prefix+cells+"</panel></view>");
            Assert.IsFalse(r.HasErrors,string.Join("\n",r.Diagnostics.Items));
            var grid=r.Doc.FindById("grid");
            Assert.IsTrue(NativeAuthoring.UniformWrap(r,grid,out float w,out float h));
            Assert.AreEqual(100,w);Assert.AreEqual(40,h);
            var unequal=cells.Replace("width: 90","width: 120");
            r=Compile(prefix+unequal+"</panel></view>");
            Assert.IsFalse(r.HasErrors,string.Join("\n",r.Diagnostics.Items));
            grid=r.Doc.FindById("grid");
            Assert.IsTrue(NativeAuthoring.FixedWrapHost(r,grid));
            Assert.IsTrue(Compile(prefix.Replace("width: 220","width: auto")+unequal+"</panel></view>").HasErrors);
            Assert.IsTrue(Compile(prefix+unequal.Replace(@"id=""b""",@"id=""b"" hidden=""true""")+"</panel></view>").HasErrors);
            var host=new UnityEngine.GameObject("Grid",typeof(UnityEngine.RectTransform));
            try
            {
                var hr=(UnityEngine.RectTransform)host.transform;hr.sizeDelta=new UnityEngine.Vector2(220,150);
                foreach(var child in grid.Children)
                {
                    var go=new UnityEngine.GameObject(child.Id,typeof(UnityEngine.RectTransform),typeof(UnityEngine.UI.LayoutElement));
                    go.transform.SetParent(hr,false);
                    var rect=(UnityEngine.RectTransform)go.transform;
                    DeclarativeUGUI.Editor.HorizonLayout.FixedWrap(rect,go.GetComponent<UnityEngine.UI.LayoutElement>(),r,child);
                    var local=r.Layout[child.Index].Local;
                    Assert.AreEqual(local.W,rect.rect.width,.01f);
                    Assert.AreEqual(local.H,rect.rect.height,.01f);
                    var point=hr.InverseTransformPoint(rect.TransformPoint(new UnityEngine.Vector3(rect.rect.xMin,rect.rect.yMax,0)));
                    Assert.AreEqual(local.X,point.x-hr.rect.xMin,.01f);
                    Assert.AreEqual(local.Y,hr.rect.yMax-point.y,.01f);
                }
            }
            finally{UnityEngine.Object.DestroyImmediate(host);}
        }

        [Test]
        public void NativeComponentBridgeDelegatesMeasurementAndPreservesZeroRestPosition()
        {
            var wrapper=new UnityEngine.GameObject("View",typeof(UnityEngine.RectTransform),typeof(UnityEngine.UI.VerticalLayoutGroup));
            try
            {
                var wr=(UnityEngine.RectTransform)wrapper.transform;
                wr.sizeDelta=new UnityEngine.Vector2(240,120);
                var child=new UnityEngine.GameObject("Content",typeof(UnityEngine.RectTransform),typeof(UnityEngine.UI.VerticalLayoutGroup),typeof(UnityEngine.UI.LayoutElement));
                child.transform.SetParent(wr,false);
                var cr=(UnityEngine.RectTransform)child.transform;
                var group=child.GetComponent<UnityEngine.UI.VerticalLayoutGroup>();
                group.padding=new UnityEngine.RectOffset(10,10,8,8);
                group.spacing=4;group.childControlWidth=group.childControlHeight=true;
                group.childForceExpandWidth=group.childForceExpandHeight=false;
                var label=new UnityEngine.GameObject("Measured body",typeof(UnityEngine.RectTransform),typeof(UnityEngine.UI.LayoutElement));
                label.transform.SetParent(cr,false);
                var input=label.GetComponent<UnityEngine.UI.LayoutElement>();
                input.preferredWidth=140;input.preferredHeight=32;
                DeclarativeUGUI.Editor.HorizonLayout.NestedContentMeasurement(wrapper.GetComponent<UnityEngine.UI.VerticalLayoutGroup>(),cr,child.GetComponent<UnityEngine.UI.LayoutElement>());
                void Rebuild()=>UnityEngine.UI.LayoutRebuilder.ForceRebuildLayoutImmediate(wr);
                Rebuild();
                Assert.AreEqual(160,UnityEngine.UI.LayoutUtility.GetPreferredWidth(wr),.01f);
                Assert.AreEqual(48,UnityEngine.UI.LayoutUtility.GetPreferredHeight(wr),.01f);
                Assert.AreEqual(wr.rect.size,cr.rect.size);
                Assert.AreEqual(UnityEngine.Vector2.zero,cr.anchoredPosition);
                input.preferredHeight=90;Rebuild();
                Assert.AreEqual(106,UnityEngine.UI.LayoutUtility.GetPreferredHeight(wr),.01f);
                wr.sizeDelta=new UnityEngine.Vector2(180,106);Rebuild();
                Assert.AreEqual(wr.rect.size,cr.rect.size);
                Assert.AreEqual(UnityEngine.Vector2.zero,cr.anchoredPosition);
                // A fixed host-axis override still wins over the native bridge.
                var fixedHost=wrapper.AddComponent<UnityEngine.UI.LayoutElement>();
                fixedHost.preferredWidth=220;
                Assert.AreEqual(220,UnityEngine.UI.LayoutUtility.GetPreferredWidth(wr),.01f);
            }
            finally{UnityEngine.Object.DestroyImmediate(wrapper);}
        }

        [Test]
        public void MeasuredPercentageWidthRequiresAnAllocatedColumn()
        {
            const string markup=@"<view name=""Test"" id=""root"" width=""400"" height=""300"" style=""align: center""><text id=""copy"" wrap=""true"" style=""width: 75%; margin: 2 0 6"">Responsive help text.</text></view>";
            var r=Compile(markup);
            Assert.IsFalse(r.HasErrors,string.Join("\n",r.Diagnostics.Items));
            Assert.IsTrue(NativeAuthoring.UsesMeasuredWidthSlot(r.Styles[r.Doc.FindById("copy").Index],r.Styles[r.Doc.Root.Index]));
            foreach(var invalid in new[]{
                markup.Replace("margin: 2 0 6","margin: 2 5 6"),
                markup.Replace("width: 75%","width: 75%; grow: 1"),
                markup.Replace("width: 75%","width: 75%; min-width: 20"),
                markup.Replace("align: center","flex-direction: row; align: center")})
                Assert.IsTrue(Compile(invalid).HasErrors,invalid);
        }

        [Test]
        public void NativeFlowSlotsAcceptCrossPercentAndMargins()
        {
            const string markup=@"<view name=""Test"" id=""root"" width=""400"" height=""300"">
<style>view { align: stretch; padding: 10; }</style>
<panel id=""card"" style=""width: 75%; height: 80; margin: 2 8 6 12""/>
<panel id=""fixed"" style=""width: 100; height: 30; margin: 4""/>
</view>";
            var result=Compile(markup);
            Assert.IsFalse(result.HasErrors,string.Join("\n",result.Diagnostics.Items));
            Assert.IsTrue(NativeAuthoring.NeedsFlowSlot(result.Styles[result.Doc.FindById("card").Index]));
            foreach(var invalid in new[]{markup.Replace("height: 80","height: 101%"),
                markup.Replace("width: 75%","width: 101%"),markup.Replace("margin: 4","margin: -4"),
                markup.Replace("width: 75%","width: 75%; min-width: 20")})
                Assert.IsTrue(Compile(invalid).HasErrors,invalid);
        }
        [TestCase(true)]
        [TestCase(false)]
        public void PercentagePartitionsUseLiveContentExtentWithFixedSiblings(bool row)
        {
            const string source=@"<view name=""Test"" id=""root"" width=""400"" height=""300"" style=""flex-direction: DIR; padding: 10 20 30 40; gap: 8; align: stretch""><panel id=""a"" style=""MAIN: 35%; margin: 2 4 6 8""/><panel id=""b"" style=""MAIN: 40""/><panel id=""c"" style=""MAIN: 40%""/></view>";
            var markup=source.Replace("DIR",row?"row":"column").Replace("MAIN",row?"width":"height");
            var r=Compile(markup);
            Assert.IsFalse(r.HasErrors,string.Join("\n",r.Diagnostics.Items));
            Assert.IsTrue(NativeAuthoring.PercentFlowHost(r,r.Doc.Root));
            foreach(var invalid in new[]{markup.Replace("35%","80%"),markup.Replace(": 40\"",": auto\""),markup.Replace("align: stretch","align: center"),markup.Replace("gap: 8","gap: 8; justify: space-between")})
                Assert.IsTrue(Compile(invalid).HasErrors,invalid);
            var root=new UnityEngine.GameObject("Root",typeof(UnityEngine.RectTransform));
            try
            {
                var host=(UnityEngine.RectTransform)root.transform;
                var items=new System.Collections.Generic.List<UnityEngine.RectTransform>();
                foreach(var n in r.Doc.Root.Children)
                {
                    var child=new UnityEngine.GameObject(n.Id,typeof(UnityEngine.RectTransform),typeof(UnityEngine.UI.LayoutElement));
                    child.transform.SetParent(host,false);
                    var rect=(UnityEngine.RectTransform)child.transform;
                    DeclarativeUGUI.Editor.HorizonLayout.PercentFlow(rect,child.GetComponent<UnityEngine.UI.LayoutElement>(),r,n);
                    items.Add(rect);
                }
                foreach(float extent in new[]{400f,600f})
                {
                    host.sizeDelta=new UnityEngine.Vector2(extent,extent);
                    host.ForceUpdateRectTransforms();
                    float available=extent-(row?60:40);
                    float padding=row?40:10,margin=row?8:2,marginSum=row?12:8;
                    Assert.AreEqual(available*.35f,row?items[0].rect.width:items[0].rect.height,.05f);
                    Assert.AreEqual(40,row?items[1].rect.width:items[1].rect.height,.05f);
                    Assert.AreEqual(available*.40f,row?items[2].rect.width:items[2].rect.height,.05f);
                    float Start(UnityEngine.RectTransform t)
                    {
                        var point=host.InverseTransformPoint(t.TransformPoint(new UnityEngine.Vector3(t.rect.xMin,t.rect.yMax,0)));
                        return row?point.x-host.rect.xMin:host.rect.yMax-point.y;
                    }
                    Assert.AreEqual(padding+margin,Start(items[0]),.05f);
                    Assert.AreEqual(padding+available*.35f+marginSum+8,Start(items[1]),.05f);
                    Assert.AreEqual(padding+available*.35f+marginSum+8+40+8,Start(items[2]),.05f);
                }
            }
            finally{UnityEngine.Object.DestroyImmediate(root);}
        }

        [Test]
        public void IntegralMarginSlotDelegatesLiveIntrinsicSizingAndResetsToAnchors()
        {
            const string markup=@"<view name=""Test"" id=""root"" width=""400"" height=""300"" style=""flex-direction: row; align: center""><text id=""label"" style=""margin: 2 8 6 12"">Signal</text></view>";
            var compiled=Compile(markup);
            Assert.IsFalse(compiled.HasErrors,string.Join("\n",compiled.Diagnostics.Items));
            Assert.IsTrue(Compile(markup.Replace("margin: 2 8 6 12","margin: 2.5 8 6 12")).HasErrors);
            var parent=compiled.Styles[compiled.Doc.Root.Index];
            var style=compiled.Styles[compiled.Doc.FindById("label").Index];
            Assert.IsTrue(NativeAuthoring.UsesIntrinsicMarginSlot(style,parent));
            var root=new UnityEngine.GameObject("Root",typeof(UnityEngine.RectTransform),typeof(UnityEngine.UI.HorizontalLayoutGroup));
            try
            {
                var rect=(UnityEngine.RectTransform)root.transform;
                rect.sizeDelta=new UnityEngine.Vector2(400,300);
                DeclarativeUGUI.Editor.HorizonLayout.Flow(root.GetComponent<UnityEngine.UI.HorizontalLayoutGroup>(),parent);
                var slot=new UnityEngine.GameObject("Slot",typeof(UnityEngine.RectTransform),typeof(UnityEngine.UI.LayoutElement),typeof(UnityEngine.UI.HorizontalLayoutGroup));
                slot.transform.SetParent(rect,false);
                var item=new UnityEngine.GameObject("Item",typeof(UnityEngine.RectTransform),typeof(UnityEngine.UI.LayoutElement));
                item.transform.SetParent(slot.transform,false);
                var child=(UnityEngine.RectTransform)item.transform;
                var outer=slot.GetComponent<UnityEngine.UI.LayoutElement>();
                var inner=item.GetComponent<UnityEngine.UI.LayoutElement>();
                DeclarativeUGUI.Editor.HorizonLayout.SetLayoutSize(inner,20,20,60,20,0,0);
                DeclarativeUGUI.Editor.HorizonLayout.FlowSlot(child,inner,outer,style,parent);
                Assert.IsFalse(inner.ignoreLayout);
                foreach(float preferred in new[]{60f,120f})
                {
                    inner.preferredWidth=preferred;
                    UnityEngine.UI.LayoutRebuilder.ForceRebuildLayoutImmediate(rect);
                    Assert.AreEqual(preferred+20,((UnityEngine.RectTransform)slot.transform).rect.width,.01f);
                    Assert.AreEqual(preferred,child.rect.width,.01f);
                    Assert.AreEqual(28,((UnityEngine.RectTransform)slot.transform).rect.height,.01f);
                }
                var fixedResult=Compile(markup.Replace("margin: 2 8 6 12","width: 80; height: 20; margin: 2 8 6 12"));
                Assert.IsFalse(fixedResult.HasErrors);
                var fixedStyle=fixedResult.Styles[fixedResult.Doc.FindById("label").Index];
                DeclarativeUGUI.Editor.HorizonLayout.SetLayoutSize(inner,80,20,80,20,0,0);
                DeclarativeUGUI.Editor.HorizonLayout.FlowSlot(child,inner,outer,fixedStyle,parent);
                Assert.IsTrue(inner.ignoreLayout);
                Assert.AreEqual(0,slot.GetComponent<UnityEngine.UI.HorizontalLayoutGroup>().padding.horizontal);
                UnityEngine.UI.LayoutRebuilder.ForceRebuildLayoutImmediate(rect);
                Assert.AreEqual(80,child.rect.width,.01f);
            }
            finally{UnityEngine.Object.DestroyImmediate(root);}
        }

        [TestCase(false,"start")]
        [TestCase(false,"center")]
        [TestCase(false,"end")]
        [TestCase(true,"start")]
        [TestCase(true,"center")]
        [TestCase(true,"end")]
        public void NativeFlowSlotFollowsResizing(bool row,string align)
        {
            var root=new UnityEngine.GameObject("Root",typeof(UnityEngine.RectTransform));
            try
            {
                var rect=(UnityEngine.RectTransform)root.transform;
                var slot=new UnityEngine.GameObject("Slot",typeof(UnityEngine.RectTransform),typeof(UnityEngine.UI.LayoutElement),typeof(UnityEngine.UI.HorizontalLayoutGroup));
                slot.transform.SetParent(rect,false);
                var item=new UnityEngine.GameObject("Item",typeof(UnityEngine.RectTransform),typeof(UnityEngine.UI.LayoutElement));
                item.transform.SetParent(slot.transform,false);
                var child=(UnityEngine.RectTransform)item.transform;
                var layout=item.GetComponent<UnityEngine.UI.LayoutElement>();
                var slotLayout=slot.GetComponent<UnityEngine.UI.LayoutElement>();
                var markup=@"<view name=""Test"" id=""root"" width=""400"" height=""300"" style=""padding: 10; flex-direction: DIR; align: ALIGN""><panel id=""item"" style=""DIM; margin: 2 8 6 12""/></view>"
                    .Replace("DIR",row?"row":"column").Replace("ALIGN",align)
                    .Replace("DIM",row?"width: 80; height: 75%":"width: 75%; height: 80");
                var compiled=Compile(markup);
                Assert.IsFalse(compiled.HasErrors,string.Join("\n",compiled.Diagnostics.Items));
                var parent=compiled.Styles[compiled.Doc.Root.Index];
                var style=compiled.Styles[compiled.Doc.FindById("item").Index];
                var group=row?(UnityEngine.UI.HorizontalOrVerticalLayoutGroup)root.AddComponent<UnityEngine.UI.HorizontalLayoutGroup>():root.AddComponent<UnityEngine.UI.VerticalLayoutGroup>();
                DeclarativeUGUI.Editor.HorizonLayout.Flow(group,parent);
                DeclarativeUGUI.Editor.HorizonLayout.SetLayoutSize(layout,row?80:0,row?0:80,row?80:0,row?0:80,0,0);
                DeclarativeUGUI.Editor.HorizonLayout.FlowSlot(child,layout,slotLayout,style,parent);
                foreach(float width in new[]{400f,560f})
                {
                    rect.sizeDelta=new UnityEngine.Vector2(width,width-100);
                    UnityEngine.UI.LayoutRebuilder.ForceRebuildLayoutImmediate(rect);
                    float extent=(row?rect.rect.height:rect.rect.width)-20;
                    Assert.AreEqual(extent*.75f,row?child.rect.height:child.rect.width,.01f);
                    Assert.AreEqual(80,row?child.rect.width:child.rect.height,.01f);
                    float factor=align=="center"?.5f:align=="end"?1:0;
                    float expected=10+factor*(extent*.25f-(row?8:20))+(row?2:12);
                    var local=rect.InverseTransformPoint(child.TransformPoint(new UnityEngine.Vector3(child.rect.xMin,child.rect.yMax,0)));
                    Assert.AreEqual(expected,row?rect.rect.yMax-local.y:local.x-rect.rect.xMin,.01f);
                }
            }
            finally{UnityEngine.Object.DestroyImmediate(root);}
        }

        [TestCase("above")]
        [TestCase("below")]
        [TestCase("left")]
        [TestCase("right")]
        public void TooltipLowersIntoExistingStateTargets(string side)
        {
            var r=Compile(@"<view name=""Test"" id=""root"" width=""400"" height=""300""><button id=""owner"" animate=""true"" style=""width: 100; height: 40; transition: all 120ms linear; background: #334F70""><text id=""caption"">Info</text><panel id=""tip"" tooltip-side=""SIDE"" tooltip-gap=""8"" style=""width: 180; height: 60; padding: 8; background: #E6EEF6""><text id=""message"" wrap=""true"">Context</text></panel></button></view>".Replace("SIDE",side));
            Assert.IsFalse(r.HasErrors,string.Join("\n",r.Diagnostics.Items));
            var tip=r.Doc.FindById("tip");var owner=r.Doc.FindById("owner");
            Assert.AreEqual(owner,NativeMotion.Owner(tip));
            var style=r.Styles[tip.Index];
            Assert.IsTrue(style.IsAbsolute);Assert.AreEqual(0,style.Opacity);
            Assert.AreEqual("1",style.States["hover"]["opacity"]);
            Assert.AreEqual("1",style.States["selected"]["opacity"]);
            Assert.IsFalse(style.States.ContainsKey("disabled"));
            Assert.AreEqual(8,NativeTooltip.Gap(tip));
        }

        [TestCase("tooltip-gap=\"8\"","tooltip-gap=\"8\" tooltip-delay=\"-1\"")]
        [TestCase("tooltip-gap=\"8\"","tooltip-gap=\"8\" tooltip-delay=\"6\"")]
        [TestCase("tooltip-gap=\"8\"","tooltip-gap=\"8\" tooltip-viewport=\"auto\"")]
        [TestCase("animate=\"true\"","animate=\"false\"")]
        [TestCase("animate=\"true\"","animate=\"true\" clip=\"true\"")]
        [TestCase("tooltip-gap=\"8\"","tooltip-gap=\"-1\"")]
        [TestCase("tooltip-side=\"above\"","tooltip-side=\"auto\"")]
        [TestCase("tooltip-side=\"above\"","")]
        public void InvalidTooltipIsDiagnosed(string from,string to)
        {
            var r=Compile(@"<view name=""Test"" id=""root"" width=""400"" height=""300""><button id=""owner"" animate=""true"" style=""width: 100; height: 40; transition: all 120ms linear; background: #334F70""><text id=""caption"">Info</text><panel id=""tip"" tooltip-side=""SIDE"" tooltip-gap=""8"" style=""width: 180; height: 60; padding: 8; background: #E6EEF6""><text id=""message"" wrap=""true"">Context</text></panel></button></view>".Replace("SIDE","above").Replace(from,to));
            Assert.IsTrue(r.Diagnostics.Items.Any(d=>d.Code=="DUI106"));
        }

        [Test]
        public void EnhancedTooltipAndClickSoundUseNativeAuthoring()
        {
            var r=Compile(@"<view name=""Test"" id=""root""><button id=""owner"" animate=""true"" click-sound=""click.wav"" style=""width: 100; height: 40""><text id=""caption"">Info</text><panel id=""tip"" tooltip-side=""right"" tooltip-delay=""0.35"" tooltip-viewport=""true"" style=""width: 180; height: 60""><text id=""message"">Context</text></panel></button></view>");
            Assert.IsFalse(r.HasErrors,string.Join("\n",r.Diagnostics.Items));
            var tip=r.Doc.FindById("tip");
            Assert.IsTrue(NativeTooltip.Enhanced(tip));Assert.IsTrue(NativeTooltip.Viewport(tip));
            Assert.AreEqual(.35f,NativeTooltip.Delay(tip),.001f);Assert.AreEqual(3,NativeTooltip.Side(tip));
        }

        [TestCase("first","second",false)]
        [TestCase("second","first",true)]
        [TestCase("first","missing",true)]
        public void PageSelectUsesExistingPageGroup(string first,string second,bool invalid)
        {
            var r=Compile(@"<view name=""Test"" id=""root""><panel id=""host"" style=""width: 300; height: 240; align: stretch""><select id=""category"" style=""height: 32""><option value=""FIRST"">First</option><option value=""SECOND"">Second</option></select><pages id=""groups"" page-select=""category"" default=""first"" style=""height: 160""><page id=""first""><text id=""one"">One</text></page><page id=""second""><text id=""two"">Two</text></page></pages></panel></view>".Replace("FIRST",first).Replace("SECOND",second));
            if(invalid){Assert.IsTrue(r.Diagnostics.Items.Any(d=>d.Code=="DUI104"));return;}
            Assert.IsFalse(r.HasErrors,string.Join("\n",r.Diagnostics.Items));
            var group=r.Info.PageGroups.Single();
            Assert.AreEqual("category",NativePageGroups.Selector(r,group).Id);
            Assert.IsNull(group.Tabs);
        }

        [TestCase("below",0)]
        [TestCase("above",1)]
        [TestCase("left",2)]
        [TestCase("right",3)]
        [TestCase("auto",-1)]
        public void TriggerRelativePopupHasValidatedSide(string side,int index)
        {
            var r=Compile(@"<view name=""Test"" id=""root""><button id=""open"" open-modal=""help"">Open</button><modal id=""help"" modal-presentation=""popup"" popup-side=""SIDE"" popup-gap=""8"" enabled=""false"" style=""width: 120; height: 80""><button id=""close"" close-modal=""help"">Close</button></modal></view>".Replace("SIDE",side));
            if(index<0){Assert.IsTrue(r.Diagnostics.Items.Any(d=>d.Code=="DUI105"));return;}
            Assert.IsFalse(r.HasErrors,string.Join("\n",r.Diagnostics.Items));
            var m=r.Info.Modals.Single();
            Assert.IsTrue(NativeModal.Anchored(m));Assert.AreEqual(index,NativeModal.Side(m));
            Assert.AreEqual(8,NativeModal.Gap(m));Assert.AreEqual("center",r.Styles[m.Node.Index].Anchor);
        }

        [TestCase("enabled=\"false\"","enabled=\"true\"")]
        [TestCase("popup-gap=\"8\"","popup-gap=\"-1\"")]
        [TestCase("width: 120","position: absolute; width: 120")]
        [TestCase("popup-side=\"below\"","")]
        [TestCase("modal-presentation=\"popup\"","modal-presentation=\"dialog\"")]
        public void TriggerRelativePopupRejectsConflictingPlacement(string from,string to)
        {
            var r=Compile(@"<view name=""Test"" id=""root""><button id=""open"" open-modal=""help"">Open</button><modal id=""help"" modal-presentation=""popup"" popup-side=""below"" popup-gap=""8"" enabled=""false"" style=""width: 120; height: 80""><button id=""close"" close-modal=""help"">Close</button></modal></view>".Replace(from,to));
            Assert.IsTrue(r.Diagnostics.Items.Any(d=>d.Code=="DUI105"));
        }

        [TestCase("dialog","anchor: center")]
        [TestCase("popup","position: absolute; right: 12; top: 64")]
        public void NativeOverlaysReuseModalModel(string mode,string geometry)
        {
            var r=Compile(@"<view name=""Test"" id=""root"" width=""400"" height=""300""><panel id=""body"" style=""height: 80""><button id=""open"" open-modal=""help"">Open</button></panel><modal id=""help"" enabled=""false"" dismissable=""true"" modal-duration=""0.2"" modal-presentation=""MODE"" style=""GEOMETRY; width: 240; height: 160; padding: 8; background: #334F70""><text id=""message"">Help</text><button id=""close"" close-modal=""help"">Close</button></modal></view>".Replace("MODE",mode).Replace("GEOMETRY",geometry));
            Assert.IsFalse(r.HasErrors,string.Join("\n",r.Diagnostics.Items));
            var modal=r.Info.Modals.Single();
            Assert.AreEqual("help",modal.Id);
            Assert.AreEqual(mode=="popup",NativeModal.Popup(modal));
            Assert.IsFalse(modal.StartOpen);Assert.IsTrue(modal.Dismissable);
            Assert.AreEqual(.2f,NativeModal.Duration(modal),.001f);
        }

        [Test]
        public void OverlayCascadeDerivesParentsAndRejectsCycles()
        {
            const string markup=@"<view name=""Test"" id=""root""><button id=""open"" open-modal=""first"">Open</button><modal id=""first"" modal-presentation=""popup"" popup-side=""right"" enabled=""false"" style=""width: 120; height: 80""><button id=""secondTrigger"" open-modal=""second"">Next</button></modal><modal id=""second"" modal-presentation=""popup"" popup-side=""right"" enabled=""false"" style=""width: 120; height: 80""><button id=""thirdTrigger"" open-modal=""third"">Next</button></modal><modal id=""third"" modal-presentation=""popup"" popup-side=""left"" enabled=""false"" style=""width: 120; height: 80""><button id=""last"" close-modal=""third"">Back</button></modal></view>";
            var r=Compile(markup);
            Assert.IsFalse(r.HasErrors,string.Join("\n",r.Diagnostics.Items));
            var first=r.Info.Modals.Single(m=>m.Id=="first");
            var second=r.Info.Modals.Single(m=>m.Id=="second");
            var third=r.Info.Modals.Single(m=>m.Id=="third");
            Assert.IsNull(NativeModal.Parent(r,first));
            Assert.AreSame(first,NativeModal.Parent(r,second));
            Assert.AreSame(second,NativeModal.Parent(r,third));
            var cycle=markup.Replace(@"<button id=""open"" open-modal=""first"">Open</button>","")
                .Replace(@"close-modal=""third""",@"open-modal=""first""");
            Assert.IsTrue(Compile(cycle).Diagnostics.Items.Any(d=>d.Code=="DUI105"));
        }

        [TestCase("modal-fit=\"viewport\" modal-margin=\"12\" popup-align=\"start\" popup-flip=\"false\" modal-dim=\"0.2\"",false)]
        [TestCase("modal-fit=\"viewport\" modal-margin=\"-1\"",true)]
        [TestCase("modal-fit=\"auto\"",true)]
        [TestCase("popup-align=\"middle\"",true)]
        [TestCase("popup-flip=\"maybe\"",true)]
        [TestCase("modal-dim=\"1.5\"",true)]
        public void ResponsivePopupValidatesPlacementOptions(string options,bool invalid)
        {
            var markup=@"<view name=""Test"" id=""root""><button id=""open"" open-modal=""menu"">Open</button><modal id=""menu"" modal-presentation=""popup"" popup-side=""below"" enabled=""false"" OPTIONS style=""width: 320; height: 200""><button id=""close"" close-modal=""menu"">Close</button></modal></view>".Replace("OPTIONS",options);
            var r=Compile(markup);Assert.AreEqual(invalid,r.HasErrors,string.Join("\n",r.Diagnostics.Items));
            if(invalid)return;
            var m=r.Info.Modals.Single();
            Assert.IsTrue(NativeModal.FitViewport(m));Assert.AreEqual(12,NativeModal.Margin(m));
            Assert.AreEqual(1,NativeModal.Alignment(m));Assert.IsFalse(NativeModal.Flip(m));Assert.AreEqual(.2f,NativeModal.Dim(m),.001f);
        }

        [TestCase("fade-scale-slide 200ms in-out-cubic",3,0.2f,6,false)]
        [TestCase("fade-scale 240ms out-sine",1,0.24f,11,false)]
        [TestCase("fade-scale-slide 200ms in-out-quad",3,0.2f,3,false)]
        [TestCase("fade-scale 240ms out-quad",1,0.24f,2,false)]
        [TestCase("fade-slide 120ms in-quad",2,0.12f,1,false)]
        [TestCase("none",0,0f,0,false)]
        [TestCase("fade 200ms linear",0,0.2f,0,false)]
        [TestCase("spin 200ms linear",0,0f,0,true)]
        public void ModalRootMotionReusesLifecycleGrammarWithoutViewTrack(string effect,int kind,float duration,int ease,bool invalid)
        {
            var markup=@"<view name=""Test"" id=""root""><button id=""open"" open-modal=""details"">Details</button><modal id=""details"" enabled=""false"" modal-duration=""0.3"" style=""anchor: center; width: 240; height: 180; enter: EFFECT""><button id=""close"" close-modal=""details"">Close</button></modal></view>".Replace("EFFECT",effect);
            var r=Compile(markup);Assert.AreEqual(invalid,r.HasErrors,string.Join("\n",r.Diagnostics.Items));
            if(invalid)return;
            var modal=r.Info.Modals.Single();
            NativeModal.Motion(modal,r.Styles[modal.Node.Index],true,out var seconds,out var actual,out var easing);
            Assert.AreEqual(kind,actual);Assert.AreEqual(duration,seconds,.0001f);Assert.AreEqual(ease,easing);
            NativeModal.Motion(modal,r.Styles[modal.Node.Index],false,out seconds,out actual,out easing);
            Assert.AreEqual(.3f,seconds,.0001f);Assert.AreEqual(0,actual);Assert.AreEqual(0,easing);
            Assert.IsEmpty(NativeLifecycle.Build(r));
        }

        [TestCase("ok",false)]
        [TestCase("disabled",true)]
        [TestCase("label",true)]
        [TestCase("open",true)]
        [TestCase("missing",true)]
        public void ModalInitialFocusMustBeAnEnabledDescendantControl(string id,bool invalid)
        {
            var markup=@"<view name=""Test"" id=""root""><button id=""open"" open-modal=""details"">Details</button><modal id=""details"" initial-focus=""TARGET"" enabled=""false"" style=""anchor: center; width: 240; height: 180""><text id=""label"">Message</text><button id=""disabled"" disabled=""true"">Disabled</button><button id=""ok"" close-modal=""details"">Close</button></modal></view>".Replace("TARGET",id);
            var r=Compile(markup);Assert.AreEqual(invalid,r.HasErrors,string.Join("\n",r.Diagnostics.Items));
            if(!invalid)Assert.AreEqual(id,NativeModal.InitialFocus(r,r.Info.Modals.Single().Node).Id);
        }

        [TestCase("ok",false)]
        [TestCase("outside",true)]
        [TestCase("other",true)]
        public void PageInitialFocusIsLocalToThePage(string id,bool invalid)
        {
            var markup=@"<view name=""Test"" id=""root""><panel id=""host"" style=""width: 300; height: 240; align: stretch""><tabs id=""nav"" for=""group"" style=""height: 32; flex-direction: row""><tab id=""outside"" page=""first"">First</tab><tab id=""secondTab"" page=""second"">Second</tab></tabs><pages id=""group"" default=""first"" style=""height: 160""><page id=""first"" initial-focus=""TARGET""><button id=""ok"">One</button></page><page id=""second""><button id=""other"">Two</button></page></pages></panel></view>".Replace("TARGET",id);
            var r=Compile(markup);Assert.AreEqual(invalid,r.HasErrors,string.Join("\n",r.Diagnostics.Items));
        }

        [TestCase("heading detail","name description",false)]
        [TestCase("heading detail","name",true)]
        [TestCase("heading heading","name description",true)]
        [TestCase("heading detail","name missing",true)]
        [TestCase("heading detail","heading description",true)]
        public void ContextualTextUsesExistingNativeNodes(string targets,string sources,bool invalid)
        {
            var markup=@"<view name=""Test"" id=""root""><text id=""name"">Item</text><text id=""description"">Description</text><button id=""open"" open-modal=""details"" modal-text-from=""SOURCES"">Details</button><modal id=""details"" enabled=""false"" modal-text-to=""TARGETS"" style=""anchor: center; width: 240; height: 180""><text id=""heading"">Heading</text><text id=""detail"">Detail</text><button id=""close"" close-modal=""details"">Close</button></modal></view>".Replace("SOURCES",sources).Replace("TARGETS",targets);
            var r=Compile(markup);Assert.AreEqual(invalid,r.HasErrors,string.Join("\n",r.Diagnostics.Items));
        }

        [TestCase(2,false)]
        [TestCase(8,false)]
        [TestCase(9,true)]
        public void SharedAnchoredPopupUsesBoundedSameBranchOpeners(int count,bool invalid)
        {
            var triggers=string.Concat(Enumerable.Range(0,count).Select(i=>"<button id=\"b"+i+"\" open-modal=\"menu\">Open</button>"));
            var r=Compile("<view name=\"Test\" id=\"root\">"+triggers+"<modal id=\"menu\" modal-presentation=\"popup\" popup-side=\"right\" enabled=\"false\" style=\"width: 120; height: 80\"><button id=\"done\" close-modal=\"menu\">Close</button></modal></view>");
            Assert.AreEqual(invalid,r.HasErrors,string.Join("\n",r.Diagnostics.Items));
        }

        [Test]
        public void FixedRootOverlayCanBeSharedWithinOneBranch()
        {
            const string markup=@"<view name=""Test"" id=""root""><button id=""first"" open-modal=""details"">First</button><button id=""second"" open-modal=""details"">Second</button><button id=""otherOpen"" open-modal=""other"">Other</button><modal id=""details"" enabled=""false"" style=""anchor: center; width: 120; height: 80""><button id=""close"" close-modal=""details"">Close</button></modal><modal id=""other"" enabled=""false"" style=""anchor: center; width: 120; height: 80""><button id=""otherClose"" close-modal=""other"">Close</button></modal></view>";
            var r=Compile(markup);Assert.IsFalse(r.HasErrors,string.Join("\n",r.Diagnostics.Items));
            Assert.IsNull(NativeModal.Parent(r,r.Info.Modals.Single(m=>m.Id=="details")));
            var invalid=markup.Replace(@"<button id=""second"" open-modal=""details"">Second</button>","")
                .Replace(@"<button id=""otherClose"" close-modal=""other"">Close</button>",@"<button id=""otherClose"" close-modal=""other"">Close</button><button id=""second"" open-modal=""details"">Second</button>");
            Assert.IsTrue(Compile(invalid).Diagnostics.Items.Any(d=>d.Code=="DUI105"));
        }

        [Test]
        public void OverlayRejectsUnknownActionAndUnpositionedPopup()
        {
            var r=Compile(@"<view name=""Test"" id=""root"" width=""400"" height=""300""><panel id=""body"" style=""height: 80""><button id=""open"" open-modal=""help"">Open</button></panel><modal id=""help"" enabled=""false"" dismissable=""true"" modal-duration=""0.2"" modal-presentation=""MODE"" style=""GEOMETRY; width: 240; height: 160; padding: 8; background: #334F70""><text id=""message"">Help</text><button id=""close"" close-modal=""help"">Close</button></modal></view>".Replace("MODE","popup").Replace("GEOMETRY","gap: 4").Replace("open-modal=\"help\"","open-modal=\"missing\""));
            Assert.IsTrue(r.HasErrors);
            Assert.GreaterOrEqual(r.Diagnostics.Items.Count(d=>d.Code=="DUI105"),2);
        }

        [TestCase("crossfade", "fade-scale-slide 200ms out-quad", "true", false)]
        [TestCase("sequential", "fade 180ms in-quad", "false", false)]
        [TestCase("crossfade", "fade-slide 200ms linear", "false", true)]
        [TestCase("crossfade", "none", "true", true)]
        [TestCase("crossfade", "spin 100ms linear", "true", true)]
        public void PageRootEffectsUseIndependentPairSchedule(string mode,string motion,string clip,bool invalid)
        {
            var markup=@"<view name=""Test"" id=""root""><panel id=""host"" style=""width: 300; height: 240; align: stretch""><tabs id=""nav"" for=""group"" style=""height: 32; flex-direction: row""><tab id=""firstTab"" page=""first"">First</tab><tab id=""secondTab"" page=""second"">Second</tab></tabs><pages id=""group"" default=""first"" mode=""MODE"" page-duration=""0.4"" clip=""CLIP"" style=""height: 160""><page id=""first"" style=""enter: MOTION""><text id=""one"">One</text></page><page id=""second""><text id=""two"">Two</text></page></pages></panel></view>".Replace("MODE",mode).Replace("CLIP",clip).Replace("MOTION",motion);
            var r=Compile(markup);Assert.AreEqual(invalid,r.HasErrors,string.Join("\n",r.Diagnostics.Items));
            if(invalid)return;
            var group=r.Info.PageGroups.Single();
            NativePageGroups.Motion(group,r.Styles[group.Pages[0].Index],true,out var seconds,out var effect,out var ease);
            Assert.AreEqual(mode=="sequential"?.18f:.2f,seconds,.0001f);
            Assert.AreEqual(mode=="sequential"?0:3,effect);Assert.AreEqual(mode=="sequential"?1:2,ease);
            NativePageGroups.Motion(group,r.Styles[group.Pages[1].Index],false,out seconds,out effect,out ease);
            Assert.AreEqual(mode=="sequential"?.2f:.4f,seconds,.0001f);Assert.AreEqual(0,effect);
            Assert.IsEmpty(NativeLifecycle.Build(r));
        }

        [TestCase("crossfade")]
        [TestCase("sequential")]
        public void PageGroupsUseUpstreamMembershipAndDefault(string mode)
        {
            var r=Compile("<view name=\"Test\" id=\"root\"><panel id=\"host\" style=\"width: 360; height: 260; align: stretch\"><tabs id=\"nav\" for=\"guide\" style=\"flex-direction: row; height: 40\"><tab id=\"tab_b\" page=\"b\">B</tab><tab id=\"tab_a\" page=\"a\">A</tab></tabs><pages id=\"guide\" mode=\""+mode+"\" default=\"b\" page-duration=\"0.2\" style=\"height: 200\"><page id=\"a\"><text id=\"alpha\">Alpha</text></page><page id=\"b\"><text id=\"beta\">Beta</text></page></pages></panel></view>");
            Assert.IsFalse(r.HasErrors,string.Join("\n",r.Diagnostics.Items));
            var group=r.Info.PageGroups.Single();
            Assert.AreEqual("b",group.Pages[group.DefaultIndex].Id);
            Assert.AreEqual("tab_b",group.TabNodes[0].Id);
            Assert.AreEqual(.2f,NativePageGroups.Duration(group),.0001f);
        }

        [TestCase(false)]
        [TestCase(true)]
        public void NestedNavigationRequiresAnEnclosingPageAndPartitionsSchedules(bool outside)
        {
            const string nested=@"<panel id=""innerHost"" style=""grow: 1; align: stretch""><tabs id=""innerNav"" for=""inner"" style=""height: 32; flex-direction: row""><tab id=""ix"" page=""x"">X</tab><tab id=""iy"" page=""y"">Y</tab></tabs><pages id=""inner"" style=""grow: 1"" default=""x""><page id=""x""><text id=""innerCopy"" style=""enter: fade 100ms linear"">X</text></page><page id=""y""/></pages></panel>";
            var markup=@"<view name=""Test"" id=""root""><panel id=""outerHost"" style=""width: 400; height: 300; align: stretch""><tabs id=""outerNav"" for=""outer"" style=""height: 40; flex-direction: row""><tab id=""ta"" page=""a"">A</tab><tab id=""tb"" page=""b"">B</tab></tabs><pages id=""outer"" default=""a"" style=""grow: 1""><page id=""a"" style=""align: stretch""><text id=""outerCopy"" style=""enter: fade 100ms linear"">A</text>INSIDE</page><page id=""b""/></pages>OUTSIDE</panel></view>"
                .Replace("INSIDE",outside?"":nested).Replace("OUTSIDE",outside?nested:"");
            var r=Compile(markup);
            Assert.AreEqual(outside,r.HasErrors,string.Join("\n",r.Diagnostics.Items));
            if(outside){Assert.IsTrue(r.Diagnostics.Items.Any(d=>d.Code=="DUI104"&&d.Message.Contains("enclosing group")));return;}
            Assert.AreEqual(2,r.Info.PageGroups.Count);
            CollectionAssert.AreEqual(new[]{"a"},NativePageGroups.AncestorPages(r.Doc.FindById("inner")).Select(n=>n.Id));
            CollectionAssert.AreEqual(new[]{"outerCopy"},NativeLifecycle.Build(r,r.Doc.FindById("a")).Select(t=>t.Node.Id));
            CollectionAssert.AreEqual(new[]{"innerCopy"},NativeLifecycle.Build(r,r.Doc.FindById("x")).Select(t=>t.Node.Id));
        }

        [TestCase("valid",false)]
        [TestCase("missing",true)]
        [TestCase("duplicate",true)]
        [TestCase("unknown",true)]
        [TestCase("outside",true)]
        [TestCase("competing",true)]
        public void MasterDetailNavigationValidatesPrimaryAndSecondaryLinks(string variant,bool invalid)
        {
            var markup=@"<view name=""Test"" id=""root""><panel id=""host"" style=""width: 400; height: 300; flex-direction: row; align: stretch"">
                <panel id=""menu"" style=""width: 120""><panel id=""section""><button id=""itemA"" page-link=""a"">A</button><button id=""itemB"" page-link=""b"">B</button></panel></panel>
                <pages id=""details"" page-nav=""menu"" default=""a"" style=""grow: 1"">
                    <page id=""a""><button id=""next"" page-link=""b"">Next</button></page>
                    <page id=""b""><button id=""back"" page-link=""a"">Back</button></page>
                </pages>
            </panel>OUTSIDE</view>";
            if(variant=="missing")markup=markup.Replace(@"page-link=""b"">B"," >B");
            if(variant=="duplicate")markup=markup.Replace(@"page-link=""b"">B",@"page-link=""a"">B");
            if(variant=="unknown")markup=markup.Replace(@"page-link=""b"">Next",@"page-link=""missing"">Next");
            if(variant=="competing")markup=markup.Replace(@"page-link=""b"">Next",@"page-link=""b"" motion-action=""exit"">Next");
            markup=markup.Replace("OUTSIDE",variant=="outside"?@"<button id=""outside"" page-link=""a"">Outside</button>":"");
            var r=Compile(markup);Assert.AreEqual(invalid,r.HasErrors,string.Join("\n",r.Diagnostics.Items));
            if(invalid){Assert.IsTrue(r.Diagnostics.Items.Any(d=>d.Code=="DUI104"));return;}
            var group=r.Info.PageGroups.Single();
            Assert.AreEqual("menu",NativePageGroups.Menu(r,group).Id);
            CollectionAssert.AreEquivalent(new[]{"itemA","itemB","next","back"},NativePageGroups.Links(r,group).Select(n=>n.Id));
            Assert.IsTrue(NativePageGroups.IsPrimaryLink(r,r.Doc.FindById("itemA")));
            Assert.IsFalse(NativePageGroups.IsPrimaryLink(r,r.Doc.FindById("next")));
        }

        [TestCase("16","page-back","pages",false)]
        [TestCase("2","page-forward","pages",false)]
        [TestCase("64","page-forward","pages",false)]
        [TestCase("1","page-back","pages",true)]
        [TestCase("65","page-back","pages",true)]
        [TestCase("x","page-back","pages",true)]
        [TestCase("16","page-back","unknown",true)]
        public void NavigationHistoryValidatesCapacityAndOwnership(string capacity,string action,string target,bool invalid)
        {
            var markup=@"<view name=""Test"" id=""root""><panel id=""host"" style=""width: 400; height: 300; align: stretch"">
                <tabs id=""nav"" for=""pages"" style=""height: 32; flex-direction: row""><tab id=""ta"" page=""a"">A</tab><tab id=""tb"" page=""b"">B</tab></tabs>
                <button id=""history"" ACTION=""TARGET"">History</button>
                <pages id=""pages"" page-history=""CAPACITY"" style=""grow: 1""><page id=""a""/><page id=""b""/></pages>
            </panel></view>".Replace("ACTION",action).Replace("TARGET",target).Replace("CAPACITY",capacity);
            var r=Compile(markup);
            Assert.AreEqual(invalid,r.HasErrors,string.Join("\n",r.Diagnostics.Items));
            if(invalid){Assert.IsTrue(r.Diagnostics.Items.Any(d=>d.Code=="DUI104"));return;}
            var group=r.Info.PageGroups.Single();
            Assert.AreEqual(int.Parse(capacity),NativePageGroups.HistoryCapacity(group));
            CollectionAssert.AreEqual(new[]{"history"},NativePageGroups.HistoryButtons(r,group,action=="page-forward").Select(n=>n.Id));
        }

        [TestCase("valid",false)]
        [TestCase("missing",true)]
        [TestCase("wrong-group",true)]
        [TestCase("double-open",true)]
        [TestCase("bad-duration",true)]
        [TestCase("grow",true)]
        public void DisclosureValidatesNativeFlowAndAccordionOwnership(string variant,bool invalid)
        {
            var markup=@"<view name=""Test"" id=""root"">
                <panel id=""group"" style=""align: stretch; width: 300"">
                  <panel id=""sectionA"" style=""align: stretch"">
                    <toggle id=""headerA"" disclosure=""bodyA"" disclosure-group=""group"" checked=""true"">A</toggle>
                    <panel id=""bodyA"" style=""padding: 6""><text id=""copyA"">One</text></panel>
                  </panel>
                  <panel id=""sectionB"" style=""align: stretch"">
                    <toggle id=""headerB"" disclosure=""bodyB"" disclosure-group=""group"" disclosure-duration="".18"" checked=""false"">B</toggle>
                    <panel id=""bodyB""><text id=""copyB"">Two</text></panel>
                  </panel>
                </panel></view>";
            if(variant=="missing")markup=markup.Replace(@"disclosure=""bodyB""",@"disclosure=""missing""");
            if(variant=="wrong-group")markup=markup.Replace(@"disclosure-group=""group"" disclosure-duration",@"disclosure-group=""sectionB"" disclosure-duration");
            if(variant=="double-open")markup=markup.Replace(@"checked=""false""",@"checked=""true""");
            if(variant=="bad-duration")markup=markup.Replace(@"disclosure-duration="".18""",@"disclosure-duration=""3""");
            if(variant=="grow")markup=markup.Replace(@"id=""bodyB""",@"id=""bodyB"" style=""grow: 1""");
            var r=Compile(markup);Assert.AreEqual(invalid,r.HasErrors,string.Join("\n",r.Diagnostics.Items));
            if(invalid){Assert.IsTrue(r.Diagnostics.Items.Any(d=>d.Code=="DUI105"));return;}
            var headers=NativeDisclosure.Headers(r).ToArray();Assert.AreEqual(2,headers.Length);
            Assert.AreEqual("bodyA",NativeDisclosure.Body(r,headers[0]).Id);
            Assert.AreSame(NativeDisclosure.Group(r,headers[0]),NativeDisclosure.Group(r,headers[1]));
            Assert.AreEqual(.18f,NativeDisclosure.Duration(headers[1]),.0001f);
        }

        [TestCase("valid",false)]
        [TestCase("missing-target",true)]
        [TestCase("bad-time",true)]
        [TestCase("no-dismiss",true)]
        [TestCase("competing",true)]
        public void NoticeActionsValidateOwnershipAndTiming(string variant,bool invalid)
        {
            var markup=@"<view name=""Test"" id=""root""><panel id=""host"" style=""width: 400; height: 300; align: stretch"">
                <button id=""show"" show-notice=""message"">Show</button>
                <panel id=""message"" notice=""true"" notice-timeout=""0"">
                    <text id=""copy"">Saved</text><button id=""hide"" hide-notice=""message"">Dismiss</button>
                </panel>
            </panel></view>";
            if(variant=="missing-target")markup=markup.Replace(@"show-notice=""message""",@"show-notice=""missing""");
            if(variant=="bad-time")markup=markup.Replace(@"notice-timeout=""0""",@"notice-timeout=""121""");
            if(variant=="no-dismiss")markup=markup.Replace(@"hide-notice=""message""","");
            if(variant=="competing")markup=markup.Replace(@"show-notice=""message""",@"show-notice=""message"" page-back=""unrelated""");
            var r=Compile(markup);Assert.AreEqual(invalid,r.HasErrors,string.Join("\n",r.Diagnostics.Items));
            if(invalid){Assert.IsTrue(r.Diagnostics.Items.Any(d=>d.Code=="DUI106"));return;}
            var notice=NativeNotice.Notices(r).Single();
            Assert.AreEqual("message",notice.Id);
            Assert.AreEqual("show",NativeNotice.Buttons(r,notice,true).Single().Id);
            Assert.AreEqual("hide",NativeNotice.Buttons(r,notice,false).Single().Id);
        }

        [Test]
        public void PageGroupsRejectMissingTabsAndConflictingPageGeometry()
        {
            var r=Compile(@"<view name=""Test"" id=""root""><panel id=""host"" style=""width: 360; height: 260""><tabs id=""nav""><tab id=""aTab"" page=""a"">A</tab></tabs><pages id=""guide"" page-duration=""0"" style=""width: 340; height: 200""><page id=""a"" style=""height: 20""/><page id=""b""/></pages></panel></view>");
            Assert.IsTrue(r.Diagnostics.Items.Count(d=>d.Code=="DUI104")>=3);
        }

        [Test]
        public void InlineComponentsKeepStableScopedIdsAndLiteralContent()
        {
            var r=Compile(@"<view name=""Test"" id=""root""><component name=""Row""><prop name=""label""/><panel id=""row""><text id=""label"">{label}</text></panel></component><Row id=""first"" label=""First""/><Row id=""third"" label=""Third""/></view>");
            Assert.IsFalse(r.HasErrors,string.Join("\n",r.Diagnostics.Items));
            Assert.AreEqual("First",r.Doc.FindById("first_label").Text);
            Assert.AreEqual("Third",r.Doc.FindById("third_label").Text);
        }
        [Test]
        public void UnsupportedNativePropertiesAndDuplicateIdsAreErrors()
        {
            var r=Compile(@"<view name=""Test"" id=""root""><panel id=""x"" style=""offset: 1 2; width: 50%; margin: 0 5""/><text id=""x"">Text</text></view>");
            Assert.IsTrue(r.HasErrors);
            Assert.IsTrue(r.Diagnostics.Items.Any(d=>d.Code=="DUI011"&&d.Line==1&&d.Column>0));
            Assert.IsTrue(r.Diagnostics.Items.Any(d=>d.Code=="DUI028"));
        }
        [TestCase("native")]
        [TestCase("baked")]
        public void RichTextAndInlineSpriteReferenceAreAccepted(string backend)
        {
            var r=Compile("<view name=\"Test\" id=\"root\" backend=\""+backend+"\"><text id=\"body\" rich=\"true\" wrap=\"true\" sprite-asset=\"Icons.asset\" valign=\"top\">&lt;size=36&gt;Title&lt;/size&gt; &lt;sprite index=0&gt;</text></view>");
            Assert.IsFalse(r.HasErrors,string.Join("\n",r.Diagnostics.Items));
            Assert.AreEqual("<size=36>Title</size> <sprite index=0>",r.Doc.FindById("body").Text);
        }
        [Test]
        public void InlineSpriteRequiresRichTextAndValidAlignment()
        {
            var r=Compile(@"<view name=""Test"" id=""root""><text id=""body"" sprite-asset=""Icons.asset"" valign=""invalid"">Plain</text></view>");
            Assert.IsTrue(r.Diagnostics.Items.Count(d=>d.Code=="DUI103")>=2);
        }
        [Test]
        public void OriginalRuntimeRejectsEditorOnlyMultimediaAttributes()
        {
            var r=AuiCompiler.Compile(@"<view name=""Test"" id=""root""><text id=""body"" rich=""true"" sprite-asset=""Icons.asset"" valign=""top"">Text</text></view>","Test.aui",new AuiCompileOptions{ReadFile=_=>null});
            Assert.IsTrue(r.HasErrors);
            Assert.AreEqual(2,r.Diagnostics.Items.Count(d=>d.Message.Contains("editor-only native/baked text backend")));
        }
        [Test]
        public void AuthoringProfileAcceptsLiteralTextAndSharedStylesWithoutNoise()
        {
            const string markup=@"<view name=""Test"" id=""root""><style>.other-view { font-weight: 700; }</style><text id=""title"">Literal title</text></view>";
            var r=Compile(markup);
            Assert.IsFalse(r.HasErrors,string.Join("\n",r.Diagnostics.Items));
            Assert.IsFalse(r.Diagnostics.Items.Any(d=>d.Code==AuiCodes.LiteralTextInTranslatedView || d.Code==AuiCodes.UnusedClass || d.Code==AuiCodes.BakeOnlyProperty));
            var upstream=AuiCompiler.Compile(markup,"Test.aui",new AuiCompileOptions{ReadFile=_=>null});
            Assert.IsTrue(upstream.Diagnostics.Items.Any(d=>d.Code==AuiCodes.LiteralTextInTranslatedView));
            Assert.IsTrue(upstream.Diagnostics.Items.Any(d=>d.Code==AuiCodes.UnusedClass));
            var typo=Compile(@"<view name=""Test"" id=""root""><text id=""title"" class=""misspelled"">Title</text></view>");
            Assert.IsTrue(typo.Diagnostics.Items.Any(d=>d.Code==AuiCodes.UnknownClass && d.Severity==AuiSeverity.Warning && d.Line>0 && d.Column>0));
        }
        [Test]
        public void TypographyCascadesAndFontFaceIsParsed()
        {
            var r=Compile(@"<view name=""Test"" id=""root""><style>
                @font-face { font-family: Interface; src: url('Assets/Fonts/UI Regular.asset'); font-weight: 400; }
                @font-face { font-family: Interface; src: 'Assets/Fonts/UI Bold.asset'; font-weight: 700; }
                view { font-family: Interface; letter-spacing: 2; }
                .title { font-weight: 700; font-style: italic; }
                </style><panel id=""nested""><text id=""title"" class=""title"">Text</text></panel></view>");
            Assert.IsFalse(r.HasErrors,string.Join("\n",r.Diagnostics.Items));
            Assert.AreEqual(2,r.Sheets.SelectMany(sheet=>sheet.FontFaces).Count());
            var style=r.Styles[r.Doc.FindById("title").Index];
            Assert.AreEqual("Interface",style.Get("font-family"));Assert.AreEqual(700,style.FontWeight);
            Assert.AreEqual("italic",style.Get("font-style"));Assert.AreEqual(2,style.Number("letter-spacing",0));
        }
        [Test] public void NativeControlsAndFillLayersUseTheAuiGrammar()
        {
            var r=Compile(@"<view name=""Test"" id=""root""><panel id=""box"" style=""height: 90; radius: 8; border: #FFFFFF""><rawimage id=""feed"" src=""Feed.renderTexture"" style=""anchor: fill""/><panel id=""copy"" style=""anchor: fill""><text id=""label"">Feed</text></panel></panel><slider id=""gain"" min=""0"" max=""100"" step=""1"" value=""65""/><toggle id=""mute"" checked=""true"">Mute</toggle></view>");
            Assert.IsFalse(r.HasErrors,string.Join("\n",r.Diagnostics.Items));
            Assert.IsFalse(r.Diagnostics.Items.Any(d=>d.Code==AuiCodes.MissingRequiredAttribute));
            Assert.IsTrue(NativeAuthoring.FillOverlay(r.Doc.FindById("feed"),r.Styles[r.Doc.FindById("feed").Index],r.Styles[r.Doc.FindById("box").Index]));
            var bad=Compile(@"<view name=""Test"" id=""root""><slider id=""gain"" min=""0"" max=""10"" step=""0.5""/><panel id=""bad"" style=""anchor: fill; width: 80%""/></view>");
            Assert.IsTrue(bad.Diagnostics.Items.Any(d=>d.Code=="DUI023")); Assert.IsFalse(bad.Diagnostics.Items.Any(d=>d.Code=="DUI014"));
        }
        [Test] public void NativeInputAndSelectReuseExistingAuiTags()
        {
            var r=Compile(@"<view name=""Test"" id=""root""><input id=""name"" placeholder=""Name"" value=""Evening"" maxlength=""24""/><select id=""mode"" value=""1""><option id=""mono"">Mono</option><option id=""stereo"">Stereo</option></select></view>");
            Assert.IsFalse(r.HasErrors,string.Join("\n",r.Diagnostics.Items));
            Assert.IsFalse(r.Diagnostics.Items.Any(d=>d.Code==AuiCodes.MissingRequiredAttribute));
            Assert.AreEqual(2,r.Info.Selects.Single().Options.Count);
            var bad=Compile(@"<view name=""Test"" id=""root""><input id=""name"" type=""url"" maxlength=""-1""/><select id=""mode"" value=""2""><option id=""a"">Only</option></select></view>");
            Assert.IsTrue(bad.Diagnostics.Items.Count(d=>d.Code=="DUI027")>=3);
        }
        [Test] public void IncompleteFontFaceIsAnError()
        {
            var r=Compile(@"<view name=""Test"" id=""root""><style>@font-face { font-family: Interface; }</style></view>");
            Assert.IsTrue(r.Diagnostics.Items.Any(d=>d.Code=="DUI101"));
        }
        [Test] public void LayeredFlowAndCompositeButtonReuseAuiStates()
        {
            var r=Compile(@"<view name=""Test"" id=""root""><style>
                .menu { background: #304050; transition: background 120ms linear; }
                .menu:hover { background: #708090; }
                </style><panel id=""decor"" style=""anchor: fill; opacity: .4""/>
                <button id=""menu"" class=""menu"" clip=""true"" style=""height: 32; flex-direction: row; gap: 6""><text id=""label"">Open</text><panel id=""badge"" style=""anchor: right; width: 16; height: 16""/></button></view>");
            Assert.IsFalse(r.HasErrors,string.Join("\n",r.Diagnostics.Items));
            var st=r.Styles[r.Doc.FindById("menu").Index];
            Assert.AreEqual("#708090",st.GetState("hover","background"));
            Assert.IsTrue(st.TransitionFor("background",out float duration,out string ease));
            Assert.AreEqual(.12f,duration,.001f);Assert.AreEqual("linear",ease);
            Assert.AreEqual("fill",r.Styles[r.Doc.FindById("decor").Index].Anchor);
        }
        [Test] public void UnsupportedStateAndOverlayAreDiagnosed()
        {
            var r=Compile(@"<view name=""Test"" id=""root""><style>button:hover { scale: .9; }</style><button id=""b"" style=""background: white"">Open</button><panel id=""o"" style=""position: absolute; width: 20""/></view>");
            Assert.IsTrue(r.Diagnostics.Items.Any(d=>d.Code=="DUI024"));Assert.IsTrue(r.Diagnostics.Items.Any(d=>d.Code=="DUI023"));
        }
        [Test]
        public void NativeMotionReusesTemplateScopedTargetsAndCascade()
        {
            var r=Compile(@"<view name=""Test"" id=""root""><style>
                .animated { transition: all 120ms linear; background: none; }
                .glow { opacity: 0; } .glow:hover { opacity: .75; scale: 1.1; }
                .caption:hover { color: #FFFFFF; }
                </style><component name=""Tile""><prop name=""label"" type=""string""/>
                <button id=""tile"" animate=""true"" class=""animated""><panel id=""glow"" class=""glow"" state-owner=""button""/>
                <image id=""art"" src=""a.png"" frames=""a.png;b.png"" frame-state=""hover"" state-owner=""button""/>
                <text id=""label"" class=""caption"" state-owner=""button"">{label}</text></button></component>
                <Tile id=""one"" label=""One""/><Tile id=""two"" label=""Two""/></view>");
            Assert.IsFalse(r.HasErrors,string.Join("\n",r.Diagnostics.Items));
            var owner=r.Doc.FindById("one");var glow=r.Doc.FindById("one_glow");var art=r.Doc.FindById("one_art");
            Assert.AreSame(owner,NativeMotion.Owner(glow));Assert.AreSame(owner,NativeMotion.Owner(art));
            Assert.AreSame(r.Doc.FindById("two"),NativeMotion.Owner(r.Doc.FindById("two_glow")));
            Assert.AreEqual(.12f,NativeMotion.Duration(r.Styles[owner.Index]),.001f);
            Assert.AreEqual(".75",r.Styles[glow.Index].GetState("hover","opacity"));
            Assert.AreEqual(new[]{"a.png","b.png"},NativeMotion.Frames(art));
            Assert.IsTrue(NativeMotion.Plays(art,"hover"));Assert.IsFalse(NativeMotion.Plays(art,"normal"));
        }
        [TestCase(@"<panel id=""bad"" state-owner=""button""/>")]
        [TestCase(@"<image id=""bad"" src=""a.png"" frames=""a.png""/>")]
        [TestCase(@"<image id=""bad"" src=""a.png"" frames=""a.png;b.png"" frame-state=""hover""/>")]
        [TestCase(@"<button id=""bad"" animate=""true"" style=""transition: all 1s out-quad"">Bad</button>")]
        public void InvalidMotionIsDiagnosed(string body)
        {
            var r=Compile("<view name=\"Test\" id=\"root\">"+body+"</view>");
            Assert.IsTrue(r.Diagnostics.Items.Any(d=>d.Code=="DUI025"&&d.Line>0&&d.Column>0),string.Join("\n",r.Diagnostics.Items));
        }
        [Test] public void DescendantSchedulesPartitionByNearestPageOrModal()
        {
            var r=Compile(@"<view name=""Test"" id=""root"">
                <style>.reveal { enter: fade-scale 200ms out-quad; exit: fade 120ms in-quad; enter-delay: .1; }</style>
                <text id=""outside"" class=""reveal"">Outside</text>
                <button id=""open"" open-modal=""details"">Open</button>
                <panel id=""host"" style=""width: 300; height: 240; align: stretch"">
                  <tabs id=""nav"" for=""group"" style=""height: 32; flex-direction: row""><tab id=""tabA"" page=""a"">A</tab><tab id=""tabB"" page=""b"">B</tab></tabs>
                  <pages id=""group"" default=""a"" style=""height: 160"">
                    <page id=""a"" style=""stagger: .04""><text id=""a1"" class=""reveal"">A1</text><text id=""a2"" class=""reveal"">A2</text></page>
                    <page id=""b""><text id=""b1"" class=""reveal"">B1</text></page>
                  </pages>
                </panel>
                <modal id=""details"" enabled=""false"" style=""anchor: center; width: 240; height: 180; stagger: .08"">
                  <text id=""title"" class=""reveal"">Details</text><text id=""copy"" class=""reveal"">Copy</text><button id=""done"" close-modal=""details"">Done</button>
                </modal></view>");
            Assert.IsFalse(r.HasErrors,string.Join("\n",r.Diagnostics.Items));
            CollectionAssert.AreEqual(new[]{"outside"},NativeLifecycle.Build(r).Select(t=>t.Node.Id));
            var a=NativeLifecycle.Build(r,r.Doc.FindById("a")).ToArray();
            CollectionAssert.AreEqual(new[]{"a1","a2"},a.Select(t=>t.Node.Id));
            Assert.AreEqual(.14f,a[1].EnterDelay,.0001f);Assert.AreEqual(.04f,a[1].ExitDelay,.0001f);
            CollectionAssert.AreEqual(new[]{"b1"},NativeLifecycle.Build(r,r.Doc.FindById("b")).Select(t=>t.Node.Id));
            var m=NativeLifecycle.Build(r,r.Doc.FindById("details")).ToArray();
            CollectionAssert.AreEqual(new[]{"title","copy"},m.Select(t=>t.Node.Id));
            Assert.AreEqual(.18f,m[1].EnterDelay,.0001f);Assert.AreEqual(.08f,m[1].ExitDelay,.0001f);
        }

        [TestCase("stagger: -1","",true)]
        [TestCase("stagger: .1","motion-action=\"exit\"",true)]
        [TestCase("stagger: .1","",false)]
        public void ModalScopesRejectInvalidStaggerAndViewExitActions(string style,string action,bool invalid)
        {
            var r=Compile(@"<view name=""Test"" id=""root""><button id=""open"" open-modal=""dialog"">Open</button>
                <modal id=""dialog"" enabled=""false"" style=""anchor: center; width: 240; height: 180; STYLE"">
                  <button id=""local"" ACTION style=""enter: fade 100ms linear"">Action</button><button id=""close"" close-modal=""dialog"">Close</button>
                </modal></view>".Replace("STYLE",style).Replace("ACTION",action));
            Assert.AreEqual(invalid,r.HasErrors,string.Join("\n",r.Diagnostics.Items));
        }

        [Test] public void LifecycleScheduleUsesScopedIdsAndDirectChildStagger()
        {
            var r=Compile(@"<view name=""Test"" id=""root""><style>
                .row { enter: fade-scale 200ms out-quad; exit: fade 120ms in-quad; enter-delay: .1; }
                </style><panel id=""list"" style=""stagger: .04""><text id=""a"" class=""row"">A</text><text id=""skip"">Skip</text><text id=""b"" class=""row"">B</text><button id=""close"" motion-action=""exit"">Close</button></panel></view>");
            Assert.IsFalse(r.HasErrors,string.Join("\n",r.Diagnostics.Items));
            var tracks=NativeLifecycle.Build(r).ToArray();Assert.AreEqual(2,tracks.Length);
            Assert.AreEqual(.1f,tracks[0].EnterDelay,.0001f);Assert.AreEqual(.14f,tracks[1].EnterDelay,.0001f);
            Assert.AreEqual(.04f,tracks[1].ExitDelay,.0001f);Assert.AreEqual(.2f,tracks[1].Enter.Duration,.0001f);
            Assert.AreEqual(.75f,NativeLifecycle.Evaluate(2,.5f),.0001f);
        }
        [Test]
        public void NativeLifecycleEasesRemainMonotoneAndBounded()
        {
            for(int ease=0;ease<=12;ease++)
            {
                Assert.AreEqual(ease,NativeLifecycle.EaseIndex(AuiSchema.Eases[ease]));
                Assert.AreEqual(0,NativeLifecycle.Evaluate(ease,0),.00001f);
                Assert.AreEqual(1,NativeLifecycle.Evaluate(ease,1),.00001f);
                float prior=0;
                for(int i=1;i<=100;i++)
                {
                    float value=NativeLifecycle.Evaluate(ease,i/100f);
                    Assert.GreaterOrEqual(value,prior-.00001f);
                    Assert.LessOrEqual(value,1.00001f);
                    prior=value;
                }
            }
            Assert.AreEqual(.875f,NativeLifecycle.Evaluate(5,.5f),.00001f);
            Assert.AreEqual(.9375f,NativeLifecycle.Evaluate(8,.5f),.00001f);
        }

        [TestCase("true",0f)]
        [TestCase("false",.24f)]
        public void NativeReducedMotionPreservesAuthoredTracksButCollapsesEffectiveTiming(string reduced,float expected)
        {
            var markup=@"<view name=""Test"" id=""root"" reduced-motion="""+reduced+@""">
                <panel id=""title"" style=""enter: fade-scale 240ms out-cubic; exit: fade 120ms in-quad; enter-delay: .1""/>
                <button id=""exit"" motion-action=""exit"">Exit</button>
                <button id=""open"" open-modal=""details"">Open</button>
                <modal id=""details"" style=""anchor: center; width: 240; height: 180; enter: fade-scale-slide 240ms out-cubic"">
                    <button id=""close"" close-modal=""details"">Close</button>
                </modal></view>";
            var r=Compile(markup);
            Assert.IsFalse(r.HasErrors,string.Join("\n",r.Diagnostics.Items));
            var track=NativeLifecycle.Build(r).Single();
            Assert.AreEqual(.24f,track.Enter.Duration,.0001f);
            Assert.AreEqual(expected,NativeLifecycle.EffectiveSeconds(track.Node,track.Enter.Duration),.0001f);
            var modal=r.Info.Modals.Single();
            NativeModal.Motion(modal,r.Styles[modal.Node.Index],true,out var seconds,out var effect,out var ease);
            Assert.AreEqual(expected,seconds,.0001f);
            Assert.AreEqual(reduced=="true"?0:3,effect);
            Assert.AreEqual(reduced=="true"?0:5,ease);
        }

        [Test]
        public void NativeReducedMotionRejectsNonBoolean()
        {
            var r=Compile(@"<view name=""Test"" reduced-motion=""sometimes""><text>Label</text></view>");
            Assert.IsTrue(r.HasErrors);
        }

        [Test]
        public void NativeLifecycleUsesAuthoredScaleAndSlideValues()
        {
            var r=Compile(@"<view name=""Test"" id=""root""><button id=""open"" open-modal=""details"">Open</button><modal id=""details"" style=""anchor: center; width: 240; height: 180; enter: fade-scale-slide 240ms out-cubic; motion-scale-factor: .8; motion-scale-origin: top-right; motion-slide-x: 32; motion-slide-y: 0""><button id=""close"" close-modal=""details"">Close</button></modal></view>");
            Assert.IsFalse(r.HasErrors,string.Join("\n",r.Diagnostics.Items));
            var style=r.Styles[r.Doc.FindById("details").Index];
            Assert.AreEqual(.8f,NativeLifecycle.ScaleFactor(style),.0001f);
            Assert.AreEqual(6,NativeLifecycle.Origin(style));
            Assert.AreEqual(32f,NativeLifecycle.SlideX(style));
            Assert.AreEqual(0f,NativeLifecycle.SlideY(style));
        }

        [Test]
        public void NativeOriginCompensationPreservesVisualPoint()
        {
            var go=new UnityEngine.GameObject("origin",typeof(UnityEngine.RectTransform));
            try
            {
                var rect=(UnityEngine.RectTransform)go.transform;
                rect.sizeDelta=new UnityEngine.Vector2(200,100);
                rect.pivot=new UnityEngine.Vector2(.5f,.5f);
                rect.localScale=new UnityEngine.Vector3(2,1,1);
                var offset=DeclarativeUGUI.Editor.LifecycleBaker.OriginOffset(rect,6,.8f);
                Assert.AreEqual(40f,offset.x,.001f);
                Assert.AreEqual(10f,offset.y,.001f);
                Assert.AreEqual(UnityEngine.Vector2.zero,DeclarativeUGUI.Editor.LifecycleBaker.OriginOffset(rect,-1,.8f));
                for(int i=0;i<AuiSchema.MotionOrigins.Length;i++)
                {
                    Assert.That(NativeLifecycle.OriginX(i),Is.InRange(0f,1f));
                    Assert.That(NativeLifecycle.OriginY(i),Is.InRange(0f,1f));
                }
            }
            finally{UnityEngine.Object.DestroyImmediate(go);}
        }

        [TestCase("enter: fade-scale 200ms linear; motion-scale-origin: top")]
        [TestCase("enter: fade-scale 200ms linear; motion-scale-factor: .05")]]
        [TestCase("enter: fade 200ms linear; motion-scale-factor: .8")]
        [TestCase("enter: fade-scale 200ms linear; motion-slide-x: 20")]
        [TestCase("enter: fade 0ms linear")]
        [TestCase("enter: slide 200ms out-quad")]
        [TestCase("enter-delay: .3")]
        [TestCase("enter: fade 200ms out-quad; exit-delay: -1")]
        public void InvalidLifecycleIsDiagnosed(string style)
        {
            var r=Compile("<view name=\"Test\" id=\"root\"><panel id=\"a\" style=\""+style+"\"/></view>");
            Assert.IsTrue(r.Diagnostics.Items.Any(d=>d.Code=="DUI026"),string.Join("\n",r.Diagnostics.Items));
        }
        [Test]
        public void BakedUsesUpstreamSolver()
        {
            var r=Compile(@"<view name=""Test"" id=""root"" backend=""baked"" width=""200"" height=""80"" style=""gap: 5; padding: 10""><panel id=""a"" style=""height: 20""/><panel id=""b"" style=""height: 20""/></view>");
            Assert.IsFalse(r.HasErrors,string.Join("\n",r.Diagnostics.Items));
            Assert.AreEqual(10,r.Layout[r.Doc.FindById("a").Index].Local.Y,.01f);
            Assert.AreEqual(35,r.Layout[r.Doc.FindById("b").Index].Local.Y,.01f);
        }
    }
}
