using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Globalization;
using UnityEngine;

namespace Uni7.Events
{
    /// <summary>Bridges serialized event definitions to the generated global EventManager.</summary>
    public static class EventEmitter
    {
        private static Type cachedManagerType;
        private static bool managerTypeResolved;
        private static readonly Dictionary<string, PropertyInfo> CategoryCache = new Dictionary<string, PropertyInfo>();
        private static readonly Dictionary<string, MethodInfo> EmitCache = new Dictionary<string, MethodInfo>();

        /// <summary>Emits an event by category/name using the generated EventManager.</summary>
        public static bool Emit(string categoryName, string eventName, IList<EventParameterValue> parameters, UnityEngine.Object context = null)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(categoryName) || string.IsNullOrWhiteSpace(eventName))
                    throw new InvalidOperationException("EventカテゴリまたはEvent名が設定されていません。");

                Type managerType = ResolveManagerType();
                string categoryKey = managerType.AssemblyQualifiedName + "|" + categoryName;
                if (!CategoryCache.TryGetValue(categoryKey, out PropertyInfo categoryProperty))
                {
                    categoryProperty = managerType.GetProperty(categoryName, BindingFlags.Public | BindingFlags.Static);
                    if (categoryProperty == null)
                        throw new InvalidOperationException($"Eventカテゴリ '{categoryName}' がEventManagerに見つかりません。");
                    CategoryCache[categoryKey] = categoryProperty;
                }

                object category = categoryProperty.GetValue(null);
                if (category == null)
                    throw new InvalidOperationException($"Eventカテゴリ '{categoryName}' を取得できません。");

                IList<EventParameterValue> configured = parameters ?? Array.Empty<EventParameterValue>();
                if (configured.Any(value => value == null))
                    throw new InvalidOperationException($"Event '{categoryName}.{eventName}' の引数設定に空の要素があります。");

                Type[] argumentTypes = configured.Select(value => GetParameterType(value.parameterType)).ToArray();
                string methodKey = category.GetType().AssemblyQualifiedName + "|Emit" + eventName + "|" + string.Join(";", argumentTypes.Select(type => type?.AssemblyQualifiedName ?? "<null>"));
                if (!EmitCache.TryGetValue(methodKey, out MethodInfo emitMethod))
                {
                    emitMethod = category.GetType().GetMethods(BindingFlags.Public | BindingFlags.Instance)
                        .Where(method => method.Name == "Emit" + eventName)
                        .FirstOrDefault(method => method.GetParameters().Select(parameter => parameter.ParameterType).SequenceEqual(argumentTypes));
                    if (emitMethod == null)
                        throw new InvalidOperationException($"Event '{categoryName}.{eventName}' が見つからないか、引数定義が一致しません。Event Generatorで再生成してください。");
                    EmitCache[methodKey] = emitMethod;
                }

                object[] args = configured.Select(ParseParameter).ToArray();
                emitMethod.Invoke(category, args);
                return true;
            }
            catch (TargetInvocationException exception)
            {
                Debug.LogException(exception.InnerException ?? exception, context);
                return false;
            }
            catch (Exception exception)
            {
                Debug.LogError($"[Uni7 Events] Emitに失敗しました: {exception.Message}", context);
                return false;
            }
        }

        private static Type ResolveManagerType()
        {
            if (managerTypeResolved)
            {
                if (cachedManagerType == null)
                    throw new InvalidOperationException("EventManagerが見つかりません。Event Generatorでコードを生成してください。");
                return cachedManagerType;
            }

            Type[] matches = AppDomain.CurrentDomain.GetAssemblies()
                .Select(assembly => assembly.GetType("EventManager", false))
                .Where(type => type != null)
                .ToArray();
            if (matches.Length == 0)
                throw new InvalidOperationException("EventManagerが見つかりません。Event Generatorでコードを生成してください。");
            if (matches.Length > 1)
                throw new InvalidOperationException("EventManagerが複数見つかりました。同名型の重複を解消してください。");
            cachedManagerType = matches[0];
            managerTypeResolved = true;
            return cachedManagerType;
        }

        private static Type GetParameterType(EventParameterType type)
        {
            switch (type)
            {
                case EventParameterType.Int: return typeof(int);
                case EventParameterType.Float: return typeof(float);
                case EventParameterType.String: return typeof(string);
                case EventParameterType.Bool: return typeof(bool);
                case EventParameterType.Vector2: return typeof(Vector2);
                case EventParameterType.Vector3: return typeof(Vector3);
                case EventParameterType.GameObject: return typeof(GameObject);
                default: throw new ArgumentOutOfRangeException(nameof(type), type, "None以外の対応する引数型を指定してください。");
            }
        }

        private static object ParseParameter(EventParameterValue parameter)
        {
            string value = parameter.value;
            switch (parameter.parameterType)
            {
                case EventParameterType.Int: return int.Parse(string.IsNullOrWhiteSpace(value) ? "0" : value, CultureInfo.InvariantCulture);
                case EventParameterType.Float: return float.Parse(string.IsNullOrWhiteSpace(value) ? "0" : value, CultureInfo.InvariantCulture);
                case EventParameterType.String: return value ?? string.Empty;
                case EventParameterType.Bool: return bool.Parse(string.IsNullOrWhiteSpace(value) ? "false" : value);
                case EventParameterType.Vector2:
                    {
                        string[] parts = (value ?? string.Empty).Split(',');
                        if (parts.Length != 2) throw new FormatException("Vector2は 'x,y' 形式で入力してください。");
                        return new Vector2(float.Parse(parts[0], CultureInfo.InvariantCulture), float.Parse(parts[1], CultureInfo.InvariantCulture));
                    }
                case EventParameterType.Vector3:
                    {
                        string[] parts = (value ?? string.Empty).Split(',');
                        if (parts.Length != 3) throw new FormatException("Vector3は 'x,y,z' 形式で入力してください。");
                        return new Vector3(float.Parse(parts[0], CultureInfo.InvariantCulture), float.Parse(parts[1], CultureInfo.InvariantCulture), float.Parse(parts[2], CultureInfo.InvariantCulture));
                    }
                case EventParameterType.GameObject: return parameter.objectValue;
                default: throw new ArgumentOutOfRangeException(nameof(parameter.parameterType), parameter.parameterType, "未対応のEvent引数型です。");
            }
        }

        /// <summary>Clears reflection caches after assemblies are reloaded.</summary>
        public static void ClearCache()
        {
            cachedManagerType = null;
            managerTypeResolved = false;
            CategoryCache.Clear();
            EmitCache.Clear();
        }
    }
}
