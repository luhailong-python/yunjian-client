using UnityEngine;

namespace Yunjian.Platform
{
    /// <summary>
    /// 平台适配层单一装配入口：按当前编译目标自动挂载桌面端、原生移动端、WebGL/小游戏或主机预留底座。
    /// </summary>
    public static class PlatformServiceLocator
    {
        private static IPlatformService _current;

        public static IPlatformService Current
        {
            get
            {
                if (_current == null) Initialize();
                return _current;
            }
        }

        public static void Initialize()
        {
            if (_current != null) return;
#if UNITY_WEBGL && !UNITY_EDITOR
            _current = new WebMiniGamePlatformService();
#elif UNITY_SWITCH || UNITY_PS5 || UNITY_GAMECORE
            _current = new ConsolePlatformService();
#elif (UNITY_ANDROID || UNITY_IOS || UNITY_OPENHARMONY) && !UNITY_EDITOR
            _current = new MobilePlatformService();
#else
            _current = new DesktopPlatformService();
#endif
            _current.Initialize();
            Debug.Log($"[PlatformServiceLocator] Active base={_current.Family} channel={_current.Channel} tag={_current.PlatformTag} tier={_current.AssetConfig?.preferredArtTier}");
        }
    }
}
