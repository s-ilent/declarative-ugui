// SPDX-License-Identifier: Apache-2.0
// Optional editor adapter. No SDK reference or custom runtime component in the base package.
// Canvas collider/shape setup adapted from Horizon GUI's AddInteraction (Apache-2.0).
using System;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEditor.Events;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace DeclarativeUGUI.Editor.VRChat
{
    public sealed class WorldTools:EditorWindow
    {
        Canvas canvas;
        Button button;
        Component udon;
        string eventName="Play";
        static Type Find(string fullName)=>AppDomain.CurrentDomain.GetAssemblies().Select(a=>a.GetType(fullName,false)).FirstOrDefault(t=>t!=null);
        [MenuItem("Tools/Declarative uGUI/VRChat world tools")]
        static void Open()=>GetWindow<WorldTools>("DUI VRChat");
        void OnGUI()
        {
            var shape=Find("VRC.SDK3.Components.VRCUiShape");
            var behaviour=Find("VRC.Udon.UdonBehaviour");
            if(shape==null||behaviour==null)
            {
                EditorGUILayout.HelpBox("VRChat Worlds SDK not detected. Native authoring does not need it.",MessageType.Info);return;
            }
            EditorGUILayout.LabelField("World-space interaction",EditorStyles.boldLabel);
            canvas=(Canvas)EditorGUILayout.ObjectField("Canvas",canvas,typeof(Canvas),true);
            using(new EditorGUI.DisabledScope(canvas==null||canvas.renderMode!=RenderMode.WorldSpace||EditorUtility.IsPersistent(canvas)))
                if(GUILayout.Button("Add / refresh VRChat UI shape and collider")) SetupCanvas(canvas,shape);
            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Persistent Button event",EditorStyles.boldLabel);
            button=(Button)EditorGUILayout.ObjectField("Button",button,typeof(Button),true);
            udon=(Component)EditorGUILayout.ObjectField("UdonBehaviour",udon,behaviour,true);
            eventName=EditorGUILayout.TextField("Custom event",eventName);
            using(new EditorGUI.DisabledScope(button==null||udon==null||string.IsNullOrWhiteSpace(eventName)||EditorUtility.IsPersistent(button)))
                if(GUILayout.Button("Add SendCustomEvent listener"))
                    try { Bind(button,udon,eventName.Trim()); }catch(Exception e){Debug.LogError("[DUI] "+e.Message);}
            EditorGUILayout.HelpBox("Use the actual UdonBehaviour (not its UdonSharp C# proxy). This writes a normal persistent UnityEvent. It does not generate Udon code or mutate events during UI regeneration. Refresh the collider if the Canvas size changes.",MessageType.Info);
        }
        static void SetupCanvas(Canvas canvas,Type shape)
        {
            var go=canvas.gameObject; var rect=(RectTransform)go.transform;
            Undo.IncrementCurrentGroup();int group=Undo.GetCurrentGroup();Undo.SetCurrentGroupName("Configure VRChat world UI");
            var box=go.GetComponent<BoxCollider>()??Undo.AddComponent<BoxCollider>(go);
            Undo.RecordObject(box,"Fit UI collider");
            box.isTrigger=true;box.center=new Vector3(rect.rect.center.x,rect.rect.center.y,0);box.size=new Vector3(rect.rect.width,rect.rect.height,25f);
            if(go.GetComponent(shape)==null) Undo.AddComponent(go,shape);
            EditorUtility.SetDirty(box);PrefabUtility.RecordPrefabInstancePropertyModifications(box);
            Undo.CollapseUndoOperations(group);
        }
        static void Bind(Button b,Component target,string evt)
        {
            if(EditorUtility.IsPersistent(target))throw new InvalidOperationException("Select an UdonBehaviour in the scene/prefab stage, not a prefab asset.");
            if(b.gameObject.scene!=target.gameObject.scene)throw new InvalidOperationException("Button and UdonBehaviour must be in the same scene or prefab stage.");
            var method=target.GetType().GetMethod("SendCustomEvent",BindingFlags.Public|BindingFlags.Instance,null,new[]{typeof(string)},null);
            if(method==null)throw new InvalidOperationException("UdonBehaviour.SendCustomEvent(string) not found.");
            var action=(UnityAction<string>)Delegate.CreateDelegate(typeof(UnityAction<string>),target,method);
            var serialized=new SerializedObject(b);
            var calls=serialized.FindProperty("m_OnClick.m_PersistentCalls.m_Calls");
            if(calls!=null) for(int i=0;i<calls.arraySize;i++)
            {
                var call=calls.GetArrayElementAtIndex(i);
                if(call.FindPropertyRelative("m_Target").objectReferenceValue==target && call.FindPropertyRelative("m_MethodName").stringValue=="SendCustomEvent" && call.FindPropertyRelative("m_Arguments.m_StringArgument").stringValue==evt)return;
            }
            Undo.RecordObject(b,"Wire Udon button");UnityEventTools.AddStringPersistentListener(b.onClick,action,evt);
            EditorUtility.SetDirty(b);PrefabUtility.RecordPrefabInstancePropertyModifications(b);
        }
    }
}
