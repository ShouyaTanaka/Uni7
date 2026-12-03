using System.Collections.Generic;
using System.Globalization;
using Uni7.Events;
using UnityEngine;

namespace Uni7.Input
{
    /// <summary>Optional bridge from Uni7 Input notifications to the existing generated EventManager.</summary>
    public static class InputEventDispatcher
    {
        public static bool Dispatch(InputConfig config, InputEventData data, UnityEngine.Object context = null)
        {
            if (config == null) return false;
            InputActionData definition = null;
            foreach (var map in config.Maps)
            {
                if (map.MapName != data.MapName) continue;
                foreach (var action in map.Actions)
                    if (action.ActionName == data.ActionName) { definition = action; break; }
            }
            if (definition == null || string.IsNullOrWhiteSpace(definition.EventCategory)) return false;
            var parameters = new List<EventParameterValue>();
            switch (data.ValueKind)
            {
                case InputValueKind.Button:
                    parameters.Add(new EventParameterValue { parameterType = EventParameterType.Bool, value = data.ButtonValue.ToString() });
                    break;
                case InputValueKind.Axis:
                    parameters.Add(new EventParameterValue { parameterType = EventParameterType.Float, value = data.AxisValue.ToString(CultureInfo.InvariantCulture) });
                    break;
                case InputValueKind.Vector2:
                    parameters.Add(new EventParameterValue { parameterType = EventParameterType.Vector2, value = data.Vector2Value.x.ToString(CultureInfo.InvariantCulture) + "," + data.Vector2Value.y.ToString(CultureInfo.InvariantCulture) });
                    break;
            }
            return EventEmitter.Emit(definition.EventCategory, definition.EventName + data.Phase, parameters, context);
        }
    }
}
