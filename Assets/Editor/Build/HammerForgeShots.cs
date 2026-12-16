using System.IO;
using UnityEditor;
using UnityEngine;

namespace HammerForge.EditorTools
{
    /// README용 스크린샷: 플레이 중 Game 화면을 Docs/screenshots에 PNG로 저장
    static class HammerForgeShots
    {
        static int n;
        [MenuItem("HammerForge/디버그/스크린샷 저장")]
        static void Shot()
        {
            if (!Application.isPlaying) { Debug.LogWarning("플레이 중에만 저장돼요"); return; }
            Directory.CreateDirectory("Docs/screenshots");
            var path = $"Docs/screenshots/shot_{System.DateTime.Now:HHmmss}_{n++}.png";
            ScreenCapture.CaptureScreenshot(path);
            Debug.Log("스크린샷 저장: " + path);
        }
    }
}
