namespace ForgeTax.Platform
{
    /// <summary>
    /// Single source of truth for Dual-Platform capability differences:
    /// - Android App (and Desktop / Editor): Full feature set — 2-4p real-time Co-op, in-app
    ///   Dual-Stack IPv6+IPv4 host &amp; UDP LAN discovery, GitHub Releases auto-update, and AppHigh
    ///   high-fidelity HDR rendering.
    /// - WeChat MiniGame (UNITY_WEBGL || WEIXINMINIGAME): Pure single-player experience locked
    ///   to WeChatLite LDR 60fps, WeChat rewarded video ads, and zero external APK/update links.
    ///
    /// Rule: All UI, Workshop, and Multiplayer entry points MUST query this class instead of
    /// scattering ad-hoc #if preprocessor directives. See AGENTS.md &amp; docs/platform_architecture.md.
    /// </summary>
    public static class PlatformFeatureFlags
    {
        public static bool IsWeChatMiniGame
        {
            get
            {
#if (UNITY_WEBGL || WEIXINMINIGAME) && !UNITY_EDITOR
                return true;
#else
                return false;
#endif
            }
        }

        /// <summary>2-4 player real-time Co-op Forge (Android / Desktop only; WeChat is single-player).</summary>
        public static bool SupportsCoopMultiplayer => !IsWeChatMiniGame;

        /// <summary>In-app Dual-Stack IPv6+IPv4 WebSocket host and UDP 8788 LAN auto-discovery.</summary>
        public static bool SupportsLocalHostAndIpv6 => !IsWeChatMiniGame;

        /// <summary>In-app GitHub Releases APK self-updater (strictly forbidden on WeChat MiniGame).</summary>
        public static bool SupportsAppAutoUpdate => !IsWeChatMiniGame;

        /// <summary>AppHigh HDR / 4xMSAA / Anisotropic / higher texture budget (WeChat stays on LDR WeChatLite).</summary>
        public static bool SupportsHighFidelityProfile => !IsWeChatMiniGame;

        /// <summary>WeChat official rewarded video ads integration.</summary>
        public static bool UsesWeChatRewardedAds => IsWeChatMiniGame;

        /// <summary>CADPA 8+ age rating badge and privacy policy notice (required on both platforms).</summary>
        public static bool RequiresComplianceUi => true;
    }
}
