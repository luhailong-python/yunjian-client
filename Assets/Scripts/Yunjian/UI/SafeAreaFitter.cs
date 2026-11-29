using UnityEngine;

namespace Yunjian.UI
{
    /// <summary>
    /// Adjusts RectTransform anchors to Screen.safeArea for iOS notches, Android cutouts,
    /// and WeChat MiniGame top capsule button compatibility.
    /// </summary>
    [RequireComponent(typeof(RectTransform))]
    public class SafeAreaFitter : MonoBehaviour
    {
        private RectTransform _rect;
        private Rect _lastSafeArea;

        private void Awake()
        {
            _rect = GetComponent<RectTransform>();
            Apply();
        }

        private void Update()
        {
            if (_lastSafeArea != Screen.safeArea)
                Apply();
        }

        private void Apply()
        {
            Rect sa = Screen.safeArea;
            _lastSafeArea = sa;
            if (Screen.width <= 0 || Screen.height <= 0) return;

            Vector2 min = sa.position;
            Vector2 max = sa.position + sa.size;
            min.x /= Screen.width;
            min.y /= Screen.height;
            max.x /= Screen.width;
            max.y /= Screen.height;

            _rect.anchorMin = min;
            _rect.anchorMax = max;
            _rect.offsetMin = Vector2.zero;
            _rect.offsetMax = Vector2.zero;
        }
    }
}
