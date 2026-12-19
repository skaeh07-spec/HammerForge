using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace HammerForge
{
    /// 코드로 만드는 스프라이트, 폰트, UI 조립 도우미
    public static class Gfx
    {
        static Sprite square, circle, round;
        static Font font;
        static readonly Dictionary<string, Sprite> weaponCache = new Dictionary<string, Sprite>();

        public static Font Font
        {
            get
            {
                if (font == null)
                {
                    // 게임 폰트: Black Han Sans (OFL). 없는 글자(★ → 등)는 OS 폰트로 대체
                    // 일본어·중국어는 Galmuri에 없는 글자가 있어서 Fusion Pixel (OFL, 같은 12px 격자) 사용
                    string cjk = L.Cur == L.Lang.Ja ? "ja" : L.Cur == L.Lang.ZhHant ? "zh_hant" : L.Cur == L.Lang.ZhHans ? "zh_hans" : null;
                    if (cjk != null) { font = Resources.Load<Font>("Fonts/FusionPixel-" + cjk); if (font != null) { PointFilter(font); Font.textureRebuilt += f => { if (f == font) PointFilter(f); }; return font; } }
                    font = Resources.Load<Font>("Fonts/Galmuri11-Bold");
                    if (font == null) font = Resources.Load<Font>("Fonts/BlackHanSans-Regular");
                    // 프로젝트에 넣은 폰트 데이터 그대로 사용 (fontNames를 다른 이름으로 바꾸면 OS 폰트로 바뀌어버림)
                    if (font != null) { font.fontNames = new[] { "Galmuri11" }; PointFilter(font); Font.textureRebuilt += f => { if (f == font) PointFilter(f); }; return font; }
                    try { font = Font.CreateDynamicFontFromOSFont(new[] { "Apple SD Gothic Neo", "AppleSDGothicNeo-Bold", "Malgun Gothic", "Noto Sans CJK KR", "Arial" }, 32); }
                    catch (Exception) { }
                    if (font == null) font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
                }
                return font;
            }
        }

        /// 도트 폰트 글자 텍스처를 흐리지 않게 (글자 도트가 칸마다 같은 크기로 보이게)
        public static void ResetFont() { font = null; }

        static void PointFilter(Font f)
        {
            if (f != null && f.material != null && f.material.mainTexture != null) f.material.mainTexture.filterMode = FilterMode.Point;
        }

        public static Sprite Square
        {
            get
            {
                if (square == null)
                {
                    var t = new Texture2D(4, 4, TextureFormat.RGBA32, false);
                    var px = new Color32[16]; for (int i = 0; i < 16; i++) px[i] = new Color32(255, 255, 255, 255);
                    t.SetPixels32(px); t.Apply();
                    square = Sprite.Create(t, new Rect(0, 0, 4, 4), new Vector2(0.5f, 0.5f), 100);
                }
                return square;
            }
        }

        public static Sprite Circle
        {
            get
            {
                if (circle == null) circle = MakeRound(128, 64, false);
                return circle;
            }
        }

        static Sprite glow;
        /// 가운데서 바깥으로 부드럽게 사라지는 빛
        public static Sprite Glow
        {
            get
            {
                if (glow == null)
                {
                    const int N = 128;
                    var t = new Texture2D(N, N, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
                    var px = new Color32[N * N];
                    for (int y = 0; y < N; y++)
                        for (int x = 0; x < N; x++)
                        {
                            float d = Mathf.Clamp01(Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(N / 2f, N / 2f)) / (N / 2f));
                            float a = (1 - d) * (1 - d);
                            px[y * N + x] = new Color32(255, 255, 255, (byte)(a * 255));
                        }
                    t.SetPixels32(px); t.Apply();
                    glow = Sprite.Create(t, new Rect(0, 0, N, N), new Vector2(0.5f, 0.5f), 100);
                }
                return glow;
            }
        }

        /// 9-slice 둥근 사각형 (Image.type = Sliced 로 쓰기)
        public static Sprite Round
        {
            get
            {
                if (round == null) round = MakeRound(64, 16, true);
                return round;
            }
        }

        static Sprite MakeRound(int size, int radius, bool sliced)
        {
            var t = new Texture2D(size, size, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            var px = new Color32[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float cx = Mathf.Clamp(x + 0.5f, radius, size - radius), cy = Mathf.Clamp(y + 0.5f, radius, size - radius);
                    float d = Mathf.Sqrt((x + 0.5f - cx) * (x + 0.5f - cx) + (y + 0.5f - cy) * (y + 0.5f - cy));
                    byte a = (byte)(Mathf.Clamp01(radius - d + 0.5f) * 255);
                    px[y * size + x] = new Color32(255, 255, 255, a);
                }
            t.SetPixels32(px); t.Apply();
            var border = sliced ? new Vector4(radius, radius, radius, radius) : Vector4.zero;
            return Sprite.Create(t, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100, 0, SpriteMeshType.FullRect, border);
        }

        // ---------- 무기 그림 ----------
        static List<Vector2[]> WeaponPolys(string type)
        {
            var l = new List<Vector2[]>();
            Vector2 V(float x, float y) => new Vector2(x, y);
            switch (type)
            {
                case "단검": l.Add(new[] { V(-4, 8), V(0, -14), V(4, 8) }); break;
                case "검": l.Add(new[] { V(-4, 8), V(-4, -26), V(0, -34), V(4, -26), V(4, 8) }); break;
                case "창":
                    l.Add(new[] { V(-2, -30), V(2, -30), V(2, 10), V(-2, 10) });
                    l.Add(new[] { V(-6, -30), V(0, -44), V(6, -30) }); break;
                case "도끼":
                    l.Add(new[] { V(-2, -26), V(2, -26), V(2, 10), V(-2, 10) });
                    var axe = new List<Vector2> { V(2, -26) };
                    for (int i = 1; i <= 8; i++)
                    {
                        float t = i / 8f, u = 1 - t; // 2차 베지어 (2,-26)-(22,-20)-(18,-4)
                        axe.Add(V(u * u * 2 + 2 * u * t * 22 + t * t * 18, u * u * -26 + 2 * u * t * -20 + t * t * -4));
                    }
                    axe.Add(V(2, -10)); l.Add(axe.ToArray()); break;
                case "전투망치":
                    l.Add(new[] { V(-2, -22), V(2, -22), V(2, 10), V(-2, 10) });
                    l.Add(new[] { V(-14, -32), V(14, -32), V(14, -18), V(-14, -18) }); break;
                default:
                    l.Add(new[] { V(-7, 8), V(-7, -36), V(0, -46), V(7, -36), V(7, 8) }); break;
            }
            return l;
        }

        static bool InPoly(Vector2[] p, Vector2 q)
        {
            bool c = false;
            for (int i = 0, j = p.Length - 1; i < p.Length; j = i++)
                if (((p[i].y > q.y) != (p[j].y > q.y)) && (q.x < (p[j].x - p[i].x) * (q.y - p[i].y) / (p[j].y - p[i].y) + p[i].x)) c = !c;
            return c;
        }

        /// 무기 아이콘 (96x96). 손잡이·날·가드를 다각형으로 채움
        public static Sprite WeaponSprite(string type, Color blade)
        {
            string key = type + ColorUtility.ToHtmlStringRGB(blade);
            if (weaponCache.TryGetValue(key, out var s)) return s;
            const int N = 96; const float scale = 1.2f, rot = -0.6f;
            var blades = WeaponPolys(type);
            var handle = new[] { new Vector2(-3, 8), new Vector2(3, 8), new Vector2(3, 30), new Vector2(-3, 30) };
            var guard = new[] { new Vector2(-9, 6), new Vector2(9, 6), new Vector2(9, 10), new Vector2(-9, 10) };
            Color hc = DB.Hex("#6b4226"), gc = DB.Hex("#c9a24a"), edge = new Color(0, 0, 0, 0.45f);
            float cs = Mathf.Cos(-rot), sn = Mathf.Sin(-rot);
            var t = new Texture2D(N, N, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            var px = new Color[N * N];
            for (int y = 0; y < N; y++)
                for (int x = 0; x < N; x++)
                {
                    Color acc = Color.clear;
                    for (int sy = 0; sy < 2; sy++)
                        for (int sx = 0; sx < 2; sx++)
                        {
                            // 텍스처 좌표 → 무기 좌표 (중심 (50,50), y 아래 방향)
                            float wx = x + 0.25f + sx * 0.5f - 50, wy = (N - 1 - y) + 0.25f + sy * 0.5f - 50;
                            wx /= scale; wy /= scale;
                            var q = new Vector2(wx * cs - wy * sn, wx * sn + wy * cs);
                            Color c = Color.clear;
                            if (InPoly(handle, q)) c = hc;
                            foreach (var p in blades) if (InPoly(p, q)) c = blade;
                            if (InPoly(guard, q)) c = gc;
                            if (c.a > 0)
                            {
                                // 가장자리 살짝 어둡게
                                bool rim = false;
                                foreach (var p in blades)
                                    if (InPoly(p, q) && (!InPoly(p, q + new Vector2(0.9f, 0)) || !InPoly(p, q - new Vector2(0.9f, 0)) || !InPoly(p, q + new Vector2(0, 0.9f)) || !InPoly(p, q - new Vector2(0, 0.9f)))) rim = true;
                                if (rim) c = Color.Lerp(c, edge, 0.5f); c.a = 1;
                            }
                            acc += c * 0.25f;
                        }
                    px[y * N + x] = acc.a > 0 ? new Color(acc.r / acc.a, acc.g / acc.a, acc.b / acc.a, acc.a) : Color.clear;
                }
            t.SetPixels(px); t.Apply();
            s = Sprite.Create(t, new Rect(0, 0, N, N), new Vector2(0.5f, 0.5f), 100);
            weaponCache[key] = s;
            return s;
        }

        // ---------- 도트 스프라이트 (Resources/Sprites) ----------
        static readonly Dictionary<string, Sprite> pix = new Dictionary<string, Sprite>();
        public static Sprite Pix(string n)
        {
            if (!pix.TryGetValue(n, out var s)) { s = Resources.Load<Sprite>("Sprites/" + n); pix[n] = s; }
            return s;
        }
        public static Sprite WeaponIcon(string id) => Pix("w_" + id);
        static Sprite OrSquare(Sprite s) => s != null ? s : Square;

        /// 도트 그림 한 장. scale = 도트 한 칸이 UI 몇 칸인지
        public static Image PixImg(string name, Transform parent, string sprite, float scale)
        {
            var i = Img(name, parent, Color.white, Pix(sprite));
            if (i.sprite != null) i.rectTransform.sizeDelta = i.sprite.rect.size * scale;
            i.preserveAspect = true;
            return i;
        }
        /// 글이 폭 w 안에서 줄바꿈될 때 필요한 높이
        public static float PrefH(Text t, string s, float w)
        {
            var set = t.GetGenerationSettings(new Vector2(w, 0)); set.verticalOverflow = VerticalWrapMode.Overflow;
            return t.cachedTextGeneratorForLayout.GetPreferredHeight(s, set) / t.pixelsPerUnit;
        }

        public static void SetPix(Image i, string sprite, float scale)
        {
            i.sprite = Pix(sprite);
            if (i.sprite != null) i.rectTransform.sizeDelta = i.sprite.rect.size * scale;
        }

        /// 도트 테두리 패널 (검은 1칸 테두리 + 위 밝게/아래 어둡게). frame / frame_sel(주황) / frame_gold / frame_flat
        public static Image Frame(string name, Transform parent, Color fill, string sprite = "frame", float texel = 3)
        {
            var i = Img(name, parent, fill, OrSquare(Pix(sprite)));
            i.type = Image.Type.Sliced; i.pixelsPerUnitMultiplier = 1f / texel;
            return i;
        }

        /// 반복 타일 (벽돌 벽, 바닥)
        public static Image Tiled(string name, Transform parent, string sprite, float texel)
        {
            var i = Img(name, parent, Color.white, OrSquare(Pix(sprite)));
            i.type = Image.Type.Tiled; i.pixelsPerUnitMultiplier = 1f / texel;
            return i;
        }

        public static void PixShadow(Text t, float d = 3)
        {
            var sh = t.gameObject.AddComponent<Shadow>(); sh.effectColor = DB.Hex("#0d070b"); sh.effectDistance = new Vector2(d, -d);
        }

        // ---------- UI 조립 ----------
        public static RectTransform Rect(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            return (RectTransform)go.transform;
        }

        public static void Stretch(RectTransform r)
        {
            r.anchorMin = Vector2.zero; r.anchorMax = Vector2.one; r.offsetMin = Vector2.zero; r.offsetMax = Vector2.zero;
        }

        /// 무대(400x760, 왼쪽 위 원점, y 아래) 좌표로 가운데 배치
        public static void At(RectTransform r, float x, float y, float w, float h)
        {
            r.anchorMin = r.anchorMax = new Vector2(0, 1); r.pivot = new Vector2(0.5f, 0.5f);
            r.anchoredPosition = new Vector2(x, -y); r.sizeDelta = new Vector2(w, h);
        }

        public static Image Img(string name, Transform parent, Color c, Sprite sp = null, bool sliced = false)
        {
            var r = Rect(name, parent);
            var i = r.gameObject.AddComponent<Image>();
            i.sprite = sp ?? Square; i.color = c; i.raycastTarget = false;
            if (sliced) { i.type = Image.Type.Sliced; i.pixelsPerUnitMultiplier = 2.5f; }
            return i;
        }

        /// 글자 크기는 몇 단계로만 씀 (12 / 16 / 20 / 28 / 40 / 64)
        static readonly int[] Steps = { 12, 16, 20, 28, 40, 64 };
        public static int Snap(int size)
        {
            int best = Steps[0];
            foreach (var st in Steps) if (Mathf.Abs(st - size) <= Mathf.Abs(best - size)) best = st;
            return best;
        }

        public static Text Txt(string name, Transform parent, string s, int size, Color c, TextAnchor a = TextAnchor.MiddleCenter)
        {
            size = Snap(size);
            var r = Rect(name, parent);
            var t = r.gameObject.AddComponent<Text>();
            t.font = Font; t.text = L.T(s); t.fontSize = size; t.color = c; t.alignment = a; t.raycastTarget = false;
            t.supportRichText = true; t.horizontalOverflow = HorizontalWrapMode.Overflow; t.verticalOverflow = VerticalWrapMode.Overflow;
            return t;
        }

        /// 테두리 있는 패널 (도트). border를 주면 그 색 테두리 + 안쪽 채움 두 겹으로 그림 (안 주면 검은 테두리 한 겹)
        public static Image Panel(string name, Transform parent, Color fill, Color? border = null, string sprite = "frame")
        {
            if (!border.HasValue) return Frame(name, parent, fill, sprite);
            var outer = Frame(name, parent, border.Value, "frame_ring");   // 모서리가 둥근 테두리 (안쪽 버튼 모서리로 색이 삐져나와 점처럼 보이던 것 없앰)
            var inner = Frame("Fill", outer.transform, fill, sprite);
            Stretch(inner.rectTransform); inner.rectTransform.offsetMin = new Vector2(3, 3); inner.rectTransform.offsetMax = new Vector2(-3, -3);
            return outer;
        }

        /// 선택 표시: 버튼 위 가운데에 금색 ▼ (테두리 대신)
        public static Image SelMark(Transform parent)
        {
            var m = PixImg("Sel", parent, "mark_down", 2);
            var r = m.rectTransform; r.anchorMin = r.anchorMax = new Vector2(0.5f, 1); r.pivot = new Vector2(0.5f, 0); r.anchoredPosition = new Vector2(0, -4);
            return m;
        }

        public static Button Btn(string name, Transform parent, string label, int size, Color bg, Color fg, Action onClick, Color? border = null)
        {
            var img = Panel(name, parent, bg, border, "frame_btn");
            img.raycastTarget = true;
            var b = img.gameObject.AddComponent<Button>();
            var fillImg = border.HasValue && img.transform.childCount > 0 ? img.transform.GetChild(0).GetComponent<Image>() : img;
            b.targetGraphic = fillImg;
            var cb = b.colors; cb.pressedColor = new Color(0.92f, 0.92f, 0.92f); cb.disabledColor = new Color(0.55f, 0.55f, 0.55f, 0.7f); b.colors = cb;
            var pf = img.gameObject.AddComponent<PressFx>(); pf.fill = fillImg; pf.btn = b;
            b.onClick.AddListener(() => { Sfx.Play("button", 0.6f); onClick?.Invoke(); });
            var t = Txt("Label", img.transform, label, size, fg);
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            Stretch(t.rectTransform);
            return b;
        }

        public static LayoutElement LE(Component c, float prefH = -1, float prefW = -1)
        {
            if (!c.gameObject.TryGetComponent<LayoutElement>(out var le)) le = c.gameObject.AddComponent<LayoutElement>();
            if (prefH >= 0) le.preferredHeight = prefH;
            if (prefW >= 0) le.preferredWidth = prefW;
            return le;
        }

        public static string Col(Color c) => "#" + ColorUtility.ToHtmlStringRGB(c);
    }

    /// 화면 아무 데나 눌렀을 때 (망치질)
    /// 버튼을 누르면 살짝 작아지고 턱이 사라짐 (눌리는 느낌)
    public class PressFx : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerExitHandler
    {
        public Image fill; public Button btn; bool down; float k = 1;
        public void OnPointerDown(PointerEventData e) { if (btn != null && !btn.interactable) return; down = true; Swap(); }
        public void OnPointerUp(PointerEventData e) { down = false; Swap(); }
        public void OnPointerExit(PointerEventData e) { down = false; Swap(); }
        void Swap() { if (fill != null) fill.sprite = Gfx.Pix(down ? "frame_btn_down" : "frame_btn"); }
        void OnDisable() { down = false; k = 1; transform.localScale = Vector3.one; Swap(); }
        void Update()
        {
            float target = down ? 0.94f : 1f;
            if (Mathf.Abs(k - target) < 0.001f) return;
            k = Mathf.MoveTowards(k, target, Time.unscaledDeltaTime * (down ? 1.6f : 0.8f));
            transform.localScale = new Vector3(k, k, 1);
        }
    }

    public class TapCatcher : MonoBehaviour, IPointerDownHandler
    {
        public Action onDown;
        public void OnPointerDown(PointerEventData e) => onDown?.Invoke();
    }
}
