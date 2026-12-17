using UnityEngine;

namespace RealityStrike.Presentation
{
    [RequireComponent(typeof(RectTransform))]
    public sealed class SafeArea : MonoBehaviour
    {
        Rect last;
        Vector2 size, canvasSize;
        Canvas canvas;
        Vector2 CanvasSize => canvas && canvas.renderMode == RenderMode.ScreenSpaceOverlay
            ? canvas.pixelRect.size : new Vector2(Screen.width, Screen.height);

        void OnEnable()
        {
            canvas = GetComponentInParent<Canvas>();
            Refresh();
        }
        void Update()
        {
            if (last != Screen.safeArea || size.x != Screen.width || size.y != Screen.height || canvasSize != CanvasSize)
                Refresh();
        }

        void Refresh()
        {
            size = new Vector2(Screen.width, Screen.height);
            canvasSize = CanvasSize;
            if (canvasSize.x <= 0 || canvasSize.y <= 0) return;
            last = Screen.safeArea;
            var rect = (RectTransform)transform;
            // A resized Game view or camera target can temporarily report a safe
            // area larger than the visible viewport. Keep every control reachable.
            var min = Vector2.Max(Vector2.zero, last.min);
            var max = Vector2.Min(Vector2.Min(size, canvasSize), last.max);
            bool usable = max.x > min.x && max.y > min.y;
            rect.anchorMin = usable ? min / canvasSize : Vector2.zero;
            rect.anchorMax = usable ? max / canvasSize : Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
        }
    }
}
