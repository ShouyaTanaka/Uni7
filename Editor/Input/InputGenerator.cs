#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Uni7.Input.Editor
{
    public static class InputGenerator
    {
        public static bool Validate(InputConfig config, out List<string> errors)
        {
            errors = new List<string>();
            if (config == null) { errors.Add("InputConfigが指定されていません。"); return false; }
            var mapNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var stableIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var generatedEventKeys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var map in config.Maps)
            {
                if (map == null) { errors.Add("空のMapがあります。"); continue; }
                if (string.IsNullOrWhiteSpace(map.MapName)) errors.Add("Map名が空です。");
                else
                {
                    if (map.MapName.Contains("/")) errors.Add($"Map名 '{map.MapName}' に '/' は使用できません。");
                    if (!mapNames.Add(map.MapName)) errors.Add($"Map名 '{map.MapName}' が重複しています。");
                }
                if (!Guid.TryParse(map.Id, out _) || !stableIds.Add(map.Id)) errors.Add($"Map '{map.MapName}' のIDが不正または重複しています。");
                var actionNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                foreach (var action in map.Actions)
                {
                    if (action == null) { errors.Add($"Map '{map.MapName}' に空のActionがあります。"); continue; }
                    if (string.IsNullOrWhiteSpace(action.ActionName)) errors.Add($"Map '{map.MapName}' に名前のないActionがあります。");
                    else
                    {
                        if (action.ActionName.Contains("/")) errors.Add($"Action名 '{action.ActionName}' に '/' は使用できません。");
                        if (!actionNames.Add(action.ActionName)) errors.Add($"Action '{map.MapName}/{action.ActionName}' が重複しています。");
                    }
                    if (!Guid.TryParse(action.Id, out _) || !stableIds.Add(action.Id)) errors.Add($"Action '{map.MapName}/{action.ActionName}' のIDが不正または重複しています。");
                    if (!IsIdentifier(action.EventCategory)) errors.Add($"'{action.ActionName}' のEvent CategoryがC#識別子として不正です。");
                    if (!IsIdentifier(action.EventName)) errors.Add($"'{action.ActionName}' のEvent NameがC#識別子として不正です。");
                    foreach (string phase in new[] { "Started", "Performed", "Canceled" })
                        if (!generatedEventKeys.Add(action.EventCategory + "." + action.EventName + phase))
                            errors.Add($"生成Event名 '{action.EventCategory}.{action.EventName}{phase}' が重複しています。");
                    if (action.Bindings == null || action.Bindings.Count == 0 || !action.Bindings.Any(item => item != null && item.Enabled))
                        errors.Add($"Action '{map.MapName}/{action.ActionName}' に有効なBindingがありません。");
                    foreach (var binding in action.Bindings ?? Array.Empty<InputBindingData>())
                    {
                        if (binding == null) continue;
                        if (!Guid.TryParse(binding.Id, out _) || !stableIds.Add(binding.Id)) errors.Add($"'{action.ActionName}' のBinding IDが不正または重複しています。");
                        if (!binding.Enabled) continue;
                        if (binding.Kind == InputBindingKind.Direct && string.IsNullOrWhiteSpace(binding.Path)) errors.Add($"'{action.ActionName}' のBinding Pathが空です。");
                        if (binding.Kind == InputBindingKind.Direct && !string.IsNullOrWhiteSpace(binding.Path) && !MatchesDevice(binding.Device, binding.Path))
                            errors.Add($"'{action.ActionName}' のBinding PathとDevice設定が一致しません: {binding.Path}");
                        if (binding.Kind == InputBindingKind.OneDAxis)
                        {
                            if (action.ValueKind != InputValueKind.Axis) errors.Add($"'{action.ActionName}' の1D Axis CompositeにはAxis Actionを指定してください。");
                            if (string.IsNullOrWhiteSpace(binding.Positive) || string.IsNullOrWhiteSpace(binding.Negative)) errors.Add($"'{action.ActionName}' の1D Axis Compositeに空の方向があります。");
                            else if (!MatchesDevice(binding.Device, binding.Positive) || !MatchesDevice(binding.Device, binding.Negative)) errors.Add($"'{action.ActionName}' の1D Axis Composite PathとDevice設定が一致しません。");
                        }
                        if (binding.Kind == InputBindingKind.TwoDVector)
                        {
                            if (action.ValueKind != InputValueKind.Vector2) errors.Add($"'{action.ActionName}' の2D Vector CompositeにはVector2 Actionを指定してください。");
                            var paths = new[] { binding.Up, binding.Down, binding.Left, binding.Right };
                            if (paths.Any(string.IsNullOrWhiteSpace)) errors.Add($"'{action.ActionName}' の2D Vector Compositeに空の方向があります。");
                            else if (paths.Any(path => !MatchesDevice(binding.Device, path))) errors.Add($"'{action.ActionName}' のComposite PathとDevice設定が一致しません。");
                        }
                        if ((binding.Kind == InputBindingKind.OneModifier || binding.Kind == InputBindingKind.TwoModifiers) &&
                            (!MatchesDevice(binding.Device, binding.Path) || !MatchesDevice(binding.Device, binding.Modifier) ||
                             (binding.Kind == InputBindingKind.TwoModifiers && !MatchesDevice(binding.Device, binding.Down))))
                            errors.Add($"'{action.ActionName}' のModifier BindingとDevice設定が一致しません。");
                    }
                }
            }
            if (config.Maps.Count == 0) errors.Add("Mapが1つもありません。");
            return errors.Count == 0;
        }

        private static bool IsIdentifier(string value)
        {
            string[] keywords = { "abstract", "as", "base", "bool", "break", "byte", "case", "catch", "char", "checked", "class", "const", "continue", "decimal", "default", "delegate", "do", "double", "else", "enum", "event", "explicit", "extern", "false", "finally", "fixed", "float", "for", "foreach", "goto", "if", "implicit", "in", "int", "interface", "internal", "is", "lock", "long", "namespace", "new", "null", "object", "operator", "out", "override", "params", "private", "protected", "public", "readonly", "ref", "return", "sbyte", "sealed", "short", "sizeof", "stackalloc", "static", "string", "struct", "switch", "this", "throw", "true", "try", "typeof", "uint", "ulong", "unchecked", "unsafe", "ushort", "using", "virtual", "void", "volatile", "while" };
            if (string.IsNullOrWhiteSpace(value) || keywords.Contains(value) || !(char.IsLetter(value[0]) || value[0] == '_')) return false;
            for (int i = 1; i < value.Length; i++)
                if (!(char.IsLetterOrDigit(value[i]) || value[i] == '_')) return false;
            return true;
        }
        private static bool MatchesDevice(InputDeviceKind device, string path)
        {
            string prefix = device == InputDeviceKind.Keyboard ? "<Keyboard>/" :
                device == InputDeviceKind.Mouse ? "<Mouse>/" :
                device == InputDeviceKind.Gamepad ? "<Gamepad>/" :
                device == InputDeviceKind.Touch ? "<Touchscreen>/" : string.Empty;
            return string.IsNullOrEmpty(prefix) || path.StartsWith(prefix, StringComparison.OrdinalIgnoreCase);
        }

        [Serializable]
        private sealed class AssetJson
        {
            public string name;
            public List<MapJson> maps = new List<MapJson>();
            public List<SchemeJson> controlSchemes = new List<SchemeJson>();
        }
        [Serializable]
        private sealed class MapJson
        {
            public string name;
            public string id;
            public List<ActionJson> actions = new List<ActionJson>();
            public List<BindingJson> bindings = new List<BindingJson>();
        }
        [Serializable]
        private sealed class ActionJson
        {
            public string name;
            public string type;
            public string id;
            public string expectedControlType;
            public string processors = "";
            public string interactions = "";
            public bool initialStateCheck;
        }
        [Serializable]
        private sealed class BindingJson
        {
            public string name = "";
            public string id;
            public string path;
            public string interactions = "";
            public string processors = "";
            public string groups = "";
            public string action;
            public bool isComposite;
            public bool isPartOfComposite;
        }
        [Serializable]
        private sealed class SchemeJson
        {
            public string name;
            public string bindingGroup;
            public List<DeviceJson> devices = new List<DeviceJson>();
        }
        [Serializable]
        private sealed class DeviceJson
        {
            public string devicePath;
            public bool isOptional;
            public bool isOR;
        }

        public static InputActionAsset Generate(InputConfig config, string assetPath)
        {
            if (!Validate(config, out var errors)) throw new InvalidOperationException(string.Join("\n", errors));
            var json = new AssetJson { name = Path.GetFileNameWithoutExtension(assetPath) };
            foreach (var mapData in config.Maps)
            {
                var map = new MapJson { name = mapData.MapName, id = NormalizeGuid(mapData.Id) };
                foreach (var actionData in mapData.Actions)
                {
                    map.actions.Add(new ActionJson
                    {
                        name = actionData.ActionName,
                        type = actionData.ValueKind == InputValueKind.Button ? "button" : "value",
                        id = NormalizeGuid(actionData.Id),
                        expectedControlType = actionData.ValueKind == InputValueKind.Button ? "Button" :
                            actionData.ValueKind == InputValueKind.Axis ? "Axis" : "Vector2",
                        initialStateCheck = actionData.ValueKind != InputValueKind.Button
                    });
                    foreach (var binding in actionData.Bindings)
                    {
                        if (binding == null || !binding.Enabled) continue;
                        switch (binding.Kind)
                        {
                            case InputBindingKind.Direct:
                                map.bindings.Add(CreateBinding(binding.Id, "", binding.Path, actionData.ActionName, false, false));
                                break;
                            case InputBindingKind.OneDAxis:
                                map.bindings.Add(CreateBinding(binding.Id, "", "1DAxis", actionData.ActionName, true, false));
                                map.bindings.Add(CreateBinding(ChildGuid(binding.Id, "Positive"), "Positive", binding.Positive, actionData.ActionName, false, true));
                                map.bindings.Add(CreateBinding(ChildGuid(binding.Id, "Negative"), "Negative", binding.Negative, actionData.ActionName, false, true));
                                break;
                            case InputBindingKind.TwoDVector:
                                map.bindings.Add(CreateBinding(binding.Id, "", "2DVector", actionData.ActionName, true, false));
                                map.bindings.Add(CreateBinding(ChildGuid(binding.Id, "Up"), "Up", binding.Up, actionData.ActionName, false, true));
                                map.bindings.Add(CreateBinding(ChildGuid(binding.Id, "Down"), "Down", binding.Down, actionData.ActionName, false, true));
                                map.bindings.Add(CreateBinding(ChildGuid(binding.Id, "Left"), "Left", binding.Left, actionData.ActionName, false, true));
                                map.bindings.Add(CreateBinding(ChildGuid(binding.Id, "Right"), "Right", binding.Right, actionData.ActionName, false, true));
                                break;
                            case InputBindingKind.OneModifier:
                                map.bindings.Add(CreateBinding(binding.Id, "", "OneModifier", actionData.ActionName, true, false));
                                map.bindings.Add(CreateBinding(ChildGuid(binding.Id, "Modifier"), "Modifier", binding.Modifier, actionData.ActionName, false, true));
                                map.bindings.Add(CreateBinding(ChildGuid(binding.Id, "Binding"), "Binding", binding.Path, actionData.ActionName, false, true));
                                break;
                            case InputBindingKind.TwoModifiers:
                                map.bindings.Add(CreateBinding(binding.Id, "", "TwoModifiers", actionData.ActionName, true, false));
                                map.bindings.Add(CreateBinding(ChildGuid(binding.Id, "Modifier1"), "Modifier1", binding.Modifier, actionData.ActionName, false, true));
                                map.bindings.Add(CreateBinding(ChildGuid(binding.Id, "Modifier2"), "Modifier2", binding.Down, actionData.ActionName, false, true));
                                map.bindings.Add(CreateBinding(ChildGuid(binding.Id, "Binding"), "Binding", binding.Path, actionData.ActionName, false, true));
                                break;
                        }
                    }
                }
                json.maps.Add(map);
            }
            string serialized = JsonUtility.ToJson(json, true);
            var asset = InputActionAsset.FromJson(serialized);
            asset.name = json.name;
            EditorUtility.SetDirty(asset);
            return asset;
        }

        private static BindingJson CreateBinding(string id, string name, string path, string action, bool composite, bool part)
        {
            return new BindingJson
            {
                id = NormalizeGuid(id), name = name, path = path, action = action,
                isComposite = composite, isPartOfComposite = part
            };
        }
        private static string NormalizeGuid(string value)
        {
            if (!Guid.TryParse(value, out var guid)) throw new InvalidOperationException($"GUIDが不正です: {value}");
            return guid.ToString();
        }
        private static string ChildGuid(string parent, string part)
        {
            using (var md5 = System.Security.Cryptography.MD5.Create())
            {
                byte[] bytes = md5.ComputeHash(System.Text.Encoding.UTF8.GetBytes(parent + ":" + part));
                return new Guid(bytes).ToString();
            }
        }

    }
}
#endif
