#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Uni7.Input.Editor
{
    public sealed class InputEditorWindow : EditorWindow
    {
        private InputConfig config;
        private Vector2 scroll;
        private readonly Dictionary<string, bool> foldouts = new Dictionary<string, bool>();
        [MenuItem("Tools/Uni7/Input/Config Editor")]
        public static void Open() => GetWindow<InputEditorWindow>("Uni7 Input");
        [MenuItem("Assets/Create/Uni7/Input Config")]
        private static void CreateConfig()
        {
            var asset = CreateInstance<InputConfig>();
            string path = AssetDatabase.GenerateUniqueAssetPath("Assets/Uni7InputConfig.asset");
            AssetDatabase.CreateAsset(asset, path); AssetDatabase.SaveAssets(); Selection.activeObject = asset;
            var window = GetWindow<InputEditorWindow>("Uni7 Input"); window.config = asset;
        }
        private void OnGUI()
        {
            EditorGUILayout.LabelField("UNI7 INPUT CONFIGURATION", EditorStyles.boldLabel);
            config = (InputConfig)EditorGUILayout.ObjectField("Config", config, typeof(InputConfig), false);
            if (config == null)
            {
                EditorGUILayout.HelpBox("InputConfigを作成または選択してください。", MessageType.Info);
                if (GUILayout.Button("Create Input Config")) CreateConfig();
                return;
            }
            Undo.RecordObject(config, "Edit Uni7 Input Config");
            config.EditorEnsureIds();
            EditorGUI.BeginChangeCheck();
            config.EditorConfigName = EditorGUILayout.TextField("Config Name", config.EditorConfigName);
            using (new EditorGUI.DisabledScope(true))
                EditorGUILayout.ObjectField("Generated Asset", config.GeneratedAsset, typeof(InputActionAsset), false);
            using (var scope = new EditorGUILayout.ScrollViewScope(scroll))
            {
                scroll = scope.scrollPosition;
                var maps = config.EditorMaps;
                for (int i = 0; i < maps.Count; i++) DrawMap(maps[i], i);
            }
            if (GUILayout.Button("＋ Add Map")) { Undo.RecordObject(config, "Add Input Map"); config.EditorAddMap(); EditorUtility.SetDirty(config); }
            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("Validate")) ShowValidation();
                GUI.backgroundColor = new Color(.55f, .85f, 1f);
                if (GUILayout.Button("Generate Input Asset", GUILayout.Height(30))) Generate();
                GUI.backgroundColor = Color.white;
            }
            if (EditorGUI.EndChangeCheck()) EditorUtility.SetDirty(config);
            EditorGUILayout.HelpBox("GenerateはUni7管理下のAssetのみ更新します。既存の生成先が別Assetの場合は上書きせず停止します。", MessageType.None);
        }
        private void DrawMap(InputMapData map, int index)
        {
            if (map == null) return;
            if (!foldouts.ContainsKey(map.Id)) foldouts[map.Id] = true;
            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                using (new EditorGUILayout.HorizontalScope())
                {
                    foldouts[map.Id] = EditorGUILayout.Foldout(foldouts[map.Id], string.IsNullOrEmpty(map.EditorName) ? "Map" : map.EditorName, true, EditorStyles.boldLabel);
                    GUILayout.FlexibleSpace(); map.EditorEnabled = GUILayout.Toggle(map.EditorEnabled, "Enabled", GUILayout.Width(75));
                    if (GUILayout.Button("×", GUILayout.Width(24)) && EditorUtility.DisplayDialog("Remove Map", "Remove this Map and its Actions?", "Remove", "Cancel")) { Undo.RecordObject(config, "Remove Input Map"); config.EditorMaps.RemoveAt(index); EditorUtility.SetDirty(config); }
                }
                if (!foldouts[map.Id]) return;
                map.EditorName = EditorGUILayout.TextField("Map Name", map.EditorName);
                for (int i = 0; i < map.EditorActions.Count; i++) DrawAction(map, map.EditorActions[i], i);
                if (GUILayout.Button("＋ Add Action")) { Undo.RecordObject(config, "Add Input Action"); map.EditorAddAction(); EditorUtility.SetDirty(config); }
            }
        }
        private void DrawAction(InputMapData map, InputActionData action, int index)
        {
            if (action == null) return;
            using (new EditorGUILayout.VerticalScope("box"))
            {
                using (new EditorGUILayout.HorizontalScope())
                {
                    action.EditorName = EditorGUILayout.TextField(action.EditorName);
                    action.EditorKind = (InputValueKind)EditorGUILayout.EnumPopup(action.EditorKind, GUILayout.Width(90));
                    action.EditorEnabled = GUILayout.Toggle(action.EditorEnabled, "On", GUILayout.Width(38));
                    if (GUILayout.Button("×", GUILayout.Width(22))) { Undo.RecordObject(config, "Remove Input Action"); map.EditorActions.RemoveAt(index); EditorUtility.SetDirty(config); return; }
                }
                action.EditorNotification = (InputNotificationMode)EditorGUILayout.EnumPopup("Notify", action.EditorNotification);
                action.EditorCategory = EditorGUILayout.TextField("Event Category", action.EditorCategory);
                action.EditorEventName = EditorGUILayout.TextField("Event Name Base", action.EditorEventName);
                for (int i = 0; i < action.EditorBindings.Count; i++) DrawBinding(action.EditorBindings[i], action, i);
                if (GUILayout.Button("＋ Add Binding")) { Undo.RecordObject(config, "Add Input Binding"); action.EditorAddBinding(); EditorUtility.SetDirty(config); }
            }
        }
        private void DrawBinding(InputBindingData b, InputActionData action, int index)
        {
            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                using (new EditorGUILayout.HorizontalScope())
                {
                    b.EditorKind = (InputBindingKind)EditorGUILayout.EnumPopup(b.EditorKind);
                    b.EditorDevice = (InputDeviceKind)EditorGUILayout.EnumPopup(b.EditorDevice);
                    b.EditorEnabled = GUILayout.Toggle(b.EditorEnabled, "On", GUILayout.Width(38));
                    if (GUILayout.Button("×", GUILayout.Width(22))) { Undo.RecordObject(config, "Remove Input Binding"); action.EditorBindings.RemoveAt(index); EditorUtility.SetDirty(config); return; }
                }
                if (b.EditorKind == InputBindingKind.Direct || b.EditorKind == InputBindingKind.OneModifier || b.EditorKind == InputBindingKind.TwoModifiers)
                {
                    b.EditorPath = EditorGUILayout.TextField("Path", b.EditorPath);
                    if (b.EditorKind != InputBindingKind.Direct) b.EditorModifier = EditorGUILayout.TextField("Modifier", b.EditorModifier);
                    if (b.EditorKind == InputBindingKind.TwoModifiers) b.EditorDown = EditorGUILayout.TextField("Modifier 2", b.EditorDown);
                }
                if (b.EditorKind == InputBindingKind.OneDAxis)
                {
                    b.EditorPositive = EditorGUILayout.TextField("Positive", b.EditorPositive);
                    b.EditorNegative = EditorGUILayout.TextField("Negative", b.EditorNegative);
                }
                if (b.EditorKind == InputBindingKind.TwoDVector)
                {
                    b.EditorUp = EditorGUILayout.TextField("Up", b.EditorUp); b.EditorDown = EditorGUILayout.TextField("Down", b.EditorDown);
                    b.EditorLeft = EditorGUILayout.TextField("Left", b.EditorLeft); b.EditorRight = EditorGUILayout.TextField("Right", b.EditorRight);
                }
            }
        }
        private void ShowValidation()
        {
            if (InputGenerator.Validate(config, out List<string> errors)) EditorUtility.DisplayDialog("Uni7 Input", "Validation succeeded.", "OK");
            else EditorUtility.DisplayDialog("Uni7 Input - Validation", string.Join("\n", errors), "OK");
        }
        private void Generate()
        {
            if (!InputGenerator.Validate(config, out var errors)) { EditorUtility.DisplayDialog("Validation Failed", string.Join("\n", errors), "OK"); return; }
            string folder = "Assets/Scripts/GenerateEvents/Input";
            EnsureFolder("Assets/Scripts/GenerateEvents/Input"); EnsureFolder(folder);
            string desiredPath = folder + "/" + MakeSafe(config.EditorConfigName) + "_InputAsset.asset";
            string configOwnerGuid = AssetDatabase.AssetPathToGUID(AssetDatabase.GetAssetPath(config));
            if (string.IsNullOrEmpty(configOwnerGuid))
            {
                EditorUtility.DisplayDialog("安全のため中止", "InputConfigをAssetとして保存してからGenerateしてください。", "OK"); return;
            }
            string previousGeneratedPath = string.IsNullOrEmpty(config.GeneratedAssetGuid)
                ? string.Empty : AssetDatabase.GUIDToAssetPath(config.GeneratedAssetGuid);
            string path = !string.IsNullOrEmpty(previousGeneratedPath) && config.GeneratedOwnerConfigGuid == configOwnerGuid
                ? previousGeneratedPath : desiredPath;
            string existingGuid = AssetDatabase.AssetPathToGUID(path);
            bool hasExistingAsset = !string.IsNullOrEmpty(existingGuid);
            bool isRecordedAsOwned = hasExistingAsset &&
                existingGuid == config.GeneratedAssetGuid &&
                config.GeneratedOwnerConfigGuid == configOwnerGuid;

            // Older configs may already reference the generated asset but lack ownership metadata.
            // A direct serialized reference to the exact asset is sufficient to migrate that metadata.
            string referencedAssetPath = config.GeneratedAsset != null
                ? AssetDatabase.GetAssetPath(config.GeneratedAsset)
                : string.Empty;
            bool isReferencedByThisConfig = hasExistingAsset &&
                config.GeneratedAsset != null &&
                referencedAssetPath == path &&
                AssetDatabase.AssetPathToGUID(referencedAssetPath) == existingGuid;

            InputActionAsset existingAsset = hasExistingAsset
                ? AssetDatabase.LoadAssetAtPath<InputActionAsset>(path)
                : null;
            bool explicitlyAdoptExistingAsset = false;

            if (hasExistingAsset && !isRecordedAsOwned && !isReferencedByThisConfig)
            {
                if (existingAsset == null)
                {
                    EditorUtility.DisplayDialog("安全のため中止",
                        "生成先にはInputActionAsset以外のAssetが存在します。上書きしません。生成先を変更してください。", "OK");
                    return;
                }

                explicitlyAdoptExistingAsset = EditorUtility.DisplayDialog(
                    "既存Input Assetの引き継ぎ確認",
                    "生成先には既存のInputActionAssetがありますが、このInputConfigとの所有関係を確認できません。\n\n" +
                    "このAssetをこのInputConfigの生成先として登録し、今回の設定内容で更新しますか？\n" +
                    "既存Assetの内容は更新されます。別用途で使用しているAssetの場合は「中止」を選んでください。",
                    "引き継いで更新", "中止");
                if (!explicitlyAdoptExistingAsset) return;
            }

            if (isReferencedByThisConfig &&
                !string.IsNullOrEmpty(config.GeneratedOwnerConfigGuid) &&
                config.GeneratedOwnerConfigGuid != configOwnerGuid)
            {
                EditorUtility.DisplayDialog("安全のため中止",
                    "このInputActionAssetは別のInputConfigの所有情報を持っています。意図しない共有・上書きを防ぐため中止しました。", "OK");
                return;
            }

            InputActionAsset generated = null;
            try
            {
                generated = InputGenerator.Generate(config, path);
                if (hasExistingAsset)
                {
                    var old = existingAsset;
                    if (old == null) throw new System.InvalidOperationException("既存Assetの型がInputActionAssetではありません。");
                    string previousJson = old.ToJson();
                    try { old.LoadFromJson(generated.ToJson()); }
                    catch
                    {
                        old.LoadFromJson(previousJson);
                        throw;
                    }
                    old.name = generated.name;
                    DestroyImmediate(generated); generated = old;
                    EditorUtility.SetDirty(old);
                }
                else AssetDatabase.CreateAsset(generated, path);
                string guid = AssetDatabase.AssetPathToGUID(path);
                config.EditorSetGeneratedAsset(generated, guid, configOwnerGuid);
                EditorUtility.SetDirty(config); AssetDatabase.SaveAssets(); AssetDatabase.Refresh();
                if (Uni7.Events.EventManagerGeneratorWindow.SyncInputEvents(config, out string eventError))
                    EditorUtility.DisplayDialog("Uni7 Input", "InputActionAssetとUni7 Eventの生成が完了しました。", "OK");
                else
                    EditorUtility.DisplayDialog("Uni7 Input", "InputActionAssetは生成されましたが、Uni7 Eventの同期に失敗しました。\n" + eventError, "OK");
            }
            catch (System.Exception ex)
            {
                if (generated != null && !AssetDatabase.Contains(generated)) DestroyImmediate(generated);
                Debug.LogException(ex); EditorUtility.DisplayDialog("Generate Failed", ex.Message, "OK");
            }
        }
        private static string MakeSafe(string value)
        {
            foreach (char c in Path.GetInvalidFileNameChars()) value = value.Replace(c, '_');
            return string.IsNullOrWhiteSpace(value) ? "InputConfig" : value;
        }
        private static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            string parent = Path.GetDirectoryName(path).Replace('\\', '/'); string name = Path.GetFileName(path);
            if (!AssetDatabase.IsValidFolder(parent)) EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, name);
        }
    }
}
#endif
