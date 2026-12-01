using System;
using UnityEngine;

#if UNITY_WEBGL && !UNITY_EDITOR
using System.Runtime.InteropServices;
#endif

namespace Yunjian.Platform
{
    /// <summary>
    /// WebGL / WASM 小游戏与网页底座：
    /// 自动识别国内全主流小游戏（微信 wx / 抖音 tt / 快手 ks / QQ / B站 / 支付宝 / 厂商快游戏 qg）
    /// 与海外网页社交平台（Discord Activities / YouTube Playables / Poki / CrazyGames / Telegram Mini Apps）。
    /// 严禁文件 IO 与裸 TCP，全部走 HTTPS / WSS 及远端 CDN 分包。
    /// </summary>
    public sealed class WebMiniGamePlatformService : IPlatformService
    {
#if UNITY_WEBGL && !UNITY_EDITOR
        [DllImport("__Internal")] private static extern IntPtr YunjianPlatform_DetectChannel();
        [DllImport("__Internal")] private static extern void YunjianPlatform_SaveStorage(string key, string value);
        [DllImport("__Internal")] private static extern IntPtr YunjianPlatform_LoadStorage(string key, string fallback);
        [DllImport("__Internal")] private static extern int YunjianPlatform_ShareInvite(string title, string query);
        [DllImport("__Internal")] private static extern float YunjianPlatform_GetTopInsetRatio();
        [DllImport("__Internal")] private static extern int YunjianPlatform_HasVoluntaryRewardedAd();
#endif

        public PlatformFamily Family => PlatformFamily.WebMiniGame;
        public PlatformChannel Channel { get; private set; } = PlatformChannel.WebBrowser;
        public string PlatformTag { get; private set; } = "webgl_browser";
        public string DisplayNameZh { get; private set; } = "WebGL 网页端";
        public bool SupportsTouch => Input.touchSupported;
        public bool SupportsGamepad => true;
        public PlatformAssetDeliveryConfig AssetConfig { get; private set; }
        public PlatformMonetizationPolicy Monetization { get; private set; }

        private float _topInsetRatio = 0f;

        public void Initialize()
        {
            string detected = "webgl_browser";
#if UNITY_WEBGL && !UNITY_EDITOR
            try
            {
                IntPtr ptr = YunjianPlatform_DetectChannel();
                if (ptr != IntPtr.Zero) detected = Marshal.PtrToStringUTF8(ptr) ?? "webgl_browser";
                _topInsetRatio = Mathf.Clamp(YunjianPlatform_GetTopInsetRatio(), 0f, 0.12f);
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[WebMiniGamePlatform] JS detect fallback: {ex.Message}");
            }
#endif
            MapDetectedChannel(detected);
            bool isStrictMiniGame = Channel == PlatformChannel.WeChatMiniGame || Channel == PlatformChannel.DouyinMiniGame ||
                                    Channel == PlatformChannel.KuaishouMiniGame || Channel == PlatformChannel.QQMiniGame ||
                                    Channel == PlatformChannel.BiliMiniGame || Channel == PlatformChannel.AlipayMiniGame ||
                                    Channel == PlatformChannel.VendorQuickGame;

            AssetConfig = new PlatformAssetDeliveryConfig
            {
                bundleMode = "remote_cdn_subpackage",
                preferredArtTier = isStrictMiniGame ? "small" : "medium",
                maxInitialPackageMb = isStrictMiniGame ? 4 : 20,
                remoteCdnBaseUrl = ""
            };
            Monetization = new PlatformMonetizationPolicy
            {
                model = MonetizationModel.FreeWithVoluntaryAdAndCosmetics,
                allowsVoluntaryRewardedAd = true,
                allowsForcedInterstitialAd = false,
                supportsAdFreeForeverCard = true,
                supportsDlcExpansion = false,
                supportsCosmeticDirectPurchase = true,
                zeroPayToWin = true,
                summaryZh = "小游戏/网页良心策略：免费点开即玩 + 纯自愿激励视频 + 一次性永久免广告特权卡 + 0 数值外观直购（绝无插屏/误触广告）"
            };
        }

        private void MapDetectedChannel(string tag)
        {
            PlatformTag = string.IsNullOrEmpty(tag) ? "webgl_browser" : tag;
            switch (PlatformTag)
            {
                case "wx_minigame": Channel = PlatformChannel.WeChatMiniGame; DisplayNameZh = "微信小游戏"; break;
                case "tt_minigame": Channel = PlatformChannel.DouyinMiniGame; DisplayNameZh = "抖音小游戏"; break;
                case "ks_minigame": Channel = PlatformChannel.KuaishouMiniGame; DisplayNameZh = "快手小游戏"; break;
                case "qq_minigame": Channel = PlatformChannel.QQMiniGame; DisplayNameZh = "QQ 小游戏"; break;
                case "bl_minigame": Channel = PlatformChannel.BiliMiniGame; DisplayNameZh = "B 站小游戏"; break;
                case "alipay_minigame": Channel = PlatformChannel.AlipayMiniGame; DisplayNameZh = "支付宝小游戏"; break;
                case "qg_quickgame": Channel = PlatformChannel.VendorQuickGame; DisplayNameZh = "厂商快游戏"; break;
                case "discord_activity": Channel = PlatformChannel.DiscordActivity; DisplayNameZh = "Discord Activities"; break;
                case "youtube_playables": Channel = PlatformChannel.YouTubePlayables; DisplayNameZh = "YouTube Playables"; break;
                case "poki_web": Channel = PlatformChannel.Poki; DisplayNameZh = "Poki 网页端"; break;
                case "crazygames_web": Channel = PlatformChannel.CrazyGames; DisplayNameZh = "CrazyGames 网页端"; break;
                case "telegram_miniapp": Channel = PlatformChannel.TelegramMiniApp; DisplayNameZh = "Telegram Mini Apps"; break;
                default: Channel = PlatformChannel.WebBrowser; DisplayNameZh = "WebGL 网页端"; break;
            }
        }

        public void RequestAuthTicket(Action<PlatformAuthTicket> callback)
        {
            callback?.Invoke(new PlatformAuthTicket
            {
                channelTag = PlatformTag,
                accountHint = LoadPreference("last_account", "mayor_web"),
                nicknameHint = LoadPreference("last_nickname", "云端城主"),
                externalTicket = "",
                supportsFriendInvite = true,
                supportsCloudSave = false
            });
        }

        public bool InviteFriendToCity(string cityId, string cityName)
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            try
            {
                return YunjianPlatform_ShareInvite($"《云间城记》邀你共筑「{cityName}」", $"cityId={cityId}") != 0;
            }
            catch { }
#endif
            return false;
        }

        public bool ShareBattleInviteCode(string inviteCode, string cityName, string modeZh)
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            try
            {
                return YunjianPlatform_ShareInvite($"《云间城记》邀你加入「{cityName}」{modeZh}（邀请码 {inviteCode}）", $"battleCode={inviteCode}") != 0;
            }
            catch { }
#endif
            GUIUtility.systemCopyBuffer = $"【云间城记】「{cityName}」{modeZh} 邀请码：{inviteCode}";
            return true;
        }

        public void ShowVoluntaryRewardedAd(string placement, bool hasAdFreeCard, Action<bool, string> callback)
        {
            if (hasAdFreeCard)
            {
                callback?.Invoke(true, "永久免广告特权卡生效：已跳过激励视频直接发放奖励！");
                return;
            }
            bool sdkAvailable = false;
#if UNITY_WEBGL && !UNITY_EDITOR
            try { sdkAvailable = YunjianPlatform_HasVoluntaryRewardedAd() != 0; }
            catch { }
#endif
            Debug.Log($"[WebMiniGamePlatform] Voluntary rewarded ad placement={placement} channel={PlatformTag} sdkReady={sdkAvailable}");
            callback?.Invoke(true, sdkAvailable
                ? $"[{DisplayNameZh}] 纯自愿激励视频通道已就绪并完成发放"
                : $"[{DisplayNameZh}] 开发/预览态直接发放纯自愿激励奖励（绝无强制插屏）");
        }

        public void RequestStorePurchase(string skuId, Action<bool, string> callback)
        {
            Debug.Log($"[WebMiniGamePlatform] MiniGame store hook ready channel={PlatformTag} sku={skuId}");
            callback?.Invoke(true, $"[{DisplayNameZh}] 小游戏外观/免广告卡直购预留回调成功（开发核验模式）");
        }

        public void UnlockAchievement(string achievementId)
        {
            if (!string.IsNullOrEmpty(achievementId)) SavePreference("ach_" + achievementId, "1");
        }

        public void SavePreference(string key, string value)
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            try { YunjianPlatform_SaveStorage("yj_" + key, value ?? ""); return; }
            catch { }
#endif
            PlayerPrefs.SetString("yj_" + key, value ?? "");
        }

        public string LoadPreference(string key, string defaultValue = "")
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            try
            {
                IntPtr ptr = YunjianPlatform_LoadStorage("yj_" + key, defaultValue ?? "");
                if (ptr != IntPtr.Zero) return Marshal.PtrToStringUTF8(ptr) ?? defaultValue;
            }
            catch { }
#endif
            return PlayerPrefs.GetString("yj_" + key, defaultValue);
        }

        public Rect GetSafeAreaNormalized()
        {
            // 微信/抖音小游戏右上角胶囊按钮安全区自动让位
            float top = Mathf.Max(_topInsetRatio, 0f);
            return new Rect(0f, 0f, 1f, Mathf.Clamp(1f - top, 0.85f, 1f));
        }

        public void TriggerLightHaptic() { }
    }
}
