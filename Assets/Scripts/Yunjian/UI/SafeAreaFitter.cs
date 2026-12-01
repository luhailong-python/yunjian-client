using UnityEngine;
using Yunjian.Platform;

namespace Yunjian.UI
{
    /// <summary>
    /// 跨平台安全区适配器：统一融合 iOS 刘海屏、Android/鸿蒙折叠屏 Screen.safeArea、
    /// 微信/抖音小游戏右上角胶囊区、Steam Deck 16:10 宽屏及主机 TV Overscan 安全区。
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

            Rect platNorm = PlatformServiceLocator.Current.GetSafeAreaNormalized();
            min.x = Mathf.Max(min.x, platNorm.xMin);
            min.y = Mathf.Max(min.y, platNorm.yMin);
            max.x = Mathf.Min(max.x, platNorm.xMax);
            max.y = Mathf.Min(max.y, platNorm.yMax);

            _rect.anchorMin = min;
            _rect.anchorMax = max;
            _rect.offsetMin = Vector2.zero;
            _rect.offsetMax = Vector2.zero;
        }
    }
}
