using UnityEngine;

namespace RealityStrike.Presentation
{
    [RequireComponent(typeof(RectTransform))]
    public sealed class SafeArea : MonoBehaviour
    {
        Rect last;
        Vector2 size;

        void OnEnable() => Refresh();
        void Update()
        {
            if (last != Screen.safeArea || size.x != Screen.width || size.y != Screen.height)
                Refresh();
        }

        void Refresh()
        {
            size = new Vector2(Screen.width, Screen.height);
            if (size.x <= 0 || size.y <= 0) return;
            last = Screen.safeArea;
            var rect = (RectTransform)transform;
            rect.anchorMin = last.min / size;
            rect.anchorMax = last.max / size;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
        }
    }
}
