using System;

namespace ForgeTax.Platform
{
    public enum AdPlacement
    {
        ExtraRelicReroll,
        ForgiveDragonRage,
        BonusStartingGold
    }

    public interface IAdService
    {
        bool IsSupported { get; }
        void ShowRewardedVideo(AdPlacement placement, Action onRewarded, Action<string> onFailedOrClosed = null);
    }
}
