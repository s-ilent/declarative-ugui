// SPDX-License-Identifier: MPL-2.0
using System;
using System.Collections.Generic;
using System.Linq;
using Armagan.AUI.Core;
using TMPro;
using UnityEditor;
using UnityEditor.AssetImporters;
using UnityEngine;
using UnityEngine.UI;
using Object=UnityEngine.Object;

namespace DeclarativeUGUI.Editor
{
    // Flattened, immutable import-time description. The same payload feeds both
    // optional runtime engines. Five values per property row, indexed by state.
    public sealed class TweenMotionPlan
    {
        public GameObject Root;
        public Button[] Buttons;
        public Image[] Signals;
        public Sprite[] StateSprites;
        public float[] Duration;
        public int[] FirstTarget;
        public CanvasGroup[] AlphaTargets;
        public Transform[] ScaleTargets;
        public Graphic[] TintTargets, TextTargets;
        public Image[] SpriteTargets;
        public float[] Alpha;
        public Vector3[] Scale;
        public Color[] Tint, Text;
        public Sprite[] Sprites;
        public Image[] FrameImages;
        public int[] FrameOwner, FrameOffset, FrameCount, FrameState;
        public float[] FrameRate;
        public Sprite[] FrameBase, Frames;
        public int[] TooltipRow, TooltipSide;
        public float[] TooltipDelay, TooltipGap;
        public bool[] TooltipViewport;
    }
    public abstract class ViewTweenMotionBackend
    {
        public abstract PresentationBackend Kind {get;}
        public abstract void Bake(AssetImportContext ctx,TweenMotionPlan plan);
        public static ViewTweenMotionBackend Find(PresentationBackend kind)
        {
            var matches=TypeCache.GetTypesDerivedFrom<ViewTweenMotionBackend>().Where(t=>!t.IsAbstract)
                .Select(t=>(ViewTweenMotionBackend)Activator.CreateInstance(t)).Where(t=>t.Kind==kind).ToArray();
            if(matches.Length>1)throw new InvalidOperationException("Duplicate state motion backend: "+kind);
            return matches.FirstOrDefault();
        }
    }
    internal static class TweenMotionBaker
    {
        internal static readonly string[] States={"normal","hover","pressed","selected","disabled"};
        internal static void Bake(AssetImportContext ctx,AuiCompileResult r,Dictionary<int,GameObject> objects,PresentationBackend backend)
        {
            if(backend==PresentationBackend.Animator)
            {
                if(r.Doc.Nodes.Any(NativeTooltip.Enhanced))
                    throw new InvalidOperationException("Delayed or viewport-aware tooltips require LitMotion or VRCTween. Animator supports fixed immediate tooltips.");
                NativeMotionBaker.Bake(ctx,r,objects);return;
            }
            var owners=r.Doc.Nodes.Where(n=>NativeMotion.Button(n)||(NativeMotion.HasFrames(n)&&NativeMotion.Owner(n)==null)).ToArray();
            if(owners.Length==0)return;
            var adapter=ViewTweenMotionBackend.Find(backend);
            if(adapter==null)throw new InvalidOperationException("Install the optional "+backend+" state motion backend package.");
            // Native Selectable continues to resolve pointer/selection/interactability.
            // SpriteSwap publishes its resolved state to a zero-area, non-raycast Image.
            // Unlike EventTrigger this does not capture drag/scroll events from parents.
            var assets=new List<KeyValuePair<string,Object>>();
            var stateSprites=new Sprite[5]; // normal is null; the four others are distinct identity tokens
            try
            {
                if(owners.Any(NativeMotion.Button))
                {
                    var texture=new Texture2D(1,1,TextureFormat.RGBA32,false){name="motion-signal-texture",filterMode=FilterMode.Point};
                    assets.Add(new KeyValuePair<string,Object>(texture.name,texture));texture.SetPixel(0,0,Color.clear);texture.Apply(false,false);
                    for(int i=1;i<5;i++)
                    {
                        var sprite=Sprite.Create(texture,new Rect(0,0,1,1),new Vector2(.5f,.5f),100,0,SpriteMeshType.FullRect);
                        sprite.name="motion-signal-"+States[i];stateSprites[i]=sprite;assets.Add(new KeyValuePair<string,Object>(sprite.name,sprite));
                    }
                }
                var buttons=new List<Button>();var signals=new List<Image>();var durations=new List<float>();var first=new List<int>();
                var alphaTargets=new List<CanvasGroup>();var scaleTargets=new List<Transform>();var tintTargets=new List<Graphic>();var textTargets=new List<Graphic>();var spriteTargets=new List<Image>();
                var alpha=new List<float>();var scale=new List<Vector3>();var tint=new List<Color>();var text=new List<Color>();var sprites=new List<Sprite>();
                var frameImages=new List<Image>();var frameOwner=new List<int>();var frameOffset=new List<int>();var frameCount=new List<int>();var frameState=new List<int>();var frameRate=new List<float>();var frameBase=new List<Sprite>();var frames=new List<Sprite>();
                var tooltipRow=Enumerable.Repeat(-1,owners.Length).ToArray();
                var tooltipSide=new int[owners.Length];var tooltipDelay=new float[owners.Length];
                var tooltipGap=new float[owners.Length];var tooltipViewport=new bool[owners.Length];
                for(int oi=0;oi<owners.Length;oi++)
                {
                    var n=owners[oi];var go=objects[n.Index];bool button=NativeMotion.Button(n);
                    var control=button?go.GetComponent<Button>():null;
                    buttons.Add(control);signals.Add(control!=null?MakeSignal(control,stateSprites,n.Id):null);
                    durations.Add(button?NativeMotion.Duration(r.Styles[n.Index]):0);
                    first.Add(alphaTargets.Count);
                    int initial=control!=null&&!control.interactable?4:0;
                    foreach(var target in button?r.Doc.Nodes.Where(t=>NativeMotion.Owner(t)==n):new[]{n})
                    {
                        var obj=objects[target.Index];var style=r.Styles[target.Index];var props=NativeMotion.Properties(style).ToArray();
                        if(style.Has("scale"))obj.transform.localScale=Vector3.one*style.Scale;
                        if(props.Length!=0)
                        {
                            CanvasGroup group=null;
                            if(props.Contains("opacity"))
                            {
                                group=obj.GetComponent<CanvasGroup>();
                                if(group==null)group=obj.AddComponent<CanvasGroup>();
                            }
                            var tr=props.Contains("scale")?obj.transform:null;
                            var image=props.Contains("background")?obj.GetComponent<Image>():null;
                            Graphic label=null;
                            if(props.Contains("color"))
                            {
                                label=obj.GetComponent<TextMeshProUGUI>();
                                if(label==null)
                                {
                                    var part=obj.transform.Find("DUIPART|"+target.Id+"|label");
                                    if(part!=null)label=part.GetComponent<TextMeshProUGUI>();
                                }
                                if(label==null)throw new InvalidOperationException("State motion text target has no generated label: "+target.Id);
                            }
                            if(NativeTooltip.Enhanced(target))
                            {
                                tooltipRow[oi]=alphaTargets.Count;tooltipSide[oi]=NativeTooltip.Side(target);
                                tooltipDelay[oi]=NativeTooltip.Delay(target);tooltipGap[oi]=NativeTooltip.Gap(target);
                                tooltipViewport[oi]=NativeTooltip.Viewport(target);
                            }
                            alphaTargets.Add(group);scaleTargets.Add(tr);tintTargets.Add(image);textTargets.Add(label);spriteTargets.Add(target.Tag!="image"&&!AuiSdfMorph.Uses(style)?image:null);
                            var baseTint=image!=null?image.color:Color.white;var baseSprite=image!=null?image.sprite:null;
                            var baseText=style.Color("color",out var c)?ColorOf(c):Color.white;
                            for(int state=0;state<5;state++)
                            {
                                string key=States[state];
                                float a=Number(style,key,"opacity",style.Opacity);float k=Number(style,key,"scale",style.Scale);
                                var tc=style.GetState(key,"color");var lc=tc!=null&&AuiColor.TryParse(tc,out var cv)?ColorOf(cv):baseText;
                                var bc=baseTint;var sp=baseSprite;var b=style.GetState(key,"background");
                                if(b!=null&&AuiBackground.TryParse(b,out var bg))
                                {bc=bg.IsNone?Color.clear:ColorOf(bg.Color);if(target.Tag!="image")sp=bg.IsNone||bg.Sprite==null?null:AuthoringCompiler.LoadSprite(ctx.assetPath,bg.Sprite);}
                                bc=SdfPanelMaterials.StateTint(style,key,bc);
                                alpha.Add(a);scale.Add(Vector3.one*k);tint.Add(bc);text.Add(lc);sprites.Add(sp);
                                if(state==initial)
                                {
                                    if(group!=null)group.alpha=a;if(tr!=null)tr.localScale=Vector3.one*k;
                                    if(image!=null){image.color=bc;if(target.Tag!="image")image.sprite=sp;}
                                    if(label!=null)label.color=lc;
                                }
                            }
                        }
                        if(NativeMotion.HasFrames(target))
                        {
                            var image=obj.GetComponent<Image>();var images=NativeMotion.Frames(target).Select(path=>AuthoringCompiler.LoadSprite(ctx.assetPath,path)).ToArray();
                            frameImages.Add(image);frameOwner.Add(oi);frameOffset.Add(frames.Count);frameCount.Add(images.Length);
                            string state=target.Get("frame-state","all");frameState.Add(state=="all"?-1:Array.IndexOf(States,state));
                            frameRate.Add(NativeMotion.FrameRate(target));frameBase.Add(image.sprite);frames.AddRange(images);
                            if(NativeMotion.Plays(target,States[initial]))image.sprite=images[0];
                        }
                    }
                }
                first.Add(alphaTargets.Count);
                var plan=new TweenMotionPlan{Root=objects[r.Doc.Root.Index],Buttons=buttons.ToArray(),Signals=signals.ToArray(),StateSprites=stateSprites,Duration=durations.ToArray(),FirstTarget=first.ToArray(),AlphaTargets=alphaTargets.ToArray(),ScaleTargets=scaleTargets.ToArray(),TintTargets=tintTargets.ToArray(),TextTargets=textTargets.ToArray(),SpriteTargets=spriteTargets.ToArray(),Alpha=alpha.ToArray(),Scale=scale.ToArray(),Tint=tint.ToArray(),Text=text.ToArray(),Sprites=sprites.ToArray(),FrameImages=frameImages.ToArray(),FrameOwner=frameOwner.ToArray(),FrameOffset=frameOffset.ToArray(),FrameCount=frameCount.ToArray(),FrameState=frameState.ToArray(),FrameRate=frameRate.ToArray(),FrameBase=frameBase.ToArray(),Frames=frames.ToArray()};
                plan.TooltipRow=tooltipRow;plan.TooltipSide=tooltipSide;plan.TooltipDelay=tooltipDelay;plan.TooltipGap=tooltipGap;plan.TooltipViewport=tooltipViewport;
                adapter.Bake(ctx,plan);
                foreach(var item in assets)ctx.AddObjectToAsset(item.Key,item.Value);
            }
            catch
            {
                foreach(var item in assets)if(item.Value!=null&&!EditorUtility.IsPersistent(item.Value))Object.DestroyImmediate(item.Value);
                throw;
            }
        }
        internal static void BakeSounds(string source,AuiCompileResult r,Dictionary<int,GameObject> objects)
        {
            var clips=new Dictionary<AudioClip,AudioSource>();
            foreach(var n in r.Doc.Nodes.Where(n=>n.Tag=="button"&&n.HasAttribute("click-sound")))
            {
                var clip=AuthoringCompiler.Load<AudioClip>(source,n.Get("click-sound"));
                if(clip==null)throw new InvalidOperationException("Click sound not found: "+n.Get("click-sound"));
                if(!clips.TryGetValue(clip,out var audio))
                {
                    var go=new GameObject("DUIPART|"+n.Id+"|click-sound",typeof(RectTransform),typeof(LayoutElement),typeof(AudioSource));
                    go.transform.SetParent(objects[r.Doc.Root.Index].transform,false);
                    go.GetComponent<LayoutElement>().ignoreLayout=true;
                    audio=go.GetComponent<AudioSource>();audio.clip=clip;audio.playOnAwake=false;audio.loop=false;audio.spatialBlend=0;
                    clips.Add(clip,audio);
                }
                UnityEditor.Events.UnityEventTools.AddPersistentListener(objects[n.Index].GetComponent<Button>().onClick,audio.Play);
            }
        }
        static float Number(AuiResolvedStyle style,string state,string property,float fallback)
        {var v=style.GetState(state,property);return v!=null&&AuiNum.TryParse(v,out var n)?n:fallback;}
        static Color ColorOf(AuiColor c)=>new Color(c.R,c.G,c.B,c.A);
        static Image MakeSignal(Button button,Sprite[] sprites,string id)
        {
            var go=new GameObject("DUIPART|"+id+"|state-signal",typeof(RectTransform),typeof(Image),typeof(LayoutElement));
            go.transform.SetParent(button.transform,false);go.layer=button.gameObject.layer;
            var rt=(RectTransform)go.transform;rt.anchorMin=rt.anchorMax=rt.pivot=new Vector2(.5f,.5f);rt.sizeDelta=Vector2.zero;rt.anchoredPosition3D=Vector3.zero;
            go.GetComponent<LayoutElement>().ignoreLayout=true;
            var image=go.GetComponent<Image>();image.color=Color.clear;image.raycastTarget=false;image.canvasRenderer.cullTransparentMesh=true;
            button.targetGraphic=image;
            button.spriteState=new SpriteState{highlightedSprite=sprites[1],pressedSprite=sprites[2],selectedSprite=sprites[3],disabledSprite=sprites[4]};
            button.transition=Selectable.Transition.SpriteSwap;
            return image;
        }
    }
}
