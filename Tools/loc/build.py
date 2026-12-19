"""번역표(strings.txt)와 일본어·중국어 폰트를 다시 만듦.
쓰는 법: pip install fonttools opencc-python-reimplemented
        python3 Tools/loc/build.py /path/to/fusion-pixel-font-12px-proportional-ttf 압축 푼 폴더
코드에 새 한국어 문장을 넣으면 translations.py에 번역을 추가하고 다시 돌리기."""
import glob, os, re, sys
sys.path.insert(0, os.path.dirname(__file__))
from translations import T
from opencc import OpenCC

ROOT = os.path.join(os.path.dirname(__file__), '..', '..')
os.chdir(ROOT)

def keys():
    out = []
    for f in sorted(glob.glob('Assets/Scripts/*.cs')):
        if f.endswith('Loc.cs'): continue
        for line in open(f, encoding='utf-8'):
            s = ''; i = 0; ins = False
            while i < len(line):
                c = line[i]
                if ins:
                    if c == '\\': s += line[i:i+2]; i += 2; continue
                    if c == '"': ins = False
                elif line[i:i+2] == '//': break
                elif c == '"': ins = True
                s += c; i += 1
            for m in re.finditer(r'"((?:[^"\\]|\\.)*)"', s):
                k = m.group(1)
                if re.search('[가-힣]', k) and k not in out: out.append(k)
    return out

cc = OpenCC('tw2sp')
rows = []
for k in keys():
    if k not in T: print('번역 없음:', k); continue
    en, ja, zt = T[k]; rows.append([k, en, ja, zt, cc.convert(zt)])
with open('Assets/Resources/Loc/strings.txt', 'w', encoding='utf-8') as f:
    f.write('# 번역표. 탭으로 구분: 한국어\t영어\t일본어\t번체(대만·홍콩)\t간체(중국). 줄바꿈은 \\n, {0}은 숫자 자리\n')
    for r in rows: f.write('\t'.join(r) + '\n')
print(len(rows), 'strings')

if len(sys.argv) > 1:
    from fontTools import subset
    from fontTools.ttLib import TTFont
    base = set(''.join(chr(c) for c in range(0x20, 0x7f)) + '★☆▶◀▸■→×·…%↑↓←')
    base |= set(re.findall(r'[^\x00-\x7f]', open('Assets/Scripts/Loc.cs', encoding='utf-8').read()))
    for name, ci in {'ja': 2, 'zh_hant': 3, 'zh_hans': 4}.items():
        chars = set(base)
        for r in rows: chars |= set(r[ci].replace('\\n', ''))
        f = TTFont(os.path.join(sys.argv[1], f'fusion-pixel-12px-proportional-{name}.ttf'))
        o = subset.Options(); o.layout_features = ['*']; o.name_IDs = ['*']; o.notdef_outline = True
        s = subset.Subsetter(o); s.populate(unicodes=[ord(c) for c in chars]); s.subset(f)
        f.save(f'Assets/Resources/Fonts/FusionPixel-{name}.ttf'); print(name, len(chars), 'glyphs')
