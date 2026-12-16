using UnityEditor;
using UnityEngine;

namespace HammerForge.EditorTools
{
    /// 플레이 중에 메뉴로 게임을 조작 (화면 확인용)
    static class HammerForgeDebug
    {
        static Game G => Application.isPlaying ? Game.Instance : null;

        [MenuItem("HammerForge/디버그/출정 (웨이브 1)")] static void Start1() { G?.DebugStart(1); }
        [MenuItem("HammerForge/디버그/보스 웨이브 5로 출정")] static void Start5() { G?.DebugStart(5); }
        [MenuItem("HammerForge/디버그/보스: 골렘 (10)")] static void Start10() { G?.DebugStart(10); }
        [MenuItem("HammerForge/디버그/보스: 도깨비 (15)")] static void Start15() { G?.DebugStart(15); }
        [MenuItem("HammerForge/디버그/보스: 기사 (20)")] static void Start20() { G?.DebugStart(20); }
        [MenuItem("HammerForge/디버그/보스: 용 (25)")] static void Start25() { G?.DebugStart(25); }
        [MenuItem("HammerForge/디버그/웨이브 8로 출정 (몬스터 섞임)")] static void Start8() { G?.DebugStart(8); }
        [MenuItem("HammerForge/디버그/퍼펙트로 치기")] static void Perfect() { G?.DebugPerfect(); }
        [MenuItem("HammerForge/디버그/막기")] static void Parry() { G?.DebugParry(); }
        [MenuItem("HammerForge/디버그/강화 선택 화면")] static void PerkScr() { G?.DebugPerks(); }
        [MenuItem("HammerForge/디버그/강화 첫 번째 고르기")] static void PerkPick() { G?.DebugPickPerk(); }
        [MenuItem("HammerForge/디버그/일시정지")] static void PauseIt() { G?.DebugPause(); }
        [MenuItem("HammerForge/디버그/튜토리얼 초기화")] static void ResetTut() { G?.DebugResetTutorial(); }
        [MenuItem("HammerForge/디버그/메뉴 (인트로)")] static void MenuIntro() { G?.DebugMenu(true); }
        [MenuItem("HammerForge/디버그/화면: 무기고")] static void SubA() { G?.DebugSub("armory"); }
        [MenuItem("HammerForge/디버그/화면: 뽑기")] static void SubG() { G?.DebugSub("gacha"); }
        [MenuItem("HammerForge/디버그/화면: 대장간")] static void SubF() { G?.DebugSub("forge"); }
        [MenuItem("HammerForge/디버그/화면: 설정")] static void Settings() { G?.DebugSettings(); }
        [MenuItem("HammerForge/디버그/세트 보기")] static void Sets() { G?.DebugSets(); }
    }
}
