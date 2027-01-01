// SPDX-License-Identifier: MPL-2.0
using System.Collections;
using System.Collections.Generic;
using Unity.Profiling;
using NUnit.Framework;
using TMPro;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace Armagan.AUI.Managed.Tests
{
    public class ManagedRuntimeTests
    {
        private static AuiView CreateView(System.Action<AuiView> prepare=null)
        {
            var root = new GameObject("Managed view", typeof(RectTransform), typeof(Canvas));
            var content = new GameObject("Content", typeof(RectTransform), typeof(CanvasGroup));
            content.transform.SetParent(root.transform, false);
            var toggle = new GameObject("Toggle", typeof(RectTransform), typeof(Image), typeof(Button), typeof(AuiSignal));
            toggle.transform.SetParent(content.transform, false);
            var view = root.AddComponent<AuiView>();
            view.layoutEnabled = false;
            view.content = content;
            view.contentRect = (RectTransform)content.transform;
            view.contentGroup = content.GetComponent<CanvasGroup>();
            view.elemObjects = new[] { content, toggle };
            view.elemRects = new[] { view.contentRect, (RectTransform)toggle.transform };
            view.elemGroups = new[] { view.contentGroup, (CanvasGroup)null };
            view.elemBg = new[] { (Image)null, toggle.GetComponent<Image>() };
            view.elemBorder = new Image[2]; view.elemIcon = new Image[2];
            view.elemText = new TextMeshProUGUI[2]; view.elemSliders = new Slider[2];
            view.elemButtons = new[] { (Button)null, toggle.GetComponent<Button>() };
            view.elemBasePos = new Vector2[2]; view.elemSignal = new[] { -1, 0 };
            view.elemKey = new[] { -1, -1 }; view.elemKind = new[] { AuiView.KIND_NONE, AuiView.KIND_TOGGLE };
            view.sigElem = new[] { 1 };
            var signal = toggle.GetComponent<AuiSignal>(); signal.view = view; signal.id = 0;
            view.signals = new[] { signal };
            toggle.GetComponent<Button>().onClick.AddListener(signal._Click);
            view.showKind = AuiView.TRANS_FADE_SCALE; view.showDur = .06f; view.hideDur = .06f;
            prepare?.Invoke(view);
            view.EnsureStarted();
            return view;
        }

        [UnityTest]
        public IEnumerator ToggleAndVisibilityUseOriginalRuntime()
        {
            var view = CreateView();
            try
            {
                Assert.IsTrue(view.IsVisible());
                view.elemButtons[1].onClick.Invoke();
                Assert.IsTrue(view.GetToggle(1));
                view.SetEnabledElem(1, false);
                view.elemButtons[1].onClick.Invoke();
                Assert.IsTrue(view.GetToggle(1));
                view.Hide();
                Assert.IsFalse(view.contentGroup.blocksRaycasts);
                yield return new WaitForSeconds(.2f);
                Assert.IsFalse(view.content.activeSelf);
                view.Show();
                Assert.IsTrue(view.content.activeSelf);
                yield return new WaitForSeconds(.2f);
                Assert.AreEqual(1f, view.contentGroup.alpha, .01f);
                Assert.AreEqual(Vector3.one, view.contentRect.localScale);
                Assert.IsTrue(view.contentGroup.blocksRaycasts);
            }
            finally { Object.Destroy(view.gameObject); }
        }

        [UnityTest]
        public IEnumerator ProceduralMarkTracksSelectionEvenWithoutStateRules()
        {
            var view=CreateView();
            try
            {
                var mark=new GameObject("Mark",typeof(RectTransform),typeof(Image)).GetComponent<Image>();
                mark.transform.SetParent(view.elemObjects[1].transform,false);
                mark.enabled=false;
                view.elemSelectionMark=new Image[]{null,mark};
                view.elemButtons[1].onClick.Invoke();
                Assert.IsTrue(view.GetToggle(1));Assert.IsTrue(mark.enabled);
                view.SetEnabledElem(1,false);
                view.elemButtons[1].onClick.Invoke();
                Assert.IsTrue(view.GetToggle(1));Assert.IsTrue(mark.enabled);
                view.SetToggle(1,false);
                Assert.IsFalse(mark.enabled);
                view.SetToggle(1,true);
                Assert.IsTrue(mark.enabled);
                view.SetEnabledElem(1,true);
                view.elemButtons[1].onClick.Invoke();
                Assert.IsFalse(view.GetToggle(1));Assert.IsFalse(mark.enabled);
                yield return null;
            }
            finally { Object.Destroy(view.gameObject); }
        }

        [UnityTest]
        public IEnumerator ProceduralStateCascadeUsesLastMatchingDeclarationAndRestoresBaseline()
        {
            var view=CreateView(v=>
            {
                v.elemProcedural=new[]{false,true};
                v.elemTag=new[]{-1,0};v.elemNode=new[]{0,1};
                v.elemSubtreeEnd=new[]{2,2};v.elemClass0=new int[2];v.elemClass1=new int[2];
                v.inheritedProps=new int[0];
                // Normal, two selected declarations, disabled, and a legacy hover border.
                v.ruleTag=new[]{0,0,0,0,0};v.ruleClass=new[]{-1,-1,-1,-1,-1};v.ruleNode=new[]{-1,-1,-1,-1,-1};
                v.ruleState=new[]{AuiView.STATE_NORMAL,AuiView.STATE_SELECTED,AuiView.STATE_SELECTED,AuiView.STATE_DISABLED,AuiView.STATE_HOVER};
                v.ruleDeclStart=new[]{0,1,2,3,4};v.ruleDeclCount=new[]{1,1,1,1,1};
                v.declProp=new[]{AuiView.PROP_BG,AuiView.PROP_BG,AuiView.PROP_BG,AuiView.PROP_BG,AuiView.PROP_BORDER};
                v.declRef=new[]{-1,-1,-1,-1,-1};
                v.declValue=new[]{(Vector4)Color.red,(Vector4)Color.green,(Vector4)Color.blue,(Vector4)Color.gray,(Vector4)Color.white};
                v.bucketStart=new[]{0};v.bucketCount=new[]{5};v.bucketRules=new[]{0,1,2,3,4};
            });
            try
            {
                var image=view.elemBg[1];
                Assert.AreEqual(Color.red,image.color);
                view.SetToggle(1,true);
                Assert.AreEqual(Color.blue,image.color,"Last matching state declaration wins.");
                view.SetEnabledElem(1,false);
                Assert.AreEqual(Color.gray,image.color);
                view.SetEnabledElem(1,true);
                Assert.AreEqual(Color.blue,image.color,"Disabled must not forget selection.");
                view.SetToggle(1,false);
                Assert.AreEqual(Color.red,image.color,"No state leaves the normal tint.");
                yield return null;
            }
            finally { Object.Destroy(view.gameObject); }
        }

        private static T StyleField<T>(AuiView v,string field)
        {
            return (T)typeof(AuiView).GetField(field,System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic).GetValue(v);
        }

        [UnityTest]
        public IEnumerator RuntimeStyleStorageIsLazyAndSparse()
        {
            var v=CreateView(ConfigureStateCascade);
            try
            {
                v.SetReducedMotion(true);
                Assert.IsNull(StyleField<int[]>(v,"_ovHead"));
                Assert.IsNull(StyleField<int[]>(v,"_starEff"));
                Assert.IsNull(StyleField<System.Array>(v,"_chan"));
                CollectionAssert.AreEqual(new[]{0,0,2},StyleField<int[]>(v,"_stateRuleStart"));
                Assert.AreEqual(2,StyleField<int[]>(v,"_stateRules").Length);
                v.SetClasses(1,"interactive");
                v.SetClassSlot(1,0,"unrelated");
                Assert.IsNull(StyleField<int[]>(v,"_starEff"));
                // The numerical star API remains compatible even when no
                // utility was declared; regular class slots keep their masks.
                int utility=AuiView.STAR_BASE+255;
                v.AddClass(1,utility);Assert.IsTrue(v.HasClass(1,utility));
                v.RemoveClass(1,utility);Assert.IsFalse(v.HasClass(1,utility));
                Assert.IsTrue(v.HasClassNamed(1,"unrelated"));
                v.SetStyleBindingC(1,AuiView.PROP_BG,0,Color.blue);
                v.SetStyleBindingF(1,AuiView.PROP_OPACITY,0,.75f);
                v.SetStyleBindingF(1,AuiView.PROP_OFFSET,0,8);
                v.SetStyleBindingF(1,AuiView.PROP_OFFSET,1,9);
                Assert.AreEqual(3,StyleField<int>(v,"_ovUsed"));
                v.SetStyleBindingC(1,AuiView.PROP_BG,0,Color.blue);
                Assert.AreEqual(3,StyleField<int>(v,"_ovUsed"));
                // Force storage growth without relying on geometry setters
                // on this native fixture. Each raw property gets one slot.
                foreach(int prop in new[]{AuiView.PROP_FILL_BG,AuiView.PROP_THUMB_BG,AuiView.PROP_BOX_BG,AuiView.PROP_MARK_BG,AuiView.PROP_POPUP_BG})
                    v.SetStyleBindingC(1,prop,0,Color.white);
                Assert.AreEqual(8,StyleField<int>(v,"_ovUsed"));
                Assert.AreEqual(16,StyleField<Vector4[]>(v,"_ovRaw").Length);
                v.RemoveClassNamed(1,"unrelated");
                Assert.AreEqual(Color.blue,v.elemBg[1].color);
                Assert.AreEqual(.75f,v.elemGroups[1].alpha,.00001f);
                Assert.AreEqual(v.elemBasePos[1]+new Vector2(8,-9),v.elemRects[1].anchoredPosition);
                v.SetBackgroundColor(1,Color.red);
                v.SetStyleBindingC(1,AuiView.PROP_BG,0,Color.blue);
                Assert.AreEqual(Color.blue,v.elemBg[1].color);
                Assert.AreEqual(8,StyleField<int>(v,"_ovUsed"));
                yield return null;
            }
            finally{Object.Destroy(v.gameObject);}
        }

        [UnityTest]
        public IEnumerator SparseBoxBindingsPreserveRawComponentsAcrossReResolution()
        {
            var v=CreateBakedLayoutView(false,ConfigureStateCascade);
            try
            {
                v.SetReducedMotion(true);
                // String and float setters share raw edge storage. Equal
                // expanded values must still preserve the number of edges.
                v.SetStyleBindingS(1,AuiView.PROP_PADDING,0,"4");
                CollectionAssert.AreEqual(new[]{4f,4f,4f,4f},new[]{v.layPad[4],v.layPad[5],v.layPad[6],v.layPad[7]});
                v.SetStyleBindingF(1,AuiView.PROP_PADDING,1,4);
                v.SetStyleBindingS(1,AuiView.PROP_PADDING,2,"7");
                v.SetStyleBindingF(1,AuiView.PROP_PADDING,3,9);
                v.AddClassNamed(1,"unrelated");
                CollectionAssert.AreEqual(new[]{4f,4f,7f,9f},new[]{v.layPad[4],v.layPad[5],v.layPad[6],v.layPad[7]});
                Assert.AreEqual(1,StyleField<int>(v,"_ovUsed"));
                v.SetStyleBindingS(1,AuiView.PROP_WIDTH,0,"50%");
                Assert.AreEqual(2,StyleField<int>(v,"_ovUsed"));
                Assert.AreEqual(AuiView.SIZE_PCT,v.laySizeKind[6+AuiView.SZ_W]);
                Assert.AreEqual(50f,v.laySizeVal[6+AuiView.SZ_W]);
                v.SetStyleBindingS(1,AuiView.PROP_HEIGHT,0,"not a length");
                Assert.AreEqual(2,StyleField<int>(v,"_ovUsed"),"Rejected values allocate no slot.");
                yield return null;
            }
            finally{Object.Destroy(v.gameObject);}
        }

        private static AuiView CreateThemeView()
        {
            return CreateView(v=>
            {
                v.elemGroups[1]=v.elemObjects[1].AddComponent<CanvasGroup>();
                v.elemTag=new[]{-1,0};v.elemNode=new[]{0,1};
                v.elemSubtreeEnd=new[]{2,2};v.elemClass0=new int[2];v.elemClass1=new int[2];
                v.inheritedProps=new int[0];
                v.ruleTag=new[]{0,0,0};v.ruleClass=new[]{-1,-1,-1};v.ruleNode=new[]{-1,-1,-1};
                v.ruleState=new[]{AuiView.STATE_NORMAL,AuiView.STATE_SELECTED,AuiView.STATE_HOVER};
                v.ruleDeclStart=new[]{0,2,3};v.ruleDeclCount=new[]{2,1,1};
                v.declProp=new[]{AuiView.PROP_BG,AuiView.PROP_OPACITY,AuiView.PROP_BG,AuiView.PROP_BG};
                v.declRef=new[]{-1,-1,-1,-1};
                v.declValue=new[]{(Vector4)Color.red,new Vector4(.8f,0,0,0),(Vector4)Color.blue,(Vector4)Color.green};
                v.declTemplate=new[]{"var(--alias)","var(--missing, var(--alpha))","var(--selected)",null};
                // Span two dirty-mask words, including bit 31, with names
                // not referenced by any declaration between the live ones.
                v.varNames=new string[35];v.varValues=new string[35];
                for(int i=0;i<v.varNames.Length;i++){v.varNames[i]="--unused"+i;v.varValues[i]="0";}
                v.varNames[0]="--alias";v.varValues[0]="var(--base)";
                v.varNames[1]="--base";v.varValues[1]="red";
                v.varNames[2]="--alternative";v.varValues[2]="#00FF00";
                v.varNames[31]="--alpha";v.varValues[31]=".8";
                v.varNames[34]="--selected";v.varValues[34]="#0000FF";
                v.bucketStart=new[]{0};v.bucketCount=new[]{3};v.bucketRules=new[]{0,1,2};
            });
        }

        [UnityTest]
        public IEnumerator ThemeAliasesFallbacksAndExactValuesTrackTheirCurrentDependencies()
        {
            var v=CreateThemeView();
            try
            {
                v.SetReducedMotion(true);
                var image=v.elemBg[1];var group=v.elemGroups[1];
                v.SetStyleVariable("base","#FF8800");
                v.SetStyleVariable("alpha",".65");
                v.FlushStyleVariables();
                Assert.AreEqual(new Color(1f,136f/255f,0f,1f),image.color);
                Assert.AreEqual(.65f,group.alpha,.00001f);
                v.SetStyleVariable("alias","var(--alternative)");v.FlushStyleVariables();
                Assert.AreEqual(Color.green,image.color);
                v.SetStyleVariable("base","#0000FF");v.FlushStyleVariables();
                Assert.AreEqual(Color.green,image.color,"Old alias dependency must no longer apply.");
                v.SetStyleVariable("alternative","#FF0000");v.FlushStyleVariables();
                Assert.AreEqual(Color.red,image.color);
                // Switch to a new dependency with the same encoded value.
                v.SetStyleVariable("alias","var(--base, #FF0000)");
                v.SetStyleVariable("base","#FF0000");v.FlushStyleVariables();
                Assert.AreEqual(Color.red,image.color);
                v.SetStyleVariable("base","#FFFFFF");v.FlushStyleVariables();
                Assert.AreEqual(Color.white,image.color);
                v.SetStyleVariable("alpha",".650001");v.FlushStyleVariables();
                Assert.AreEqual(.650001f,group.alpha,1e-7f);
                v.SetStyleVariable("unused15","anything");v.FlushStyleVariables();
                Assert.AreEqual(Color.white,image.color);
                Assert.AreEqual(.650001f,group.alpha,1e-7f);
                yield return null;
            }
            finally{Object.Destroy(v.gameObject);}
        }

        [UnityTest]
        public IEnumerator ThemeUpdatesOnlyWinningStateAndKeepsHiddenNormalValue()
        {
            var v=CreateThemeView();
            try
            {
                v.SetReducedMotion(true);
                var image=v.elemBg[1];
                v.SetSelected(0,true);
                Assert.AreEqual(Color.blue,image.color);
                // An unrelated normal opacity update must not repaint the
                // state tint. The intentionally written color is a sentinel.
                image.color=Color.magenta;
                v.SetStyleVariable("alpha",".5");v.FlushStyleVariables();
                Assert.AreEqual(Color.magenta,image.color);
                v.SetStyleVariable("base","#FFFFFF");v.FlushStyleVariables();
                Assert.AreEqual(Color.magenta,image.color,"Masked normal target must not repaint.");
                v.SetStyleVariable("selected","#FFFF00");v.FlushStyleVariables();
                Assert.AreEqual(Color.yellow,image.color);
                v.SetSelected(0,false);
                Assert.AreEqual(Color.white,image.color,"The normal target must still update underneath the state.");
                v.SetStyleVariable("selected","#00FFFF");v.FlushStyleVariables();
                Assert.AreEqual(Color.white,image.color,"Non-winning state change must not repaint.");
                v.SetSelected(0,true);
                Assert.AreEqual(Color.cyan,image.color);
                yield return null;
            }
            finally{Object.Destroy(v.gameObject);}
        }

        private static int LayoutPassCount(AuiView view)
        {
            return (int)typeof(AuiView).GetField("_solveCount",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic).GetValue(view);
        }

        private static void ConfigureStateCascade(AuiView v)
        {
            v.elemGroups[1]=v.elemObjects[1].AddComponent<CanvasGroup>();
            v.elemTag=new[]{-1,0};v.elemNode=new[]{0,1};
            v.elemSubtreeEnd=new[]{2,2};v.elemClass0=new[]{0,1};v.elemClass1=new int[2];
            v.classNames=new[]{"interactive","unrelated"};v.inheritedProps=new int[0];
            v.ruleTag=new[]{0,0,0};v.ruleClass=new[]{-1,0,0};v.ruleNode=new[]{-1,-1,-1};
            v.ruleState=new[]{AuiView.STATE_NORMAL,AuiView.STATE_HOVER,AuiView.STATE_PRESSED};
            v.ruleDeclStart=new[]{0,3,6};v.ruleDeclCount=new[]{3,3,3};
            v.declProp=new[]{AuiView.PROP_BG,AuiView.PROP_OPACITY,AuiView.PROP_OFFSET,
                AuiView.PROP_BG,AuiView.PROP_OPACITY,AuiView.PROP_OFFSET,
                AuiView.PROP_BG,AuiView.PROP_OPACITY,AuiView.PROP_OFFSET};
            v.declRef=new[]{-1,-1,-1,-1,-1,-1,-1,-1,-1};
            v.declValue=new[]{(Vector4)Color.red,new Vector4(1,0,0,0),new Vector4(2,3,0,0),
                (Vector4)Color.blue,new Vector4(.8f,0,0,0),new Vector4(4,5,0,0),
                (Vector4)Color.green,new Vector4(.8f,0,0,0),new Vector4(6,7,0,0)};
            v.bucketStart=new[]{0};v.bucketCount=new[]{3};v.bucketRules=new[]{0,1,2};
        }

        [UnityTest]
        public IEnumerator StateCascadeRestoresRemovedRulesAndSkipsUnchangedTargets()
        {
            var v=CreateView(ConfigureStateCascade);
            try
            {
                v.SetReducedMotion(true);
                var image=v.elemBg[1];var group=v.elemGroups[1];var sig=v.signals[0];
                sig._Enter();Assert.AreEqual(Color.blue,image.color);Assert.AreEqual(.8f,group.alpha,.00001f);
                // A sentinel on an unchanged channel detects redundant paints.
                group.alpha=.42f;
                sig._Down();Assert.AreEqual(Color.green,image.color);
                Assert.AreEqual(.42f,group.alpha,.00001f,"Hover and press share the same opacity target.");
                image.color=Color.magenta;
                sig._Down();
                v.SetEnabled(0,true);v.SetSelected(0,false);
                Assert.AreEqual(Color.magenta,image.color,"Stable pointer/control writes do not repaint.");
                v.AddClassNamed(1,"unrelated");
                Assert.AreEqual(Color.magenta,image.color,"Unrelated class change preserves the state target.");
                v.RemoveClassNamed(1,"interactive");
                Assert.AreEqual(Color.red,image.color,"Removing the final state rule restores the normal tint.");
                Assert.AreEqual(1f,group.alpha,.00001f);
                v.AddClassNamed(1,"interactive");
                Assert.AreEqual(Color.green,image.color,"Pointer state is retained when classes change.");
                v.SetBackgroundColor(1,Color.yellow);
                Assert.AreEqual(Color.yellow,image.color);
                sig._Up();
                Assert.AreEqual(Color.blue,image.color,"Direct write relinquishes the channel on a state update.");
                sig._Exit();
                // The direct value is the current normal baseline until a class change.
                Assert.AreEqual(Color.yellow,image.color);
                v.RemoveClassNamed(1,"unrelated");
                Assert.AreEqual(Color.red,image.color);
                yield return null;
            }
            finally{Object.Destroy(v.gameObject);}
        }

        [UnityTest]
        public IEnumerator LayoutRetargetsOffsetWithoutRepaintingUnchangedStateChannels()
        {
            var v=CreateBakedLayoutView(false,ConfigureStateCascade);
            try
            {
                v.SetReducedMotion(true);
                yield return null;yield return null;
                v.SetPosition(1,10,15,float.NaN,float.NaN);
                v.RelayoutNow();
                Assert.AreEqual(v.elemBasePos[1]+new Vector2(2,-3),v.elemRects[1].anchoredPosition);
                v.signals[0]._Enter();
                Assert.AreEqual(v.elemBasePos[1]+new Vector2(4,-5),v.elemRects[1].anchoredPosition);
                v.elemBg[1].color=Color.magenta;
                v.SetPosition(1,30,25,float.NaN,float.NaN);
                v.RelayoutNow();
                Assert.AreEqual(v.elemBasePos[1]+new Vector2(4,-5),v.elemRects[1].anchoredPosition);
                Assert.AreEqual(Color.magenta,v.elemBg[1].color);
                v.signals[0]._Exit();
                Assert.AreEqual(v.elemBasePos[1]+new Vector2(2,-3),v.elemRects[1].anchoredPosition);
                v.RemoveClassNamed(1,"interactive");
                v.SetPosition(1,40,20,float.NaN,float.NaN);v.RelayoutNow();
                Assert.AreEqual(v.elemBasePos[1]+new Vector2(2,-3),v.elemRects[1].anchoredPosition);
            }
            finally{Object.Destroy(v.gameObject);}
        }

        private static AuiView CreateBakedLayoutView(bool repeat,System.Action<AuiView> prepare=null)
        {
            return CreateView(v=>
            {
                v.layoutEnabled=true;
                v.layRootW=200;v.layRootH=100;
                v.layParent=new[]{-1,0};v.layFirstChild=new[]{1,-1};v.layNextSibling=new[]{-1,-1};
                v.layKind=new[]{AuiView.LK_CONTAINER,AuiView.LK_LEAF};
                v.layFlags=new int[2];v.layJustify=new int[2];v.layAlign=new int[2];
                v.layAnchor=new int[2];v.layRepeat=new[]{-1,-1};
                v.laySizeKind=new int[12];v.laySizeVal=new float[12];
                v.layEdgeKind=new int[8];v.layEdgeVal=new float[8];
                v.layGrow=new float[2];v.layGap=new float[2];v.layPad=new float[8];v.layMargin=new float[8];
                v.layIntrinsicW=new[]{200f,20f};v.layIntrinsicH=new[]{100f,10f};
                v.layLangW=new[]{200f,20f};v.layLangH=new[]{100f,10f};
                v.layContentW=new float[2];v.layContentH=new float[2];
                v.elemSubtreeEnd=new[]{2,2};
                if(repeat){v.repeatFirst=new[]{1};v.repeatStride=new[]{1};v.repeatMax=new[]{1};}
                prepare?.Invoke(v);
            });
        }

        [UnityTest]
        public IEnumerator RepeatRefreshKeepsGeometryCleanAndRetiresOnlyTransientState()
        {
            var view=CreateBakedLayoutView(true);
            try
            {
                yield return null;yield return null;
                int initial=LayoutPassCount(view);
                int signal=view.elemSignal[1];
                var row=view.elemObjects[1];
                view.SetToggle(1,true);
                view.signals[signal]._Enter();view.signals[signal]._Down();
                var hover=(bool[])typeof(AuiView).GetField("_hover",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic).GetValue(view);
                var press=(bool[])typeof(AuiView).GetField("_press",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic).GetValue(view);
                for(int i=0;i<120;i++)view.SetRepeatCount(0,1);
                yield return null;yield return null;
                Assert.AreEqual(initial,LayoutPassCount(view));
                Assert.IsTrue(hover[signal]);Assert.IsTrue(press[signal]);
                view.InvalidateRepeatRows(0,1,1);
                Assert.IsTrue(press[signal]);
                view.InvalidateRepeatRows(0,0,1);
                Assert.IsFalse(hover[signal]);Assert.IsFalse(press[signal]);
                Assert.IsTrue(view.GetToggle(1));Assert.IsTrue(view.IsSelected(signal));
                Assert.AreEqual(0,view.RepeatDataIndex(0,0));
                yield return null;yield return null;
                Assert.AreEqual(initial,LayoutPassCount(view));
                row.SetActive(false);view.SetRepeatCount(0,1);
                Assert.IsTrue(row.activeSelf);
                yield return null;yield return null;
                Assert.AreEqual(initial+1,LayoutPassCount(view));
                view.SetRepeatCount(0,0);
                Assert.IsFalse(row.activeSelf);Assert.AreEqual(-1,view.RepeatDataIndex(0,0));
                yield return null;yield return null;
                Assert.AreEqual(initial+2,LayoutPassCount(view));
                for(int i=0;i<120;i++)view.SetRepeatCount(0,0);
                yield return null;yield return null;
                Assert.AreEqual(initial+2,LayoutPassCount(view));
                view.SetRepeatPage(0,4,3);
                Assert.IsTrue(row.activeSelf);Assert.AreEqual(3,view.RepeatDataIndex(0,0));
                yield return null;yield return null;
                Assert.AreEqual(initial+3,LayoutPassCount(view));
                view.signals[signal]._Enter();
                view.SetRepeatPage(0,4,3);
                Assert.IsTrue(hover[signal]);
                view.SetRepeatPage(0,4,2);
                Assert.IsFalse(hover[signal]);
                Assert.AreEqual(2,view.RepeatDataIndex(0,0));
                Assert.AreSame(row,view.elemObjects[1]);
            }
            finally{Object.Destroy(view.gameObject);}
        }

        [UnityTest]
        public IEnumerator LayoutWakeCoalescesAndRespectsManualBatching()
        {
            var view=CreateBakedLayoutView(false);
            try
            {
                yield return null;yield return null;
                int initial=LayoutPassCount(view);
                view.SetSize(1,40,15);
                view.RelayoutNow();
                Assert.AreEqual(initial+1,LayoutPassCount(view));
                // The original scheduled event still exists after the immediate
                // solve. Disable auto-layout while it is pending.
                view.SetAutoRelayout(false);
                view.SetSize(1,60,25);
                view._AuiWake();view._AuiWake();
                yield return null;yield return null;
                Assert.AreEqual(initial+1,LayoutPassCount(view),"Pending wake must respect manual batching.");
                Assert.AreEqual(40,view.LayoutW(1),.01f);
                view.SetAutoRelayout(true);
                Assert.AreEqual(initial+2,LayoutPassCount(view));
                Assert.AreEqual(60,view.LayoutW(1),.01f);
                for(int i=0;i<20;i++)view.SetSize(1,60,25);
                yield return null;yield return null;
                Assert.AreEqual(initial+2,LayoutPassCount(view),"Identical size inputs must not solve.");
                view.SetPosition(1,4,6,float.NaN,float.NaN);
                view.SetSize(1,70,25);
                view._AuiWake();view._AuiWake();
                yield return null;yield return null;
                Assert.AreEqual(initial+3,LayoutPassCount(view));
                Assert.AreEqual(70,view.LayoutW(1),.01f);
                Assert.AreEqual(4,view.LayoutX(1),.01f);
                Assert.AreEqual(6,view.LayoutY(1),.01f);
                for(int i=0;i<20;i++)view.SetPosition(1,4,6,float.NaN,float.NaN);
                yield return null;yield return null;
                Assert.AreEqual(initial+3,LayoutPassCount(view),"Identical absolute edges must not solve.");
                view.SetPosition(1,float.NaN,6,8,float.NaN);
                view.SetSize(1,float.NaN,25);
                yield return null;yield return null;
                Assert.AreEqual(initial+4,LayoutPassCount(view));
                Assert.AreEqual(AuiView.SIZE_UNSET,view.layEdgeKind[4+AuiView.EDGE_LEFT]);
                Assert.AreEqual(AuiView.SIZE_UNSET,view.laySizeKind[6+AuiView.SZ_W]);
            }
            finally{Object.Destroy(view.gameObject);}
        }

        [UnityTest]
        public IEnumerator StableBoundStyleWritesAvoidCascadeButRestoreDirectOverride()
        {
            var view=CreateView(v=>
            {
                v.elemTag=new[]{-1,0};v.elemNode=new[]{0,1};
                v.elemSubtreeEnd=new[]{2,2};v.elemClass0=new int[2];v.elemClass1=new int[2];
                v.inheritedProps=new int[0];
                v.ruleTag=new[]{0};v.ruleClass=new[]{-1};v.ruleNode=new[]{-1};
                v.ruleState=new[]{AuiView.STATE_NORMAL};
                v.ruleDeclStart=new[]{0};v.ruleDeclCount=new[]{1};
                v.declProp=new[]{AuiView.PROP_BG};v.declRef=new[]{-1};
                v.declValue=new[]{(Vector4)Color.red};
                v.bucketStart=new[]{0};v.bucketCount=new[]{1};v.bucketRules=new[]{0};
                v.elemGroups[1]=v.elemObjects[1].AddComponent<CanvasGroup>();
                v.tagNames=new[]{"button"};v.classNames=new[]{"test"};
                v.starNames=new[]{"*p-4"};v.elemClass0[1]=1;
                v.idNames=new[]{"button","testId"};v.idElem=new[]{0,1};
            });
            try
            {
                view.SetReducedMotion(true);
                var image=view.elemBg[1];
                view.SetStyleBindingC(1,AuiView.PROP_BG,0,Color.blue);
                Assert.AreEqual(Color.blue,image.color);
                // A direct write to a different property survives an identical
                // binding repaint; an actual cascade change may replace it.
                view.SetOpacity(1,.7f);
                view.SetStyleBindingC(1,AuiView.PROP_BG,0,Color.blue);
                var group=view.elemGroups[1];
                Assert.AreEqual(.7f,group.alpha,.001f);
                // A direct write to the bound property invalidates the no-op.
                view.SetBackgroundColor(1,Color.green);
                Assert.AreEqual(Color.green,image.color);
                view.SetStyleBindingC(1,AuiView.PROP_BG,0,Color.blue);
                Assert.AreEqual(Color.blue,image.color);
                var close=new Color(0,0,1f,.999999f);
                view.SetStyleBindingC(1,AuiView.PROP_BG,0,close);
                Assert.AreEqual(close.a,image.color.a,1e-7f);
                Assert.AreEqual(1,view.GetElement("button"));
                Assert.AreEqual(0,view.GetElement("#button"));
                Assert.AreEqual(1,view.GetElement("testId"));
                Assert.AreEqual(1,view.GetElement(".test"));
                Assert.AreEqual(view.GetElements(".test")[0],view.GetElement(".test"));
                view.RemoveClassNamed(1,"test");
                Assert.AreEqual(-1,view.GetElement(".test"));
                view.AddClassNamed(1,"test");
                Assert.AreEqual(1,view.GetElement(".test"));
                Assert.AreEqual(-1,view.GetElement(".*p-4"));
                Assert.AreEqual(-1,view.GetElement("unknown"));
                yield return null;
            }
            finally{Object.Destroy(view.gameObject);}
        }

        [UnityTest]
        public IEnumerator DelayedDispatchKeepsOrderWhenCallbacksCancelAndEnqueue()
        {
            var a=new GameObject("Scheduler A").AddComponent<AuiSignal>();
            var b=new GameObject("Scheduler B").AddComponent<AuiSignal>();
            var c=new GameObject("Scheduler C").AddComponent<AuiSignal>();
            var calls=new List<string>();
            int firstFrame=-1,nextFrame=-1;
            try
            {
                b.gameObject.SetActive(false);
                // The older, not-yet-due entry must not block due events.
                AuiManagedScheduler.Frames(a,()=>calls.Add("future"),30);
                AuiManagedScheduler.Frames(a,()=>
                {
                    firstFrame=Time.frameCount;
                    calls.Add("first");
                    AuiManagedScheduler.Cancel(b);
                    AuiManagedScheduler.Frames(b,()=>{nextFrame=Time.frameCount;calls.Add("next");},1);
                },1);
                AuiManagedScheduler.Frames(b,()=>calls.Add("cancelled"),1);
                AuiManagedScheduler.Frames(c,()=>calls.Add("second"),1);
                AuiManagedScheduler.Frames(a,()=>calls.Add("third"),1);
                for(int i=0;i<10&&nextFrame<0;i++)yield return null;
                CollectionAssert.AreEqual(new[]{"first","second","third","next"},calls);
                Assert.Greater(nextFrame,firstFrame,"Enqueued work must not run in the dispatching frame.");
                AuiManagedScheduler.Cancel(a);
                AuiManagedScheduler.Seconds(c,()=>calls.Add("seconds"),0);
                for(int i=0;i<10&&calls.Count<5;i++)yield return null;
                CollectionAssert.AreEqual(new[]{"first","second","third","next","seconds"},calls);
            }
            finally
            {
                AuiManagedScheduler.Cancel(a);AuiManagedScheduler.Cancel(b);AuiManagedScheduler.Cancel(c);
                Object.Destroy(a.gameObject);Object.Destroy(b.gameObject);Object.Destroy(c.gameObject);
            }
        }

        [UnityTest]
        public IEnumerator DelayedBurstDoesNotDropOrDuplicateCallbacks()
        {
            var owner=new GameObject("Scheduler burst").AddComponent<AuiSignal>();
            var calls=new List<int>(256);
            try
            {
                for(int i=0;i<256;i++)
                {
                    int index=i;
                    AuiManagedScheduler.Frames(owner,()=>calls.Add(index),1);
                }
                for(int i=0;i<10&&calls.Count<256;i++)yield return null;
                Assert.AreEqual(256,calls.Count);
                for(int i=0;i<256;i++)Assert.AreEqual(i,calls[i]);
                yield return null;yield return null;
                Assert.AreEqual(256,calls.Count);
            }
            finally{AuiManagedScheduler.Cancel(owner);Object.Destroy(owner.gameObject);}
        }

        // A deliberately isolated workload: no UI/animation, only scheduler
        // dispatch. Reuse callbacks so the measurement isn't dominated by
        // delegate creation in the benchmark itself.
        [UnityTest, Explicit("Record CPU Timeline and GC.Alloc in Unity Profiler.")]
        public IEnumerator SchedulerScalingTrace()
        {
            foreach(int count in new[]{1,10,50,200})
            {
                var owners=new AuiSignal[count];
                int calls=0;
                System.Action callback=()=>calls++;
                var enqueueMarker=new ProfilerMarker("DuGUI.Trace.Scheduler.Enqueue."+count);
                try
                {
                    for(int i=0;i<count;i++)owners[i]=new GameObject("Scheduler probe").AddComponent<AuiSignal>();
                    for(int frame=0;frame<150;frame++)
                    {
                        using(enqueueMarker.Auto())
                            for(int i=0;i<count;i++)AuiManagedScheduler.Frames(owners[i],callback,1);
                        yield return null;
                    }
                    for(int i=0;i<10&&calls<count*150;i++)yield return null;
                    Assert.AreEqual(count*150,calls);
                }
                finally
                {
                    foreach(var owner in owners)
                        if(owner!=null){AuiManagedScheduler.Cancel(owner);Object.Destroy(owner.gameObject);}
                }
                yield return null;
            }
        }

        [UnityTest]
        public IEnumerator DelayedEventCanReachInactiveChild()
        {
            var view = CreateView();
            int calls = 0;
            try
            {
                view.gameObject.SetActive(false);
                AuiManagedScheduler.Frames(view, () => calls++, 1);
                Assert.AreEqual(0, calls);
                for (int i = 0; i < 5 && calls == 0; i++) yield return null;
                Assert.AreEqual(1, calls);
                AuiManagedScheduler.Frames(view, () => calls++, 1);
                AuiManagedScheduler.Cancel(view);
                yield return null; yield return null;
                Assert.AreEqual(1, calls);
            }
            finally { Object.Destroy(view.gameObject); }
        }
    }
}
