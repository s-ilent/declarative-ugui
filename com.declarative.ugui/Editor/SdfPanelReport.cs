// SPDX-License-Identifier: MPL-2.0
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace DeclarativeUGUI.Editor
{
    /// <summary>Read-only structural snapshot. Never calls materialForRendering,
    /// forces a canvas rebuild, or creates a stencil material.</summary>
    public sealed class SdfPanelReport
    {
        public sealed class Usage
        {
            public Material Material;
            public string Tier;
            public int Images, Active;
        }

        static readonly (string keyword,string label)[] Tiers={
            (SdfPanelMaterials.FlatKeyword,"Flat"),
            (SdfPanelMaterials.FeatherKeyword,"Feathered fill"),
            (SdfPanelMaterials.RoundedKeyword,"Rounded"),
            (SdfPanelMaterials.CircularSurfaceKeyword,"Circular surface"),
            (SdfPanelMaterials.CircularKeyword,"Circular decorated"),
            (SdfPanelMaterials.ShadowKeyword,"Exterior shadow"),
            (SdfPanelMaterials.CircularShadowKeyword,"Circular exterior shadow"),
            (SdfPanelMaterials.MorphKeyword,"Morph"),
            (SdfPanelMaterials.CircularMorphKeyword,"Circular morph")
        };

        public int Images, Active, Exterior, StencilMasked, RectMasked, CanvasContexts, OutsideCanvas;
        public int OtherGraphics, DuplicateKeys;
        public Usage[] Materials=Array.Empty<Usage>();
        public string[] Issues=Array.Empty<string>();

        static bool ActiveWithin(Behaviour component,Transform root)
        {
            if(!component.enabled)return false;
            for(var t=component.transform;t!=null;t=t.parent)
            {
                if(!t.gameObject.activeSelf)return false;
                if(t==root)break;
            }
            return true;
        }

        public static SdfPanelReport Inspect(GameObject root)
        {
            var result=new SdfPanelReport();
            if(root==null)return result;
            var usages=new Dictionary<Material,Usage>();
            var canvases=new HashSet<Canvas>();
            var issues=new List<string>();
            foreach(var graphic in root.GetComponentsInChildren<Graphic>(true))
            {
                if(!(graphic is Image image)){result.OtherGraphics++;continue;}
                var material=image.material;
                bool symbol=material!=null&&material.shader!=null&&material.shader.name=="Declarative uGUI/SDF Symbol";
                if(!symbol&&(material==null||material.shader==null||material.shader.name!="Declarative uGUI/SDF Panel"))
                {result.OtherGraphics++;continue;}
                result.Images++;
                bool active=ActiveWithin(image,root.transform);
                if(active)result.Active++;
                if(!usages.TryGetValue(material,out var usage))
                {
                    var keywords=Tiers.Where(t=>material.IsKeywordEnabled(t.keyword)).ToArray();
                    usage=new Usage{Material=material,Tier=symbol?(material.IsKeywordEnabled(SdfPanelMaterials.SymbolUvKeyword)?"Symbol UV":"Symbol aspect-correct"):keywords.Length==0?"Full":keywords.Length==1?keywords[0].label:"Conflicting keywords"};
                    usages.Add(material,usage);
                    if(keywords.Length>1)issues.Add(material.name+": multiple mutually exclusive SDF tier keywords.");
                }
                usage.Images++;
                if(active)usage.Active++;
                bool exterior=material.HasProperty("_ShadowOnly")&&material.GetFloat("_ShadowOnly")>.5f;
                if(exterior)result.Exterior++;
                if(image.sprite!=null||image.overrideSprite!=null||image.type!=Image.Type.Simple||image.preserveAspect)
                    issues.Add(image.name+": procedural Image must use sprite-less Simple full-quad geometry.");
                if(exterior&&image.raycastTarget)issues.Add(image.name+": exterior shadow is a raycast target.");
                if(symbol&&image.raycastTarget)issues.Add(image.name+": decorative symbol is a raycast target.");

                var canvas=image.GetComponentInParent<Canvas>(true);
                if(canvas!=null)canvases.Add(canvas);else result.OutsideCanvas++;
                bool stencil=false,rect=false;
                for(var t=image.transform.parent;t!=null;t=t.parent)
                {
                    var mask=t.GetComponent<Mask>();
                    var clip=t.GetComponent<RectMask2D>();
                    stencil|=mask!=null&&mask.enabled;
                    rect|=clip!=null&&clip.enabled;
                }
                if(stencil)result.StencilMasked++;
                if(rect)result.RectMasked++;
            }
            result.CanvasContexts=canvases.Count;
            result.Materials=usages.Values.OrderByDescending(x=>x.Images)
                .ThenBy(x=>x.Material.name,StringComparer.Ordinal).ToArray();
            // Names are generated recipe identifiers, not evidence that two
            // edited materials still contain identical properties.
            result.DuplicateKeys=result.Materials.Where(x=>x.Material.name.StartsWith("sdf-",StringComparison.Ordinal))
                .GroupBy(x=>x.Material.name,StringComparer.Ordinal).Sum(g=>g.Count()-1);
            result.Issues=issues.ToArray();
            return result;
        }

        public void Draw()
        {
            if(Images==0){EditorGUILayout.LabelField("No procedural Images.",EditorStyles.miniLabel);return;}
            EditorGUILayout.LabelField("SDF Images",$"{Images} ({Active} hierarchy-enabled)");
            EditorGUILayout.LabelField("Base material objects",$"{Materials.Length} ({Materials.Count(x=>x.Active>0)} enabled use)");
            EditorGUILayout.LabelField("Reuse ratio",$"{(double)Images/Materials.Length:0.0} Images per material");
            EditorGUILayout.LabelField("Exterior shadow Images",Exterior.ToString());
            EditorGUILayout.LabelField("Nearest Canvas contexts",CanvasContexts.ToString());
            if(OutsideCanvas>0)EditorGUILayout.LabelField("Awaiting a parent Canvas",OutsideCanvas.ToString());
            EditorGUILayout.LabelField("Ancestor stencil / rect masks",$"{StencilMasked} / {RectMasked} Images");
            EditorGUILayout.LabelField("Other graphics",OtherGraphics.ToString());
            EditorGUILayout.Space(2);
            EditorGUILayout.LabelField("Shader tier",EditorStyles.boldLabel);
            foreach(var group in Materials.GroupBy(x=>x.Tier).OrderBy(g=>g.Key,StringComparer.Ordinal))
                EditorGUILayout.LabelField(group.Key,$"{group.Sum(x=>x.Images)} Images / {group.Count()} mats");
            EditorGUILayout.Space(2);
            EditorGUILayout.LabelField("Most-used base materials",EditorStyles.boldLabel);
            foreach(var usage in Materials.Take(12))
                using(new EditorGUILayout.HorizontalScope())
                {
                    // A material may disappear after an import or preview replacement.
                    if(usage.Material!=null&&GUILayout.Button(usage.Material.name,EditorStyles.linkLabel))
                        EditorGUIUtility.PingObject(usage.Material);
                    GUILayout.FlexibleSpace();
                    GUILayout.Label($"{usage.Images} ({usage.Active} enabled)",EditorStyles.miniLabel);
                }
            if(Materials.Length>12)EditorGUILayout.LabelField($"{Materials.Length-12} more materials",EditorStyles.miniLabel);
            if(DuplicateKeys>0)EditorGUILayout.HelpBox($"{DuplicateKeys} additional material objects share generated recipe keys. Nested imported assets can own separate objects; inspect before consolidating.",MessageType.Info);
            if(Exterior>0||StencilMasked>0||RectMasked>0||CanvasContexts>1||OtherGraphics>0)
                EditorGUILayout.HelpBox("Canvas boundaries, stencil copies, clipping, exterior layers and intervening graphics can break batches. Inspect actual batches in Unity's Frame Debugger.",MessageType.Info);
            foreach(var issue in Issues.Take(8))EditorGUILayout.HelpBox(issue,MessageType.Warning);
            if(Issues.Length>8)EditorGUILayout.LabelField($"{Issues.Length-8} additional issues",EditorStyles.miniLabel);
            EditorGUILayout.LabelField("Structural counts, including inactive pages/templates. Enabled is not pixel visibility; base materials are not draw calls.",EditorStyles.wordWrappedMiniLabel);
        }
    }
}
