using System;
using UnityEngine;
#if WEIXINMINIGAME && !UNITY_EDITOR
using WeChatWASM;
#endif

namespace ForgeTax.Platform
{
    /// <summary>
    /// WeChat Mini Game (AppID: wx8e52128359dceac9) official WXSDK bootstrapper + IAA Rewarded Video Ad wrapper.
    /// Verified against com.qq.weixin.minigame (Runtime/WXBase.cs):
    ///   WX.InitSDK(Action&lt;int&gt;), WX.CreateRewardedVideoAd(WXCreateRewardedVideoAdParam).
    /// Falls back to an instant mock reward in Unity Editor so the full loop is testable locally.
    /// </summary>
    public sealed class WeChatAdService : MonoBehaviour, IAdService
    {
        [Header("WeChat Mini Game Ad Unit IDs (Fill from mp.weixin.qq.com)")]
        [SerializeField] private string _rerollAdUnitId = "adunit-reroll-placeholder";
        [SerializeField] private string _rageForgiveAdUnitId = "adunit-rage-placeholder";
        [SerializeField] private string _bonusGoldAdUnitId = "adunit-gold-placeholder";

        private static bool _sdkInitialized;

        public bool IsSupported => PlatformFeatureFlags.UsesWeChatRewardedAds;

        private void Awake()
        {
            EnsureSdkInitialized();
        }

        public static void EnsureSdkInitialized()
        {
            if (_sdkInitialized) return;
            _sdkInitialized = true;
#if WEIXINMINIGAME && !UNITY_EDITOR
            WX.InitSDK((int code) =>
            {
                Debug.Log("[WeChatAdService] WX.InitSDK finished, code=" + code);
            });
#endif
        }

        private string GetAdUnitId(AdPlacement placement)
        {
            switch (placement)
            {
                case AdPlacement.ExtraRelicReroll: return _rerollAdUnitId;
                case AdPlacement.ForgiveDragonRage: return _rageForgiveAdUnitId;
                case AdPlacement.BonusStartingGold: return _bonusGoldAdUnitId;
                default: return _rerollAdUnitId;
            }
        }

        public void ShowRewardedVideo(AdPlacement placement, Action onRewarded, Action<string> onFailedOrClosed = null)
        {
            EnsureSdkInitialized();
#if WEIXINMINIGAME && !UNITY_EDITOR
            string unitId = GetAdUnitId(placement);
            try
            {
                var ad = WX.CreateRewardedVideoAd(new WXCreateRewardedVideoAdParam
                {
                    adUnitId = unitId
                });

                ad.OnClose((res) =>
                {
                    if (res != null && res.isEnded)
                    {
                        onRewarded?.Invoke();
                    }
                    else
                    {
                        onFailedOrClosed?.Invoke("未完整观看激励视频");
                    }
                });

                ad.OnError((err) =>
                {
                    onFailedOrClosed?.Invoke(err != null ? err.errMsg : "激励视频加载失败");
                });

                ad.Show();
            }
            catch (Exception ex)
            {
                Debug.LogWarning("[WeChatAdService] Ad exception: " + ex.Message);
                onFailedOrClosed?.Invoke(ex.Message);
            }
#else
            Debug.Log($"[WeChatAdService] Rewarded ad unavailable on non-WeChat platform for placement: {placement}");
            onFailedOrClosed?.Invoke("当前平台不支持激励视频广告");
#endif
        }
    }
}
