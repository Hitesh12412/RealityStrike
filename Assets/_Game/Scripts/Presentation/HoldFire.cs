using UnityEngine;
using UnityEngine.EventSystems;

namespace RealityStrike.Presentation
{
    // Button.onClick handles short taps. Sustained input goes through the same round cooldown.
    public sealed class HoldFire : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerExitHandler
    {
        public TrainingController Controller { private get; set; }
        int? held;
        float since;

        public void OnPointerDown(PointerEventData e)
        {
            if (held.HasValue || e.button != PointerEventData.InputButton.Left) return;
            held=e.pointerId;
            since=Time.unscaledTime;
        }

        public void OnPointerUp(PointerEventData e) { if (held == e.pointerId) held=null; }
        public void OnPointerExit(PointerEventData e) => OnPointerUp(e);
        void OnDisable() => held=null;

        void Update()
        {
            if (held.HasValue && Time.unscaledTime - since >= .16f) Controller.FireCenter();
        }
    }
}
