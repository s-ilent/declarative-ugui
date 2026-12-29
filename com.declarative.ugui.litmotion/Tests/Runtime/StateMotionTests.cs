// SPDX-License-Identifier: MPL-2.0
using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using UnityEngine.TestTools;

namespace DeclarativeUGUI.LitMotionBackend.Tests
{
    public sealed class StateMotionTests
    {
        [UnityTest] public IEnumerator DelayedTooltipCancelsAndFlipsOnScaledCanvas()
        {
            var root=new GameObject("Tooltip view",typeof(RectTransform),typeof(Canvas));root.SetActive(false);
            var canvas=root.GetComponent<Canvas>();canvas.renderMode=RenderMode.WorldSpace;
            var rect=(RectTransform)root.transform;rect.sizeDelta=new Vector2(400,300);
            rect.localScale=Vector3.one*.002f;rect.localRotation=Quaternion.Euler(0,35,0);
            var es=new GameObject("Tooltip EventSystem",typeof(EventSystem));
            var texture=new Texture2D(1,1);
            var tokens=new Sprite[5];for(int i=1;i<5;i++)tokens[i]=Sprite.Create(texture,new Rect(0,0,1,1),Vector2.one*.5f);
            Image Img(string name,Transform parent)
            {var g=new GameObject(name,typeof(RectTransform),typeof(Image));g.transform.SetParent(parent,false);return g.GetComponent<Image>();}
            var art=Img("Trigger",rect);art.rectTransform.sizeDelta=new Vector2(80,40);art.rectTransform.anchoredPosition=new Vector2(160,110);
            var button=art.gameObject.AddComponent<Button>();var signal=Img("Signal",art.transform);
            button.targetGraphic=signal;button.spriteState=new SpriteState{highlightedSprite=tokens[1],pressedSprite=tokens[2],selectedSprite=tokens[3],disabledSprite=tokens[4]};
            button.transition=Selectable.Transition.SpriteSwap;
            var tip=Img("Tooltip",art.transform);tip.rectTransform.sizeDelta=new Vector2(120,60);tip.raycastTarget=false;
            var group=tip.gameObject.AddComponent<CanvasGroup>();group.alpha=0;group.blocksRaycasts=false;group.interactable=false;
            var gate=root.AddComponent<CanvasGroup>();
            var d=root.AddComponent<AuiLitStateMotion>();
            d.buttons=new[]{button};d.signals=new[]{signal};d.stateSprites=tokens;d.duration=new[]{.04f};d.firstTarget=new[]{0,1};
            d.alphaTargets=new[]{group};d.scaleTargets=new Transform[1];d.tintTargets=new Graphic[1];d.textTargets=new Graphic[1];d.spriteTargets=new Image[1];
            d.alpha=new[]{0f,1f,0f,1f,0f};d.scale=new Vector3[5];d.tint=new Color[5];d.text=new Color[5];d.sprites=new Sprite[5];
            d.frameImages=new Image[0];d.frameOwner=new int[0];d.frameOffset=new int[0];d.frameCount=new int[0];d.frameState=new int[0];d.frameRate=new float[0];d.frameBase=new Sprite[0];d.frames=new Sprite[0];
            d.tooltipRow=new[]{0};d.tooltipSide=new[]{3};d.tooltipGap=new[]{8f};d.tooltipDelay=new[]{.25f};d.tooltipViewport=new[]{true};
            try
            {
                root.SetActive(true);yield return null;
                var e=new PointerEventData(es.GetComponent<EventSystem>());
                button.OnPointerEnter(e);d.Refresh();Assert.AreEqual(0,group.alpha);
                yield return new WaitForSeconds(.08f);
                button.OnPointerExit(e);d.Refresh();yield return new WaitForSeconds(.32f);Assert.AreEqual(0,group.alpha);
                button.OnPointerEnter(e);d.Refresh();yield return new WaitForSeconds(.35f);
                Assert.AreEqual(1,group.alpha,.02f);
                var center=rect.InverseTransformPoint(tip.rectTransform.TransformPoint(tip.rectTransform.rect.center));
                Assert.AreEqual(52,center.x,.05f);Assert.AreEqual(110,center.y,.05f);
                art.rectTransform.anchoredPosition=new Vector2(-160,-140);d.Refresh();
                center=rect.InverseTransformPoint(tip.rectTransform.TransformPoint(tip.rectTransform.rect.center));
                Assert.AreEqual(-52,center.x,.05f);Assert.AreEqual(-120,center.y,.05f);
                gate.interactable=false;d.Refresh();Assert.AreEqual(0,group.alpha);
                gate.interactable=true;button.OnPointerExit(e);d.Refresh();
                button.OnSelect(new BaseEventData(es.GetComponent<EventSystem>()));d.Refresh();yield return new WaitForSeconds(.10f);
                Assert.AreEqual(1,group.alpha,.02f);
                root.SetActive(false);Assert.AreEqual(0,group.alpha);
            }
            finally
            {Object.Destroy(root);Object.Destroy(es);foreach(var sprite in tokens)if(sprite!=null)Object.Destroy(sprite);Object.Destroy(texture);}
        }

        [UnityTest] public IEnumerator NativeInputInterruptsTweensAndFramesRestore()
        {
            var root=new GameObject("State motion",typeof(RectTransform),typeof(Canvas));root.SetActive(false);
            var es=new GameObject("EventSystem",typeof(EventSystem));
            var texture=new Texture2D(1,1);texture.SetPixel(0,0,Color.white);texture.Apply();
            var stateSprites=new Sprite[5];for(int i=1;i<5;i++)stateSprites[i]=Sprite.Create(texture,new Rect(0,0,1,1),Vector2.one*.5f);
            Image Img(string name,Transform parent)
            {var g=new GameObject(name,typeof(RectTransform),typeof(Image));g.transform.SetParent(parent,false);return g.GetComponent<Image>();}
            var art=Img("Artwork",root.transform);var button=art.gameObject.AddComponent<Button>();var signal=Img("Signal",art.transform);
            var nav=button.navigation;nav.mode=Navigation.Mode.None;button.navigation=nav;
            signal.color=Color.clear;signal.raycastTarget=false;signal.rectTransform.sizeDelta=Vector2.zero;
            button.targetGraphic=signal;button.spriteState=new SpriteState{highlightedSprite=stateSprites[1],pressedSprite=stateSprites[2],selectedSprite=stateSprites[3],disabledSprite=stateSprites[4]};button.transition=Selectable.Transition.SpriteSwap;
            var visual=Img("Visual",art.transform);var group=visual.gameObject.AddComponent<CanvasGroup>();
            var sequence=Img("Sequence",art.transform);sequence.sprite=stateSprites[3];
            var gate=root.AddComponent<CanvasGroup>();
            var d=root.AddComponent<AuiLitStateMotion>();
            d.buttons=new[]{button};d.signals=new[]{signal};d.stateSprites=stateSprites;d.duration=new[]{.12f};d.firstTarget=new[]{0,1};
            d.alphaTargets=new[]{group};d.scaleTargets=new[]{visual.transform};d.tintTargets=new Graphic[]{visual};d.textTargets=new Graphic[]{null};d.spriteTargets=new Image[]{visual};
            d.alpha=new[]{0f,1f,.5f,.6f,.2f};d.scale=new[]{Vector3.one,Vector3.one*1.1f,Vector3.one*.9f,Vector3.one,Vector3.one};
            d.tint=new[]{Color.white,Color.red,Color.blue,Color.green,Color.gray};d.text=new Color[5];d.sprites=new[]{stateSprites[1],stateSprites[2],stateSprites[3],stateSprites[4],stateSprites[1]};
            d.frameImages=new[]{sequence};d.frameOwner=new[]{0};d.frameOffset=new[]{0};d.frameCount=new[]{2};d.frameState=new[]{1};d.frameRate=new[]{4f};d.frameBase=new[]{stateSprites[3]};d.frames=new[]{stateSprites[1],stateSprites[2]};
            try
            {
                root.SetActive(true);yield return null;Assert.AreEqual(0,group.alpha,.001f);
                var e=new PointerEventData(es.GetComponent<EventSystem>()){button=PointerEventData.InputButton.Left};
                button.OnPointerEnter(e);d.Refresh();yield return new WaitForSeconds(.16f);
                Assert.AreEqual(1,group.alpha,.02f);Assert.AreEqual(1.1f,visual.transform.localScale.x,.02f);Assert.AreEqual(Color.red,visual.color);Assert.AreEqual(stateSprites[2],visual.sprite);
                bool sawSecond=sequence.sprite==stateSprites[2];float deadline=Time.time+.6f;
                while(!sawSecond&&Time.time<deadline){yield return null;sawSecond=sequence.sprite==stateSprites[2];}
                Assert.IsTrue(sawSecond,"Active hover sequence must advance to its second frame.");
                button.OnPointerDown(e);d.Refresh();yield return new WaitForSeconds(.04f);
                button.OnPointerUp(e);button.OnPointerExit(e);d.Refresh();yield return new WaitForSeconds(.17f);
                Assert.AreEqual(0,group.alpha,.02f);Assert.AreEqual(1,visual.transform.localScale.x,.02f);Assert.AreEqual(stateSprites[3],sequence.sprite);
                // Programmatic parent gate changes must work without a pointer callback.
                gate.interactable=false;d.Refresh();yield return new WaitForSeconds(.17f);Assert.AreEqual(.2f,group.alpha,.02f);
                gate.interactable=true;d.Refresh();yield return new WaitForSeconds(.17f);Assert.AreEqual(0,group.alpha,.02f);
                button.OnSelect(new BaseEventData(es.GetComponent<EventSystem>()));d.Refresh();yield return new WaitForSeconds(.17f);Assert.AreEqual(.6f,group.alpha,.02f);
                button.OnDeselect(new BaseEventData(es.GetComponent<EventSystem>()));button.OnPointerEnter(e);d.Refresh();yield return new WaitForSeconds(.03f);
                root.SetActive(false);float stopped=group.alpha;yield return new WaitForSeconds(.2f);Assert.AreEqual(stopped,group.alpha,.001f);
                root.SetActive(true);yield return null;Assert.AreEqual(0,group.alpha,.02f);Assert.IsEmpty(root.GetComponentsInChildren<Animator>());
            }
            finally
            {Object.Destroy(root);Object.Destroy(es);foreach(var sprite in stateSprites)if(sprite!=null)Object.Destroy(sprite);Object.Destroy(texture);}
        }
    }
}
