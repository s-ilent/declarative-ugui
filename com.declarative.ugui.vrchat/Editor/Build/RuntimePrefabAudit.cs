// SPDX-License-Identifier: MPL-2.0
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;
using UdonSharp;
using UdonSharpEditor;
using VRC.Udon;

namespace Armagan.AUI.Editor
{
    /// <summary>Read the actual imported asset, including the serialized Udon public-variable
    /// heap. This is intentionally distinct from validating markup, or executing the view.</summary>
    public static class RuntimePrefabAudit
    {
        public static List<string> Inspect(GameObject root)
        {
            var errors = new List<string>();
            if (root == null) { errors.Add("No imported GameObject."); return errors; }
            var views = root.GetComponentsInChildren<AuiView>(true);
            if (views.Length == 0) errors.Add("No AuiView proxy in the imported hierarchy.");
            foreach (var view in views)
            {
                string prefix = view.gameObject.name + ": ";
                var ub = UdonSharpEditorUtility.GetBackingUdonBehaviour(view);
                if (ub == null || ub.programSource == null)
                { errors.Add(prefix + "No backing Udon program."); continue; }
                var program=ub.programSource as UdonSharpProgramAsset;
                if (!AuiProgramAssets.HasProgram(program))
                    errors.Add(prefix + "Backing program is not compiled.");
                var signature=view.GetType().GetField("AuiControllerSourceSignature");
                if(signature!=null&&signature.IsLiteral&&!AuiProgramAssets.MatchesController(program,signature.GetRawConstantValue() as string))
                    errors.Add(prefix+"DUI303: Compiled program signature differs from the loaded controller. Prepare the .aui again.");
                var objects = Read(ub, "elemObjects") as GameObject[];
                var signals = Read(ub, "signals") as Array;
                var elemSignal = Read(ub, "elemSignal") as int[];
                var buttons = Read(ub, "elemButtons") as Button[];
                var sliders = Read(ub, "elemSliders") as Slider[];
                var children = Read(ub, "elemChildView") as Array;
                if (objects == null || objects.Length == 0)
                { errors.Add(prefix + "Missing serialized element table."); continue; }
                if (signals == null || elemSignal == null || elemSignal.Length != objects.Length ||
                    buttons == null || buttons.Length != objects.Length || sliders == null || sliders.Length != objects.Length ||
                    children == null || children.Length != objects.Length)
                { errors.Add(prefix + "Serialized signal, child or control table is missing or mismatched."); continue; }
                InspectProcedural(ub,objects,sliders,errors,prefix);
                InspectTooltips(ub,objects,signals,errors,prefix);
                InspectFlowSlots(ub,objects,errors,prefix);
                InspectBetweenGaps(ub,objects,errors,prefix);
                InspectFitGrids(ub,objects,errors,prefix);
                InspectStacks(ub,objects,errors,prefix);
                // Check the actual Udon heap, not just the editor proxy, for native parking.
                if (Read(ub, "layoutEnabled") is bool baked && !baked &&
                    Read(ub, "repeatIsTemplate") is bool[] templates && templates.Any(t => t))
                {
                    var hosts = Read(ub, "nativeCreateHosts") as Transform[];
                    var items = Read(ub, "nativeCreateItems") as LayoutElement[];
                    var first = Read(ub, "repeatFirst") as int[];
                    var stride = Read(ub, "repeatStride") as int[];
                    var max = Read(ub, "repeatMax") as int[];
                    if (hosts == null || items == null || hosts.Length != objects.Length || items.Length != objects.Length ||
                        first == null || stride == null || max == null ||
                        first.Length != templates.Length || stride.Length != templates.Length || max.Length != templates.Length)
                        errors.Add(prefix + "Missing native creation tables in serialized heap.");
                    else
                    {
                        for (int e = 0; e < hosts.Length; e++)
                            if (hosts[e] != null && (!hosts[e].IsChildOf(view.transform) ||
                                hosts[e].GetComponent<HorizontalOrVerticalLayoutGroup>() == null))
                                errors.Add(prefix + "Invalid native flow host " + e);
                        for (int t = 0; t < templates.Length; t++)
                            if (templates[t])
                                for (int row = 0; row < max[t]; row++)
                                {
                                    int e = first[t] + row * stride[t];
                                    if (e < 0 || e >= items.Length || items[e] == null || items[e].gameObject != objects[e])
                                        errors.Add(prefix + "Missing native parked item " + e);
                                }
                    }
                }
                // Virtual scroll events target the existing view's Udon behaviour.
                var scrolls=Read(ub,"repeatVirtualScroll") as ScrollRect[];
                if(scrolls!=null&&scrolls.Length>0)
                {
                    var before=Read(ub,"repeatVirtualBefore") as LayoutElement[];
                    var after=Read(ub,"repeatVirtualAfter") as LayoutElement[];
                    var pitch=Read(ub,"repeatVirtualPitch") as float[];
                    var gap=Read(ub,"repeatVirtualGap") as float[];
                    var repeats=Read(ub,"repeatMax") as int[];
                    if(before==null||after==null||pitch==null||gap==null||repeats==null||
                        before.Length!=scrolls.Length||after.Length!=scrolls.Length||pitch.Length!=scrolls.Length||
                        gap.Length!=scrolls.Length||repeats.Length!=scrolls.Length)
                        errors.Add(prefix+"Missing native virtual repeat tables in serialized heap.");
                    else for(int i=0;i<scrolls.Length;i++)
                    {
                        if(scrolls[i]==null)continue;
                        if(before[i]==null||after[i]==null||pitch[i]<=0||gap[i]<0||
                            before[i].transform.parent!=after[i].transform.parent||
                            !before[i].transform.IsChildOf(scrolls[i].content)||!Wired(scrolls[i].onValueChanged,ub))
                            errors.Add(prefix+"Invalid virtual repeat scroll or spacer binding "+i);
                    }
                }
                if(Read(ub,"selectOptionIdentity") is string[] identities)
                {
                    if(identities.Length!=objects.Length)errors.Add(prefix+"Select identity table length does not match elements.");
                    else if(Read(ub,"selectOptionFirst") is int[] optionFirst &&
                        Read(ub,"selectOptionShown") is int[] optionShown && optionFirst.Length==optionShown.Length)
                        for(int s=0;s<optionFirst.Length;s++)
                        {
                            var unique=new HashSet<string>(StringComparer.Ordinal);
                            for(int i=0;i<optionShown[s];i++)
                            {
                                int e=optionFirst[s]+i;
                                if(e<0||e>=identities.Length||string.IsNullOrEmpty(identities[e])||!unique.Add(identities[e]))
                                    errors.Add(prefix+"Missing or duplicate scoped option identity at "+e);
                            }
                        }
                }
                else errors.Add(prefix+"Missing serialized select identity table.");
                for (int e = 0; e < objects.Length; e++)
                {
                    if (objects[e] != null && !objects[e].transform.IsChildOf(view.transform))
                        errors.Add(prefix + "Element " + e + " points outside its own hierarchy.");
                    var child = Backing(children.GetValue(e));
                    if (child != null && Backing(Read(child, "parentView")) != ub)
                        errors.Add(prefix + "Nested element " + e + " has no serialized parent route.");
                    int id = elemSignal[e];
                    if (id < 0) continue;
                    var signal = id < signals.Length ? Backing(signals.GetValue(id)) : null;
                    if (signal == null || signal.programSource == null)
                    { errors.Add(prefix + "Missing signal " + id + " for element " + e); continue; }
                    if (Backing(Read(signal, "view")) != ub || !(Read(signal, "id") is int actualId) || actualId != id)
                        errors.Add(prefix + "Signal " + id + " has the wrong serialized owner or id.");
                    if (buttons[e] != null && !Wired(buttons[e].onClick, signal))
                        errors.Add(prefix + "Button " + e + " has no persistent Udon event target.");
                    if (sliders[e] != null && !Wired(sliders[e].onValueChanged, signal))
                        errors.Add(prefix + "Slider " + e + " has no persistent Udon event target.");
                }
            }
            return errors;
        }

        private static void InspectFlowSlots(UdonBehaviour ub,GameObject[] objects,List<string> errors,string prefix)
        {
            var slots=Read(ub,"nativeFlowSlots") as GameObject[];
            if(slots==null||slots.Length==0)return;
            if(slots.Length!=objects.Length)
            {errors.Add(prefix+"Native flow slot table length differs from elements.");return;}
            var used=new HashSet<GameObject>();
            for(int e=0;e<slots.Length;e++)
            {
                var slot=slots[e];if(slot==null)continue;
                var item=objects[e];
                var outer=slot.GetComponent<LayoutElement>();
                var inner=item!=null?item.GetComponent<LayoutElement>():null;
                var group=slot.GetComponent<HorizontalLayoutGroup>();
                bool delegated=outer!=null&&inner!=null&&!inner.ignoreLayout&&group!=null&&
                    outer.minWidth<0&&outer.minHeight<0&&outer.preferredWidth<0&&outer.preferredHeight<0&&
                    outer.flexibleWidth<0&&outer.flexibleHeight<0&&group.childControlWidth&&group.childControlHeight;
                bool measured=false;
                if(outer!=null&&inner!=null&&!inner.ignoreLayout&&group!=null&&
                    outer.minWidth==0&&outer.preferredWidth==0&&outer.flexibleWidth==1&&
                    outer.minHeight<0&&outer.preferredHeight<0&&outer.flexibleHeight<0&&
                    slot.transform.childCount==3&&slot.transform.GetChild(1)==item.transform)
                {
                    var leading=slot.transform.GetChild(0).GetComponent<LayoutElement>();
                    var trailing=slot.transform.GetChild(2).GetComponent<LayoutElement>();
                    measured=leading!=null&&trailing!=null&&!leading.ignoreLayout&&!trailing.ignoreLayout&&
                        leading.GetComponent<Graphic>()==null&&trailing.GetComponent<Graphic>()==null&&
                        inner.minWidth==0&&inner.preferredWidth==0&&inner.flexibleWidth>0&&
                        leading.minWidth==0&&leading.preferredWidth==0&&leading.flexibleWidth>=0&&
                        trailing.minWidth==0&&trailing.preferredWidth==0&&trailing.flexibleWidth>=0&&
                        Mathf.Abs(leading.flexibleWidth+inner.flexibleWidth+trailing.flexibleWidth-1)<.0001f&&
                        group.childControlWidth&&group.childControlHeight&&!group.childForceExpandWidth;
                }
                if(!used.Add(slot)||item==null||item.transform.parent!=slot.transform||
                    outer==null||outer.ignoreLayout||inner==null||(!inner.ignoreLayout&&!delegated&&!measured)||
                    slot.activeSelf!=item.activeSelf||slot.GetComponent<Graphic>()!=null)
                    errors.Add(prefix+"Invalid native flow slot at element "+e);
            }
        }

        private static void InspectBetweenGaps(UdonBehaviour ub,GameObject[] objects,List<string> errors,string prefix)
        {
            var gaps=Read(ub,"nativeBetweenGaps") as LayoutElement[];
            if(gaps==null||gaps.Length==0)return;
            var slots=Read(ub,"nativeFlowSlots") as GameObject[];
            var parents=Read(ub,"layParent") as int[];
            var grow=Read(ub,"layGrow") as float[];
            var flags=Read(ub,"layFlags") as int[];
            if(gaps.Length!=objects.Length||parents==null||parents.Length!=objects.Length||
                grow==null||grow.Length!=objects.Length||flags==null||flags.Length!=objects.Length)
            {errors.Add(prefix+"Invalid native space-between table lengths.");return;}
            var growing=new HashSet<int>();
            for(int e=0;e<gaps.Length;e++)
                if(gaps[e]!=null&&objects[e]!=null&&objects[e].activeSelf&&grow[e]>0)growing.Add(parents[e]);
            var seen=new HashSet<int>();var used=new HashSet<LayoutElement>();
            for(int e=0;e<gaps.Length;e++)
            {
                var gap=gaps[e];if(gap==null)continue;
                var owner=slots!=null&&e<slots.Length&&slots[e]!=null?slots[e]:objects[e];
                int p=parents[e];
                if(owner==null||p<0||p>=objects.Length||objects[p]==null||
                    !used.Add(gap)||gap.transform.parent!=owner.transform.parent||
                    gap.transform.parent!=objects[p].transform||
                    gap.transform.GetSiblingIndex()!=owner.transform.GetSiblingIndex()-1||
                    gap.ignoreLayout||gap.GetComponent<Graphic>()!=null)
                {errors.Add(prefix+"Invalid native space-between gap at element "+e);continue;}
                bool visible=owner.activeSelf;
                bool expected=visible&&seen.Contains(p);
                float flex=growing.Contains(p)?0:1;
                bool row=(flags[p]&AuiView.LF_ROW)!=0;
                if(gap.gameObject.activeSelf!=expected||
                    (row?gap.flexibleWidth:gap.flexibleHeight)!=flex)
                    errors.Add(prefix+"Invalid native space-between visibility or flexibility at element "+e);
                if(visible)seen.Add(p);
            }
        }

        private static void InspectStacks(UdonBehaviour ub,GameObject[] objects,List<string> errors,string prefix)
        {
            var hosts=Read(ub,"nativeStackHosts") as RectTransform[];
            if(hosts==null||hosts.Length==0)return;
            var rows=Read(ub,"nativeStackRows") as RectTransform[];
            var columns=Read(ub,"nativeStackColumns") as RectTransform[];
            var widths=Read(ub,"nativeStackWidths") as Vector4[];
            var items=Read(ub,"nativeStackItems") as LayoutElement[];
            var starts=Read(ub,"nativeStackStarts") as int[];
            var thresholds=Read(ub,"nativeStackBreakpoints") as float[];
            int count=hosts.Length;
            if(rows==null||columns==null||widths==null||items==null||starts==null||thresholds==null||
                rows.Length!=count||columns.Length!=count||thresholds.Length!=count||starts.Length!=count+1||
                widths.Length!=items.Length||starts[0]!=0||starts[count]!=items.Length)
            {errors.Add(prefix+"Mismatched responsive stack tables.");return;}
            var used=new HashSet<LayoutElement>();
            for(int i=0;i<count;i++)
            {
                var host=hosts[i];var row=rows[i];var col=columns[i];
                if(host==null||row==null||col==null||!objects.Contains(host.gameObject)||
                    row.parent!=host||col.parent!=host||row.gameObject.activeSelf==col.gameObject.activeSelf||
                    host.GetComponent<VerticalLayoutGroup>()==null||row.GetComponent<HorizontalLayoutGroup>()==null||
                    col.GetComponent<VerticalLayoutGroup>()==null||!(thresholds[i]>0)||float.IsInfinity(thresholds[i])||
                    starts[i]<0||starts[i+1]<=starts[i]||starts[i+1]>items.Length)
                {errors.Add(prefix+"Invalid responsive stack "+i+".");continue;}
                var active=row.gameObject.activeSelf?row:col;var inactive=active==row?col:row;
                if(inactive.childCount!=0||active.childCount!=starts[i+1]-starts[i])
                    errors.Add(prefix+"Responsive stack "+i+" has duplicate or missing member objects.");
                for(int j=starts[i];j<starts[i+1];j++)
                {
                    var item=items[j];
                    if(item==null||!used.Add(item)||!objects.Contains(item.gameObject)||item.transform.parent!=active||
                        item.transform.GetSiblingIndex()!=j-starts[i])
                        errors.Add(prefix+"Invalid responsive stack member "+j+".");
                }
            }
        }

        private static void InspectFitGrids(UdonBehaviour ub,GameObject[] objects,List<string> errors,string prefix)
        {
            var grids=Read(ub,"nativeFitGrids") as GridLayoutGroup[];
            var rects=Read(ub,"nativeFitGridRects") as RectTransform[];
            var specs=Read(ub,"nativeFitGridSpecs") as Vector4[];
            int count=grids==null?0:grids.Length;
            if(count==0)
            {
                if((rects!=null&&rects.Length!=0)||(specs!=null&&specs.Length!=0))
                    errors.Add(prefix+"Incomplete native fitted grid tables.");
                return;
            }
            if(rects==null||specs==null||rects.Length!=count||specs.Length!=count)
            {errors.Add(prefix+"Mismatched native fitted grid tables.");return;}
            var used=new HashSet<GridLayoutGroup>();
            for(int i=0;i<count;i++)
            {
                var grid=grids[i];var rect=rects[i];var spec=specs[i];
                if(grid==null||rect==null||grid.transform!=rect||!objects.Contains(grid.gameObject)||
                    !used.Add(grid)||grid.constraint!=GridLayoutGroup.Constraint.FixedColumnCount||
                    spec.x<=0||spec.y<0||spec.z<0||spec.w<1||grid.constraintCount<1||grid.constraintCount>spec.w)
                    errors.Add(prefix+"Invalid native fitted grid "+i+".");
            }
        }

        private static void InspectTooltips(UdonBehaviour ub,GameObject[] objects,Array signals,List<string> errors,string prefix)
        {
            var tips=Read(ub,"tooltipElem") as int[];
            if(tips==null||tips.Length==0)return; // optional on old views
            var delays=Read(ub,"tooltipDelay") as float[];
            var viewport=Read(ub,"tooltipViewport") as bool[];
            var roots=Read(ub,"elemTooltipRoot") as bool[];
            var owners=Read(ub,"sigElem") as int[];
            if(tips.Length!=signals.Length||delays==null||delays.Length!=tips.Length||
                viewport==null||viewport.Length!=tips.Length||roots==null||roots.Length!=objects.Length||
                owners==null||owners.Length!=tips.Length)
            {errors.Add(prefix+"Missing or mismatched serialized tooltip tables.");return;}
            var used=new HashSet<int>();
            for(int id=0;id<tips.Length;id++)
            {
                int e=tips[id],owner=owners[id];
                if(e==-1)continue;
                if(e<0||e>=objects.Length||owner<0||owner>=objects.Length||objects[e]==null||objects[owner]==null||
                    !roots[e]||!used.Add(e)||float.IsNaN(delays[id])||float.IsInfinity(delays[id])||delays[id]<0||delays[id]>5)
                {errors.Add(prefix+"Invalid tooltip target for signal "+id);continue;}
                var tip=objects[e];
                var group=tip.GetComponent<CanvasGroup>();
                var canvas=tip.GetComponent<Canvas>();
                var layout=tip.GetComponent<LayoutElement>();
                if(tip.activeSelf||tip.transform.parent!=objects[owner].transform||group==null||group.interactable||group.blocksRaycasts||
                    tip.GetComponent<GraphicRaycaster>()!=null||layout==null||!layout.ignoreLayout)
                    errors.Add(prefix+"Tooltip "+e+" must start hidden, out of flow and non-interactive under its trigger.");
                if(canvas==null||!canvas.overrideSorting||canvas.sortingOrder!=DeclarativeUGUI.Editor.HorizonLayout.TooltipSortingOrder)
                    errors.Add(prefix+"Tooltip "+e+" must override Canvas sorting at order "+DeclarativeUGUI.Editor.HorizonLayout.TooltipSortingOrder+".");
                // A select's two overlays have separate ownership and input.
                // Do not allow a tooltip to become an option or a popup child.
                var headers=Read(ub,"selectElem") as int[];
                var popups=Read(ub,"selectPopupElem") as int[];
                if(headers!=null&&popups!=null&&headers.Length==popups.Length)
                    for(int si=0;si<headers.Length;si++)
                    {
                        if(headers[si]!=owner)continue;
                        int p=popups[si];
                        var popup=p>=0&&p<objects.Length?objects[p]:null;
                        var pc=popup!=null?popup.GetComponent<Canvas>():null;
                        if(popup==null||popup.activeSelf||objects[0]==null||popup.transform.parent!=objects[0].transform||
                            pc==null||!pc.overrideSorting||pc.sortingOrder!=DeclarativeUGUI.Editor.HorizonLayout.DropdownSortingOrder||
                            popup.GetComponent<GraphicRaycaster>()==null||tip.transform.IsChildOf(popup.transform))
                            errors.Add(prefix+"Select "+owner+" must own a separate hidden interactive dropdown above its tooltip.");
                    }
                var trigger=objects[owner].GetComponent<UnityEngine.EventSystems.EventTrigger>();
                var signal=Backing(signals.GetValue(id));
                if(trigger==null||signal==null||!trigger.triggers.Any(t=>t.eventID==UnityEngine.EventSystems.EventTriggerType.PointerEnter&&Wired(t.callback,signal))||
                    !trigger.triggers.Any(t=>t.eventID==UnityEngine.EventSystems.EventTriggerType.PointerExit&&Wired(t.callback,signal)))
                    errors.Add(prefix+"Tooltip "+e+" has no serialized enter/exit dispatch.");
            }
            for(int e=0;e<roots.Length;e++)
                if(roots[e]&&!used.Contains(e))errors.Add(prefix+"Unowned serialized tooltip root "+e);
        }

        private static void InspectProcedural(UdonBehaviour ub,GameObject[] objects,Slider[] sliders,List<string> errors,string prefix)
        {
            int count=objects.Length;
            var procedural=Read(ub,"elemProcedural") as bool[];
            var parts=Read(ub,"elemSliderParts") as int[];
            var background=Read(ub,"elemBg") as Image[];
            var boxes=Read(ub,"elemToggleBox") as Image[];
            var marks=Read(ub,"elemSelectionMark") as Image[];
            if(procedural==null||parts==null||background==null||boxes==null||marks==null||
                procedural.Length!=count||parts.Length!=count||background.Length!=count||
                boxes.Length!=count||marks.Length!=count)
            {
                errors.Add(prefix+"Missing or mismatched procedural graphic tables; rebuild the view.");
                return;
            }
            for(int e=0;e<count;e++)
            {
                if(procedural[e])Check(background[e],e,"background",true,false);
                if((parts[e]&1)!=0)Check(Part(sliders[e],false),e,"fill",true,true);
                if((parts[e]&2)!=0)Check(Part(sliders[e],true),e,"thumb",true,false);
                if(boxes[e]!=null)Check(boxes[e],e,"checkbox",false,true);
                if(marks[e]!=null)Check(marks[e],e,"selection mark",false,true);
            }
            void Check(Image graphic,int e,string role,bool requireSdf,bool nonRaycasting)
            {
                if(graphic==null||objects[e]==null||!graphic.transform.IsChildOf(objects[e].transform))
                {
                    errors.Add(prefix+"Missing or misrouted "+role+" graphic for element "+e);
                    return;
                }
                string shader=graphic.material!=null&&graphic.material.shader!=null?graphic.material.shader.name:"";
                bool panel=shader=="Declarative uGUI/SDF Panel";
                bool sdf=panel||shader=="Declarative uGUI/SDF Symbol";
                if(requireSdf&&!panel)errors.Add(prefix+"Missing SDF panel material on "+role+" of element "+e);
                if(sdf&&(graphic.sprite!=null||graphic.overrideSprite!=null||graphic.type!=Image.Type.Simple||graphic.preserveAspect))
                    errors.Add(prefix+"SDF "+role+" requires a full sprite-less quad at element "+e);
                if(nonRaycasting&&graphic.raycastTarget)
                    errors.Add(prefix+"Decorative "+role+" intercepts pointer events at element "+e);
            }
        }

        private static Image Part(Slider slider,bool thumb)
        {
            if(slider==null)return null;
            var rect=thumb?slider.handleRect:slider.fillRect;
            return rect!=null?rect.GetComponent<Image>():null;
        }

        private static object Read(UdonBehaviour behaviour, string name)
        {
            if (behaviour != null && behaviour.publicVariables.TryGetVariableValue(name, out object value)) return value;
            return null;
        }

        private static UdonBehaviour Backing(object value)
        {
            if (value is UdonBehaviour ub) return ub;
            if (value is UdonSharpBehaviour proxy) return UdonSharpEditorUtility.GetBackingUdonBehaviour(proxy);
            return null;
        }

        private static bool Wired(UnityEventBase evt, UdonBehaviour signal)
        {
            for (int i = 0; i < evt.GetPersistentEventCount(); i++)
                if (evt.GetPersistentTarget(i) == signal && evt.GetPersistentMethodName(i) == "SendCustomEvent" &&
                    evt.GetPersistentListenerState(i) != UnityEventCallState.Off) return true;
            return false;
        }

        [MenuItem("AUI/Validate Selected Runtime Prefabs", false, 31)]
        private static void ValidateSelected()
        {
            AuiProgramAssets.ForgetPrograms();
            foreach (string path in AuiMenu.SelectedViews().Where(AuiBuildQueue.Eligible))
            {
                var asset = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                var errors = Inspect(asset);
                if (errors.Count == 0) Debug.Log("[AUI] Serialized runtime prefab audit passed: " + path, asset);
                else Debug.LogError("[AUI] Serialized runtime prefab audit failed: " + path + "\n" + string.Join("\n", errors), asset);
            }
        }
    }
}
