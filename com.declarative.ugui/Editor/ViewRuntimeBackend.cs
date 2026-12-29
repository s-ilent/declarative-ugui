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
        public static ViewRuntimeBackend Find()
        {
            var candidates=TypeCache.GetTypesDerivedFrom<ViewRuntimeBackend>().Where(t=>!t.IsAbstract).ToArray();
            if(candidates.Length>1) throw new InvalidOperationException("More than one AUI runtime integration is installed.");
            return candidates.Length==0?null:(ViewRuntimeBackend)Activator.CreateInstance(candidates[0]);
        }
        public abstract GameObject Import(AssetImportContext ctx,ViewImporter settings,ViewSource metadata);
        public abstract void Prepare(string assetPath);
        public virtual string PreparationStatus(string assetPath) => null;
        public virtual bool PreparationFailed(string assetPath) => false;
        public virtual void Preview(string assetPath) { }
    }
}
