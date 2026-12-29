// SPDX-License-Identifier: MPL-2.0
using System;
using System.Linq;
using UnityEditor;
using UnityEditor.AssetImporters;
using UnityEngine;
namespace DeclarativeUGUI.Editor
{
    // Discovery works in import workers too, without a static registration callback.
    public abstract class ViewRuntimeBackend
    {
        public virtual AuiRuntimeIntegration Integration => AuiRuntimeIntegration.VRChat;

        public static ViewRuntimeBackend Find(AuiRuntimeIntegration requested=AuiRuntimeIntegration.Auto)
        {
            var candidates=TypeCache.GetTypesDerivedFrom<ViewRuntimeBackend>().Where(t=>!t.IsAbstract)
                .Select(t=>(ViewRuntimeBackend)Activator.CreateInstance(t)).ToArray();
            // Existing imported views keep the VRChat runtime when both packages are
            // installed. Managed-only projects work with the same default settings.
            if(requested==AuiRuntimeIntegration.Auto)
                requested=candidates.Any(b=>b.Integration==AuiRuntimeIntegration.VRChat)
                    ?AuiRuntimeIntegration.VRChat:AuiRuntimeIntegration.Managed;
            var matches=candidates.Where(b=>b.Integration==requested).ToArray();
            if(matches.Length>1)throw new InvalidOperationException("More than one backend for "+requested+".");
            return matches.FirstOrDefault();
        }

        public static bool Uses(ViewImporter importer,AuiRuntimeIntegration integration)
            => importer!=null&&importer.auiRuntime&&Find(importer.runtimeIntegration)?.Integration==integration;
        public abstract GameObject Import(AssetImportContext ctx,ViewImporter settings,ViewSource metadata);
        public abstract void Prepare(string assetPath);
        public virtual string PreparationStatus(string assetPath) => null;
        public virtual bool PreparationFailed(string assetPath) => false;
        public virtual void Preview(string assetPath) { }
    }
}
