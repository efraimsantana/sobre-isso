import sys, os
import numpy as np
from PIL import Image

src, out = sys.argv[1], sys.argv[2]
os.makedirs(os.path.join(out, "icons"), exist_ok=True)

BLACK = (10, 10, 10)

def unmix(img):
    """Separa a arte do fundo branco: devolve RGBA com alpha real."""
    c = np.asarray(img.convert("RGB")).astype(np.float32)
    a = (255 - c.min(axis=2)) / 255.0
    a[a < 0.05] = 0
    a3 = a[..., None]
    with np.errstate(divide="ignore", invalid="ignore"):
        f = np.where(a3 > 0, (c - (1 - a3) * 255) / np.maximum(a3, 1e-6), 0)
    f = np.clip(f, 0, 255)
    return f, a

def to_rgba(f, a):
    return Image.fromarray(np.dstack([f, a * 255]).astype(np.uint8), "RGBA")

def bbox(a, y0=0, y1=None):
    sub = a[y0:y1]
    ys, xs = np.where(sub > 0.2)
    return xs.min(), ys.min() + y0, xs.max() + 1, ys.max() + 1 + y0

def invert_neutrals(f):
    """Pinta de branco o que é preto/cinza e mantém o laranja (versão para fundo escuro)."""
    g = f.copy()
    orange = (f[..., 0] - f[..., 2]) > 70
    g[~orange] = 255
    return g

def place(art, size, width_ratio, bg):
    canvas = Image.new("RGBA", (size, size), bg + (255,) if bg else (0, 0, 0, 0))
    w = int(size * width_ratio)
    h = int(art.height * w / art.width)
    art = art.resize((w, h), Image.LANCZOS)
    canvas.alpha_composite(art, ((size - w) // 2, (size - h) // 2))
    return canvas

img = Image.open(src)
f, a = unmix(img)

# Monograma "CN" (acima do texto) e logo completo
mx0, my0, mx1, my1 = bbox(a, 0, 1030)
lx0, ly0, lx1, ly1 = bbox(a)
pad = 40

mono_light = to_rgba(f, a).crop((mx0, my0, mx1, my1))
mono_dark = to_rgba(invert_neutrals(f), a).crop((mx0, my0, mx1, my1))
logo_light = to_rgba(f, a).crop((lx0 - pad, ly0 - pad, lx1 + pad, ly1 + pad))
logo_dark = to_rgba(invert_neutrals(f), a).crop((lx0 - pad, ly0 - pad, lx1 + pad, ly1 + pad))

mono_light.save(os.path.join(out, "monogram-light.png"))   # para fundo claro
mono_dark.save(os.path.join(out, "monogram-dark.png"))     # para fundo escuro
logo_light.save(os.path.join(out, "logo-light.png"))
logo_dark.save(os.path.join(out, "logo-dark.png"))

ic = os.path.join(out, "icons")
# Ícone principal: fundo preto, C branco, N laranja
place(mono_dark, 512, 0.84, BLACK).save(os.path.join(ic, "icon-512.png"))
place(mono_dark, 192, 0.84, BLACK).save(os.path.join(ic, "icon-192.png"))
# Maskable: arte dentro da zona segura (círculo de 80%)
place(mono_dark, 512, 0.70, BLACK).save(os.path.join(ic, "icon-maskable-512.png"))
place(mono_dark, 192, 0.70, BLACK).save(os.path.join(ic, "icon-maskable-192.png"))
# iOS não aceita transparência e arredonda sozinho
place(mono_dark, 180, 0.80, BLACK).convert("RGB").save(os.path.join(ic, "apple-touch-icon.png"))
# Favicons
fav = place(mono_dark, 256, 0.90, BLACK)
fav.save(os.path.join(ic, "favicon.ico"), sizes=[(16, 16), (32, 32), (48, 48)])
fav.resize((32, 32), Image.LANCZOS).save(os.path.join(ic, "favicon-32.png"))
# Variante clara (alternativa)
place(mono_light, 512, 0.84, (255, 255, 255)).save(os.path.join(ic, "icon-light-512.png"))
print("monograma", (mx0, my0, mx1, my1), "logo", (lx0, ly0, lx1, ly1))
