using System;
using GoogleMobileAds.Api;
using UnityEngine;

namespace HammerForge
{
    /// 보상형 광고 (Google AdMob). 부활 / 골드 2배 / 뽑기권
    /// 테스트 중에는 구글 테스트 광고를 씀 (진짜 광고를 테스트로 누르면 계정 정지될 수 있음)
    public static class Ads
    {
        // 출시할 때만 false로 바꿀 것
        public const bool UseTestAds = false;

        public enum Slot { Revive, Gold2x, Ticket }
        const string TestRewarded = "ca-app-pub-3940256099942544/1712485313";   // 구글 공식 iOS 보상형 테스트 ID
        static readonly string[] RealIds =
        {
            "ca-app-pub-5099368754095730/3168113334",   // 부활
            "ca-app-pub-5099368754095730/5167590710",   // 골드2배
            "ca-app-pub-5099368754095730/8037296632",   // 뽑기권
        };

        static readonly RewardedAd[] ads = new RewardedAd[3];
        static readonly bool[] loading = new bool[3];
        static bool inited;
        /// 광고가 화면을 덮고 있는 중 (이때 앱이 잠깐 멈춰도 일시정지 창 안 띄움)
        public static bool Showing { get; private set; }

        static string Id(Slot s) => UseTestAds ? TestRewarded : RealIds[(int)s];

        /// 게임 시작할 때 한 번
        public static void Init()
        {
            if (inited) return;
            inited = true;
            MobileAds.RaiseAdEventsOnUnityMainThread = true;   // 콜백을 메인 스레드에서 받음 (UI 건드려도 안전)
            MobileAds.Initialize(_ => { for (int i = 0; i < 3; i++) Load((Slot)i); });
        }

        static void Load(Slot s)
        {
            int i = (int)s;
            if (loading[i] || (ads[i] != null && ads[i].CanShowAd())) return;
            loading[i] = true;
            RewardedAd.Load(Id(s), new AdRequest(), (ad, err) =>
            {
                loading[i] = false;
                if (err != null || ad == null) { Debug.LogWarning("[Ads] load fail " + s + ": " + err); return; }   // 실패하면 다음에 다시 시도
                ads[i] = ad;
            });
        }

        public static bool Ready(Slot s)
        {
            var ad = ads[(int)s];
            if (ad != null && ad.CanShowAd()) return true;
            Load(s);
            return false;
        }

        /// 광고 보여주기. 끝까지 보면 onReward, 그 뒤 창이 닫히면 onClosed(보상 받았는지)
        public static bool Show(Slot s, Action onReward, Action<bool> onClosed = null)
        {
            int i = (int)s; var ad = ads[i];
            if (ad == null || !ad.CanShowAd()) { Load(s); return false; }
            ads[i] = null;
            bool got = false; Showing = true;
            ad.OnAdFullScreenContentClosed += () => { Showing = false; ad.Destroy(); Load(s); onClosed?.Invoke(got); };
            ad.OnAdFullScreenContentFailed += _ => { Showing = false; ad.Destroy(); Load(s); onClosed?.Invoke(false); };
            ad.Show(_ => { got = true; onReward?.Invoke(); });
            return true;
        }
    }
}
