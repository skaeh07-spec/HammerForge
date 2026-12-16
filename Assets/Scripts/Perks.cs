using System.Collections.Generic;
using UnityEngine;

namespace HammerForge
{
    /// 한 판 안에서만 유지되는 강화 (보스 잡을 때마다 3개 중 1개 선택)
    public class PerkDef
    {
        public string id, n, d, icon; public int max; public Color col;
        public PerkDef(string id, string n, string d, string icon, int max, string col) { this.id = id; this.n = n; this.d = d; this.icon = icon; this.max = max; this.col = DB.Hex(col); }
    }

    public static class Perks
    {
        const string FORGE = "#ff8a3d", ATK = "#ff6a6a", DEF = "#6ab8ff", GOLDC = "#ffcf4a";

        public static readonly PerkDef[] All =
        {
            // 망치질
            new PerkDef("heat",    "달군 쇠",     "퍼펙트 1번마다 이번 웨이브 공격력 +6%", "furnace", 5, FORGE),
            new PerkDef("combo",   "연타 장인",   "SS 등급이면 강화 수치 2배",            "hammer",  1, FORGE),
            new PerkDef("wide",    "넓은 노란 칸", "망치질 노란 칸 +15%",                  "anvil",   3, FORGE),
            new PerkDef("slow",    "느긋한 손목", "망치질 막대 속도 -8%",                  "gear",    3, FORGE),
            // 공격
            new PerkDef("swift",   "날랜 손",     "전사·궁수 공격 속도 +10%",                       "w_hunt",  3, ATK),
            new PerkDef("crit",    "급소 단련",   "치명타 확률 +10% (최소 ×2)",            "w_spear", 4, ATK),
            new PerkDef("ember",   "불씨",        "때릴 때마다 3초간 불태움 (공격력 10%/초)", "w_flame", 3, ATK),
            new PerkDef("sweep",   "회오리 베기", "전사가 뒤에 있는 적도 20%만큼 벰",     "w_woodaxe", 3, ATK),
            new PerkDef("berserk", "광전사",      "체력 절반 이하일 때 전사·궁수 공속 +25%",    "hero",    3, ATK),
            // 생존
            new PerkDef("armor",   "두꺼운 갑옷", "파티 최대 체력 +25%",                       "chest",   4, DEF),
            new PerkDef("vamp",    "피의 날",     "준 피해의 3%만큼 회복",                 "w_fang",  4, DEF),
            new PerkDef("parry",   "철벽 막기",   "막기 성공하면 체력 20% 회복, 막기 피해 +50%", "w_knight", 3, DEF),
            new PerkDef("rest",    "숨 고르기",   "웨이브 클리어 회복 +15%",               "slime",   3, DEF),
            new PerkDef("revive",  "불사의 망치", "쓰러지면 한 번 체력 40%로 일어남",      "w_thunder", 1, DEF),
            // 골드
            new PerkDef("greed",   "황금 손",     "골드 +35%",                            "coin",    3, GOLDC),
        };

        public static PerkDef Get(string id) { foreach (var p in All) if (p.id == id) return p; return null; }

        /// 아직 최대가 아닌 것 중 서로 다른 3개
        public static List<PerkDef> Offer(Dictionary<string, int> owned, int n = 3)
        {
            var pool = new List<PerkDef>();
            foreach (var p in All) { owned.TryGetValue(p.id, out int lv); if (lv < p.max) pool.Add(p); }
            var res = new List<PerkDef>();
            while (res.Count < n && pool.Count > 0) { int k = Random.Range(0, pool.Count); res.Add(pool[k]); pool.RemoveAt(k); }
            return res;
        }
    }
}
