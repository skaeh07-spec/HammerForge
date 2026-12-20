"""전투 배경(밤 숲)과 얇은 고리 이펙트를 도트 PNG로 만듦. 쓰는 법: python3 Tools/art/battle_bg.py
배경 한 도트 = 화면 4칸. 120x210 도트, 땅은 위에서 104번째 줄 (Game.cs BuildFight 근처 좌표와 맞춤)"""
import math, os, random, struct, zlib
OUT = os.path.join(os.path.dirname(__file__), '..', '..', 'Assets', 'Resources', 'Sprites')
W, H, G = 120, 210, 104

def rgb(h): return tuple(int(h[i:i+2], 16) for i in (1, 3, 5)) + (255,)
def save(name, w, h, px):
    raw = b''.join(b'\0' + b''.join(bytes(px[y*w+x]) for x in range(w)) for y in range(h))
    ch = lambda t, d: struct.pack('>I', len(d)) + t + d + struct.pack('>I', zlib.crc32(t + d))
    with open(os.path.join(OUT, name), 'wb') as f:
        f.write(b'\x89PNG\r\n\x1a\n' + ch(b'IHDR', struct.pack('>IIBBBBB', w, h, 8, 6, 0, 0, 0)) + ch(b'IDAT', zlib.compress(raw, 9)) + ch(b'IEND', b''))

def forest():
    r = random.Random(7); px = [rgb('#141a33')] * (W * H)
    def p(x, y, w, h, c):
        for yy in range(max(0, int(y)), min(H, int(y + h))):
            for xx in range(max(0, int(x)), min(W, int(x + w))): px[yy*W+xx] = c
    sky = [rgb(c) for c in ('#11162b', '#141a33', '#18203d', '#1d2848', '#243253', '#2c3d5d')]
    for y in range(G):
        for x in range(W):
            k = y / G * len(sky); i = int(k)
            if k - i > 0.88 and (x + y) % 2 == 0: i = min(i + 1, len(sky) - 1)   # 경계는 체크무늬로 섞음
            px[y*W+x] = sky[i]
    for _ in range(46): p(r.randrange(W), r.randrange(2, 58), 1, 1, rgb('#fff3c0' if r.random() < .3 else '#7f8fc0'))
    mx, my = 90, 30                                                        # 달
    for y in range(my - 16, my + 17):
        for x in range(mx - 16, mx + 17):
            d = math.hypot(x - mx, y - my)
            if d < 7.3: px[y*W+x] = rgb('#fff6d8') if math.hypot(x - mx + 1.5, y - my + 1.5) < 5.9 else rgb('#e8d9a8')
            elif d < 15.5:
                a = .16 if d < 11 else .07; o = px[y*W+x]; px[y*W+x] = tuple(int(o[i]*(1-a) + (255, 240, 190)[i]*a) for i in range(3)) + (255,)
    for x, y in ((mx - 3, my + 1), (mx + 2, my - 3), (mx + 1, my + 3)): p(x, y, 2, 1, rgb('#e8d9a8'))
    for cx, cy, w in ((18, 22, 16), (62, 14, 12), (104, 46, 14)):            # 구름
        p(cx, cy, w, 2, rgb('#2a3658')); p(cx + 3, cy - 1, w - 7, 1, rgb('#2a3658')); p(cx + 2, cy + 2, w - 5, 1, rgb('#222d4d'))
    def tree(cx, base, tiers, w, body, hi, dark):
        p(cx - 1, base - 4, 2, 4, rgb('#1a1420'))
        top = base - 4 - tiers * int(w * .42) - 3
        for t in range(tiers):
            ww = w * (.5 + .5 * (t + 1) / tiers); y0 = top + t * int(w * .42); hh = int(w * .42) + 4
            for k in range(hh):
                half = max(0, round(ww / 2 * (k + 1) / hh)); y = y0 + k
                p(cx - half, y, half * 2 + 1, 1, body)
                p(cx - half, y, max(1, half // 3), 1, hi)
                if k >= hh - 2: p(cx - half + 1, y, half * 2 - 1, 1, dark)
    for i in range(12): tree(4 + i * 11 + r.randrange(-2, 3), G, 3, 13 + i * 5 % 4, rgb('#1b2c40'), rgb('#213650'), rgb('#182638'))
    for i, x in enumerate((3, 25, 58, 86, 117)): tree(x, G + 1, 4, 18 + i % 2 * 3, rgb('#1c3a35'), rgb('#2a5446'), rgb('#162e2c'))
    p(0, G, W, H - G, rgb('#2a2a24')); p(0, G, W, 2, rgb('#4f8a4a')); p(0, G + 2, W, 1, rgb('#2f5a38'))
    for x in range(W):
        if r.random() < .45: p(x, G - 1, 1, 1, rgb('#6cab58'))
        if r.random() < .35: p(x, G + 3, 1, 1, rgb('#2f5a38'))
    for _ in range(150): p(r.randrange(W), G + 5 + r.randrange(H - G - 5), 1 + r.randrange(4), 1, rgb('#34342b' if r.random() < .5 else '#22221e'))
    for _ in range(14):
        x, y = r.randrange(W), G + 7 + r.randrange(H - G - 9); p(x, y, 2, 1, rgb('#4a4a40')); p(x, y + 1, 2, 1, rgb('#1c1c18'))
    save('bg_forest.png', W, H, px)

def ring():
    n = 32; c = (n - 1) / 2
    save('fx_ring_thin.png', n, n, [(255, 255, 255, 255 if abs(math.hypot(x - c, y - c) - 14.6) < .55 else 0) for y in range(n) for x in range(n)])

forest(); ring()
