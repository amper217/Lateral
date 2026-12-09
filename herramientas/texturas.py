# Texturas de los fondos de material de Lateral (madera, agua, metal, tierra, lava y hielo).
# Se dibujan a 512x512, repetibles (en mosaico sin costura), y se guardan en arte\texturas\ a 320x320 en JPG.
#   python herramientas\texturas.py        (necesita numpy y Pillow)
# La veta de madera y el cepillado del metal van a lo largo de la barra vertical (eje y);
# la barra horizontal es la vertical girada, así que ahí quedan a lo largo también.
import numpy as np
from PIL import Image, ImageFilter
import os, sys

N = 512
SAL = os.path.join(os.path.dirname(os.path.dirname(os.path.abspath(__file__))), 'arte', 'texturas')
rng = np.random.default_rng(7)


def ruido(beta=2.0, sx=1.0, sy=1.0, semilla=None):
    """Ruido fraccional repetible (síntesis espectral). sx/sy estiran el grano por eje."""
    r = np.random.default_rng(semilla) if semilla is not None else rng
    fx = np.fft.fftfreq(N)[None, :] * sx
    fy = np.fft.fftfreq(N)[:, None] * sy
    f = np.sqrt(fx * fx + fy * fy)
    f[0, 0] = 1
    amp = 1.0 / f ** (beta / 2)
    amp[0, 0] = 0
    fase = np.exp(2j * np.pi * r.random((N, N)))
    z = np.real(np.fft.ifft2(amp * fase))
    z -= z.min(); z /= z.max()
    return z


def rampa(v, paradas):
    """v en 0..1 -> color, interpolando entre (posición, (r,g,b))."""
    pos = np.array([p for p, _ in paradas])
    cols = np.array([c for _, c in paradas], dtype=float)
    out = np.zeros(v.shape + (3,))
    for k in range(3):
        out[..., k] = np.interp(v, pos, cols[:, k])
    return out


def guardar(nombre, rgb):
    im = Image.fromarray(np.clip(rgb, 0, 255).astype(np.uint8), 'RGB')
    os.makedirs(SAL, exist_ok=True)
    im.resize((320, 320), Image.LANCZOS).save(os.path.join(SAL, nombre + '.jpg'), quality=88, optimize=True)
    print(nombre)


def voronoi_bordes(puntos, semilla):
    """Distancia al borde de celda (F2-F1) con vuelta en los lados: repetible."""
    r = np.random.default_rng(semilla)
    k = int(round(puntos ** 0.5)); paso = N / k
    p = np.array([((i + 0.05 + 0.9 * r.random()) * paso, (j + 0.05 + 0.9 * r.random()) * paso) for i in range(k) for j in range(k)])
    yy, xx = np.mgrid[0:N, 0:N].astype(float)
    d1 = np.full((N, N), 1e9); d2 = np.full((N, N), 1e9)
    for (px, py) in p:
        dx = np.abs(xx - px); dx = np.minimum(dx, N - dx)
        dy = np.abs(yy - py); dy = np.minimum(dy, N - dy)
        d = np.sqrt(dx * dx + dy * dy)
        m = d < d1
        d2 = np.where(m, d1, np.minimum(d2, d))
        d1 = np.where(m, d, d1)
    return d2 - d1


x = np.arange(N)[None, :].repeat(N, 0).astype(float)
y = np.arange(N)[:, None].repeat(N, 1).astype(float)

# ---------------------------------------------------------------- madera: veta a lo largo (y)
torcer = ruido(3.2, sx=1.0, sy=6.0, semilla=11)
anillos = np.sin((x / N * 7 + torcer * 1.6) * 2 * np.pi)          # 9 vetas enteras: repetible en x
anillos = (anillos + 1) / 2
fibra = ruido(1.4, sx=1.0, sy=40.0, semilla=12)                    # fibras finas y largas
v = 0.62 * anillos ** 1.6 + 0.38 * fibra
madera = rampa(v, [(0, (58, 33, 18)), (0.35, (96, 57, 30)), (0.7, (128, 80, 44)), (1, (150, 98, 56))])
nudos = ruido(3.2, semilla=13)
madera *= (0.88 + 0.12 * nudos)[..., None]
guardar('madera', madera)

# ---------------------------------------------------------------- agua: azul profundo con cáusticas
a1 = ruido(3.6, semilla=21); a2 = ruido(3.6, semilla=22)
c = np.abs(np.sin((a1 * 7.0 + a2 * 5.0) * 2 * np.pi))
caust = (1 - c) ** 6                                                # líneas brillantes finas
prof = ruido(3.6, semilla=23)
agua = rampa(prof, [(0, (6, 40, 92)), (0.5, (10, 72, 140)), (1, (20, 110, 180))])
agua += caust[..., None] * np.array([120, 200, 235]) * 0.55
guardar('agua', agua)

# ---------------------------------------------------------------- metal: acero cepillado
cep = ruido(1.0, sx=1.0, sy=80.0, semilla=31)                      # rayas largas
ondas = ruido(3.4, semilla=32)
v = 0.55 + 0.25 * (cep - 0.5) + 0.25 * (ondas - 0.5)
brillo = 0.5 + 0.5 * np.cos((x / N) * 2 * np.pi)                    # una banda de luz suave, repetible
v = v * 0.8 + brillo * 0.2
metal = rampa(np.clip(v, 0, 1), [(0, (62, 66, 74)), (0.5, (112, 118, 128)), (1, (168, 174, 184))])
guardar('metal', metal)

# ---------------------------------------------------------------- tierra: suelo con piedritas
t1 = ruido(2.6, semilla=41)
grano = ruido(0.6, semilla=42)
tierra = rampa(t1, [(0, (44, 28, 18)), (0.45, (84, 56, 34)), (0.8, (120, 86, 54)), (1, (140, 104, 68))])
tierra *= (0.85 + 0.3 * (grano - 0.5))[..., None]
# piedritas: puntos claros y oscuros
pr = np.random.default_rng(43)
for _ in range(260):
    cx, cy = pr.random(2) * N; rad = pr.uniform(1.2, 4.5); tono = pr.choice([0.7, 1.35, 1.2])
    dx = np.abs(x - cx); dx = np.minimum(dx, N - dx); dy = np.abs(y - cy); dy = np.minimum(dy, N - dy)
    m = (dx * dx + dy * dy) < rad * rad
    tierra[m] *= tono
guardar('tierra', tierra)

# ---------------------------------------------------------------- lava: costra oscura con grietas encendidas
bordes = voronoi_bordes(38, 51)
grieta = np.exp(-bordes / 5.0)                                      # 1 en la grieta, 0 lejos
calor = ruido(2.6, semilla=52)
costra = rampa(ruido(1.8, semilla=53), [(0, (26, 18, 18)), (0.6, (48, 30, 26)), (1, (70, 40, 30))])
glow = rampa(np.clip(grieta * (0.25 + 1.0 * calor), 0, 1), [(0, (0, 0, 0)), (0.35, (150, 30, 6)), (0.7, (255, 110, 20)), (1, (255, 220, 120))])
lava = costra * (1 - grieta[..., None] * 0.85) + glow
guardar('lava', lava)

# ---------------------------------------------------------------- hielo: celeste helado con escarcha y grietas
h1 = ruido(2.8, semilla=61)
escarcha = ruido(0.8, semilla=62)
hielo = rampa(h1, [(0, (120, 170, 205)), (0.5, (160, 205, 232)), (1, (205, 232, 248))])
hielo += ((escarcha - 0.5) * 40)[..., None]
gr = voronoi_bordes(16, 63)
linea = np.exp(-gr / 1.3) * (ruido(2.0, semilla=64) > 0.45)
hielo = hielo * (1 - linea[..., None] * 0.5) + linea[..., None] * np.array([245, 252, 255]) * 0.5
guardar('hielo', hielo)
