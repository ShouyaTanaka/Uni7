using System.Linq;
using Uni7.Events;
using UnityEditor;
using UnityEngine;

namespace Uni7.Editor.Events
{
    [CustomEditor(typeof(Uni7EventButton))]
    [CanEditMultipleObjects]
    public sealed class Uni7EventButtonEditor : UnityEditor.Editor
    {
        private SerializedProperty emitOnClick;
        private SerializedProperty eventCategory;
        private SerializedProperty eventName;
        private SerializedProperty parameters;
        private EventDefinitionDatabase database;

        private void OnEnable()
        {
            emitOnClick = serializedObject.FindProperty("emitOnClick");
            eventCategory = serializedObject.FindProperty("eventCategory");
            eventName = serializedObject.FindProperty("eventName");
            parameters = serializedObject.FindProperty("parameters");
            string[] guids = AssetDatabase.FindAssets("t:EventDefinitionDatabase");
            if (guids.Length > 0)
                database = AssetDatabase.LoadAssetAtPath<EventDefinitionDatabase>(AssetDatabase.GUIDToAssetPath(guids[0]));
        }

        public override void OnInspectorGUI()
        {
            serializedObject.Update();
            EditorGUILayout.PropertyField(emitOnClick, new GUIContent("Emit On Click"));

            if (database == null)
            {
                EditorGUILayout.HelpBox("EventDefinitionDatabaseが見つかりません。Event Generatorでデータベースを作成してください。", MessageType.Info);
                EditorGUILayout.PropertyField(eventCategory, new GUIContent("Event Category"));
                EditorGUILayout.PropertyField(eventName, new GUIContent("Event Name"));
                DrawParameters();
            }
            else
            {
                DrawCategorySelector();
                DrawEventSelector();
                DrawParameters();
            }

            serializedObject.ApplyModifiedProperties();
        }

        private void DrawCategorySelector()
        {
            string[] categories = database.categories.Where(item => item != null && !string.IsNullOrWhiteSpace(item.categoryName)).Select(item => item.categoryName).ToArray();
            if (categories.Length == 0)
            {
                EditorGUILayout.HelpBox("Eventカテゴリが定義されていません。", MessageType.Warning);
                EditorGUILayout.PropertyField(eventCategory, new GUIContent("Event Category"));
                return;
            }
            int index = System.Array.IndexOf(categories, eventCategory.stringValue);
            int selected = EditorGUILayout.Popup("Event Category", Mathf.Max(0, index), categories);
            eventCategory.stringValue = categories[selected];
        }

        private void DrawEventSelector()
        {
            EventCategoryDefinition category = database.categories.FirstOrDefault(item => item != null && item.categoryName == eventCategory.stringValue);
            string[] events = category?.events?.Where(item => item != null && !string.IsNullOrWhiteSpace(item.eventName)).Select(item => item.eventName).ToArray() ?? new string[0];
            if (events.Length == 0)
            {
                EditorGUILayout.HelpBox("選択したカテゴリにEventがありません。", MessageType.Warning);
                EditorGUILayout.PropertyField(eventName, new GUIContent("Event Name"));
                return;
            }
            int index = System.Array.IndexOf(events, eventName.stringValue);
            int selected = EditorGUILayout.Popup("Event Name", Mathf.Max(0, index), events);
            eventName.stringValue = events[selected];

            EventDefinition definition = category.events.FirstOrDefault(item => item != null && item.eventName == eventName.stringValue);
            if (definition != null)
            {
                if ((definition.parameters == null || definition.parameters.Count == 0) && definition.parameterType != EventParameterType.None)
                    EditorGUILayout.HelpBox("このEventは旧形式の単一引数定義です。Event Generatorで保存・生成すると新形式に移行できます。", MessageType.Info);
                SyncParameterCount(definition);
            }
        }

        private void SyncParameterCount(EventDefinition definition)
        {
            int count = definition.parameters != null && definition.parameters.Count > 0
                ? definition.parameters.Count
                : definition.parameterType == EventParameterType.None ? 0 : 1;
            while (parameters.arraySize < count) parameters.InsertArrayElementAtIndex(parameters.arraySize);
            while (parameters.arraySize > count) parameters.DeleteArrayElementAtIndex(parameters.arraySize - 1);
            for (int i = 0; i < count; i++)
            {
                EventParameterType type = definition.parameters != null && definition.parameters.Count > 0
                    ? definition.parameters[i].parameterType : definition.parameterType;
                SerializedProperty item = parameters.GetArrayElementAtIndex(i);
                item.FindPropertyRelative("parameterType").enumValueIndex = (int)type;
                SerializedProperty value = item.FindPropertyRelative("value");
                SerializedProperty objectValue = item.FindPropertyRelative("objectValue");
                if (type == EventParameterType.GameObject)
                    EditorGUILayout.PropertyField(objectValue, new GUIContent(definition.parameters != null && definition.parameters.Count > 0 ? definition.parameters[i].parameterName : "Value"));
                else if (type != EventParameterType.None)
                    EditorGUILayout.PropertyField(value, new GUIContent(definition.parameters != null && definition.parameters.Count > 0 ? definition.parameters[i].parameterName + " (" + type + ")" : "Value (" + type + ")"));
            }
        }

        private void DrawParameters()
        {
            if (database == null || string.IsNullOrEmpty(eventName.stringValue))
                EditorGUILayout.PropertyField(parameters, new GUIContent("Parameters"), true);
        }
    }
}
