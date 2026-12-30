// SPDX-License-Identifier: MPL-2.0
using System;
using System.IO;
using System.Linq;
using DeclarativeUGUI.Editor;
using NUnit.Framework;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace DeclarativeUGUI.Tests
{
    public sealed class SampleTests
    {
        [Test]
        public void BuildAllShippedExamplesAndRegenerateNestedPrefab()
        {
            Assert.That(TMP_Settings.defaultFontAsset,Is.Not.Null,"Import TMP Essential Resources first.");
            var package=UnityEditor.PackageManager.PackageInfo.FindForAssetPath("Packages/com.declarative.ugui/package.json");
            Assert.IsNotNull(package);
            string source=Path.Combine(package.resolvedPath,"Samples~/Native");
            string folder="Assets/DUI-Samples-"+Guid.NewGuid().ToString("N");
            AssetDatabase.CreateFolder("Assets",Path.GetFileName(folder));
            try
            {
                foreach(var file in Directory.GetFiles(source).Where(f=>!f.EndsWith(".meta")&&!f.EndsWith(".md"))) File.Copy(file,Path.Combine(folder,Path.GetFileName(file)));
                AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
                string audio=folder+"/AudioBrowser.aui";
                // A manual second import would hide a failed first bulk refresh.
                var prefab=AssetDatabase.LoadAssetAtPath<GameObject>(audio);
                Assert.IsNotNull(prefab);
                var scroll=prefab.GetComponentInChildren<ScrollRect>(true);Assert.IsNotNull(scroll);Assert.IsNotNull(scroll.content);Assert.AreEqual(7,scroll.content.childCount);
                var nested=prefab.GetComponentsInChildren<RectTransform>(true).Single(t=>t.name=="DUIPART|status|instance").gameObject;
                Assert.IsNotNull(nested.GetComponent<Button>());
                Assert.IsFalse(Directory.GetFiles(folder,"*.prefab").Any(p=>Path.GetFileName(p)!="StatusChip.prefab"),"Only the authored input prefab is allowed.");
                var second=PrefabAuthoring.Reimport(audio);Assert.IsNotNull(second.GetComponentInChildren<ScrollRect>(true));
                var hud=PrefabAuthoring.Reimport(folder+"/NativeHud.aui");Assert.IsNotNull(hud.GetComponentInChildren<GridLayoutGroup>(true));
                var baked=PrefabAuthoring.Reimport(folder+"/BakedCard.aui");Assert.IsEmpty(baked.GetComponentsInChildren<LayoutGroup>(true));
                var world=PrefabAuthoring.Reimport(audio);Assert.IsNotNull(world.GetComponentInChildren<Canvas>());
                Assert.IsNotNull(world.GetComponentInChildren<ScrollRect>(true));
                var staticWorld=PrefabAuthoring.Reimport(folder+"/BakedCard.aui");
                var staticPanel=(RectTransform)staticWorld.GetComponentInChildren<Canvas>().transform.GetChild(0);
                Assert.AreEqual(new Vector2(.5f,.5f),staticPanel.anchorMin);
                Assert.AreEqual(staticPanel.anchorMin,staticPanel.anchorMax);
                Assert.AreEqual(new Vector2(300,120),staticPanel.sizeDelta);
                Assert.IsEmpty(staticWorld.GetComponentsInChildren<LayoutGroup>(true));
                VerifyPlacedGeometry(world, new Vector2(720,450), "AudioBrowser");
                VerifyPlacedGeometry(PrefabAuthoring.Reimport(folder+"/NativeHud.aui"),new Vector2(480,270),"NativeHud");
                VerifyPlacedGeometry(staticWorld,new Vector2(300,120),"BakedCard");
                VerifyPlacedGeometry(PrefabAuthoring.Reimport(folder+"/MonitorPanel.aui"),new Vector2(500,300),"MonitorPanel");
                VerifySettings(PrefabAuthoring.Reimport(folder+"/SettingsPanel.aui"));
            }
            finally {AssetDatabase.DeleteAsset(folder);}
        }
        [Test]
        public void MonitorPanelRendersActualTextureAndChrome()
        {
            if(SystemInfo.graphicsDeviceType==UnityEngine.Rendering.GraphicsDeviceType.Null || UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline!=null)
                Assert.Ignore("Pixel check requires a graphics device and built-in renderer.");
            Assert.That(TMP_Settings.defaultFontAsset,Is.Not.Null,"Import TMP Essential Resources first.");
            var package=UnityEditor.PackageManager.PackageInfo.FindForAssetPath("Packages/com.declarative.ugui/package.json");
            string folder="Assets/DUI-Monitor-"+Guid.NewGuid().ToString("N");
            AssetDatabase.CreateFolder("Assets",Path.GetFileName(folder));
            GameObject instance=null,camGo=null; Texture2D read=null; RenderTexture rt=null;
            var old=RenderTexture.active;
            try
            {
                foreach(var name in new[]{"MonitorPanel.aui","Common.auis","MonitorSignal.png"})
                    File.Copy(Path.Combine(package.resolvedPath,"Samples~/Native",name),Path.Combine(folder,name));
                AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
                instance=(GameObject)PrefabUtility.InstantiatePrefab(PrefabAuthoring.Reimport(folder+"/MonitorPanel.aui"));
                instance.transform.position=new Vector3(300,300,300);
                var canvas=instance.GetComponentInChildren<Canvas>(); var panel=(RectTransform)canvas.transform.GetChild(0);
                camGo=new GameObject("Monitor sample render camera",typeof(Camera)); var cam=camGo.GetComponent<Camera>();
                cam.enabled=false; cam.orthographic=true; cam.orthographicSize=.17f;
                cam.transform.position=canvas.transform.position-Vector3.forward;
                cam.clearFlags=CameraClearFlags.SolidColor; cam.backgroundColor=Color.black; cam.cullingMask=1; cam.nearClipPlane=.01f; cam.farClipPlane=2;
                canvas.worldCamera=cam; rt=RenderTexture.GetTemporary(600,360,24,RenderTextureFormat.ARGB32); cam.targetTexture=rt;
                LayoutRebuilder.ForceRebuildLayoutImmediate(panel); Canvas.ForceUpdateCanvases();
                foreach(var tmp in instance.GetComponentsInChildren<TextMeshProUGUI>())tmp.ForceMeshUpdate();
                Canvas.ForceUpdateCanvases(); cam.Render(); RenderTexture.active=rt;
                read=new Texture2D(600,360,TextureFormat.RGBA32,false); read.ReadPixels(new Rect(0,0,600,360),0,0); read.Apply();
                var pixels=read.GetPixels32();
                Assert.Greater(pixels.Count(c=>c.g>95 && c.g>c.r*1.35f && c.g>c.b*.9f),100,"Real waveform/slider chrome must render.");
                Assert.Greater(pixels.Count(c=>c.r>170 && c.g>170 && c.b>170),30,"Sample TMP labels must render.");
                Assert.Greater(pixels.Count(c=>c.b>20 && c.b<100 && c.b>c.r*1.1f),1000,"Panel background must render.");
            }
            finally
            {
                RenderTexture.active=old;
                if(camGo!=null){camGo.GetComponent<Camera>().targetTexture=null;UnityEngine.Object.DestroyImmediate(camGo);}
                if(rt!=null)RenderTexture.ReleaseTemporary(rt);
                if(read!=null)UnityEngine.Object.DestroyImmediate(read);
                if(instance!=null)UnityEngine.Object.DestroyImmediate(instance);
                AssetDatabase.DeleteAsset(folder);
            }
        }
        static void VerifySettings(GameObject asset)
        {
            Assert.IsNotNull(asset);var instance=(GameObject)PrefabUtility.InstantiatePrefab(asset);
            try
            {
                var canvas=instance.GetComponentInChildren<Canvas>();var panel=(RectTransform)canvas.transform.GetChild(0);
                Canvas.ForceUpdateCanvases();LayoutRebuilder.ForceRebuildLayoutImmediate(panel);Canvas.ForceUpdateCanvases();
                var input=Find(instance,"presetName").GetComponent<TMP_InputField>();
                var empty=Find(instance,"newPreset").GetComponent<TMP_InputField>();
                var dropdown=Find(instance,"outputMode").GetComponent<TMP_Dropdown>();
                Assert.AreEqual("Late night",input.text);Assert.AreEqual(32,input.characterLimit);
                Assert.AreEqual("Enter a name",((TMP_Text)empty.placeholder).text);Assert.AreEqual("",empty.text);
                Assert.IsNotNull(input.textViewport.GetComponent<RectMask2D>());
                Assert.AreEqual(5,dropdown.options.Count);Assert.AreEqual(1,dropdown.value);Assert.AreEqual("Stereo",dropdown.captionText.text);
                Assert.IsFalse(dropdown.template.gameObject.activeSelf);Assert.IsNotNull(dropdown.template.GetComponentInChildren<Toggle>(true));
                Assert.IsNotNull(dropdown.template.GetComponent<ScrollRect>().content);Assert.IsFalse(dropdown.itemText.raycastTarget);
                int changes=0;input.onValueChanged.AddListener(_=>changes++);dropdown.onValueChanged.AddListener(_=>changes++);
                input.SetTextWithoutNotify("Quiet");dropdown.SetValueWithoutNotify(2);
                Assert.AreEqual(0,changes);Assert.AreEqual("Headphones",dropdown.captionText.text);
                input.text="Quiet mix";dropdown.value=0;Assert.AreEqual(2,changes);Assert.AreEqual("Mono",dropdown.captionText.text);
                foreach(var control in new[]{input.transform,empty.transform,dropdown.transform})Inside(panel,(RectTransform)control);
                var oldWidth=((RectTransform)input.transform).rect.width;var cr=(RectTransform)canvas.transform;
                var nameRow=Find(instance,"nameRow");
                var gap=nameRow.GetComponentsInChildren<LayoutElement>(true).Single(x=>x.name=="DUIPART|presetName|between-gap");
                Assert.IsTrue(gap.gameObject.activeSelf);
                float oldGap=((RectTransform)gap.transform).rect.width;
                var split=Find(instance,"outputRow");
                var outputLabel=Find(instance,"outputLabel");
                var output=(RectTransform)dropdown.transform;
                Assert.AreEqual(split.rect.width*.30f,outputLabel.rect.width,.1f);
                Assert.AreEqual(split.rect.width*.65f,output.rect.width,.1f);
                Assert.IsTrue(output.GetComponent<LayoutElement>().ignoreLayout);
                cr.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal,620);
                Canvas.ForceUpdateCanvases();LayoutRebuilder.ForceRebuildLayoutImmediate(panel);Canvas.ForceUpdateCanvases();
                Assert.AreEqual(oldWidth,((RectTransform)input.transform).rect.width,.1f);
                Assert.AreEqual(oldGap+100,((RectTransform)gap.transform).rect.width,.5f);
                Assert.AreEqual(split.rect.width*.30f,outputLabel.rect.width,.1f);
                Assert.AreEqual(split.rect.width*.65f,output.rect.width,.1f);
                Assert.AreEqual(split.rect.xMax,split.InverseTransformPoint(output.TransformPoint(new Vector3(output.rect.xMax,0,0))).x,.1f);
                Assert.AreEqual("Quiet mix",input.text);Assert.AreEqual(0,dropdown.value);
            }
            finally{UnityEngine.Object.DestroyImmediate(instance);}
        }
        static RectTransform Find(GameObject root,string id) => root.GetComponentsInChildren<RectTransform>(true)
            .Single(t=>t.name.StartsWith("DUI|"+id+"|",StringComparison.Ordinal));
        static Rect BoundsIn(RectTransform element,RectTransform relativeTo)
        {
            var corners=new Vector3[4]; element.GetWorldCorners(corners);
            var min=new Vector2(float.PositiveInfinity,float.PositiveInfinity);
            var max=new Vector2(float.NegativeInfinity,float.NegativeInfinity);
            foreach(var corner in corners)
            {
                Vector2 point=relativeTo.InverseTransformPoint(corner);
                min=Vector2.Min(min,point); max=Vector2.Max(max,point);
            }
            return Rect.MinMaxRect(min.x,min.y,max.x,max.y);
        }
        static void Inside(RectTransform parent,RectTransform child)
        {
            var b=BoundsIn(child,parent);var r=parent.rect;
            Assert.Greater(b.width,0,child.name);Assert.Greater(b.height,0,child.name);
            Assert.GreaterOrEqual(b.xMin,r.xMin-.5f,child.name+" left");
            Assert.LessOrEqual(b.xMax,r.xMax+.5f,child.name+" right");
            Assert.GreaterOrEqual(b.yMin,r.yMin-.5f,child.name+" bottom");
            Assert.LessOrEqual(b.yMax,r.yMax+.5f,child.name+" top");
        }
        static void Before(RectTransform left,RectTransform right,RectTransform relativeTo)
        {
            Assert.LessOrEqual(BoundsIn(left,relativeTo).xMax,BoundsIn(right,relativeTo).xMin+.5f,left.name+" overlaps "+right.name);
        }
        static void VerifySliderThumb(Slider slider,RectTransform root)
        {
            float old=slider.value;
            foreach(float t in new[]{0f,.5f,1f})
            {
                slider.SetValueWithoutNotify(Mathf.Lerp(slider.minValue,slider.maxValue,t));
                var bounds=BoundsIn(slider.handleRect,root);
                Assert.AreEqual(20,bounds.width,.5f,"Thumb width");
                Assert.AreEqual(20,bounds.height,.5f,"Thumb height must not grow with the slider row.");
                Assert.AreEqual(root.rect.center.y,bounds.center.y,.5f);
                Assert.AreEqual(Mathf.Lerp(root.rect.xMin+10,root.rect.xMax-10,t),bounds.center.x,.5f);
                Inside(root,slider.handleRect);
                Assert.AreEqual((root.rect.width-20)*t,slider.fillRect.rect.width,.5f,"Filled track must meet the thumb center.");
            }
            slider.SetValueWithoutNotify(old);
        }
        static void VerifyPlacedGeometry(GameObject asset,Vector2 size,string example)
        {
            Assert.IsFalse(asset.transform is RectTransform,"Scene placement must not depend on the outermost RectTransform's default overrides.");
            var instance=(GameObject)PrefabUtility.InstantiatePrefab(asset);
            try
            {
                var canvas=instance.GetComponentInChildren<Canvas>();
                var cr=(RectTransform)canvas.transform; var panel=(RectTransform)cr.GetChild(0);
                Canvas.ForceUpdateCanvases();
                LayoutRebuilder.ForceRebuildLayoutImmediate(panel);
                Canvas.ForceUpdateCanvases();
                LayoutRebuilder.ForceRebuildLayoutImmediate(panel);
                Assert.AreEqual(size.x,cr.rect.width,.1f,example+" Canvas width");
                Assert.AreEqual(size.y,cr.rect.height,.1f,example+" Canvas height");
                Assert.AreEqual(size.x,panel.rect.width,.1f,example+" panel width");
                Assert.AreEqual(size.y,panel.rect.height,.1f,example+" panel height");
                // The old pixel-presence test alone accepted a tiny background and overflow.
                // Verify all top-level controls stay within the authored panel; scroll content
                // is intentionally larger than its viewport and is tested separately.
                for(int i=0;i<panel.childCount;i++)
                {
                    var child=panel.GetChild(i) as RectTransform;
                    if(child!=null && child.gameObject.activeSelf) Inside(panel,child);
                }
                if(example=="NativeHud")
                {
                    var header=Find(instance,"header");
                    Before(Find(instance,"heading"),Find(instance,"refresh"),header);
                    var grid=Find(instance,"items");
                    var one=Find(instance,"one");var two=Find(instance,"two");var five=Find(instance,"five");
                    Before(one,two,grid);
                    Assert.AreEqual(BoundsIn(one,grid).yMax,BoundsIn(two,grid).yMax,.5f,"Tiles must share a row at 480 units.");
                    Assert.Less(BoundsIn(five,grid).yMax,BoundsIn(one,grid).yMax,"Fifth tile must wrap onto a new row.");
                    Assert.AreEqual(100,one.rect.width,.1f);
                    Assert.AreEqual(92,two.rect.width,.1f);
                    Assert.AreEqual(34,Find(instance,"three").rect.height,.1f);
                    Assert.AreEqual(new Vector2(100,40),grid.GetComponent<GridLayoutGroup>().cellSize);
                    Assert.AreEqual(100,((RectTransform)two.parent).rect.width,.1f);
                    cr.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal,360);
                    Canvas.ForceUpdateCanvases();LayoutRebuilder.ForceRebuildLayoutImmediate(panel);Canvas.ForceUpdateCanvases();
                    Assert.Less(BoundsIn(Find(instance,"four"),grid).yMax,BoundsIn(one,grid).yMax);
                    Assert.AreEqual(92,two.rect.width,.1f);
                    cr.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal,size.x);
                    Canvas.ForceUpdateCanvases();LayoutRebuilder.ForceRebuildLayoutImmediate(panel);Canvas.ForceUpdateCanvases();
                    foreach(string id in new[]{"one","two","three","four","five","six"}) Inside(grid,Find(instance,id));
                }
                else if(example=="AudioBrowser")
                {
                    var header=Find(instance,"header");
                    Before(Find(instance,"titleRegion"),Find(instance,"status"),header);
                    var tools=Find(instance,"tools");
                    Before(Find(instance,"previous"),Find(instance,"nowPlaying"),tools);
                    Before(Find(instance,"nowPlaying"),Find(instance,"next"),tools);
                    var scroll=instance.GetComponentInChildren<ScrollRect>();
                    Assert.Greater(scroll.viewport.rect.width,600,"Viewport must span the panel, not a default 100-unit rect.");
                    Assert.Greater(scroll.content.rect.height,scroll.viewport.rect.height,"Seven rows should scroll.");
                    Assert.IsNotNull(scroll.viewport.GetComponent<RectMask2D>());
                    var bar=scroll.verticalScrollbar;
                    Assert.IsNotNull(bar,"The actual browser must have a wired scrollbar.");
                    Assert.IsNotNull(bar.handleRect); Assert.IsNotNull(bar.targetGraphic);
                    Assert.AreEqual(ScrollRect.ScrollbarVisibility.AutoHideAndExpandViewport,scroll.verticalScrollbarVisibility);
                    Assert.Less(scroll.viewport.rect.width,((RectTransform)scroll.transform).rect.width-8,"Scrollbar must reserve a gutter, not overlay rows.");
                    scroll.verticalNormalizedPosition=1f; Canvas.ForceUpdateCanvases();
                    float before=scroll.content.anchoredPosition.y;
                    scroll.verticalNormalizedPosition=0f; Canvas.ForceUpdateCanvases();
                    Assert.Greater(scroll.content.anchoredPosition.y,before+20,"ScrollRect must move the real list content.");
                    scroll.Rebuild(CanvasUpdate.PostLayout);
                    Assert.AreEqual(0,bar.value,.02,"Scrollbar reflects scroll position.");
                    var slideArea=(RectTransform)bar.handleRect.parent;
                    Assert.AreEqual(Vector2.zero,bar.handleRect.sizeDelta,"Scrollbar anchors must be the only source of thumb size.");
                    Inside(slideArea,bar.handleRect);
                    Assert.AreEqual(slideArea.rect.height*bar.size,bar.handleRect.rect.height,.5f);
                    bar.value=1; Assert.AreEqual(1,scroll.verticalNormalizedPosition,.02,"Changing the handle value must drive the scroll position.");
                    Inside(slideArea,bar.handleRect);
                    Assert.AreEqual(slideArea.rect.height*bar.size,bar.handleRect.rect.height,.5f);
                    var row=(RectTransform)scroll.content.GetChild(0);
                    Assert.Greater(row.rect.width,600);
                    var copy=(RectTransform)row.GetChild(0);var play=(RectTransform)row.GetChild(1);
                    Before(copy,play,row); Inside(row,play);
                    // When all seven rows fit, the same viewport must regain the reserved gutter.
                    cr.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical,size.y+480);
                    Canvas.ForceUpdateCanvases(); LayoutRebuilder.ForceRebuildLayoutImmediate(panel); Canvas.ForceUpdateCanvases();
                    Assert.Greater(scroll.viewport.rect.height,scroll.content.rect.height);
                    Assert.AreEqual(((RectTransform)scroll.transform).rect.width,scroll.viewport.rect.width,.5f);
                    cr.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical,size.y);
                    Canvas.ForceUpdateCanvases(); LayoutRebuilder.ForceRebuildLayoutImmediate(panel); Canvas.ForceUpdateCanvases();
                    Assert.Less(scroll.viewport.rect.width,((RectTransform)scroll.transform).rect.width-8);
                }
                else if(example=="MonitorPanel")
                {
                    var monitor=Find(instance,"monitor"); var feed=Find(instance,"signal"); var overlay=Find(instance,"overlay");
                    var raw=feed.GetComponent<RawImage>(); Assert.IsNotNull(raw); Assert.IsNotNull(raw.texture);
                    Assert.AreEqual("MonitorSignal",raw.texture.name); Assert.IsFalse(raw.raycastTarget);
                    Assert.IsTrue(feed.GetComponent<LayoutElement>().ignoreLayout); Assert.IsTrue(overlay.GetComponent<LayoutElement>().ignoreLayout);
                    Assert.AreEqual(monitor.rect.width-16,feed.rect.width,.5f); Assert.AreEqual(monitor.rect.height-16,feed.rect.height,.5f);
                    Assert.AreEqual(feed.rect.width,overlay.rect.width,.5f); Assert.AreEqual(feed.rect.height,overlay.rect.height,.5f);
                    Assert.Less(feed.GetSiblingIndex(),overlay.GetSiblingIndex(),"Layer order must follow markup.");
                    Inside(monitor,feed); Inside(monitor,overlay);
                    var frame=monitor.GetComponentsInChildren<Image>(true).Single(im=>im.name=="DUIPART|monitor|border");
                    Assert.IsFalse(frame.raycastTarget); Assert.IsTrue(frame.GetComponent<LayoutElement>().ignoreLayout);
                    Assert.AreEqual(Image.Type.Sliced,monitor.GetComponent<Image>().type);
                    var slider=Find(instance,"gain").GetComponent<Slider>(); var toggle=Find(instance,"mute").GetComponent<Toggle>();
                    Assert.IsNotNull(slider.fillRect); Assert.IsNotNull(slider.handleRect); Assert.AreEqual(65,slider.value,.01f);
                    Assert.IsNotNull(toggle.graphic); Assert.IsFalse(toggle.isOn);
                    float oldHandle=slider.handleRect.anchorMin.x; int changed=0;
                    slider.onValueChanged.AddListener(v=>changed++); slider.value=85;
                    Assert.AreEqual(1,changed); Assert.Greater(slider.handleRect.anchorMin.x,oldHandle);
                    toggle.onValueChanged.AddListener(v=>changed++); toggle.isOn=true; Assert.IsTrue(toggle.isOn); Assert.AreEqual(2,changed);
                    var gain=(RectTransform)slider.transform;
                    VerifySliderThumb(slider,gain);
                    float oldWidth=feed.rect.width;
                    cr.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal,size.x+120);
                    Canvas.ForceUpdateCanvases(); LayoutRebuilder.ForceRebuildLayoutImmediate(panel); Canvas.ForceUpdateCanvases();
                    Assert.AreEqual(oldWidth+120,feed.rect.width,.5f,"Texture layer must track the native parent resize.");
                    Assert.AreEqual(feed.rect.width,overlay.rect.width,.5f);
                    VerifySliderThumb(slider,gain);
                    Assert.AreEqual(2,changed,"Silent geometry probes must not dispatch UnityEvents.");
                }
                else
                {
                    var line=Find(instance,"line");
                    Before(Find(instance,"copy"),Find(instance,"ok"),line);
                    Inside(panel,Find(instance,"ok"));
                }
            }
            finally {UnityEngine.Object.DestroyImmediate(instance);}
        }
    }
}
