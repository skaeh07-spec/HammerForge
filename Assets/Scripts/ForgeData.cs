using System;
using System.Collections.Generic;
using UnityEngine;

namespace HammerForge
{
    public class WType
    {
        public string n; public float dmg, spd, cleave; // cleave: 뒤 몬스터도 같이 맞는 비율
        public WType(string n, float dmg, float spd, float cleave = 0) { this.n = n; this.dmg = dmg; this.spd = spd; this.cleave = cleave; }
    }

    public class Rarity
    {
        public string n; public float p, baseAtk; public Color col, hot;
    }

    public class Weapon
    {
        public string id, n, type, desc; public int r, cls;   // cls: 0 전사 1 궁수 2 힐러 3 서포터
        public float critP, critM, ls, dbl, burn, chain;
        public float heal, shield, aura, haste; public bool cleanse;
        // 전투 방식이 바뀌는 특수 효과
        public float guard, thorns, quake, chill, pierce, drain, root; public bool cheerOnly;
        public string set;   // 세트 이름 (불꽃 / 기사단 / 숲 / 폭풍 / 용)
    }

    public class Grade
    {
        public string n; public int min, enh; public Color col;
    }

    public class Upgrade
    {
        public string k, n, d; public float baseCost, growth; public int max;
        public int Cost(int l) => Mathf.RoundToInt(baseCost * Mathf.Pow(growth, l));
    }

    [Serializable]
    public class SaveData
    {
        public int gold = 100, hammer, fire, armor, pity, best, tickets, bosses, totalBosses;
        public string adDay = ""; public int adTk;   // 광고 뽑기권: 오늘 날짜, 오늘 받은 수   // bosses = 한 판 최고, totalBosses = 지금까지 잡은 보스 전부
        public string sel = "old", selBow = "oldbow", selStaff = "oldstaff", selFlag = "oldflag";
        public string Sel(int c) => c == 1 ? selBow : c == 2 ? selStaff : c == 3 ? selFlag : sel;
        public void SetSel(int c, string id) { if (c == 1) selBow = id; else if (c == 2) selStaff = id; else if (c == 3) selFlag = id; else sel = id; }
        public bool sound = true, haptic = true, music = true;
        public bool tutForge, tutBoss;
        public string lang = "";   // "" = 폰 언어 따라감
        public List<string> ownIds = new List<string> { "old" };
        public List<int> ownStars = new List<int> { 0 };
        public List<int> ownLv = new List<int>();   // 무기 강화 +N (골드로 올림), ownIds와 같은 순서
        public int Lv(string id) { int i = ownIds.IndexOf(id); return i < 0 || i >= ownLv.Count ? 0 : ownLv[i]; }
        public void SetLv(string id, int v) { int i = ownIds.IndexOf(id); if (i < 0) return; while (ownLv.Count < ownIds.Count) ownLv.Add(0); ownLv[i] = v; }

        public bool Owns(string id) => ownIds.Contains(id);
        public int Stars(string id) { int i = ownIds.IndexOf(id); return i < 0 ? -1 : ownStars[i]; }
        public void SetStars(string id, int s)
        {
            int i = ownIds.IndexOf(id);
            if (i < 0) { ownIds.Add(id); ownStars.Add(s); } else ownStars[i] = s;
        }
        public int Up(string k) => k == "hammer" ? hammer : k == "fire" ? fire : armor;
        public void AddUp(string k) { if (k == "hammer") hammer++; else if (k == "fire") fire++; else armor++; }

        const string Key = "hammerforge-save";
        public static SaveData Load()
        {
            try
            {
                var s = PlayerPrefs.GetString(Key, "");
                if (!string.IsNullOrEmpty(s)) { var d = JsonUtility.FromJson<SaveData>(s); if (d != null && d.ownIds != null && d.ownIds.Count > 0) { d.Starters(); if (d.totalBosses < d.bosses) d.totalBosses = d.bosses; return d; } }
            }
            catch (Exception) { }
            var n = new SaveData(); n.Starters(); return n;
        }
        // 동료 기본 무기 (예전 저장에도 넣어줌)
        public void Starters()
        {
            foreach (var id in new[] { "old", "oldbow", "oldstaff", "oldflag" }) if (!Owns(id)) SetStars(id, 0);
            if (string.IsNullOrEmpty(selBow)) selBow = "oldbow";
            if (string.IsNullOrEmpty(selStaff)) selStaff = "oldstaff";
            if (string.IsNullOrEmpty(selFlag)) selFlag = "oldflag";
        }
        public void Store() { PlayerPrefs.SetString(Key, JsonUtility.ToJson(this)); PlayerPrefs.Save(); }
    }

    public static class DB
    {
        static readonly Dictionary<string, Color> hexCache = new Dictionary<string, Color>();
        /// "#rrggbb" → 색 (한 번 읽은 건 기억해서 매 프레임 다시 안 읽음)
        public static Color Hex(string h)
        {
            if (hexCache.TryGetValue(h, out var c)) return c;
            ColorUtility.TryParseHtmlString(h, out c); hexCache[h] = c; return c;
        }

        public static readonly Dictionary<string, WType> Types = new Dictionary<string, WType>
        {
            // 공속 차이를 줄이고(대검 1.8→1.15초), 무거운 무기는 휩쓸기로 여러 마리를 같이 침
            { "단검", new WType("단검", 0.6f, 0.5f) }, { "검", new WType("검", 0.85f, 0.7f) }, { "창", new WType("창", 0.98f, 0.8f) },
            { "도끼", new WType("도끼", 1.1f, 0.9f, 0.3f) }, { "전투망치", new WType("전투망치", 1.3f, 1.05f, 0.4f) }, { "대검", new WType("대검", 1.45f, 1.15f, 0.5f) },
            // 동료 무기: 활 = 화살 간격, 지팡이 = 회복 간격, 깃발 = 보호막 간격
            { "활", new WType("활", 0.7f, 0.9f) }, { "방패", new WType("방패", 0.7f, 0.8f) }, { "지팡이", new WType("지팡이", 1f, 2.2f) }, { "깃발", new WType("깃발", 1f, 5f) }
        };

        public static readonly Rarity[] Rar =
        {
            new Rarity { n = "일반", p = 55f, baseAtk = 16, col = Hex("#b9a99a"), hot = Hex("#ff7a2e") },
            new Rarity { n = "희귀", p = 28f, baseAtk = 22, col = Hex("#6fb7ff"), hot = Hex("#9fd4ff") },
            new Rarity { n = "영웅", p = 12f, baseAtk = 30, col = Hex("#d48bff"), hot = Hex("#e6b0ff") },
            new Rarity { n = "전설", p = 4.5f, baseAtk = 46, col = Hex("#ffcf4a"), hot = Hex("#ffe38a") },
            new Rarity { n = "신화", p = 0.5f, baseAtk = 64, col = Hex("#ff4a6a"), hot = Hex("#ff8aa0") }
        };

        public static readonly Weapon[] Weapons =
        {
            new Weapon { id = "old", n = "낡은 검", type = "검", r = 0, desc = "특수 능력 없음" },
            new Weapon { id = "woodaxe", n = "나무 도끼", type = "도끼", r = 0, desc = "특수 능력 없음" },
            new Weapon { id = "hunt", n = "사냥 단검", type = "단검", r = 0, desc = "치명 10%", critP = 0.1f, critM = 2f },
            new Weapon { id = "spear", n = "강철 창", type = "창", r = 1, desc = "치명 15% ×2", critP = 0.15f, critM = 2f },
            new Weapon { id = "knight", set = "기사단", n = "기사의 검", type = "검", r = 1, desc = "흡혈 6%", ls = 0.06f },
            new Weapon { id = "maul", n = "돌 망치", type = "전투망치", r = 1, desc = "연쇄 30%", chain = 0.3f },
            new Weapon { id = "flame", set = "불꽃", n = "불꽃 도끼", type = "도끼", r = 2, desc = "화상 (3초)", burn = 0.25f },
            new Weapon { id = "twin", n = "쌍둥이 단검", type = "단검", r = 2, desc = "연타 35%", dbl = 0.35f },
            new Weapon { id = "mithril", n = "미스릴 대검", type = "대검", r = 3, desc = "치명 25% ×2.5", critP = 0.25f, critM = 2.5f },
            new Weapon { id = "thunder", set = "폭풍", n = "천둥 망치", type = "전투망치", r = 3, desc = "연쇄 60%", chain = 0.6f },
            new Weapon { id = "shield", set = "기사단", n = "기사 방패", type = "방패", r = 2, desc = "받는 피해 -25% · 맞으면 반격 60%", guard = 0.25f, thorns = 0.6f },
            new Weapon { id = "quake", n = "대지의 망치", type = "전투망치", r = 3, desc = "3번째 공격마다 모든 적에게 70%", quake = 0.7f },
            new Weapon { id = "fang", set = "용", n = "용의 송곳니", type = "대검", r = 4, desc = "흡혈 10% · 치명 20% ×3", ls = 0.1f, critP = 0.2f, critM = 3f },
            // 궁수
            new Weapon { id = "oldbow", n = "낡은 활", type = "활", cls = 1, r = 0, desc = "날아다니는 적에게 ×1.4" },
            new Weapon { id = "huntbow", n = "사냥꾼 활", type = "활", cls = 1, r = 1, desc = "치명 15% ×2", critP = 0.15f, critM = 2f },
            new Weapon { id = "elfbow", set = "숲", n = "엘프 장궁", type = "활", cls = 1, r = 2, desc = "연사 35%", dbl = 0.35f },
            new Weapon { id = "firebow", set = "불꽃", n = "불꽃 활", type = "활", cls = 1, r = 3, desc = "화상 (3초) · 연사 20%", burn = 0.3f, dbl = 0.2f },
            new Weapon { id = "frostbow", n = "서리 활", type = "활", cls = 1, r = 2, desc = "맞은 적은 공격이 0.4초 늦어짐", chill = 0.4f },
            new Weapon { id = "piercebow", n = "관통 활", type = "활", cls = 1, r = 3, desc = "화살이 모든 적을 뚫음 (뒤쪽 70%)", pierce = 0.7f },
            new Weapon { id = "dragonbow", set = "용", n = "용뼈 장궁", type = "활", cls = 1, r = 3, desc = "흡혈 6% · 치명 15% ×2.5", ls = 0.06f, critP = 0.15f, critM = 2.5f },
            new Weapon { id = "stormbow", set = "폭풍", n = "폭풍 활", type = "활", cls = 1, r = 4, desc = "연쇄 50% · 치명 20% ×2.5", chain = 0.5f, critP = 0.2f, critM = 2.5f },
            // 힐러
            new Weapon { id = "oldstaff", n = "견습 지팡이", type = "지팡이", cls = 2, r = 0, desc = "파티 체력 회복" },
            new Weapon { id = "herbstaff", set = "숲", n = "약초 지팡이", type = "지팡이", cls = 2, r = 1, desc = "회복할 때 독 해제", cleanse = true },
            new Weapon { id = "holystaff", set = "기사단", n = "성수 지팡이", type = "지팡이", cls = 2, r = 2, desc = "회복량 +40%", heal = 0.4f },
            new Weapon { id = "lifestaff", n = "생명의 홀", type = "지팡이", cls = 2, r = 3, desc = "회복량 +40% · 독 해제", heal = 0.4f, cleanse = true },
            new Weapon { id = "firestaff", set = "불꽃", n = "불꽃 지팡이", type = "지팡이", cls = 2, r = 2, desc = "회복할 때 모든 적에게 화상", burn = 0.3f },
            new Weapon { id = "bloodstaff", n = "피의 지팡이", type = "지팡이", cls = 2, r = 3, desc = "회복 대신 앞 적을 베고 그 70%만큼 회복", drain = 1.3f },
            new Weapon { id = "treestaff", set = "숲", n = "세계수 지팡이", type = "지팡이", cls = 2, r = 4, desc = "회복량 +80% · 독 해제", heal = 0.8f, cleanse = true },
            // 서포터
            new Weapon { id = "oldflag", n = "낡은 깃발", type = "깃발", cls = 3, r = 0, desc = "파티 보호막" },
            new Weapon { id = "knightflag", set = "기사단", n = "기사단 깃발", type = "깃발", cls = 3, r = 1, desc = "보호막 +40%", shield = 0.4f },
            new Weapon { id = "warflag", n = "전쟁 깃발", type = "깃발", cls = 3, r = 2, desc = "파티 공격력 +12%", aura = 0.12f },
            new Weapon { id = "kingflag", n = "왕의 깃발", type = "깃발", cls = 3, r = 3, desc = "파티 공격력 +15% · 보호막 +30%", aura = 0.15f, shield = 0.3f },
            new Weapon { id = "trapflag", set = "숲", n = "덩굴 깃발", type = "깃발", cls = 3, r = 2, desc = "보호막 대신 모든 적을 1.6초 묶음", root = 1.6f },
            new Weapon { id = "drum", set = "폭풍", n = "천둥 북", type = "깃발", cls = 3, r = 3, desc = "보호막 대신 항상 응원 (공격력 +25%)", cheerOnly = true },
            new Weapon { id = "horn", set = "용", n = "용기의 뿔피리", type = "깃발", cls = 3, r = 4, desc = "파티 공격력 +20% · 공속 +15%", aura = 0.2f, haste = 0.15f }
        };

        // 세트: 같은 세트 무기를 파티에 2개 / 3개 끼면 효과
        public class SetDef { public string tag, d2, d3; public Color col; }
        public static readonly SetDef[] Sets =
        {
            new SetDef { tag = "불꽃",   d2 = "화상 피해 2배",                 d3 = "화상이 모든 적에게 번짐",      col = Hex("#ff8a3d") },
            new SetDef { tag = "기사단", d2 = "받는 피해 -15%",                d3 = "웨이브 시작할 때 보호막 가득",  col = Hex("#6ab8ff") },
            new SetDef { tag = "숲",     d2 = "회복량 +30% · 궁수 공속 +15%",  d3 = "넘친 회복이 전부 보호막으로",   col = Hex("#7fd18b") },
            new SetDef { tag = "폭풍",   d2 = "연쇄가 2마리에게",              d3 = "전사·궁수 공속 +20%",          col = Hex("#d48bff") },
            new SetDef { tag = "용",     d2 = "흡혈 2배",                      d3 = "적을 잡을 때마다 체력 5% 회복", col = Hex("#ff4a5a") },
        };
        public static SetDef SetOf(string tag) { foreach (var x in Sets) if (x.tag == tag) return x; return null; }

        public static readonly string[] ClsN = { "전사", "궁수", "힐러", "서포터" };
        public static readonly string[] ClsSprite = { "hero", "hero_archer", "hero_healer", "hero_support" };
        public static readonly Color[] ClsCol = { Hex("#ff6a6a"), Hex("#7fd18b"), Hex("#6ab8ff"), Hex("#ffcf4a") };

        public static Weapon W(string id) { foreach (var w in Weapons) if (w.id == id) return w; return Weapons[0]; }

        public static readonly Grade[] Grades =
        {
            new Grade { n = "C", min = 0, enh = 1, col = Hex("#b9a99a") },
            new Grade { n = "B", min = 5, enh = 2, col = Hex("#7fd18b") },
            new Grade { n = "A", min = 8, enh = 3, col = Hex("#6fb7ff") },
            new Grade { n = "S", min = 11, enh = 5, col = Hex("#d48bff") },
            new Grade { n = "SS", min = 14, enh = 8, col = Hex("#ffcf4a") }
        };

        public static readonly Upgrade[] Ups =
        {
            new Upgrade { k = "hammer", n = "망치 손잡이", d = "타이밍 구간 +12%", baseCost = 40, growth = 1.6f, max = 8 },
            new Upgrade { k = "fire", n = "화로", d = "공격력 +20%", baseCost = 50, growth = 1.7f, max = 12 },
            new Upgrade { k = "armor", n = "파티 갑옷", d = "파티 체력 +25%", baseCost = 40, growth = 1.6f, max = 12 }
        };

        public const int Pity = 50;

        public static float WeaponAtk(Weapon w, int enh, SaveData s)
        {
            int st = Mathf.Max(0, s.Stars(w.id));
            return Rar[w.r].baseAtk * (1 + 0.25f * st) * (1 + LvBonus * s.Lv(w.id)) * (1 + 0.2f * s.fire) * (1 + 0.015f * s.ownIds.Count) * (1 + 0.12f * enh);
        }
        // 무기 강화: +1마다 기본 공격(회복·보호막도 같이) +10%, 최대 +10
        public const int MaxLv = 10; public const float LvBonus = 0.1f;
        public static int LvCost(Weapon w, int lv) => Mathf.RoundToInt((60 + 40 * w.r) * Mathf.Pow(1.45f, lv) / 10f) * 10;
        public static string TypeInfo(string type)
        {
            var t = Types[type];
            if (type == "지팡이") return L.F("지팡이 · {0}초마다 회복", t.spd.ToString("0.0#"));
            if (type == "깃발") return L.F("깃발 · {0}초마다 보호막", t.spd.ToString("0.#"));
            return L.T(type) + " " + L.F("{0}초", t.spd.ToString("0.0#")) + (t.cleave > 0 ? L.F(" · 휩쓸기 {0}%", Mathf.RoundToInt(t.cleave * 100)) : "");
        }
        public static float HeroMax(SaveData s) => 100f * (1 + 0.25f * s.armor);

        public static string StarStr(int n) => new string('★', Mathf.Clamp(n, 0, 5)) + new string('☆', 5 - Mathf.Clamp(n, 0, 5));

        public struct PullResult { public Weapon w; public string res; }

        public static PullResult RollOne(SaveData s, int pool = -1)   // pool: 0 전사, 1 동료, -1 전체
        {
            s.pity++;
            int r = 0;
            if (s.pity >= Pity) r = UnityEngine.Random.value < 0.1f ? 4 : 3;
            else
            {
                float x = UnityEngine.Random.value * 100f, cum = 0;
                for (int i = Rar.Length - 1; i >= 0; i--) { cum += Rar[i].p; if (x < cum) { r = i; break; } }
            }
            if (r >= 3) s.pity = 0;
            var list = new List<Weapon>(); foreach (var w in Weapons) if (w.r == r && (pool < 0 || (pool == 0) == (w.cls == 0))) list.Add(w);
            var pick = list[UnityEngine.Random.Range(0, list.Count)];
            string res;
            int cur = s.Stars(pick.id);
            if (cur < 0) { s.SetStars(pick.id, 0); res = "NEW"; }
            else if (cur < 5) { s.SetStars(pick.id, cur + 1); res = "★" + (cur + 1); }
            else { int g = 20 * (r + 1); s.gold += g; res = L.F("+{0}골드", g); }
            return new PullResult { w = pick, res = res };
        }
    }
}
