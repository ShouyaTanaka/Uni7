using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Uni7.Events
{
    /// <summary>Emits a generated Uni7 EventManager event when a Unity UI Button is clicked.</summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(Button))]
    [AddComponentMenu("Uni7/Events/Event Button")]
    public sealed class Uni7EventButton : MonoBehaviour
    {
        [SerializeField] private bool emitOnClick = true;
        [SerializeField] private string eventCategory;
        [SerializeField] private string eventName;
        [SerializeField] private List<EventParameterValue> parameters = new List<EventParameterValue>();

        private Button button;

        public string EventCategory => eventCategory;
        public string EventName => eventName;
        public bool EmitOnClick { get => emitOnClick; set => emitOnClick = value; }

        private void OnEnable()
        {
            button = GetComponent<Button>();
            if (button == null)
            {
                Debug.LogError("[Uni7 Events] Uni7EventButtonにはUnity UI Buttonが必要です。", this);
                return;
            }
            button.onClick.AddListener(HandleClick);
        }

        private void OnDisable()
        {
            if (button != null)
                button.onClick.RemoveListener(HandleClick);
        }

        private void HandleClick()
        {
            if (!emitOnClick) return;
            EventEmitter.Emit(eventCategory, eventName, parameters, this);
        }
    }
}
