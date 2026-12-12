"""
Shadowbound ses ve müzik üretici.

Bütün efektler ve müzikler burada sıfırdan sentezlenir: dışarıdan örnek, kayıt veya
lisanslı malzeme kullanılmaz. Çalıştırınca Assets/Shadowbound/Resources altındaki
Sounds/<ad>/<ad>_N.wav ve Music/<ad>.ogg dosyalarını yeniden yazar.

    python Tools/Audio/synth.py            # hepsi
    python Tools/Audio/synth.py sfx        # yalnız efektler
    python Tools/Audio/synth.py music      # yalnız müzik

Gerekenler: numpy, ogg için PATH'te ffmpeg.
"""
import os
import subprocess
import sys
import wave

import numpy as np

SR = 44100
ROOT = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "..", "Assets", "Shadowbound", "Resources")
rng = np.random.default_rng(7)


# ---------------------------------------------------------------- temel parçalar

def t_axis(dur):
    return np.arange(int(dur * SR)) / SR


def noise(dur):
    return rng.uniform(-1, 1, int(dur * SR))


def env(dur, attack=.005, decay=None, curve=4.0):
    """Hızlı yükselip üstel sönen zarf."""
    t = t_axis(dur)
    a = np.clip(t / max(attack, 1e-4), 0, 1)
    d = np.exp(-curve * t / (decay or dur))
    return a * d


def adsr(n, a, d, s, r):
    a, d, r = int(a * SR), int(d * SR), int(r * SR)
    hold = max(n - a - d - r, 0)
    e = np.concatenate([np.linspace(0, 1, a, endpoint=False), np.linspace(1, s, d, endpoint=False),
                        np.full(hold, s), np.linspace(s, 0, r)])
    return np.pad(e, (0, max(n - len(e), 0)))[:n]


def osc(freq, dur, kind="sine", phase=0.0):
    """freq sabit veya her örnek için bir dizi olabilir."""
    n = int(dur * SR)
    f = np.broadcast_to(np.asarray(freq, dtype=float), (n,))
    ph = 2 * np.pi * np.cumsum(f) / SR + phase
    if kind == "sine":
        return np.sin(ph)
    if kind == "saw":
        return 2 * ((ph / (2 * np.pi)) % 1) - 1
    if kind == "square":
        return np.sign(np.sin(ph))
    if kind == "tri":
        return 2 * np.abs(2 * ((ph / (2 * np.pi)) % 1) - 1) - 1
    raise ValueError(kind)


def onepole(x, cutoff, high=False):
    """Zamanla değişebilen kesimli tek kutuplu süzgeç (kısa sesler için)."""
    c = np.broadcast_to(np.asarray(cutoff, dtype=float), x.shape)
    a = np.exp(-2 * np.pi * np.clip(c, 10, SR / 2.2) / SR)
    y = np.empty_like(x)
    z = 0.0
    for i in range(len(x)):
        z = (1 - a[i]) * x[i] + a[i] * z
        y[i] = z
    return x - y if high else y


def svf(x, cutoff, q=.7, mode="low"):
    """Zamanla değişen durum değişkenli süzgeç: low, band, high."""
    c = np.broadcast_to(np.asarray(cutoff, dtype=float), x.shape)
    f = 2 * np.sin(np.pi * np.clip(c, 20, SR / 6) / SR)
    damp = 1 / q
    low = band = 0.0
    y = np.empty_like(x)
    for i in range(len(x)):
        high = x[i] - low - damp * band
        band += f[i] * high
        low += f[i] * band
        y[i] = low if mode == "low" else band if mode == "band" else high
    return y


def fft_filter(x, lo=None, hi=None):
    """Uzun parçalar için sabit kesimli, yumuşak kenarlı frekans süzgeci."""
    spec = np.fft.rfft(x)
    freqs = np.fft.rfftfreq(len(x), 1 / SR)
    gain = np.ones_like(freqs)
    if hi:
        gain *= 1 / np.sqrt(1 + (freqs / hi) ** 4)
    if lo:
        gain *= 1 / np.sqrt(1 + (lo / np.maximum(freqs, 1)) ** 4)
    return np.fft.irfft(spec * gain, len(x))


def reverb(x, size=1.6, mix=.25, seed=1):
    """Gürültüden üretilen sönen bir dürtü tepkisiyle evrişim: oda yankısı."""
    r = np.random.default_rng(seed)
    n = int(size * SR)
    ir = r.uniform(-1, 1, n) * np.exp(-5 * np.arange(n) / n)
    ir = fft_filter(ir, hi=5000)
    ir /= np.sqrt(np.sum(ir ** 2))
    m = len(x) + n
    wet = np.fft.irfft(np.fft.rfft(x, m) * np.fft.rfft(ir, m), m)
    return np.pad(x, (0, n)) * (1 - mix) + wet * mix


def soft(x, drive=1.5):
    return np.tanh(x * drive) / np.tanh(drive)


def fit(x, peak=.89):
    m = np.max(np.abs(x))
    return x * (peak / m) if m > 0 else x


def fade_out(x, dur=.02):
    n = min(int(dur * SR), len(x))
    x = x.copy()
    x[-n:] *= np.linspace(1, 0, n)
    return x


def trim(x, floor=1e-3):
    """Yankının duyulmayan kuyruğunu keser."""
    loud = np.nonzero(np.abs(x) > floor)[0]
    return x[:loud[-1] + 1] if len(loud) else x


def mix(*parts):
    n = max(len(p) for p in parts)
    out = np.zeros(n)
    for p in parts:
        out[:len(p)] += p
    return out


def at(x, start, total):
    out = np.zeros(total)
    s = int(start * SR)
    if s >= total:
        return out
    seg = x[:total - s]
    out[s:s + len(seg)] += seg
    return out


def write_wav(path, x):
    os.makedirs(os.path.dirname(path), exist_ok=True)
    data = (np.clip(x, -1, 1) * 32767).astype(np.int16)
    with wave.open(path, "wb") as w:
        w.setnchannels(1)
        w.setsampwidth(2)
        w.setframerate(SR)
        w.writeframes(data.tobytes())


def write_ogg(path, stereo):
    os.makedirs(os.path.dirname(path), exist_ok=True)
    tmp = path + ".tmp.wav"
    data = (np.clip(stereo, -1, 1) * 32767).astype(np.int16)
    with wave.open(tmp, "wb") as w:
        w.setnchannels(2)
        w.setsampwidth(2)
        w.setframerate(SR)
        w.writeframes(data.T.copy().tobytes())
    subprocess.run(["ffmpeg", "-y", "-loglevel", "error", "-i", tmp, "-c:a", "libvorbis", "-q:a", "5", path], check=True)
    os.remove(tmp)


def note(name):
    names = {"C": 0, "C#": 1, "Db": 1, "D": 2, "D#": 3, "Eb": 3, "E": 4, "F": 5, "F#": 6, "Gb": 6,
             "G": 7, "G#": 8, "Ab": 8, "A": 9, "A#": 10, "Bb": 10, "B": 11}
    pitch, octave = name[:-1], int(name[-1])
    return 440 * 2 ** ((names[pitch] + 12 * (octave + 1) - 69) / 12)


# ---------------------------------------------------------------- efektler

def sfx_move(v):
    """Gölgenin kayışı: süzgeçten geçen nefesli bir hışırtı ve altında koyu bir uğultu."""
    d = .42 + .05 * v
    t = t_axis(d)
    sweep = 500 + 1900 * np.sin(np.pi * t / d) ** 2 * (1 + .15 * v)
    air = svf(noise(d), sweep, q=2.2, mode="band") * np.sin(np.pi * t / d) ** 1.5
    sub = osc(70 + 30 * t / d, d) * np.sin(np.pi * t / d) ** 2 * .45
    return fit(reverb(air + sub, .5, .2, v)) * .8


def sfx_cut(v):
    """Gölge kesiği: yüksekten aşağı inen keskin bir yırtılma, metal çınlama ve tok bir vuruş."""
    d = .55
    t = t_axis(d)
    tear = svf(noise(d), 4200 * np.exp(-6 * t) + 350, q=2.5, mode="band") * env(d, .002, .22, 3)
    ring_f = [1180 + 60 * v, 1740 + 40 * v, 2630]
    ring = sum(osc(f, d) * env(d, .001, .5, 6) / (i + 1) for i, f in enumerate(ring_f)) * .4
    thump = osc(110 * np.exp(-9 * t) + 45, d) * env(d, .001, .25, 5) * .9
    dark = svf(noise(d), 260, q=1.2) * env(d, .002, .3, 5) * 1.4
    return fit(reverb(soft(tear * .9 + ring + thump + dark, 1.4), .7, .22, v + 10))


def sfx_hit(v):
    """Kılıç darbesi: kısa metalik şaklama ve gövdeye çarpan tok ses."""
    d = .35
    t = t_axis(d)
    crack = onepole(noise(d), 9000) * env(d, .0005, .04, 4)
    body = osc(160 * np.exp(-12 * t) + 60 + 8 * v, d, "tri") * env(d, .001, .18, 4)
    clang = (osc(2210 + 90 * v, d) + .6 * osc(3390, d)) * env(d, .001, .2, 7) * .18
    thud = svf(noise(d), 380, q=1) * env(d, .001, .12, 4) * 1.5
    return fit(soft(crack * .9 + body + clang + thud, 2))


def sfx_hurt(v):
    """Şövalye yaralanır: boğuk bir çarpma ve inleyen, alçalan bir ses."""
    d = .6
    t = t_axis(d)
    groan_f = (180 - 15 * v) * (1 - .35 * t / d)
    groan = osc(groan_f, d, "saw")
    groan = svf(groan, 700 + 300 * np.exp(-4 * t), q=4, mode="band") + .5 * svf(groan, 1900, q=5, mode="band")
    groan *= adsr(len(t), .02, .1, .6, .3) * .8
    hit = osc(90 * np.exp(-10 * t) + 40, d) * env(d, .001, .2, 5)
    grit = svf(noise(d), 1200, q=.8) * env(d, .001, .08, 4) * .7
    return fit(soft(groan + hit + grit, 2.2))


def sfx_die(v):
    """Düşman ölür: aşağı kayan uğursuz bir ton ve dağılan kemik tıkırtıları."""
    d = 1.1
    t = t_axis(d)
    fall = osc(300 * np.exp(-2.2 * t) + 40 + 10 * v, d, "saw")
    fall = svf(fall, 1600 * np.exp(-2 * t) + 150, q=2) * env(d, .01, .9, 3) * .7
    rattle = np.zeros(len(t))
    for _ in range(14 + 3 * v):
        s = rng.uniform(.05, .8)
        click = svf(noise(.03), rng.uniform(1800, 4200), q=6, mode="band") * env(.03, .0005, .03, 6)
        rattle += at(click, s, len(t)) * (1 - s)
    dust = svf(noise(d), 600, q=.7) * env(d, .05, .8, 3) * .35
    return fit(reverb(fall + rattle * 1.4 + dust, 1.0, .25, v + 20))


def sfx_soul(v):
    """Ruh toplanır: yukarı tırmanan cam gibi çınlayan notalar."""
    d = 1.0
    seq = [["E5", "B5", "E6"], ["G5", "D6", "G6"], ["A5", "E6", "A6"]][v % 3]
    out = np.zeros(int(d * SR))
    for i, n in enumerate(seq):
        f = note(n)
        tone = (osc(f, .7) + .3 * osc(f * 2.01, .7) + .15 * osc(f * 3.98, .7)) * env(.7, .003, .6, 5)
        out += at(tone, i * .07, len(out)) * (.8 - .15 * i)
    shimmer = svf(noise(d), 6000, q=3, mode="band") * env(d, .02, .5, 4) * .2
    return fit(reverb(out + shimmer, 1.2, .35, v + 30)) * .8


def sfx_step(v):
    """Ayak sesi: taş zemine basan kısa, boğuk bir adım."""
    d = .16
    scuff = svf(noise(d), 900 + 200 * v, q=.9) * env(d, .002, .06, 4)
    knock = osc(95 + 10 * v, d) * env(d, .001, .05, 4) * .8
    grit = svf(noise(d), 3500, q=2, mode="band") * env(d, .001, .03, 4) * .25
    return fit(scuff + knock + grit) * .7


def sfx_card(v):
    """Kart seçimi: kağıt hışırtısı ve ardından tek bir gizemli çan."""
    d = 1.1
    swish = svf(noise(.25), 2500 + 2500 * np.linspace(0, 1, int(.25 * SR)), q=1.5, mode="band") * env(.25, .03, .2, 3)
    f = note(["C#5", "E5", "G#5"][v % 3])
    bell = (osc(f, d) + .5 * osc(f * 2.76, d) + .25 * osc(f * 5.4, d)) * env(d, .002, 1, 4) * .5
    return fit(reverb(mix(swish * .7, at(bell, .08, int(d * SR))), 1.4, .3, v + 40)) * .85


def sfx_win(v):
    """Oda temizlendi: minörden majöre çözülen kısa, umutlu bir arpej."""
    notes = ["A3", "C4", "E4", "A4", "C#5", "E5"]
    d = 2.2
    out = np.zeros(int(d * SR))
    for i, n in enumerate(notes):
        f = note(n)
        tone = (osc(f, 1.6, "tri") * .6 + osc(f, 1.6) + .2 * osc(f * 2, 1.6)) * env(1.6, .005, 1.4, 3)
        out += at(tone, i * .11, len(out)) * .5
    pad_ = sum(osc(note(n), d, "saw") for n in ["A2", "E3", "C#4"])
    pad_ = fft_filter(pad_, hi=900) * adsr(len(out), .5, .3, .5, .8) * .15
    return fit(reverb(out + pad_, 2.0, .3, 50))


def sfx_lose(v):
    """Yenilgi: çöken, inen koyu bir akor ve uzak bir gümbürtü."""
    d = 3.0
    t = t_axis(d)
    out = np.zeros(len(t))
    for n in ["D3", "F3", "Ab3", "D2"]:
        f = note(n) * (1 - .12 * t / d)
        out += osc(f, d, "saw") + osc(f * 1.004, d, "saw")
    out = fft_filter(out, hi=1100) * adsr(len(t), .05, .4, .6, 1.5) * .2
    gong = (osc(55, d) + .5 * osc(55 * 2.4, d)) * env(d, .002, 2.5, 3) * .8
    rumble = fft_filter(noise(d), hi=150) * env(d, .3, 2.5, 2) * .9
    return fit(reverb(out + gong + rumble, 2.5, .3, 60))


def sfx_click(v):
    """Arayüz tıkı: kısa, yumuşak tahta bir tık."""
    d = .09
    tick = osc(1300 + 150 * v, d) * env(d, .0005, .025, 4)
    body = osc(420 + 30 * v, d, "tri") * env(d, .0005, .04, 4) * .6
    return fit(tick + body + onepole(noise(d), 5000) * env(d, .0003, .006, 4) * .3) * .6


def sfx_cast(v):
    """Büyü: yükselen vızıltılı bir yük ve çıtırdayan ateş."""
    d = .7
    t = t_axis(d)
    f = 220 * (1 + 2.5 * (t / d) ** 2) * (1 + .05 * v)
    buzz = svf(osc(f, d, "saw") + osc(f * 1.5, d, "square") * .4, 900 + 2600 * t / d, q=3) * adsr(len(t), .05, .1, .9, .12)
    crackle = np.zeros(len(t))
    for _ in range(40):
        s = rng.uniform(0, d - .02)
        crackle += at(onepole(noise(.01), 7000, high=True) * env(.01, .0003, .01, 5), s, len(t)) * (s / d)
    whoosh = svf(noise(d), 1500 + 3000 * t / d, q=1.5, mode="band") * (t / d) ** 2 * .5
    return fit(reverb(soft(buzz * .7 + crackle * .8 + whoosh, 1.6), .6, .2, v + 70)) * .85


SFX = {
    "move": sfx_move, "cut": sfx_cut, "hit": sfx_hit, "hurt": sfx_hurt, "die": sfx_die,
    "soul": sfx_soul, "step": sfx_step, "card": sfx_card, "win": sfx_win, "lose": sfx_lose,
    "click": sfx_click, "cast": sfx_cast,
}
# Sık duyulan sesler birkaç çeşitle gelir; Sfx klasördeki kayıtlardan rastgele birini çalar.
VARIANTS = {"move": 3, "cut": 3, "hit": 3, "hurt": 2, "die": 3, "soul": 3, "step": 3, "card": 2,
            "win": 1, "lose": 1, "click": 2, "cast": 3}


def build_sfx():
    for name, make in SFX.items():
        folder = os.path.join(ROOT, "Sounds", name)
        os.makedirs(folder, exist_ok=True)
        for f in os.listdir(folder):
            if f.endswith(".wav") and f != name + ".wav":
                os.remove(os.path.join(folder, f))
                if os.path.exists(os.path.join(folder, f + ".meta")):
                    os.remove(os.path.join(folder, f + ".meta"))
        for v in range(VARIANTS[name]):
            x = fade_out(trim(make(v)), .03)
            # İlk çeşit eski dosyanın adını korur; Unity'deki kimliği (GUID) değişmez.
            write_wav(os.path.join(folder, name + (".wav" if v == 0 else f"_{v + 1}.wav")), x)
        print("ses", name, VARIANTS[name])


# ---------------------------------------------------------------- müzik

class Track:
    """Döngü uzunluğunda stereo bir tuval; taşan kuyruk başa sarılır, döngü dikişsiz olur."""

    def __init__(self, bars, bpm, beats=4):
        self.beat = 60 / bpm
        self.bar = self.beat * beats
        self.n = int(bars * self.bar * SR)
        self.buf = np.zeros((2, self.n + 8 * SR))

    def add(self, x, start, pan=0.0, gain=1.0):
        s = int(start * SR)
        left, right = np.cos((pan + 1) * np.pi / 4), np.sin((pan + 1) * np.pi / 4)
        end = min(s + len(x), self.buf.shape[1])
        self.buf[0, s:end] += x[:end - s] * left * gain
        self.buf[1, s:end] += x[:end - s] * right * gain

    def render(self, verb=2.4, verb_mix=.28, peak=.8):
        size = self.buf.shape[1]
        out = np.stack([reverb(self.buf[0], verb, verb_mix, 3)[:size], reverb(self.buf[1], verb, verb_mix, 4)[:size]])
        loop = out[:, :self.n].copy()
        tail = out[:, self.n:]
        loop[:, :tail.shape[1]] += tail[:, :self.n]
        loop = soft(loop / np.max(np.abs(loop)) * 1.1, 1.2)
        return fit(loop, peak)


def pad(freqs, dur, bright=900, detune=.006):
    x = np.zeros(int(dur * SR))
    for f in freqs:
        for d in (-detune, 0, detune):
            x += osc(f * (1 + d), dur, "saw", rng.uniform(0, 6))
    x = fft_filter(x, hi=bright)
    return x * adsr(len(x), dur * .3, .1, 1, dur * .35) / (len(freqs) * 3)


def organ(freqs, dur):
    x = np.zeros(int(dur * SR))
    for f in freqs:
        for h, a in ((1, 1), (2, .5), (3, .25), (4, .2), (6, .1), (8, .08)):
            x += osc(f * h, dur) * a
    trem = 1 + .06 * np.sin(2 * np.pi * 5.2 * t_axis(dur))
    return x * trem * adsr(len(x), .25, .1, .9, .6) / (len(freqs) * 2.2)


def choir(freqs, dur, vowel=(700, 1150)):
    x = np.zeros(int(dur * SR))
    for f in freqs:
        vib = f * (1 + .005 * np.sin(2 * np.pi * 5 * t_axis(dur) + rng.uniform(0, 6)))
        for d in (-.004, .004):
            x += osc(vib * (1 + d), dur, "saw")
    x = fft_filter(x, lo=vowel[0] * .6, hi=vowel[0] * 1.4) + .6 * fft_filter(x, lo=vowel[1] * .7, hi=vowel[1] * 1.3)
    return x * adsr(len(x), dur * .35, .1, 1, dur * .4) / (len(freqs) * 1.5)


def pluck(f, dur=1.2, bright=3500):
    """Karplus-Strong tel: kısa, koyu bir arp ya da lavta."""
    n = int(dur * SR)
    period = max(int(SR / f), 2)
    buf = rng.uniform(-1, 1, period)
    out = np.empty(n)
    for i in range(n):
        j = i % period
        out[i] = buf[j]
        buf[j] = .5 * (buf[j] + buf[(j + 1) % period]) * .996
    return onepole(out, bright) * env(dur, .002, dur, 2.5)


def bell(f, dur=2.5):
    x = osc(f, dur) + .55 * osc(f * 2.01, dur) + .35 * osc(f * 2.76, dur) + .2 * osc(f * 5.4, dur)
    return x * env(dur, .002, dur, 4) * .5


def musicbox(f, dur=1.6):
    x = osc(f, dur) + .3 * osc(f * 4, dur) + .12 * osc(f * 6.1, dur)
    return x * env(dur, .001, dur, 5) * .5


def drum(kind, dur=.7):
    t = t_axis(dur)
    if kind == "taiko":
        return (osc(95 * np.exp(-6 * t) + 48, dur) * env(dur, .001, .6, 4) * 1.2
                + fft_filter(noise(dur), hi=500) * env(dur, .001, .1, 4) * .6)
    if kind == "frame":
        return (osc(130 * np.exp(-5 * t) + 70, dur) * env(dur, .001, .35, 4) * .8
                + fft_filter(noise(dur), lo=200, hi=2500) * env(dur, .001, .07, 4) * .35)
    if kind == "rim":
        return fft_filter(noise(dur), lo=1500, hi=6000) * env(dur, .0005, .04, 4) * .5 + osc(700, dur) * env(dur, .0005, .03, 4) * .3
    if kind == "low":
        return osc(60 * np.exp(-3 * t) + 34, dur) * env(dur, .002, dur, 3) * 1.3
    raise ValueError(kind)


def chord_notes(names):
    return [note(n) for n in names]


def music_dungeon():
    """Zindan: La minör, yavaş; derin bir uğultu, yankılı tel arpejleri, uzak çerçeve davulu."""
    tr = Track(bars=16, bpm=72)
    prog = [["A2", "E3", "A3", "C4"], ["F2", "C3", "F3", "A3"], ["D2", "A2", "D3", "F3"], ["E2", "B2", "E3", "G#3"]]
    arps = [["A3", "C4", "E4", "A4", "E4", "C4"], ["F3", "A3", "C4", "F4", "C4", "A3"],
            ["D3", "F3", "A3", "D4", "A3", "F3"], ["E3", "G#3", "B3", "E4", "B3", "G#3"]]
    melody = [("E5", 0, 2), ("D5", 2, 1), ("C5", 3, 1), ("C5", 4, 3), ("A4", 7, 1),
              ("D5", 8, 2), ("C5", 10, 1), ("B4", 11, 1), ("B4", 12, 4)]
    for bar in range(16):
        c = bar // 2 % 4
        s = bar * tr.bar
        if bar % 2 == 0:
            tr.add(pad(chord_notes(prog[c]), tr.bar * 2 + 1, bright=700), s, 0, .55)
            tr.add(osc(note(prog[c][0]) / 2, tr.bar * 2) * adsr(int(tr.bar * 2 * SR), .5, .2, .8, .8) * .35, s)
            tr.add(drum("frame"), s, .2, .5)
            tr.add(drum("frame"), s + tr.beat * 2.5, .2, .3)
        for i, n in enumerate(arps[c]):
            tr.add(pluck(note(n), 1.6), s + i * tr.beat * 2 / 3, pan=-.4 + .16 * i, gain=.32)
        if bar % 4 == 3:
            tr.add(drum("low", 1.5), s + tr.beat * 3, 0, .5)
    for start in (4, 12):
        for n, b, length in melody:
            dur = length * tr.beat / 2 + .8
            tone = fft_filter(osc(note(n), dur, "tri") + .3 * osc(note(n) * 2, dur), hi=2200)
            tr.add(tone * adsr(len(tone), .06, .2, .6, .6), start * tr.bar + b * tr.beat / 2, .3, .2)
    return tr.render(verb=2.6, verb_mix=.32)


def music_gothic():
    """Gotik: Re minör; kilise orgu, uzaktan bir koro ve seyrek çan vuruşları."""
    tr = Track(bars=16, bpm=60)
    prog = [["D3", "F3", "A3"], ["Bb2", "D3", "F3"], ["G2", "Bb2", "D3"], ["A2", "C#3", "E3"]]
    for bar in range(16):
        c = bar % 4
        s = bar * tr.bar
        tr.add(organ(chord_notes(prog[c]) + [note(prog[c][0]) / 2], tr.bar + .6), s, 0, .5)
        if bar >= 4:
            up = [n[:-1] + str(int(n[-1]) + 1) for n in prog[c]]
            tr.add(choir(chord_notes(up), tr.bar + 1.2, (650, 1080) if bar % 2 else (400, 800)), s, -.2, .45)
        if bar % 2 == 0:
            tr.add(bell(note(["D5", "A4", "Bb4", "C#5"][bar // 2 % 4]), 4), s, .5, .35)
        tr.add(bell(note("D3"), 3) * .6, s + tr.beat * 2, -.5, .12)
    line = ["A4", "Bb4", "A4", "G4", "F4", "E4", "F4", "D4"]
    for k in range(2):
        for i, n in enumerate(line):
            dur = tr.beat * 2 + 1
            tone = fft_filter(osc(note(n), dur, "tri") + .4 * osc(note(n) * 2, dur), hi=1800)
            tr.add(tone * adsr(len(tone), .2, .3, .7, 1), (8 + k * 4) * tr.bar + i * tr.beat * 2, .25, .22)
    return tr.render(verb=3.5, verb_mix=.4)


def music_boss():
    """Boss: Mi frig, hızlı; taiko davulları, alçak yaylı ostinatosu ve sert bakır vuruşları."""
    tr = Track(bars=16, bpm=128)
    ost = ["E2", "E2", "F2", "E2", "E2", "G2", "F2", "E2"]
    roots = ["E", "C", "D", "F"]
    for bar in range(16):
        s = bar * tr.bar
        root = roots[bar // 4 % 4]
        shift = {"E": 0, "C": -4, "D": -2, "F": 1}[root]
        for i, n in enumerate(ost):
            f = note(n) * 2 ** (shift / 12)
            x = osc(f, tr.beat / 2 + .05, "saw") + osc(f * 1.005, tr.beat / 2 + .05, "saw")
            x = svf(x, 900, q=1.5) * adsr(len(x), .005, .05, .7, .05)
            tr.add(x, s + i * tr.beat / 2, -.3, .35)
            tr.add(x * .6, s + i * tr.beat / 2, .3, .2)
        for b, g in ((0, 1), (1.5, .6), (2, .9), (3, .5), (3.5, .7)):
            tr.add(drum("taiko"), s + b * tr.beat, rng.uniform(-.3, .3), .6 * g)
        for b in range(8):
            tr.add(drum("rim", .1), s + b * tr.beat / 2 + tr.beat / 4, .5, .3)
        if bar % 2 == 1:
            stab = [note(x) * 2 ** (shift / 12) for x in ("E3", "B3", "E4", "G4")]
            x = sum(osc(f, .7, "saw") + osc(f * 1.01, .7, "saw") for f in stab)
            x = svf(x, 2400 * np.exp(-3 * t_axis(.7)) + 400, q=1.2) * env(.7, .01, .6, 3) * .3
            tr.add(x, s + tr.beat * 3, 0, .6)
        if bar >= 8:
            chord = ["E4", "G4", "B4"] if root in "EC" else ["F4", "A4", "C5"]
            tr.add(choir(chord_notes(chord), tr.bar + .5, (600, 1000)), s, 0, .35)
    for b in range(0, 16, 4):
        tr.add(drum("low", 2), b * tr.bar, 0, .9)
    return tr.render(verb=1.6, verb_mix=.2, peak=.85)


def music_menu():
    """Menü: Do diyez minör; sakin bir döşeme, müzik kutusu melodisi ve rüzgâr."""
    tr = Track(bars=12, bpm=66, beats=3)
    prog = [["C#3", "G#3", "E4"], ["A2", "E3", "C#4"], ["E3", "B3", "G#4"], ["B2", "F#3", "D#4"]]
    tune = ["G#5", "E5", "C#5", "E5", "G#5", "B5", "A5", "E5", "C#5", "B4", "C#5", "E5",
            "D#5", "B4", "G#4", "B4", "D#5", "F#5", "E5", "C#5", "G#4", "B4", "C#5", "C#5"]
    for bar in range(12):
        s = bar * tr.bar
        c = bar % 4
        tr.add(pad(chord_notes(prog[c]), tr.bar + 1.2, bright=600), s, 0, .55)
        tr.add(osc(note(prog[c][0]) / 2, tr.bar) * adsr(int(tr.bar * SR), .4, .2, .8, .5) * .3, s)
    for i, n in enumerate(tune):
        tr.add(musicbox(note(n), 2), i * tr.beat * 1.5, (i % 3 - 1) * .3, .33)
    length = tr.n / SR
    wind = svf(noise(length), 500 + 300 * np.sin(2 * np.pi * t_axis(length) / length), q=1.5, mode="band")
    tr.add(wind * .08, 0)
    return tr.render(verb=3.0, verb_mix=.38, peak=.7)


MUSIC = {"dungeon": music_dungeon, "gothic": music_gothic, "boss": music_boss, "menu": music_menu}


def build_music():
    for name, make in MUSIC.items():
        write_ogg(os.path.join(ROOT, "Music", name + ".ogg"), make())
        print("müzik", name)


if __name__ == "__main__":
    what = sys.argv[1] if len(sys.argv) > 1 else "all"
    if what in ("all", "sfx"):
        build_sfx()
    if what in ("all", "music"):
        build_music()
