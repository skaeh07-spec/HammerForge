using System;
using UnityEngine;

namespace HammerForge
{
    /// Apple Game Center 순위표 (최고 웨이브 / 지금까지 잡은 보스 수)
    /// 아이디는 App Store Connect의 Game Center 순위표 ID와 같아야 함
    public static class Rank
    {
        public const string Wave = "hf_best_wave", Boss = "hf_total_bosses";

        static bool busy;
        public static bool Ready => !Application.isEditor && Social.localUser.authenticated;

        /// 게임 시작할 때 한 번. 처음이면 iOS가 Game Center 로그인 배너를 띄움
        public static void Login(Action<bool> done = null)
        {
            if (Application.isEditor || busy) { done?.Invoke(false); return; }
            if (Social.localUser.authenticated) { done?.Invoke(true); return; }
            busy = true;
            try { Social.localUser.Authenticate(ok => { busy = false; done?.Invoke(ok); }); }
            catch (Exception) { busy = false; done?.Invoke(false); }
        }

        /// 기록 올리기 (Game Center가 더 높은 점수만 남겨 줌)
        public static void Report(int wave, int bosses)
        {
            if (!Ready) return;
            try
            {
                if (wave > 0) Social.ReportScore(wave, Wave, _ => { });
                if (bosses > 0) Social.ReportScore(bosses, Boss, _ => { });
            }
            catch (Exception) { }
        }

        /// 순위표 열기. 로그인 안 돼 있으면 먼저 로그인 시도
        public static void Show(Action<bool> failed = null)
        {
            if (Application.isEditor) { failed?.Invoke(false); return; }
            if (Ready) { Social.ShowLeaderboardUI(); return; }
            Login(ok => { if (ok) Social.ShowLeaderboardUI(); else failed?.Invoke(true); });
        }
    }
}
