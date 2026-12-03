#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;
using System.Collections.Generic;
using System.Linq;

namespace Uni7.Input.Editor
{
    public sealed class InputDebuggerWindow : EditorWindow
    {
        private Uni7Input target;
        private Vector2 scroll;
        private readonly Queue<string> eventLog = new Queue<string>();
        private void OnEnable() => Uni7InputEvents.Raised += OnInputEvent;
        private void OnDisable() => Uni7InputEvents.Raised -= OnInputEvent;
        private void OnInputEvent(InputEventData data)
        {
            eventLog.Enqueue($"{data.Time:F3}  {data.MapName}/{data.ActionName}  {data.Phase}  {FormatValue(data)}");
            while (eventLog.Count > 50) eventLog.Dequeue();
            Repaint();
        }
        private static string FormatValue(InputEventData data)
        {
            switch (data.ValueKind)
            {
                case InputValueKind.Button: return data.ButtonValue.ToString();
                case InputValueKind.Axis: return data.AxisValue.ToString("F2");
                default: return data.Vector2Value.ToString("F2");
            }
        }
        [MenuItem("Tools/Uni7/Input/Debugger")]
        public static void Open() => GetWindow<InputDebuggerWindow>("Input Debugger");
        private void OnGUI()
        {
            target = (Uni7Input)EditorGUILayout.ObjectField("Uni7 Input", target, typeof(Uni7Input), true);
            if (target == null) { EditorGUILayout.HelpBox("Play Mode中のUni7Inputコンポーネントを指定してください。", MessageType.Info); return; }
            EditorGUILayout.LabelField("Device", target.ActiveDevice);
            if (!EditorApplication.isPlaying || target.RuntimeAsset == null)
            { EditorGUILayout.HelpBox("Play Modeで初期化済みのInputを表示します。", MessageType.Info); return; }
            using (var scope = new EditorGUILayout.ScrollViewScope(scroll))
            {
                scroll = scope.scrollPosition;
                foreach (var map in target.RuntimeAsset.actionMaps)
                {
                    EditorGUILayout.LabelField(map.name, EditorStyles.boldLabel);
                    foreach (var action in map.actions)
                    {
                        string value = !action.enabled ? "Disabled" : action.expectedControlType == "Vector2" ? action.ReadValue<Vector2>().ToString("F2") :
                            action.expectedControlType == "Axis" ? action.ReadValue<float>().ToString("F2") : action.IsPressed().ToString();
                        using (new EditorGUILayout.HorizontalScope(EditorStyles.helpBox))
                        {
                            EditorGUILayout.LabelField(action.name, GUILayout.Width(150));
                            EditorGUILayout.LabelField(value);
                            GUILayout.Label(action.enabled ? "Enabled" : "Disabled", GUILayout.Width(65));
                        }
                    }
                }
            }
            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Event Log", EditorStyles.boldLabel);
            foreach (string entry in eventLog.Reverse()) EditorGUILayout.LabelField(entry, EditorStyles.miniLabel);
            Repaint();
        }
    }
}
#endif
