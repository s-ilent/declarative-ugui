// SPDX-License-Identifier: MPL-2.0
using System;
using System.Collections.Generic;
using System.Linq;
using Armagan.AUI.Core;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace DeclarativeUGUI.Editor
{
    /// <summary>Only built-in components are emitted. Identity lives in reserved, globally unique names,
    /// not a MonoBehaviour or an SDK dependency. All source validation precedes hierarchy edits.</summary>
    public sealed class HierarchyWriter
    {
        public const string RootPrefix = "DUIROOT|";
        const string NodePrefix = "DUI|";
        const string PartPrefix = "DUIPART|";
        readonly AuiCompileResult result;
        readonly string path, guid;
        readonly bool undo, baked;
        readonly Typography typography;
        readonly SdfPanelMaterials sdf;
        internal readonly Dictionary<int,GameObject> BuiltNodes=new Dictionary<int,GameObject>();
        readonly Dictionary<string, GameObject> existing = new Dictionary<string, GameObject>(StringComparer.Ordinal);
        readonly Dictionary<string, AuiNode> desired = new Dictionary<string, AuiNode>(StringComparer.Ordinal);
        readonly List<GameObject> obsolete = new List<GameObject>();
        readonly Dictionary<string,GameObject> flowSlots=new Dictionary<string,GameObject>(StringComparer.Ordinal);
        readonly HashSet<GameObject> retainedSlots=new HashSet<GameObject>();
        readonly Dictionary<string,GameObject> betweenGaps=new Dictionary<string,GameObject>(StringComparer.Ordinal);
        readonly HashSet<GameObject> retainedGaps=new HashSet<GameObject>();
        public HierarchyWriter(string path, AuiCompileResult result, bool undo, TMP_FontAsset defaultFont = null, string sourceGuid = null, UnityEditor.AssetImporters.AssetImportContext importContext = null)
        {
            if (result.HasErrors) throw new InvalidOperationException("Cannot emit a view with diagnostics.");
            this.path = path; this.result = result; this.undo = undo;
            guid = sourceGuid ?? AssetDatabase.AssetPathToGUID(path);
            typography = new Typography(path,result,defaultFont);
            sdf=new SdfPanelMaterials(path,importContext);
            if (string.IsNullOrEmpty(guid)) throw new InvalidOperationException("Source must be an imported Unity asset.");
            baked = result.Doc.Root.Get("backend") == "baked";
            // Options are dropdown data, not independently emitted objects.
            // Their IDs are optional; never use them as hierarchy dictionary keys.
            foreach (var n in result.Doc.Nodes)
                if(n.Tag!="option")desired.Add(n.Id,n);
        }
        public static string RootGuid(GameObject go)
        {
            if (go == null) return null;
            if (go.name.StartsWith(RootPrefix,StringComparison.Ordinal))
            { var parts=go.name.Split('|'); if(parts.Length==3)return parts[1]; }
            foreach(var child in Children(go.transform))
                if(child.name.StartsWith("DUIPART|source|",StringComparison.Ordinal))
                { var parts=child.name.Split('|'); if(parts.Length==4)return parts[2]; }
            return null;
        }
        string RootName => RootPrefix + guid + "|" + result.Doc.Root.Id;
        internal string RootObjectName => RootName;
        string SourceMarker => "DUIPART|source|"+guid+"|"+result.Doc.Root.Id;
        static string NodeName(AuiNode n) => NodePrefix + n.Id + "|" + n.Tag;
        static string PartName(AuiNode n,string role) => PartPrefix + n.Id + "|" + role;
        static string NodeId(GameObject go)
        {
            if (!go.name.StartsWith(NodePrefix,StringComparison.Ordinal)) return null;
            var a = go.name.Split('|'); if (a.Length != 3) throw new InvalidOperationException("Malformed generated name: " + go.name);
            return a[1];
        }
        static bool IsPart(GameObject go) => go.name.StartsWith(PartPrefix,StringComparison.Ordinal);
        static bool IsInstancePart(GameObject go) => IsPart(go) && go.name.EndsWith("|instance",StringComparison.Ordinal);
        static bool IsOpaquePart(GameObject go) => IsInstancePart(go);
        static IEnumerable<GameObject> Children(Transform parent)
        {
            for (int i=0; i<parent.childCount; i++) yield return parent.GetChild(i).gameObject;
        }
        void Collect(Transform t)
        {
            foreach (var child in Children(t))
            {
                string id = NodeId(child);
                if (id != null)
                {
                    if (existing.ContainsKey(id)) throw new InvalidOperationException("Duplicate generated ID in hierarchy: " + id);
                    existing.Add(id,child); Collect(child.transform);
                }
                else if (IsPart(child) && !IsOpaquePart(child))
                {
                    if(child.name.EndsWith("|flow-slot",StringComparison.Ordinal))
                    {
                        if(flowSlots.ContainsKey(child.name))throw new InvalidOperationException("Duplicate native flow slot "+child.name);
                        flowSlots.Add(child.name,child);
                    }
                    if(child.name.EndsWith("|between-gap",StringComparison.Ordinal))
                    {
                        if(betweenGaps.ContainsKey(child.name))throw new InvalidOperationException("Duplicate native distribution gap "+child.name);
                        betweenGaps.Add(child.name,child);
                    }
                    Collect(child.transform);
                }
                // Hand-authored children and nested prefab interiors are opaque.
            }
        }
        static GameObject FindPart(GameObject owner,string name)
        {
            GameObject found=null;
            var parent=owner.transform;
            for(int i=0;i<parent.childCount;i++)
            {
                var child=parent.GetChild(i);
                if(child.name!=name)continue;
                if(found!=null)throw new InvalidOperationException("Duplicate generated part: "+name);
                found=child.gameObject;
            }
            return found;
        }
        public void Preflight(GameObject root)
        {
            existing.Clear(); obsolete.Clear();flowSlots.Clear();retainedSlots.Clear();betweenGaps.Clear();retainedGaps.Clear();
            if (root == null) return;
            if ((root.name != RootName && FindPart(root,SourceMarker)==null) || !(root.transform is RectTransform)) throw new InvalidOperationException("Output root belongs to a different source or root ID. Do not rename generated objects.");
            Collect(root.transform);
            foreach (var pair in existing)
            {
                if (!desired.TryGetValue(pair.Key,out var n)) { obsolete.Add(pair.Value); continue; }
                if (n == result.Doc.Root || pair.Value.name != NodeName(n) || !(pair.Value.transform is RectTransform)) throw new InvalidOperationException("ID/tag conflict at '" + pair.Key + "'. Change the ID for a deliberately different control.");
                if (n.Tag == "prefab")
                {
                    var instance = FindPart(pair.Value,PartName(n,"instance"));
                    if (instance != null && PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(instance) != AuthoringCompiler.AssetPath(path,n.Get("src")))
                        throw new InvalidOperationException("Prefab source changed for '" + n.Id + "'. Use a new ID or explicitly replace the nested instance.");
                }
            }
            foreach (var go in obsolete) CheckDelete(go);
            foreach(var pair in flowSlots)
            {
                var id=pair.Key.Split('|')[1];
                if(baked||!desired.TryGetValue(id,out var owner)||NativeAuthoring.PercentFlowItem(result,owner)||NativeAuthoring.FixedWrapItem(result,owner)||!NativeAuthoring.NeedsFlowSlot(result.Styles[owner.Index]))
                    CheckDelete(pair.Value);
                else if(owner.Parent==null||!NativeAuthoring.UsesMeasuredWidthSlot(result.Styles[owner.Index],result.Styles[owner.Parent.Index]))
                    foreach(string role in new[]{"measure-leading","measure-trailing"})
                    {
                        var part=FindPart(pair.Value,PartName(owner,role));
                        if(part!=null)CheckDelete(part);
                    }
            }
            foreach(var pair in betweenGaps)
            {
                var id=pair.Key.Split('|')[1];
                if(baked||!desired.TryGetValue(id,out var owner)||owner.Parent==null||
                    result.Styles[owner.Parent.Index].Justify!="space-between"||NativeAuthoring.PercentFlowHost(result,owner.Parent)||
                    !NativeAuthoring.SpaceBetweenItem(owner,result.Styles[owner.Index]))
                    CheckDelete(pair.Value);
            }
            foreach (var n in result.Doc.Nodes)
            {
                if(n.Tag=="option")continue;
                var go = n==result.Doc.Root ? root : existing.TryGetValue(n.Id,out var g) ? g : null;
                if (go == null) continue;
                // Check helper names before mutation. Nested prefab interiors are not inspected.
                if (NativeAuthoring.IsButton(n)) FindPart(go,PartName(n,"label"));
                if (!NativeAuthoring.Keep(n,"layout") && n.Tag!="scroll" && NativeAuthoring.Container(n)) CheckLayoutComponents(go);
                if (n.Tag=="scroll") { var v=FindPart(go,PartName(n,"viewport")); if (v!=null) { var content=FindPart(v,PartName(n,"content")); if(content!=null && !NativeAuthoring.Keep(n,"layout")) CheckLayoutComponents(content); } }
            }
        }
        static void CheckLayoutComponents(GameObject go)
        {
            foreach(var g in go.GetComponents<LayoutGroup>())
                if(g.GetType()!=typeof(HorizontalLayoutGroup) && g.GetType()!=typeof(VerticalLayoutGroup) && g.GetType()!=typeof(GridLayoutGroup))
                    throw new InvalidOperationException("Hand-authored LayoutGroup on " + go.name + "; use keep=layout.");
        }
        void CheckDelete(GameObject go)
        {
            // A surviving generated child may be moved away before its old parent is deleted.
            foreach (var c in go.GetComponents<Component>())
            {
                if (c == null) throw new InvalidOperationException("Deletion conflict: missing script on " + go.name);
                Type t=c.GetType();
                if (t != typeof(RectTransform) && t != typeof(CanvasRenderer) && t != typeof(Image) && t != typeof(RawImage) && t != typeof(TextMeshProUGUI) && t != typeof(LayoutElement) && t != typeof(HorizontalLayoutGroup) && t != typeof(VerticalLayoutGroup) && t != typeof(GridLayoutGroup) && t != typeof(ContentSizeFitter) && t != typeof(RectMask2D) && t != typeof(ScrollRect) && t != typeof(Scrollbar) && t != typeof(Slider) && t != typeof(Toggle) && t != typeof(Button) && t != typeof(TMP_InputField) && t != typeof(TMP_Dropdown))
                    throw new InvalidOperationException("Deletion conflict: hand-authored component " + t.Name + " on " + go.name + ". Move it or delete explicitly.");
                if (c is Button b && b.onClick.GetPersistentEventCount() != 0 || c is ScrollRect sc && sc.onValueChanged.GetPersistentEventCount() != 0 || c is Scrollbar sb && sb.onValueChanged.GetPersistentEventCount() != 0 || c is Slider sl && sl.onValueChanged.GetPersistentEventCount()!=0 || c is Toggle tg && tg.onValueChanged.GetPersistentEventCount()!=0 || c is TMP_Dropdown dd && dd.onValueChanged.GetPersistentEventCount()!=0 || c is TMP_InputField input && (input.onValueChanged.GetPersistentEventCount()!=0 || input.onEndEdit.GetPersistentEventCount()!=0 || input.onSubmit.GetPersistentEventCount()!=0 || input.onSelect.GetPersistentEventCount()!=0 || input.onDeselect.GetPersistentEventCount()!=0))
                    throw new InvalidOperationException("Deletion conflict: persistent UnityEvent on " + go.name + ". Clear or delete explicitly.");
            }
            foreach (var child in Children(go.transform))
            {
                var id=NodeId(child);
                if (id!=null && desired.ContainsKey(id)) continue;
                if (IsInstancePart(child)) continue; // explicit removal of the enclosing prefab wrapper
                if (id==null && !IsPart(child)) throw new InvalidOperationException("Deletion conflict: hand-authored child " + child.name + " under " + go.name);
                CheckDelete(child);
            }
        }
        void Record(Object o) { if (undo) Undo.RecordObject(o,"Regenerate declarative UI"); }
        void Dirty(Object o) { if(!undo)return; EditorUtility.SetDirty(o); if (PrefabUtility.IsPartOfPrefabInstance(o)) PrefabUtility.RecordPrefabInstancePropertyModifications(o); }
        T Ensure<T>(GameObject go) where T:Component
        {
            var c=go.GetComponent<T>();
            if (c==null) c=undo ? Undo.AddComponent<T>(go) : go.AddComponent<T>();
            Record(c); return c;
        }
        void Delete(Object obj) { if (undo) Undo.DestroyObjectImmediate(obj); else Object.DestroyImmediate(obj); }
        GameObject New(string name,Transform parent)
        {
            var go=new GameObject(name,typeof(RectTransform));
            if (parent != null && go.scene != parent.gameObject.scene) SceneManager.MoveGameObjectToScene(go,parent.gameObject.scene);
            if (undo) Undo.RegisterCreatedObjectUndo(go,"Create declarative UI element");
            Reparent(go.transform,parent);
            go.layer=parent!=null ? parent.gameObject.layer : 0;
            return go;
        }
        void Reparent(Transform t,Transform p)
        {
            if (t.parent==p) return;
            if (undo) Undo.SetTransformParent(t,p,"Move declarative UI element"); else t.SetParent(p,false);
            Record(t); t.localScale=Vector3.one; t.localRotation=Quaternion.identity; t.localPosition=Vector3.zero; Dirty(t);
        }
        GameObject Part(GameObject owner,AuiNode n,string role)
        {
            string name=PartName(n,role); return FindPart(owner,name) ?? New(name,owner.transform);
        }
        void Order(Transform parent,List<Transform> managed)
        {
            // Authored siblings first, manual children retain relative order after them.
            for (int i=0;i<managed.Count;i++) if (managed[i].GetSiblingIndex()!=i) { Record(parent); Record(managed[i]); managed[i].SetSiblingIndex(i); Dirty(managed[i]); }
        }
        public GameObject Apply(GameObject root,Transform parent,bool initial=false)
        {
            Preflight(root);
            bool fresh=root==null || initial;
            if (root==null) root=New(RootName,parent);
            else if (undo) Undo.RegisterFullObjectHierarchyUndo(root,"Regenerate declarative UI");
            var n=result.Doc.Root;
            var rect=(RectTransform)root.transform;
            bool manageRootSize=fresh || !NativeAuthoring.Keep(n,"layout");
            var authoredSize=new Vector2(result.Info.Width,result.Info.Height);
            if (manageRootSize) SetRootSize(rect,authoredSize,fresh);
            if (initial && !undo) { var marker=New(SourceMarker,root.transform); marker.SetActive(false); }
            Build(n,root,fresh);
            // Only highest obsolete nodes need deletion. Surviving children have already moved.
            var stale = new HashSet<GameObject>(obsolete);
            foreach (var go in obsolete)
            {
                if (go==null) continue;
                bool below=false; for (Transform t=go.transform.parent;t!=null;t=t.parent) if (stale.Contains(t.gameObject)) { below=true; break; }
                if (!below) { Debug.Log("[DUI] Removing explicitly deleted ID: " + go.name); Delete(go); }
            }
            // Retire obsolete generated slots only after moving surviving controls.
            foreach(var slot in flowSlots.Values)
                if(slot!=null&&!retainedSlots.Contains(slot))Delete(slot);
            foreach(var gap in betweenGaps.Values)
                if(gap!=null&&!retainedGaps.Contains(gap))Delete(gap);
            // Adding graphics/layout components may initialize a RectTransform. Finalize
            // the root dimensions AFTER creation; children must lay out against this size.
            if (manageRootSize) SetRootSize(rect,authoredSize,false);
            rect.ForceUpdateRectTransforms();
            LayoutRebuilder.ForceRebuildLayoutImmediate(rect);
            Dirty(root); return root;
        }
        void SetRootSize(RectTransform rect,Vector2 size,bool fresh)
        {
            Record(rect);
            if (fresh) { rect.anchorMin=rect.anchorMax=rect.pivot=new Vector2(.5f,.5f); rect.anchoredPosition3D=Vector3.zero; }
            // The standalone component is saved without a parent Canvas. Use serialized
            // sizeDelta directly for coincident anchors rather than a calculated rect.
            if(rect.anchorMin==rect.anchorMax) rect.sizeDelta=size;
            else {
                rect.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal,size.x);
                rect.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical,size.y);
            }
            rect.ForceUpdateRectTransforms(); Dirty(rect);
        }
        void Build(AuiNode n,GameObject go,bool fresh)
        {
            BuiltNodes[n.Index]=go;
            var s=result.Styles[n.Index];
            bool layout=fresh || !NativeAuthoring.Keep(n,"layout"), visual=fresh || !NativeAuthoring.Keep(n,"visual"), text=fresh || !NativeAuthoring.Keep(n,"text");
            bool control=fresh || !NativeAuthoring.Keep(n,"control");
            if (fresh || !NativeAuthoring.Keep(n,"active")) { Record(go); go.SetActive(!s.IsDisplayNone && !NativeAuthoring.Flag(n,"hidden")); Dirty(go); }
            if (layout && n.Parent!=null)
            {
                if (baked) BakeRect(n,(RectTransform)go.transform);
                else if(n.Tag=="page" || NativeAuthoring.FillOverlay(n,s,result.Styles[n.Parent.Index]))
                {
                    var rect=(RectTransform)go.transform; var le=Ensure<LayoutElement>(go);
                    Record(rect); HorizonLayout.FillOverlay(rect,le,result.Styles[n.Parent.Index]); Dirty(rect); Dirty(le);
                }
                else if(NativeAuthoring.FixedWrapItem(result,n))
                {
                    var rect=(RectTransform)go.transform;var le=Ensure<LayoutElement>(go);
                    Record(rect);HorizonLayout.FixedWrap(rect,le,result,n);Dirty(rect);Dirty(le);
                }
                else if(NativeAuthoring.PercentFlowItem(result,n))
                {
                    var rect=(RectTransform)go.transform;var le=Ensure<LayoutElement>(go);
                    Record(rect);HorizonLayout.PercentFlow(rect,le,result,n);Dirty(rect);Dirty(le);
                }
                else if(NativeTooltip.IsTooltip(n)) PlaceTooltip(n,go,s);
                else if(s.IsAbsolute||s.Anchor!="none") PlaceOverlay(n,go,s);
                else Size(n,go,s);
            }
            Transform childParent=go.transform;
            if (n.Tag=="text")
            {
                if (text || go.GetComponent<TextMeshProUGUI>()==null) Label(go,n,s,false);
                if(!baked&&layout&&n.Parent!=null&&go.GetComponent<LayoutElement>() is LayoutElement item)
                {
                    Record(item);HorizonLayout.NativeTextHeight(item,go.GetComponent<TextMeshProUGUI>(),s);Dirty(item);
                }
            }
            else if (n.Tag=="slider") BuildSlider(n,go,s,layout,visual,control);
            else if (n.Tag=="progress") BuildProgress(n,go,s,layout,visual,control);
            else if (n.Tag=="toggle") BuildToggle(n,go,s,layout,visual,text,control);
            else if (n.Tag=="input") BuildInput(n,go,s,layout,visual,text,control);
            else if (n.Tag=="select") BuildSelect(n,go,s,layout,visual,text,control);
            else if(n.Tag=="icon")
            {
                if(visual||go.GetComponent<Image>()==null)
                {
                    var icon=Ensure<Image>(go);Record(icon);
                    sdf.PaintSymbol(icon,n.Get("name"),s.Color("icon-color",out var tint)?ColorOf(tint):Color.white,
                        n.Get("mode")=="procedural-uv");
                    Dirty(icon);
                }
            }
            else if (n.Tag=="rawimage")
            {
                if(visual||go.GetComponent<RawImage>()==null)
                {
                    var raw=Ensure<RawImage>(go);
                    raw.texture=AuthoringCompiler.Load<Texture>(path,n.Get("src"));
                    raw.uvRect=new Rect(0,0,1,1); raw.color=Color.white; raw.raycastTarget=false;
                    raw.material=n.HasAttribute("material")?AuthoringCompiler.Load<Material>(path,n.Get("material")):null;
                    Dirty(raw);
                }
            }
            else if (n.Tag=="prefab")
            {
                var instance=FindPart(go,PartName(n,"instance"));
                if (instance==null)
                {
                    var asset=AuthoringCompiler.Load<GameObject>(path,n.Get("src"));
                    instance=undo?(GameObject)PrefabUtility.InstantiatePrefab(asset,go.transform):Object.Instantiate(asset,go.transform,false);
                    if(instance==null)throw new InvalidOperationException("Cannot instantiate prefab "+n.Get("src"));
                    if (undo) Undo.RegisterCreatedObjectUndo(instance,"Instantiate nested control prefab");
                    Record(instance); instance.name=PartName(n,"instance"); Dirty(instance);
                    var r=(RectTransform)instance.transform; Record(r); r.localScale=Vector3.one; r.localRotation=Quaternion.identity; HorizonLayout.Stretch(r); r.anchoredPosition3D=Vector3.zero; Dirty(r);
                }
            }
            else if (n.Tag!="spacer")
            {
                Image image=go.GetComponent<Image>();
                // Do not manufacture a transparent Graphic and CanvasRenderer
                // for a purely structural native container. Existing Graphics
                // survive regeneration (scripts, references and overrides may
                // depend on them), as do all interactive/presentation surfaces.
                if (image!=null ? visual : NeedsContainerImage(n,s)) image=Paint(go,n,s);
                if (NativeAuthoring.IsButton(n))
                {
                    var button=Ensure<Button>(go);
                    if (control) { button.targetGraphic=image; button.interactable=!NativeAuthoring.Flag(n,"disabled"); Dirty(button); }
                    if(visual&&!NativeMotion.Button(n)) ApplyButtonStates(button,image,s,pageTab:n.Tag=="tab"||NativePageGroups.IsPrimaryLink(result,n));
                    // The Button's root owns its hit region and onClick; visual children
                    // are decorative (non-raycasting) unless explicitly interactive.
                    if(n.Children.Count!=0)
                    {
                        var prior=FindPart(go,PartName(n,"label"));
                        if(prior!=null) { CheckDelete(prior); Delete(prior); }
                        if(layout){ if(baked)RemoveGroups(go);else Group(go,n,s); }
                    }
                    else
                    {
                    if(layout)RemoveGroups(go);
                    var label=Part(go,n,"label");
                    if (text || label.GetComponent<TextMeshProUGUI>()==null) Label(label,n,s,true);
                    if (layout)
                    {
                        var lr=(RectTransform)label.transform; Record(lr);
                        HorizonLayout.Stretch(lr); var p=s.Padding;
                        lr.offsetMin=new Vector2(p.Left,p.Bottom); lr.offsetMax=new Vector2(-p.Right,-p.Top); Dirty(lr);
                    }
                    // Native button needs intrinsic measurement from its label, but label is stretched by anchors, not driven by a layout group.
                    if (layout && !baked && !s.IsAbsolute && s.Anchor=="none") ButtonIntrinsic(n,go,label,s);
                    }
                }
                else if (n.Tag=="scroll")
                {
                    var view=Part(go,n,"viewport"); var content=Part(view,n,"content");
                    var vr=(RectTransform)view.transform; var cr=(RectTransform)content.transform;
                    if (layout)
                    {
                        Record(vr); HorizonLayout.Stretch(vr); Dirty(vr); Ensure<RectMask2D>(view);
                        Record(cr);
                        var fit=Ensure<ContentSizeFitter>(content); var sc=Ensure<ScrollRect>(go);
                        Record(sc);Record(fit);
                        HorizonLayout.Scroll(sc,vr,cr,fit,s.IsRow); Dirty(cr);Dirty(sc); Dirty(fit);
                        bool visible=n.Get("scrollbar","auto")!="hidden";
                        var track=FindPart(go,PartName(n,"scrollbar"));
                        if(!visible)
                        {
                            HorizonLayout.ConfigureScrollbar(sc,null);
                            // Keep an existing authored scene part available for
                            // undo/re-enabling; fresh hidden imports allocate none.
                            if(track!=null){Record(track);track.SetActive(false);Dirty(track);}
                        }
                        else
                        {
                            track=track??Part(go,n,"scrollbar");
                            var sliding=Part(track,n,"sliding"); var handle=Part(sliding,n,"handle");
                            var tr=(RectTransform)track.transform; var sr=(RectTransform)sliding.transform; var hr=(RectTransform)handle.transform;
                            bool newChrome=track.GetComponent<Image>()==null||handle.GetComponent<Image>()==null||!track.activeSelf;
                            var ti=Ensure<Image>(track); var hi=Ensure<Image>(handle); var bar=Ensure<Scrollbar>(track);
                            Record(track); Record(tr); Record(sr); Record(hr);Record(ti);Record(hi);Record(bar);
                            HorizonLayout.ScrollbarChrome(sc,tr,ti,sr,hr,hi,bar,true,visual||newChrome,sdf,s);
                            Dirty(track); Dirty(tr); Dirty(sr); Dirty(hr); Dirty(ti); Dirty(hi); Dirty(bar);
                        }
                        Dirty(sc);
                        Group(content,n,s);
                    }
                    else if(visual)
                    {
                        // A visual-only regeneration must not disturb scrollbar
                        // anchors, handle size or the current ScrollRect position.
                        var sc=go.GetComponent<ScrollRect>();
                        var bar=sc!=null?(sc.horizontalScrollbar??sc.verticalScrollbar):null;
                        // Older or regenerated scene bars may be detached but retained.
                        if(bar==null)bar=FindPart(go,PartName(n,"scrollbar"))?.GetComponent<Scrollbar>();
                        var ti=bar!=null?bar.GetComponent<Image>():null;
                        var hi=bar!=null&&bar.handleRect!=null?bar.handleRect.GetComponent<Image>():null;
                        if(ti!=null&&hi!=null)
                        {
                            Record(ti);Record(hi);
                            HorizonLayout.PaintScrollbarChrome(ti,hi,sdf,s);
                            Dirty(ti);Dirty(hi);
                        }
                    }
                    childParent=content.transform;
                }
                else if (NativeAuthoring.Container(n) && layout)
                {
                    if (baked || n.Tag=="pages") RemoveGroups(go); else Group(go,n,s);
                }
            }
            if(visual && s.Has("opacity"))
            {
                var alpha=Ensure<CanvasGroup>(go);alpha.alpha=s.Opacity;
                if(NativeTooltip.IsTooltip(n)){alpha.interactable=false;alpha.blocksRaycasts=false;}
                Dirty(alpha);
            }
            if(layout && n.HasAttribute("clip"))
            {
                var mask=go.GetComponent<RectMask2D>();
                if(NativeAuthoring.Flag(n,"clip")) { mask=Ensure<RectMask2D>(go);mask.enabled=true;Dirty(mask); }
                else if(mask!=null){Record(mask);mask.enabled=false;Dirty(mask);}
            }
            var ordered=new List<Transform>();
            var between=new List<KeyValuePair<AuiNode,Transform>>();
            foreach (var c in n.Children)
            {
                if(n.Tag=="select") continue; // options are native dropdown data
                bool isNew=!existing.TryGetValue(c.Id,out var child);
                var style=result.Styles[c.Index];
                bool slotted=!baked&&!NativeAuthoring.PercentFlowItem(result,c)&&!NativeAuthoring.FixedWrapItem(result,c)&&NativeAuthoring.NeedsFlowSlot(style);
                GameObject slot=null;
                Transform host=childParent;
                if(slotted)
                {
                    string name=PartName(c,"flow-slot");
                    if(!flowSlots.TryGetValue(name,out slot))slot=New(name,childParent);
                    else Reparent(slot.transform,childParent);
                    retainedSlots.Add(slot);
                    host=slot.transform;
                }
                if (isNew) child=New(NodeName(c),host); else Reparent(child.transform,host);
                Build(c,child,isNew);
                if(slot!=null)
                {
                    var rect=(RectTransform)child.transform;
                    var item=Ensure<LayoutElement>(child);var slotItem=Ensure<LayoutElement>(slot);
                    // This group forwards intrinsic sizing or connects recursive
                    // layout for an anchored child. Record before switching modes.
                    var slotGroup=Ensure<HorizontalLayoutGroup>(slot);
                    Record(rect);
                    if(NativeAuthoring.UsesMeasuredWidthSlot(style,s))
                    {
                        var leading=Ensure<LayoutElement>(Part(slot,c,"measure-leading"));
                        var trailing=Ensure<LayoutElement>(Part(slot,c,"measure-trailing"));
                        Order(slot.transform,new List<Transform>{leading.transform,rect,trailing.transform});
                        HorizonLayout.MeasuredWidthSlot(rect,item,slotItem,leading,trailing,style,s);
                        Dirty(leading);Dirty(trailing);
                    }
                    else
                    {
                        foreach(string role in new[]{"measure-leading","measure-trailing"})
                        {
                            var part=FindPart(slot,PartName(c,role));
                            if(part!=null){CheckDelete(part);Delete(part);}
                        }
                        HorizonLayout.FlowSlot(rect,item,slotItem,style,s);
                    }
                    Dirty(slotGroup);
                    Record(slot);slot.SetActive(child.activeSelf);
                    Dirty(slot);Dirty(rect);Dirty(item);Dirty(slotItem);
                    ordered.Add(slot.transform);
                }
                else ordered.Add(child.transform);
                if(!baked&&s.Justify=="space-between"&&!NativeAuthoring.PercentFlowHost(result,n)&&NativeAuthoring.SpaceBetweenItem(c,style))
                    between.Add(new KeyValuePair<AuiNode,Transform>(c,ordered[ordered.Count-1]));
            }
            if(between.Count>0)
            {
                bool distribute=!between.Any(x=>x.Value.gameObject.activeSelf&&result.Styles[x.Key.Index].Grow>0);
                bool seen=false;
                var gapBefore=new Dictionary<Transform,Transform>(between.Count);
                foreach(var x in between)
                {
                    string name=PartName(x.Key,"between-gap");
                    if(!betweenGaps.TryGetValue(name,out var gap))gap=New(name,childParent);
                    else Reparent(gap.transform,childParent);
                    retainedGaps.Add(gap);
                    var item=Ensure<LayoutElement>(gap);
                    bool visible=x.Value.gameObject.activeSelf;
                    Record(gap);
                    HorizonLayout.BetweenGap(item,s,visible&&seen,distribute);
                    Dirty(item);Dirty(gap);
                    if(visible)seen=true;
                    gapBefore.Add(x.Value,gap.transform);
                }
                var merged=new List<Transform>(ordered.Count+between.Count);
                foreach(var child in ordered)
                {
                    if(gapBefore.TryGetValue(child,out var before))merged.Add(before);
                    merged.Add(child);
                }
                ordered=merged;
            }
            Order(childParent,ordered);
            // Retain backdrop ordering even on layout-only regeneration.
            var feather=FindPart(go,PartName(n,"sdf-feather"));
            if(feather!=null&&feather.activeSelf){Record(feather.transform);feather.transform.SetAsFirstSibling();Dirty(feather.transform);}
            if (visual && n.Tag!="text" && n.Tag!="spacer" && n.Tag!="prefab" && n.Tag!="image" && n.Tag!="rawimage" && n.Tag!="slider")
            {
                Border(go,n,s);
                OuterShadow(go,n,s);
            }
        }
        void BuildSlider(AuiNode n,GameObject go,AuiResolvedStyle s,bool layout,bool visual,bool control)
        {
            var hit=Ensure<Image>(go); if(visual){hit.color=Color.clear;hit.raycastTarget=true;Dirty(hit);}
            var track=Part(go,n,"track"); var area=Part(go,n,"fill-area"); var fill=Part(area,n,"fill");
            var slide=Part(go,n,"handle-area"); var handle=Part(slide,n,"handle");
            var ti=visual||track.GetComponent<Image>()==null?Paint(track,n,s):Ensure<Image>(track);
            var fi=Ensure<Image>(fill); var hi=Ensure<Image>(handle); var slider=Ensure<Slider>(go);
            if(layout||visual||control)
            {
                var rects=new[]{(RectTransform)track.transform,(RectTransform)area.transform,(RectTransform)fill.transform,(RectTransform)slide.transform,(RectTransform)handle.transform};
                foreach(var rect in rects)Record(rect);
                HorizonLayout.SliderChrome(slider,rects[0],ti,rects[1],rects[2],fi,rects[3],rects[4],hi,s,layout,visual,control);
                if(visual){PaintPart(fi,s,"fill");PaintPart(hi,s,"thumb");}
                foreach(var rect in rects)Dirty(rect); Dirty(ti);Dirty(fi);Dirty(hi);Dirty(slider);
            }
            if(control)
            {
                AuiNum.TryParse(n.Get("min","0"),out float min); AuiNum.TryParse(n.Get("max","1"),out float max);
                AuiNum.TryParse(n.Get("step","0"),out float step); AuiNum.TryParse(n.Get("value",n.Get("min","0")),out float value);
                // Write bounds and value together; changing individual Slider bounds can invoke user
                // UnityEvents when the old value is clamped. OnValidate refreshes the visual.
                var so=new SerializedObject(slider);
                so.FindProperty("m_MinValue").floatValue=min; so.FindProperty("m_MaxValue").floatValue=max;
                so.FindProperty("m_WholeNumbers").boolValue=step==1; so.FindProperty("m_Value").floatValue=value;
                if(undo)so.ApplyModifiedProperties();else so.ApplyModifiedPropertiesWithoutUndo();
                slider.SetValueWithoutNotify(value);
                slider.interactable=!NativeAuthoring.Flag(n,"disabled"); Dirty(slider);
            }
            if(visual||control)ApplyControlStates(slider,hi,AuiSdfStyle.Part(s,"thumb"),s,"thumb-background");
        }
        void BuildProgress(AuiNode n,GameObject go,AuiResolvedStyle s,bool layout,bool visual,bool control)
        {
            var track=visual||go.GetComponent<Image>()==null?Paint(go,n,s):Ensure<Image>(go);
            var fill=Part(go,n,"fill");var image=Ensure<Image>(fill);var slider=Ensure<Slider>(go);
            if(layout&&slider.fillRect!=(RectTransform)fill.transform)
            {
                var rect=(RectTransform)fill.transform;Record(rect);HorizonLayout.Stretch(rect);Dirty(rect);
            }
            if(visual)
            {
                track.raycastTarget=false;
                if(s.Background.IsNone)track.color=new Color(1,1,1,.2f);
                image.sprite=null;image.overrideSprite=null;image.material=null;image.type=Image.Type.Simple;
                image.color=s.Color("color",out var c)?ColorOf(c):Color.white;image.raycastTarget=false;
                PaintPart(image,s,"fill");Dirty(track);Dirty(image);
            }
            if(control)
            {
                slider.transition=Selectable.Transition.None;slider.targetGraphic=null;slider.handleRect=null;
                slider.direction=Slider.Direction.LeftToRight;slider.fillRect=(RectTransform)fill.transform;
                var navigation=slider.navigation;navigation.mode=Navigation.Mode.None;slider.navigation=navigation;
                slider.interactable=false;slider.wholeNumbers=false;
                AuiNum.TryParse(n.Get("min","0"),out float min);AuiNum.TryParse(n.Get("max","1"),out float max);
                AuiNum.TryParse(n.Get("value",n.Get("min","0")),out float value);
                var so=new SerializedObject(slider);
                so.FindProperty("m_MinValue").floatValue=min;so.FindProperty("m_MaxValue").floatValue=max;so.FindProperty("m_Value").floatValue=value;
                if(undo)so.ApplyModifiedProperties();else so.ApplyModifiedPropertiesWithoutUndo();
                slider.SetValueWithoutNotify(value);Dirty(slider);
            }
        }
        void PaintPart(Image image,AuiResolvedStyle owner,string role)
        {
            var part=AuiSdfStyle.Part(owner,role);
            if(part!=null)sdf.Paint(image,part);
        }
        void ApplyControlStates(Selectable selectable,Image image,AuiResolvedStyle style,AuiResolvedStyle owner,string property)
        {
            // Selectable owns the transitions. Reset stale authored tint on regeneration.
            selectable.transition=Selectable.Transition.ColorTint;
            selectable.colors=ColorBlock.defaultColorBlock;
            image.canvasRenderer.SetColor(selectable.IsInteractable()?selectable.colors.normalColor:selectable.colors.disabledColor);
            if(style!=null)ApplyButtonStates(selectable,image,style,owner,property);
            Dirty(selectable);Dirty(image);
        }
        void BuildToggle(AuiNode n,GameObject go,AuiResolvedStyle s,bool layout,bool visual,bool text,bool control)
        {
            if(visual||go.GetComponent<Image>()==null)Paint(go,n,s);
            var box=Part(go,n,"checkbox"); var mark=Part(box,n,"mark"); var label=Part(go,n,"label");
            var bi=Ensure<Image>(box); var mi=Ensure<Image>(mark); var toggle=Ensure<Toggle>(go);
            if(text||label.GetComponent<TextMeshProUGUI>()==null)Label(label,n,s,false);
            if(layout||visual||control)
            {
                var row=Ensure<HorizontalLayoutGroup>(go); var size=Ensure<LayoutElement>(box); var rect=(RectTransform)mark.transform;
                Record(rect); HorizonLayout.ToggleChrome(toggle,row,size,bi,rect,mi,s,layout,visual,control);
                if(visual)
                {
                    PaintPart(bi,s,"box");
                    if(AuiSdfStyle.Part(s,"mark")!=null)PaintPart(mi,s,"mark");
                    else if(AuiSdfStyle.ProceduralSymbols(s))
                        sdf.PaintSymbol(mi,"check",s.Color("color",out var tint)?ColorOf(tint):Color.white);
                }
                Dirty(row);Dirty(size);Dirty(bi);Dirty(rect);Dirty(mi);Dirty(toggle);
            }
            if(control){toggle.SetIsOnWithoutNotify(n.Get("checked","false")=="true");toggle.interactable=!NativeAuthoring.Flag(n,"disabled");Dirty(toggle);}
            if(visual||control)ApplyControlStates(toggle,bi,AuiSdfStyle.Part(s,"box"),s,"box-background");
            if(toggle.graphic==mi)mi.canvasRenderer.SetAlpha(toggle.isOn?1f:0f);
        }
        // Lower AUI input/select to SDK-free TMP controls. Original AUI runtime retains
        // its keyboard, URL and binding paths; no independent event system is introduced.
        void ControlInsets(RectTransform rect,AuiResolvedStyle s,float trailing=0)
        {
            Record(rect); HorizonLayout.Stretch(rect);
            var p=s.Padding; rect.offsetMin=new Vector2(p.Left,p.Bottom);
            rect.offsetMax=new Vector2(-p.Right-trailing,-p.Top); Dirty(rect);
        }
        void ControlText(GameObject go,AuiNode n,AuiResolvedStyle s,bool manage,string value)
        {
            if(manage||go.GetComponent<TextMeshProUGUI>()==null)
            {
                Label(go,n,s,false);
                var tmp=go.GetComponent<TextMeshProUGUI>();tmp.text=value;tmp.enableWordWrapping=false;
                tmp.richText=false;tmp.overflowMode=TextOverflowModes.Overflow;Dirty(tmp);
            }
        }
        void BuildInput(AuiNode n,GameObject go,AuiResolvedStyle s,bool layout,bool visual,bool text,bool control)
        {
            var bg=visual||go.GetComponent<Image>()==null?Paint(go,n,s):Ensure<Image>(go);
            var viewport=Part(go,n,"text-viewport");var label=Part(viewport,n,"text");var placeholder=Part(viewport,n,"placeholder");
            ControlText(label,n,s,text,n.Get("value",""));ControlText(placeholder,n,s,text,n.Get("placeholder",""));
            var tmp=label.GetComponent<TextMeshProUGUI>();var ph=placeholder.GetComponent<TextMeshProUGUI>();
            if(text){var tint=ph.color;tint.a*=.5f;ph.color=tint;Dirty(ph);}
            if(layout)
            {
                ControlInsets((RectTransform)viewport.transform,s);Ensure<RectMask2D>(viewport);
                foreach(var part in new[]{label,placeholder}){var rect=(RectTransform)part.transform;Record(rect);HorizonLayout.Stretch(rect);Dirty(rect);}
            }
            var input=Ensure<TMP_InputField>(go);
            if(control||input.textComponent==null)
            {
                input.targetGraphic=bg;input.textViewport=(RectTransform)viewport.transform;input.textComponent=tmp;input.placeholder=ph;
                input.contentType=TMP_InputField.ContentType.Standard;input.lineType=TMP_InputField.LineType.SingleLine;input.richText=false;
                input.characterLimit=int.Parse(n.Get("maxlength","0"),System.Globalization.CultureInfo.InvariantCulture);
                input.interactable=!NativeAuthoring.Flag(n,"disabled");input.SetTextWithoutNotify(n.Get("value",""));Dirty(input);
            }
            else if(text){tmp.text=input.text;Dirty(tmp);}
            if(visual||control)ApplyControlStates(input,bg,s,s,"background");
        }
        void BuildSelect(AuiNode n,GameObject go,AuiResolvedStyle s,bool layout,bool visual,bool text,bool control)
        {
            var bg=visual||go.GetComponent<Image>()==null?Paint(go,n,s):Ensure<Image>(go);
            var label=Part(go,n,"caption");var arrow=Part(go,n,"arrow");
            ControlText(label,n,s,text,"");
            var arrowText=arrow.GetComponent<TextMeshProUGUI>();
            var symbolPart=FindPart(arrow,PartName(n,"symbol"));
            if(visual||arrowText==null&&symbolPart==null)
            {
                if(AuiSdfStyle.ProceduralSymbols(s))
                {
                    if(arrowText!=null){Record(arrowText);arrowText.enabled=false;Dirty(arrowText);}
                    symbolPart=Part(arrow,n,"symbol");
                    var icon=Ensure<Image>(symbolPart);
                    var rect=icon.rectTransform;Record(rect);
                    rect.anchorMin=rect.anchorMax=rect.pivot=new Vector2(.5f,.5f);
                    rect.sizeDelta=new Vector2(18,18);rect.anchoredPosition=Vector2.zero;Dirty(rect);
                    Record(icon);icon.enabled=true;
                    sdf.PaintSymbol(icon,"chevron-down",s.Color("icon-color",out var tint)?ColorOf(tint):
                        s.Color("color",out var textTint)?ColorOf(textTint):Color.white);
                    Dirty(icon);
                }
                else
                {
                    if(symbolPart!=null)
                    {
                        var icon=symbolPart.GetComponent<Image>();
                        if(icon!=null){Record(icon);icon.enabled=false;Dirty(icon);}
                    }
                    ControlText(arrow,n,s,text,"▾");
                    arrowText=arrow.GetComponent<TextMeshProUGUI>();
                    Record(arrowText);arrowText.enabled=true;arrowText.alignment=TextAlignmentOptions.Center;Dirty(arrowText);
                }
            }
            else if(text&&arrowText!=null&&arrowText.enabled)
            {
                ControlText(arrow,n,s,text,"▾");
                arrowText.alignment=TextAlignmentOptions.Center;Dirty(arrowText);
            }
            var template=Part(go,n,"template");var viewport=Part(template,n,"viewport");var content=Part(viewport,n,"content");
            var item=Part(content,n,"item");var itemLabel=Part(item,n,"label");var check=Part(item,n,"check");
            ControlText(itemLabel,n,s,text,"");
            var panel=Ensure<Image>(template);var row=Ensure<Image>(item);var mark=Ensure<Image>(check);
            var toggle=Ensure<Toggle>(item);var scroll=Ensure<ScrollRect>(template);
            const float rowHeight=32f;
            if(layout)
            {
                ControlInsets((RectTransform)label.transform,s,28);
                var ar=(RectTransform)arrow.transform;Record(ar);
                ar.anchorMin=new Vector2(1,0);ar.anchorMax=new Vector2(1,1);ar.offsetMin=new Vector2(-28,0);ar.offsetMax=Vector2.zero;Dirty(ar);
                var tr=(RectTransform)template.transform;Record(tr);tr.anchorMin=new Vector2(0,0);tr.anchorMax=new Vector2(1,0);tr.pivot=new Vector2(.5f,1);
                tr.sizeDelta=new Vector2(0,Mathf.Min(n.Children.Count,4)*rowHeight);tr.anchoredPosition=Vector2.zero;Dirty(tr);
                var vr=(RectTransform)viewport.transform;Record(vr);HorizonLayout.Stretch(vr);Dirty(vr);Ensure<RectMask2D>(viewport);
                var cr=(RectTransform)content.transform;Record(cr);cr.anchorMin=new Vector2(0,1);cr.anchorMax=new Vector2(1,1);cr.pivot=new Vector2(.5f,1);
                cr.sizeDelta=new Vector2(0,rowHeight);cr.anchoredPosition=Vector2.zero;Dirty(cr);
                var ir=(RectTransform)item.transform;Record(ir);ir.anchorMin=new Vector2(0,.5f);ir.anchorMax=new Vector2(1,.5f);ir.pivot=new Vector2(.5f,.5f);
                ir.sizeDelta=new Vector2(0,rowHeight);ir.anchoredPosition=Vector2.zero;Dirty(ir);
                var lr=(RectTransform)itemLabel.transform;Record(lr);HorizonLayout.Stretch(lr);lr.offsetMin=new Vector2(30,0);lr.offsetMax=new Vector2(-8,0);Dirty(lr);
                var mr=(RectTransform)check.transform;Record(mr);mr.anchorMin=mr.anchorMax=new Vector2(0,.5f);mr.pivot=new Vector2(.5f,.5f);
                mr.sizeDelta=new Vector2(12,12);mr.anchoredPosition=new Vector2(15,0);Dirty(mr);
                scroll.viewport=vr;scroll.content=cr;scroll.horizontal=false;scroll.vertical=true;scroll.movementType=ScrollRect.MovementType.Clamped;Dirty(scroll);
            }
            if(visual)
            {
                panel.material=null;row.material=null;mark.material=null;
                row.sprite=null;row.overrideSprite=null;row.type=Image.Type.Simple;
                // Reset a removed procedural recipe to ordinary sprite chrome.
                foreach(var image in new[]{panel,row,mark})
                {image.material=null;image.overrideSprite=null;image.preserveAspect=false;image.canvasRenderer.SetColor(Color.white);}
                panel.sprite=AuiChrome.Rounded(4,false);panel.type=Image.Type.Sliced;panel.color=new Color(.12f,.17f,.22f,1);panel.raycastTarget=true;
                row.color=new Color(.22f,.3f,.36f,1);row.raycastTarget=true;
                mark.sprite=AuiSdfStyle.Part(s,"selection")==null&&!AuiSdfStyle.ProceduralSymbols(s)?AuiChrome.Rounded(4,false):null;
                mark.type=Image.Type.Sliced;
                mark.color=s.Color("color",out var c)?ColorOf(c):Color.white;mark.raycastTarget=false;
                PaintPart(panel,s,"popup");PaintPart(row,s,"option");
                if(AuiSdfStyle.Part(s,"selection")!=null)PaintPart(mark,s,"selection");
                else if(AuiSdfStyle.ProceduralSymbols(s))
                    sdf.PaintSymbol(mark,"check",s.Color("color",out var tint)?ColorOf(tint):Color.white);
                Dirty(panel);Dirty(row);Dirty(mark);
            }
            if(control||toggle.graphic==null){toggle.targetGraphic=row;toggle.graphic=mark;toggle.SetIsOnWithoutNotify(false);Dirty(toggle);}
            var dropdown=Ensure<TMP_Dropdown>(go);
            if(control||dropdown.template==null)
            {
                dropdown.targetGraphic=bg;dropdown.template=(RectTransform)template.transform;
                dropdown.captionText=label.GetComponent<TextMeshProUGUI>();dropdown.itemText=itemLabel.GetComponent<TextMeshProUGUI>();
                dropdown.options=n.Children.Select(o=>new TMP_Dropdown.OptionData(o.Text)).ToList();
                dropdown.SetValueWithoutNotify(int.Parse(n.Get("value","0"),System.Globalization.CultureInfo.InvariantCulture));
                dropdown.interactable=!NativeAuthoring.Flag(n,"disabled");
            }
            if(visual||control)
            {
                ApplyControlStates(dropdown,bg,s,s,"background");
                ApplyControlStates(toggle,row,AuiSdfStyle.Part(s,"option"),s,"option-background");
            }
            dropdown.RefreshShownValue();Dirty(dropdown);Record(template);template.SetActive(false);Dirty(template);
        }
        void Border(GameObject go,AuiNode n,AuiResolvedStyle s)
        {
            AuiColor color=AuiColor.Transparent;
            bool visible=!AuiSdfStyle.Uses(s)&&s.Color("border",out color)&&!color.IsTransparent;
            var part=FindPart(go,PartName(n,"border"));
            if(part==null&&!visible)return;
            part=part??Part(go,n,"border");
            var rect=(RectTransform)part.transform; Record(rect); Record(part);
            HorizonLayout.Stretch(rect); part.SetActive(visible);
            var le=Ensure<LayoutElement>(part); le.ignoreLayout=true;
            var img=Ensure<Image>(part); img.sprite=AuiChrome.Rounded(s.Radius,true);
            img.type=Image.Type.Sliced; img.color=ColorOf(color); img.raycastTarget=false;
            // Border is chrome, above the element's content but never a flow item.
            rect.SetAsLastSibling(); Dirty(rect); Dirty(part); Dirty(le); Dirty(img);
        }
        void OuterShadow(GameObject go,AuiNode n,AuiResolvedStyle s)
        {
            var part=FindPart(go,PartName(n,"sdf-shadow"));
            AuiSdfShadow shadow=default;
            bool visible=AuiSdfStyle.Uses(s)&&SdfPanelMaterials.Outer(s,out shadow);
            if(!visible)
            {
                if(part!=null){Record(part);part.SetActive(false);Dirty(part);}
                return;
            }
            part=part??Part(go,n,"sdf-shadow");
            Record(part);part.SetActive(true);
            var rect=(RectTransform)part.transform;Record(rect);
            var le=Ensure<LayoutElement>(part);Record(le);le.ignoreLayout=true;
            var img=Ensure<Image>(part);Record(img);sdf.PaintOuter(img,s,shadow);
            rect.SetAsFirstSibling();Dirty(part);Dirty(rect);Dirty(le);Dirty(img);
        }
        void BakeRect(AuiNode n,RectTransform r)
        {
            var a=result.Layout[n.Index].Local;
            Record(r); r.anchorMin=r.anchorMax=new Vector2(0,1); r.pivot=new Vector2(0,1);
            r.anchoredPosition=new Vector2(a.X,-a.Y); r.sizeDelta=new Vector2(a.W,a.H); Dirty(r);
            var le=r.GetComponent<LayoutElement>(); if (le!=null) Delete(le);
        }
        void RemoveGroups(GameObject go)
        {
            foreach (var g in go.GetComponents<LayoutGroup>())
                if (g is HorizontalLayoutGroup || g is VerticalLayoutGroup || g is GridLayoutGroup) { Debug.LogWarning("[DUI] Removing previous layout component: " + go.name); Delete(g); }
        }
        void Group(GameObject go,AuiNode n,AuiResolvedStyle s)
        {
            bool gridWrap=s.Wrap&&!NativeAuthoring.FixedWrapHost(result,n);
            Type wanted=gridWrap ? typeof(GridLayoutGroup) : s.IsRow ? typeof(HorizontalLayoutGroup) : typeof(VerticalLayoutGroup);
            foreach (var group in go.GetComponents<LayoutGroup>())
                if (group.GetType()!=wanted)
                {
                    if (!(group is HorizontalLayoutGroup || group is VerticalLayoutGroup || group is GridLayoutGroup)) throw new InvalidOperationException("Unmanaged LayoutGroup on " + go.name + "; use keep=layout.");
                    Debug.LogWarning("[DUI] Layout direction/type changed: replacing " + group.GetType().Name + " on " + go.name); Delete(group);
                }
            if (gridWrap)
            {
                NativeAuthoring.UniformWrap(result,n,out float width,out float height);
                var grid=Ensure<GridLayoutGroup>(go);
                HorizonLayout.Grid(grid,s,new Vector2(width,height)); Dirty(grid);
            }
            else
            {
                HorizontalOrVerticalLayoutGroup g=s.IsRow ? (HorizontalOrVerticalLayoutGroup)Ensure<HorizontalLayoutGroup>(go) : Ensure<VerticalLayoutGroup>(go);
                HorizonLayout.Flow(g,s); Dirty(g);
            }
        }
        void PlaceTooltip(AuiNode n,GameObject go,AuiResolvedStyle s)
        {
            var le=Ensure<LayoutElement>(go);le.ignoreLayout=true;Dirty(le);
            var rect=(RectTransform)go.transform;Record(rect);
            HorizonLayout.Tooltip(rect,le,n,s);Dirty(rect);
        }
        void PlaceOverlay(AuiNode n,GameObject go,AuiResolvedStyle s)
        {
            var le=Ensure<LayoutElement>(go);Record(le);
            var rect=(RectTransform)go.transform;Record(rect);
            HorizonLayout.Overlay(rect,le,s,result.Styles[n.Parent.Index]);
            Dirty(le);Dirty(rect);
        }
        void Size(AuiNode n,GameObject go,AuiResolvedStyle s)
        {
            var parent=result.Styles[n.Parent.Index]; var le=Ensure<LayoutElement>(go);
            Axis(s.Width,s.MinWidth,s.MaxWidth,parent.IsRow,parent.Align,s,out float minW,out float prefW,out float flexW);
            Axis(s.Height,s.MinHeight,s.MaxHeight,!parent.IsRow,parent.Align,s,out float minH,out float prefH,out float flexH);
            if(n.Tag=="slider")
            {
                if(prefW<0)prefW=120;
                if(prefH<0)prefH=32;
                if(minW<0)minW=20;
                if(minH<0)minH=20;
            }
            if(n.Tag=="progress")
            {
                if(prefW<0)prefW=120;if(prefH<0)prefH=12;if(minW<0)minW=1;if(minH<0)minH=1;
            }
            if(n.Tag=="input"||n.Tag=="select")
            {
                if(prefW<0)prefW=180;if(prefH<0)prefH=36;if(minW<0)minW=64;if(minH<0)minH=24;
            }
            if(n.Tag=="icon")
            {
                float size=AuiSdfStyle.Number(n.Get("size","18"),out var authored)?authored:18;
                if(prefW<0)prefW=size;if(prefH<0)prefH=size;
            }
            if(n.Tag=="rawimage")
            {
                // Same default intrinsic size as AUI's original solver.
                if(prefW<0) prefW=64;
                if(prefH<0) prefH=64;
            }
            if (n.Tag=="prefab")
            {
                var pr=(RectTransform)AuthoringCompiler.Load<GameObject>(path,n.Get("src")).transform;
                if (prefW<0) prefW=Mathf.Max(0,pr.rect.width);
                if (prefH<0) prefH=Mathf.Max(0,pr.rect.height);
            }
            if (n.Tag=="spacer")
            {
                if (AuiNum.TryParse(n.Get("size")??"",out float space)) { if(parent.IsRow) {minW=prefW=space;flexW=0;} else {minH=prefH=space;flexH=0;} }
                else if (!s.Has("grow") && !s.Width.IsSet && !s.Height.IsSet) { if(parent.IsRow) flexW=1; else flexH=1; }
            }
            bool shrink=s.Number("shrink",0)==1;
            HorizonLayout.LimitFlowAxis(s.Width,s.MinWidth,s.MaxWidth,parent.IsRow,parent.Align,shrink,ref minW,ref prefW,ref flexW);
            HorizonLayout.LimitFlowAxis(s.Height,s.MinHeight,s.MaxHeight,!parent.IsRow,parent.Align,shrink,ref minH,ref prefH,ref flexH);
            HorizonLayout.SetLayoutSize(le,minW,minH,prefW,prefH,flexW,flexH); Dirty(le);
        }
        static void Axis(AuiLength size,AuiLength min,AuiLength max,bool main,string align,AuiResolvedStyle s,out float minValue,out float preferred,out float flex)
        {
            preferred=NativeAuthoring.Fixed(size)?size.Value:-1;
            minValue=NativeAuthoring.Fixed(min)?min.Value:preferred>=0 && s.Number("shrink",0)==0?preferred:-1;
            if (preferred>=0 && s.Number("shrink",0)==1 && minValue<0) minValue=0;
            if (preferred>=0 && minValue>preferred) preferred=minValue;
            flex=main?s.Grow:align=="stretch"&&preferred<0?1:0;
        }
        void ButtonIntrinsic(AuiNode n,GameObject go,GameObject label,AuiResolvedStyle s)
        {
            var tmp=label.GetComponent<TextMeshProUGUI>(); var le=go.GetComponent<LayoutElement>();
            if(tmp==null||le==null)return;
            Record(le); var p=s.Padding;
            if(le.preferredWidth<0) le.preferredWidth=tmp.preferredWidth+p.Horizontal;
            if(le.preferredHeight<0) le.preferredHeight=tmp.preferredHeight+p.Vertical;
            Dirty(le);
        }
        static Color ColorOf(AuiColor c)=>new Color(c.R,c.G,c.B,c.A);
        bool NeedsContainerImage(AuiNode n,AuiResolvedStyle s)
        {
            // Deliberately restrict elision to ordinary layout panels, not
            // controls, roots, modal bodies or other presentation surfaces.
            if(baked||(n.Tag!="panel"&&n.Tag!="div"))return true;
            if(result.Info.Modals.Any(m=>m.Node==n)||s.HasStateRules||NativeMotion.UsesMotion(n)||
                n.HasAttribute("material")||s.Has("shader-properties")||AuiSdfStyle.Uses(s))return true;
            var bg=s.Background;
            return !bg.IsNone||bg.Sprite!=null||bg.HasMaterial;
        }

        Image Paint(GameObject go,AuiNode n,AuiResolvedStyle s)
        {
            var image=Ensure<Image>(go); var bg=s.Background;
            image.raycastTarget=NativeAuthoring.IsButton(n)||n.Tag=="toggle"||n.Tag=="slider"||n.Tag=="scroll"||n.Tag=="input"||n.Tag=="select";
            image.sprite=n.Tag=="image"?AuthoringCompiler.LoadSprite(path,n.Get("src")):bg.Sprite!=null?AuthoringCompiler.LoadBackgroundSprite(path,bg.Sprite):null;
            image.material=n.HasAttribute("material")?AuthoringCompiler.Load<Material>(path,n.Get("material")):bg.Material!=null?AuthoringCompiler.Load<Material>(path,bg.Material):null;
            image.color=!bg.IsNone?ColorOf(bg.Color):n.Tag=="image"?Color.white:NativeAuthoring.IsButton(n)&&!bg.IsSet?new Color(.25f,.29f,.35f,1):Color.clear;
            if(n.Tag!="image" && bg.Sprite==null && s.Radius>0)image.sprite=AuiChrome.Rounded(s.Radius,false);
            image.type=n.Get("mode")=="sliced"||image.sprite!=null && image.sprite.border.sqrMagnitude>0 && (bg.Sprite!=null || n.Tag!="image")?Image.Type.Sliced:Image.Type.Simple;
            image.preserveAspect=n.Get("mode")=="fit";
            var feather=FindPart(go,PartName(n,"sdf-feather"));
            if(AuiSdfStyle.HasFeather(s,out _))
            {
                feather=feather??Part(go,n,"sdf-feather");
                Record(feather);feather.SetActive(true);
                var rect=(RectTransform)feather.transform;Record(rect);
                var le=Ensure<LayoutElement>(feather);Record(le);
                var decoration=Ensure<Image>(feather);Record(decoration);
                sdf.Paint(image,s,decoration);
                Dirty(feather);Dirty(rect);Dirty(le);Dirty(decoration);
            }
            else
            {
                if(feather!=null){Record(feather);feather.SetActive(false);Dirty(feather);}
                if(AuiSdfStyle.Uses(s))sdf.Paint(image,s);
                else sdf.ApplyCustomOverrides(image,s);
            }
            Dirty(image); return image;
        }
        void ApplyButtonStates(Selectable button,Image image,AuiResolvedStyle s,AuiResolvedStyle owner=null,string property="background",bool pageTab=false)
        {
            if(!s.HasStateRules)
            {
                button.transition=Selectable.Transition.None;
                image.canvasRenderer.SetColor(Color.white);
                Dirty(image);Dirty(button);return;
            }
            AuiBackground State(string name)
            {
                var value=s.GetState(name,"background");
                return AuiBackground.TryParse(value,out var bg)?bg:s.Background;
            }
            // Existing page navigation disables the current tab. Use the
            // selected skin for that gate, preserving legacy disabled-only tabs.
            string disabledState=pageTab&&s.HasState("selected")?"selected":"disabled";
            if(NativeAuthoring.SpriteStates(s))
            {
                button.transition=Selectable.Transition.SpriteSwap;
                image.canvasRenderer.SetColor(Color.white);
                var sprites=new SpriteState();
                sprites.highlightedSprite=AuthoringCompiler.LoadBackgroundSprite(path,State("hover").Sprite);
                sprites.pressedSprite=AuthoringCompiler.LoadBackgroundSprite(path,State("pressed").Sprite);
                sprites.selectedSprite=AuthoringCompiler.LoadBackgroundSprite(path,State("selected").Sprite);
                sprites.disabledSprite=AuthoringCompiler.LoadBackgroundSprite(path,State(disabledState).Sprite);
                button.spriteState=sprites;
            }
            else
            {
                button.transition=Selectable.Transition.ColorTint;
                // Unity tints the CanvasRenderer multiplicatively. A white base is
                // needed to represent exact authored colors instead of multiplying them.
                image.color=Color.white;
                var colors=new ColorBlock { colorMultiplier=1,normalColor=ColorOf(s.Background.Color),
                    highlightedColor=ColorOf(State("hover").Color),pressedColor=ColorOf(State("pressed").Color),
                    selectedColor=ColorOf(State("selected").Color),disabledColor=ColorOf(State(disabledState).Color),
                    fadeDuration=(owner??s).TransitionFor(property,out float duration,out _)?duration:0 };
                button.colors=colors;
                image.canvasRenderer.SetColor(button.IsInteractable()?colors.normalColor:colors.disabledColor);
            }
            Dirty(image);Dirty(button);
        }
        void Label(GameObject go,AuiNode n,AuiResolvedStyle s,bool button)
        {
            var tmp=Ensure<TextMeshProUGUI>(go);
            typography.Apply(tmp,n,s);
            tmp.text=n.Text??""; tmp.raycastTarget=false;
            typography.ApplyRichText(tmp,n,s,button);
            tmp.enableWordWrapping=!button&&NativeAuthoring.Flag(n,"wrap");
            tmp.overflowMode=NativeAuthoring.Flag(n,"ellipsis")?TextOverflowModes.Ellipsis:TextOverflowModes.Overflow;
            tmp.color=s.Color("color",out var color)?ColorOf(color):Color.white;
            Dirty(tmp);
        }
    }
}
