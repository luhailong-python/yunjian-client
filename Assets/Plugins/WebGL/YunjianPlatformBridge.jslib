mergeInto(LibraryManager.library, {
  YunjianPlatform_DetectChannel: function () {
    var tag = 'webgl_browser';
    try {
      if (typeof tt !== 'undefined' && typeof tt.connectSocket === 'function') tag = 'tt_minigame';
      else if (typeof ks !== 'undefined' && typeof ks.connectSocket === 'function') tag = 'ks_minigame';
      else if (typeof qq !== 'undefined' && typeof qq.connectSocket === 'function') tag = 'qq_minigame';
      else if (typeof bl !== 'undefined' && typeof bl.connectSocket === 'function') tag = 'bl_minigame';
      else if (typeof my !== 'undefined' && typeof my.connectSocket === 'function') tag = 'alipay_minigame';
      else if (typeof qg !== 'undefined' && typeof qg.connectSocket === 'function') tag = 'qg_quickgame';
      else if (typeof wx !== 'undefined' && typeof wx.connectSocket === 'function') tag = 'wx_minigame';
      else if (typeof window !== 'undefined') {
        if (window.Telegram && window.Telegram.WebApp) tag = 'telegram_miniapp';
        else if (window.ytgame) tag = 'youtube_playables';
        else if (window.PokiSDK) tag = 'poki_web';
        else if (window.CrazyGames) tag = 'crazygames_web';
        else if (window.DiscordSDK || (window.location && window.location.hostname.indexOf('discordsays.com') >= 0)) tag = 'discord_activity';
      }
    } catch (e) {}
    var len = lengthBytesUTF8(tag) + 1;
    var buf = _malloc(len);
    stringToUTF8(tag, buf, len);
    return buf;
  },

  YunjianPlatform_SaveStorage: function (keyPtr, valPtr) {
    var key = UTF8ToString(keyPtr);
    var val = UTF8ToString(valPtr);
    try {
      var host = (typeof wx !== 'undefined' && wx.setStorageSync) ? wx : ((typeof tt !== 'undefined' && tt.setStorageSync) ? tt : null);
      if (host) { host.setStorageSync(key, val); return; }
      if (typeof window !== 'undefined' && window.localStorage) window.localStorage.setItem(key, val);
    } catch (e) {}
  },

  YunjianPlatform_LoadStorage: function (keyPtr, fallbackPtr) {
    var key = UTF8ToString(keyPtr);
    var result = UTF8ToString(fallbackPtr);
    try {
      var host = (typeof wx !== 'undefined' && wx.getStorageSync) ? wx : ((typeof tt !== 'undefined' && tt.getStorageSync) ? tt : null);
      if (host) {
        var v = host.getStorageSync(key);
        if (typeof v === 'string' && v.length > 0) result = v;
      } else if (typeof window !== 'undefined' && window.localStorage) {
        var lv = window.localStorage.getItem(key);
        if (typeof lv === 'string' && lv.length > 0) result = lv;
      }
    } catch (e) {}
    var len = lengthBytesUTF8(result) + 1;
    var buf = _malloc(len);
    stringToUTF8(result, buf, len);
    return buf;
  },

  YunjianPlatform_ShareInvite: function (titlePtr, queryPtr) {
    var title = UTF8ToString(titlePtr);
    var query = UTF8ToString(queryPtr);
    try {
      var host = (typeof wx !== 'undefined' && wx.shareAppMessage) ? wx : ((typeof tt !== 'undefined' && tt.shareAppMessage) ? tt : null);
      if (host) {
        host.shareAppMessage({ title: title, query: query });
        return 1;
      }
      if (typeof navigator !== 'undefined' && navigator.clipboard && navigator.clipboard.writeText) {
        navigator.clipboard.writeText(title + ' (' + query + ')');
        return 1;
      }
    } catch (e) {}
    return 0;
  },

  YunjianPlatform_GetTopInsetRatio: function () {
    try {
      var host = (typeof wx !== 'undefined' && wx.getMenuButtonBoundingClientRect) ? wx : ((typeof tt !== 'undefined' && tt.getMenuButtonBoundingClientRect) ? tt : null);
      if (host && typeof host.getSystemInfoSync === 'function') {
        var info = host.getSystemInfoSync();
        var menu = host.getMenuButtonBoundingClientRect();
        if (info && info.windowHeight > 0 && menu && menu.bottom > 0) {
          return Math.min(0.10, menu.bottom / info.windowHeight);
        }
      }
    } catch (e) {}
    return 0.0;
  },

  YunjianPlatform_HasVoluntaryRewardedAd: function () {
    // 严格仅检测纯自愿激励视频 API，绝不接入任何强制插屏广告接口
    try {
      if (typeof wx !== 'undefined' && typeof wx.createRewardedVideoAd === 'function') return 1;
      if (typeof tt !== 'undefined' && typeof tt.createRewardedVideoAd === 'function') return 1;
      if (typeof ks !== 'undefined' && typeof ks.createRewardedVideoAd === 'function') return 1;
      if (typeof qq !== 'undefined' && typeof qq.createRewardedVideoAd === 'function') return 1;
      if (typeof bl !== 'undefined' && typeof bl.createRewardedVideoAd === 'function') return 1;
      if (typeof qg !== 'undefined' && typeof qg.createRewardedVideoAd === 'function') return 1;
      if (typeof window !== 'undefined') {
        if (window.PokiSDK && typeof window.PokiSDK.rewardedBreak === 'function') return 1;
        if (window.CrazyGames && window.CrazyGames.SDK && window.CrazyGames.SDK.ad) return 1;
      }
    } catch (e) {}
    return 0;
  }
});
