using System.Collections.Generic;
using UnityEngine;

namespace HammerForge
{
    /// 번역. 코드에는 한국어 원문을 그대로 쓰고, 화면에 보일 때 L.T(원문)으로 바꿈
    /// 번역표: Assets/Resources/Loc/strings.txt (탭으로 구분: 한국어, 영어, 일본어, 번체, 간체. 줄바꿈은 \n)
    public static class L
    {
        public enum Lang { Ko, En, Ja, ZhHant, ZhHans }
        public static readonly string[] Names = { "한국어", "English", "日本語", "繁體中文", "简体中文" };
        public static Lang Cur = Lang.Ko;
        static Dictionary<string, string[]> map;

        /// 저장된 언어("" = 폰 언어 따라감)로 정함
        public static void Init(string saved)
        {
            Cur = Parse(saved);
            Load();
            ApplyData();
        }

        public static Lang Parse(string s)
        {
            for (int i = 0; i < Names.Length; i++) if (((Lang)i).ToString() == s) return (Lang)i;
            switch (Application.systemLanguage)
            {
                case SystemLanguage.Korean: return Lang.Ko;
                case SystemLanguage.Japanese: return Lang.Ja;
                case SystemLanguage.ChineseTraditional: return Lang.ZhHant;
                case SystemLanguage.ChineseSimplified:
                case SystemLanguage.Chinese: return Lang.ZhHans;
                default: return Lang.En;
            }
        }

        static void Load()
        {
            if (map != null) return;
            map = new Dictionary<string, string[]>();
            var ta = Resources.Load<TextAsset>("Loc/strings");
            if (ta == null) return;
            foreach (var raw in ta.text.Split('\n'))
            {
                var line = raw.TrimEnd('\r');
                if (line.Length == 0 || line[0] == '#') continue;
                var c = line.Split('\t');
                if (c.Length < 2) continue;
                var a = new string[4];
                for (int i = 0; i < 4; i++) a[i] = i + 1 < c.Length ? c[i + 1].Replace("\\n", "\n") : "";
                map[c[0].Replace("\\n", "\n")] = a;
            }
        }

        public static string T(string ko)
        {
            if (Cur == Lang.Ko || string.IsNullOrEmpty(ko) || map == null) return ko;
            if (map.TryGetValue(ko, out var a))
            {
                var s = a[(int)Cur - 1];
                if (string.IsNullOrEmpty(s) && Cur == Lang.ZhHans) s = a[2];   // 간체가 비어 있으면 번체
                if (!string.IsNullOrEmpty(s)) return s;
                if (!string.IsNullOrEmpty(a[0])) return a[0];   // 없으면 영어
            }
            return ko;
        }

        /// 숫자 들어가는 문장: L.F("웨이브 {0}", n)
        public static string F(string ko, params object[] args) => string.Format(T(ko), args);

        // 메뉴 로고: 작은 줄 + 하나씩 떨어지는 큰 글자
        public static string LogoSmall => new[] { "망치 한 방", "ONE-HIT HAMMER", "ハンマー一撃", "一錘定音", "一锤定音" }[(int)Cur];
        public static string[] LogoBig => new[] {
            new[] { "대", "장", "간" }, new[] { "F", "O", "R", "G", "E" }, new[] { "鍛", "冶", "屋" }, new[] { "打", "鐵", "鋪" }, new[] { "打", "铁", "铺" } }[(int)Cur];

        public static bool Cjk => Cur == Lang.Ja || Cur == Lang.ZhHant || Cur == Lang.ZhHans;
        public static bool Spaced => Cur == Lang.Ko || Cur == Lang.En;   // 단어 사이 띄어쓰기를 쓰는 언어

        // 데이터(무기 이름, 설명 등)는 시작할 때 한 번 바꿔 둠. 원문은 따로 보관해서 언어를 바꿔도 다시 번역됨
        static List<string> orig;
        static void ApplyData()
        {
            bool first = orig == null; if (first) orig = new List<string>();
            int k = 0;
            string X(string s) { if (first) orig.Add(s); return T(orig[k++]); }
            foreach (var w in DB.Weapons) { w.n = X(w.n); w.desc = X(w.desc); }
            foreach (var r in DB.Rar) r.n = X(r.n);
            foreach (var u in DB.Ups) { u.n = X(u.n); u.d = X(u.d); }
            foreach (var s in DB.Sets) { s.d2 = X(s.d2); s.d3 = X(s.d3); }
            for (int i = 0; i < DB.ClsN.Length; i++) DB.ClsN[i] = X(DB.ClsN[i]);
            foreach (var p in Perks.All) { p.n = X(p.n); p.d = X(p.d); }
            Game.LocalizeDefs(X);
        }
    }
}
