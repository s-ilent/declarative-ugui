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
