using System;
using UnityEngine;

namespace Yunjian.Platform
{
    /// <summary>
    /// 原生移动端底座（Android / iOS / 鸿蒙 HarmonyOS NEXT）：
    /// 覆盖 TapTap、好游快爆、B 站、4399、App Store、Google Play、主流安卓商店及鸿蒙原生。
    /// 统一处理刘海屏/折叠屏安全区、触控交互、ASTC 压缩与远端分包热更配置。
    /// </summary>
    public sealed class MobilePlatformService : IPlatformService
    {
        public PlatformFamily Family => PlatformFamily.NativeMobile;
        public PlatformChannel Channel { get; private set; } = PlatformChannel.AndroidGeneric;
        public string PlatformTag { get; private set; } = "android";
        public string DisplayNameZh { get; private set; } = "原生移动端";
        public bool SupportsTouch => true;
        public bool SupportsGamepad => true;
        public PlatformAssetDeliveryConfig AssetConfig { get; private set; }
        public PlatformMonetizationPolicy Monetization { get; private set; }

        public void Initialize()
        {
#if UNITY_OPENHARMONY || HARMONYOS_NEXT
            Channel = PlatformChannel.HarmonyOSNext;
            PlatformTag = "harmonyos_next";
            DisplayNameZh = "鸿蒙原生 (HarmonyOS NEXT)";
#elif UNITY_IOS
            Channel = PlatformChannel.AppStore;
            PlatformTag = "ios_appstore";
            DisplayNameZh = "iOS App Store";
#elif CHANNEL_TAPTAP
            Channel = PlatformChannel.TapTapMobile;
            PlatformTag = "android_taptap";
            DisplayNameZh = "Android (TapTap)";
#elif CHANNEL_GOOGLEPLAY
            Channel = PlatformChannel.GooglePlay;
            PlatformTag = "android_googleplay";
            DisplayNameZh = "Android (Google Play)";
#elif CHANNEL_HYKB
            Channel = PlatformChannel.HaoyouKuaibao;
            PlatformTag = "android_hykb";
            DisplayNameZh = "Android (好游快爆)";
#elif CHANNEL_BILI
            Channel = PlatformChannel.BilibiliMobile;
            PlatformTag = "android_bilibili";
            DisplayNameZh = "Android (B站游戏中心)";
#elif CHANNEL_4399
            Channel = PlatformChannel.Channel4399;
            PlatformTag = "android_4399";
            DisplayNameZh = "Android (4399)";
#else
            Channel = PlatformChannel.AndroidGeneric;
            PlatformTag = "android";
            DisplayNameZh = "Android 原生端";
#endif
            AssetConfig = new PlatformAssetDeliveryConfig
            {
                bundleMode = "remote_cdn_subpackage",
                preferredArtTier = "medium",
                maxInitialPackageMb = 120,
                remoteCdnBaseUrl = ""
            };
            Monetization = new PlatformMonetizationPolicy
            {
                model = MonetizationModel.FreeWithCosmeticsAndAdFree,
                allowsVoluntaryRewardedAd = true,
                allowsForcedInterstitialAd = false,
                supportsAdFreeForeverCard = true,
                supportsDlcExpansion = false,
                supportsCosmeticDirectPurchase = true,
                zeroPayToWin = true,
                summaryZh = "移动端良心策略：免费体验全部核心玩法 + 0 数值外观直购 + 永久免广告特权卡（严禁强制插屏）"
            };
        }

        public void RequestAuthTicket(Action<PlatformAuthTicket> callback)
        {
            callback?.Invoke(new PlatformAuthTicket
            {
                channelTag = PlatformTag,
                accountHint = LoadPreference("last_account", "mayor_mob"),
                nicknameHint = LoadPreference("last_nickname", "云间行者"),
                externalTicket = "",
                supportsFriendInvite = true,
                supportsCloudSave = Channel == PlatformChannel.AppStore || Channel == PlatformChannel.GooglePlay || Channel == PlatformChannel.HarmonyOSNext
            });
        }

        public bool InviteFriendToCity(string cityId, string cityName)
        {
            GUIUtility.systemCopyBuffer = $"【云间城记】快来加入我的联机仙城「{cityName}」（房间号：{cityId}）";
            return true;
        }

        public bool ShareBattleInviteCode(string inviteCode, string cityName, string modeZh)
        {
            GUIUtility.systemCopyBuffer = $"【云间城记】快来和我一起打「{cityName}」{modeZh}！邀请码：{inviteCode}";
            return true;
        }

        public void ShowVoluntaryRewardedAd(string placement, bool hasAdFreeCard, Action<bool, string> callback)
        {
            if (hasAdFreeCard)
            {
                callback?.Invoke(true, "永久免广告特权卡生效：已免观看广告直接领取！");
                return;
            }
            Debug.Log($"[MobilePlatform] Voluntary rewarded ad hook ready placement={placement} channel={PlatformTag}");
            callback?.Invoke(true, "纯自愿激励视频演示完成（正式打包接对应渠道聚合 SDK）");
        }

        public void RequestStorePurchase(string skuId, Action<bool, string> callback)
        {
            Debug.Log($"[MobilePlatform] Store IAP hook ready channel={PlatformTag} sku={skuId}");
            callback?.Invoke(true, $"[{DisplayNameZh}] 纯外观/特权直购预留回调成功（开发核验模式）");
        }

        public void UnlockAchievement(string achievementId)
        {
            if (string.IsNullOrEmpty(achievementId)) return;
            SavePreference("ach_" + achievementId, "1");
        }

        public void SavePreference(string key, string value)
        {
            PlayerPrefs.SetString("yj_" + key, value ?? "");
            PlayerPrefs.Save();
        }

        public string LoadPreference(string key, string defaultValue = "")
        {
            return PlayerPrefs.GetString("yj_" + key, defaultValue);
        }

        public Rect GetSafeAreaNormalized()
        {
            if (Screen.width <= 0 || Screen.height <= 0) return new Rect(0f, 0f, 1f, 1f);
            Rect sa = Screen.safeArea;
            return new Rect(
                sa.x / Screen.width,
                sa.y / Screen.height,
                sa.width / Screen.width,
                sa.height / Screen.height
            );
        }

        public void TriggerLightHaptic()
        {
#if (UNITY_ANDROID || UNITY_IOS) && !UNITY_EDITOR
            Handheld.Vibrate();
#endif
        }
    }
}
