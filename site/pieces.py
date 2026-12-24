# Puts the pieces of the program into the pictures the 3D scenes use: python pieces.py <folder with the raw pictures>
import json, os, sys
from PIL import Image
raw = os.path.abspath(sys.argv[1]); os.chdir(os.path.dirname(os.path.abspath(__file__))); S = 2048
pic = lambda n: Image.open(os.path.join(raw, n))
class Atlas:
    def __init__(s, k, alpha=False): s.k, s.m, s.im = k, {}, Image.new('RGBA' if alpha else 'RGB', (S, S), (0, 0, 0, 0) if alpha else (32, 32, 32))
    def put(s, n, im, x, y, w=None):
        if w: im = im.resize((w, round(im.height * w / im.width)), Image.LANCZOS)
        assert x + im.width <= S and y + im.height <= S, (n, x, y, im.size)
        if s.im.mode == 'RGB': im = flat(im); s.im.paste(im.resize((im.width + 2, im.height + 2)), (x - 1, y - 1))
        s.im.paste(im, (x, y)); s.m[n] = {'a': s.k, 'u': [x, y, im.width, im.height]}; return im.height
    def save(s, f, q=88): s.im.save('src/pictures/' + f, quality=q, method=6); print(f, os.path.getsize('src/pictures/' + f) >> 10, 'KB')
def flat(im):  # a window has round corners: behind them its own ground
    if im.mode != 'RGBA': return im.convert('RGB')
    g = im.getpixel((im.width // 2, 6))[:3]; b = Image.new('RGB', im.size, g); b.paste(im, (0, 0), im); return b
D = Atlas('D', True); D.put('signs', pic('en-dark-signs.png').convert('RGBA'), 0, 0); f = pic('en-dark-forms.png').convert('RGBA')
for i in range(8): D.put('form%d' % i, f.crop((i % 4 * 512, i // 4 * 440, i % 4 * 512 + 512, i // 4 * 440 + 440)), i % 4 * 512, 1124 + i // 4 * 442)
D.save('signs.webp', 90); names = json.load(open(os.path.join(raw, 'signs.json'), encoding='utf-8-sig'))
for l, o in (('en', 'ar'), ('ar', 'en')):
    full, base, r = pic(l + '-dark-folders2.png'), pic(l + '-dark-base.png'), json.load(open(os.path.join(raw, l + '-rects.json'), encoding='utf-8-sig'))
    A, B, C = Atlas('A'), Atlas('B'), Atlas('C'); A.put('base', base, 1, 1, 1400); at = {'list': (1, 1106), 'opts': (1, 1790), 'stage': (750, 1106), 'color': (750, 1276), 'sym': (750, 1518), 'ways': (750, 1710), 'apply': (750, 1796)}
    for n, (x, y) in at.items(): a = r[n]; c = full.crop([round(v * 2) for v in (a[0], a[1], a[0] + a[2], a[1] + a[3])]); A.put(n, c, x, y, round(a[2] * 1.4))
    A.put('forms', pic(l + '-dark-shapes-card.png'), 1406, 1, 640); A.put('colors', pic(l + '-dark-colors-card.png'), 1406, 450, 560); A.put('letters', pic(l + '-dark-letters-card.png'), 1230, 1330, 600)
    for i, n in enumerate(('library', 'history', 'converter', 'settings')): B.put(n, pic('%s-dark-%s.png' % (l, n)), 1 + i % 2 * 1024, 1 + i // 2 * 806, 1020)
    for i in range(5): B.put('photo%d' % i, pic('photo%d.jpg' % i), 2 + i * 406, 1616, 402)
    for i, n in enumerate((l + '-dark-library', o + '-light-folders2', o + '-dark-folders2', l + '-light-folders2')): C.put('look%d' % i, pic(n + '.png'), 1 + i % 2 * 1024, 1 + i // 2 * 806, 1020)
    g = Image.open('src/pictures/logo.png').convert('RGBA'); b = Image.new('RGBA', (400, 400), (17, 30, 42, 255)); w = 250; g = g.resize((w, round(g.height * w / g.width)), Image.LANCZOS); b.paste(g, (75, 208 - g.height // 2), g); C.put('logo', b, 2, 1618)
    for a in (A, B, C): a.save('pieces-%s-%s.webp' % (l, a.k.lower()))
    m = {**A.m, **B.m, **C.m, **D.m}; pos = {n: [round(v, 1) for v in r[n]] for n in at}; pos['base'] = [0, 0, 1000, 786]
    json.dump({'map': m, 'pos': pos, 'signs': names}, open('src/pictures/pieces-%s.json' % l, 'w', encoding='utf-8'), ensure_ascii=False, separators=(',', ':'))
