// SPDX-License-Identifier: MPL-2.0
using UnityEngine;
using UnityEngine.UI;

namespace DeclarativeUGUI.Editor
{
    public static class WorldPrefabAuthoring
    {
        // Single imported hierarchy: no SaveAsPrefabAsset, no second prefab or nested sidecar.
        public static GameObject Wrap(GameObject panel,bool baked,Vector2 size,float scale)
        {
            var root=new GameObject("DUI World");
            try
            {
                var canvasObject=new GameObject("DUI World Canvas",typeof(RectTransform),typeof(Canvas),typeof(CanvasScaler),typeof(GraphicRaycaster));
                canvasObject.transform.SetParent(root.transform,false);
                canvasObject.GetComponent<Canvas>().renderMode=RenderMode.WorldSpace;
                var rect=(RectTransform)canvasObject.transform;
                rect.anchorMin=rect.anchorMax=rect.pivot=new Vector2(.5f,.5f);
                rect.sizeDelta=size;rect.anchoredPosition3D=Vector3.zero;
                rect.localScale=Vector3.one*(scale>0&&!float.IsInfinity(scale)?scale:.001f);
                panel.transform.SetParent(rect,false);
                var pr=(RectTransform)panel.transform;
                pr.anchorMin=baked?new Vector2(.5f,.5f):Vector2.zero;
                pr.anchorMax=baked?new Vector2(.5f,.5f):Vector2.one;
                pr.pivot=new Vector2(.5f,.5f);pr.sizeDelta=baked?size:Vector2.zero;
                pr.anchoredPosition3D=Vector3.zero;pr.localScale=Vector3.one;pr.localRotation=Quaternion.identity;
                rect.ForceUpdateRectTransforms();pr.ForceUpdateRectTransforms();
                LayoutRebuilder.ForceRebuildLayoutImmediate(pr);
                return root;
            }
            catch { Object.DestroyImmediate(root);throw; }
        }
    }
}
