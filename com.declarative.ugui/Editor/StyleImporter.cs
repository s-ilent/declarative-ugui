// SPDX-License-Identifier: MPL-2.0
using System.IO;
using UnityEditor.AssetImporters;
using UnityEngine;

namespace DeclarativeUGUI.Editor
{
    [ScriptedImporter(1,"auis")]
    public sealed class StyleImporter : ScriptedImporter
    {
        public override void OnImportAsset(AssetImportContext ctx)
        {
            var asset=new TextAsset(File.ReadAllText(ctx.assetPath));
            ctx.AddObjectToAsset("style",asset); ctx.SetMainObject(asset);
        }
    }
}
