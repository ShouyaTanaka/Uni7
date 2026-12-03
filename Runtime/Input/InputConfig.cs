using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Uni7.Input
{
    public enum InputValueKind { Button, Axis, Vector2 }
    public enum InputBindingKind { Direct, OneDAxis, TwoDVector, OneModifier, TwoModifiers }
    public enum InputDeviceKind { Any, Keyboard, Mouse, Gamepad, Touch }
    public enum InputNotificationMode { OnChange, EveryFrame }
    public enum InputEventPhase { Started, Performed, Canceled }

    [CreateAssetMenu(fileName = "Uni7InputConfig", menuName = "Uni7/Input/Input Config")]
    public sealed class InputConfig : ScriptableObject
    {
        [SerializeField] private string configId;
        [SerializeField] private string configName = "Default";
        [SerializeField] private List<InputMapData> maps = new List<InputMapData>();
        [SerializeField] private InputActionAsset generatedAsset;
        [SerializeField] private string generatedAssetGuid;
        [SerializeField] private string generatedOwnerConfigGuid;

        public string ConfigId => configId;
        public string ConfigName => configName;
        public IReadOnlyList<InputMapData> Maps => maps;
        public InputActionAsset GeneratedAsset => generatedAsset;
        public string GeneratedAssetGuid => generatedAssetGuid;
        public string GeneratedOwnerConfigGuid => generatedOwnerConfigGuid;

#if UNITY_EDITOR
        public void EditorEnsureIds()
        {
            if (string.IsNullOrEmpty(configId)) configId = Guid.NewGuid().ToString("N");
            if (maps == null) maps = new List<InputMapData>();
            foreach (var map in maps)
            {
                if (map == null) continue;
                if (string.IsNullOrEmpty(map.Id)) map.SetId(Guid.NewGuid().ToString("N"));
                if (map.Actions == null) map.EnsureActions();
                foreach (var action in map.Actions)
                {
                    if (action == null) continue;
                    if (string.IsNullOrEmpty(action.Id)) action.SetId(Guid.NewGuid().ToString("N"));
                    if (action.Bindings == null) action.EnsureBindings();
                    foreach (var binding in action.Bindings)
                        if (binding != null && string.IsNullOrEmpty(binding.Id)) binding.SetId(Guid.NewGuid().ToString("N"));
                }
            }
        }
        public List<InputMapData> EditorMaps => maps;
        public void EditorAddMap() { var map = new InputMapData(); map.SetId(Guid.NewGuid().ToString("N")); maps.Add(map); }
        public string EditorConfigName { get => configName; set => configName = value; }
        public void EditorSetGeneratedAsset(InputActionAsset asset, string guid, string ownerGuid)
        { generatedAsset = asset; generatedAssetGuid = guid; generatedOwnerConfigGuid = ownerGuid; }
#endif
    }

    [Serializable]
    public sealed class InputMapData
    {
        [SerializeField] private string id;
        [SerializeField] private string mapName = "Player";
        [SerializeField] private bool enabledByDefault = true;
        [SerializeField] private List<InputActionData> actions = new List<InputActionData>();
        public string Id => id;
        public string MapName => mapName;
        public bool EnabledByDefault => enabledByDefault;
        public IReadOnlyList<InputActionData> Actions => actions;
#if UNITY_EDITOR
        public void SetId(string value) => id = value;
        public string EditorName { get => mapName; set => mapName = value; }
        public bool EditorEnabled { get => enabledByDefault; set => enabledByDefault = value; }
        public List<InputActionData> EditorActions => actions;
        public void EditorAddAction() { var action = new InputActionData(); action.SetId(Guid.NewGuid().ToString("N")); actions.Add(action); }
        public void EnsureActions() { if (actions == null) actions = new List<InputActionData>(); }
#endif
    }

    [Serializable]
    public sealed class InputActionData
    {
        [SerializeField] private string id;
        [SerializeField] private string actionName = "NewAction";
        [SerializeField] private InputValueKind valueKind = InputValueKind.Button;
        [SerializeField] private bool enabled = true;
        [SerializeField] private InputNotificationMode notificationMode = InputNotificationMode.OnChange;
        [SerializeField] private string eventCategory = "Input";
        [SerializeField] private string eventName;
        [SerializeField] private List<InputBindingData> bindings = new List<InputBindingData>();
        public string Id => id;
        public string ActionName => actionName;
        public InputValueKind ValueKind => valueKind;
        public bool Enabled => enabled;
        public InputNotificationMode NotificationMode => notificationMode;
        public string EventCategory => eventCategory;
        public string EventName => string.IsNullOrWhiteSpace(eventName) ? actionName : eventName;
        public IReadOnlyList<InputBindingData> Bindings => bindings;
#if UNITY_EDITOR
        public void SetId(string value) => id = value;
        public string EditorName { get => actionName; set => actionName = value; }
        public InputValueKind EditorKind { get => valueKind; set => valueKind = value; }
        public bool EditorEnabled { get => enabled; set => enabled = value; }
        public InputNotificationMode EditorNotification { get => notificationMode; set => notificationMode = value; }
        public string EditorCategory { get => eventCategory; set => eventCategory = value; }
        public string EditorEventName { get => eventName; set => eventName = value; }
        public List<InputBindingData> EditorBindings => bindings;
        public void EditorAddBinding() { var binding = new InputBindingData(); binding.SetId(Guid.NewGuid().ToString("N")); bindings.Add(binding); }
        public void EnsureBindings() { if (bindings == null) bindings = new List<InputBindingData>(); }
#endif
    }

    [Serializable]
    public sealed class InputBindingData
    {
        [SerializeField] private string id;
        [SerializeField] private InputBindingKind kind = InputBindingKind.Direct;
        [SerializeField] private InputDeviceKind device = InputDeviceKind.Any;
        [SerializeField] private string path = "<Keyboard>/space";
        [SerializeField] private string positive = "<Keyboard>/d";
        [SerializeField] private string negative = "<Keyboard>/a";
        [SerializeField] private string up = "<Keyboard>/w";
        [SerializeField] private string down = "<Keyboard>/s";
        [SerializeField] private string left = "<Keyboard>/a";
        [SerializeField] private string right = "<Keyboard>/d";
        [SerializeField] private string modifier = "<Keyboard>/leftShift";
        [SerializeField] private bool enabled = true;
        public string Id => id;
        public InputBindingKind Kind => kind;
        public InputDeviceKind Device => device;
        public string Path => path;
        public string Positive => positive; public string Negative => negative;
        public string Up => up; public string Down => down; public string Left => left; public string Right => right;
        public string Modifier => modifier;
        public bool Enabled => enabled;
#if UNITY_EDITOR
        public void SetId(string value) => id = value;
        public InputBindingKind EditorKind { get => kind; set => kind = value; }
        public InputDeviceKind EditorDevice { get => device; set => device = value; }
        public string EditorPath { get => path; set => path = value; }
        public string EditorPositive { get => positive; set => positive = value; }
        public string EditorNegative { get => negative; set => negative = value; }
        public string EditorUp { get => up; set => up = value; }
        public string EditorDown { get => down; set => down = value; }
        public string EditorLeft { get => left; set => left = value; }
        public string EditorRight { get => right; set => right = value; }
        public string EditorModifier { get => modifier; set => modifier = value; }
        public bool EditorEnabled { get => enabled; set => enabled = value; }
#endif
    }
}
