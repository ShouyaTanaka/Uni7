using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Uni7.Input
{
    /// <summary>Runtime facade for generated Uni7 Input assets.</summary>
    [DisallowMultipleComponent]
    public sealed class Uni7Input : MonoBehaviour
    {
        [SerializeField] private InputConfig config;
        [SerializeField] private bool initializeOnAwake = true;
        [SerializeField] private bool persistAcrossScenes;
        [SerializeField] private bool bridgeToEventManager = true;
        [SerializeField] private bool autoDetectDevice = true;
        [SerializeField] private bool enableAllMapsInitially;
        [SerializeField] private bool loadOverridesOnInitialize = true;
        [SerializeField] private bool autoSaveOverridesAfterRebind = true;

        private InputActionAsset runtimeAsset;
        private readonly Dictionary<string, InputAction> actions = new Dictionary<string, InputAction>(StringComparer.Ordinal);
        private readonly Dictionary<string, InputActionData> actionDefinitions = new Dictionary<string, InputActionData>(StringComparer.Ordinal);
        private readonly HashSet<string> enabledMaps = new HashSet<string>(StringComparer.Ordinal);
        private string activeDevice = "Unknown";
        private string overrideJson;
        private string activeConfigId;
        public InputConfig Config => config;
        public string ActiveDevice => activeDevice;
        public InputActionAsset RuntimeAsset => runtimeAsset;
        public event Action<string> DeviceChanged;

        private void Awake()
        {
            if (persistAcrossScenes) DontDestroyOnLoad(gameObject);
            if (initializeOnAwake && config != null) Initialize(config);
        }
        private void OnEnable()
        {
            InputSystem.onDeviceChange += OnDeviceChange;
            if (runtimeAsset != null && enabledMaps.Count > 0)
                foreach (string mapName in new List<string>(enabledMaps)) EnableMap(mapName);
        }
        private void OnDisable()
        {
            InputSystem.onDeviceChange -= OnDeviceChange;
            runtimeAsset?.Disable();
        }
        private void OnDestroy()
        {
            if (runtimeAsset == null) return;
            if (Application.isPlaying) Destroy(runtimeAsset);
            else DestroyImmediate(runtimeAsset);
            runtimeAsset = null;
        }
        private void Update()
        {
            if (runtimeAsset == null) return;
            foreach (var map in runtimeAsset.actionMaps)
            foreach (var action in map.actions)
            {
                var data = FindData(map.name, action.name);
                if (data == null || data.NotificationMode != InputNotificationMode.EveryFrame || !action.enabled) continue;
                Publish(map.name, action, InputEventPhase.Performed, data.ValueKind);
            }
        }

        public void Initialize(InputConfig inputConfig)
        {
            if (inputConfig == null) throw new ArgumentNullException(nameof(inputConfig));
            if (string.IsNullOrWhiteSpace(inputConfig.ConfigId))
                throw new InvalidOperationException($"InputConfig '{inputConfig.name}' にConfig IDがありません。Uni7 Input Editorで開いてGenerateしてください。");
            if (inputConfig.GeneratedAsset == null)
                throw new InvalidOperationException($"InputConfig '{inputConfig.name}' に生成済みInputActionAssetがありません。Uni7 Input GeneratorでGenerateしてください。");
            bool sameConfig = config != null && config.ConfigId == inputConfig.ConfigId;
            string savedOverrides = sameConfig ? overrideJson : null;
            Disable();
            if (runtimeAsset != null)
            {
                if (Application.isPlaying) Destroy(runtimeAsset);
                else DestroyImmediate(runtimeAsset);
            }
            runtimeAsset = null;
            actions.Clear(); actionDefinitions.Clear(); enabledMaps.Clear();
            config = inputConfig;
            activeConfigId = inputConfig.ConfigId;
            overrideJson = savedOverrides;
            var newRuntimeAsset = Instantiate(inputConfig.GeneratedAsset);
            newRuntimeAsset.name = inputConfig.GeneratedAsset.name + "_Runtime";
            try
            {
                foreach (var mapData in inputConfig.Maps)
                {
                    if (newRuntimeAsset.FindActionMap(mapData.MapName, false) == null)
                        throw new InvalidOperationException($"生成AssetにMap '{mapData.MapName}' がありません。Configを再Generateしてください。");
                    foreach (var actionData in mapData.Actions)
                        if (actionData != null && newRuntimeAsset.FindAction(mapData.MapName + "/" + actionData.ActionName, false) == null)
                            throw new InvalidOperationException($"生成AssetにAction '{mapData.MapName}/{actionData.ActionName}' がありません。Configを再Generateしてください。");
                }
            }
            catch
            {
                if (Application.isPlaying) Destroy(newRuntimeAsset); else DestroyImmediate(newRuntimeAsset);
                throw;
            }
            runtimeAsset = newRuntimeAsset;
            foreach (var mapData in inputConfig.Maps)
                foreach (var actionData in mapData.Actions)
                    if (actionData != null) actionDefinitions[Key(mapData.MapName, actionData.ActionName)] = actionData;
            foreach (var map in runtimeAsset.actionMaps)
            foreach (var action in map.actions)
            {
                actions[Key(map.name, action.name)] = action;
                action.started += ctx => OnAction(ctx, InputEventPhase.Started);
                action.performed += ctx => OnAction(ctx, InputEventPhase.Performed);
                action.canceled += ctx => OnAction(ctx, InputEventPhase.Canceled);
            }
            if (enableAllMapsInitially)
            {
                foreach (var map in runtimeAsset.actionMaps) EnableMap(map.name);
            }
            else
            {
                foreach (var mapData in inputConfig.Maps)
                    if (mapData.EnabledByDefault) EnableMap(mapData.MapName);
            }
            foreach (var mapData in inputConfig.Maps)
                foreach (var actionData in mapData.Actions)
                    if (actionData != null && !actionData.Enabled && actions.TryGetValue(Key(mapData.MapName, actionData.ActionName), out var disabledAction))
                        disabledAction.Disable();
            if (string.IsNullOrEmpty(overrideJson) && loadOverridesOnInitialize)
            {
                string defaultPath = Path.Combine(Application.persistentDataPath, "uni7-input-overrides-" + activeConfigId + ".json");
                if (File.Exists(defaultPath))
                {
                    try { overrideJson = File.ReadAllText(defaultPath); }
                    catch (Exception exception) { Debug.LogWarning($"[Uni7 Input] Binding Overrideを読み込めませんでした: {exception.Message}", this); }
                }
            }
            if (!string.IsNullOrEmpty(overrideJson))
            {
                try { ApplyBindingOverrides(overrideJson); }
                catch (Exception exception)
                {
                    runtimeAsset.RemoveAllBindingOverrides();
                    overrideJson = string.Empty;
                    Debug.LogWarning($"[Uni7 Input] Binding Overrideが不正なため初期設定で起動します: {exception.Message}", this);
                }
            }
        }

        public void SetConfig(InputConfig inputConfig) => Initialize(inputConfig);
        public bool SetMap(string mapName)
        {
            if (runtimeAsset == null || runtimeAsset.FindActionMap(mapName, false) == null) return false;
            runtimeAsset.Disable();
            enabledMaps.Clear();
            return EnableMap(mapName);
        }
        public void Enable()
        {
            if (runtimeAsset == null) return;
            foreach (var map in runtimeAsset.actionMaps) EnableMap(map.name);
        }
        public void Disable()
        {
            if (runtimeAsset == null) return;
            runtimeAsset.Disable(); enabledMaps.Clear();
        }
        public bool EnableMap(string mapName)
        {
            var map = runtimeAsset?.FindActionMap(mapName, false);
            if (map == null) { Debug.LogWarning($"[Uni7 Input] Map '{mapName}' が見つかりません。", this); return false; }
            map.Enable();
            if (config != null)
                foreach (var mapData in config.Maps)
                {
                    if (mapData.MapName != mapName) continue;
                    foreach (var actionData in mapData.Actions)
                        if (actionData != null && !actionData.Enabled)
                            map.FindAction(actionData.ActionName, false)?.Disable();
                    break;
                }
            enabledMaps.Add(mapName);
            return true;
        }
        public bool DisableMap(string mapName)
        {
            var map = runtimeAsset?.FindActionMap(mapName, false);
            if (map == null) return false;
            map.Disable(); enabledMaps.Remove(mapName); return true;
        }
        public bool EnableAction(string mapName, string actionName) => SetActionEnabled(mapName, actionName, true);
        public bool DisableAction(string mapName, string actionName) => SetActionEnabled(mapName, actionName, false);
        private bool SetActionEnabled(string map, string action, bool value)
        {
            if (!actions.TryGetValue(Key(map, action), out var target)) return false;
            if (value) target.Enable(); else target.Disable(); return true;
        }
        public T Read<T>(string mapName, string actionName) where T : struct
        {
            if (!actions.TryGetValue(Key(mapName, actionName), out var action))
                throw new KeyNotFoundException($"Input Action '{mapName}/{actionName}' が見つかりません。");
            var definition = FindData(mapName, actionName);
            if (typeof(T) == typeof(bool) && definition != null && definition.ValueKind == InputValueKind.Button)
                return (T)(object)action.IsPressed();
            if (typeof(T) == typeof(float) && definition != null && definition.ValueKind == InputValueKind.Axis)
                return (T)(object)action.ReadValue<float>();
            if (typeof(T) == typeof(Vector2) && definition != null && definition.ValueKind == InputValueKind.Vector2)
                return (T)(object)action.ReadValue<Vector2>();
            if (typeof(T) == typeof(bool) || typeof(T) == typeof(float) || typeof(T) == typeof(Vector2))
                throw new InvalidOperationException($"Input Action '{mapName}/{actionName}' のValueKindとRead<{typeof(T).Name}>が一致しません。");
            throw new NotSupportedException($"{typeof(T).Name}は未対応です。bool / float / Vector2を指定してください。");
        }
        public bool TryRead<T>(string mapName, string actionName, out T value) where T : struct
        {
            try { value = Read<T>(mapName, actionName); return true; }
            catch { value = default; return false; }
        }
        public bool Rebind(string mapName, string actionName, int bindingIndex, Action<InputActionRebindingExtensions.RebindingOperation> completed = null)
        {
            if (!actions.TryGetValue(Key(mapName, actionName), out var action)) return false;
            if (bindingIndex < 0 || bindingIndex >= action.bindings.Count) return false;
            if (action.bindings[bindingIndex].isComposite) return false;
            action.PerformInteractiveRebinding(bindingIndex)
                .WithMatchingEventsBeingSuppressed()
                .OnComplete(op =>
                {
                    try { completed?.Invoke(op); }
                    catch (Exception exception) { Debug.LogException(exception, this); }
                    if (autoSaveOverridesAfterRebind)
                    {
                        try { SaveBindingOverridesToFile(); }
                        catch (Exception exception) { Debug.LogException(exception, this); }
                    }
                    op.Dispose();
                })
                .OnCancel(op => op.Dispose())
                .Start();
            return true;
        }
        public string SaveBindingOverrides() => runtimeAsset == null ? string.Empty : runtimeAsset.SaveBindingOverridesAsJson();
        public void ApplyBindingOverrides(string json)
        {
            if (string.IsNullOrWhiteSpace(json))
            {
                runtimeAsset?.RemoveAllBindingOverrides();
                overrideJson = string.Empty;
                return;
            }
            if (runtimeAsset != null) runtimeAsset.LoadBindingOverridesFromJson(json);
            overrideJson = json;
        }
        public void ResetBindingOverrides(bool deleteSavedFile = true)
        {
            runtimeAsset?.RemoveAllBindingOverrides(); overrideJson = string.Empty;
            if (deleteSavedFile && !string.IsNullOrEmpty(activeConfigId))
            {
                string path = Path.Combine(Application.persistentDataPath, "uni7-input-overrides-" + activeConfigId + ".json");
                if (File.Exists(path)) File.Delete(path);
            }
        }
        public string SaveBindingOverridesToFile(string fileName = null)
        {
            if (runtimeAsset == null) throw new InvalidOperationException("Inputが初期化されていません。");
            fileName = string.IsNullOrWhiteSpace(fileName) ? "uni7-input-overrides-" + activeConfigId + ".json" : fileName;
            if (fileName.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0)
                throw new ArgumentException("ファイル名が不正です。", nameof(fileName));
            string path = Path.Combine(Application.persistentDataPath, fileName);
            string json = SaveBindingOverrides();
            File.WriteAllText(path, json);
            return path;
        }
        public bool LoadBindingOverridesFromFile(string fileName = null)
        {
            if (string.IsNullOrEmpty(activeConfigId)) throw new InvalidOperationException("Inputを初期化してからBinding Overrideを読み込んでください。");
            fileName = string.IsNullOrWhiteSpace(fileName) ? "uni7-input-overrides-" + activeConfigId + ".json" : fileName;
            if (fileName.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0)
                throw new ArgumentException("ファイル名が不正です。", nameof(fileName));
            string path = Path.Combine(Application.persistentDataPath, fileName);
            if (!File.Exists(path)) return false;
            ApplyBindingOverrides(File.ReadAllText(path));
            return true;
        }
        private void OnAction(InputAction.CallbackContext context)
        {
            if (autoDetectDevice) SetActiveDevice(InputDeviceManager.GetDeviceName(context));
            string mapName = context.action.actionMap.name;
            var data = FindData(mapName, context.action.name);
            if (data == null) return;
            InputEventPhase phase = context.phase == InputActionPhase.Started ? InputEventPhase.Started :
                context.phase == InputActionPhase.Canceled ? InputEventPhase.Canceled : InputEventPhase.Performed;
            if (phase == InputEventPhase.Performed && data.NotificationMode == InputNotificationMode.EveryFrame) return;
            Publish(mapName, context.action, phase, data.ValueKind);
        }
        private void Publish(string mapName, InputAction action, InputEventPhase phase, InputValueKind kind)
        {
            bool button = kind == InputValueKind.Button && action.IsPressed();
            float axis = kind == InputValueKind.Axis ? action.ReadValue<float>() : 0f;
            Vector2 vector = kind == InputValueKind.Vector2 ? action.ReadValue<Vector2>() : Vector2.zero;
            var data = new InputEventData(mapName, action.name, phase, button, axis, vector, Time.unscaledTimeAsDouble, kind);
            Uni7InputEvents.Publish(data);
            if (bridgeToEventManager) EmitToEventManager(data);
        }
        private void EmitToEventManager(InputEventData data)
        {
            if (!InputEventDispatcher.Dispatch(config, data, this))
                Debug.LogWarning($"[Uni7 Input] EventManagerへの通知に失敗しました: {data.MapName}/{data.ActionName}/{data.Phase}", this);
        }
        private InputActionData FindData(string map, string action)
        {
            actionDefinitions.TryGetValue(Key(map, action), out var definition);
            return definition;
        }
        private void OnDeviceChange(InputDevice device, InputDeviceChange change)
        {
            if ((change == InputDeviceChange.Disconnected || change == InputDeviceChange.Removed) && activeDevice == device.displayName)
                SetActiveDevice("Unknown");
        }
        private void SetActiveDevice(string next)
        {
            if (string.IsNullOrEmpty(next) || next == activeDevice) return;
            activeDevice = next;
            try { DeviceChanged?.Invoke(activeDevice); }
            catch (Exception exception) { Debug.LogException(exception, this); }
        }
        private static string Key(string map, string action) => map + "/" + action;
    }
}
