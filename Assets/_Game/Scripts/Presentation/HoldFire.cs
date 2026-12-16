using UnityEngine;
using UnityEngine.EventSystems;

namespace RealityStrike.Presentation
{
    // Fires immediately on pointer-down for instant touch responsiveness and repeats while held.
    public sealed class HoldFire : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerExitHandler
    {
        public TrainingController Controller { private get; set; }
        int? held;
        float since;
        float firedOnDownAt = -10f;

        public bool ConsumedDownRecently => Time.unscaledTime - firedOnDownAt < .35f;

        public void OnPointerDown(PointerEventData e)
        {
            if (held.HasValue || e.button != PointerEventData.InputButton.Left) return;
            held = e.pointerId;
            since = Time.unscaledTime;
            firedOnDownAt = since;
            Controller?.FireCenter();
        }

        public void OnPointerUp(PointerEventData e) { if (held == e.pointerId) held = null; }
        public void OnPointerExit(PointerEventData e) => OnPointerUp(e);
        void OnDisable() => held = null;

        void Update()
        {
            if (held.HasValue && Time.unscaledTime - since >= .09f) Controller?.FireCenter();
        }
    }
}
