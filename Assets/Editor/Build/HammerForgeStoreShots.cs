using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace HammerForge.EditorTools
{
    /// 앱스토어용 스크린샷(6.9인치 1320x2868)을 언어별로 자동으로 찍음.
    /// 터미널: Unity -batchmode -projectPath . -executeMethod HammerForge.EditorTools.HammerForgeStoreShots.Run  (-quit, -nographics 붙이지 말 것)
    /// 찍는 동안 에디터의 저장 데이터를 잠깐 바꿨다가 끝나면 되돌림.
    static class HammerForgeStoreShots
    {
        const int W = 1320, H = 2868;
        const string SaveKey = "hammerforge-save", Flag = "hf-shots", Bak = "hf-shots-save", BakHas = "hf-shots-had";
        /// HF_SHOT_DIR 로 저장 폴더를 바꿀 수 있음
        static string OutDir => Environment.GetEnvironmentVariable("HF_SHOT_DIR") ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Desktop/HammerForge_screenshots");
        /// 환경 변수 HF_SHOT_LANGS="En,Ja" 로 일부 언어만 찍을 수 있음
        static string[] Langs => (Environment.GetEnvironmentVariable("HF_SHOT_LANGS") ?? "Ko,En,Ja,ZhHant,ZhHans").Split(',');
        const BindingFlags BF = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;

        static IEnumerator<float> co; static double next; static RenderTexture rt; static double deadline;

        [MenuItem("HammerForge/앱스토어 스크린샷 찍기")]
        static void Run()
        {
            SessionState.SetBool(BakHas, PlayerPrefs.HasKey(SaveKey));
            SessionState.SetString(Bak, PlayerPrefs.GetString(SaveKey, ""));
            var s = new SaveData { gold = 4820, tickets = 12, hammer = 12, fire = 10, armor = 14, best = 34, bosses = 6, totalBosses = 41, tutForge = true, tutBoss = true, lang = Langs[0], sound = false, music = false, haptic = false };
            foreach (var w in DB.Weapons) s.SetStars(w.id, w.r >= 3 ? 1 : 2);
            s.sel = "fang"; s.selBow = "stormbow"; s.selStaff = "treestaff"; s.selFlag = "horn";
            foreach (var id in new[] { "fang", "stormbow", "treestaff", "horn" }) s.SetLv(id, 5);
            s.Store();
            SessionState.SetBool(Flag, true);
            UnityEditor.SceneManagement.EditorSceneManager.OpenScene("Assets/Scenes/Main.unity");
            EditorApplication.EnterPlaymode();
        }

        [InitializeOnLoadMethod]
        static void Hook()
        {
            if (!SessionState.GetBool(Flag, false)) return;
            EditorApplication.playModeStateChanged += st =>
            {
                if (st != PlayModeStateChange.EnteredPlayMode) return;
                co = Steps(); next = 0; deadline = EditorApplication.timeSinceStartup + 900;
                EditorApplication.update += Tick;
            };
        }

        static void Tick()
        {
            if (EditorApplication.timeSinceStartup < next) return;
            try
            {
                if (EditorApplication.timeSinceStartup > deadline) throw new Exception("timeout");
                if (co.MoveNext()) { next = EditorApplication.timeSinceStartup + co.Current; return; }
                Finish(0);
            }
            catch (Exception e) { Debug.LogError("[shots] " + e); Finish(1); }
        }

        static void Finish(int code)
        {
            EditorApplication.update -= Tick;
            SessionState.SetBool(Flag, false);
            // OnApplicationQuit가 다시 저장하지 않게 게임을 먼저 없앤 뒤 원래 저장을 되돌림
            if (Game.Instance != null) UnityEngine.Object.DestroyImmediate(Game.Instance.gameObject);
            if (SessionState.GetBool(BakHas, false)) PlayerPrefs.SetString(SaveKey, SessionState.GetString(Bak, "")); else PlayerPrefs.DeleteKey(SaveKey);
            PlayerPrefs.Save();
            Debug.Log("[shots] done code=" + code);
            if (Application.isBatchMode) EditorApplication.Exit(code); else EditorApplication.ExitPlaymode();
        }

        static object F(string n) => typeof(Game).GetField(n, BF).GetValue(Game.Instance);
        static void Set(string n, object v) => typeof(Game).GetField(n, BF).SetValue(Game.Instance, v);
        static void Call(string n, params object[] a) => typeof(Game).GetMethod(n, BF).Invoke(Game.Instance, a);
        static string ModeName => F("mode").ToString();

        /// 캔버스를 카메라에 붙여 실제 폰 크기 그림에 그리게 함
        static void Attach()
        {
            var cam = UnityEngine.Object.FindAnyObjectByType<Camera>();
            if (rt == null) { rt = new RenderTexture(W, H, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB); rt.Create(); }
            cam.targetTexture = rt;
            var canvas = ((RectTransform)F("canvasRT")).GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceCamera; canvas.worldCamera = cam; canvas.planeDistance = 10;
            typeof(Game).GetField("lastScreen", BF).SetValue(Game.Instance, new Vector2Int(Screen.width, Screen.height));
            var sc = (CanvasScaler)F("scaler"); sc.uiScaleMode = CanvasScaler.ScaleMode.ConstantPixelSize; sc.scaleFactor = 3;   // 폰에서 FitScale이 고르는 배율과 같음
        }

        static void Snap(string lang, string name, bool check = false)
        {
            Call("UpdateFx", 0f);   // 방금 생긴 글자가 제자리로 가게
            Canvas.ForceUpdateCanvases();
            UnityEngine.Object.FindAnyObjectByType<Camera>().Render();
            var old = RenderTexture.active; RenderTexture.active = rt;
            var t = new Texture2D(W, H, TextureFormat.RGB24, false); t.ReadPixels(new Rect(0, 0, W, H), 0, 0); t.Apply();
            RenderTexture.active = old;
            var dir = Path.Combine(check ? "Logs/shots_check" : OutDir, lang); Directory.CreateDirectory(dir);
            File.WriteAllBytes(Path.Combine(dir, name + ".png"), t.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(t);
            // 상자 밖으로 나가는 글자 찾기
            foreach (var x in UnityEngine.Object.FindObjectsByType<Text>(FindObjectsSortMode.None))
            {
                if (!x.isActiveAndEnabled || string.IsNullOrEmpty(x.text)) continue;
                var p = x.transform.parent as RectTransform; if (p == null) continue;
                var r = x.rectTransform.rect;
                bool wrap = x.horizontalOverflow == HorizontalWrapMode.Wrap;
                if (x.GetComponentInParent<Button>() != null && !wrap && x.preferredWidth > p.rect.width - 12)
                    Debug.Log($"[tight] {lang}/{name} {p.name} need {x.preferredWidth:0} button {p.rect.width:0} : {x.text.Replace("\n", "|")}");
                if ((!wrap && x.preferredWidth > r.width + 1) || x.preferredHeight > r.height + 3)
                    Debug.Log($"[overflow] {lang}/{name} {p.name}/{x.name} need {x.preferredWidth:0}x{x.preferredHeight:0} box {r.width:0}x{r.height:0} parent {p.rect.width:0} : {x.text.Replace("\n", "|")}");
            }
            Debug.Log("[shots] " + lang + "/" + name);
        }

        static IEnumerator<float> Steps()
        {
            foreach (var lang in Langs)
            {
                var before = Game.Instance;
                typeof(Game).GetMethod("SetLang", BF).Invoke(before, new object[] { (L.Lang)Enum.Parse(typeof(L.Lang), lang) });
                while (Game.Instance == null || Game.Instance == before) yield return 0.1f;
                yield return 0.3f;
                Attach(); yield return 0.2f;
                var g = Game.Instance;

                while ((bool)F("introPlaying")) yield return 0.1f;
                yield return 1f; g.DebugSub("forge"); yield return 0.5f; g.DebugMenu(false); yield return 1.2f; Snap(lang, "01_menu");

                // 단조: 글자들이 안 겹치게 천천히 치고, 번쩍임이 가라앉은 순간
                UnityEngine.Random.InitState(7); g.DebugStart(8); yield return 0.8f;
                for (int i = 0; i < 3; i++) { Set("bonusC", -1); g.DebugPerfect(); yield return i < 2 ? 1.3f : 0.3f; }
                Snap(lang, "02_forge");

                UnityEngine.Random.InitState(3); g.DebugStart(22); yield return 0.3f;
                while (ModeName != "Fight") { g.DebugPerfect(); yield return 0.1f; }
                yield return 0.8f; Snap(lang, "03_fight");

                UnityEngine.Random.InitState(11); g.DebugStart(25); yield return 0.3f;
                while (ModeName != "Fight") { g.DebugPerfect(); yield return 0.1f; }
                yield return 1.3f; Snap(lang, "04_boss");

                UnityEngine.Random.InitState(5); g.DebugPerks(); yield return 1.2f; Snap(lang, "05_perk");
                g.DebugSub("armory"); yield return 0.8f; Snap(lang, "06_armory");
                g.DebugSub("gacha"); yield return 0.8f; Snap(lang, "check_gacha", true);
                UnityEngine.Random.InitState(21); Call("Pull", 10, 900); yield return 2.5f; Snap(lang, "check_pull", true);
                var sv = (SaveData)F("save"); sv.tickets = 12; sv.pity = 0;

                if (lang == "Ko") foreach (int bw in new[] { 5, 10, 15, 20 })   // 보스마다 자리·작은 슬라임 확인
                {
                    UnityEngine.Random.InitState(bw); g.DebugStart(bw); yield return 0.3f;
                    while (ModeName != "Fight") { g.DebugPerfect(); yield return 0.02f; }
                    var ms = (System.Collections.IList)F("mons"); if (ms.Count > 0) { var bt = ms[0].GetType(); var hf = bt.GetField("hp"); var mf = bt.GetField("max"); mf.SetValue(ms[0], 99999f); hf.SetValue(ms[0], 60000f); }
                    yield return 1.2f; Snap(lang, "check_boss" + bw, true);
                }

                // 앱스토어용은 아니고 글자 넘침 확인용
                g.DebugSub("forge"); yield return 0.6f; Snap(lang, "check_forge", true);
                g.DebugSettings(); yield return 0.6f; Snap(lang, "check_settings", true);
                g.DebugSets(); yield return 0.8f; Snap(lang, "check_sets", true);
                var pop = GameObject.Find("Popup"); if (pop != null) UnityEngine.Object.Destroy(pop);
                g.DebugStart(10); yield return 0.3f; g.DebugPause(); yield return 0.3f; Snap(lang, "check_pause", true); Call("ClosePause");
                sv.tutForge = false; g.DebugStart(1); yield return 0.4f; Snap(lang, "check_tut1", true);
                g.DebugPerfect(); yield return 1f; Snap(lang, "check_tut2", true);
                while (ModeName != "Reveal") { g.DebugPerfect(); yield return 0.1f; }
                yield return 0.5f; Snap(lang, "check_tut3", true);
                while (ModeName != "Fight") yield return 0.05f;
                yield return 0.2f; Snap(lang, "check_tut4", true); sv.tutForge = true;
                Call("ShowReviveOffer"); yield return 0.3f; Snap(lang, "check_revive", true); Call("CloseRevive");
                Call("EndRun"); yield return 0.5f; Snap(lang, "check_result", true);
            }
        }
    }
}
