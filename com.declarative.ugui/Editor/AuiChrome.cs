// SPDX-License-Identifier: MPL-2.0
// Adapted from AUI Editor/Build/AuiPrefabBuilder.cs (PackageSprite and RoundedSprite).
// Relocated to the SDK-independent package; both prefab builders share the original AUI sprites.
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace DeclarativeUGUI.Editor
{
    public static class AuiChrome
    {
        public const string SpriteDirectory = "Packages/com.declarative.ugui/Sprites";
        public static readonly int[] Radii = { 4, 8, 12, 16, 24 };
        public static Sprite LoadSprite(string name) => AssetDatabase.LoadAssetAtPath<Sprite>(SpriteDirectory + "/" + name + ".png");
        public static Sprite Rounded(float radius, bool border) => LoadSprite(RoundedName(radius,border));
        public static string RoundedName(float radius, bool border)
        {
            int best = 0;
            foreach (int r in Radii) if (r <= radius + 0.01f) best = r;
            string name = radius <= 0 ? "Square" : (border ? "Border" : "Rounded") + (best == 0 ? Radii[0] : best);
            if (radius <= 0 && border) name = "Border4";
            return name;
        }
        public static IEnumerable<string> Dependencies()
        {
            yield return SpriteDirectory + "/Square.png";
            foreach (int r in Radii)
            {
                yield return SpriteDirectory + "/Rounded" + r + ".png";
                yield return SpriteDirectory + "/Border" + r + ".png";
            }
            foreach (string name in new[]{"Circle", "HueBar", "SatRamp", "ValRamp"})
                yield return SpriteDirectory + "/" + name + ".png";
        }
    }
}
