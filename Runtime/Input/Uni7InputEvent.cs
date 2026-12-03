using System;
using UnityEngine;

namespace Uni7.Input
{
    public readonly struct InputEventData
    {
        public readonly string MapName;
        public readonly string ActionName;
        public readonly InputEventPhase Phase;
        public readonly InputValueKind ValueKind;
        public readonly bool ButtonValue;
        public readonly float AxisValue;
        public readonly Vector2 Vector2Value;
        public readonly double Time;
        public InputEventData(string map, string action, InputEventPhase phase, bool button, float axis, Vector2 vector, double time, InputValueKind kind)
        { MapName = map; ActionName = action; Phase = phase; ButtonValue = button; AxisValue = axis; Vector2Value = vector; Time = time; ValueKind = kind; }
    }

    /// <summary>Typed Uni7 input notifications. EventManager bridging is configured per action in InputConfig.</summary>
    public static class Uni7InputEvents
    {
        public static event Action<InputEventData> Raised;
        internal static void Publish(InputEventData data)
        {
            try { Raised?.Invoke(data); }
            catch (Exception exception) { Debug.LogException(exception); }
        }
    }
}
