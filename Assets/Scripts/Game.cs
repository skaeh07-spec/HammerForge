using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace HammerForge
{
    /// 씬에 아무것도 없어도 플레이 버튼을 누르면 이 스크립트가 게임 전체를 코드로 만든다.
    public class Game : MonoBehaviour
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if (FindAnyObjectByType<Game>() == null) new GameObject("HammerForge").AddComponent<Game>();
        }

        static readonly Color BG = DB.Hex("#160f1b"), PANEL = DB.Hex("#3a2a40"), INK = DB.Hex("#fff3e4"), SUB = DB.Hex("#b9a7b6"),
            FIRE = DB.Hex("#ff8a3d"), GOLD = DB.Hex("#ffcf4a"), SELBG = DB.Hex("#6a4a26"), RED = DB.Hex("#ff6a6a"), DARK = DB.Hex("#2a1d2e"), INKK = DB.Hex("#0d070b");

        class BossDef { public string n, sprite, hint; public float scale; }
        static readonly BossDef[] Bosses =
        {
            new BossDef { n = "슬라임 왕", sprite = "boss_slime", scale = 8, hint = "맞으면 분열 · 작은 슬라임이 앞을 막음" },
            new BossDef { n = "바위 골렘", sprite = "boss_golem", scale = 8, hint = "단단함 · 막기로 갑옷을 깨" },
            new BossDef { n = "불꽃 도깨비", sprite = "boss_dokkaebi", scale = 8, hint = "파티 화상 · 힐러가 중요" },
            new BossDef { n = "그림자 기사", sprite = "boss_knight", scale = 8, hint = "뒷줄 기습 · 강타가 힐러를 노림" },
            new BossDef { n = "용", sprite = "boss_dragon", scale = 7, hint = "불 브레스 · 서포터 보호막으로 버텨" }
        };
        static bool IsBossWave(int n) => n % 5 == 0;

        class MonDef { public string n, sprite; public float hp, dmg, gap; public bool fly, poison; }
        static readonly MonDef[] MonKinds =
        {
            new MonDef { n = "슬라임", sprite = "slime", hp = 1f, dmg = 1f, gap = 1f },
            new MonDef { n = "박쥐", sprite = "mon_bat", hp = 0.6f, dmg = 0.7f, gap = 0.65f, fly = true },
            new MonDef { n = "해골", sprite = "mon_skel", hp = 1.7f, dmg = 1.3f, gap = 1.3f },
            new MonDef { n = "독버섯", sprite = "mon_mush", hp = 1.1f, dmg = 0.6f, gap = 1.1f, poison = true }
        };
        static int PickKind(int wave)
        {
            var opts = new List<int> { 0 };
            if (wave >= 3) opts.Add(1);
            if (wave >= 6) opts.Add(2);
            if (wave >= 8) opts.Add(3);
            return opts[Random.Range(0, opts.Count)];
        }
        static BossDef BossFor(int n) => Bosses[(n / 5 - 1) % Bosses.Length];

        enum Mode { Home, Forge, Reveal, Fight, Perk, Result }
        Mode mode = Mode.Home;
        SaveData save;
        Sfx sfx;

        // ---------- 런 상태 ----------
        class Run
        {
            public int wave = 1, gold, lastG, tickets, bosses; public float hp, poison, poisonDps, waveAtk, shield; public bool revived, adRevived;
            public Weapon[] ws = new Weapon[4]; public int[] en = new int[4], lastFrom = new int[4], lastAdd = new int[4];
            public Weapon w => ws[0]; public int enh { get => en[0]; set => en[0] = value; }
            public Dictionary<string, int> perks = new Dictionary<string, int>();
        }
        Run run;
        int P(string id) => run != null && run.perks.TryGetValue(id, out var v) ? v : 0;
        float HeroMax() => DB.HeroMax(save) * (1 + 0.25f * P("armor"));
        float Atk(int c = 0) => DB.WeaponAtk(run.ws[c], run.en[c], save) * DB.Types[run.ws[c].type].dmg * (1 + run.waveAtk + run.ws[3].aura + (cheerT > 0 && c < 2 ? cheerAmt : 0));
        float MateHaste() => 1 + run.ws[3].haste;
        int SetN(string tag) { if (run == null) return 0; int n = 0; foreach (var x in run.ws) if (x != null && x.set == tag) n++; return n; }
        float LsMul => SetN("용") >= 2 ? 2 : 1;
        float HealMul => SetN("숲") >= 2 ? 1.3f : 1;
        int swingN;
        void Burn(Mon m, float dps)
        {
            if (SetN("불꽃") >= 2) dps *= 2;
            if (SetN("불꽃") >= 3) { foreach (var o in mons) { float prev = o.burn > 0 ? o.burnDps : 0; o.burn = 3; o.burnDps = Mathf.Max(prev, dps); } }
            else { float prev = m.burn > 0 ? m.burnDps : 0; m.burn = 3; m.burnDps = Mathf.Max(prev, dps); }
        }
        void Chain(Mon from, float dmg)
        {
            int k = SetN("폭풍") >= 2 ? 2 : 1, hit = 0;
            foreach (var o in mons) { if (o == from || o.hp <= 0) continue; HitMon(o, dmg, DB.Hex("#9fd4ff")); if (++hit >= k) break; }
        }
        /// 적 공격을 늦춤 (서리 활, 덩굴 깃발)
        void Chill(Mon m, float t)
        {
            if (mons.Count > 0 && m == mons[0]) monCd += t;
            m.bcd += t;
            if (m.boss != null && m.windup <= 0) m.slamT += t * 0.5f;
        }
        void AddHeal(float amt)
        {
            float cap = HeroMax() * 0.6f;
            float toHp = Mathf.Min(amt, HeroMax() - run.hp); run.hp += toHp;
            float over = (amt - toHp) * (SetN("숲") >= 3 ? 1f : 0.6f); if (over > 0) run.shield = Mathf.Min(cap, run.shield + over);
            if (toHp > 0.5f) HitText("heal", 0, 30, 432, toHp, v => "+" + Mathf.RoundToInt(v), DB.Hex("#7fd18b"), 16);
            else if (over > 0.5f && !Busy(30)) HitText("over", 0, 40, 432, over, v => L.F("보호막 +{0}", Mathf.RoundToInt(v)), DB.Hex("#9fd4ff"), 12);
        }
        float Haste() => (1 + 0.1f * P("swift") + run.ws[3].haste) * (run.hp < HeroMax() / 2 ? 1 + 0.25f * P("berserk") : 1) * (SetN("폭풍") >= 3 ? 1.2f : 1);
        readonly float[] zc = new float[4]; readonly List<int> markCls = new List<int>();
        float arcCd, healCd, flagCd, arcT, healT, flagT, cheerT, cheerAmt, healStun; int monOrder;
        readonly float[] mateHurt = new float[4]; readonly bool[] need = new bool[4];
        int bonusC = -1, bonusUsed;
        readonly int[] bonusGain = new int[4], pendShown = new int[4]; readonly float[] pendPop = new float[4]; readonly Text[] pendTxt = new Text[4];   // "!" 칸: 퍼펙트로 치면 기회 한 번 더 (한 단조에 최대 3번)
        readonly List<int> nextKinds = new List<int>();
        static bool HitsHealer(BossDef b) => System.Array.IndexOf(Bosses, b) >= 2;
        int fi; bool forgeBoss; readonly List<int> marks = new List<int>();
        float cur, dirc = 1, zoneW, hammerT, barW, barH, heat, doneT, msgT; string msg = "";
        class Mon { public float hp, max, dmg, x, size, hit, burn, burnDps, hue, slamT, windup, stun, bcd, swoop, swoopX, atkT, specT, armorT, breathT; public int split; public int vis, kind, row; public float vx, vy; public BossDef boss; }   // x = 싸움 계산용 자리, vx·vy = 화면에 보이는 자리(두 줄)
        readonly List<Mon> mons = new List<Mon>();
        float heroCd, monCd, lunge, hurt, endT; bool won, fightBoss;
        float shake, freeze, flash, time, revealT;

        // ---------- UI ----------
        RectTransform canvasRT, stage, fxLayer;
        GameObject play, forgeG, revealG, fightG, gachaScr, resultScr;
        readonly Image[] zoneImgs = new Image[4], perfImgs = new Image[4], zoneHeads = new Image[4], revIcons = new Image[4], chipIcons = new Image[4], cardIcons = new Image[4], partyImg = new Image[4], partyWeap = new Image[4];
        readonly Text[] revTxt = new Text[4], chipTxt = new Text[4], needMarks = new Text[4];
        readonly RectTransform[] partyRT = new RectTransform[4]; RectTransform shieldFill;
        Image glow, furnaceGlow, flashImg, bar, barHi, barGlow, hammer, cursorImg, revealBorder, heroWeapon, heroImg, bossImg;
        readonly Image[] markImgs = new Image[8]; readonly float[] markX = new float[8], markPop = new float[8];
        Text waveTxt, goldTxt, hpTxt, wName, wSub, msgTxt, hintTxt, nextTxt, gradeTxt, enhTxt, enhSub, endTxt, bossName, bangTxt, promptTxt;
        readonly Text[] stunStars = new Text[3];
        RectTransform hpFill, revealCard, heroRT, bossHpFill, bossHpBg;
        class MonVis { public RectTransform rt, hpBg, hpFill; public Image img; }
        readonly List<MonVis> monVis = new List<MonVis>();
        RectTransform gachaGrid; Text resTitle, resBody; Button resAd; int resGold;

        class Fx { public RectTransform rt; public Image img; public Text txt; public float x, y, vx, vy, life, size, sum, age; public bool smoke, gravity; public object key; public int slot; }
        // 도트 이펙트 (베기, 화살, 고리, 연기, 별) — 흰 그림에 색을 입혀서 씀
        class VfxItem { public Image img; public RectTransform rt; public float x, y, vx, vy, life, max, s0, s1, rot, spin, w, h; public Color col; }
        readonly List<VfxItem> vfxs = new List<VfxItem>(); readonly Stack<VfxItem> vfxPool = new Stack<VfxItem>();
        float hitStop; Image dome;
        void Vfx(string spr, float x, float y, float life, float s0, float s1, Color col, float rot = 0, float vx = 0, float vy = 0, float spin = 0)
        {
            var f = vfxPool.Count > 0 ? vfxPool.Pop() : null;
            if (f == null) { f = new VfxItem(); f.img = Gfx.Img("Vfx", fxLayer, Color.white); f.rt = f.img.rectTransform; f.img.raycastTarget = false; }
            f.img.sprite = Gfx.Pix(spr);
            f.w = f.img.sprite != null ? f.img.sprite.rect.width : 8; f.h = f.img.sprite != null ? f.img.sprite.rect.height : 8;
            f.rt.SetAsLastSibling(); f.rt.gameObject.SetActive(true);
            f.x = x; f.y = y; f.vx = vx; f.vy = vy; f.life = f.max = life; f.s0 = s0; f.s1 = s1; f.rot = rot; f.spin = spin; f.col = col;
            vfxs.Add(f); UpdateOne(f, 0);
        }
        void UpdateVfx(float dt)
        {
            for (int i = vfxs.Count - 1; i >= 0; i--)
            {
                var f = vfxs[i]; f.life -= dt;
                if (f.life <= 0) { f.rt.gameObject.SetActive(false); vfxPool.Push(f); vfxs.RemoveAt(i); continue; }
                UpdateOne(f, dt);
            }
        }
        void UpdateOne(VfxItem f, float dt)
        {
            float t = 1 - f.life / f.max;
            f.x += f.vx * dt; f.y += f.vy * dt; f.rot += f.spin * dt;
            float sc = Mathf.Lerp(f.s0, f.s1, t);
            Gfx.At(f.rt, f.x, f.y, f.w * sc, f.h * sc);
            f.rt.localEulerAngles = new Vector3(0, 0, Mathf.Round(f.rot / 15) * 15);
            var c = f.col; c.a *= 1 - t * t; f.img.color = c;
        }
        void Poof(float x, float y, int n, Color col)
        {
            for (int k = 0; k < n; k++) Vfx("fx_puff", x + Random.Range(-14f, 14f), y - Random.Range(0f, 22f), 0.45f, 2.5f, 4.5f, col, 0, Random.Range(-30f, 30f), -50);
        }
        readonly List<Fx> fxs = new List<Fx>();
        readonly Stack<Fx> sparkPool = new Stack<Fx>(), textPool = new Stack<Fx>();

        void Awake()
        {
#if UNITY_EDITOR
            // 플레이 중 에러를 Logs/runtime_errors.txt 에 남김 (Claude 확인용)
            var logPath = System.IO.Path.Combine(Application.dataPath, "../Logs/runtime_errors.txt");
            System.IO.File.WriteAllText(logPath, "start " + System.DateTime.Now + "\n");
            Application.logMessageReceived += (m, stack, type) =>
            {
                if (type == LogType.Error || type == LogType.Exception || type == LogType.Assert)
                    System.IO.File.AppendAllText(logPath, type + ": " + m + "\n" + stack + "\n");
            };
#endif
            Application.targetFrameRate = 60;
            save = SaveData.Load();
            L.Init(save.lang);
            sfx = gameObject.AddComponent<Sfx>();
            Build();
            Sfx.Enabled = save.sound; Sfx.MusicEnabled = save.music; Haptics.Enabled = save.haptic;
            ShowMenu(true);
            // Game Center 로그인 → 되면 지금까지 기록 올림
            Rank.Login(ok => { if (ok) Rank.Report(save.best, save.totalBosses); });
            Ads.Init();
        }

        void OnApplicationQuit() { save?.Store(); }
        void OnApplicationPause(bool p)
        {
            if (!p) return;
            save.Store();
            if (Ads.Showing || reviveWait) return;
            if (play != null && play.activeSelf && (mode == Mode.Forge || mode == Mode.Reveal || mode == Mode.Fight || mode == Mode.Perk)) OpenPause();
        }

        // ---------- 일시정지 ----------
        GameObject pauseScr; bool paused; Text pausePerks; RectTransform pausePanel, pauseBox;
        void BuildPause()
        {
            pauseScr = Gfx.Img("Pause", canvasRT, new Color(0, 0, 0, 0.82f)).gameObject;
            Gfx.Stretch((RectTransform)pauseScr.transform); pauseScr.GetComponent<Image>().raycastTarget = true;
            var p = Gfx.Panel("Panel", pauseScr.transform, PANEL); var pr = p.rectTransform;
            pr.anchorMin = pr.anchorMax = new Vector2(0.5f, 0.5f); pr.sizeDelta = new Vector2(300, 300); pr.anchoredPosition = Vector2.zero;
            pausePanel = pr; pauseBox = Gfx.Frame("PerkBox", pr, DARK, "frame_flat").rectTransform;
            pausePerks = T("Perks", pr, "", 12, INK, 0, 0, 10, 10); pausePerks.horizontalOverflow = HorizontalWrapMode.Wrap; pausePerks.lineSpacing = 1.25f;
            T("Title", pr, "일시정지", 24, FIRE, 150, 42, 300, 40, TextAnchor.MiddleCenter, true);
            var c = Gfx.Btn("Resume", pr, "계속하기", 18, FIRE, DB.Hex("#2b1307"), ClosePause); Gfx.At((RectTransform)c.transform, 150, 108, 240, 56);
            var st = Gfx.Btn("Settings", pr, "설정", 16, DB.Hex("#3a2814"), INK, OpenSettings); Gfx.At((RectTransform)st.transform, 150, 176, 240, 50);
            var q = Gfx.Btn("Quit", pr, "포기하고 메뉴로\n<size=11><color=#c9b3a8>지금까지 번 골드는 받아</color></size>", 15, DB.Hex("#3b1a20"), INK, () => { ClosePause(); EndRun(); });
            Gfx.At((RectTransform)q.transform, 150, 246, 240, 54);
            pauseScr.SetActive(false);
        }
        void OpenPause()
        {
            if (paused) return; paused = true; pauseScr.SetActive(true); pauseScr.transform.SetAsLastSibling();
            var sb = new System.Text.StringBuilder();
            if (run != null) foreach (var kv in run.perks) { var pd = Perks.Get(kv.Key); if (pd != null) sb.Append("<color=" + Gfx.Col(pd.col) + ">" + pd.n + (kv.Value > 1 ? " " + kv.Value : "") + "</color>  "); }
            pausePerks.text = (sb.Length > 0 ? sb.ToString() : L.T("<color=#c9b3a8>아직 강화 없음</color>")) + (run != null ? "\n" + SetSummary(c => run.ws[c]) : "");
            // 글 길이에 맞춰 창 아래쪽을 늘림 (뒤 글자랑 안 겹치게 창 안에)
            float ph = Mathf.Ceil(Gfx.PrefH(pausePerks, pausePerks.text, 244)) + 4;
            Gfx.At(pausePerks.rectTransform, 150, 296 + ph / 2, 244, ph); Gfx.At(pauseBox, 150, 296 + ph / 2, 268, ph + 20);
            pausePanel.sizeDelta = new Vector2(300, 296 + ph + 26);
        }
        void ClosePause() { paused = false; pauseScr.SetActive(false); }

        // ---------- 에디터 확인용 (메뉴 HammerForge > 디버그) ----------
        public static Game Instance;
        void OnEnable() { Instance = this; }
        public void DebugStart(int wave) { StartRun(); run.wave = wave; StartForge(); }
        int dbgC;
        public void DebugPerfect() { if (mode == Mode.Forge && hammerT <= 0 && doneT <= 0) { cur = bonusC >= 0 ? zc[bonusC] : zc[dbgC++ % 4]; Strike(); } }   // "!" 칸이 있으면 그걸 침
        public void DebugParry() { Parry(); }
        public void DebugPause() { OpenPause(); }
        public void DebugPickPerk() { if (mode == Mode.Perk && perkCards.Count > 0) perkCards[0].onClick.Invoke(); }
        public void DebugPerks() { if (run == null || !play.activeSelf) StartRun(); ShowPerks(); }
        public void DebugResetTutorial() { save.tutForge = false; save.tutBoss = false; save.Store(); }
        public void DebugSub(string page)
        {
            ShowSub(page); Canvas.ForceUpdateCanvases();
#if UNITY_EDITOR
            var sb = new System.Text.StringBuilder();
            void D(RectTransform r) { sb.AppendLine(r.name + " rect=" + r.rect + " aPos=" + r.anchoredPosition + " size=" + r.sizeDelta + " aMin=" + r.anchorMin + " aMax=" + r.anchorMax + " pivot=" + r.pivot + " scale=" + r.localScale + " active=" + r.gameObject.activeInHierarchy); }
            D(canvasRT); D((RectTransform)subScr.transform); D((RectTransform)subContent.parent); D(subContent);
            foreach (Transform c in subContent) D((RectTransform)c);
            sb.AppendLine("Screen " + Screen.width + "x" + Screen.height + " CanvasW=" + CanvasW());
            System.IO.File.WriteAllText(System.IO.Path.Combine(Application.dataPath, "../Logs/ui_dump.txt"), sb.ToString());
#endif
        }
        public void DebugSettings() { ShowMenu(false); OpenSettings(); }
        public void DebugMenu(bool intro) { ShowMenu(intro); }

        // =====================================================================
        // 화면 만들기
        // =====================================================================
        /// 자주 바뀌는 층은 따로 캔버스로 (나머지 UI 다시 계산 안 하게). 터치는 안 받음
        static void SubCanvas(RectTransform r) { r.gameObject.AddComponent<Canvas>(); }

        void Build()
        {
            var cam = new GameObject("Camera").AddComponent<Camera>(); cam.gameObject.AddComponent<AudioListener>();
            cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = BG; cam.orthographic = true;

            if (FindAnyObjectByType<EventSystem>() == null)
            {
                var es = new GameObject("EventSystem", typeof(EventSystem));
                var t = System.Type.GetType("UnityEngine.InputSystem.UI.InputSystemUIInputModule, Unity.InputSystem");
                if (t != null) es.AddComponent(t); else es.AddComponent<StandaloneInputModule>();
            }

            var cgo = new GameObject("Canvas");
            var canvas = cgo.AddComponent<Canvas>(); canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.pixelPerfect = true; // 글자·도트를 화면 픽셀에 맞춰 찍음 (글자마다 도트 굵기가 달라 보이는 것 방지)
            var scaler = cgo.AddComponent<CanvasScaler>(); this.scaler = scaler;
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; scaler.referenceResolution = new Vector2(400, 760);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
            cgo.AddComponent<GraphicRaycaster>();
            canvasRT = (RectTransform)cgo.transform;

            var bg = Gfx.Img("BG", canvasRT, BG); Gfx.Stretch(bg.rectTransform);

            // ----- 플레이 화면 -----
            play = Gfx.Rect("Play", canvasRT).gameObject; Gfx.Stretch((RectTransform)play.transform);
            stage = Gfx.Rect("Stage", play.transform);
            stage.anchorMin = stage.anchorMax = new Vector2(0.5f, 0.5f); stage.sizeDelta = new Vector2(400, 760);

            // 배경: 벽돌 벽, 바닥, 화로, 불빛
            var fb = Gfx.Rect("ForgeBg", stage); Gfx.Stretch(fb); forgeBg = fb.gameObject;
            var wall = Gfx.Tiled("Wall", fb, "tile_wall", 4); Gfx.At(wall.rectTransform, 200, 350, 440, 360);
            var floor = Gfx.Tiled("Floor", fb, "tile_floor", 4); Gfx.At(floor.rectTransform, 200, 645, 440, 250);
            Gfx.At(Gfx.Img("FloorEdge", fb, DB.Hex("#5a3824")).rectTransform, 200, 522, 440, 4);
            var furnace = Gfx.PixImg("Furnace", fb, "furnace", 4);
            var fs = furnace.rectTransform.sizeDelta; Gfx.At(furnace.rectTransform, 338, 520 - fs.y / 2, fs.x, fs.y);
            furnaceGlow = Gfx.Img("FurnaceGlow", fb, new Color(1, 0.5f, 0.2f, 0.4f), Gfx.Glow); Gfx.At(furnaceGlow.rectTransform, 338, 480, 220, 180);
            glow = Gfx.Img("Glow", fb, new Color(1, 0.47f, 0.16f, 0.3f), Gfx.Glow); Gfx.At(glow.rectTransform, 200, 470, 620, 520);
            // 전투 배경: 밤 숲 (땅이 y=484에서 시작, 화면 위쪽 끝까지 밤하늘)
            var ft = Gfx.Rect("FightBg", stage); Gfx.Stretch(ft); fightBg = ft.gameObject;
            Gfx.At(Gfx.Img("Sky", ft, DB.Hex("#11162b")).rectTransform, 200, -132, 480, 400);
            var forest = Gfx.PixImg("Forest", ft, "bg_forest", 4); var fsz = forest.rectTransform.sizeDelta;
            Gfx.At(forest.rectTransform, 200, 68 + fsz.y / 2, fsz.x, fsz.y);
            fightBg.SetActive(false);

            BuildForge(); BuildReveal(); BuildFight(); BuildHud();
            fxLayer = Gfx.Rect("FX", stage); Gfx.Stretch(fxLayer); SubCanvas(fxLayer);
            tipBox = Gfx.Panel("Tip", stage, DB.Hex("#2b1d22"), GOLD);
            tipTxt = Gfx.Txt("T", tipBox.transform, "", 15, INK); Gfx.Stretch(tipTxt.rectTransform);
            tipTxt.rectTransform.offsetMin = new Vector2(TipPadX, TipPadY); tipTxt.rectTransform.offsetMax = new Vector2(-TipPadX, -TipPadY);
            tipTxt.horizontalOverflow = HorizontalWrapMode.Wrap; tipTxt.lineSpacing = 1.3f;
            tipBox.gameObject.SetActive(false);

            var tap = Gfx.Img("Tap", play.transform, new Color(0, 0, 0, 0)); Gfx.Stretch(tap.rectTransform);
            tap.raycastTarget = true;
            tap.gameObject.AddComponent<TapCatcher>().onDown = () => { if (mode == Mode.Forge) Strike(); else if (mode == Mode.Fight) Parry(); };

            flashImg = Gfx.Img("Flash", play.transform, new Color(1, 1, 1, 0)); Gfx.Stretch(flashImg.rectTransform);
            var topLayer = Gfx.Rect("PlayTop", play.transform);
            topLayer.anchorMin = topLayer.anchorMax = new Vector2(0.5f, 0.5f); topLayer.sizeDelta = new Vector2(400, 760);
            var pb = Gfx.Btn("Pause", topLayer, "II", 16, PANEL, INK, OpenPause); Gfx.At((RectTransform)pb.transform, 372, 38, 42, 42);
            BuildPerk(topLayer);

            BuildMenu(); BuildSub(); BuildGacha(); BuildResult(); BuildPause(); BuildSettings();
        }

        Text T(string name, Transform p, string s, int size, Color c, float x, float y, float w, float h, TextAnchor a = TextAnchor.MiddleCenter, bool shadow = false)
        {
            var t = Gfx.Txt(name, p, s, size, c, a); Gfx.At(t.rectTransform, x, y, w, h);
            if (shadow) Gfx.PixShadow(t);
            return t;
        }

        // ---------- 대장간 ↔ 전투 장면 바꾸기 ----------
        GameObject forgeBg, fightBg; readonly GameObject[] chipGO = new GameObject[4];
        void SetScene(bool fight)
        {
            forgeBg.SetActive(!fight); fightBg.SetActive(fight);
            foreach (var c in chipGO) c.SetActive(!fight);   // 전투 중엔 아래쪽 영웅 카드로 보여줌
        }

        // ---------- 튜토리얼 말풍선 ----------
        Image tipBox; Text tipTxt; bool tipPause;
        const float TipPadX = 12, TipPadY = 8;
        bool Tutorial => !save.tutForge;
        /// fromTop이면 y가 칸의 위쪽 끝 (글이 길어져도 위로 안 자람)
        void Tip(string text, float y, float h = 64, bool fromTop = false)
        {
            const float w = 348;
            text = L.T(text); tipTxt.text = text;
            // 글이 길면 칸을 키워서 밖으로 안 튀어나오게
            var gs = tipTxt.GetGenerationSettings(new Vector2(w - TipPadX * 2, 0));
            float need = tipTxt.cachedTextGeneratorForLayout.GetPreferredHeight(text, gs) / tipTxt.pixelsPerUnit + TipPadY * 2 + 4;
            float th = Mathf.Ceil(Mathf.Max(h, need));
            Gfx.At(tipBox.rectTransform, 200, fromTop ? y + Mathf.Ceil(th / 2) : y, w, th);
            tipBox.gameObject.SetActive(true); tipBox.transform.SetAsLastSibling();
        }
        void HideTip() { tipBox.gameObject.SetActive(false); tipPause = false; }

        void BuildHud()
        {
            waveTxt = T("Wave", stage, "", 20, INK, 118, 38, 200, 30, TextAnchor.MiddleLeft, true);
            goldTxt = T("Gold", stage, "", 20, GOLD, 208, 38, 200, 30, TextAnchor.MiddleRight, true);
            var hudCoin = Gfx.PixImg("Coin", stage, "coin", 3); Gfx.At(hudCoin.rectTransform, 325, 38, 27, 27);
            var hpBg = Gfx.Frame("HpBg", stage, DARK, "frame_flat"); Gfx.At(hpBg.rectTransform, 200, 70, 364, 26);
            var f = Gfx.Img("HpFill", hpBg.transform, DB.Hex("#e8425a")); hpFill = f.rectTransform;
            hpFill.anchorMin = Vector2.zero; hpFill.anchorMax = Vector2.one; hpFill.offsetMin = new Vector2(3, 3); hpFill.offsetMax = new Vector2(-3, -3);
            var sf = Gfx.Img("Shield", hpBg.transform, new Color(0.62f, 0.85f, 1f, 0.75f)); shieldFill = sf.rectTransform;
            shieldFill.anchorMin = Vector2.zero; shieldFill.anchorMax = new Vector2(0, 1); shieldFill.offsetMin = new Vector2(3, 3); shieldFill.offsetMax = new Vector2(-3, -20);
            hpTxt = T("HpTxt", stage, "", 16, INK, 200, 72, 356, 22, TextAnchor.MiddleCenter, true); hpTxt.supportRichText = true;
            // 파티 무기 칩 4개
            for (int c = 0; c < 4; c++)
            {
                var chip = Gfx.Panel("Chip" + c, stage, PANEL, DB.ClsCol[c]); Gfx.At(chip.rectTransform, 62 + c * 92, 134, 86, 36); chipGO[c] = chip.gameObject;
                chipIcons[c] = Gfx.PixImg("I", chip.transform, "w_old", 2); Gfx.At(chipIcons[c].rectTransform, 22, 18, 32, 32);
                chipTxt[c] = T("T", chip.transform, "", 16, DB.ClsCol[c], 60, 18, 50, 24, TextAnchor.MiddleCenter, true);
                pendTxt[c] = T("Pend", stage, "", 16, GOLD, 62 + c * 92, 106, 86, 20, TextAnchor.MiddleCenter, true);
            }
        }

        void BuildForge()
        {
            forgeG = Gfx.Rect("Forge", stage).gameObject; Gfx.Stretch((RectTransform)forgeG.transform);
            var t = forgeG.transform;
            var anvil = Gfx.PixImg("Anvil", t, "anvil", 4);
            var asz = anvil.rectTransform.sizeDelta; Gfx.At(anvil.rectTransform, 191, 403 + asz.y / 2, asz.x, asz.y);
            barGlow = Gfx.Img("BarGlow", t, Color.clear, Gfx.Glow);
            bar = Gfx.Img("Bar", t, Color.white);
            barHi = Gfx.Img("BarHi", bar.transform, new Color(1, 1, 1, 0.45f));
            barHi.rectTransform.anchorMin = new Vector2(0, 1); barHi.rectTransform.anchorMax = new Vector2(1, 1); barHi.rectTransform.pivot = new Vector2(0.5f, 1);
            barHi.rectTransform.sizeDelta = new Vector2(-12, 4); barHi.rectTransform.anchoredPosition = Vector2.zero;
            hammer = Gfx.PixImg("Hammer", t, "hammer", 4);
            nextTxt = T("Next", t, "", 13, RED, 200, 172, 400, 20, TextAnchor.MiddleCenter, true);

            var g = Gfx.Frame("Gauge", t, DARK, "frame_flat"); Gfx.At(g.rectTransform, 200, 615, 326, 34);
            for (int c = 0; c < 4; c++)
            {
                zoneImgs[c] = Gfx.Img("Zone" + c, t, Color.Lerp(DB.ClsCol[c], Color.black, 0.35f));
                perfImgs[c] = Gfx.Img("Perf" + c, t, Color.Lerp(DB.ClsCol[c], Color.white, 0.45f));
                zoneHeads[c] = Gfx.PixImg("Head" + c, t, "head_" + DB.ClsSprite[c], 4);   // 모루·망치랑 같은 도트 크기(×4)
                needMarks[c] = T("Need" + c, t, "!", 22, GOLD, 0, 0, 30, 26); Gfx.PixShadow(needMarks[c], 2);
            }
            cursorImg = Gfx.Frame("Cursor", t, Color.white, "frame_flat", 1);
            for (int i = 0; i < 8; i++) { markImgs[i] = Gfx.Frame("Mark" + i, t, DARK, "frame_flat", 1); Gfx.At(markImgs[i].rectTransform, 200 + (i - 2) * 34, 664, 22, 22); }
            msgTxt = T("Msg", t, "", 50, GOLD, 200, 212, 400, 70); Gfx.PixShadow(msgTxt, 4);
            hintTxt = T("Hint", t, "", 16, INK, 200, 718, 400, 30, TextAnchor.MiddleCenter, true);
        }

        void BuildReveal()
        {
            revealG = Gfx.Rect("Reveal", stage).gameObject; Gfx.Stretch((RectTransform)revealG.transform);
            revealCard = Gfx.Rect("Card", revealG.transform); Gfx.At(revealCard, 200, 390, 268, 300);
            revealBorder = Gfx.Frame("Border", revealCard, GOLD, "frame_flat"); Gfx.Stretch(revealBorder.rectTransform);
            var inner = Gfx.Frame("Inner", revealCard, PANEL); Gfx.Stretch(inner.rectTransform);
            inner.rectTransform.offsetMin = new Vector2(6, 6); inner.rectTransform.offsetMax = new Vector2(-6, -6);
            gradeTxt = T("Grade", revealCard, "", 64, GOLD, 134, 62, 260, 80); Gfx.PixShadow(gradeTxt, 4);
            for (int c = 0; c < 4; c++)
            {
                float x = 134 + (c - 1.5f) * 62;
                T("Cls" + c, revealCard, DB.ClsN[c], 12, DB.ClsCol[c], x, 112, 62, 18);
                revIcons[c] = Gfx.PixImg("W" + c, revealCard, "w_old", 3); Gfx.At(revIcons[c].rectTransform, x, 148, 48, 48);
                revTxt[c] = T("E" + c, revealCard, "", 20, INK, x, 196, 62, 44, TextAnchor.MiddleCenter, true);
            }
            enhTxt = T("Enh", revealCard, "", 18, INK, 134, 238, 260, 26, TextAnchor.MiddleCenter, true);
            enhSub = T("EnhSub", revealCard, "", 12, GOLD, 134, 270, 260, 34);
        }

        void BuildFight()
        {
            fightG = Gfx.Rect("Fight", stage).gameObject; Gfx.Stretch((RectTransform)fightG.transform);
            var t = fightG.transform;
            dome = Gfx.Img("Dome", t, new Color(0.6f, 0.85f, 1f, 0), Gfx.Glow); Gfx.At(dome.rectTransform, 74, 478, 210, 150); dome.raycastTarget = false;
            BuildCards(t);
            for (int c = 1; c < 4; c++) MakeMate(t, c);   // 뒤에 선 순서대로
            heroRT = Gfx.Rect("Hero", t); Gfx.At(heroRT, 124, 520, 1, 1);
            heroImg = Gfx.PixImg("HeroImg", heroRT, "hero", 3);
            heroImg.rectTransform.anchoredPosition = new Vector2(0, heroImg.rectTransform.sizeDelta.y / 2);
            heroWeapon = Gfx.PixImg("Weapon", heroRT, "w_old", 3); heroWeapon.rectTransform.pivot = new Vector2(0.18f, 0.18f);
            bossImg = Gfx.PixImg("Boss", t, "boss_slime", 8);
            var monLayer = Gfx.Rect("Mons", t); Gfx.Stretch(monLayer); var barLayer = Gfx.Rect("Bars", t); Gfx.Stretch(barLayer);   // 체력바는 모든 몬스터 위에
            for (int i = 0; i < 12; i++)
            {
                var v = new MonVis();
                v.rt = Gfx.Rect("Slime" + i, monLayer); Gfx.At(v.rt, 0, 0, 1, 1);
                v.img = Gfx.PixImg("Body", v.rt, "slime", 4);
                v.hpBg = Gfx.Img("HpBg", barLayer, INKK).rectTransform; Gfx.At(v.hpBg, 0, 0, 32, 8); v.hpBg.gameObject.SetActive(false);
                v.hpFill = Gfx.Img("HpFill", v.hpBg, DB.Hex("#7fd18b")).rectTransform;
                v.hpFill.anchorMin = Vector2.zero; v.hpFill.anchorMax = Vector2.one; v.hpFill.offsetMin = new Vector2(2, 2); v.hpFill.offsetMax = new Vector2(-2, -2);
                v.rt.gameObject.SetActive(false);
                monVis.Add(v);
            }
            // 보스 이름·체력
            bossName = T("BossName", t, "", 17, INK, 200, 122, 400, 24, TextAnchor.MiddleCenter, true);
            var bb = Gfx.Frame("BossHpBg", t, DARK, "frame_flat"); Gfx.At(bb.rectTransform, 200, 146, 330, 20); bossHpBg = bb.rectTransform;
            var bf = Gfx.Img("BossHpFill", bb.transform, DB.Hex("#ff4a6a")); bossHpFill = bf.rectTransform;
            bossHpFill.anchorMin = Vector2.zero; bossHpFill.anchorMax = Vector2.one; bossHpFill.offsetMin = new Vector2(3, 3); bossHpFill.offsetMax = new Vector2(-3, -3);
            bangTxt = T("Bang", t, "!", 64, DB.Hex("#ff4a4a"), 0, 0, 80, 80); Gfx.PixShadow(bangTxt, 4);
            promptTxt = T("Prompt", t, "지금 탭해서 막기!", 24, GOLD, 200, 300, 400, 40); Gfx.PixShadow(promptTxt);
            for (int i = 0; i < 3; i++) stunStars[i] = T("Star" + i, t, "★", 18, GOLD, 0, 0, 30, 30);
            endTxt = T("End", t, "", 40, GOLD, 200, 300, 400, 60); Gfx.PixShadow(endTxt, 4);
        }

        // ---------- 강화 선택 (보스 뒤 / 웨이브 2 뒤) ----------
        GameObject perkG; RectTransform perkRow; readonly List<Button> perkCards = new List<Button>(); Text perkTitle, perkSub;
        void BuildPerk(RectTransform layer)
        {
            perkG = Gfx.Rect("Perk", layer).gameObject; Gfx.Stretch((RectTransform)perkG.transform);
            var dim = Gfx.Img("Dim", perkG.transform, new Color(0.05f, 0.02f, 0.04f, 0.88f)); Gfx.At(dim.rectTransform, 200, 380, 1200, 1800);   // 화면 끝까지 덮게 넉넉히
            dim.raycastTarget = true; perkG.transform.SetAsFirstSibling();
            perkTitle = T("Title", perkG.transform, "강화를 골라!", 30, GOLD, 200, 200, 400, 44); Gfx.PixShadow(perkTitle, 3);
            perkSub = T("Sub", perkG.transform, "이번 판 동안 계속 유지돼", 14, SUB, 200, 236, 400, 22);
            perkG.SetActive(false);
            perkRow = Gfx.Rect("PerkRow", stage); Gfx.At(perkRow, 200, 94, 400, 22);
        }

        void ShowPerks()
        {
            mode = Mode.Perk; forgeG.SetActive(false); revealG.SetActive(false); fightG.SetActive(false); SetScene(false); HideTip();
            foreach (var b in perkCards) Destroy(b.gameObject); perkCards.Clear();
            var offer = Perks.Offer(run.perks);
            if (offer.Count == 0) { StartForge(); return; }
            perkTitle.text = L.T(fightBoss ? "보스 격파! 강화를 골라" : "강화를 골라!");
            perkG.SetActive(true); Sfx.Play("ticket");
            for (int i = 0; i < offer.Count; i++)
            {
                var pd = offer[i]; int lv = P(pd.id);
                var b = Gfx.Btn("Card" + i, perkG.transform, "", 14, PANEL, INK, () => PickPerk(pd), pd.col);
                var r = (RectTransform)b.transform; Gfx.At(r, 200, 330 + i * 124, 352, 108);
                var ib = Gfx.Img("IconBg", r, DARK); Gfx.At(ib.rectTransform, 56, 54, 72, 72);
                var ic = Gfx.Img("Icon", ib.transform, Color.white, Gfx.Pix(pd.icon)); ic.preserveAspect = true;
                ic.rectTransform.anchorMin = Vector2.zero; ic.rectTransform.anchorMax = Vector2.one; ic.rectTransform.offsetMin = new Vector2(8, 8); ic.rectTransform.offsetMax = new Vector2(-8, -8);
                string lvs = pd.max == 1 ? "" : lv == 0 ? L.T("  <size=12><color=#7fd18b>새로!</color></size>") : "  <size=12><color=#c9b3a8>Lv." + lv + " → " + (lv + 1) + "</color></size>";
                var nt = Gfx.Txt("N", r, "<color=" + Gfx.Col(pd.col) + ">" + pd.n + "</color>" + lvs, 19, INK, TextAnchor.MiddleLeft); Gfx.At(nt.rectTransform, 229, 34, 238, 28);
                var dt = Gfx.Txt("D", r, pd.d, 13, INK, TextAnchor.UpperLeft); Gfx.At(dt.rectTransform, 229, 70, 238, 40);
                dt.horizontalOverflow = HorizontalWrapMode.Wrap; dt.lineSpacing = 1.2f;
                perkCards.Add(b);
                StartCoroutine(PopIn(r, 0.08f + i * 0.1f, -1));
            }
        }

        void PickPerk(PerkDef pd)
        {
            if (mode != Mode.Perk) return;
            run.perks[pd.id] = P(pd.id) + 1;
            if (pd.id == "armor") run.hp += DB.HeroMax(save) * 0.25f;
            run.hp = Mathf.Min(run.hp, HeroMax());
            Sfx.Play("upgrade"); Haptics.Impact(Haptics.Medium);
            perkG.SetActive(false); RefreshPerkRow();
            StartForge();
        }

        void RefreshPerkRow()
        {
            Clear(perkRow);
            if (run == null) return;
            int i = 0; const float w = 24;
            foreach (var kv in run.perks)
            {
                var pd = Perks.Get(kv.Key); if (pd == null) continue;
                var bg = Gfx.Frame("P" + i, perkRow, pd.col, "frame_flat", 1); Gfx.At(bg.rectTransform, 371 - i * w, 11, 20, 20);
                var ic = Gfx.Img("I", bg.transform, Color.white, Gfx.Pix(pd.icon)); ic.preserveAspect = true;
                ic.rectTransform.anchorMin = Vector2.zero; ic.rectTransform.anchorMax = Vector2.one; ic.rectTransform.offsetMin = new Vector2(3, 3); ic.rectTransform.offsetMax = new Vector2(-3, -3);
                if (kv.Value > 1) { var lt = Gfx.Txt("L", bg.transform, kv.Value.ToString(), 10, INK); Gfx.At(lt.rectTransform, 18, 18, 14, 12); Gfx.PixShadow(lt, 1); }
                i++;
            }
        }

        void MakeMate(Transform t, int c)
        {
            partyRT[c] = Gfx.Rect("Mate" + c, t); Gfx.At(partyRT[c], MateX(c), 520, 1, 1);
            partyImg[c] = Gfx.PixImg("Img", partyRT[c], DB.ClsSprite[c], 2);
            partyImg[c].rectTransform.anchoredPosition = new Vector2(0, partyImg[c].rectTransform.sizeDelta.y / 2);
            partyWeap[c] = Gfx.PixImg("W", partyRT[c], "w_old", 2); partyWeap[c].rectTransform.pivot = new Vector2(0.18f, 0.18f);
        }
        static float MateX(int c) => c == 1 ? 54 : c == 2 ? 12 : 82;
        static float MateY(int c) => c == 1 ? 27 : c == 2 ? 9 : -6;   // 서로 안 가리게 앞뒤로 벌려 섬

        // ---------- 전투 중 아래쪽 영웅 카드 (얼굴, 무기, +강화, 공격 게이지) ----------
        readonly Image[] cardWeap = new Image[4], cardFill = new Image[4]; readonly Text[] cardEn = new Text[4]; readonly float[] cdMax = new float[4], cdPrev = new float[4];
        void BuildCards(Transform t)
        {
            for (int c = 0; c < 4; c++)
            {
                var p = Gfx.Panel("HeroCard" + c, t, PANEL, DB.ClsCol[c]); Gfx.At(p.rectTransform, 53 + c * 98, 679, 92, 118);
                var hd = Gfx.PixImg("Head", p.transform, "head_" + DB.ClsSprite[c], 3); var hs = hd.rectTransform.sizeDelta; Gfx.At(hd.rectTransform, 27, 32, hs.x, hs.y);
                cardWeap[c] = Gfx.PixImg("W", p.transform, "w_old", 2); Gfx.At(cardWeap[c].rectTransform, 65, 32, 32, 32);
                T("N", p.transform, DB.ClsN[c], 12, INK, 46, 62, 84, 16, TextAnchor.MiddleCenter, true);
                cardEn[c] = T("E", p.transform, "", 16, DB.ClsCol[c], 46, 81, 84, 20, TextAnchor.MiddleCenter, true);
                var g = Gfx.Img("CdBg", p.transform, INKK); Gfx.At(g.rectTransform, 46, 101, 72, 10);
                cardFill[c] = Gfx.Img("Cd", g.transform, DB.ClsCol[c]); var fr = cardFill[c].rectTransform;
                fr.anchorMin = Vector2.zero; fr.anchorMax = Vector2.one; fr.offsetMin = new Vector2(2, 2); fr.offsetMax = new Vector2(-2, -2);
            }
        }
        void DrawCards()
        {
            for (int c = 0; c < 4; c++)
            {
                float cd = c == 0 ? heroCd : c == 1 ? arcCd : c == 2 ? healCd : flagCd;
                if (cd > cdPrev[c]) cdMax[c] = cd; cdPrev[c] = cd;
                bool stun = c == 2 && healStun > 0;
                float k = stun ? 1 : cdMax[c] <= 0.31f ? 1 : 1 - Mathf.Clamp01(cd / cdMax[c]);   // 0.3초짜리는 할 일이 없어 기다리는 중
                cardFill[c].rectTransform.anchorMax = new Vector2(Mathf.Round(k * 34) / 34, 1);
                cardFill[c].color = stun ? DB.Hex("#6a5a66") : DB.ClsCol[c];
            }
        }

        void BuildGacha()
        {
            gachaScr = Gfx.Img("Gacha", canvasRT, new Color(BG.r, BG.g, BG.b, 0.98f)).gameObject;
            Gfx.Stretch((RectTransform)gachaScr.transform); gachaScr.GetComponent<Image>().raycastTarget = true;
            var title = Gfx.Txt("Title", gachaScr.transform, "뽑기 결과", 30, FIRE); Gfx.PixShadow(title);
            title.rectTransform.anchorMin = title.rectTransform.anchorMax = new Vector2(0.5f, 1); title.rectTransform.anchoredPosition = new Vector2(0, -90); title.rectTransform.sizeDelta = new Vector2(400, 50);
            gachaGrid = Gfx.Rect("Grid", gachaScr.transform);
            gachaGrid.anchorMin = gachaGrid.anchorMax = new Vector2(0.5f, 0.5f); gachaGrid.sizeDelta = new Vector2(380, 300);
            var gl = gachaGrid.gameObject.AddComponent<GridLayoutGroup>(); gl.spacing = new Vector2(8, 8); gl.childAlignment = TextAnchor.MiddleCenter;
            gl.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            var ok = Gfx.Btn("Ok", gachaScr.transform, "확인", 22, FIRE, DB.Hex("#2b1307"), () => ShowSub("gacha"));
            var r = (RectTransform)ok.transform; r.anchorMin = r.anchorMax = new Vector2(0.5f, 0); r.anchoredPosition = new Vector2(0, 90); r.sizeDelta = new Vector2(320, 64);
            gachaScr.SetActive(false);
        }

        void BuildResult()
        {
            resultScr = Gfx.Img("Result", canvasRT, new Color(BG.r, BG.g, BG.b, 0.95f)).gameObject;
            Gfx.Stretch((RectTransform)resultScr.transform); resultScr.GetComponent<Image>().raycastTarget = true;
            resTitle = Gfx.Txt("Title", resultScr.transform, "", 28, FIRE); Gfx.PixShadow(resTitle);
            resTitle.rectTransform.anchorMin = resTitle.rectTransform.anchorMax = new Vector2(0.5f, 0.5f); resTitle.rectTransform.anchoredPosition = new Vector2(0, 160); resTitle.rectTransform.sizeDelta = new Vector2(380, 50);
            resBody = Gfx.Txt("Body", resultScr.transform, "", 18, INK);
            resBody.horizontalOverflow = HorizontalWrapMode.Wrap; resBody.lineSpacing = 1.4f;
            resBody.rectTransform.anchorMin = resBody.rectTransform.anchorMax = new Vector2(0.5f, 0.5f); resBody.rectTransform.anchoredPosition = new Vector2(0, 30); resBody.rectTransform.sizeDelta = new Vector2(360, 200);
            resAd = Gfx.Btn("Ad", resultScr.transform, "", 16, DB.Hex("#3a2814"), INK, () =>
            {
                int add = resGold;
                Ads.Show(Ads.Slot.Gold2x, () => { save.gold += add; save.Store(); }, got =>
                {
                    resAd.interactable = false;
                    resAd.GetComponentInChildren<Text>().text = got ? L.F("<color=#ffcf4a>+{0} 골드 더 받음!</color>", add) : L.T("광고를 끝까지 봐야 받을 수 있어요");
                });
            }, GOLD);
            var ra = (RectTransform)resAd.transform; ra.anchorMin = ra.anchorMax = new Vector2(0.5f, 0.5f); ra.anchoredPosition = new Vector2(0, -116); ra.sizeDelta = new Vector2(320, 52);
            var b = Gfx.Btn("Back", resultScr.transform, "메뉴로", 22, FIRE, DB.Hex("#2b1307"), () => ShowMenu(false));
            var r = (RectTransform)b.transform; r.anchorMin = r.anchorMax = new Vector2(0.5f, 0.5f); r.anchoredPosition = new Vector2(0, -186); r.sizeDelta = new Vector2(320, 64);
            resultScr.SetActive(false);
        }

        // 캔버스 논리 너비 (Screen 값은 에디터에서 틀릴 수 있어서 캔버스 크기를 직접 잼)
        float CanvasW()
        {
            float w = canvasRT != null ? canvasRT.rect.width : 0;
            return w > 10 ? w : Screen.width / Mathf.Min(Screen.width / 400f, Screen.height / 760f);
        }

        static void Clear(Transform t)
        {
            var list = new List<GameObject>();
            foreach (Transform c in t) list.Add(c.gameObject);
            foreach (var g in list) { g.transform.SetParent(null, false); Destroy(g); }
        }

        void Show(GameObject scr)
        {
            menuScr.SetActive(scr == menuScr); subScr.SetActive(scr == subScr); gachaScr.SetActive(scr == gachaScr); resultScr.SetActive(scr == resultScr);
            settingsScr.SetActive(false);
            if (scr != null && scr != menuScr) StartCoroutine(FadeIn(scr));
        }

        IEnumerator FadeIn(GameObject scr)
        {
            var cg = scr.GetComponent<CanvasGroup>(); if (cg == null) cg = scr.AddComponent<CanvasGroup>();
            for (float t = 0; t < 0.18f; t += Time.unscaledDeltaTime) { cg.alpha = t / 0.18f; yield return null; }
            cg.alpha = 1;
        }

        /// 카드들이 차례로 살짝 튀어오르며 등장
        IEnumerator Rise(RectTransform r, float delay)
        {
            var cg = r.GetComponent<CanvasGroup>(); if (cg == null) cg = r.gameObject.AddComponent<CanvasGroup>();
            cg.alpha = 0; r.localScale = new Vector3(0.94f, 0.94f, 1);
            for (float t = -delay; t < 0.2f; t += Time.unscaledDeltaTime)
            {
                if (r == null) yield break;
                if (t >= 0) { float k = t / 0.2f, e = 1 - (1 - k) * (1 - k); cg.alpha = e; float sc = 0.94f + 0.06f * e + Mathf.Sin(k * Mathf.PI) * 0.03f; r.localScale = new Vector3(sc, sc, 1); }
                yield return null;
            }
            if (r == null) yield break;
            cg.alpha = 1; r.localScale = Vector3.one;
        }

        // =====================================================================
        // 메인 메뉴 (+ 시작할 때 로고 인트로)
        // =====================================================================
        GameObject menuScr, subScr, settingsScr, introBlocker;
        RectTransform menuStage, menuFx, topBar, bottomGrp, subContent;
        Text[] logoLetters = new Text[3];
        Text logoSmall, chipGold, chipTicket, cardName, cardSub, footerTxt, badgeTxt, sndTxt, hapTxt, musTxt, langTxt;
        Image menuHammer, menuBar, menuFlash, menuDark, menuGlow, cardIcon, badge;
        CanvasGroup topCg, bottomCg, smallCg;
        float menuHammerT, menuIdle = 2.5f, menuRaise = 1; bool introPlaying, introSkip;
        float[] LetterX = { 130, 200, 270 };
        const float LetterY = 150, AnvilTop = 356;

        void BuildMenu()
        {
            menuScr = Gfx.Img("Menu", canvasRT, BG).gameObject; Gfx.Stretch((RectTransform)menuScr.transform);
            menuScr.GetComponent<Image>().raycastTarget = true;
            // 버튼 말고 빈 곳을 누르면 메뉴 망치로 쾅 (연타하면 음이 올라감)
            menuScr.AddComponent<TapCatcher>().onDown = MenuTap;
            menuStage = Gfx.Rect("MenuStage", menuScr.transform);
            menuStage.anchorMin = menuStage.anchorMax = new Vector2(0.5f, 0.5f); menuStage.sizeDelta = new Vector2(400, 760);
            var s = menuStage;

            // 대장간 장면
            Gfx.At(Gfx.Tiled("Wall", s, "tile_wall", 4).rectTransform, 200, 330, 440, 250);
            Gfx.At(Gfx.Tiled("Floor", s, "tile_floor", 4).rectTransform, 200, 470, 440, 30);
            Gfx.At(Gfx.Img("Edge", s, DB.Hex("#5a3824")).rectTransform, 200, 456, 440, 4);
            var fur = Gfx.PixImg("Furnace", s, "furnace", 4); var fs = fur.rectTransform.sizeDelta;
            Gfx.At(fur.rectTransform, 330, 456 - fs.y / 2, fs.x, fs.y);
            menuGlow = Gfx.Img("Glow", s, new Color(1, 0.47f, 0.16f, 0.35f), Gfx.Glow); Gfx.At(menuGlow.rectTransform, 200, 380, 520, 300);
            var anv = Gfx.PixImg("Anvil", s, "anvil", 4); var asz = anv.rectTransform.sizeDelta;
            Gfx.At(anv.rectTransform, 191, AnvilTop - 10 + asz.y / 2, asz.x, asz.y);
            menuBar = Gfx.Img("Bar", s, DB.Hex("#ffb35a")); Gfx.At(menuBar.rectTransform, 200, AnvilTop - 6, 130, 12);
            var hi = Gfx.Img("Hi", menuBar.transform, DB.Hex("#fff3a0"));
            hi.rectTransform.anchorMin = new Vector2(0, 1); hi.rectTransform.anchorMax = new Vector2(1, 1); hi.rectTransform.pivot = new Vector2(0.5f, 1); hi.rectTransform.sizeDelta = new Vector2(-10, 4);
            menuHammer = Gfx.PixImg("Hammer", s, "hammer", 4);
            menuFx = Gfx.Rect("MenuFX", s); Gfx.Stretch(menuFx); SubCanvas(menuFx);

            // 로고
            logoSmall = T("LogoSmall", s, L.LogoSmall, 22, GOLD, 200, 94, 300, 34, TextAnchor.MiddleCenter, true);
            smallCg = logoSmall.gameObject.AddComponent<CanvasGroup>();
            string[] ch = L.LogoBig; logoLetters = new Text[ch.Length]; LetterX = new float[ch.Length];
            for (int i = 0; i < ch.Length; i++) LetterX[i] = 200 + (i - (ch.Length - 1) / 2f) * (ch.Length > 3 ? 54 : 70);
            for (int i = 0; i < ch.Length; i++)
            {
                var t = T("Logo" + i, s, ch[i], 64, FIRE, LetterX[i], LetterY, 90, 90);
                var sh1 = t.gameObject.AddComponent<Shadow>(); sh1.effectColor = DB.Hex("#8a3a10"); sh1.effectDistance = new Vector2(4, -4);
                var sh2 = t.gameObject.AddComponent<Shadow>(); sh2.effectColor = INKK; sh2.effectDistance = new Vector2(8, -8);
                logoLetters[i] = t;
            }

            // 상단 바
            topBar = Gfx.Rect("TopBar", s); Gfx.Stretch(topBar); topCg = topBar.gameObject.AddComponent<CanvasGroup>();
            var g1 = Gfx.Frame("GoldChip", topBar, PANEL); Gfx.At(g1.rectTransform, 66, 40, 108, 34);
            var chipCoin = Gfx.PixImg("Coin", g1.transform, "coin", 2); Gfx.At(chipCoin.rectTransform, 20, 17, 18, 18);
            chipGold = Gfx.Txt("T", g1.transform, "", 14, GOLD); Gfx.Stretch(chipGold.rectTransform);
            chipGold.rectTransform.offsetMin = new Vector2(22, 0);
            var g2 = Gfx.Frame("TicketChip", topBar, PANEL); Gfx.At(g2.rectTransform, 182, 40, 108, 34);
            chipTicket = Gfx.Txt("T", g2.transform, "", 14, INK); Gfx.Stretch(chipTicket.rectTransform);
            var gear = Gfx.Btn("Gear", topBar, "", 12, PANEL, INK, OpenSettings); Gfx.At((RectTransform)gear.transform, 364, 40, 48, 48);
            Gfx.PixImg("Icon", gear.transform, "gear", 3);
            // 순위 (Apple Game Center)
            var trophy = Gfx.Btn("Rank", topBar, "", 12, PANEL, INK, () =>
                Rank.Show(_ => Popup("순위", Application.isEditor ? "순위표는 폰에서만 열려요." : "Game Center에 로그인해야 순위를 볼 수 있어요.\n설정 앱 → Game Center에서 로그인해 주세요.")));
            Gfx.At((RectTransform)trophy.transform, 308, 40, 48, 48);
            Gfx.PixImg("Icon", trophy.transform, "trophy", 3);

            // 아래쪽 (무기 카드, 출정, 버튼 3개)
            bottomGrp = Gfx.Rect("Bottom", s); Gfx.Stretch(bottomGrp); bottomCg = bottomGrp.gameObject.AddComponent<CanvasGroup>();
            var card = Gfx.Btn("Card", bottomGrp, "", 12, PANEL, INK, () => ShowSub("armory")); var cr = (RectTransform)card.transform;
            Gfx.At(cr, 200, 506, 364, 70);
            for (int c = 0; c < 4; c++)
            {
                var slot = Gfx.Frame("Slot" + c, cr, Color.Lerp(DB.ClsCol[c], DB.Hex("#1a1016"), 0.75f), "frame_flat"); Gfx.At(slot.rectTransform, 36 + c * 54, 35, 48, 48);
                cardIcons[c] = Gfx.PixImg("Icon", slot.transform, "w_old", 2);
            }
            cardName = T("Name", cr, "", 16, INK, 302, 24, 110, 22, TextAnchor.MiddleLeft, true);
            cardSub = T("Sub", cr, "", 11, SUB, 302, 46, 110, 18, TextAnchor.MiddleLeft);
            var go = Gfx.Btn("Go", bottomGrp, "", 28, FIRE, DB.Hex("#2b1307"), StartRun); Gfx.At((RectTransform)go.transform, 200, 584, 364, 66);
            // "출정!"은 폰트 대신 직접 그린 도트 글자 (획 굵기를 글자마다 똑같이 2칸으로)
            if (L.Cur == L.Lang.Ko)
            {
                var goTxt = Gfx.PixImg("GoText", go.transform, "txt_go", 2); var gtr = goTxt.rectTransform;
                gtr.anchorMin = gtr.anchorMax = gtr.pivot = new Vector2(0.5f, 0.5f); gtr.anchoredPosition = new Vector2(0, 1);
            }
            else go.GetComponentInChildren<Text>().text = L.T("출정!");
            MenuButton("Armory", "w_old", "무기고", 76, () => ShowSub("armory"), PANEL, null);
            var gb = MenuButton("Gacha", "chest", "뽑기", 200, () => ShowSub("gacha"), SELBG, null); Gfx.SelMark(gb);
            MenuButton("Forge", "w_maul", "대장간", 324, () => ShowSub("forge"), PANEL, null);
            badge = Gfx.Frame("Badge", gb, DB.Hex("#e8425a"), "frame_flat", 1); Gfx.At(badge.rectTransform, 108, 4, 26, 26);
            badgeTxt = Gfx.Txt("N", badge.transform, "", 12, Color.white); Gfx.Stretch(badgeTxt.rectTransform);
            footerTxt = T("Footer", bottomGrp, "", 12, DB.Hex("#8a7480"), 200, 744, 400, 20);

            menuDark = Gfx.Img("Dark", menuScr.transform, Color.black); Gfx.Stretch(menuDark.rectTransform);
            menuFlash = Gfx.Img("Flash", menuScr.transform, new Color(1, 1, 1, 0)); Gfx.Stretch(menuFlash.rectTransform);
            var blk = Gfx.Img("IntroTap", menuScr.transform, new Color(0, 0, 0, 0)); Gfx.Stretch(blk.rectTransform);
            blk.raycastTarget = true; blk.gameObject.AddComponent<TapCatcher>().onDown = () => introSkip = true;
            introBlocker = blk.gameObject; introBlocker.SetActive(false);
        }

        RectTransform MenuButton(string name, string icon, string label, float x, System.Action onClick, Color bg, Color? border)
        {
            var b = Gfx.Btn(name, bottomGrp, "", 12, bg, INK, onClick, border); var r = (RectTransform)b.transform;
            Gfx.At(r, x, 676, 112, 96);
            var ic = Gfx.PixImg("Icon", r, icon, 3); Gfx.At(ic.rectTransform, 56, 40, ic.rectTransform.sizeDelta.x, ic.rectTransform.sizeDelta.y);
            T("Label", r, label, 15, INK, 56, 80, 112, 22, TextAnchor.MiddleCenter, true);
            return r;
        }

        void RefreshMenu()
        {
            chipGold.text = Mathf.RoundToInt(shownGold < 0 ? save.gold : shownGold).ToString();
            chipTicket.text = L.F("뽑기권 {0}", save.tickets);
            for (int c = 0; c < 4; c++) Gfx.SetPix(cardIcons[c], "w_" + DB.W(save.Sel(c)).id, 2);
            cardName.text = L.T("내 파티"); cardName.color = INK;
            cardSub.text = L.T("무기 바꾸기 ▸");
            badge.gameObject.SetActive(save.tickets > 0); badgeTxt.text = save.tickets.ToString();
            footerTxt.text = save.best > 0 ? L.F("최고 웨이브 {0}", save.best) + (save.totalBosses > 0 ? L.F(" · 보스 {0}마리 처치", save.totalBosses) : "") : L.T("망치를 들어라!");
        }

        void ShowMenu(bool intro)
        {
            mode = Mode.Home; play.SetActive(false);
            Show(menuScr); RefreshMenu(); Sfx.Music("bgm_menu");
            if (intro) StartCoroutine(Intro()); else FinishIntro();
        }

        // ----- 메뉴 망치: 가끔 쾅 -----
        void MenuSlam(bool big)
        {
            menuHammerT = 0.26f; menuRaise = 1;
            int n = big ? 46 : 12;
            for (int k = 0; k < n; k++)
            {
                float a = -Mathf.PI * Random.value, v = 100 + Random.value * (big ? 480 : 220);
                Spark(200, AnvilTop - 10, Mathf.Cos(a) * v, Mathf.Sin(a) * v, 0.5f + Random.value * 0.4f, Random.value < 0.5f ? DB.Hex("#fff3a0") : DB.Hex("#ffb35a"), Random.value < 0.5f ? 4 : 6, false, true, menuFx);
            }
            if (big) { shake = 18; flash = 0.8f; sfx.Clang(2); Haptics.Impact(Haptics.Heavy); }
            else Sfx.Play("strike_good_" + Random.Range(0, 3), 0.15f, 0.06f);
        }

        float menuTapT; int menuCombo;
        void MenuTap()
        {
            if (introPlaying || menuHammerT > 0.18f) return;
            menuCombo = Time.unscaledTime - menuTapT < 0.9f ? menuCombo + 1 : 1; menuTapT = Time.unscaledTime;
            menuHammerT = 0.26f; menuRaise = 1; menuIdle = 3f;
            int n = 18 + Mathf.Min(menuCombo, 8) * 4;
            for (int k = 0; k < n; k++)
            {
                float a = -Mathf.PI * Random.value, v = 100 + Random.value * (220 + menuCombo * 30);
                Spark(200, AnvilTop - 10, Mathf.Cos(a) * v, Mathf.Sin(a) * v, 0.5f + Random.value * 0.4f, Random.value < 0.5f ? DB.Hex("#fff3a0") : DB.Hex("#ffb35a"), Random.value < 0.5f ? 4 : 6, false, true, menuFx);
            }
            shake = 6 + Mathf.Min(menuCombo, 6) * 2; flash = 0.25f;
            sfx.Clang(2, menuCombo);
            Haptics.Impact(menuCombo >= 5 ? Haptics.Heavy : Haptics.Medium, 0.8f);
        }

        void MenuUpdate(float dt)
        {
            if (!introPlaying)
            {
                menuIdle -= dt;
                if (menuIdle <= 0) { menuIdle = 2.6f; MenuSlam(false); }
            }
            menuHammerT = Mathf.Max(0, menuHammerT - dt);
            PoseHammer(menuHammer, menuHammerT > 0 ? 0.26f - menuHammerT : -1, AnvilTop - 12, 45 * menuRaise, 190);
            menuBar.color = Color.Lerp(DB.Hex("#ffb35a"), Color.white, menuHammerT > 0.2f ? 0.6f : 0);
            float fl = Mathf.Floor(Time.unscaledTime * 8) % 3;
            menuGlow.color = new Color(1, 0.47f, 0.16f, 0.3f + 0.05f * fl);
            menuStage.anchoredPosition = shake > 0 ? new Vector2(Mathf.Round((Random.value - 0.5f) * shake / 3) * 3, Mathf.Round((Random.value - 0.5f) * shake / 3) * 3) : Vector2.zero;
            menuFlash.color = new Color(1, 0.94f, 0.78f, flash * 0.6f);
        }

        // ----- 인트로: 쾅 → 대·장·간 → 망치 한 방 → 버튼 -----
        IEnumerator Wait(float sec) { for (float t = 0; t < sec && !introSkip; t += Time.unscaledDeltaTime) yield return null; }

        IEnumerator Intro()
        {
            introPlaying = true; introSkip = false; introBlocker.SetActive(true);
            topCg.alpha = 0; bottomCg.alpha = 0; smallCg.alpha = 0;
            foreach (var l in logoLetters) l.gameObject.SetActive(false);
            menuDark.color = Color.black; menuDark.gameObject.SetActive(true);
            menuRaise = 1.8f; menuHammerT = 0;

            // 어둠 속 화로 불빛이 살짝 보이다가
            for (float t = 0; t < 0.5f && !introSkip; t += Time.unscaledDeltaTime) { menuDark.color = new Color(0, 0, 0, 1 - 0.45f * t / 0.5f); yield return null; }
            if (introSkip) { FinishIntro(); yield break; }

            // 쾅!
            MenuSlam(true); menuRaise = 1.8f;
            menuDark.color = new Color(0, 0, 0, 0);
            yield return Wait(0.45f);
            if (introSkip) { FinishIntro(); yield break; }

            // 대 · 장 · 간 한 글자씩 떨어져 박힘
            for (int i = 0; i < logoLetters.Length; i++)
            {
                var l = logoLetters[i]; l.gameObject.SetActive(true);
                for (float t = 0; t < 0.14f && !introSkip; t += Time.unscaledDeltaTime)
                {
                    float k = t / 0.14f;
                    Gfx.At(l.rectTransform, LetterX[i], LetterY - 260 * (1 - k * k), 90, 90);
                    l.rectTransform.localScale = new Vector3(0.85f, 1.2f, 1);
                    yield return null;
                }
                if (introSkip) { FinishIntro(); yield break; }
                Gfx.At(l.rectTransform, LetterX[i], LetterY, 90, 90);
                shake = 8; Sfx.Play("thud", 0.9f); Sfx.Play("strike_good_" + (i % 3), 0.35f, 0); Haptics.Impact(Haptics.Medium, 0.8f);
                for (int k = 0; k < 8; k++) Spark(LetterX[i] + (Random.value - 0.5f) * 60, LetterY + 32, (Random.value - 0.5f) * 160, -Random.value * 120, 0.4f, new Color(0.9f, 0.8f, 0.7f, 0.8f), 4, false, true, menuFx);
                for (float t = 0; t < 0.12f && !introSkip; t += Time.unscaledDeltaTime)
                {
                    float k = t / 0.12f;
                    l.rectTransform.localScale = Vector3.Lerp(new Vector3(1.3f, 0.7f, 1), Vector3.one, k);
                    yield return null;
                }
                l.rectTransform.localScale = Vector3.one;
                yield return Wait(0.06f);
                if (introSkip) { FinishIntro(); yield break; }
            }

            // 망치 한 방 (톡 튀어나옴)
            yield return Wait(0.1f);
            for (float t = 0; t < 0.28f && !introSkip; t += Time.unscaledDeltaTime)
            {
                float k = t / 0.28f, sc = k < 0.7f ? Mathf.Lerp(0, 1.2f, k / 0.7f) : Mathf.Lerp(1.2f, 1, (k - 0.7f) / 0.3f);
                smallCg.alpha = Mathf.Min(1, k * 3); logoSmall.rectTransform.localScale = new Vector3(sc, sc, 1);
                yield return null;
            }
            if (introSkip) { FinishIntro(); yield break; }
            Haptics.Impact(Haptics.Light); Sfx.Play("coin", 0.5f);

            // 버튼들 아래에서 올라옴
            for (float t = 0; t < 0.35f && !introSkip; t += Time.unscaledDeltaTime)
            {
                float k = t / 0.35f, e = 1 - (1 - k) * (1 - k);
                bottomCg.alpha = e; topCg.alpha = e;
                bottomGrp.anchoredPosition = new Vector2(0, -60 * (1 - e));
                yield return null;
            }
            FinishIntro();
        }

        void FinishIntro()
        {
            introPlaying = false; introSkip = false; introBlocker.SetActive(false);
            topCg.alpha = 1; bottomCg.alpha = 1; smallCg.alpha = 1; logoSmall.rectTransform.localScale = Vector3.one;
            bottomGrp.anchoredPosition = Vector2.zero;
            for (int i = 0; i < logoLetters.Length; i++)
            {
                logoLetters[i].gameObject.SetActive(true); logoLetters[i].rectTransform.localScale = Vector3.one;
                Gfx.At(logoLetters[i].rectTransform, LetterX[i], LetterY, 90, 90);
            }
            menuDark.color = new Color(0, 0, 0, 0); menuRaise = 1; menuIdle = 2.5f;
        }

        // =====================================================================
        // 하위 화면: 무기고 / 뽑기 / 대장간 (스크롤)
        // =====================================================================
        void BuildSub()
        {
            subScr = Gfx.Img("Sub", canvasRT, BG).gameObject;
            Gfx.Stretch((RectTransform)subScr.transform);
            subScr.GetComponent<Image>().raycastTarget = true;
            var wall = Gfx.Tiled("Wall", subScr.transform, "tile_wall", 4); Gfx.Stretch(wall.rectTransform); wall.color = new Color(0.32f, 0.24f, 0.34f, 1);
            var shade = Gfx.Img("Shade", subScr.transform, new Color(0.086f, 0.06f, 0.106f, 0.72f)); Gfx.Stretch(shade.rectTransform);
            var warm = Gfx.Img("Warm", subScr.transform, new Color(1, 0.55f, 0.2f, 0.16f), Gfx.Glow); warm.rectTransform.anchorMin = new Vector2(0, 0.55f); warm.rectTransform.anchorMax = new Vector2(1, 1.25f); warm.rectTransform.offsetMin = warm.rectTransform.offsetMax = Vector2.zero;
            var vp = Gfx.Rect("Viewport", subScr.transform); Gfx.Stretch(vp); vp.gameObject.AddComponent<RectMask2D>();
            var vpImg = vp.gameObject.AddComponent<Image>(); vpImg.color = new Color(0, 0, 0, 0);
            subContent = Gfx.Rect("Content", vp);
            subContent.anchorMin = new Vector2(0, 1); subContent.anchorMax = new Vector2(1, 1); subContent.pivot = new Vector2(0.5f, 1);
            subContent.offsetMin = subContent.offsetMax = Vector2.zero;
            var vl = subContent.gameObject.AddComponent<VerticalLayoutGroup>();
            vl.spacing = 10; vl.childControlWidth = true; vl.childControlHeight = true; vl.childForceExpandHeight = false; vl.childForceExpandWidth = true;
            subContent.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            var sr = subScr.AddComponent<ScrollRect>(); subSR = sr;
            sr.viewport = vp; sr.content = subContent; sr.horizontal = false; sr.scrollSensitivity = 30;
            sr.movementType = ScrollRect.MovementType.Clamped; sr.decelerationRate = 0.12f;   // 끝에서 더 안 끌려감
            subScr.SetActive(false);
        }

        static void TopAt(RectTransform r, float x, float y) { r.anchorMin = r.anchorMax = new Vector2(0.5f, 1); r.pivot = new Vector2(0.5f, 0.5f); r.anchoredPosition = new Vector2(x, -y); }
        /// 지금 낀 무기 기준 세트 상태 (한 줄씩)
        static string SetSummary(System.Func<int, Weapon> get)
        {
            var sb = new System.Text.StringBuilder();
            foreach (var sd in DB.Sets)
            {
                int n = 0; for (int c = 0; c < 4; c++) if (get(c).set == sd.tag) n++;
                if (n == 0) continue;
                if (sb.Length > 0) sb.Append('\n');
                string col = Gfx.Col(sd.col);
                if (n == 1) sb.Append(L.F("<color=#6a5560>{0} 1/3 · 하나 더 끼면 {1}</color>", L.T(sd.tag), sd.d2));
                else sb.Append("<color=" + col + ">" + L.T(sd.tag) + " " + n + "/3</color> " + sd.d2 + (n >= 3 ? " · " + sd.d3 : ""));
            }
            return sb.ToString();
        }

        static string ClsHint(int c) => L.T(c == 0 ? "앞에서 근접 공격, 보스 막기" : c == 1 ? "뒤에서 활, 날아다니는 적 먼저" : c == 2 ? "파티 체력 회복" : "보호막 + 파티 버프");

        int gachaTab; ScrollRect subSR;
        void ShowSub(string page) { lastSubPage = null; mode = Mode.Home; play.SetActive(false); Show(subScr); RenderSub(page); }

        void RenderSub(string page)
        {
            bool samePage = page == lastSubPage; float keepY = subContent.anchoredPosition.y;   // 같은 페이지 갱신이면 스크롤 위치 유지
            Clear(subContent);
            subContent.anchoredPosition = Vector2.zero;
            float cw = CanvasW(), pad = Mathf.Max(16, (cw - 440) / 2), inner = cw - pad * 2, cell = (inner - 16) / 3f;
            subContent.GetComponent<VerticalLayoutGroup>().padding = new RectOffset((int)pad, (int)pad, 54, page == "armory" ? ArmBottom : 48);
            var C = subContent;

            // 머리줄: 뒤로 + 제목 + 골드
            var head = Gfx.Rect("Head", C); Gfx.LE(head, 48);
            var back = Gfx.Btn("Back", head, "◀ 메뉴", 14, PANEL, INK, () => ShowMenu(false)); var br = (RectTransform)back.transform;
            br.anchorMin = br.anchorMax = new Vector2(0, 0.5f); br.pivot = new Vector2(0, 0.5f); br.anchoredPosition = Vector2.zero; br.sizeDelta = new Vector2(96, 44);
            string title = L.T(page == "armory" ? "무기고" : page == "gacha" ? "무기 뽑기" : "업그레이드");
            var tt = Gfx.Txt("Title", head, title, 20, FIRE); Gfx.PixShadow(tt); Gfx.Stretch(tt.rectTransform);
            var gt = Gfx.Txt("Gold", head, Mathf.RoundToInt(shownGold < 0 ? save.gold : shownGold).ToString(), 16, GOLD, TextAnchor.MiddleRight); Gfx.Stretch(gt.rectTransform); subGold = gt; gachaChestRT = null;
            gt.rectTransform.offsetMax = new Vector2(-24, 0);
            var hc = Gfx.PixImg("Coin", head, "coin", 2); var hcr = hc.rectTransform;
            hcr.anchorMin = hcr.anchorMax = new Vector2(1, 0.5f); hcr.pivot = new Vector2(1, 0.5f); hcr.anchoredPosition = Vector2.zero;

            if (page == "armory") ArmoryPage(C, inner);
            else if (page == "gacha") GachaPage(C, inner);
            else ForgePage(C, inner);
            // 페이지가 바뀔 때만 카드 등장 움직임 (같은 페이지 갱신 땐 그대로)
            if (page != lastSubPage) for (int i = 1; i < C.childCount; i++) StartCoroutine(Rise((RectTransform)C.GetChild(i), (i - 1) * 0.04f));
            lastSubPage = page;
            // 화면에 다 들어가면 스크롤 막기 (뽑기·무기고는 항상 고정)
            LayoutRebuilder.ForceRebuildLayoutImmediate(C);
            float vh = ((RectTransform)C.parent).rect.height, over = C.rect.height - vh;
            bool canScroll = page != "gacha" && page != "armory" && over > 1;
            subSR.StopMovement(); subSR.vertical = canScroll;
            C.anchoredPosition = new Vector2(0, canScroll && samePage ? Mathf.Clamp(keepY, 0, over) : 0);
        }
        string lastSubPage;

        // ---------- 공용: 그림을 칸 안에 꽉 맞춤 ----------
        /// 칸(box) 안에 들어가는 가장 큰 '정수' 배율로 그림 → 도트가 고르게
        Image FitIcon(Transform parent, string spr, float box)
        {
            var sp = Gfx.Pix(spr);
            var ic = Gfx.Img("Icon", parent, Color.white, sp); ic.raycastTarget = false;
            float n = sp != null ? Mathf.Max(sp.rect.width, sp.rect.height) : 16, k = Mathf.Max(1, Mathf.Floor(box / n));
            var r = ic.rectTransform; r.anchorMin = r.anchorMax = r.pivot = new Vector2(0.5f, 0.5f); r.anchoredPosition = Vector2.zero;
            r.sizeDelta = sp != null ? sp.rect.size * k : new Vector2(box, box);
            return ic;
        }
        static void Place(RectTransform r, Vector2 anchor, Vector2 pos, Vector2 size) { r.anchorMin = r.anchorMax = anchor; r.pivot = anchor; r.anchoredPosition = pos; r.sizeDelta = size; }

        // ---------- 팝업 (세트 보기 / 확률 보기) ----------
        void Popup(string title, string body)
        {
            title = L.T(title); body = L.T(body);
            // 스크롤 화면 밖(캔버스 맨 위)에 띄움 → 팝업 위에서 끌어도 뒤 페이지가 안 움직임
            var dim = Gfx.Img("Popup", canvasRT, new Color(0.05f, 0.02f, 0.04f, 0.85f)); Gfx.Stretch(dim.rectTransform); dim.raycastTarget = true; dim.transform.SetAsLastSibling();
            var go = dim.gameObject; dim.gameObject.AddComponent<TapCatcher>().onDown = () => Destroy(go);
            var pn = Gfx.Panel("P", dim.transform, PANEL, GOLD); Place(pn.rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(360, 460));
            pn.rectTransform.pivot = new Vector2(0.5f, 0.5f);
            var tt = Gfx.Txt("T", pn.transform, title, 20, GOLD); Gfx.PixShadow(tt, 2); Place(tt.rectTransform, new Vector2(0.5f, 1), new Vector2(0, -16), new Vector2(320, 30));
            var bt = Gfx.Txt("B", pn.transform, body, 13, INK, TextAnchor.UpperLeft); bt.horizontalOverflow = HorizontalWrapMode.Wrap; bt.verticalOverflow = VerticalWrapMode.Overflow; bt.lineSpacing = 1.3f;
            // 글 길이에 맞춰 창 높이 조절 (화면보다 길면 줄 간격을 좁힘) → 글이 안 잘림
            float maxH = (canvasRT.rect.height > 100 ? canvasRT.rect.height : 760) - 40;
            float tw = 320, th = Gfx.PrefH(bt, body, tw);
            if (th + 110 > maxH) { bt.lineSpacing = 1.1f; th = Gfx.PrefH(bt, body, tw); }
            pn.rectTransform.sizeDelta = new Vector2(360, Mathf.Clamp(th + 110, 200, maxH));
            bt.rectTransform.anchorMin = Vector2.zero; bt.rectTransform.anchorMax = Vector2.one; bt.rectTransform.offsetMin = new Vector2(20, 40); bt.rectTransform.offsetMax = new Vector2(-20, -60);
            var ct = Gfx.Txt("C", pn.transform, "아무 데나 눌러서 닫기", 11, SUB); Place(ct.rectTransform, new Vector2(0.5f, 0), new Vector2(0, 12), new Vector2(300, 20));
            StartCoroutine(PopIn(pn.rectTransform, 0, -1));
        }

        // 무기 기본 수치 한 줄 (공격력 / 회복량 / 보호막). mul = 강화 미리보기 배수
        string StatLine(Weapon w, float mul)
        {
            var T = DB.Types[w.type]; string spd = L.F("{0}초마다", T.spd.ToString("0.0#"));
            string label = L.T(w.cls == 2 ? "회복" : w.cls == 3 ? "보호막" : "공격력");
            return label + " <color=#ffcf4a>" + StatNum(w, mul) + "</color>  ·  " + spd;
        }
        string StatNum(Weapon w, float mul)
        {
            float a = DB.WeaponAtk(w, 0, save) * DB.Types[w.type].dmg * mul;
            if (w.cls == 2) a *= 0.9f * (1 + w.heal);
            else if (w.cls == 3) a *= 1.2f * (1 + w.shield);
            return Mathf.RoundToInt(a).ToString();
        }

        // ---------- 무기고: 직업 탭 → 아이콘 격자 → 아래 상세 ----------
        int armCls; string armPick;
        const int ArmTop = 54, ArmBottom = 20;   // 무기고 위아래 여백 (한 화면에 맞추려고 아래를 줄임)
        void ArmoryPage(RectTransform C, float inner)
        {
            // 직업 탭
            var tabs = Gfx.Rect("Tabs", C); Gfx.LE(tabs, 70);
            var thl = tabs.gameObject.AddComponent<HorizontalLayoutGroup>(); thl.spacing = 6; thl.childControlWidth = thl.childControlHeight = true; thl.childForceExpandWidth = thl.childForceExpandHeight = true;
            for (int c = 0; c < 4; c++)
            {
                int cc = c; bool on = armCls == c;
                var tb = Gfx.Btn("Tab" + c, tabs, "", 12, on ? Color.Lerp(PANEL, DB.ClsCol[c], 0.45f) : DB.Hex("#211419"), INK, () => { armCls = cc; armPick = save.Sel(cc); RenderSub("armory"); });
                if (on) Gfx.SelMark(tb.transform);
                var face = Gfx.PixImg("Face", tb.transform, "head_" + DB.ClsSprite[c], 3); Place(face.rectTransform, new Vector2(0.5f, 1), new Vector2(0, -5), face.rectTransform.sizeDelta);
                if (!on) face.color = new Color(1, 1, 1, 0.55f);
                var nt = Gfx.Txt("N", tb.transform, DB.ClsN[c], 13, on ? DB.ClsCol[c] : SUB); Place(nt.rectTransform, new Vector2(0.5f, 0), new Vector2(0, 6), new Vector2(80, 20));
            }
            if (string.IsNullOrEmpty(armPick) || DB.W(armPick).cls != armCls) armPick = save.Sel(armCls);

            // 상세 칸 (고른 무기)
            var w = DB.W(armPick); var R = DB.Rar[w.r]; bool has = save.Owns(w.id), equipped = save.Sel(armCls) == w.id;
            int lv = has ? save.Lv(w.id) : 0;
            var det = Gfx.Panel("Detail", C, PANEL, R.col); Gfx.LE(det.rectTransform, 218);
            var box = Gfx.Frame("Box", det.transform, Color.Lerp(DB.Hex("#1a1016"), R.col, 0.18f), "frame_flat"); Place(box.rectTransform, new Vector2(0, 1), new Vector2(14, -14), new Vector2(92, 92));
            var bi = FitIcon(box.transform, "w_" + w.id, 72); if (!has) bi.color = new Color(0.2f, 0.12f, 0.17f, 1);
            var nm = Gfx.Txt("Name", det.transform, has ? w.n + (lv > 0 ? " <color=#ffcf4a>+" + lv + "</color>" : "") : "???", 19, has ? R.col : SUB, TextAnchor.UpperLeft); Gfx.PixShadow(nm, 1);
            nm.rectTransform.anchorMin = new Vector2(0, 1); nm.rectTransform.anchorMax = new Vector2(1, 1); nm.rectTransform.pivot = new Vector2(0, 1); nm.rectTransform.offsetMin = new Vector2(120, -40); nm.rectTransform.offsetMax = new Vector2(-12, -14);
            string info = "<color=" + Gfx.Col(R.col) + ">" + R.n + "</color>  <color=#ffcf4a>" + (has ? DB.StarStr(save.Stars(w.id)) : "") + "</color>\n" +
                          (has ? w.desc : L.T("뽑기에서 얻을 수 있어")) +
                          (w.set != null ? "\n<color=" + Gfx.Col(DB.SetOf(w.set).col) + ">" + L.F("[{0} 세트]", L.T(w.set)) + "</color>" : "");
            var it = Gfx.Txt("Info", det.transform, info, 13, INK, TextAnchor.UpperLeft); it.horizontalOverflow = HorizontalWrapMode.Wrap; it.lineSpacing = 1.25f;
            it.rectTransform.anchorMin = new Vector2(0, 0); it.rectTransform.anchorMax = new Vector2(1, 1); it.rectTransform.offsetMin = new Vector2(120, 112); it.rectTransform.offsetMax = new Vector2(-12, -44);
            // 기본 수치 (지금 강화 기준) + 다음 강화 미리보기
            float mul = 1 + DB.LvBonus * lv, nextMul = (1 + DB.LvBonus * (lv + 1)) / mul;
            // 두 줄 고정: 1줄 = 지금 수치, 2줄 = 강화하면 바뀌는 수치 (한 줄에 다 넣으면 숫자가 커질 때 줄이 넘어감)
            string line2 = !has ? L.T("<color=#8a7480>뽑으면 강화할 수 있어</color>") : lv >= DB.MaxLv ? L.T("<color=#ffcf4a>최대 강화 완료</color>") : L.F("<color=#7fd18b>+{0} 강화하면 → {1}</color>", lv + 1, StatNum(w, nextMul));
            var stt = Gfx.Txt("Stat", det.transform, StatLine(w, 1) + "\n" + line2, 13, INK, TextAnchor.MiddleLeft);
            stt.horizontalOverflow = HorizontalWrapMode.Overflow; stt.lineSpacing = 1.15f;
            var sbg = Gfx.Frame("StatBg", det.transform, DB.Hex("#1a1016"), "frame_flat"); sbg.transform.SetSiblingIndex(stt.transform.GetSiblingIndex());
            Place(sbg.rectTransform, new Vector2(0, 0), new Vector2(12, 60), new Vector2(inner - 24, 50));
            Place(stt.rectTransform, new Vector2(0, 0), new Vector2(24, 60), new Vector2(inner - 48, 50));
            string pickId = w.id; int pc = armCls;
            var eb = Gfx.Btn("Equip", det.transform, equipped ? "장착 중" : has ? "장착하기" : "없음", 15, equipped ? DB.Hex("#2a3a24") : has ? FIRE : DB.Hex("#211419"), equipped ? DB.Hex("#7fd18b") : has ? DB.Hex("#2b1307") : SUB,
                () => { save.SetSel(pc, pickId); save.Store(); RenderSub("armory"); });
            eb.interactable = has && !equipped; Place((RectTransform)eb.transform, new Vector2(1, 0), new Vector2(-12, 12), new Vector2(120, 40));
            if (has)
            {
                int cost = DB.LvCost(w, lv); bool max = lv >= DB.MaxLv;
                var ub = Gfx.Btn("Lv", det.transform, max ? L.T("최대 강화") : L.F("강화  <color=#ffcf4a>{0}골드</color>", cost), 15,
                    DB.Hex("#3a2814"), INK, () =>
                    {
                        if (save.gold < cost || save.Lv(pickId) >= DB.MaxLv) return;
                        save.gold -= cost; save.SetLv(pickId, save.Lv(pickId) + 1); save.Store();
                        sfx.Clang(1); Haptics.Impact(Haptics.Medium); RenderSub("armory");
                    }, GOLD);
                ub.interactable = !max && save.gold >= cost;
                Place((RectTransform)ub.transform, new Vector2(0, 0), new Vector2(12, 12), new Vector2(inner - 24 - 132, 40));
            }

            // 아이콘 격자 (글자 없이, 테두리 색 = 희귀도)
            // 스크롤 없이 한 화면에 다 들어가게: 남는 높이에 맞춰 칸 크기를 정함 (모자라면 한 줄에 5~6칸)
            var list = new List<Weapon>(); foreach (var x in DB.Weapons) if (x.cls == armCls) list.Add(x);
            float vh = ((RectTransform)C.parent).rect.height; if (vh < 100) vh = 760;
            float avail = vh - (ArmTop + ArmBottom + 10 * 4 + 48 + 70 + 218 + 46);
            int cols = 4; float cell = 0;
            for (; cols <= 6; cols++)
            {
                int rows = Mathf.CeilToInt(list.Count / (float)cols);
                cell = Mathf.Floor(Mathf.Min((inner - 8 * (cols - 1)) / cols, (avail - 8 * (rows - 1)) / rows));
                if (cell >= 64) break;
            }
            cols = Mathf.Min(cols, 6);
            var grid = Gfx.Rect("Grid", C);
            var gl = grid.gameObject.AddComponent<GridLayoutGroup>();
            gl.cellSize = new Vector2(cell, cell); gl.spacing = new Vector2(8, 8); gl.constraint = GridLayoutGroup.Constraint.FixedColumnCount; gl.constraintCount = cols;
            gl.childAlignment = TextAnchor.UpperCenter;
            list.Sort((x1, x2) => { int o1 = save.Owns(x1.id) ? 0 : 1, o2 = save.Owns(x2.id) ? 0 : 1; return o1 != o2 ? o1.CompareTo(o2) : x2.r.CompareTo(x1.r); });
            foreach (var x in list)
            {
                bool own = save.Owns(x.id), pick = x.id == armPick, eq = x.id == save.Sel(armCls); var xr = DB.Rar[x.r]; string id = x.id;
                var bt = Gfx.Btn("W_" + x.id, grid, "", 12, own ? Color.Lerp(DB.Hex("#1a1016"), xr.col, pick ? 0.4f : 0.16f) : pick ? DB.Hex("#3a2a32") : DB.Hex("#1a1016"), INK, () => { armPick = id; RenderSub("armory"); },
                    own ? xr.col : DB.Hex("#3a2a32"));
                if (pick) Gfx.SelMark(bt.transform);
                var ic = FitIcon(bt.transform, "w_" + x.id, cell * 0.66f); if (!own) ic.color = new Color(0.2f, 0.12f, 0.17f, 1);
                if (eq) { var e = Gfx.Txt("E", bt.transform, "E", 11, DB.ClsCol[armCls]); Gfx.PixShadow(e, 1); Place(e.rectTransform, new Vector2(0, 1), new Vector2(6, -2), new Vector2(16, 16)); }
                if (own && save.Lv(x.id) > 0) { var lt = Gfx.Txt("L", bt.transform, "+" + save.Lv(x.id), 10, INK); Gfx.PixShadow(lt, 1); Place(lt.rectTransform, new Vector2(1, 1), new Vector2(-4, -2), new Vector2(30, 14)); }
                if (own && save.Stars(x.id) > 0) { var st = Gfx.Txt("S", bt.transform, "★" + save.Stars(x.id), 10, GOLD); Gfx.PixShadow(st, 1); Place(st.rectTransform, new Vector2(1, 0), new Vector2(-4, 2), new Vector2(30, 14)); }
            }

            // 아래 줄: 보유 수 + 세트 보기
            var foot = Gfx.Rect("Foot", C); Gfx.LE(foot, 46);
            var ot = Gfx.Txt("Own", foot, L.F("보유 {0}/{1}  <size=11><color=#8a7480>하나당 공격력 +1.5%</color></size>", save.ownIds.Count, DB.Weapons.Length), 13, SUB, TextAnchor.MiddleLeft); Gfx.Stretch(ot.rectTransform);
            var sb = Gfx.Btn("Sets", foot, "세트 보기", 13, DB.Hex("#3a2814"), INK, ShowSets, GOLD);
            Place((RectTransform)sb.transform, new Vector2(1, 0.5f), Vector2.zero, new Vector2(110, 38));
        }

        public void DebugSets() { ShowSub("armory"); ShowSets(); }
        void ShowSets()
        {
                string body = L.T("<color=#c9b3a8>직업이 다른 같은 세트 무기를 같이 끼면 발동</color>") + "\n";
                string cur = SetSummary(c => DB.W(save.Sel(c))); if (cur.Length > 0) body += "\n" + L.T("<color=#ffcf4a>지금 파티</color>") + "\n" + cur + "\n";
                foreach (var sd in DB.Sets)
                {
                    string mem = ""; foreach (var x in DB.Weapons) if (x.set == sd.tag) mem += (mem.Length > 0 ? ", " : "") + (save.Owns(x.id) ? x.n : "???");
                    body += L.F("\n<color={0}>■ {1} 세트</color>\n 2개: {2}\n 3개: {3}\n<color=#8a7480> {4}</color>\n", Gfx.Col(sd.col), L.T(sd.tag), sd.d2, sd.d3, mem);
                }
                Popup("세트 효과", body);
        }

        // ---------- 뽑기: 큰 상자 + 큰 버튼, 천장은 바, 확률은 팝업 ----------
        void GachaPage(RectTransform C, float inner)
        {
            var tabs = Gfx.Rect("Tabs", C); Gfx.LE(tabs, 48);
            var thl = tabs.gameObject.AddComponent<HorizontalLayoutGroup>(); thl.spacing = 8; thl.childControlWidth = thl.childControlHeight = true; thl.childForceExpandWidth = thl.childForceExpandHeight = true;
            for (int tb = 0; tb < 2; tb++)
            {
                int t2 = tb; bool on = gachaTab == tb;
                var gtb = Gfx.Btn("Tab" + tb, tabs, tb == 0 ? "전사 무기" : "동료 무기", 15, on ? SELBG : DB.Hex("#211419"), on ? INK : SUB, () => { gachaTab = t2; RenderSub("gacha"); });
                if (on) Gfx.SelMark(gtb.transform);
            }
            var sub = Gfx.Txt("TabSub", C, gachaTab == 0 ? "검 · 도끼 · 망치 · 방패" : "활 · 지팡이 · 깃발", 12, SUB); Gfx.LE(sub, 22);
            var chestRow = Gfx.Rect("ChestRow", C); Gfx.LE(chestRow, 170);
            var glow = Gfx.Img("Glow", chestRow, new Color(1, 0.8f, 0.3f, 0.35f), Gfx.Glow); gachaGlow = glow; Place(glow.rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(260, 200)); glow.rectTransform.pivot = new Vector2(0.5f, 0.5f);
            var chest = Gfx.PixImg("Chest", chestRow, "chest", 12); gachaChestRT = chest.rectTransform; Place(chest.rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, chest.rectTransform.sizeDelta); chest.rectTransform.pivot = new Vector2(0.5f, 0.5f);
            var tk = Gfx.Txt("Tk", C, L.F("뽑기권 <color=#ffcf4a>{0}</color>장", save.tickets), 15, INK); Gfx.LE(tk, 26);

            // 천장 진행 바
            var pity = Gfx.Rect("Pity", C); Gfx.LE(pity, 40);
            var pl = Gfx.Txt("L", pity, L.F("전설 확정까지 <color=#ffcf4a>{0}</color>번", DB.Pity - save.pity), 12, SUB, TextAnchor.UpperLeft); Gfx.Stretch(pl.rectTransform);
            var bg = Gfx.Frame("Bar", pity, DARK, "frame_flat"); Place(bg.rectTransform, new Vector2(0, 0), Vector2.zero, new Vector2(inner, 16));
            var fill = Gfx.Img("Fill", bg.transform, GOLD); var fr = fill.rectTransform;
            fr.anchorMin = Vector2.zero; fr.anchorMax = new Vector2(Mathf.Clamp01((float)save.pity / DB.Pity), 1); fr.offsetMin = new Vector2(3, 3); fr.offsetMax = new Vector2(-3, -3);

            var row = Gfx.Rect("Pulls", C); Gfx.LE(row, 88);
            var hl = row.gameObject.AddComponent<HorizontalLayoutGroup>(); hl.spacing = 10; hl.childControlWidth = hl.childControlHeight = true; hl.childForceExpandWidth = hl.childForceExpandHeight = true;
            string p1 = save.tickets > 0 ? L.T("뽑기권 1장") : L.F("{0}골드", 100);
            var b1 = Gfx.Btn("Pull1", row, L.F("1회\n<size=13><color=#ffcf4a>{0}</color></size>", p1), 22, DB.Hex("#3a2814"), INK, () => Pull(1, 100), GOLD);
            string p10 = save.tickets >= 10 ? L.T("뽑기권 10장") : L.F("{0}골드", 900);   // 뽑기권 10장 있으면 그걸로 10회
            var b10 = Gfx.Btn("Pull10", row, L.F("10회\n<size=13><color=#ffcf4a>{0}</color></size>", p10), 22, FIRE, DB.Hex("#2b1307"), () => Pull(10, 900), GOLD);
            b1.interactable = save.gold >= 100 || save.tickets > 0; b10.interactable = save.gold >= 900 || save.tickets >= 10;

            var foot = Gfx.Rect("Foot", C); Gfx.LE(foot, 44);
            var rb = Gfx.Btn("Rates", foot, "확률 보기", 13, DB.Hex("#211419"), SUB, () =>
            {
                string body = "";
                foreach (var r in DB.Rar) body += "<color=" + Gfx.Col(r.col) + ">" + r.n + "</color>  " + r.p + "%\n";
                body += "\n" + L.F("{0}번 안에 전설 이상이 한 번은 꼭 나와 (전사·동료 같이 셈)\n\n같은 무기가 또 나오면 별 +1\n별 하나당 공격력 +25%\n별 5개가 되면 골드로 바꿔줌\n\n뽑기권은 보스를 잡으면 1장씩", DB.Pity);
                Popup("뽑기 확률", body);
            });
            Place((RectTransform)rb.transform, new Vector2(0.5f, 0.5f), new Vector2(-84, 0), new Vector2(130, 36)); ((RectTransform)rb.transform).pivot = new Vector2(0.5f, 0.5f);
            // 광고 보고 뽑기권 (하루 3번)
            string today = System.DateTime.Now.ToString("yyyyMMdd");
            if (save.adDay != today) { save.adDay = today; save.adTk = 0; }
            int left = 3 - save.adTk; bool adOk = left > 0 && Ads.Ready(Ads.Slot.Ticket);
            string adLabel = left <= 0 ? L.T("오늘 광고 뽑기권 끝") : adOk ? L.F("▶ 광고 보고 뽑기권 +1 <color=#ffcf4a>{0}/3</color>", left) : L.T("광고 준비 중…");
            var ab = Gfx.Btn("AdTicket", foot, adLabel, 12, DB.Hex("#3a2814"), INK, () =>
            {
                Ads.Show(Ads.Slot.Ticket, () => { save.tickets++; save.adTk++; save.Store(); }, _ => RenderSub("gacha"));
            }, GOLD);
            ab.interactable = adOk;
            Place((RectTransform)ab.transform, new Vector2(0.5f, 0.5f), new Vector2(76, 0), new Vector2(182, 36)); ((RectTransform)ab.transform).pivot = new Vector2(0.5f, 0.5f);
        }

        // ---------- 대장간: 큰 카드 3개 (아이콘 · 레벨 칸 · 가격 버튼) ----------
        void ForgePage(RectTransform C, float inner)
        {
            Gfx.LE(Gfx.Txt("H", C, "골드로 대장간을 키우면 매 판이 쉬워져", 12, SUB), 26);
            foreach (var u in DB.Ups)
            {
                int l = save.Up(u.k), cost = u.Cost(l); bool maxed = l >= u.max; var uu = u;
                var card = Gfx.Panel("U_" + u.k, C, PANEL, maxed ? GOLD : (Color?)null); Gfx.LE(card.rectTransform, 128);
                var box = Gfx.Frame("Box", card.transform, DB.Hex("#1a1016"), "frame_flat"); Place(box.rectTransform, new Vector2(0, 0.5f), new Vector2(14, 0), new Vector2(84, 84));
                FitIcon(box.transform, u.k == "hammer" ? "w_maul" : u.k == "fire" ? "up_fire" : "w_shield", 66);
                var nm = Gfx.Txt("N", card.transform, u.n, 18, INK, TextAnchor.UpperLeft); Gfx.PixShadow(nm, 1);
                Place(nm.rectTransform, new Vector2(0, 1), new Vector2(112, -16), new Vector2(200, 26));
                var ds = Gfx.Txt("D", card.transform, maxed ? "최대 레벨!" : u.d, 12, maxed ? GOLD : SUB, TextAnchor.UpperLeft);
                Place(ds.rectTransform, new Vector2(0, 1), new Vector2(112, -44), new Vector2(200, 20));
                // 레벨 칸
                float pw = Mathf.Min(12, (inner - 260) / u.max - 3);
                for (int i = 0; i < u.max; i++)
                {
                    var pip = Gfx.Img("Pip" + i, card.transform, i < l ? GOLD : DB.Hex("#1a1220"));
                    Place(pip.rectTransform, new Vector2(0, 0), new Vector2(112 + i * (pw + 3), 20), new Vector2(pw, 12));
                }
                var bt = Gfx.Btn("Buy", card.transform, maxed ? "MAX" : cost.ToString(), 18, maxed ? DB.Hex("#2a2418") : FIRE, maxed ? GOLD : DB.Hex("#2b1307"), () =>
                {
                    int lv = save.Up(uu.k), c2 = uu.Cost(lv);
                    if (save.gold >= c2 && lv < uu.max) { save.gold -= c2; save.AddUp(uu.k); save.Store(); Sfx.Play("upgrade"); Haptics.Impact(Haptics.Medium, 0.7f); RenderSub("forge"); }
                }, GOLD);
                bt.interactable = !maxed && save.gold >= cost;
                var br = (RectTransform)bt.transform; Place(br, new Vector2(1, 0.5f), new Vector2(-14, 0), new Vector2(104, 64));
                if (!maxed)
                {
                    var lb = bt.GetComponentInChildren<Text>(); lb.rectTransform.offsetMin = new Vector2(22, 0);
                    var cn = Gfx.PixImg("Coin", bt.transform, "coin", 2); Place(cn.rectTransform, new Vector2(0, 0.5f), new Vector2(12, 0), new Vector2(18, 18));
                }
            }
        }

        // =====================================================================
        // 설정 (소리 / 진동)
        // =====================================================================
        const bool DevTools = false;   // 테스트 버튼 (출시 전에 false)
        void BuildSettings()
        {
            settingsScr = Gfx.Img("Settings", canvasRT, new Color(0, 0, 0, 0.65f)).gameObject;
            Gfx.Stretch((RectTransform)settingsScr.transform); settingsScr.GetComponent<Image>().raycastTarget = true;
            var p = Gfx.Panel("Panel", settingsScr.transform, PANEL); var pr = p.rectTransform;
            pr.anchorMin = pr.anchorMax = new Vector2(0.5f, 0.5f); pr.sizeDelta = new Vector2(300, DevTools ? 474 : 408); pr.anchoredPosition = Vector2.zero;
            T("Title", pr, "설정", 24, FIRE, 150, 40, 300, 40, TextAnchor.MiddleCenter, true);
            var s1 = Gfx.Btn("Sound", pr, "", 16, DB.Hex("#3a2814"), INK, () => { save.sound = !save.sound; Sfx.Enabled = save.sound; save.Store(); RefreshSettings(); if (save.sound) sfx.Clang(1); });
            Gfx.At((RectTransform)s1.transform, 150, 100, 240, 52); sndTxt = s1.GetComponentInChildren<Text>();
            var s2 = Gfx.Btn("Haptic", pr, "", 16, DB.Hex("#3a2814"), INK, () => { save.haptic = !save.haptic; Haptics.Enabled = save.haptic; save.Store(); RefreshSettings(); Haptics.Impact(Haptics.Medium); });
            Gfx.At((RectTransform)s2.transform, 150, 228, 240, 52); hapTxt = s2.GetComponentInChildren<Text>();
            var s3 = Gfx.Btn("Music", pr, "", 16, DB.Hex("#3a2814"), INK, () => { save.music = !save.music; Sfx.MusicEnabled = save.music; save.Store(); RefreshSettings(); });
            Gfx.At((RectTransform)s3.transform, 150, 164, 240, 52); musTxt = s3.GetComponentInChildren<Text>();
            var s4 = Gfx.Btn("Lang", pr, "", 16, DB.Hex("#3a2814"), INK, () => SetLang((L.Lang)(((int)L.Cur + 1) % L.Names.Length)));
            Gfx.At((RectTransform)s4.transform, 150, 292, 240, 52); langTxt = s4.GetComponentInChildren<Text>();
            if (DevTools)
            {
                // ⚠ 테스트용: 출시 전에 DevTools = false 로
                var dv = Gfx.Btn("Dev", pr, "테스트: 모든 무기 + 5000골드", 16, DB.Hex("#24304a"), DB.Hex("#9fd4ff"), () =>
                {
                    foreach (var x in DB.Weapons) if (!save.Owns(x.id)) save.SetStars(x.id, 0);
                    save.gold += 5000; save.Store(); RefreshMenu();
                    Sfx.Play("card_legend"); Haptics.Notify(Haptics.Success);
                    settingsScr.SetActive(false);
                }, DB.Hex("#6ab8ff"));
                Gfx.At((RectTransform)dv.transform, 150, 356, 240, 52);
            }
            var close = Gfx.Btn("Close", pr, "닫기", 18, FIRE, DB.Hex("#2b1307"), () => settingsScr.SetActive(false));
            Gfx.At((RectTransform)close.transform, 150, DevTools ? 424 : 364, 240, 52);
            settingsScr.SetActive(false);
        }

        void RefreshSettings()
        {
            musTxt.text = L.T("음악") + "  " + OnOff(save.music);
            sndTxt.text = L.T("효과음") + "  " + OnOff(save.sound);
            hapTxt.text = L.T("진동") + "  " + OnOff(save.haptic);
            langTxt.text = L.T("언어") + "  <color=#ffcf4a>" + L.Names[(int)L.Cur] + "</color>";
        }

        static string OnOff(bool on) => on ? L.T("<color=#7fd18b>켬</color>") : L.T("<color=#ff6a6a>끔</color>");

        /// 언어 바꾸면 화면을 처음부터 다시 만듦
        void SetLang(L.Lang lang)
        {
            save.lang = lang.ToString(); save.Store();
            L.Init(save.lang); Gfx.ResetFont();
            UnityEngine.SceneManagement.SceneManager.sceneLoaded += OnReloaded;
            UnityEngine.SceneManagement.SceneManager.LoadScene(UnityEngine.SceneManagement.SceneManager.GetActiveScene().buildIndex);
        }
        static void OnReloaded(UnityEngine.SceneManagement.Scene sc, UnityEngine.SceneManagement.LoadSceneMode m)
        {
            UnityEngine.SceneManagement.SceneManager.sceneLoaded -= OnReloaded; Boot();
        }

        /// 보스·몬스터 이름 번역 (L.Init에서 부름)
        public static void LocalizeDefs(System.Func<string, string> X)
        {
            foreach (var b in Bosses) { b.n = X(b.n); b.hint = X(b.hint); }
            foreach (var m in MonKinds) m.n = X(m.n);
        }

        void OpenSettings() { RefreshSettings(); settingsScr.SetActive(true); settingsScr.transform.SetAsLastSibling(); }

        // =====================================================================
        // 뽑기
        // =====================================================================
        void Pull(int n, int cost)
        {
            if (save.tickets >= n) save.tickets -= n;   // 뽑기권이 충분하면 골드 대신 뽑기권 사용
            else { if (save.gold < cost) return; save.gold -= cost; }
            var res = new List<DB.PullResult>();
            for (int i = 0; i < n; i++) res.Add(DB.RollOne(save, gachaTab));
            save.Store();

            Clear(gachaGrid);
            var gl = gachaGrid.GetComponent<GridLayoutGroup>();
            float cw = Mathf.Min(CanvasW() - 20, 440);
            if (n == 1) { gl.constraintCount = 1; gl.cellSize = new Vector2(180, 210); }
            else { gl.constraintCount = 5; gl.cellSize = new Vector2((cw - 32) / 5f, 132); }
            gachaGrid.sizeDelta = new Vector2(cw, n == 1 ? 220 : 280);
            for (int i = 0; i < res.Count; i++)
            {
                var pr = res[i]; var R = DB.Rar[pr.w.r];
                var holder = Gfx.Rect("Card" + i, gachaGrid);
                var border = Gfx.Frame("Border", holder, R.col, "frame_flat"); Gfx.Stretch(border.rectTransform);
                var inner = Gfx.Frame("Inner", border.transform, PANEL); Gfx.Stretch(inner.rectTransform);
                inner.rectTransform.offsetMin = new Vector2(5, 5); inner.rectTransform.offsetMax = new Vector2(-5, -5);
                float sc = n == 1 ? 6 : 3;
                var ic = Gfx.PixImg("Icon", inner.transform, "w_" + pr.w.id, sc);
                ic.rectTransform.anchorMin = ic.rectTransform.anchorMax = new Vector2(0.5f, 1); ic.rectTransform.pivot = new Vector2(0.5f, 1);
                ic.rectTransform.anchoredPosition = new Vector2(0, -6);
                var lt = Gfx.Txt("L", inner.transform,
                    "<size=" + (n == 1 ? 18 : 10) + ">" + pr.w.n + "</size>\n" + (n == 1 || L.Cur == L.Lang.Ko ? "<color=" + Gfx.Col(DB.ClsCol[pr.w.cls]) + ">" + DB.ClsN[pr.w.cls] + "</color> " : "") + "<color=" + Gfx.Col(R.col) + ">" + R.n + "</color>\n<color=#ffcf4a>" + pr.res + "</color>",
                    n == 1 ? 14 : 10, INK, TextAnchor.UpperCenter);
                lt.horizontalOverflow = HorizontalWrapMode.Wrap;
                lt.rectTransform.anchorMin = Vector2.zero; lt.rectTransform.anchorMax = Vector2.one; lt.rectTransform.offsetMin = new Vector2(2, 2); lt.rectTransform.offsetMax = new Vector2(-2, -(16 * sc + 10));
                StartCoroutine(PopIn(border.rectTransform, i * 0.12f, pr.w.r));
            }
            Show(gachaScr); Sfx.Play("gacha_shake", 0.6f);
        }

        IEnumerator PopIn(RectTransform r, float delay, int rar)
        {
            r.localScale = Vector3.zero;
            yield return new WaitForSecondsRealtime(delay);
            if (rar < 0) { }
            else if (rar >= 3) { Sfx.Play("card_legend"); Haptics.Notify(Haptics.Success); } else if (rar >= 2) Sfx.Play("card_rare", 0.8f); else Sfx.Play("card", 0.7f, 0.08f);
            for (float t = 0; t < 0.3f; t += Time.unscaledDeltaTime)
            {
                float k = t / 0.3f, s = 1 + Mathf.Sin(k * Mathf.PI) * 0.15f;
                r.localScale = new Vector3(k * s, s, 1);
                yield return null;
            }
            r.localScale = Vector3.one;
        }

        // =====================================================================
        // 런: 단조
        // =====================================================================
        void StartRun()
        {
            run = new Run(); for (int c = 0; c < 4; c++) run.ws[c] = DB.W(save.Sel(c));
            run.hp = HeroMax(); cheerT = 0; RefreshPerkRow();
            hudWave = hudGold = hudHp = hudMax = hudShield = -1; for (int c = 0; c < 4; c++) hudEn[c] = hudPend[c] = -1;
            for (int c = 0; c < 4; c++) Gfx.SetPix(chipIcons[c], "w_" + run.ws[c].id, 2);
            Show(null); play.SetActive(true);
            StartForge();
        }

        void StartForge()
        {
            mode = Mode.Forge; forgeG.SetActive(true); revealG.SetActive(false); fightG.SetActive(false); perkG.SetActive(false); SetScene(false);
            forgeBoss = IsBossWave(run.wave);
            fi = 0; perfStreak = 0; marks.Clear(); markCls.Clear(); cur = 0; dirc = 1; bonusUsed = 0;
            for (int c = 0; c < 4; c++) { bonusGain[c] = 0; pendShown[c] = 0; pendPop[c] = 0; }
            // 칸 순서는 이번 단조 동안 고정
            var order = new List<int> { 0, 1, 2, 3 };
            for (int i = 0; i < 4; i++) { int j = Random.Range(i, 4); (order[i], order[j]) = (order[j], order[i]); }
            for (int i = 0; i < 4; i++) zc[order[i]] = i * 0.25f + 0.125f + (Random.value - 0.5f) * 0.04f;
            PlanNext();
            NewZone(); hammerT = 0; barW = 120; barH = 24; heat = 1; doneT = 0;
            msg = forgeBoss ? "보스 출현!" : ""; msgT = forgeBoss ? 1.2f : 0;
            Sfx.Music(forgeBoss ? "bgm_boss" : "bgm_fight");
            if (forgeBoss) { shake = 10; Sfx.Play("boss"); Haptics.Notify(Haptics.Warning); }
            for (int i = 0; i < 8; i++) { markImgs[i].color = DARK; markImgs[i].gameObject.SetActive(i < 5); markX[i] = MarkTarget(i); markPop[i] = 0; }
            HideTip();
            if (Tutorial && run.wave == 1) Tip("색깔 칸에 맞춰서 탭!\n맞춘 칸 동료의 무기가 강화돼", 682, 60, true);
        }

        // 다음 웨이브 구성을 미리 정하고, 그에 맞춰 급한 영웅 표시
        void PlanNext()
        {
            nextKinds.Clear();
            int n = run.wave, count = MonCount(n);
            if (!forgeBoss) for (int i = 0; i < count && i < monVis.Count; i++) nextKinds.Add(PickKind(n));
            for (int c = 0; c < 4; c++) need[c] = false;
            var cnt = new int[MonKinds.Length]; foreach (var k in nextKinds) cnt[k]++;
            need[1] = cnt[1] > 0;                                   // 박쥐 → 궁수
            need[0] = cnt[2] > 0 || forgeBoss;                      // 해골·보스 → 전사
            need[2] = run.hp < HeroMax() * 0.6f || cnt[3] > 0;      // 체력 부족·독버섯 → 힐러
            need[3] = forgeBoss;                                    // 보스 강타 → 서포터 보호막
            if (forgeBoss)
            {
                var B = BossFor(n);
                nextTxt.text = L.F("다음 상대: {0} · {1}", B.n, B.hint);
                nextTxt.color = RED;
            }
            else
            {
                string t = L.T("다음 상대: ");
                for (int k = 0; k < MonKinds.Length; k++) if (cnt[k] > 0) t += MonKinds[k].n + " " + cnt[k] + "  ";
                nextTxt.text = t; nextTxt.color = SUB;
            }
        }

        void NewZone()
        {
            bonusC = bonusUsed < 3 && Random.value < 0.6f ? Random.Range(0, 4) : -1;
            zoneW = Mathf.Min(0.2f, 0.12f * (1 + 0.12f * save.hammer) * (1 + 0.15f * P("wide")) * (1 - 0.06f * fi)) * (forgeBoss ? 0.8f : 1) * (Tutorial && run.wave == 1 ? 1.5f : 1);
        }

        // 커서 속도: 20웨이브까지 빨라지다가 그 뒤로는 아주 조금씩 (사람이 칠 수 있는 선에서 멈춤)
        float CursorSpeed() => Mathf.Min(2.2f, 0.95f + 0.13f * Mathf.Min(fi, 5) + 0.05f * (Mathf.Min(run.wave, 20) - 1) + 0.012f * Mathf.Max(0, run.wave - 20)) * (forgeBoss ? 1.25f : 1) * (Tutorial && run.wave == 1 ? 0.7f : 1) * (1 - 0.08f * P("slow"));

        /// 이번 단조에서 칠 수 있는 횟수: 기본 5 + "!" 퍼펙트마다 1칸씩 늘어남
        int MaxStrikes => 5 + bonusUsed;
        float MarkTarget(int i) => 200 + (i - (MaxStrikes - 1) / 2f) * 34;

        int perfStreak;
        void Strike()
        {
            if (hammerT > 0 || doneT > 0 || fi >= MaxStrikes) return;
            int tgt = 0; float d = 9;
            for (int c = 0; c < 4; c++) { float dd = Mathf.Abs(cur - zc[c]); if (dd < d) { d = dd; tgt = c; } }
            int q = d < zoneW * 0.25f ? 2 : d < zoneW / 2 ? 1 : 0;
            if (q == 0) tgt = -1;
            marks.Add(q); markCls.Add(tgt);
            markImgs[fi].color = q == 0 ? DB.Hex("#6a5a55") : q == 2 ? DB.ClsCol[tgt] : Color.Lerp(DB.ClsCol[tgt], DARK, 0.5f);
            if (q > 0) FloatText(40 + zc[tgt] * 320, 538, DB.ClsN[tgt] + (q == 2 ? " ★" : ""), DB.ClsCol[tgt], 15);
            hammerT = 0.26f;
            if (q == 2 && tgt == bonusC)
            {
                // "!" 칸 퍼펙트: 칸이 하나 늘어남 (오른쪽 끝에 금색으로 뿅)
                bonusUsed++; bonusGain[tgt]++;
                int ni = MaxStrikes - 1; markImgs[ni].gameObject.SetActive(true); markImgs[ni].color = DARK;
                markX[ni] = MarkTarget(ni) + 34; markPop[ni] = 1;
                for (int k = 0; k < 8; k++) Spark(MarkTarget(ni), 664, Random.Range(-160f, 160f), Random.Range(-260f, -80f), 0.5f, GOLD, 4);
                FloatText(200, 504, "한 칸 더!", GOLD, 28);
                FloatText(62 + tgt * 92, 100, DB.ClsN[tgt] + " +1", GOLD, 16);
                Sfx.Play("ticket", 0.8f, 0); Haptics.Notify(Haptics.Success);
                for (int k = 0; k < 6; k++) Vfx("fx_star", 40 + zc[tgt] * 320, 600, 0.6f, 2.5f, 1.5f, GOLD, 0, Random.Range(-120f, 120f), Random.Range(-200f, -60f), 360);
            }
            fi++;
            perfStreak = q == 2 ? perfStreak + 1 : 0;
            msg = q == 2 ? (perfStreak >= 2 ? "퍼펙트 x" + perfStreak + "!" : "퍼펙트!") : q == 1 ? "쾅!" : "치익…"; msgT = 0.7f;
            sfx.Clang(q, perfStreak);
            if (q == 2) Haptics.Impact(Haptics.Heavy); else if (q == 1) Haptics.Impact(Haptics.Medium, 0.8f); else Haptics.Impact(Haptics.Soft, 0.5f);
            if (q > 0)
            {
                freeze = q == 2 ? 0.09f : 0.05f; shake = q == 2 ? 14 : 7; flash = q == 2 ? 0.5f : 0.2f;
                barW += q == 2 ? 18 : 10; barH = Mathf.Max(12, barH - (q == 2 ? 3 : 2));
                int n = q == 2 ? 34 : 16;
                for (int k = 0; k < n; k++)
                {
                    float a = -Mathf.PI * Random.value, v = 120 + Random.value * (q == 2 ? 420 : 240);
                    Spark(200, 400, Mathf.Cos(a) * v, Mathf.Sin(a) * v, 0.5f + Random.value * 0.4f, q == 2 ? DB.Hex("#fff3a0") : DB.Hex("#ffb35a"), Random.value < 0.5f ? 4 : 6);
                }
            }
            else
            {
                shake = 3;
                for (int k = 0; k < 8; k++) Spark(200 + (Random.value - 0.5f) * 60, 395, (Random.value - 0.5f) * 30, -40 - Random.value * 40, 0.8f, new Color(0.86f, 0.86f, 0.86f, 0.5f), 8, true);
            }
            heat = Mathf.Max(0.15f, heat - 0.17f);
            if (fi >= MaxStrikes) doneT = 0.75f; else NewZone();
            if (Tutorial && run.wave == 1 && fi == 1) Tip(q > 0 ? "좋아! 다섯 번 쳐서 무기를 강화해\n! 칸을 퍼펙트로 치면 한 칸 더!" : "아깝다! 색깔 칸에 맞춰서 다시", 682, 52, true);
        }

        void ForgeStep(float dt)
        {
            hammerT = Mathf.Max(0, hammerT - dt); msgT = Mathf.Max(0, msgT - dt);
            if (doneT <= 0)
            {
                cur += dirc * CursorSpeed() * dt;
                if (cur > 1) { cur = 2 - cur; dirc = -1; }
                if (cur < 0) { cur = -cur; dirc = 1; }
            }
            else { doneT -= dt; if (doneT <= 0) FinishForge(); }
        }

        /// 지금까지 친 걸로 영웅별 강화량 계산 (등급 총량을 맞춘 비율로 나눔 + "!" 보너스)
        int[] ForgeGains(out int g, out int add, out bool comboX)
        {
            int pts = 0; foreach (var m in marks) pts += m == 2 ? 3 : m;
            g = 0; for (int k = 0; k < DB.Grades.Length; k++) if (pts >= DB.Grades[k].min) g = k;
            add = forgeBoss ? Mathf.CeilToInt(DB.Grades[g].enh * 1.5f) : DB.Grades[g].enh;
            comboX = P("combo") > 0 && g == DB.Grades.Length - 1; if (comboX) add *= 2;
            var cp = new int[4]; int tot = 0;
            for (int i = 0; i < marks.Count; i++) if (markCls[i] >= 0) { int v = marks[i] == 2 ? 3 : 1; cp[markCls[i]] += v; tot += v; }
            var gain = new int[4];
            if (tot == 0) gain[0] = add;
            else
            {
                int given = 0; var rem = new float[4];
                for (int c = 0; c < 4; c++) { float ex = add * (float)cp[c] / tot; gain[c] = Mathf.FloorToInt(ex); rem[c] = ex - gain[c]; given += gain[c]; }
                while (given < add) { int b2 = 0; for (int c = 1; c < 4; c++) if (rem[c] > rem[b2]) b2 = c; gain[b2]++; rem[b2] = -1; given++; }
            }
            for (int c = 0; c < 4; c++) gain[c] += bonusGain[c];
            return gain;
        }

        void FinishForge()
        {
            var gain = ForgeGains(out int g, out int add, out bool comboX);
            int perfs = 0; foreach (var m in marks) if (m == 2) perfs++;
            run.waveAtk = perfs * 0.06f * P("heat");
            int bonusSum = 0; for (int c = 0; c < 4; c++) bonusSum += bonusGain[c];
            run.lastG = g;
            for (int c = 0; c < 4; c++) { run.lastFrom[c] = run.en[c]; run.lastAdd[c] = gain[c]; run.en[c] += gain[c]; }
            mode = Mode.Reveal; revealT = 1.9f;
            forgeG.SetActive(false); revealG.SetActive(true);
            var G = DB.Grades[g];
            revealBorder.color = G.col; gradeTxt.text = G.n; gradeTxt.color = G.col;
            for (int c = 0; c < 4; c++)
            {
                Gfx.SetPix(revIcons[c], "w_" + run.ws[c].id, 3);
                revIcons[c].color = gain[c] > 0 ? Color.white : new Color(1, 1, 1, 0.35f);
                revTxt[c].text = (gain[c] > 0 ? "<color=" + Gfx.Col(DB.ClsCol[c]) + ">+" + gain[c] + "</color>" : "<color=#6a5560>-</color>") + "\n<size=11><color=#c9b3a8>+" + run.en[c] + "</color></size>";
            }
            enhTxt.text = L.F("총 강화 +{0}", add + bonusSum);
            Sfx.Play(g >= 3 ? "grade_high" : "grade_low", 0.8f, 0);
            enhSub.text = (bonusSum > 0 ? L.F("! 보너스 +{0}  ", bonusSum) : "") + (comboX ? L.T("연타 장인 ×2") : forgeBoss ? L.T("보스 보너스 ×1.5") : "") + (run.waveAtk > 0 ? "\n" + L.F("달군 쇠: 공격력 +{0}%", Mathf.RoundToInt(run.waveAtk * 100)) : "");
            if (Tutorial && run.wave == 1) Tip("잘 칠수록 강화가 많이 붙고\n맞춘 칸 동료한테 나눠져\nC < B < A < S < SS", 590); else HideTip();
        }

        // =====================================================================
        // 런: 전투
        // =====================================================================
        // 몬스터는 최대 7마리까지만 나오고, 그 이상은 체력에 합쳐짐 (화면이 너무 복잡해지지 않게)
        const int MaxMons = 7;
        static int RawCount(int n) => 2 + Mathf.CeilToInt(n / 2f);
        static int MonCount(int n) => Mathf.Min(RawCount(n), MaxMons);
        static float MonHpMul(int n) => (float)RawCount(n) / MonCount(n);
        /// 1~10 웨이브는 a배씩, 11~25는 b배씩, 26부터는 c배씩
        static float Curve(int n, float a, float b, float c) =>
            Mathf.Pow(a, Mathf.Min(n, 10) - 1) * Mathf.Pow(b, Mathf.Max(0, Mathf.Min(n, 25) - 10)) * Mathf.Pow(c, Mathf.Max(0, n - 25));

        void StartFight()
        {
            mode = Mode.Fight; revealG.SetActive(false); fightG.SetActive(true);
            int n = run.wave, count = nextKinds.Count > 0 ? nextKinds.Count : MonCount(n);
            // 4인 파티 기준 시뮬로 맞춘 값: 업그레이드 없음 ~9 · 중간 ~25-30 · 다 하고 잘 치면 ~45-50
            // 1~10웨이브는 예전 그대로, 그 뒤로는 덜 가파르게 (업그레이드 2배 = 몇 웨이브 더 가는 게 느껴지게)
            float baseHp = 27 * Curve(n, 1.3f, 1.26f, 1.2f);
            float mhp = Mathf.Round(baseHp * MonHpMul(n)), mdmg = 5.75f * Curve(n, 1.2f, 1.17f, 1.13f);
            mons.Clear();
            fightBoss = IsBossWave(n);
            if (fightBoss)
            {
                var B = BossFor(n); float hp = Mathf.Round(baseHp * RawCount(n) * 1.8f);
                mons.Add(new Mon { boss = B, hp = hp, max = hp, dmg = mdmg * 1.4f, x = 300, vx = 300, vy = 520, size = 46, slamT = 2.4f, specT = 4f });
                Gfx.SetPix(bossImg, B.sprite, B.scale);
            }
            else
                for (int i = 0; i < count && i < monVis.Count; i++)
                {
                    int k = i < nextKinds.Count ? nextKinds[i] : PickKind(n); var md = MonKinds[k]; float hp = Mathf.Round(mhp * md.hp);
                    mons.Add(new Mon { hp = hp, max = hp, dmg = mdmg * md.dmg, x = 240 + i * 46, row = i % 2, vx = 250 + i * 29, vy = i % 2 == 0 ? 520 : 490, size = 18 + Mathf.Min(14, n * 1.2f), hue = ((n * 47 + i * 13) % 360) / 360f, vis = i, kind = k, bcd = 1.4f + i * 0.35f });
                }
            for (int i = 0; i < monVis.Count; i++) monVis[i].rt.gameObject.SetActive(!fightBoss && i < mons.Count);
            bossImg.gameObject.SetActive(fightBoss); bossName.gameObject.SetActive(fightBoss); bossHpBg.gameObject.SetActive(fightBoss);
            heroCd = 0.3f; monCd = 0.8f; lunge = hurt = 0; endT = 0; won = false; run.poison = 0;
            Gfx.SetPix(heroWeapon, "w_" + run.w.id, 3);
            for (int c = 1; c < 4; c++) Gfx.SetPix(partyWeap[c], "w_" + run.ws[c].id, 2);
            SetScene(true); monOrder = -1;
            for (int c = 0; c < 4; c++) { Gfx.SetPix(cardWeap[c], "w_" + run.ws[c].id, 2); cardEn[c].text = "+" + run.en[c]; cdPrev[c] = 0; }
            arcCd = 0.6f; healCd = 1f; flagCd = 0.8f; arcT = healT = flagT = 0; swingN = 0;
            if (SetN("기사단") >= 3) run.shield = HeroMax() * 0.6f; healStun = 0; for (int c = 0; c < 4; c++) mateHurt[c] = 0;
            endTxt.text = "";
            if (Tutorial && n == 1) Tip("영웅은 알아서 싸워.\n몬스터를 다 잡으면 다시 단조!", 578); else HideTip();
        }

        void HitMon(Mon m, float dmg, Color col, string txt = null)
        {
            if (m.boss != null && BossIdx(m.boss) == 1) { if (m.armorT > 0) dmg *= 1.5f; else { dmg *= 0.5f; if (txt == null) col = DB.Hex("#9a9aa8"); } }
            m.hp -= dmg; m.hit = 1;
            // 몬스터마다 숫자 하나(연달아 맞으면 합쳐짐), 치명타 같은 큰 글자는 두 줄 숫자보다 위에 한 번에 하나만
            float tx = m.vx + (m.boss != null ? 60 : 0), ty = m.boss != null ? 440 : m.vy - 64 - (MonKinds[m.kind].fly ? 28 : 0);
            if (txt == null) HitText(m, 0, tx, ty, dmg, v => Mathf.RoundToInt(v).ToString(), col, 16);
            else HitText("big", 1, tx, m.boss != null ? 402 : 370, dmg, v => txt, col, col == GOLD ? 28 : 20);
        }

        void KillDead()
        {
            for (int i = mons.Count - 1; i >= 0; i--)
                if (mons[i].hp <= 0)
                {
                    var m = mons[i];
                    int g = m.boss != null ? 20 * run.wave : Mathf.RoundToInt(2 * Mathf.Pow(1.15f, run.wave - 1) * MonHpMul(run.wave));   // 합쳐진 몬스터 몫까지
                    g = Mathf.RoundToInt(g * (1 + 0.35f * P("greed")));
                    run.gold += g; mons.RemoveAt(i);
                    if (m.boss == null) { Poof(m.vx, m.vy - 8, 3, new Color(1, 1, 1, 0.9f)); hitStop = Mathf.Max(hitStop, 0.03f); }
                    if (SetN("용") >= 3) run.hp = Mathf.Min(HeroMax(), run.hp + HeroMax() * 0.05f);
                    if (m.boss != null)
                    {
                        bossImg.gameObject.SetActive(false);
                        run.tickets++; run.bosses++; shake = 18; flash = 0.6f; Sfx.Play("slam", 0.8f); Sfx.Play("ticket"); Haptics.Notify(Haptics.Success);
                        FloatText(200, 340, "뽑기권 +1", GOLD, 32);
                        for (int k = 0; k < 40; k++) { float a = Random.value * 6.28f, v = 100 + Random.value * 300; Spark(m.vx + 60, 460, Mathf.Cos(a) * v, Mathf.Sin(a) * v, 0.9f, GOLD, 6); }
                    }
                    else { monVis[m.vis].rt.gameObject.SetActive(false); Sfx.Play("kill", 0.55f, 0.1f); }
                    Sfx.Play("coin", 0.35f, 0.06f);
                    HitText("gold", 0, Mathf.Clamp(m.vx, 60, 330), 334, g, v => L.F("+{0}골드", Mathf.RoundToInt(v)), GOLD, 20, 0.6f);
                }
            if (mons.Count == 0 && endT <= 0)
            {
                won = true; endT = 0.8f; run.gold += Mathf.RoundToInt(4 * run.wave * (1 + 0.35f * P("greed")));
                endTxt.text = L.T(fightBoss ? "보스 격파!" : "웨이브 클리어!"); endTxt.color = GOLD; Haptics.Notify(Haptics.Success);
                Sfx.Play(fightBoss ? "boss_win" : "clear", 0.8f, 0);
            }
        }

        /// 파티 피해 (보호막 먼저). 실제로 깎인 체력을 돌려줌
        float HeroHit(float dmg, string label, float x = 124)
        {
            if (SetN("기사단") >= 2) dmg *= 0.85f;
            if (run.ws[0].guard > 0) dmg *= 1 - run.ws[0].guard;
            float ab = Mathf.Min(run.shield, dmg); run.shield -= ab; dmg -= ab;
            if (ab > 0.5f && dmg <= 0 && !Busy(x)) HitText("block", 0, x, 432, ab, v => L.F("막음 {0}", Mathf.RoundToInt(v)), DB.Hex("#9fd4ff"), 12);
            if (dmg <= 0) return 0;
            run.hp -= dmg; if (x > 100) hurt = 1;
            HitText("hurt" + label, 0, x, label == "-" ? 432 : 406, dmg, v => L.T(label) + Mathf.RoundToInt(v), RED, label == "-" ? 16 : 20);
            Sfx.Play("hurt", 0.55f, 0.08f);
            if (run.hp <= 0) Die();
            return dmg;
        }

        void Die()
        {
            if (P("revive") > 0 && !run.revived)
            {
                run.revived = true; run.hp = HeroMax() * 0.4f; run.poison = 0;
                flash = 0.8f; shake = 12; Sfx.Play("parry"); Haptics.Notify(Haptics.Success);
                FloatText(90, 360, "불사의 망치!", GOLD, 26);
                return;
            }
            run.hp = 0; won = false; endT = 1f; endTxt.text = L.T("쓰러졌다…"); endTxt.color = RED; Haptics.Notify(Haptics.Error);
            Sfx.Music(""); Sfx.Play("lose", 0.8f, 0);
        }

        void FightStep(float dt)
        {
            if (reviveWait) return;   // 부활 광고 고르는 중
            var w = run.w; var T = DB.Types[w.type];
            if (endT > 0) { endT -= dt; if (endT <= 0) AfterFight(); return; }
            if (mons.Count > 0) mons[0].row = 0;
            int r0 = 0, r1 = 0;
            for (int i = 0; i < mons.Count; i++)
            {
                var m = mons[i]; float tx = m.boss != null ? 222 : fightBoss ? 178 + i * 34 : 186 + i * 46;
                // 보이는 자리: 앞줄·뒷줄 두 줄로 서서 7마리도 화면 안에 다 들어옴
                float vtx = m.boss != null || fightBoss ? tx : m.row == 0 ? 188 + 58 * r0++ : 217 + 58 * r1++, k6 = Mathf.Min(1, dt * 6);
                m.vx += (vtx - m.vx) * k6; m.vy += ((m.row == 0 ? 520 : 490) - m.vy) * k6;
                m.x += (tx - m.x) * k6; m.hit = Mathf.Max(0, m.hit - dt * 4); m.atkT = Mathf.Max(0, m.atkT - dt * 5);
                if (m.burn > 0)
                {
                    m.burn -= dt; m.hp -= m.burnDps * dt;
                    if (Random.value < dt * 6) Spark(m.vx + (m.boss != null ? 60 : 0) + (Random.value - 0.5f) * 20, m.vy - 20 - Random.value * 20, 0, -50, 0.4f, FIRE, 4, false, false);
                }
            }
            KillDead(); if (endT > 0) return;
            if (run.poison > 0)
            {
                run.poison -= dt; run.hp -= run.poisonDps * dt;
                if (Random.value < dt * 5) Spark(90 + (Random.value - 0.5f) * 30, 470, 0, -40, 0.5f, DB.Hex("#7fd18b"), 4, false, false);
                if (run.hp <= 0) { Die(); return; }
            }
            lunge = Mathf.Max(0, lunge - dt * 4); hurt = Mathf.Max(0, hurt - dt * 4);
            heroCd -= dt;
            var front = mons.Count > 0 ? mons[0] : null;
            if (front != null && heroCd <= 0 && front.x < (front.boss != null ? 232 : 211))
            {
                heroCd = T.spd / Haste(); lunge = 1;
                float atk = Atk();
                int hits = w.dbl > 0 && Random.value < w.dbl ? 2 : 1;
                for (int h = 0; h < hits; h++)
                {
                    float dmg = atk, cp = w.critP + 0.1f * P("crit"); bool crit = cp > 0 && Random.value < cp;
                    if (crit) { dmg *= Mathf.Max(w.critM, 2f); shake = 6; hitStop = 0.05f; Haptics.Impact(Haptics.Rigid, 0.7f); }
                    HitMon(front, dmg, crit ? GOLD : DB.Rar[w.r].col, crit ? L.F("치명! {0}", Mathf.RoundToInt(dmg)) : null);
                    Sfx.Play(crit ? "crit" : "hit", crit ? 0.8f : 0.5f, 0.1f);
                    // 넘친 데미지는 다음 몬스터에게, 무거운 무기는 휩쓸기
                    if (mons.Count > 1)
                    {
                        float spill = front.hp < 0 ? -front.hp : 0, sweep = dmg * (T.cleave + 0.2f * P("sweep"));
                        if (front.hp < 0) front.hp = 0; // 넘친 만큼은 한 번만 넘김
                        if (spill + sweep > 0) HitMon(mons[1], spill + sweep, DB.Hex("#ffb35a"));
                    }
                    if (w.ls > 0) run.hp = Mathf.Min(HeroMax(), run.hp + dmg * w.ls * LsMul);
                    if (P("vamp") > 0) run.hp = Mathf.Min(HeroMax(), run.hp + dmg * 0.03f * P("vamp") * LsMul);
                    float bp = w.burn + 0.1f * P("ember"); if (bp > 0) Burn(front, atk * bp);
                    if (w.chain > 0 && mons.Count > 1) Chain(front, dmg * w.chain);
                }
                // 대지의 망치: 3번째마다 모든 적
                if (w.quake > 0 && ++swingN % 3 == 0)
                {
                    foreach (var o in mons) if (o != front) HitMon(o, atk * w.quake, DB.Hex("#ffb35a"));
                    HitMon(front, atk * w.quake, DB.Hex("#ffb35a"), L.F("지진! {0}", Mathf.RoundToInt(atk * w.quake)));
                    shake = 12; hitStop = 0.05f; Sfx.Play("slam", 0.5f); Haptics.Impact(Haptics.Heavy, 0.7f);
                    Vfx("fx_ring", 200, 518, 0.4f, 3f, 12f, DB.Hex("#ffb35a"));
                    for (int k = 0; k < 14; k++) Spark(120 + Random.value * 240, 520, (Random.value - 0.5f) * 80, -80 - Random.value * 160, 0.5f, DB.Hex("#8a6a4a"), 5);
                }
                for (int k = 0; k < 6; k++) Spark(front.vx - 10 + (front.boss != null ? 20 : 0), 490, (Random.value - 0.3f) * 200, -Random.value * 200, 0.35f, Color.white, 4);
                Vfx("fx_slash", front.vx - 4 + (front.boss != null ? 40 : 0), 486, 0.16f, 3f, 3.6f, DB.Rar[w.r].col, Random.Range(-25f, 25f));
                KillDead(); if (endT > 0) return;
            }
            if (PartyStep(dt)) return;
            front = mons.Count > 0 ? mons[0] : null;
            if (BossSpecial(dt)) return;
            front = mons.Count > 0 ? mons[0] : null;
            // 보스: 강타 준비 → 막기
            if (front != null && front.boss != null)
            {
                bool rage = front.hp < front.max / 2;
                if (front.stun > 0) { front.stun -= dt; return; }
                if (front.windup > 0)
                {
                    front.windup -= dt;
                    if (front.windup <= 0)
                    {
                        front.slamT = rage ? 2.2f : 3.4f; shake = 16; flash = 0.3f;
                        Haptics.Impact(Haptics.Heavy); Sfx.Play("slam"); front.atkT = 1;
                        Vfx("fx_ring", HitsHealer(front.boss) ? MateX(2) : 124, 515, 0.4f, 2f, 9f, DB.Hex("#ff6a6a"));
                        Poof(HitsHealer(front.boss) ? MateX(2) : 124, 520, 4, DB.Hex("#c9b3a8"));
                        float taken = HeroHit(front.dmg * 2.6f, "강타! -", HitsHealer(front.boss) ? MateX(2) + 20 : 124);
                        if (HitsHealer(front.boss) && taken > 0 && endT <= 0) { healStun = 4; mateHurt[2] = 1; FloatText(40, 380, "힐러 기절!", RED, 18); }
                    }
                    return;
                }
                front.slamT -= dt;
                if (front.slamT <= 0 && front.x < 232)
                {
                    front.windup = rage ? 1.3f : 1.6f; Haptics.Impact(Haptics.Light); Sfx.Play("windup", 0.8f, 0);
                    promptTxt.text = L.T(HitsHealer(front.boss) ? "힐러를 노린다! 탭해서 막기!" : "지금 탭해서 막기!");
                    if (!save.tutBoss) { tipPause = true; Tip("보스가 강타를 준비해!\n지금 화면을 탭해서 막아!", 578); }
                    return;
                }
            }
            monCd -= dt;
            if (front != null && monCd <= 0 && front.x < (front.boss != null ? 232 : 211))
            {
                monCd = front.boss != null ? 1.3f : MonKinds[front.kind].gap; front.atkT = 1;
                HeroHit(front.dmg, "-");
                if (front.boss == null && MonKinds[front.kind].poison && endT <= 0) { run.poison = 2f; run.poisonDps = front.dmg * 0.4f; }
                if (w.thorns > 0 && endT <= 0 && front.hp > 0) { HitMon(front, Atk() * w.thorns, DB.Hex("#c8d0dc"), L.F("반격 {0}", Mathf.RoundToInt(Atk() * w.thorns))); KillDead(); }
            }
        }

        /// 보스 그림 가운데 자리: 날개가 화면 오른쪽 끝에 안 닿게 그림이 크면 왼쪽으로
        float BossOff => Mathf.Min(70, 388 - bossImg.rectTransform.sizeDelta.x / 2 - 222);
        static int BossIdx(BossDef b) => System.Array.IndexOf(Bosses, b);
        Mon BossMon() { foreach (var m in mons) if (m.boss != null) return m; return null; }

        /// 보스마다 다른 특수 패턴. 전투가 끝나면 true
        bool BossSpecial(float dt)
        {
            var bm = BossMon(); if (bm == null || bm.stun > 0 || endT > 0) return false;
            bool rage = bm.hp < bm.max / 2; float bx = bm.x + BossOff;
            switch (BossIdx(bm.boss))
            {
                case 0: // 슬라임 왕: 체력 2/3, 1/3에서 분열 → 작은 슬라임이 앞을 막음
                {
                    int stage = bm.hp < bm.max / 3 ? 2 : bm.hp < bm.max * 2 / 3 ? 1 : 0;
                    if (stage > bm.split)
                    {
                        bm.split = stage; int n = 2;
                        for (int k = 0; k < n; k++)
                        {
                            int vis = Mathf.Min(monVis.Count - 1, (stage - 1) * 2 + k);
                            float hp = Mathf.Round(bm.max * 0.07f);
                            mons.Insert(0, new Mon { hp = hp, max = hp, dmg = bm.dmg * 0.35f, x = bx - 20 + k * 20, vx = bx - 20 + k * 20, vy = 520, size = 22, hue = Random.value, vis = vis, kind = 0, bcd = 9 });
                            monVis[vis].rt.gameObject.SetActive(true);
                        }
                        Poof(bx, 500, 5, DB.Hex("#7fd18b")); shake = 10; Sfx.Play("hurt", 0.6f, 0.2f);
                        FloatText(bx, 400, "분열!", DB.Hex("#7fd18b"), 22);
                    }
                    break;
                }
                case 1: // 바위 골렘: 막기 성공하면 갑옷이 깨짐 (HitMon에서 피해 0.5배 / 깨지면 1.5배)
                    bm.armorT = Mathf.Max(0, bm.armorT - dt);
                    break;
                case 2: // 불꽃 도깨비: 주기적으로 파티 전체 화상 (해독 지팡이로 지움)
                    bm.specT -= dt;
                    if (bm.specT <= 0)
                    {
                        bm.specT = rage ? 4f : 5.5f; bm.atkT = 1;
                        run.poison = 3f; run.poisonDps = bm.dmg * 0.3f;
                        FloatText(70, 380, "파티 화상!", DB.Hex("#ff8a3d"), 20);
                        Vfx("fx_ring", 74, 490, 0.5f, 2f, 8f, DB.Hex("#ff8a3d"));
                        for (int k = 0; k < 14; k++) Spark(20 + Random.value * 120, 520, (Random.value - 0.5f) * 60, -100 - Random.value * 140, 0.6f, Random.value < 0.5f ? DB.Hex("#ffb35a") : DB.Hex("#ff6a3d"), 5);
                        Sfx.Play("hiss", 0.7f); Haptics.Impact(Haptics.Medium);
                    }
                    break;
                case 3: // 그림자 기사: 주기적으로 뒷줄 하나를 기습
                    bm.specT -= dt;
                    if (bm.specT <= 0 && bm.windup <= 0)
                    {
                        bm.specT = rage ? 4.5f : 6.5f; bm.atkT = 1;
                        int tc = Random.Range(1, 4);
                        Poof(bx, 500, 3, DB.Hex("#5a4a6a")); Poof(MateX(tc) + 10, 510, 3, DB.Hex("#5a4a6a"));
                        Vfx("fx_slash", MateX(tc) + 10, 490, 0.22f, 3f, 4f, DB.Hex("#d48bff"), 200);
                        FloatText(MateX(tc), 372, L.F("{0} 기습!", DB.ClsN[tc]), RED, 16);
                        float taken = HeroHit(bm.dmg * 1.5f, "-", MateX(tc));
                        if (taken > 0) { mateHurt[tc] = 1; if (tc == 1) arcCd += 1.5f; else if (tc == 2) healCd += 1.5f; else flagCd += 1.5f; }
                        shake = 8; Sfx.Play("crit", 0.7f);
                        if (endT > 0) return true;
                    }
                    break;
                case 4: // 용: 숨을 들이쉬고(예고) 불 브레스 — 서포터 보호막으로 버팀
                    if (bm.breathT > 0)
                    {
                        bm.breathT -= dt;
                        if (bm.breathT <= 0)
                        {
                            bm.atkT = 1; shake = 18; flash = 0.4f; Sfx.Play("slam"); Haptics.Impact(Haptics.Heavy);
                            for (int k = 0; k < 4; k++) Vfx("fx_ring", 30 + k * 34, 500, 0.5f, 2f, 7f, DB.Hex("#ff6a3d"));
                            for (int k = 0; k < 30; k++) Spark(bx - 60, 470, -500 - Random.value * 300, (Random.value - 0.5f) * 160, 0.45f, Random.value < 0.5f ? DB.Hex("#ffe38a") : DB.Hex("#ff6a3d"), 6);
                            HeroHit(bm.dmg * 3f, "브레스! -", 80);
                            if (endT > 0) return true;
                        }
                        return true;   // 숨 들이쉬는 동안 다른 공격 안 함
                    }
                    bm.specT -= dt;
                    if (bm.specT <= 0 && bm.windup <= 0)
                    {
                        bm.specT = rage ? 6f : 8f; bm.breathT = 1.4f;
                        FloatText(bx, 380, "숨을 들이쉰다…", DB.Hex("#ff8a3d"), 18);
                        Sfx.Play("windup", 0.8f, 0);
                    }
                    break;
            }
            return false;
        }

        /// 궁수·힐러·서포터. 전투가 끝나면 true
        bool PartyStep(float dt)
        {
            arcT = Mathf.Max(0, arcT - dt * 4); healT = Mathf.Max(0, healT - dt * 2); flagT = Mathf.Max(0, flagT - dt * 2);
            cheerT = Mathf.Max(0, cheerT - dt); healStun = Mathf.Max(0, healStun - dt);
            for (int c = 0; c < 4; c++) mateHurt[c] = Mathf.Max(0, mateHurt[c] - dt * 3);
            // 박쥐: 앞줄이 아니어도 뒷줄로 날아가서 공격 (맞은 동료는 움찔)
            for (int i = 1; i < mons.Count; i++)
            {
                var m = mons[i]; if (m.boss != null || !MonKinds[m.kind].fly) continue;
                m.swoop = Mathf.Max(0, m.swoop - dt * 2.5f);
                m.bcd -= dt;
                if (m.bcd <= 0 && m.x < 340)
                {
                    m.bcd = MonKinds[m.kind].gap * 1.8f;
                    int tc = Random.Range(1, 4); m.swoop = 1; m.swoopX = MateX(tc) + 10;
                    float taken = HeroHit(m.dmg * 0.8f, "-", MateX(tc));
                    if (taken > 0) { mateHurt[tc] = 1; if (tc == 1) arcCd += 0.8f; else if (tc == 2) healCd += 0.8f; else flagCd += 0.8f; }
                    if (endT > 0) return true;
                }
            }
            // 궁수: 날아다니는 적 먼저
            arcCd -= dt;
            if (arcCd <= 0 && mons.Count > 0)
            {
                Mon tg = null;
                foreach (var m in mons) if (m.boss == null && MonKinds[m.kind].fly && m.x < 340) { tg = m; break; }
                if (tg == null && mons[0].x < 340) tg = mons[0];
                if (tg != null)
                {
                    var bw = run.ws[1]; arcCd = DB.Types[bw.type].spd / Haste() / (SetN("숲") >= 2 ? 1.15f : 1); arcT = 1;
                    bool fly = tg.boss == null && MonKinds[tg.kind].fly;
                    float a = Atk(1) * (fly ? 1.4f : 1);
                    int hits = bw.dbl > 0 && Random.value < bw.dbl ? 2 : 1;
                    float tx = tg.vx + (tg.boss != null ? 60 : 0);
                    for (int h = 0; h < hits; h++)
                    {
                        float dmg = a, cp = bw.critP + 0.1f * P("crit"); bool crit = cp > 0 && Random.value < cp;
                        if (crit) dmg *= Mathf.Max(bw.critM, 2f);
                        HitMon(tg, dmg, crit ? GOLD : DB.ClsCol[1], crit ? L.F("치명! {0}", Mathf.RoundToInt(dmg)) : null);
                        if (bw.burn > 0) Burn(tg, a * bw.burn);
                        if (bw.chain > 0 && mons.Count > 1) Chain(tg, dmg * bw.chain);
                        if (bw.pierce > 0) foreach (var o in mons) if (o != tg) HitMon(o, dmg * bw.pierce, DB.ClsCol[1]);
                        if (bw.chill > 0) Chill(tg, bw.chill);
                        if (P("vamp") > 0) run.hp = Mathf.Min(HeroMax(), run.hp + dmg * 0.03f * P("vamp") * LsMul);
                        if (bw.ls > 0) run.hp = Mathf.Min(HeroMax(), run.hp + dmg * bw.ls * LsMul);   // 용뼈 장궁 흡혈
                        Vfx("fx_arrow", 68, 478 - h * 6 - (fly ? 30 : 0), Mathf.Max(0.06f, (tx - 60) / 1100), 3, 3, bw.burn > 0 ? DB.Hex("#ffb070") : bw.chill > 0 ? DB.Hex("#bfe8ff") : bw.ls > 0 ? DB.Hex("#ff6a7a") : DB.Hex("#e8e0d0"), 0, 1100, 0);
                    }
                    Sfx.Play("card", 0.35f, 0.15f);
                    KillDead(); if (endT > 0) return true;
                }
            }
            // 힐러: 파티 체력 회복
            healCd -= dt;
            if (healCd <= 0)
            {
                var sw = run.ws[2];
                if (healStun > 0) healCd = 0.2f;
                else if (sw.drain > 0)
                {
                    // 피의 지팡이: 앞 적을 베고 그만큼 회복
                    if (mons.Count > 0 && mons[0].x < 340)
                    {
                        healCd = DB.Types[sw.type].spd / MateHaste(); healT = 1;
                        float d = Atk(2) * sw.drain; HitMon(mons[0], d, DB.Hex("#c8243a"), L.F("흡수 {0}", Mathf.RoundToInt(d)));
                        Vfx("fx_slash", mons[0].vx + (mons[0].boss != null ? 40 : 0), 486, 0.2f, 3f, 3.8f, DB.Hex("#c8243a"), 180);
                        Vfx("fx_ring_thin", 52, 488, 0.4f, 1.5f, 3.5f, new Color(1f, 0.42f, 0.48f, 0.45f));
                        AddHeal(d * 0.7f * HealMul * LsMul);
                        Sfx.Play("hit", 0.4f, 0.1f);
                        KillDead(); if (endT > 0) return true;
                    }
                    else healCd = 0.3f;
                }
                else if (run.hp < HeroMax() - 0.5f || (sw.cleanse && run.poison > 0) || run.shield < HeroMax() * 0.6f - 0.5f || sw.burn > 0)
                {
                    healCd = DB.Types[sw.type].spd / MateHaste(); healT = 1;
                    if (sw.cleanse) run.poison = 0;
                    AddHeal(Atk(2) * 0.9f * (1 + sw.heal) * HealMul);
                    Vfx("fx_ring_thin", 52, 488, 0.45f, 1.5f, 4f, new Color(0.5f, 0.82f, 0.55f, 0.45f));
                    if (sw.burn > 0) foreach (var o in mons.ToArray()) Burn(o, Atk(2) * sw.burn);
                    for (int k = 0; k < 6; k++) Spark(70 + (Random.value - 0.5f) * 90, 500, 0, -60 - Random.value * 40, 0.6f, DB.Hex("#7fd18b"), 4, false, false);
                    Sfx.Play("coin", 0.3f, 0.05f);
                }
                else healCd = 0.3f;
            }
            // 서포터: 보호막
            flagCd -= dt;
            if (flagCd <= 0)
            {
                var fw = run.ws[3]; float cap = HeroMax() * 0.6f;
                if (fw.root > 0)
                {
                    // 덩굴 깃발: 모든 적 묶기
                    flagCd = DB.Types[fw.type].spd / MateHaste(); flagT = 1;
                    foreach (var o in mons) { Chill(o, fw.root); Poof(o.vx + (o.boss != null ? 60 : 0), o.vy - 5, 2, DB.Hex("#4f9a5a")); }
                    FloatText(220, 400, "덩굴 묶기!", DB.Hex("#7fd18b"), 16);
                    for (int k = 0; k < 12; k++) Spark(160 + Random.value * 200, 520, 0, -40 - Random.value * 60, 0.6f, DB.Hex("#4f9a5a"), 4, false, false);
                    Sfx.Play("button", 0.5f, 0);
                }
                else if (fw.cheerOnly)
                {
                    // 천둥 북: 보호막 대신 항상 응원
                    flagCd = DB.Types[fw.type].spd / MateHaste(); flagT = 1;
                    cheerT = 5.5f; cheerAmt = 0.25f + 0.02f * run.en[3];
                    FloatText(82, 398, L.F("둥둥! +{0}%", Mathf.RoundToInt(cheerAmt * 100)), GOLD, 14);
                    Vfx("fx_ring", 82, 470, 0.4f, 2f, 6f, GOLD);
                    for (int k = 0; k < 6; k++) Vfx("fx_star", 50 + Random.Range(0f, 80f), 470 + Random.Range(0f, 30f), 0.6f, 2f, 2f, GOLD, 0, 0, -70, 180);
                    Sfx.Play("thud", 0.4f, 0.05f);
                }
                else if (run.shield < cap - 0.5f)
                {
                    flagCd = DB.Types[fw.type].spd / MateHaste(); flagT = 1;
                    run.shield = Mathf.Min(cap, run.shield + Atk(3) * 1.2f * (1 + fw.shield));
                    if (!Busy(82)) FloatText(82, 412, "보호막", DB.Hex("#9fd4ff"), 14);
                    Vfx("fx_ring_thin", 74, 484, 0.45f, 5f, 4f, new Color(0.62f, 0.83f, 1f, 0.4f));
                    Sfx.Play("button", 0.5f, 0);
                }
                else
                {
                    // 보호막이 꽉 찼으면 응원: 전사·궁수 공격력 업
                    flagCd = DB.Types[fw.type].spd / MateHaste(); flagT = 1;
                    cheerT = 5; cheerAmt = 0.1f + 0.015f * run.en[3];
                    FloatText(82, 398, L.F("응원! +{0}%", Mathf.RoundToInt(cheerAmt * 100)), GOLD, 14);
                    for (int k = 0; k < 6; k++) Vfx("fx_star", 50 + Random.Range(0f, 80f), 470 + Random.Range(0f, 30f), 0.6f, 2f, 2f, GOLD, 0, 0, -70, 180);
                    Sfx.Play("buy", 0.4f, 0);
                }
            }
            return false;
        }

        void Parry()
        {
            if (mons.Count == 0 || endT > 0) return;
            var bm = mons[0];
            if (bm.boss == null || bm.windup <= 0) return;
            if (tipPause) { HideTip(); save.tutBoss = true; save.Store(); }
            bm.windup = 0; bm.stun = 1.6f; bm.slamT = bm.hp < bm.max / 2 ? 2.2f : 3.4f;
            if (BossIdx(bm.boss) == 1) { bm.armorT = 4.5f; FloatText(260, 380, "갑옷 깨짐!", GOLD, 22); Poof(bm.x + BossOff, 500, 4, DB.Hex("#9a9aa8")); }
            float dmg = Atk() * 2.5f * (1 + 0.5f * P("parry"));
            if (P("parry") > 0) { run.hp = Mathf.Min(HeroMax(), run.hp + HeroMax() * 0.2f * P("parry")); FloatText(90, 380, "회복!", DB.Hex("#7fd18b")); }
            lunge = 1; HitMon(bm, dmg, GOLD, L.F("막기! {0}", Mathf.RoundToInt(dmg)));
            shake = 14; flash = 0.5f; hitStop = 0.09f; Sfx.Play("parry"); Haptics.Impact(Haptics.Heavy);
            Vfx("fx_ring", 150, 470, 0.35f, 2f, 8f, GOLD);
            for (int k = 0; k < 8; k++) { float a2 = k * 0.785f; Vfx("fx_star", 150, 470, 0.5f, 2.5f, 1.5f, GOLD, 0, Mathf.Cos(a2) * 220, Mathf.Sin(a2) * 220, 360); }
            for (int k = 0; k < 28; k++) { float a = Random.value * 6.28f, v = 150 + Random.value * 300; Spark(150, 470, Mathf.Cos(a) * v, Mathf.Sin(a) * v, 0.5f, DB.Hex("#fff3a0"), 4); }
            KillDead();
        }

        void AfterFight()
        {
            if (won)
            {
                bool wasBoss = fightBoss; run.wave++;
                if (Tutorial) { save.tutForge = true; save.Store(); }
                run.hp = wasBoss ? HeroMax() : Mathf.Min(HeroMax(), run.hp + HeroMax() * (0.4f + 0.15f * P("rest")));
                if (wasBoss || run.wave == 3) ShowPerks(); else StartForge();
            }
            else if (!run.adRevived && Ads.Ready(Ads.Slot.Revive)) ShowReviveOffer();
            else EndRun();
        }

        // ---------- 광고 보고 부활 (한 판에 한 번) ----------
        bool reviveWait; GameObject reviveG;
        void ShowReviveOffer()
        {
            reviveWait = true;
            reviveG = Gfx.Img("Revive", canvasRT, new Color(0.05f, 0.02f, 0.04f, 0.8f)).gameObject; Gfx.Stretch((RectTransform)reviveG.transform);
            reviveG.GetComponent<Image>().raycastTarget = true; reviveG.transform.SetAsLastSibling();
            var pr = Gfx.Rect("P", reviveG.transform); pr.anchorMin = pr.anchorMax = new Vector2(0.5f, 0.5f); pr.sizeDelta = new Vector2(300, 260);
            var pan = Gfx.Frame("Bg", pr, PANEL); Gfx.Stretch(pan.rectTransform);
            T("T", pr, "쓰러졌다…", 28, RED, 150, 44, 280, 40, TextAnchor.MiddleCenter, true);
            T("S", pr, L.F("웨이브 {0} · 지금 그만두면 골드 {1}", run.wave, run.gold), 12, SUB, 150, 82, 280, 20);
            var ok = Gfx.Btn("Ad", pr, "▶ 광고 보고 부활\n<size=12><color=#ffcf4a>체력 절반으로 이어서 싸움</color></size>", 18, FIRE, DB.Hex("#2b1307"), () =>
            {
                if (!Ads.Show(Ads.Slot.Revive, null, got => { if (got) AdRevive(); else { CloseRevive(); EndRun(); } })) { CloseRevive(); EndRun(); }
            }, GOLD);
            Gfx.At((RectTransform)ok.transform, 150, 146, 260, 64);
            var no = Gfx.Btn("No", pr, "포기하기", 15, DB.Hex("#3b1a20"), INK, () => { CloseRevive(); EndRun(); });
            Gfx.At((RectTransform)no.transform, 150, 216, 200, 42);
        }
        void CloseRevive() { reviveWait = false; if (reviveG != null) Destroy(reviveG); reviveG = null; }
        void AdRevive()
        {
            CloseRevive();
            run.adRevived = true; run.hp = HeroMax() * 0.5f; run.poison = 0;
            won = false; endT = 0; endTxt.text = "";
            Sfx.Music(fightBoss ? "bgm_boss" : "bgm_fight");
            flash = 0.8f; shake = 12; Sfx.Play("parry"); Haptics.Notify(Haptics.Success);
            FloatText(90, 360, "부활!", GOLD, 28);
        }

        void EndRun()
        {
            HideTip(); Sfx.Music(""); perkG.SetActive(false);
            mode = Mode.Result;
            save.gold += run.gold; save.tickets += run.tickets; save.bosses = Mathf.Max(save.bosses, run.bosses); save.totalBosses += run.bosses;
            bool isBest = run.wave > save.best; if (isBest) save.best = run.wave;
            save.Store();
            Rank.Report(save.best, save.totalBosses);
            resGold = run.gold;
            resAd.gameObject.SetActive(run.gold > 0 && Ads.Ready(Ads.Slot.Gold2x));
            resAd.interactable = true; resAd.GetComponentInChildren<Text>().text = L.F("▶ 광고 보고 골드 2배  <color=#ffcf4a>+{0}</color>", run.gold);
            resTitle.text = L.F("웨이브 {0}에서 쓰러짐", run.wave);
            string party = ""; for (int c = 0; c < 4; c++) party += "<color=" + Gfx.Col(DB.ClsCol[c]) + ">" + DB.ClsN[c] + " +" + run.en[c] + "</color>" + (c == 1 ? "\n" : c < 3 ? "   " : "");
            resBody.text = party + L.F("\n<size=28><color=#ffcf4a>+{0} 골드</color></size>\n", run.gold) +
                (run.tickets > 0 ? L.F("<color=#ffcf4a>보스 {0}마리 처치 · 뽑기권 +{1}</color>\n", run.bosses, run.tickets) : "") +
                (isBest ? L.T("<color=#ffcf4a>최고 기록!</color>") : L.F("최고 웨이브 {0}", save.best));
            Show(resultScr);
        }

        // =====================================================================
        // 매 프레임
        // =====================================================================
        CanvasScaler scaler; Vector2Int lastScreen;
        /// 화면이 400x760의 거의 정수배면 정수배로 맞춤 → 도트 한 칸이 전부 같은 픽셀 수
        void FitScale()
        {
            var sz = new Vector2Int(Screen.width, Screen.height);
            if (sz == lastScreen || scaler == null) return;
            lastScreen = sz;
            float s = Mathf.Min(sz.x / 400f, sz.y / 760f), f = Mathf.Floor(s), c = Mathf.Ceil(s);
            float pick = f >= 2 && s - f <= 0.3f ? f : c >= 2 && c - s <= 0.08f ? c : 0;
            if (pick > 0) { scaler.uiScaleMode = CanvasScaler.ScaleMode.ConstantPixelSize; scaler.scaleFactor = pick; }
            else { scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; scaler.referenceResolution = new Vector2(400, 760); scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand; }
        }

        // ---- 화면 공통 움직임 (골드 숫자 올라가기, 뽑기 상자 흔들림)
        float shownGold = -1; Text subGold; RectTransform gachaChestRT; Image gachaGlow;
        void UiTick(float dt)
        {
            if (shownGold < 0) shownGold = save.gold;
            float diff = save.gold - shownGold;
            if (Mathf.Abs(diff) > 0.5f) shownGold += diff * Mathf.Min(1, dt * 8) + Mathf.Sign(diff) * Mathf.Min(Mathf.Abs(diff), dt * 20);
            else shownGold = save.gold;
            int g = Mathf.RoundToInt(shownGold);
            if (menuScr.activeSelf && chipGold != null) chipGold.text = g.ToString();
            if (subScr.activeSelf && subGold != null) subGold.text = g.ToString();
            if (subScr.activeSelf && gachaChestRT != null)
            {
                gachaChestRT.anchoredPosition = new Vector2(0, Mathf.Round(Mathf.Sin(time * 2.2f) * 2) * 3);
                gachaGlow.color = new Color(1, 0.8f, 0.3f, 0.28f + 0.08f * Mathf.Sin(time * 3));
            }
        }

        void Update()
        {
            float dt = Mathf.Min(0.05f, Time.unscaledDeltaTime);
            time += dt;
            FitScale(); UiTick(dt);
            UpdateFx(dt); UpdateVfx(dt);
            shake = Mathf.Max(0, shake - dt * 50); flash = Mathf.Max(0, flash - dt * 3);
            if (menuScr.activeSelf) MenuUpdate(dt);
            if (!play.activeSelf || paused) return;

            if (mode == Mode.Forge) { if (freeze > 0) freeze -= dt; else ForgeStep(dt); if (mode == Mode.Forge) DrawForge(); }
            else if (mode == Mode.Reveal) { revealT -= dt; DrawReveal(); if (revealT <= 0) StartFight(); }
            else if (mode == Mode.Fight) { if (!tipPause) { if (hitStop > 0) hitStop -= dt; else FightStep(dt * 1.6f); } if (mode == Mode.Fight) DrawFight(); }

            DrawHud();
            // 픽셀 느낌 유지: 흔들림도 3칸 단위로
            stage.anchoredPosition = shake > 0 ? new Vector2(Mathf.Round((Random.value - 0.5f) * shake / 3) * 3, Mathf.Round((Random.value - 0.5f) * shake / 3) * 3) : Vector2.zero;
            flashImg.color = new Color(1, 0.94f, 0.78f, flash * 0.5f);
            float fl = Mathf.Floor(time * 8) % 3;
            glow.color = new Color(1, 0.47f, 0.16f, 0.26f + 0.04f * fl);
            furnaceGlow.color = new Color(1, 0.5f, 0.2f, 0.35f + 0.08f * fl);
        }

        // 망치 휘두르기: 손잡이 끝(손)을 축으로 머리를 왼쪽 위로 들었다가 → 내려치는 중 → 쾅(납작하게 닿음) → 살짝 튕김 → 다시 들어올림
        // 각도마다 도트 그림을 따로 그려 둬서 돌려도 도트가 안 깨짐. piv = 그림 가운데에서 손잡이 끝(축)까지(도트 칸)
        static readonly string[] hamFr = { "hammer", "hammer_15", "hammer_0", "hammer_6" };   // 38도, 16도, 0도(쾅), 6도
        static readonly Vector2[] hamPiv = { new Vector2(13.5f, 10.5f), new Vector2(15f, 6.5f), new Vector2(14.5f, -0.5f), new Vector2(15f, 2.5f) };
        static readonly Vector2 hamFaceToPiv = new Vector2(27.5f, -11f);   // 쾅 그림에서 머리 바닥 가운데 → 손잡이 끝
        void PoseHammer(Image img, float t, float barTop, float raise, float faceX)
        {
            int f; float h;
            if (t < 0 || t >= 0.26f) { f = 0; h = 1; }
            else if (t < 0.035f) { f = 1; h = 0.3f; }        // 내려치는 중
            else if (t < 0.11f) { f = 2; h = 0; }            // 쾅
            else if (t < 0.16f) { f = 3; h = 0.1f; }         // 튕김
            else { float k = (t - 0.16f) / 0.10f; f = k < 0.5f ? 1 : 0; h = 0.25f + 0.75f * (1 - (1 - k) * (1 - k)); }   // 다시 들기 (점점 느려짐)
            h = Mathf.Round(h * 10) / 10;   // 계단식 움직임
            Gfx.SetPix(img, hamFr[f], 4);
            var sz = img.rectTransform.sizeDelta;
            // 축(손) 위치: 쾅 할 때 머리 바닥이 쇳덩이에 닿는 자리 기준. 들 때는 팔도 조금 같이 올라감
            float px = faceX + hamFaceToPiv.x * 4, py = barTop + 2 + hamFaceToPiv.y * 4 - h * raise * 0.4f;
            Gfx.At(img.rectTransform, Mathf.Round(px - hamPiv[f].x * 4), Mathf.Round(py - hamPiv[f].y * 4), sz.x, sz.y);
        }

        /// 이미 맨 위면 아무것도 안 함 (순서를 바꾸면 화면 전체를 다시 그려서 매 프레임 하면 느려짐)
        static void ToTop(Transform t) { if (t.GetSiblingIndex() != t.parent.childCount - 1) t.SetAsLastSibling(); }

        // HUD: 값이 바뀔 때만 글자 새로 만듦
        int hudWave = -1, hudGold = -1, hudHp = -1, hudMax = -1, hudShield = -1; readonly int[] hudEn = { -1, -1, -1, -1 }, hudPend = { -1, -1, -1, -1 };
        void DrawHud()
        {
            if (run == null) return;
            if (run.wave != hudWave) { hudWave = run.wave; waveTxt.text = L.F("웨이브 {0}", run.wave); }
            if (run.gold != hudGold) { hudGold = run.gold; goldTxt.text = run.gold.ToString(); }
            float m = HeroMax();
            hpFill.anchorMax = new Vector2(Mathf.Clamp01(run.hp / m), 1);
            int hpI = Mathf.CeilToInt(run.hp), mI = Mathf.RoundToInt(m), shI = run.shield > 0.5f ? Mathf.RoundToInt(run.shield) : 0;
            if (hpI != hudHp || mI != hudMax || shI != hudShield)
            {
                hudHp = hpI; hudMax = mI; hudShield = shI;
                hpTxt.text = L.F("파티 체력 {0}/{1}", hpI, mI) + (shI > 0 ? L.F("  <color=#9fd4ff>보호막 {0}</color>", shI).Replace("#9fd4ff", "#d8f0ff") : "");
            }
            for (int c = 0; c < 4; c++) if (run.en[c] != hudEn[c]) { hudEn[c] = run.en[c]; chipTxt[c].text = "+" + run.en[c]; }
            // 망치질 중: 지금 끝내면 받을 강화를 영웅 칸 위에 (바뀌면 통통 튐)
            var pend = mode == Mode.Forge && marks.Count > 0 ? ForgeGains(out _, out _, out _) : null;
            for (int c = 0; c < 4; c++)
            {
                int v = pend != null ? pend[c] : 0;
                if (v != pendShown[c]) { if (v > pendShown[c]) pendPop[c] = 1; pendShown[c] = v; }
                pendPop[c] = Mathf.Max(0, pendPop[c] - Time.unscaledDeltaTime * 4);
                if (v != hudPend[c]) { hudPend[c] = v; pendTxt[c].text = v > 0 ? "▲+" + v : ""; }
                float sc = 1 + pendPop[c] * 0.5f; pendTxt[c].rectTransform.localScale = new Vector3(sc, sc, 1);
                pendTxt[c].color = Color.Lerp(GOLD, Color.white, pendPop[c]);
            }
            shieldFill.anchorMax = new Vector2(Mathf.Clamp01(run.shield / m), 1);
        }

        void DrawForge()
        {
            var R = DB.Rar[run.w.r];
            var col = Color.Lerp(R.col, R.hot, heat);
            Gfx.At(bar.rectTransform, 200, 403 - barH / 2, barW, barH); bar.color = col;
            Gfx.At(barGlow.rectTransform, 200, 400, barW + 170, 150); barGlow.color = new Color(R.hot.r, R.hot.g, R.hot.b, 0.8f * heat);
            PoseHammer(hammer, hammerT > 0 ? 0.26f - hammerT : -1, 403 - barH, 86, 202);

            bool showGauge = doneT <= 0;
            cursorImg.enabled = showGauge;
            for (int c = 0; c < 4; c++)
            {
                zoneImgs[c].enabled = perfImgs[c].enabled = zoneHeads[c].enabled = showGauge;
                float zx = 40 + zc[c] * 320;
                Gfx.At(zoneImgs[c].rectTransform, zx, 615, zoneW * 320, 22);
                Gfx.At(perfImgs[c].rectTransform, zx, 615, zoneW * 0.5f * 320, 22);
                var hs2 = zoneHeads[c].rectTransform.sizeDelta;
                bool nd = c == bonusC; float blink = Mathf.Floor(time * 4) % 2;
                Gfx.At(zoneHeads[c].rectTransform, zx, 596 - hs2.y / 2 - (nd ? blink * 4 : 0), hs2.x, hs2.y);
                zoneImgs[c].color = nd ? Color.Lerp(DB.ClsCol[c], GOLD, 0.35f + blink * 0.3f) : Color.Lerp(DB.ClsCol[c], Color.black, 0.35f);
                needMarks[c].enabled = nd && showGauge; Gfx.At(needMarks[c].rectTransform, zx, 532 - blink * 4, 30, 26);
            }
            // 치는 칸 줄: 늘어나면 가운데로 미끄러지고, 새 칸은 커졌다 작아지며 금빛 → 어두운 색
            float dtu = Time.unscaledDeltaTime;
            for (int i = 0; i < MaxStrikes; i++)
            {
                markX[i] = Mathf.Lerp(markX[i], MarkTarget(i), Mathf.Min(1, dtu * 14));
                float pp = markPop[i], sz = 22 * (1 + 0.6f * Mathf.Sin(pp * Mathf.PI) * (pp > 0 ? 1 : 0));
                sz = Mathf.Round(sz / 2) * 2;
                Gfx.At(markImgs[i].rectTransform, Mathf.Round(markX[i]), 664, sz, sz);
                if (pp > 0)
                {
                    markPop[i] = Mathf.Max(0, pp - dtu * 2.2f);
                    if (i >= fi) markImgs[i].color = Color.Lerp(DARK, GOLD, markPop[i]);
                }
            }
            ToTop(cursorImg.transform);
            Gfx.At(cursorImg.rectTransform, 40 + cur * 320, 615, 10, 48);

            if (msgT > 0)
            {
                float s = 1 + Mathf.Max(0, msgT - 0.5f) * 2;
                msgTxt.text = msg.StartsWith("퍼펙트 x") ? L.F("퍼펙트 x{0}!", perfStreak) : L.T(msg); msgTxt.rectTransform.localScale = new Vector3(s, s, 1);
                var c = msg.StartsWith("퍼펙트") ? GOLD : msg == "쾅!" ? FIRE : msg == "보스 출현!" ? DB.Hex("#ff4a4a") : DB.Hex("#a89a94");
                c.a = Mathf.Min(1, msgT * 2); msgTxt.color = c;
            }
            else msgTxt.text = "";
            hintTxt.text = L.T(tipBox.gameObject.activeSelf || msgT > 0 ? "" : marks.Count == 0 ? (run.wave == 1 ? "색깔 칸에 맞춰서 탭!" : forgeBoss ? "보스용 단조! 빠르지만 강화 1.5배" : "다시 달궜다. 더 두드려!") : bonusC >= 0 && doneT <= 0 ? "<color=#ffcf4a>! 칸을 퍼펙트로 치면 한 칸 더!</color>" : "");
            hintTxt.color = new Color(INK.r, INK.g, INK.b, Mathf.Floor(time * 3) % 2 == 0 ? 1 : 0.55f);
        }

        CanvasGroup revealCg;
        void DrawReveal()
        {
            float k = Mathf.Min(1, (1.9f - revealT) * 4), s = 0.6f + 0.4f * k;
            revealCard.localScale = new Vector3(s, s, 1);
            if (revealCg == null && !revealG.TryGetComponent(out revealCg)) revealCg = revealG.AddComponent<CanvasGroup>();
            revealCg.alpha = k;
        }

        void DrawFight()
        {
            heroRT.anchoredPosition = new Vector2(124 + Mathf.Round(lunge * 6) * 3 - hurt * 6, -520);
            Gfx.SetPix(heroImg, lunge > 0.35f ? "hero_2" : Mathf.Floor(time * 2) % 2 == 0 ? "hero" : "hero_1", 3);
            float domeCap = HeroMax() * 0.6f;
            dome.color = new Color(0.6f, 0.85f, 1f, 0.16f * Mathf.Clamp01(run.shield / domeCap) * (0.85f + 0.15f * Mathf.Sin(time * 4)));
            for (int c = 1; c < 4; c++)
            {
                float a = c == 1 ? arcT : c == 2 ? healT : flagT;
                Gfx.SetPix(partyImg[c], DB.ClsSprite[c] + (a > 0.4f ? "_2" : Mathf.Floor(time * 2 + c * 0.5f) % 2 == 0 ? "" : "_1"), 2);
                partyRT[c].anchoredPosition = new Vector2(MateX(c) - (c == 1 ? Mathf.Round(a * 2) * 3 : 0) - mateHurt[c] * 6, -520 + MateY(c) + (c == 3 ? Mathf.Round(a * 3) * 3 : 0));
                partyImg[c].color = mateHurt[c] > 0.4f ? DB.Hex("#ff8a8a") : c == 2 && healStun > 0 ? new Color(0.45f, 0.45f, 0.5f) : c == 2 && healT > 0 ? Color.Lerp(Color.white, DB.Hex("#a8f0b0"), healT) : Color.white;
                var wr = partyWeap[c].rectTransform;
                if (c == 1) { wr.anchoredPosition = new Vector2(21 - a * 4, 22); wr.localEulerAngles = new Vector3(0, 0, 45); }        // 활: 쏠 때 당김
                else if (c == 2) { wr.anchoredPosition = new Vector2(21, 22 + a * 10); wr.localEulerAngles = new Vector3(0, 0, Mathf.Round(a * 2) * 15); }   // 지팡이 들어올림
                else { wr.anchoredPosition = new Vector2(21, 22 + a * 8); wr.localEulerAngles = new Vector3(0, 0, flagT > 0 || cheerT > 0 ? Mathf.Round(Mathf.Sin(time * 14) * 2) * 10 : 0); }  // 깃발 흔들기
            }
            heroImg.color = hurt > 0.5f ? DB.Hex("#ff8a8a") : run.poison > 0 ? DB.Hex("#a8f0b0") : Color.white;
            // 휘두르기: 뒤로 들었다가(+40°) 앞으로 크게 내려치고(-100°) 제자리
            float swP = 1 - lunge, swAng = 0;
            if (lunge > 0) swAng = swP < 0.3f ? Mathf.Lerp(40, -100, swP / 0.3f) : Mathf.Lerp(-100, 0, (swP - 0.3f) / 0.7f);
            heroWeapon.rectTransform.anchoredPosition = new Vector2(31, 34);
            heroWeapon.rectTransform.localEulerAngles = new Vector3(0, 0, Mathf.Round(swAng / 15) * 15);

            DrawCards();
            Mon boss = null; int order = 17;
            foreach (var v in monVis) if (v.hpBg.gameObject.activeSelf && !v.rt.gameObject.activeSelf) v.hpBg.gameObject.SetActive(false);
            for (int i = mons.Count - 1; i >= 0; i--)
            {
                var m = mons[i];
                if (m.boss != null) { boss = m; continue; }
                var v = monVis[m.vis]; var md = MonKinds[m.kind];
                float sc = 4;
                Gfx.SetPix(v.img, md.sprite, sc);
                float bob = md.fly ? Mathf.Round(Mathf.Sin(time * 6 + i) * 4) * 3 + 48 : Mathf.Floor(time * 4 + i) % 2 * 3;
                order = order * 31 + m.vis * 2 + m.row;
                v.rt.anchoredPosition = new Vector2(Mathf.Lerp(m.vx, m.swoopX, Mathf.Sin(m.swoop * Mathf.PI)) + m.hit * 10 - Mathf.Sin(m.atkT * Mathf.PI) * 18, -Mathf.Round(m.vy));
                v.img.rectTransform.localScale = new Vector3(1 + m.hit * 0.25f + m.atkT * 0.1f, 1 - m.hit * 0.2f, 1);
                v.img.rectTransform.anchoredPosition = new Vector2(0, v.img.rectTransform.sizeDelta.y / 2 + bob);
                if (m.kind == 0) v.img.color = m.hit > 0.5f ? Color.white : m.burn > 0 ? Color.HSVToRGB(0.055f, 0.8f, 0.95f) : Color.HSVToRGB(m.hue, 0.55f, 0.85f);
                else v.img.color = m.hit > 0.5f ? DB.Hex("#ff9a9a") : m.burn > 0 ? DB.Hex("#ffb070") : Color.white;
                if (!v.hpBg.gameObject.activeSelf) v.hpBg.gameObject.SetActive(true);
                v.hpBg.anchoredPosition = new Vector2(Mathf.Round(m.vx), -Mathf.Round(m.vy) - 9);   // 발밑
                v.hpFill.anchorMax = new Vector2(Mathf.Clamp01(m.hp / m.max), 1);
            }
            // 뒷줄 먼저, 앞줄 나중에 그림 (줄이 바뀔 때만 순서 다시)
            if (order != monOrder)
            {
                monOrder = order;
                for (int row = 1; row >= 0; row--) for (int i = mons.Count - 1; i >= 0; i--) if (mons[i].boss == null && mons[i].row == row) monVis[mons[i].vis].rt.SetAsLastSibling();
            }
            bangTxt.gameObject.SetActive(false); promptTxt.gameObject.SetActive(false);
            foreach (var st in stunStars) st.gameObject.SetActive(false);
            if (boss != null)
            {
                bool rage = boss.hp < boss.max / 2, wind = boss.windup > 0;
                var bs = bossImg.rectTransform.sizeDelta;
                float bx = boss.x + BossOff + boss.hit * 10 - Mathf.Sin(boss.atkT * Mathf.PI) * 22 + (wind ? (Mathf.Floor(time * 30) % 2) * 4 - 2 : 0);
                Gfx.At(bossImg.rectTransform, bx, 520 - bs.y / 2 + 6, bs.x, bs.y);
                bool breath = boss.breathT > 0;
                bossImg.color = boss.hit > 0.5f ? new Color(1, 1, 1, 0.6f) : wind ? (Mathf.Floor(time * 12) % 2 == 0 ? DB.Hex("#ff6a6a") : Color.white)
                    : breath ? (Mathf.Floor(time * 10) % 2 == 0 ? DB.Hex("#ffb35a") : Color.white) : boss.armorT > 0 ? DB.Hex("#ffc0a8") : rage ? DB.Hex("#ffd0d0") : Color.white;
                bossName.text = boss.boss.n + (rage ? L.T(" (분노)") : ""); bossName.color = rage ? RED : INK;
                bossHpFill.anchorMax = new Vector2(Mathf.Clamp01(boss.hp / boss.max), 1);
                if (breath)
                {
                    promptTxt.gameObject.SetActive(true); promptTxt.text = L.T("브레스가 온다! 보호막으로 버텨!");
                    promptTxt.color = new Color(1, 0.55f, 0.24f, Mathf.Floor(time * 8) % 2 == 0 ? 1 : 0.6f);
                }
                if (wind)
                {
                    bangTxt.gameObject.SetActive(true); promptTxt.gameObject.SetActive(true);
                    Gfx.At(bangTxt.rectTransform, bx, 520 - bs.y - 30, 80, 80);
                    promptTxt.color = new Color(GOLD.r, GOLD.g, GOLD.b, Mathf.Floor(time * 8) % 2 == 0 ? 1 : 0.6f);
                }
                if (boss.stun > 0)
                    for (int k = 0; k < 3; k++)
                    {
                        float ang = time * 5 + k * 2.1f; stunStars[k].gameObject.SetActive(true);
                        Gfx.At(stunStars[k].rectTransform, bx + Mathf.Cos(ang) * 40, 520 - bs.y - 6 + Mathf.Sin(ang) * 8, 30, 30);
                    }
            }
        }

        // =====================================================================
        // 이펙트 (도트 사각형 불꽃 + 떠오르는 글자)
        // =====================================================================
        void Spark(float x, float y, float vx, float vy, float life, Color col, float size, bool smoke = false, bool gravity = true, RectTransform layer = null)
        {
            var f = sparkPool.Count > 0 ? sparkPool.Pop() : null;
            if (f == null) { f = new Fx(); f.img = Gfx.Img("Spark", fxLayer, col); f.rt = f.img.rectTransform; }
            f.rt.SetParent(layer != null ? layer : fxLayer, false); f.rt.SetAsLastSibling(); f.rt.anchorMin = f.rt.anchorMax = new Vector2(0, 1);
            f.rt.gameObject.SetActive(true); f.img.color = col;
            f.x = x; f.y = y; f.vx = vx; f.vy = vy; f.life = life; f.size = size; f.smoke = smoke; f.gravity = gravity && !smoke; f.txt = null;
            fxs.Add(f);
        }

        Fx FloatText(float x, float y, string s, Color col, int size = 20)
        {
            var f = textPool.Count > 0 ? textPool.Pop() : null;
            if (f == null) { f = new Fx(); f.txt = Gfx.Txt("FText", fxLayer, "", size, col); Gfx.PixShadow(f.txt, 2); f.rt = f.txt.rectTransform; f.rt.sizeDelta = new Vector2(240, 40); }
            f.rt.gameObject.SetActive(true); f.rt.SetAsLastSibling(); f.rt.anchorMin = f.rt.anchorMax = new Vector2(0, 1); f.txt.text = L.T(s); f.txt.color = col; f.txt.fontSize = Gfx.Snap(size);
            f.x = x; f.y = y; f.vx = 0; f.vy = -55; f.life = size > 24 ? 1.6f : 0.8f; f.gravity = false; f.smoke = false; f.key = null; f.age = 0;
            f.rt.anchoredPosition = new Vector2(x, -y);
            fxs.Add(f); return f;
        }

        /// 같은 대상(key)에 같은 칸(slot) 글자는 하나만: 금방 또 나오면 숫자를 합치고, 좀 지났으면 새 숫자로 바꿈
        void HitText(object key, int slot, float x, float y, float val, System.Func<float, string> fmt, Color col, int size, float window = 0.35f)
        {
            foreach (var o in fxs)
                if (o.txt != null && o.slot == slot && Equals(o.key, key))
                {
                    if (o.age < window) o.sum += val; else { o.sum = val; o.age = 0; o.y = y; }
                    o.txt.text = fmt(o.sum); o.txt.color = col; o.txt.fontSize = Gfx.Snap(size); o.life = 0.8f; o.x = x; return;
                }
            var f = FloatText(x, y, fmt(val), col, size); f.key = key; f.slot = slot; f.sum = val; f.life = 0.8f; f.vy = -38;
        }
        /// 그 근처에 이미 글자가 떠 있으면 true (막음·보호막 같은 작은 글자는 이때 안 띄움)
        bool Busy(float x) { foreach (var o in fxs) if (o.txt != null && o.y > 360 && Mathf.Abs(o.x - x) < 64) return true; return false; }

        void UpdateFx(float dt)
        {
            for (int i = fxs.Count - 1; i >= 0; i--)
            {
                var f = fxs[i];
                if (f.gravity) f.vy += 900 * dt;
                f.x += f.vx * dt; f.y += f.vy * dt; f.life -= dt; f.age += dt;
                if (f.life <= 0)
                {
                    f.key = null; f.rt.gameObject.SetActive(false); fxs.RemoveAt(i);
                    if (f.txt != null) textPool.Push(f); else sparkPool.Push(f);
                    continue;
                }
                // 3칸 격자에 맞춰 도트처럼
                f.rt.anchoredPosition = new Vector2(Mathf.Round(f.x / 3) * 3, -Mathf.Round(f.y / 3) * 3);
                float a = Mathf.Min(1, f.life * 2);
                if (f.txt != null) { var c = f.txt.color; c.a = a; f.txt.color = c; }
                else
                {
                    var c = f.img.color; c.a = f.smoke ? 0.5f * a : a; f.img.color = c;
                    float sz = f.smoke ? Mathf.Round(f.size * (1.8f - f.life) / 3) * 3 : f.size;
                    f.rt.sizeDelta = new Vector2(sz, sz);
                }
            }
        }
    }
}
