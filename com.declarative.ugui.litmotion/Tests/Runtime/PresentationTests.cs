// SPDX-License-Identifier: MPL-2.0
using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;
using UnityEngine.EventSystems;

namespace DeclarativeUGUI.LitMotionBackend.Tests
{
    public sealed class PresentationTests
    {
        [Test] public void SpatialNavigationUsesLiveGeometrySkipsDisabledAndWraps()
        {
            var root=new GameObject("Focus scope",typeof(RectTransform));
            root.transform.localScale=Vector3.one*.002f;root.transform.localRotation=Quaternion.Euler(0,32,18);
            Button Item(string name,float x,float y)
            {
                var button=new GameObject(name,typeof(RectTransform),typeof(Button)).GetComponent<Button>();
                var rect=(RectTransform)button.transform;rect.SetParent(root.transform,false);
                rect.anchorMin=rect.anchorMax=rect.pivot=Vector2.one*.5f;rect.anchoredPosition=new Vector2(x,y);
                return button;
            }
            var a=Item("A",-80,40);var b=Item("B",80,40);
            var c=Item("C",-80,-40);var d=Item("D",80,-40);
            Selectable[] items={a,b,c,d};
            try
            {
                Assert.AreSame(b,AuiLitFocusRelay.Next(a,root.transform,items,MoveDirection.Right));
                b.interactable=false;
                Assert.AreSame(d,AuiLitFocusRelay.Next(a,root.transform,items,MoveDirection.Right));
                Assert.AreSame(c,AuiLitFocusRelay.Next(d,root.transform,items,MoveDirection.Right));
                b.interactable=true;
                ((RectTransform)b.transform).anchoredPosition=new Vector2(-80,120);
                Assert.AreSame(b,AuiLitFocusRelay.Next(a,root.transform,items,MoveDirection.Up));
                b.gameObject.SetActive(false);
                Assert.AreSame(c,AuiLitFocusRelay.Next(a,root.transform,items,MoveDirection.Up));
            }
            finally{Object.DestroyImmediate(root);}
        }

        [Test] public void ScopedCancelPreservesNonDismissableAndNestedModalGates()
        {
            var previous=EventSystem.current;
            var eventObject=new GameObject("Focus events",typeof(EventSystem));
            var events=eventObject.GetComponent<EventSystem>();EventSystem.current=events;
            var root=new GameObject("Scope",typeof(RectTransform));root.SetActive(false);
            CanvasGroup Part(string name)
            {
                var g=new GameObject(name,typeof(RectTransform),typeof(CanvasGroup)).GetComponent<CanvasGroup>();
                g.transform.SetParent(root.transform,false);return g;
            }
            Button Control(string name,Transform parent,AuiLitModal owner=null)
            {
                var b=new GameObject(name,typeof(RectTransform),typeof(Button)).GetComponent<Button>();
                b.transform.SetParent(parent,false);
                if(owner!=null)
                {
                    var nav=b.navigation;nav.mode=Navigation.Mode.Explicit;b.navigation=nav;
                    var relay=b.gameObject.AddComponent<AuiLitFocusRelay>();relay.modal=owner;relay.control=b;
                }
                return b;
            }
            AuiLitModal Driver(string name,CanvasGroup parent,CanvasGroup[] gates)
            {
                var d=root.AddComponent<AuiLitModal>();d.cascade=true;
                d.dialog=Part(name);d.backdrop=Part(name+" shield");d.parentDialog=parent;
                d.underlying=gates;d.underlyingInteractable=new bool[gates.Length];d.underlyingRaycasts=new bool[gates.Length];
                d.enterDuration=d.exitDuration=0;return d;
            }
            var body=Part("Body");var open=Control("Open",body.transform);var fallback=Control("Fallback",body.transform);
            var outer=Driver("Outer",null,new[]{body});
            var childOpen=Control("Child opener",outer.dialog.transform,outer);
            var outerClose=Control("Outer close",outer.dialog.transform,outer);
            outer.initialFocus=childOpen;
            var inner=Driver("Inner",outer.dialog,new[]{outer.dialog,outer.backdrop});
            var innerClose=Control("Inner close",inner.dialog.transform,inner);
            inner.dismissable=false;inner.initialFocus=innerClose;
            try
            {
                root.SetActive(true);events.SetSelectedGameObject(open.gameObject);
                outer.OpenFrom(open.gameObject);Assert.AreSame(childOpen.gameObject,events.currentSelectedGameObject);
                inner.OpenFrom(childOpen.gameObject);Assert.AreSame(innerClose.gameObject,events.currentSelectedGameObject);
                Assert.IsFalse(outer.CancelFrom(childOpen.gameObject));
                var cancel=new BaseEventData(events);ExecuteEvents.Execute(innerClose.gameObject,cancel,ExecuteEvents.cancelHandler);
                Assert.IsFalse(cancel.used);Assert.IsTrue(inner.dialog.gameObject.activeSelf);
                inner.dismissable=true;cancel=new BaseEventData(events);ExecuteEvents.Execute(innerClose.gameObject,cancel,ExecuteEvents.cancelHandler);
                Assert.IsTrue(cancel.used);Assert.IsFalse(inner.dialog.gameObject.activeSelf);
                Assert.AreSame(childOpen.gameObject,events.currentSelectedGameObject);
                open.interactable=false;
                cancel=new BaseEventData(events);ExecuteEvents.Execute(childOpen.gameObject,cancel,ExecuteEvents.cancelHandler);
                Assert.IsTrue(cancel.used);Assert.IsFalse(outer.dialog.gameObject.activeSelf);
                Assert.AreSame(fallback.gameObject,events.currentSelectedGameObject);
            }
            finally{Object.DestroyImmediate(root);Object.DestroyImmediate(eventObject);if(previous!=null)EventSystem.current=previous;}
        }

        [Test] public void NativeMoveRelayAndScrollRevealStayInsideScope()
        {
            var previous=EventSystem.current;var eventObject=new GameObject("Focus events",typeof(EventSystem));
            var events=eventObject.GetComponent<EventSystem>();EventSystem.current=events;
            var root=new GameObject("View",typeof(RectTransform));root.SetActive(false);
            CanvasGroup Part(string name,Transform parent)
            {
                var g=new GameObject(name,typeof(RectTransform),typeof(CanvasGroup)).GetComponent<CanvasGroup>();
                g.transform.SetParent(parent,false);return g;
            }
            var body=Part("Body",root.transform);var opener=body.gameObject.AddComponent<Button>();
            var driver=root.AddComponent<AuiLitModal>();driver.dialog=Part("Dialog",root.transform);driver.backdrop=Part("Shield",root.transform);
            driver.underlying=new[]{body};driver.underlyingInteractable=new[]{true};driver.underlyingRaycasts=new[]{true};driver.enterDuration=driver.exitDuration=0;
            var scrollObject=new GameObject("Scroll",typeof(RectTransform),typeof(ScrollRect));scrollObject.transform.SetParent(driver.dialog.transform,false);
            var scroll=scrollObject.GetComponent<ScrollRect>();var viewport=(RectTransform)scrollObject.transform;
            viewport.sizeDelta=new Vector2(160,100);scroll.viewport=viewport;scroll.horizontal=false;
            var content=(RectTransform)Part("Content",viewport).transform;content.anchorMin=content.anchorMax=new Vector2(.5f,1);content.pivot=new Vector2(.5f,1);content.sizeDelta=new Vector2(160,300);content.anchoredPosition=Vector2.zero;scroll.content=content;
            Button Item(string name,float y)
            {
                var b=new GameObject(name,typeof(RectTransform),typeof(Button)).GetComponent<Button>();
                var rect=(RectTransform)b.transform;rect.SetParent(content,false);
                rect.anchorMin=rect.anchorMax=new Vector2(.5f,1);rect.sizeDelta=new Vector2(140,30);rect.anchoredPosition=new Vector2(0,y);
                var nav=b.navigation;nav.mode=Navigation.Mode.Explicit;b.navigation=nav;
                var relay=b.gameObject.AddComponent<AuiLitFocusRelay>();relay.control=b;relay.modal=driver;return b;
            }
            var first=Item("Top",-20);var last=Item("Bottom",-260);
            driver.focusItems=new Selectable[]{first,last};driver.initialFocus=first;
            var outside=new GameObject("Outside",typeof(RectTransform),typeof(Button));
            try
            {
                root.SetActive(true);events.SetSelectedGameObject(opener.gameObject);driver.OpenFrom(opener.gameObject);
                scroll.verticalNormalizedPosition=1;Assert.AreSame(first.gameObject,events.currentSelectedGameObject);
                var move=new AxisEventData(events){moveDir=MoveDirection.Down,moveVector=Vector2.down};
                ExecuteEvents.Execute(first.gameObject,move,ExecuteEvents.moveHandler);
                Assert.IsTrue(move.used);Assert.AreSame(last.gameObject,events.currentSelectedGameObject);
                Assert.Less(scroll.verticalNormalizedPosition,.5f);
                move=new AxisEventData(events){moveDir=MoveDirection.Down,moveVector=Vector2.down};
                ExecuteEvents.Execute(last.gameObject,move,ExecuteEvents.moveHandler);
                Assert.AreSame(first.gameObject,events.currentSelectedGameObject);
                Assert.Greater(scroll.verticalNormalizedPosition,.5f);
                events.SetSelectedGameObject(outside);driver.Close();
                Assert.AreSame(outside,events.currentSelectedGameObject);
            }
            finally{Object.DestroyImmediate(root);Object.DestroyImmediate(outside);Object.DestroyImmediate(eventObject);if(previous!=null)EventSystem.current=previous;}
        }

        [UnityTest] public IEnumerator PageFocusReturnsToRememberedControlAndDoesNotStealExternalSelection()
        {
            var previous=EventSystem.current;var eventObject=new GameObject("Page focus",typeof(EventSystem));
            var events=eventObject.GetComponent<EventSystem>();EventSystem.current=events;
            var root=new GameObject("Pages",typeof(RectTransform));root.SetActive(false);
            CanvasGroup Part(string name)
            {
                var g=new GameObject(name,typeof(RectTransform),typeof(CanvasGroup)).GetComponent<CanvasGroup>();
                g.transform.SetParent(root.transform,false);return g;
            }
            Button Control(string name,Transform parent)
            {
                var b=new GameObject(name,typeof(RectTransform),typeof(Button)).GetComponent<Button>();b.transform.SetParent(parent,false);return b;
            }
            var d=root.AddComponent<AuiLitPages>();d.strip=Part("Strip");d.pages=new[]{Part("A"),Part("B")};
            d.tabs=new[]{Control("Tab A",d.strip.transform),Control("Tab B",d.strip.transform)};
            var a=Control("A",d.pages[0].transform);var remembered=Control("Remember me",d.pages[0].transform);
            var b=Control("B",d.pages[1].transform);var preferred=Control("Preferred",d.pages[1].transform);
            d.initialFocus=new Selectable[]{a,preferred};d.duration=.04f;
            var relay=remembered.gameObject.AddComponent<AuiLitFocusRelay>();relay.control=remembered;relay.pages=d;relay.pageIndex=0;
            var outside=new GameObject("Outside",typeof(RectTransform),typeof(Button));
            try
            {
                root.SetActive(true);events.SetSelectedGameObject(remembered.gameObject);
                events.SetSelectedGameObject(d.tabs[1].gameObject);d.Request(1);
                yield return new WaitForSeconds(.12f);Assert.AreSame(preferred.gameObject,events.currentSelectedGameObject);
                events.SetSelectedGameObject(d.tabs[0].gameObject);d.Request(0);
                yield return new WaitForSeconds(.12f);Assert.AreSame(remembered.gameObject,events.currentSelectedGameObject);
                events.SetSelectedGameObject(outside);d.Request(1);
                yield return new WaitForSeconds(.12f);Assert.AreSame(outside,events.currentSelectedGameObject);
                remembered.interactable=false;events.SetSelectedGameObject(d.tabs[0].gameObject);d.Request(0);
                yield return new WaitForSeconds(.12f);Assert.AreSame(a.gameObject,events.currentSelectedGameObject);
            }
            finally{Object.Destroy(root);Object.Destroy(outside);Object.Destroy(eventObject);if(previous!=null)EventSystem.current=previous;}
        }

        [Test] public void StartOpenUsesSerializedPreGateFlags()
        {
            var root=new GameObject("Start open",typeof(RectTransform));root.SetActive(false);
            CanvasGroup Part(string name)
            {
                var g=new GameObject(name,typeof(RectTransform),typeof(CanvasGroup)).GetComponent<CanvasGroup>();
                g.transform.SetParent(root.transform,false);return g;
            }
            var body=Part("Body");body.interactable=false;body.blocksRaycasts=false;
            var driver=root.AddComponent<AuiLitModal>();driver.dialog=Part("Dialog");driver.backdrop=Part("Shield");
            driver.underlying=new[]{body};driver.underlyingInteractable=new[]{true};driver.underlyingRaycasts=new[]{false};
            driver.startOpen=true;driver.exitDuration=driver.enterDuration=0;
            try
            {
                root.SetActive(true);Assert.IsFalse(body.interactable);Assert.IsTrue(driver.dialog.gameObject.activeSelf);
                driver.Close();Assert.IsTrue(body.interactable);Assert.IsFalse(body.blocksRaycasts);
                body.interactable=false;body.blocksRaycasts=true;
                driver.Open();driver.Close();Assert.IsFalse(body.interactable);Assert.IsTrue(body.blocksRaycasts);
            }
            finally{Object.DestroyImmediate(root);}
        }

        [UnityTest] public IEnumerator DropdownPagesRetainContentAndRejectMidTransitionChange()
        {
            var root=new GameObject("Question groups",typeof(RectTransform));root.SetActive(false);
            CanvasGroup Part(string name)
            {
                var g=new GameObject(name,typeof(RectTransform),typeof(CanvasGroup)).GetComponent<CanvasGroup>();
                g.transform.SetParent(root.transform,false);return g;
            }
            var strip=Part("Selector");
            var select=strip.gameObject.AddComponent<TMPro.TMP_Dropdown>();
            select.options=new System.Collections.Generic.List<TMPro.TMP_Dropdown.OptionData>{
                new TMPro.TMP_Dropdown.OptionData("Menu"),new TMPro.TMP_Dropdown.OptionData("Controls"),new TMPro.TMP_Dropdown.OptionData("Text")};
            var pages=new[]{Part("Menu"),Part("Controls"),Part("Text")};
            var d=root.AddComponent<AuiLitPages>();d.pages=pages;d.tabs=new Button[0];
            d.strip=strip;d.selector=select;d.duration=.04f;
            var retained=new GameObject("Retained control",typeof(RectTransform),typeof(Toggle)).GetComponent<Toggle>();
            retained.transform.SetParent(pages[1].transform,false);
            select.onValueChanged.AddListener(d.SelectPage);
            try
            {
                root.SetActive(true);Assert.IsTrue(pages[0].gameObject.activeSelf);
                select.value=1;Assert.IsFalse(strip.interactable);Assert.IsTrue(pages[1].gameObject.activeSelf);
                select.value=2;Assert.AreEqual(1,select.value);
                yield return new WaitForSeconds(.12f);
                Assert.IsTrue(strip.interactable);Assert.IsFalse(pages[0].gameObject.activeSelf);
                retained.isOn=true;
                select.value=2;yield return new WaitForSeconds(.12f);
                Assert.IsTrue(pages[2].gameObject.activeSelf);Assert.IsFalse(pages[1].gameObject.activeSelf);
                select.value=1;yield return new WaitForSeconds(.12f);
                Assert.IsTrue(retained.isOn);Assert.AreEqual(1,select.value);
            }
            finally{Object.Destroy(root);}
        }

        [Test] public void ResponsiveOverlayFitsMarginsAndRecoversPreferredSize()
        {
            var root=new GameObject("Responsive",typeof(RectTransform));root.SetActive(false);
            var rootRect=(RectTransform)root.transform;rootRect.sizeDelta=new Vector2(400,240);
            CanvasGroup Part(string name,Vector2 size)
            {
                var g=new GameObject(name,typeof(RectTransform),typeof(CanvasGroup)).GetComponent<CanvasGroup>();
                var rect=(RectTransform)g.transform;rect.SetParent(root.transform,false);
                rect.anchorMin=rect.anchorMax=rect.pivot=Vector2.one*.5f;rect.sizeDelta=size;
                return g;
            }
            var trigger=Part("Trigger",new Vector2(60,30));trigger.gameObject.AddComponent<Button>();
            ((RectTransform)trigger.transform).anchoredPosition=new Vector2(100,50);
            var d=root.AddComponent<AuiLitModal>();d.dialog=Part("Dialog",new Vector2(320,220));d.backdrop=Part("Shield",new Vector2(400,240));
            d.underlying=new[]{trigger};d.underlyingInteractable=new[]{true};d.underlyingRaycasts=new[]{true};
            d.popupAnchor=(RectTransform)trigger.transform;d.popupSide=0;d.popupAlignment=1;d.popupFlip=false;
            d.fitViewport=true;d.margin=12;d.preferredSize=new Vector2(320,220);
            d.enterDuration=d.exitDuration=0;
            var menu=(RectTransform)d.dialog.transform;
            try
            {
                root.SetActive(true);d.Open();
                Assert.AreEqual(new Vector2(320,216),menu.sizeDelta);
                Assert.AreEqual(28,menu.anchoredPosition.x,.001f);
                Assert.AreEqual(0,menu.anchoredPosition.y,.001f);
                rootRect.sizeDelta=new Vector2(180,110);d.RefreshPlacement();
                Assert.AreEqual(new Vector2(156,86),menu.sizeDelta);Assert.AreEqual(Vector2.zero,menu.anchoredPosition);
                Assert.IsFalse(trigger.interactable);Assert.IsTrue(d.dialog.interactable);
                rootRect.sizeDelta=new Vector2(900,600);d.RefreshPlacement();
                Assert.AreEqual(d.preferredSize,menu.sizeDelta);
                Assert.AreEqual(230,menu.anchoredPosition.x,.001f);
                Assert.AreEqual(-75,menu.anchoredPosition.y,.001f);
                d.popupAlignment=2;d.RefreshPlacement();Assert.AreEqual(-30,menu.anchoredPosition.x,.001f);
                d.Close();Assert.IsTrue(trigger.interactable);
                rootRect.sizeDelta=new Vector2(240,160);d.Open();
                Assert.AreEqual(new Vector2(216,136),menu.sizeDelta);
            }
            finally{Object.DestroyImmediate(root);}
        }

        [UnityTest] public IEnumerator CombinedOverlayMotionRestoresBothChannelsAfterDisable()
        {
            var root=new GameObject("Combined",typeof(RectTransform));root.SetActive(false);
            CanvasGroup Part(string name)
            {
                var g=new GameObject(name,typeof(RectTransform),typeof(CanvasGroup)).GetComponent<CanvasGroup>();
                g.transform.SetParent(root.transform,false);return g;
            }
            var d=root.AddComponent<AuiLitModal>();d.dialog=Part("Dialog");d.backdrop=Part("Shield");
            var rect=(RectTransform)d.dialog.transform;
            rect.localScale=new Vector3(.7f,.9f,1);rect.anchoredPosition=new Vector2(15,30);
            var scale=rect.localScale;var pos=rect.anchoredPosition;
            d.underlying=new CanvasGroup[0];d.underlyingInteractable=new bool[0];d.underlyingRaycasts=new bool[0];
            d.enterEffect=d.exitEffect=3;d.enterDuration=d.exitDuration=.06f;
            try
            {
                root.SetActive(true);d.Open();
                Assert.AreEqual(scale*.94f,rect.localScale);Assert.AreEqual(pos+new Vector2(0,-16),rect.anchoredPosition);
                yield return new WaitForSeconds(.16f);
                Assert.AreEqual(scale,rect.localScale);Assert.AreEqual(pos,rect.anchoredPosition);
                d.Close();root.SetActive(false);
                Assert.AreEqual(scale,rect.localScale);Assert.AreEqual(pos,rect.anchoredPosition);
                root.SetActive(true);Assert.IsFalse(d.dialog.gameObject.activeSelf);
            }
            finally{Object.Destroy(root);}
        }

        [UnityTest] public IEnumerator ModalMotionRestoresSettledPoseAndKeepsShieldUntilExitCompletes()
        {
            var root=new GameObject("Motion",typeof(RectTransform));root.SetActive(false);
            CanvasGroup Part(string name)
            {
                var g=new GameObject(name,typeof(RectTransform),typeof(CanvasGroup)).GetComponent<CanvasGroup>();
                g.transform.SetParent(root.transform,false);return g;
            }
            var body=Part("Body");
            var d=root.AddComponent<AuiLitModal>();
            d.dialog=Part("Dialog");d.backdrop=Part("Shield");
            var rect=(RectTransform)d.dialog.transform;
            rect.anchoredPosition=new Vector2(32,48);rect.localScale=new Vector3(.8f,.9f,1);
            var position=rect.anchoredPosition;var scale=rect.localScale;
            d.underlying=new[]{body};d.underlyingInteractable=new[]{true};d.underlyingRaycasts=new[]{true};
            d.enterEffect=1;d.exitEffect=2;d.enterEase=2;d.exitEase=1;
            d.enterDuration=.08f;d.exitDuration=.08f;
            try
            {
                root.SetActive(true);d.Open();
                Assert.AreEqual(scale*.94f,rect.localScale);Assert.IsFalse(body.interactable);
                yield return new WaitForSeconds(.16f);Assert.AreEqual(scale,rect.localScale);
                d.Close();Assert.IsTrue(d.backdrop.blocksRaycasts);Assert.IsFalse(body.interactable);
                yield return new WaitForSeconds(.16f);
                Assert.AreEqual(position,rect.anchoredPosition);Assert.IsFalse(d.dialog.gameObject.activeSelf);
                Assert.IsTrue(body.interactable);d.Open();
                root.SetActive(false);Assert.AreEqual(scale,rect.localScale);Assert.AreEqual(position,rect.anchoredPosition);
                root.SetActive(true);d.Close();yield return new WaitForSeconds(.16f);
                d.enterEffect=2;d.exitEffect=1;
                d.Open();Assert.AreEqual(position+new Vector2(0,-16),rect.anchoredPosition);
                yield return new WaitForSeconds(.16f);Assert.AreEqual(position,rect.anchoredPosition);
                d.Close();yield return new WaitForSeconds(.16f);Assert.AreEqual(scale,rect.localScale);
                d.enterDuration=0;d.exitDuration=0;
                d.Open();Assert.IsTrue(d.dialog.interactable);d.Close();Assert.IsFalse(d.dialog.gameObject.activeSelf);
            }
            finally{Object.Destroy(root);}
        }

        [UnityTest] public IEnumerator FixedModalReversesFromLivePoseAcrossDifferentEffects()
        {
            var root=new GameObject("Reversible modal",typeof(RectTransform));root.SetActive(false);
            CanvasGroup Part(string name)
            {
                var g=new GameObject(name,typeof(RectTransform),typeof(CanvasGroup)).GetComponent<CanvasGroup>();
                g.transform.SetParent(root.transform,false);return g;
            }
            var body=Part("Body");
            var d=root.AddComponent<AuiLitModal>();
            d.dialog=Part("Dialog");d.backdrop=Part("Shield");
            d.underlying=new[]{body};d.underlyingInteractable=new[]{true};d.underlyingRaycasts=new[]{true};
            var rect=(RectTransform)d.dialog.transform;
            rect.sizeDelta=new Vector2(240,120);
            rect.anchoredPosition=new Vector2(32,48);
            var position=rect.anchoredPosition;var scale=rect.localScale;
            d.enterEffect=1;d.exitEffect=2;d.scaleOrigin=6;d.scaleFactor=.8f;
            d.slideOffset=new Vector2(-25,10);d.enterDuration=.24f;d.exitDuration=.24f;
            try
            {
                root.SetActive(true);d.Open();
                yield return new WaitForSeconds(.06f);
                float alpha=d.dialog.alpha;var livePosition=rect.anchoredPosition;var liveScale=rect.localScale;
                d.Close();
                Assert.AreEqual(alpha,d.dialog.alpha,.001f);
                Assert.Less(Vector2.Distance(livePosition,rect.anchoredPosition),.001f);
                Assert.Less(Vector3.Distance(liveScale,rect.localScale),.001f);
                Assert.IsFalse(body.interactable);
                yield return new WaitForSeconds(.06f);
                alpha=d.dialog.alpha;livePosition=rect.anchoredPosition;liveScale=rect.localScale;
                d.Open();
                Assert.AreEqual(alpha,d.dialog.alpha,.001f);
                Assert.Less(Vector2.Distance(livePosition,rect.anchoredPosition),.001f);
                Assert.Less(Vector3.Distance(liveScale,rect.localScale),.001f);
                yield return new WaitForSeconds(.32f);
                Assert.IsTrue(d.dialog.interactable);
                Assert.AreEqual(position,rect.anchoredPosition);Assert.AreEqual(scale,rect.localScale);
                d.Close();yield return new WaitForSeconds(.32f);
                Assert.IsFalse(d.dialog.gameObject.activeSelf);Assert.IsTrue(body.interactable);
                Assert.AreEqual(position,rect.anchoredPosition);Assert.AreEqual(scale,rect.localScale);
            }
            finally{Object.Destroy(root);}
        }

        [UnityTest] public IEnumerator SharedOverlaySnapshotsLivePlainTextOnlyOnAcceptedOpen()
        {
            var root=new GameObject("Context overlay",typeof(RectTransform));root.SetActive(false);
            CanvasGroup Part(string name)
            {
                var g=new GameObject(name,typeof(RectTransform),typeof(CanvasGroup)).GetComponent<CanvasGroup>();
                g.transform.SetParent(root.transform,false);return g;
            }
            TMPro.TMP_Text Label(Transform parent,string value)
            {
                var g=new GameObject("Label",typeof(RectTransform),typeof(TMPro.TextMeshProUGUI));
                g.transform.SetParent(parent,false);
                var text=g.GetComponent<TMPro.TMP_Text>();text.text=value;return text;
            }
            var first=Part("First");var second=Part("Second");
            var a=first.gameObject.AddComponent<Button>();var b=second.gameObject.AddComponent<Button>();
            var titleA=Label(first.transform,"Monitor");var bodyA=Label(first.transform,"First description");
            var titleB=Label(second.transform,"Amplifier");var bodyB=Label(second.transform,"Second description");
            var d=root.AddComponent<AuiLitModal>();
            d.dialog=Part("Details");d.backdrop=Part("Shield");
            var heading=Label(d.dialog.transform,"Default");var copy=Label(d.dialog.transform,"Default");
            d.contextOpeners=new[]{a,b};d.textTargets=new[]{heading,copy};
            d.textSources=new[]{titleA,bodyA,titleB,bodyB};
            d.underlying=new[]{first,second};d.underlyingInteractable=new[]{true,true};d.underlyingRaycasts=new[]{true,true};
            d.duration=.04f;
            try
            {
                root.SetActive(true);d.Open();Assert.IsFalse(d.dialog.gameObject.activeSelf);
                titleA.text="<b>Updated</b>";
                d.OpenFrom(a.gameObject);Assert.AreEqual("<b>Updated</b>",heading.text);Assert.IsFalse(heading.richText);
                Assert.AreEqual("First description",copy.text);
                d.OpenFrom(b.gameObject);Assert.AreEqual("First description",copy.text);
                yield return new WaitForSeconds(.12f);d.Close();yield return new WaitForSeconds(.12f);
                b.interactable=false;d.OpenFrom(b.gameObject);Assert.IsFalse(d.dialog.gameObject.activeSelf);
                b.interactable=true;bodyB.text="Changed while closed";d.OpenFrom(b.gameObject);
                Assert.AreEqual("Amplifier",heading.text);Assert.AreEqual("Changed while closed",copy.text);
            }
            finally{Object.Destroy(root);}
        }

        [UnityTest] public IEnumerator SharedPopupUsesActualOpenerWithoutChangingAnchorMidTransition()
        {
            var root=new GameObject("Shared popup",typeof(RectTransform));root.SetActive(false);
            ((RectTransform)root.transform).sizeDelta=new Vector2(400,300);
            var events=new GameObject("EventSystem",typeof(EventSystem));
            var previous=EventSystem.current;EventSystem.current=events.GetComponent<EventSystem>();
            CanvasGroup Part(string name,Vector2 size)
            {
                var g=new GameObject(name,typeof(RectTransform),typeof(CanvasGroup)).GetComponent<CanvasGroup>();
                var rect=(RectTransform)g.transform;rect.SetParent(root.transform,false);
                rect.anchorMin=rect.anchorMax=rect.pivot=Vector2.one*.5f;rect.sizeDelta=size;
                return g;
            }
            var left=Part("Left",new Vector2(80,40));var right=Part("Right",new Vector2(80,40));
            ((RectTransform)left.transform).anchoredPosition=new Vector2(-120,60);
            ((RectTransform)right.transform).anchoredPosition=new Vector2(120,-60);
            left.gameObject.AddComponent<Button>();right.gameObject.AddComponent<Button>();
            var d=root.AddComponent<AuiLitModal>();
            d.dialog=Part("Menu",new Vector2(120,80));d.backdrop=Part("Shield",new Vector2(400,300));
            var close=new GameObject("Close",typeof(RectTransform),typeof(Button));close.transform.SetParent(d.dialog.transform,false);
            d.underlying=new[]{left,right};d.underlyingInteractable=new[]{true,true};d.underlyingRaycasts=new[]{true,true};
            d.popupAnchors=new[]{(RectTransform)left.transform,(RectTransform)right.transform};
            d.popupSide=3;d.popupGap=8;d.duration=.04f;
            var menu=(RectTransform)d.dialog.transform;
            try
            {
                root.SetActive(true);
                d.Open();Assert.IsFalse(d.dialog.gameObject.activeSelf);
                d.OpenFrom(left.gameObject);Assert.AreEqual(-12,menu.anchoredPosition.x,.01f);
                d.OpenFrom(right.gameObject);Assert.AreEqual(-12,menu.anchoredPosition.x,.01f);
                yield return new WaitForSeconds(.12f);Assert.AreEqual(close,EventSystem.current.currentSelectedGameObject);
                d.Close();yield return new WaitForSeconds(.12f);Assert.AreEqual(left.gameObject,EventSystem.current.currentSelectedGameObject);
                right.GetComponent<Button>().interactable=false;d.OpenFrom(right.gameObject);Assert.IsFalse(d.dialog.gameObject.activeSelf);
                right.GetComponent<Button>().interactable=true;
                d.OpenFrom(right.gameObject);Assert.AreEqual(12,menu.anchoredPosition.x,.01f);
                Assert.AreEqual(-60,menu.anchoredPosition.y,.01f);
                yield return new WaitForSeconds(.12f);d.Close();yield return new WaitForSeconds(.12f);
                Assert.AreEqual(right.gameObject,EventSystem.current.currentSelectedGameObject);
            }
            finally
            {
                if(previous!=null)EventSystem.current=previous;
                Object.Destroy(root);Object.Destroy(events);
            }
        }

        [UnityTest] public IEnumerator PopupFlipsAndClampsInViewCoordinatesOnEveryOpen()
        {
            var root=new GameObject("Popup",typeof(RectTransform));root.SetActive(false);
            var rect=(RectTransform)root.transform;rect.sizeDelta=new Vector2(400,300);
            rect.localScale=new Vector3(.002f,.002f,.002f);rect.localRotation=Quaternion.Euler(0,35,0);
            var driver=root.AddComponent<AuiLitModal>();
            CanvasGroup Part(string name,Vector2 size)
            {
                var group=new GameObject(name,typeof(RectTransform),typeof(CanvasGroup)).GetComponent<CanvasGroup>();
                var rt=(RectTransform)group.transform;rt.SetParent(rect,false);
                rt.anchorMin=rt.anchorMax=rt.pivot=new Vector2(.5f,.5f);rt.sizeDelta=size;
                return group;
            }
            driver.dialog=Part("Menu",new Vector2(120,80));
            driver.backdrop=Part("Shield",new Vector2(400,300));
            var body=Part("Trigger",new Vector2(80,30));
            driver.underlying=new[]{body};driver.underlyingInteractable=new[]{true};driver.underlyingRaycasts=new[]{true};
            driver.popupAnchor=(RectTransform)body.transform;driver.popupGap=8;driver.duration=.04f;
            var menu=(RectTransform)driver.dialog.transform;
            try
            {
                root.SetActive(true);
                // Below has insufficient space, so flip above and clamp the horizontal axis.
                driver.popupSide=0;driver.popupAnchor.anchoredPosition=new Vector2(150,-115);
                driver.Open();Assert.AreEqual(140,menu.anchoredPosition.x,.01f);Assert.AreEqual(-52,menu.anchoredPosition.y,.01f);
                yield return new WaitForSeconds(.12f);driver.Close();yield return new WaitForSeconds(.12f);
                // A moved trigger and resized view must be measured again, not reuse a cached offset.
                rect.sizeDelta=new Vector2(300,240);
                driver.popupAnchor.anchoredPosition=new Vector2(-100,80);
                driver.popupSide=1;driver.Open();
                Assert.AreEqual(-90,menu.anchoredPosition.x,.01f);Assert.AreEqual(17,menu.anchoredPosition.y,.01f);
                yield return new WaitForSeconds(.12f);driver.Close();yield return new WaitForSeconds(.12f);
                driver.popupSide=3;driver.popupAnchor.anchoredPosition=new Vector2(100,0);driver.Open();
                Assert.AreEqual(-8,menu.anchoredPosition.x,.01f);Assert.AreEqual(0,menu.anchoredPosition.y,.01f);
                yield return new WaitForSeconds(.12f);driver.Close();yield return new WaitForSeconds(.12f);
                driver.popupSide=2;driver.popupAnchor.anchoredPosition=new Vector2(-100,0);driver.Open();
                Assert.AreEqual(8,menu.anchoredPosition.x,.01f);
            }
            finally{Object.Destroy(root);}
        }

        [UnityTest] public IEnumerator SharedDialogReturnsFocusToTheActualOpener()
        {
            var previous=EventSystem.current;
            var events=new GameObject("Shared dialog event system",typeof(EventSystem));
            EventSystem.current=events.GetComponent<EventSystem>();
            var root=new GameObject("Shared dialog",typeof(RectTransform));root.SetActive(false);
            CanvasGroup Part(string name)
            {
                var part=new GameObject(name,typeof(RectTransform),typeof(CanvasGroup)).GetComponent<CanvasGroup>();
                part.transform.SetParent(root.transform,false);return part;
            }
            Button Control(string name,Transform parent)
            {
                var button=new GameObject(name,typeof(RectTransform),typeof(Button)).GetComponent<Button>();
                button.transform.SetParent(parent,false);return button;
            }
            var content=Part("Content");
            var first=Control("First",content.transform);var second=Control("Second",content.transform);
            var d=root.AddComponent<AuiLitModal>();d.dialog=Part("Dialog");d.backdrop=Part("Shield");
            var close=Control("Close",d.dialog.transform);
            d.underlying=new[]{content};d.underlyingInteractable=new[]{true};d.underlyingRaycasts=new[]{true};d.duration=.04f;
            try
            {
                root.SetActive(true);
                EventSystem.current.SetSelectedGameObject(first.gameObject);
                d.OpenFrom(second.gameObject);yield return new WaitForSeconds(.12f);
                Assert.AreEqual(close.gameObject,EventSystem.current.currentSelectedGameObject);
                Assert.IsFalse(content.interactable);
                d.Close();yield return new WaitForSeconds(.12f);
                Assert.AreEqual(second.gameObject,EventSystem.current.currentSelectedGameObject);
                d.OpenFrom(first.gameObject);yield return new WaitForSeconds(.12f);
                d.Close();yield return new WaitForSeconds(.12f);
                Assert.AreEqual(first.gameObject,EventSystem.current.currentSelectedGameObject);
                second.gameObject.SetActive(false);d.OpenFrom(second.gameObject);
                Assert.IsFalse(d.dialog.gameObject.activeSelf);
            }
            finally
            {
                Object.Destroy(root);Object.Destroy(events);
                if(previous!=null)EventSystem.current=previous;
            }
        }

        [UnityTest] public IEnumerator AnchoredPopupRestoresFocusWithoutTakingUnrelatedSelection()
        {
            var previous=EventSystem.current;
            var events=new GameObject("Popup focus event system",typeof(EventSystem));
            EventSystem.current=events.GetComponent<EventSystem>();
            var root=new GameObject("Popup focus",typeof(RectTransform));root.SetActive(false);
            ((RectTransform)root.transform).sizeDelta=new Vector2(400,300);
            var outside=new GameObject("Unrelated",typeof(RectTransform),typeof(Button));
            var driver=root.AddComponent<AuiLitModal>();
            CanvasGroup Part(string name)
            {
                var part=new GameObject(name,typeof(RectTransform),typeof(CanvasGroup)).GetComponent<CanvasGroup>();
                part.transform.SetParent(root.transform,false);
                return part;
            }
            var body=Part("Body");
            var trigger=body.gameObject.AddComponent<Button>();
            driver.popupAnchor=(RectTransform)body.transform;
            driver.dialog=Part("Menu");driver.backdrop=Part("Shield");
            var item=new GameObject("Item",typeof(RectTransform),typeof(Button)).GetComponent<Button>();
            item.transform.SetParent(driver.dialog.transform,false);
            driver.underlying=new[]{body};driver.underlyingInteractable=new[]{true};driver.underlyingRaycasts=new[]{true};
            driver.duration=.04f;
            try
            {
                root.SetActive(true);
                EventSystem.current.SetSelectedGameObject(trigger.gameObject);
                driver.Open();yield return new WaitForSeconds(.12f);
                Assert.AreEqual(item.gameObject,EventSystem.current.currentSelectedGameObject);
                driver.Close();yield return new WaitForSeconds(.12f);
                Assert.AreEqual(trigger.gameObject,EventSystem.current.currentSelectedGameObject);
                driver.Open();yield return new WaitForSeconds(.12f);
                EventSystem.current.SetSelectedGameObject(outside);
                driver.Close();yield return new WaitForSeconds(.12f);
                Assert.AreEqual(outside,EventSystem.current.currentSelectedGameObject);
            }
            finally
            {
                Object.Destroy(root);Object.Destroy(outside);Object.Destroy(events);
                if(previous!=null)EventSystem.current=previous;
            }
        }

        [UnityTest] public IEnumerator CascadeRetainsParentArtAndGatesOnlyTopSurface()
        {
            var root=new GameObject("Cascade",typeof(RectTransform));root.SetActive(false);
            ((RectTransform)root.transform).sizeDelta=new Vector2(640,480);
            CanvasGroup Part(string name)
            {
                var part=new GameObject(name,typeof(RectTransform),typeof(CanvasGroup)).GetComponent<CanvasGroup>();
                part.transform.SetParent(root.transform,false);
                return part;
            }
            AuiLitModal Driver(string name,CanvasGroup parent,CanvasGroup[] gates)
            {
                var d=root.AddComponent<AuiLitModal>();d.cascade=true;
                d.dialog=Part(name);d.backdrop=Part(name+" shield");d.parentDialog=parent;
                d.underlying=gates;d.underlyingInteractable=new bool[gates.Length];d.underlyingRaycasts=new bool[gates.Length];
                d.duration=.04f;return d;
            }
            var body=Part("Body");var disabled=Part("Disabled");disabled.interactable=false;disabled.blocksRaycasts=false;
            var first=Driver("First",null,new[]{body,disabled});
            var other=Driver("Other root",null,new[]{body,disabled});
            first.peerDialogs=new[]{other.dialog};other.peerDialogs=new[]{first.dialog};
            var second=Driver("Second",first.dialog,new[]{first.dialog,first.backdrop});
            var sibling=Driver("Sibling",first.dialog,new[]{first.dialog,first.backdrop});
            second.peerDialogs=new[]{sibling.dialog};sibling.peerDialogs=new[]{second.dialog};
            var third=Driver("Third",second.dialog,new[]{second.dialog,second.backdrop});
            try
            {
                root.SetActive(true);
                second.Open();Assert.IsFalse(second.dialog.gameObject.activeSelf);
                first.Open();yield return new WaitForSeconds(.12f);
                Assert.IsFalse(body.blocksRaycasts);
                other.Open();Assert.IsFalse(other.dialog.gameObject.activeSelf);
                second.Open();yield return new WaitForSeconds(.12f);
                Assert.IsTrue(first.dialog.gameObject.activeSelf);Assert.AreEqual(1,first.dialog.alpha);
                Assert.IsFalse(first.dialog.interactable);Assert.IsFalse(first.backdrop.blocksRaycasts);
                sibling.Open();Assert.IsFalse(sibling.dialog.gameObject.activeSelf);
                third.Open();yield return new WaitForSeconds(.12f);
                first.Close();second.Close();Assert.IsTrue(first.dialog.gameObject.activeSelf);
                Assert.AreEqual(root.transform.childCount-1,third.dialog.transform.GetSiblingIndex());
                third.Close();Assert.IsFalse(second.dialog.interactable);yield return new WaitForSeconds(.12f);
                Assert.IsTrue(second.dialog.interactable);Assert.IsFalse(first.dialog.interactable);
                second.Close();yield return new WaitForSeconds(.12f);
                Assert.IsTrue(first.dialog.interactable);Assert.IsFalse(body.blocksRaycasts);
                sibling.Open();yield return new WaitForSeconds(.12f);
                Assert.IsTrue(sibling.dialog.interactable);Assert.IsFalse(first.dialog.interactable);
                root.SetActive(false);root.SetActive(true);
                Assert.IsFalse(first.dialog.gameObject.activeSelf);Assert.IsFalse(sibling.dialog.gameObject.activeSelf);
                Assert.IsTrue(body.interactable);Assert.IsTrue(body.blocksRaycasts);
                Assert.IsFalse(disabled.interactable);Assert.IsFalse(disabled.blocksRaycasts);
                other.Open();yield return new WaitForSeconds(.12f);
                other.Close();yield return new WaitForSeconds(.12f);
                Assert.IsTrue(body.blocksRaycasts);
            }
            finally{Object.Destroy(root);}
        }

        [UnityTest] public IEnumerator OverlayGatesInputAndRestoresAuthoredFlags()
        {
            var root=new GameObject("Overlay");root.SetActive(false);
            var driver=root.AddComponent<AuiLitModal>();
            CanvasGroup Part(string name)
            {
                var group=new GameObject(name,typeof(RectTransform),typeof(CanvasGroup)).GetComponent<CanvasGroup>();
                group.transform.SetParent(root.transform,false);return group;
            }
            driver.dialog=Part("Dialog");driver.backdrop=Part("Shield");
            var body=Part("Body");var disabled=Part("Disabled");
            disabled.interactable=false;disabled.blocksRaycasts=false;
            driver.underlying=new[]{body,disabled};
            driver.underlyingInteractable=new[]{true,false};
            driver.underlyingRaycasts=new[]{true,false};
            driver.duration=.2f;
            try
            {
                root.SetActive(true);
                Assert.IsFalse(driver.dialog.gameObject.activeSelf);
                Assert.IsFalse(disabled.interactable);Assert.IsFalse(disabled.blocksRaycasts);
                driver.Open();driver.Close(); // Ignore conflicting requests during a fade.
                Assert.IsTrue(driver.dialog.gameObject.activeSelf);
                Assert.IsFalse(driver.dialog.interactable);Assert.IsTrue(driver.backdrop.blocksRaycasts);
                Assert.IsFalse(body.interactable);Assert.IsFalse(body.blocksRaycasts);
                yield return new WaitForSeconds(.3f);
                Assert.AreEqual(1,driver.dialog.alpha,.001f);Assert.IsTrue(driver.dialog.interactable);
                driver.Close();
                Assert.IsTrue(driver.backdrop.blocksRaycasts);Assert.IsFalse(body.interactable);
                root.SetActive(false);yield return new WaitForSeconds(.3f);root.SetActive(true);
                Assert.IsFalse(driver.dialog.gameObject.activeSelf);Assert.IsFalse(driver.backdrop.gameObject.activeSelf);
                Assert.IsTrue(body.interactable);Assert.IsTrue(body.blocksRaycasts);
                Assert.IsFalse(disabled.interactable);Assert.IsFalse(disabled.blocksRaycasts);
            }
            finally{Object.Destroy(root);}
        }

        [UnityTest] public IEnumerator ModalDescendantSchedulesHoldGateAndResetAfterDisable()
        {
            var root=new GameObject("Scoped modal",typeof(RectTransform));root.SetActive(false);
            CanvasGroup Part(string name,Transform parent)
            {
                var g=new GameObject(name,typeof(RectTransform),typeof(CanvasGroup)).GetComponent<CanvasGroup>();
                g.transform.SetParent(parent,false);return g;
            }
            var body=Part("Body",root.transform);
            var d=root.AddComponent<AuiLitModal>();
            d.dialog=Part("Dialog",root.transform);d.backdrop=Part("Shield",root.transform);
            var label=Part("Label",d.dialog.transform);label.alpha=.8f;label.transform.localScale=new Vector3(.8f,.9f,1);
            var scale=label.transform.localScale;
            var child=d.dialog.gameObject.AddComponent<AuiLitPresentation>();
            child.scoped=true;child.gate=d.dialog;child.targets=new[]{label};child.alpha=new[]{.8f};child.scale=new[]{scale};
            child.enterDuration=new[]{.12f};child.exitDuration=new[]{.12f};child.enterDelay=new[]{.08f};child.exitDelay=new[]{.04f};
            child.enterEase=new[]{2};child.exitEase=new[]{1};child.enterScale=child.exitScale=new[]{true};
            child.enterTime=.2f;child.exitTime=.16f;
            d.contents=child;d.contentEnterTime=child.enterTime;d.contentExitTime=child.exitTime;
            d.enterDuration=.02f;d.exitDuration=.04f;
            d.underlying=new[]{body};d.underlyingInteractable=new[]{true};d.underlyingRaycasts=new[]{true};
            try
            {
                root.SetActive(true);d.Open();
                Assert.AreEqual(0,label.alpha);Assert.IsFalse(body.interactable);Assert.IsFalse(d.dialog.interactable);
                yield return new WaitForSeconds(.06f);
                Assert.AreEqual(0,label.alpha,.001f);Assert.IsFalse(d.dialog.interactable);
                yield return new WaitForSeconds(.22f);
                Assert.AreEqual(.8f,label.alpha,.001f);Assert.AreEqual(scale,label.transform.localScale);
                Assert.IsTrue(d.dialog.interactable);d.Close();
                yield return new WaitForSeconds(.09f);
                Assert.AreEqual(1,d.dialog.alpha,.001f);Assert.IsTrue(d.backdrop.blocksRaycasts);Assert.IsFalse(body.interactable);
                yield return new WaitForSeconds(.2f);
                Assert.IsFalse(d.dialog.gameObject.activeSelf);Assert.IsTrue(body.interactable);
                Assert.AreEqual(.8f,label.alpha,.001f);Assert.AreEqual(scale,label.transform.localScale);
                d.Open();root.SetActive(false);
                Assert.AreEqual(.8f,label.alpha,.001f);Assert.AreEqual(scale,label.transform.localScale);
                root.SetActive(true);Assert.IsTrue(d.dialog.interactable);
                d.Close();yield return new WaitForSeconds(.25f);Assert.IsTrue(body.interactable);
            }
            finally{Object.Destroy(root);}
        }

        [UnityTest] public IEnumerator ComposedModalReversesChildTracksWithoutResettingTheirPose()
        {
            var root=new GameObject("Composed reversal",typeof(RectTransform));root.SetActive(false);
            CanvasGroup Part(string name,Transform parent)
            {
                var g=new GameObject(name,typeof(RectTransform),typeof(CanvasGroup)).GetComponent<CanvasGroup>();
                g.transform.SetParent(parent,false);return g;
            }
            var body=Part("Body",root.transform);
            var d=root.AddComponent<AuiLitModal>();
            d.dialog=Part("Dialog",root.transform);d.backdrop=Part("Shield",root.transform);
            var label=Part("Both directions",d.dialog.transform);
            var exitOnly=Part("Exit only",d.dialog.transform);
            label.alpha=.8f;exitOnly.alpha=.6f;
            var scale=new Vector3(.8f,.9f,1);label.transform.localScale=scale;
            var child=d.dialog.gameObject.AddComponent<AuiLitPresentation>();
            child.scoped=true;child.gate=d.dialog;child.targets=new[]{label,exitOnly};
            child.alpha=new[]{.8f,.6f};child.scale=new[]{scale,Vector3.one};
            child.enterDuration=new[]{.20f,0f};child.exitDuration=new[]{.20f,.20f};
            child.enterDelay=new[]{.04f,0f};child.exitDelay=new[]{0f,0f};
            child.enterEase=new[]{2,0};child.exitEase=new[]{1,1};
            child.enterScale=new[]{true,false};child.exitScale=new[]{false,true};
            child.enterTime=.24f;child.exitTime=.20f;
            d.contents=child;d.contentEnterTime=child.enterTime;d.contentExitTime=child.exitTime;
            d.enterDuration=.24f;d.exitDuration=.16f;d.enterEffect=1;d.exitEffect=2;
            d.underlying=new[]{body};d.underlyingInteractable=new[]{true};d.underlyingRaycasts=new[]{true};
            try
            {
                root.SetActive(true);d.Open();
                yield return new WaitForSeconds(.08f);
                float a=label.alpha;var pose=label.transform.localScale;
                d.Close();
                Assert.AreEqual(a,label.alpha,.001f);
                Assert.Less(Vector3.Distance(pose,label.transform.localScale),.001f);
                Assert.IsFalse(body.interactable);Assert.IsTrue(d.backdrop.blocksRaycasts);
                yield return new WaitForSeconds(.08f);
                a=label.alpha;pose=label.transform.localScale;
                float b=exitOnly.alpha;var exitPose=exitOnly.transform.localScale;
                d.Open();
                Assert.AreEqual(a,label.alpha,.001f);
                Assert.AreEqual(b,exitOnly.alpha,.001f);
                Assert.Less(Vector3.Distance(pose,label.transform.localScale),.001f);
                Assert.Less(Vector3.Distance(exitPose,exitOnly.transform.localScale),.001f);
                Assert.IsFalse(d.dialog.interactable);
                yield return new WaitForSeconds(.34f);
                Assert.AreEqual(.8f,label.alpha,.001f);Assert.AreEqual(.6f,exitOnly.alpha,.001f);
                Assert.AreEqual(scale,label.transform.localScale);Assert.AreEqual(Vector3.one,exitOnly.transform.localScale);
                Assert.IsTrue(d.dialog.interactable);Assert.IsFalse(body.interactable);
                d.Close();yield return new WaitForSeconds(.44f);
                Assert.IsFalse(d.dialog.gameObject.activeSelf);Assert.IsTrue(body.interactable);
                Assert.AreEqual(.8f,label.alpha,.001f);Assert.AreEqual(.6f,exitOnly.alpha,.001f);
            }
            finally{Object.Destroy(root);}
        }

        [UnityTest] public IEnumerator ComposedPagesRestorePoseAndRespectSequentialTiming()
        {
            var root=new GameObject("Composed pages");root.SetActive(false);
            var driver=root.AddComponent<AuiLitPages>();
            driver.strip=new GameObject("Tabs",typeof(RectTransform),typeof(CanvasGroup)).GetComponent<CanvasGroup>();
            driver.strip.transform.SetParent(root.transform,false);
            driver.pages=new CanvasGroup[2];driver.tabs=new Button[2];
            for(int i=0;i<2;i++)
            {
                driver.pages[i]=new GameObject("Page "+i,typeof(RectTransform),typeof(CanvasGroup)).GetComponent<CanvasGroup>();
                driver.pages[i].transform.SetParent(root.transform,false);
                driver.tabs[i]=new GameObject("Tab "+i,typeof(RectTransform),typeof(Button)).GetComponent<Button>();
                driver.tabs[i].transform.SetParent(driver.strip.transform,false);
            }
            var a=(RectTransform)driver.pages[0].transform;var b=(RectTransform)driver.pages[1].transform;
            a.localScale=new Vector3(.8f,.9f,1);b.localScale=new Vector3(.7f,.8f,1);
            a.anchoredPosition=new Vector2(10,20);b.anchoredPosition=new Vector2(30,40);
            var sa=a.localScale;var sb=b.localScale;var pa=a.anchoredPosition;var pb=b.anchoredPosition;
            driver.enterEffect=new[]{3,3};driver.exitEffect=new[]{3,3};
            driver.enterDuration=new[]{.12f,.2f};driver.exitDuration=new[]{.2f,.12f};
            driver.enterEase=new[]{2,2};driver.exitEase=new[]{1,1};
            driver.sequential=true;driver.defaultIndex=0;
            try
            {
                root.SetActive(true);driver.Request(1);
                Assert.AreEqual(sb*.94f,b.localScale);Assert.AreEqual(pb+new Vector2(0,-16),b.anchoredPosition);
                Assert.IsFalse(driver.strip.interactable);
                yield return new WaitForSeconds(.08f);
                Assert.AreEqual(0,driver.pages[1].alpha,.001f);Assert.IsFalse(driver.pages[0].interactable);
                yield return new WaitForSeconds(.5f);
                Assert.IsTrue(driver.pages[1].interactable);Assert.IsFalse(driver.pages[0].gameObject.activeSelf);
                Assert.AreEqual(sa,a.localScale);Assert.AreEqual(sb,b.localScale);
                Assert.AreEqual(pa,a.anchoredPosition);Assert.AreEqual(pb,b.anchoredPosition);
                driver.Request(0);root.SetActive(false);
                Assert.AreEqual(sa,a.localScale);Assert.AreEqual(sb,b.localScale);
                Assert.AreEqual(pa,a.anchoredPosition);Assert.AreEqual(pb,b.anchoredPosition);
                root.SetActive(true);Assert.IsTrue(driver.pages[0].interactable);Assert.IsFalse(driver.pages[1].gameObject.activeSelf);
            }
            finally{Object.Destroy(root);}
        }

        [UnityTest] public IEnumerator CrossfadeReversalRetargetsLivePoseAndPreservesHistory()
        {
            var root=new GameObject("Reversible pages");root.SetActive(false);
            var driver=root.AddComponent<AuiLitPages>();
            driver.strip=new GameObject("Tabs",typeof(RectTransform),typeof(CanvasGroup)).GetComponent<CanvasGroup>();
            driver.strip.transform.SetParent(root.transform,false);
            driver.pages=new CanvasGroup[2];driver.tabs=new Button[2];
            for(int i=0;i<2;i++)
            {
                driver.pages[i]=new GameObject("Page "+i,typeof(RectTransform),typeof(CanvasGroup)).GetComponent<CanvasGroup>();
                driver.pages[i].transform.SetParent(root.transform,false);
                driver.tabs[i]=new GameObject("Tab "+i,typeof(RectTransform),typeof(Button)).GetComponent<Button>();
                driver.tabs[i].transform.SetParent(driver.strip.transform,false);
            }
            var a=(RectTransform)driver.pages[0].transform;var b=(RectTransform)driver.pages[1].transform;
            a.localScale=new Vector3(.8f,.9f,1);b.localScale=new Vector3(.7f,.8f,1);
            a.anchoredPosition=new Vector2(10,20);b.anchoredPosition=new Vector2(30,40);
            var sa=a.localScale;var sb=b.localScale;var pa=a.anchoredPosition;var pb=b.anchoredPosition;
            driver.enterEffect=new[]{0,3};driver.exitEffect=new[]{3,0};
            driver.enterDuration=new[]{.3f,.3f};driver.exitDuration=new[]{.3f,.3f};
            driver.scaleFactor=new[]{.8f,.9f};driver.slideOffset=new[]{new Vector2(12,8),new Vector2(-24,16)};
            driver.historyCapacity=4;
            try
            {
                root.SetActive(true);driver.Request(1);
                yield return new WaitForSeconds(.1f);
                float aa=driver.pages[0].alpha,ab=driver.pages[1].alpha;
                Vector3 liveA=a.localScale,liveB=b.localScale;
                Vector2 posA=a.anchoredPosition,posB=b.anchoredPosition;
                driver.Reverse();
                Assert.AreEqual(aa,driver.pages[0].alpha,.001f);Assert.AreEqual(ab,driver.pages[1].alpha,.001f);
                Assert.AreEqual(liveA,a.localScale);Assert.AreEqual(liveB,b.localScale);
                Assert.AreEqual(posA,a.anchoredPosition);Assert.AreEqual(posB,b.anchoredPosition);
                Assert.IsFalse(driver.strip.interactable);
                yield return new WaitForSeconds(.09f);
                driver.Reverse();
                yield return new WaitForSeconds(.36f);
                Assert.IsTrue(driver.pages[1].interactable);Assert.IsFalse(driver.pages[0].gameObject.activeSelf);
                Assert.AreEqual(sa,a.localScale);Assert.AreEqual(sb,b.localScale);
                Assert.AreEqual(pa,a.anchoredPosition);Assert.AreEqual(pb,b.anchoredPosition);
                driver.Back();
                yield return new WaitForSeconds(.36f);
                Assert.IsTrue(driver.pages[0].interactable);
                driver.Forward();
                yield return new WaitForSeconds(.36f);
                Assert.IsTrue(driver.pages[1].interactable);
            }
            finally{Object.Destroy(root);}
        }

        [UnityTest] public IEnumerator NestedPageRequestsRespectAncestorGateAndRetainDestination()
        {
            var root=new GameObject("Nested navigation");root.SetActive(false);
            AuiLitPages Group(GameObject owner,float duration)
            {
                var driver=owner.AddComponent<AuiLitPages>();
                driver.strip=new GameObject("Tabs",typeof(RectTransform),typeof(CanvasGroup)).GetComponent<CanvasGroup>();
                driver.strip.transform.SetParent(owner.transform,false);
                driver.pages=new CanvasGroup[2];driver.tabs=new Button[2];driver.duration=duration;
                for(int i=0;i<2;i++)
                {
                    driver.pages[i]=new GameObject("Page "+i,typeof(RectTransform),typeof(CanvasGroup)).GetComponent<CanvasGroup>();
                    driver.pages[i].transform.SetParent(owner.transform,false);
                    driver.tabs[i]=new GameObject("Tab "+i,typeof(RectTransform),typeof(Button)).GetComponent<Button>();
                    driver.tabs[i].transform.SetParent(driver.strip.transform,false);
                }
                return driver;
            }
            var outer=Group(root,.12f);
            var child=new GameObject("Nested host");child.transform.SetParent(outer.pages[0].transform,false);
            var inner=Group(child,.4f);inner.ancestorPages=new[]{outer.pages[0]};inner.parentPages=outer;inner.parentPageIndex=0;
            var toggle=new GameObject("Retained",typeof(RectTransform),typeof(Toggle)).GetComponent<Toggle>();
            toggle.transform.SetParent(inner.pages[1].transform,false);toggle.isOn=true;
            try
            {
                root.SetActive(true);
                Assert.IsTrue(inner.pages[0].gameObject.activeInHierarchy);
                outer.Request(1);inner.Request(1); // rejected even before ancestor becomes inactive
                Assert.IsFalse(inner.pages[1].gameObject.activeSelf);
                yield return new WaitForSeconds(.25f);
                outer.Request(0);inner.Request(1); // rejected during ancestor entry
                Assert.IsFalse(inner.pages[1].gameObject.activeSelf);
                yield return new WaitForSeconds(.25f);
                inner.Request(1);outer.Request(1); // leave while the child is in flight
                yield return new WaitForSeconds(.25f);
                Assert.IsFalse(child.activeInHierarchy);
                outer.Request(0);yield return new WaitForSeconds(.25f);
                Assert.IsTrue(inner.pages[1].gameObject.activeInHierarchy);
                Assert.IsFalse(inner.pages[0].gameObject.activeSelf);Assert.AreEqual(1,inner.pages[1].alpha,.001f);
                Assert.IsTrue(toggle.isOn);Assert.IsTrue(inner.strip.interactable);
                Assert.IsFalse(inner.tabs[1].interactable);
            }
            finally{Object.Destroy(root);}
        }

        [UnityTest] public IEnumerator HistoryTruncatesBranchesEvictsOldVisitsAndSurvivesDisable()
        {
            var root=new GameObject("History");root.SetActive(false);
            var driver=root.AddComponent<AuiLitPages>();
            CanvasGroup Group(string name)
            {
                var g=new GameObject(name,typeof(RectTransform),typeof(CanvasGroup)).GetComponent<CanvasGroup>();
                g.transform.SetParent(root.transform,false);return g;
            }
            Button ButtonAt(string name,Transform parent)
            {
                var b=new GameObject(name,typeof(RectTransform),typeof(Button)).GetComponent<Button>();
                b.transform.SetParent(parent,false);return b;
            }
            driver.strip=Group("Strip");
            driver.pages=new[]{Group("A"),Group("B"),Group("C")};
            driver.tabs=new[]{ButtonAt("A tab",driver.strip.transform),ButtonAt("B tab",driver.strip.transform),ButtonAt("C tab",driver.strip.transform)};
            var back=ButtonAt("Back",root.transform);var forward=ButtonAt("Forward",root.transform);
            driver.backButtons=new[]{back};driver.forwardButtons=new[]{forward};driver.historyCapacity=3;driver.duration=.04f;
            back.onClick.AddListener(driver.Back);forward.onClick.AddListener(driver.Forward);
            var ancestor=root.AddComponent<CanvasGroup>();driver.ancestorPages=new[]{ancestor};
            try
            {
                root.SetActive(true);Assert.IsFalse(back.interactable);Assert.IsFalse(forward.interactable);
                driver.Request(0);driver.Back();driver.Forward();
                Assert.IsFalse(back.interactable);
                driver.Request(1);driver.Request(2); // rejected while moving
                Assert.IsFalse(back.interactable);Assert.IsFalse(forward.interactable);
                yield return new WaitForSeconds(.12f);
                Assert.IsTrue(driver.pages[1].gameObject.activeSelf);Assert.IsTrue(back.interactable);
                driver.Request(2);yield return new WaitForSeconds(.12f);
                back.onClick.Invoke();yield return new WaitForSeconds(.12f);
                Assert.IsTrue(driver.pages[1].gameObject.activeSelf);Assert.IsTrue(forward.interactable);
                ancestor.interactable=false;driver.Back();driver.Forward();ancestor.interactable=true;
                Assert.IsTrue(driver.pages[1].gameObject.activeSelf);
                driver.Request(0);yield return new WaitForSeconds(.12f); // A,B,A; C discarded
                Assert.IsFalse(forward.interactable);
                driver.Request(2);yield return new WaitForSeconds(.12f); // B,A,C; oldest A evicted
                driver.Back();yield return new WaitForSeconds(.12f);
                Assert.IsTrue(driver.pages[0].gameObject.activeSelf);
                driver.Back();yield return new WaitForSeconds(.12f);
                Assert.IsTrue(driver.pages[1].gameObject.activeSelf);Assert.IsFalse(back.interactable);Assert.IsTrue(forward.interactable);
                driver.Forward();root.SetActive(false); // accepted visit settles on disable
                yield return new WaitForSeconds(.12f);root.SetActive(true);
                Assert.IsTrue(driver.pages[0].gameObject.activeSelf);Assert.IsTrue(back.interactable);Assert.IsTrue(forward.interactable);
                driver.Forward();yield return new WaitForSeconds(.12f);
                Assert.IsTrue(driver.pages[2].gameObject.activeSelf);Assert.IsFalse(forward.interactable);
            }
            finally{Object.Destroy(root);}
        }

        [UnityTest] public IEnumerator DisclosureAnimatesIntrinsicHeightAndSettlesOnInterruption()
        {
            var root=new GameObject("Disclosure",typeof(RectTransform),typeof(VerticalLayoutGroup));root.SetActive(false);
            var rect=(RectTransform)root.transform;rect.sizeDelta=new Vector2(300,400);
            var layout=root.GetComponent<VerticalLayoutGroup>();layout.childControlHeight=true;layout.childForceExpandHeight=false;
            layout.childControlWidth=true;layout.childForceExpandWidth=true;
            var header=new GameObject("Header",typeof(RectTransform),typeof(Toggle),typeof(LayoutElement)).GetComponent<Toggle>();
            header.transform.SetParent(rect,false);header.GetComponent<LayoutElement>().preferredHeight=32;header.isOn=false;
            var body=new GameObject("Body",typeof(RectTransform),typeof(VerticalLayoutGroup),typeof(LayoutElement),typeof(CanvasGroup),typeof(RectMask2D));
            body.transform.SetParent(rect,false);
            var bodyLayout=body.GetComponent<VerticalLayoutGroup>();bodyLayout.childControlHeight=true;bodyLayout.childForceExpandHeight=false;
            var child=new GameObject("Child",typeof(RectTransform),typeof(LayoutElement),typeof(Toggle));child.transform.SetParent(body.transform,false);
            child.GetComponent<LayoutElement>().preferredHeight=100;child.GetComponent<Toggle>().isOn=true;
            var driver=header.gameObject.AddComponent<AuiLitDisclosure>();driver.header=header;driver.body=(RectTransform)body.transform;
            driver.item=body.GetComponent<LayoutElement>();driver.gate=body.GetComponent<CanvasGroup>();driver.measureRoot=rect;
            driver.naturalMin=-1;driver.naturalPreferred=-1;driver.naturalFlexible=-1;driver.naturalInteractable=true;driver.naturalRaycasts=true;driver.duration=.18f;
            header.onValueChanged.AddListener(driver.Changed);
            try
            {
                root.SetActive(true);Assert.IsFalse(body.activeSelf);
                header.isOn=true;Assert.IsTrue(body.activeSelf);Assert.IsFalse(driver.gate.blocksRaycasts);
                yield return new WaitForSeconds(.06f);
                Assert.Greater(driver.item.preferredHeight,0);Assert.Less(driver.item.preferredHeight,100);
                header.isOn=false;yield return new WaitForSeconds(.04f);
                header.isOn=true;yield return new WaitForSeconds(.25f);
                Assert.IsTrue(body.activeSelf);Assert.IsTrue(driver.gate.interactable);Assert.AreEqual(-1,driver.item.preferredHeight);
                Assert.IsTrue(child.GetComponent<Toggle>().isOn);
                child.GetComponent<LayoutElement>().preferredHeight=146;
                LayoutRebuilder.ForceRebuildLayoutImmediate(rect);
                Assert.AreEqual(146,LayoutUtility.GetPreferredHeight(driver.body),.01f);
                header.isOn=false;root.SetActive(false);yield return new WaitForSeconds(.25f);root.SetActive(true);
                Assert.IsFalse(body.activeSelf);Assert.AreEqual(-1,driver.item.preferredHeight);
            }
            finally{Object.Destroy(root);}
        }

        [UnityTest] public IEnumerator NoticeRefreshesDwellAndCancelsOnDisable()
        {
            var root=new GameObject("Notices");root.SetActive(false);
            var panel=new GameObject("Notice",typeof(RectTransform),typeof(CanvasGroup));
            panel.transform.SetParent(root.transform,false);panel.SetActive(false);
            var owner=new GameObject("Driver");owner.transform.SetParent(root.transform,false);
            var driver=owner.AddComponent<AuiLitNotice>();driver.surface=panel.GetComponent<CanvasGroup>();driver.duration=.04f;driver.timeout=.20f;
            var unrelated=new GameObject("Unrelated",typeof(RectTransform),typeof(Button));unrelated.transform.SetParent(root.transform,false);
            try
            {
                root.SetActive(true);driver.Show();
                Assert.IsTrue(panel.activeSelf);Assert.IsFalse(driver.surface.blocksRaycasts);
                yield return new WaitForSeconds(.10f);
                Assert.IsTrue(driver.surface.interactable);Assert.IsTrue(unrelated.GetComponent<Button>().IsInteractable());
                driver.Show();yield return new WaitForSeconds(.14f);Assert.IsTrue(panel.activeSelf);
                yield return new WaitForSeconds(.18f);Assert.IsFalse(panel.activeSelf);
                driver.Show();driver.Hide();driver.Show();
                yield return new WaitForSeconds(.10f);Assert.IsTrue(panel.activeSelf);Assert.AreEqual(1f,driver.surface.alpha,.001f);
                root.SetActive(false);yield return new WaitForSeconds(.3f);root.SetActive(true);
                Assert.IsFalse(panel.activeSelf);driver.Show();
                yield return new WaitForSeconds(.10f);Assert.IsTrue(panel.activeSelf);
                driver.Hide();yield return new WaitForSeconds(.10f);Assert.IsFalse(panel.activeSelf);
            }
            finally{Object.Destroy(root);}
        }

        [UnityTest] public IEnumerator CrossfadePages(){yield return ExercisePages(false);}
        [UnityTest] public IEnumerator SequentialPages(){yield return ExercisePages(true);}
        private IEnumerator ExercisePages(bool sequential)
        {
            var root=new GameObject("Page group");root.SetActive(false);
            var driver=root.AddComponent<AuiLitPages>();
            driver.strip=new GameObject("Tabs",typeof(RectTransform),typeof(CanvasGroup)).GetComponent<CanvasGroup>();
            driver.strip.transform.SetParent(root.transform,false);
            driver.pages=new CanvasGroup[3];driver.tabs=new Button[3];
            for(int i=0;i<3;i++)
            {
                driver.pages[i]=new GameObject("Page "+i,typeof(RectTransform),typeof(CanvasGroup)).GetComponent<CanvasGroup>();
                driver.pages[i].transform.SetParent(root.transform,false);
                driver.tabs[i]=new GameObject("Tab "+i,typeof(RectTransform),typeof(Button)).GetComponent<Button>();
                driver.tabs[i].transform.SetParent(driver.strip.transform,false);
                int index=i;driver.tabs[i].onClick.AddListener(()=>driver.Request(index));
            }
            driver.defaultIndex=1;driver.duration=.4f;driver.sequential=sequential;
            var retained= new GameObject("Retained toggle",typeof(RectTransform),typeof(Toggle)).GetComponent<Toggle>();
            retained.transform.SetParent(driver.pages[1].transform,false);retained.isOn=false;
            try
            {
                root.SetActive(true);
                Assert.IsTrue(driver.pages[1].gameObject.activeSelf);
                Assert.IsFalse(driver.pages[0].gameObject.activeSelf);
                driver.Request(-1);driver.Request(3);driver.Request(1);
                Assert.IsTrue(driver.strip.blocksRaycasts);
                driver.tabs[0].onClick.Invoke();
                Assert.IsFalse(driver.strip.blocksRaycasts);Assert.IsFalse(driver.pages[1].interactable);
                Assert.IsTrue(driver.pages[0].gameObject.activeSelf);
                driver.Request(2); // ignore requests while gated
                yield return new WaitForSeconds(.1f);
                Assert.IsTrue(driver.pages[1].alpha<1);
                if(sequential)Assert.AreEqual(0,driver.pages[0].alpha,.001f);
                else Assert.Greater(driver.pages[0].alpha,0);
                yield return new WaitForSeconds(.45f);
                Assert.IsTrue(driver.pages[0].gameObject.activeSelf);
                Assert.IsFalse(driver.pages[1].gameObject.activeSelf);Assert.IsFalse(driver.pages[2].gameObject.activeSelf);
                Assert.IsTrue(driver.strip.blocksRaycasts);Assert.IsFalse(driver.tabs[0].interactable);
                driver.Request(1);root.SetActive(false);
                yield return new WaitForSeconds(.5f);
                root.SetActive(true);
                Assert.IsTrue(driver.pages[1].gameObject.activeSelf);Assert.AreEqual(1,driver.pages[1].alpha);
                Assert.IsFalse(driver.pages[0].gameObject.activeSelf);Assert.IsFalse(retained.isOn);
                Assert.IsTrue(driver.strip.blocksRaycasts);Assert.IsFalse(driver.tabs[1].interactable);
                Assert.IsEmpty(root.GetComponentsInChildren<Animator>(true));
            }
            finally{Object.Destroy(root);}
        }

        [UnityTest] public IEnumerator DelayExitReverseAndDisable()
        {
            var root=new GameObject("Presentation");root.SetActive(false);
            var child=new GameObject("Child");child.transform.SetParent(root.transform,false);
            var gate=root.AddComponent<CanvasGroup>();var group=child.AddComponent<CanvasGroup>();
            var driver=root.AddComponent<AuiLitPresentation>();
            driver.gate=gate;driver.gateAlpha=1;driver.targets=new[]{group};driver.alpha=new[]{.8f};driver.scale=new[]{Vector3.one};
            driver.enterDuration=new[]{.2f};driver.exitDuration=new[]{.2f};driver.enterDelay=new[]{.1f};driver.exitDelay=new[]{0f};
            driver.enterScale=new[]{true};driver.exitScale=new[]{true};driver.enterEase=new[]{2};driver.exitEase=new[]{1};driver.enterTime=.3f;driver.exitTime=.2f;
            try
            {
                root.SetActive(true);Assert.AreEqual(0,group.alpha,.001f);Assert.IsFalse(gate.blocksRaycasts);
                yield return new WaitForSeconds(.4f);Assert.AreEqual(.8f,group.alpha,.001f);Assert.IsTrue(gate.blocksRaycasts);
                driver.Exit();Assert.IsFalse(gate.blocksRaycasts);yield return new WaitForSeconds(.06f);driver.Enter();
                yield return new WaitForSeconds(.4f);Assert.AreEqual(.8f,group.alpha,.001f);Assert.IsTrue(gate.blocksRaycasts);
                driver.Exit();yield return new WaitForSeconds(.3f);Assert.AreEqual(0,gate.alpha,.001f);Assert.IsFalse(gate.blocksRaycasts);
                driver.Enter();root.SetActive(false);yield return new WaitForSeconds(.4f);Assert.IsFalse(gate.blocksRaycasts);
                root.SetActive(true);yield return new WaitForSeconds(.4f);Assert.AreEqual(1,gate.alpha,.001f);Assert.IsTrue(gate.blocksRaycasts);
                Assert.IsNull(root.GetComponent<Animator>());
            }
            finally{Object.Destroy(root);}
        }
    }
}
