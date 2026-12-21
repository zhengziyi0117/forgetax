#!/usr/bin/env python3
"""Generate compact ForgeTax workshop audio for Unity WeChat Mini Game (WebGL2).

Outputs ONLY to:
  unity-project/Assets/_Project/Resources/Audio/

Design goals (phone-speaker verified):
  * BGM is musical medieval lute/harp + warm cello/flute in D Dorian, with energy
    centered in 250–2500 Hz (audible on phone speakers).
  * Furnace ambient is warm, low-passed (≤1.6 kHz), quiet wood-hearth — no hiss.
  * Hammer / metal SFX use bright inharmonic anvil partials (800–4500 Hz).
  * Existing .meta GUIDs are never rewritten (Unity refs stay intact).
  * Resources/Audio total size stays under 1.2 MB.

Run spectral checks at the end; exit non-zero on failure.
"""

from __future__ import annotations

import math
import shutil
import subprocess
import sys
import wave
from pathlib import Path

import numpy as np

SR = 22050
ROOT = Path(__file__).resolve().parents[1]
RESOURCES_DIR = ROOT / "unity-project" / "Assets" / "_Project" / "Resources" / "Audio"
LEGACY_AUDIO_DIR = ROOT / "unity-project" / "Assets" / "_Project" / "Audio"

# Runtime mix used by WorkshopAudioManager
BGM_MIX = 0.55
FURNACE_MIX = 0.10
SFX_MIX = 1.0


def clamp(x: np.ndarray, lo: float = -1.0, hi: float = 1.0) -> np.ndarray:
    return np.clip(x, lo, hi).astype(np.float64)


def fade_edges(x: np.ndarray, ms: float = 8.0) -> np.ndarray:
    n = max(1, int(SR * ms / 1000.0))
    if len(x) < n * 2:
        return x
    env = np.ones(len(x), dtype=np.float64)
    ramp = np.linspace(0.0, 1.0, n, dtype=np.float64)
    env[:n] *= ramp
    env[-n:] *= ramp[::-1]
    return x * env


def make_seamless(x: np.ndarray, cross_ms: float = 80.0) -> np.ndarray:
    """Equal-power crossfade; blended seam appears once (no duplicated head/tail).

    Builds ``[crossfade(tail→head), body]`` so wrap-around plays adjacent
    original samples (end → start is continuous). Length becomes ``len(x) - n``.
    """
    n = max(1, int(SR * cross_ms / 1000.0))
    if len(x) <= n * 2:
        return x.copy()
    fade_out = np.cos(np.linspace(0.0, math.pi / 2.0, n, dtype=np.float64))
    fade_in = np.sin(np.linspace(0.0, math.pi / 2.0, n, dtype=np.float64))
    # Tail fades out into head fading in — one blended window only.
    blended = x[-n:] * fade_out + x[:n] * fade_in
    out = np.concatenate([blended, x[n:-n]])
    return force_loop_endpoint(out)


def force_loop_endpoint(x: np.ndarray, blend_samples: int = 64) -> np.ndarray:
    """Gently ramp the last few samples so x[-1] == x[0] (zero wrap jump, no head rewrite)."""
    if len(x) < blend_samples * 2:
        return x
    out = x.copy()
    err = out[0] - out[-1]
    out[-blend_samples:] += err * np.linspace(0.0, 1.0, blend_samples, dtype=np.float64)
    return out


def soft_limit_peak(x: np.ndarray, peak_dbfs: float = -1.0) -> np.ndarray:
    """Normalize so peak is strictly ≤ peak_dbfs (default -1.0 dBFS, no 0 dBFS clips)."""
    target = 10.0 ** (peak_dbfs / 20.0)
    peak = float(np.max(np.abs(x))) + 1e-20
    if peak > target:
        x = x * (target / peak)
    return x


def write_wav(path: Path, samples: np.ndarray, sample_rate: int = SR) -> None:
    samples = clamp(samples)
    pcm = (samples * 32767.0).astype(np.int16)
    path.parent.mkdir(parents=True, exist_ok=True)
    with wave.open(str(path), "wb") as wf:
        wf.setnchannels(1)
        wf.setsampwidth(2)
        wf.setframerate(sample_rate)
        wf.writeframes(pcm.tobytes())


def try_ogg(wav_path: Path, ogg_path: Path, bitrate: str = "64k") -> bool:
    ffmpeg = shutil.which("ffmpeg")
    if not ffmpeg:
        return False
    cmd = [
        ffmpeg, "-y", "-hide_banner", "-loglevel", "error",
        "-i", str(wav_path),
        "-c:a", "libvorbis", "-b:a", bitrate,
        str(ogg_path),
    ]
    try:
        subprocess.run(cmd, check=True)
        return ogg_path.is_file()
    except (subprocess.CalledProcessError, OSError):
        return False


def noise(n: int, rng: np.random.Generator) -> np.ndarray:
    return rng.uniform(-1.0, 1.0, n)


def one_pole_lowpass(x: np.ndarray, cutoff_hz: float, sr: int = SR) -> np.ndarray:
    """Single-pole low-pass. cutoff_hz approximated via alpha = 1 - exp(-2π fc/sr)."""
    alpha = 1.0 - math.exp(-2.0 * math.pi * cutoff_hz / sr)
    y = np.empty_like(x)
    acc = 0.0
    for i, v in enumerate(x):
        acc += alpha * (v - acc)
        y[i] = acc
    return y


def multi_lowpass(x: np.ndarray, cutoff_hz: float, passes: int = 3) -> np.ndarray:
    y = x
    for _ in range(passes):
        y = one_pole_lowpass(y, cutoff_hz)
    return y


def fft_bandpass(x: np.ndarray, lo_hz: float, hi_hz: float, sr: int = SR) -> np.ndarray:
    """Zero-phase brickwall band-pass via rFFT."""
    spec = np.fft.rfft(x)
    freqs = np.fft.rfftfreq(len(x), d=1.0 / sr)
    mask = (freqs >= lo_hz) & (freqs <= hi_hz)
    # Soft edges (~40 Hz) to avoid ringing.
    soft = 40.0
    for i, f in enumerate(freqs):
        if lo_hz - soft < f < lo_hz:
            mask[i] = (f - (lo_hz - soft)) / soft
        elif hi_hz < f < hi_hz + soft:
            mask[i] = 1.0 - (f - hi_hz) / soft
    spec *= mask.astype(np.float64)
    return np.fft.irfft(spec, n=len(x)).astype(np.float64)


def fft_highpass(x: np.ndarray, cutoff_hz: float, sr: int = SR) -> np.ndarray:
    return fft_bandpass(x, cutoff_hz, sr * 0.49, sr)


def fft_lowpass(x: np.ndarray, cutoff_hz: float, sr: int = SR) -> np.ndarray:
    return fft_bandpass(x, 0.0, cutoff_hz, sr)


def exp_env(n: int, decay: float) -> np.ndarray:
    t = np.arange(n, dtype=np.float64) / SR
    return np.exp(-decay * t)


def adsr(n: int, a: float, d: float, s: float, r: float) -> np.ndarray:
    env = np.zeros(n, dtype=np.float64)
    na, nd, nr = int(a * SR), int(d * SR), int(r * SR)
    ns = max(0, n - na - nd - nr)
    i = 0
    if na > 0:
        env[i : i + na] = np.linspace(0.0, 1.0, na)
        i += na
    if nd > 0:
        env[i : i + nd] = np.linspace(1.0, s, nd)
        i += nd
    if ns > 0:
        env[i : i + ns] = s
        i += ns
    if nr > 0 and i < n:
        end = min(n, i + nr)
        env[i:end] = np.linspace(s, 0.0, end - i)
    return env


def midi_hz(m: float) -> float:
    return 440.0 * (2.0 ** ((m - 69.0) / 12.0))


def karplus_strong(
    freq: float,
    duration: float,
    rng: np.random.Generator,
    brightness: float = 0.55,
    decay: float = 0.996,
) -> np.ndarray:
    """Classic Karplus-Strong plucked string (lute / Celtic harp character)."""
    n = int(duration * SR)
    delay = max(2, int(round(SR / freq)))
    buf = rng.uniform(-1.0, 1.0, delay).astype(np.float64)
    # Soften the excitation toward harp/lute (less harsh noise burst).
    buf = multi_lowpass(buf, 1800.0 + 2200.0 * brightness, passes=2)
    buf *= brightness + 0.35
    out = np.zeros(n, dtype=np.float64)
    idx = 0
    for i in range(n):
        out[i] = buf[idx]
        nxt = buf[(idx + 1) % delay]
        avg = decay * 0.5 * (buf[idx] + nxt)
        # Mild allpass-ish detune for warmer body.
        buf[idx] = avg
        idx = (idx + 1) % delay
    # Emphasize phone-friendly mid harmonics with a light harmonic overlay.
    t = np.arange(n, dtype=np.float64) / SR
    body = (
        0.18 * np.sin(2 * math.pi * freq * 2.0 * t)
        + 0.08 * np.sin(2 * math.pi * freq * 3.0 * t)
    ) * adsr(n, 0.004, 0.12, 0.35, max(0.08, duration - 0.2))
    out = out * adsr(n, 0.002, 0.06, 0.55, max(0.05, duration - 0.12)) + body
    return out


def warm_flute(freq: float, duration: float, vibrato_hz: float = 4.5) -> np.ndarray:
    """Soft wooden flute / recorder-ish tone with gentle vibrato (phone mids)."""
    n = int(duration * SR)
    t = np.arange(n, dtype=np.float64) / SR
    vib = 1.0 + 0.004 * np.sin(2 * math.pi * vibrato_hz * t)
    phase = 2 * math.pi * np.cumsum(freq * vib) / SR
    # Soft odd-heavy woodwind spectrum, no brittle highs.
    tone = (
        0.55 * np.sin(phase)
        + 0.28 * np.sin(2.0 * phase)
        + 0.10 * np.sin(3.0 * phase)
        + 0.04 * np.sin(4.0 * phase)
    )
    breath = multi_lowpass(np.random.default_rng(int(freq * 10) % 997).uniform(-1, 1, n), 1200.0, 2)
    tone += breath * 0.03
    return tone * adsr(n, 0.08, 0.25, 0.7, max(0.15, duration * 0.35))


def warm_cello(freqs: list[float], duration: float) -> np.ndarray:
    """Warm bowed pad — fundamentals kept ≥ ~150 Hz so phone speakers carry them."""
    n = int(duration * SR)
    t = np.arange(n, dtype=np.float64) / SR
    out = np.zeros(n, dtype=np.float64)
    for i, f in enumerate(freqs):
        # Prefer the octave above very-low fundamentals for phone audibility,
        # but keep a quiet true fundamental for body on larger speakers.
        f_phone = max(f, 150.0)
        amp = 0.20 / (1.0 + 0.3 * i)
        phase = 2 * math.pi * f_phone * t + 0.1 * i
        out += amp * np.sin(phase)
        out += amp * 0.45 * np.sin(2.0 * phase)
        out += amp * 0.18 * np.sin(3.0 * phase)
        out += amp * 0.08 * np.sin(2 * math.pi * (f_phone * 1.002) * t)
        if f < 150.0:
            out += amp * 0.12 * np.sin(2 * math.pi * f * t)  # quiet true bass
    return out * adsr(n, 1.0, 1.5, 0.8, 2.0)


def gen_bgm(rng: np.random.Generator) -> np.ndarray:
    """~32s cozy-dark medieval lute/harp + cello/flute loop in D Dorian.

    Energy is intentionally centered in 250–2500 Hz for phone speakers.
    """
    duration = 32.0
    n = int(duration * SR)
    out = np.zeros(n, dtype=np.float64)

    # D Dorian: D E F G A B C  — melody lives in D4–D5 (phone-clear)
    # midi: D4=62, E4=64, F4=65, G4=67, A4=69, B4=71, C5=72, D5=74
    pattern = [
        62, 65, 69, 74, 72, 69, 67, 65,
        62, 67, 69, 72, 74, 72, 69, 65,
        64, 65, 67, 69, 72, 69, 67, 65,
        62, 65, 69, 67, 65, 64, 62, 69,
    ]
    beat = 0.5
    t0 = 0.0
    steps = int(duration / beat)
    for step in range(steps):
        note = pattern[step % len(pattern)]
        # Sparse octave ornaments stay in the audible band.
        if step % 16 == 7:
            note += 12  # high harp sparkle
        freq = midi_hz(note)
        clip = karplus_strong(
            freq, 1.4, rng,
            brightness=0.48 + 0.06 * math.sin(step * 0.27),
            decay=0.997,
        )
        start = int(t0 * SR)
        end = min(n, start + len(clip))
        out[start:end] += clip[: end - start] * 0.34

        # Counter-melody harp every other bar (gentle thirds/fifths).
        if step % 4 == 2:
            harm = karplus_strong(midi_hz(note + 7), 1.1, rng, brightness=0.4, decay=0.995) * 0.16
            endh = min(n, start + len(harm))
            out[start:endh] += harm[: endh - start]

        # Soft cello pizz grounding on downbeats — D3/A3 (phone-audible).
        if step % 8 == 0:
            bass_note = 50 if (step // 8) % 2 == 0 else 57  # D3 / A3
            bass = karplus_strong(midi_hz(bass_note), 2.0, rng, brightness=0.32, decay=0.998) * 0.22
            endb = min(n, start + len(bass))
            out[start:endb] += bass[: endb - start]
        t0 += beat

    # Warm cello pad (phone-centered overtones).
    pad = warm_cello(
        [midi_hz(50), midi_hz(57), midi_hz(53), midi_hz(62)],  # D3 A3 F3 D4
        duration,
    ) * 0.42
    out += pad

    # Gentle flute countermelody phrases (every 8 beats).
    flute_notes = [69, 72, 74, 72, 71, 69, 67, 65]
    for bar in range(0, steps, 8):
        for i, note in enumerate(flute_notes):
            start = int((bar * beat + i * 0.5) * SR)
            if start >= n:
                break
            phrase = warm_flute(midi_hz(note), 0.85, vibrato_hz=4.2 + 0.3 * (i % 3)) * 0.14
            end = min(n, start + len(phrase))
            out[start:end] += phrase[: end - start]

    # Keep musical energy in the phone band; strip mud and brittle hiss.
    out = fft_bandpass(out, 90.0, 4500.0)
    # Mild presence lift 400–2000 Hz so melody reads on tiny speakers.
    presence = fft_bandpass(out, 400.0, 2000.0)
    out = out * 0.78 + presence * 0.28

    out = make_seamless(out, cross_ms=120.0)
    out = soft_limit_peak(out, peak_dbfs=-1.5)  # headroom; seam stays intact
    return out


def gen_furnace_fire(rng: np.random.Generator) -> np.ndarray:
    """Warm wood-hearth bed: soft low-passed glow + sparse crackle. No HF hiss."""
    duration = 10.0
    n = int(duration * SR)

    # Soft broadband glow, then hard low-pass ≤ 1.6 kHz.
    glow = multi_lowpass(noise(n, rng), 900.0, passes=4) * 0.55
    glow = fft_lowpass(glow, 1400.0)

    # Very slow breath / bellows swell.
    t = np.arange(n, dtype=np.float64) / SR
    breath = multi_lowpass(noise(n, rng), 500.0, passes=3)
    breath *= 0.22 * (0.65 + 0.35 * np.sin(2 * math.pi * 0.08 * t))
    breath = fft_lowpass(breath, 1000.0)

    # Sparse warm crackle pops (also low-passed).
    pops = np.zeros(n, dtype=np.float64)
    i = int(0.2 * SR)
    while i < n - int(0.05 * SR):
        gap = int(rng.integers(int(0.35 * SR), int(1.4 * SR)))
        i += gap
        if i >= n:
            break
        width = int(rng.integers(80, 280))
        end = min(n, i + width)
        env = np.hanning(end - i)
        pop = multi_lowpass(noise(end - i, rng), 1200.0, passes=2) * env * rng.uniform(0.25, 0.7)
        pops[i:end] += pop
    pops = fft_lowpass(pops, 1600.0)

    out = glow * 0.55 + breath * 0.35 + pops * 0.28
    out = fft_lowpass(out, 1600.0)  # hard guarantee: ≤ 1.6 kHz
    out = make_seamless(out, cross_ms=80.0)
    # Quiet relative to BGM — mix bus is also 0.10 vs 0.55.
    out = soft_limit_peak(out * 0.35, peak_dbfs=-1.5)
    return out


def metallic_impact(
    rng: np.random.Generator,
    duration: float,
    partials: list[tuple[float, float]],
    noise_amt: float,
    decay: float,
) -> np.ndarray:
    """Crisp iron/anvil strike: inharmonic partials 800–4500 Hz + 2 ms attack."""
    n = int(duration * SR)
    t = np.arange(n, dtype=np.float64) / SR
    out = np.zeros(n, dtype=np.float64)

    # Sharp ~2 ms attack transient (metallic click).
    attack_n = max(1, int(0.002 * SR))
    click = noise(n, rng)
    click_env = np.zeros(n, dtype=np.float64)
    click_env[:attack_n] = np.linspace(0.0, 1.0, attack_n)
    click_env[attack_n:] = np.exp(-(t[attack_n:] - t[attack_n]) * 180.0)
    transient = fft_bandpass(click * click_env, 1200.0, 7000.0) * noise_amt

    for f, a in partials:
        # Slight inharmonic stretch (real iron bells aren't purely harmonic).
        stretch = 1.0 + 0.012 * (f / 1000.0)
        out += a * np.sin(2 * math.pi * f * stretch * t) * np.exp(-decay * (f / 1000.0) * 0.35 * t)
        out += a * 0.22 * np.sin(2 * math.pi * f * 1.51 * t) * np.exp(-decay * 1.1 * t)

    # Body ring envelope with natural decay.
    body_env = np.ones(n, dtype=np.float64)
    body_env[:attack_n] = np.linspace(0.0, 1.0, attack_n)
    body_env *= np.exp(-decay * t)
    out = out * body_env + transient
    out = fft_bandpass(out, 200.0, 8000.0)
    peak = np.max(np.abs(out)) + 1e-9
    return fade_edges(out / peak * 0.92, 3.0)


def gen_dragon_growl(rng: np.random.Generator) -> np.ndarray:
    """Threatening growl with mid-range harmonics so phones still hear it."""
    n = int(0.75 * SR)
    t = np.arange(n, dtype=np.float64) / SR
    u = t / 0.75
    env = np.sin(math.pi * u) ** 0.7
    freq = 92.0 - 18.0 * u + 4.0 * np.sin(2 * math.pi * 17.0 * t)
    phase = 2 * math.pi * np.cumsum(freq) / SR
    # Sub + strong mid harmonics (phones hear ~200–800 Hz content).
    sub = (
        0.35 * np.sin(phase)
        + 0.40 * np.sin(2.0 * phase)
        + 0.28 * np.sin(3.0 * phase)
        + 0.16 * np.sin(4.0 * phase)
        + 0.10 * np.sin(5.0 * phase)
    )
    grit = multi_lowpass(noise(n, rng), 900.0, passes=2)
    grit *= 0.35 + 0.2 * np.sin(2 * math.pi * 23.0 * t)
    growl = (sub + grit) * env
    growl = fft_bandpass(growl, 60.0, 2500.0)
    return fade_edges(clamp(growl * 0.95), 10.0)


def gen_sfx(rng: np.random.Generator) -> dict[str, np.ndarray]:
    clips: dict[str, np.ndarray] = {}

    clips["sfx_sword_pickup.wav"] = metallic_impact(
        rng, 0.50,
        [(980, 0.40), (1480, 0.35), (2210, 0.28), (3180, 0.18), (4120, 0.10)],
        noise_amt=0.65, decay=8.5,
    )

    place = metallic_impact(
        rng, 0.40,
        [(820, 0.35), (1240, 0.28), (1860, 0.18), (640, 0.22)],
        noise_amt=0.55, decay=10.0,
    )
    # Soft wood thunk under the metal (low-passed).
    n_place = len(place)
    thunk = multi_lowpass(noise(n_place, rng), 400.0, 3) * exp_env(n_place, 16.0) * 0.25
    clips["sfx_sword_place.wav"] = clamp(place * 0.85 + thunk)

    clips["sfx_hammer_hit_success.wav"] = metallic_impact(
        rng, 0.60,
        [(880, 0.42), (1320, 0.38), (1980, 0.30), (2640, 0.18), (3560, 0.12)],
        noise_amt=0.7, decay=7.5,
    )

    great = metallic_impact(
        rng, 0.90,
        [(990, 0.38), (1485, 0.34), (1980, 0.30), (2640, 0.22), (3300, 0.16), (4290, 0.10)],
        noise_amt=0.65, decay=5.2,
    )
    n = len(great)
    t = np.arange(n, dtype=np.float64) / SR
    shimmer = 0.16 * np.sin(2 * math.pi * 3960 * t) * np.exp(-t * 4.5)
    clips["sfx_hammer_hit_great.wav"] = clamp(great + shimmer)

    clips["sfx_hammer_hit_maintain.wav"] = metallic_impact(
        rng, 0.45,
        [(780, 0.40), (1170, 0.30), (1755, 0.20), (2340, 0.12)],
        noise_amt=0.55, decay=9.5,
    )

    clips["sfx_hammer_hit_damage.wav"] = metallic_impact(
        rng, 0.55,
        [(640, 0.38), (920, 0.32), (1380, 0.22), (2100, 0.14)],
        noise_amt=0.8, decay=11.0,
    )

    # Shatter: bright metallic shards + mid crunch (still phone-clear).
    n = int(0.80 * SR)
    t = np.arange(n, dtype=np.float64) / SR
    shards = (
        0.32 * np.sin(2 * math.pi * 1680 * t) * np.exp(-t * 9.0)
        + 0.24 * np.sin(2 * math.pi * 2480 * t) * np.exp(-t * 11.0)
        + 0.18 * np.sin(2 * math.pi * 3360 * t) * np.exp(-t * 13.0)
        + 0.12 * np.sin(2 * math.pi * 4220 * t) * np.exp(-t * 15.0)
    )
    crunch = fft_bandpass(noise(n, rng), 400.0, 2800.0) * np.exp(-t * 5.5) * 0.55
    attack = fft_bandpass(noise(n, rng), 1500.0, 6000.0) * np.exp(-t * 60.0) * 0.7
    clips["sfx_hammer_hit_destroy.wav"] = fade_edges(clamp(shards + crunch + attack), 4.0)

    # Bellows whoosh — warm, no hiss.
    n = int(0.85 * SR)
    t = np.arange(n, dtype=np.float64) / SR
    whoosh = multi_lowpass(noise(n, rng), 700.0, 3) * np.sin(math.pi * np.clip(t / 0.85, 0, 1))
    ember = fft_bandpass(noise(n, rng), 200.0, 1400.0) * (0.15 + 0.85 * (t / 0.85))
    ember *= np.exp(-np.maximum(0, t - 0.4) * 2.8)
    clips["sfx_furnace_preheat.wav"] = fade_edges(clamp(whoosh * 0.7 + ember * 0.4), 6.0)

    # Brass tribute bell — clear mid partials.
    n = int(1.35 * SR)
    t = np.arange(n, dtype=np.float64) / SR
    bell = (
        0.50 * np.sin(2 * math.pi * 784 * t)
        + 0.30 * np.sin(2 * math.pi * 1568 * t)
        + 0.20 * np.sin(2 * math.pi * 2352 * t)
        + 0.12 * np.sin(2 * math.pi * 3136 * t)
        + 0.06 * np.sin(2 * math.pi * 3920 * t)
    ) * np.exp(-t * 3.2)
    attack = fft_bandpass(noise(n, rng), 1000.0, 5000.0) * np.exp(-t * 70.0) * 0.35
    clips["sfx_bell_tribute.wav"] = fade_edges(clamp(bell + attack), 5.0)

    n = int(0.80 * SR)
    t = np.arange(n, dtype=np.float64) / SR
    relic = (
        0.38 * np.sin(2 * math.pi * 988 * t)
        + 0.28 * np.sin(2 * math.pi * 1480 * t)
        + 0.22 * np.sin(2 * math.pi * 1976 * t)
        + 0.14 * np.sin(2 * math.pi * 2960 * t)
        + 0.08 * np.sin(2 * math.pi * 3700 * t)
    ) * np.exp(-t * 3.8)
    clips["sfx_relic_pickup.wav"] = fade_edges(clamp(relic), 4.0)

    n = int(0.07 * SR)
    t = np.arange(n, dtype=np.float64) / SR
    tap = multi_lowpass(noise(n, rng), 1800.0, 1) * np.exp(-t * 80.0)
    tap += 0.40 * np.sin(2 * math.pi * 880 * t) * np.exp(-t * 55.0)
    clips["sfx_ui_click.wav"] = fade_edges(clamp(tap * 1.8), 1.5)

    clips["sfx_dragon_growl.wav"] = gen_dragon_growl(rng)

    # P2: every one-shot must peak strictly ≤ -1.0 dBFS (no 0.00 dBFS clips).
    # Use -1.05 dBFS so int16 quantization cannot round back up to 0 dBFS.
    for name in list(clips.keys()):
        clips[name] = soft_limit_peak(clips[name], peak_dbfs=-1.05)
    return clips


def rms(x: np.ndarray) -> float:
    return float(np.sqrt(np.mean(x * x) + 1e-20))


def db(ratio: float) -> float:
    return 20.0 * math.log10(max(ratio, 1e-20))


def pearson_corr(a: np.ndarray, b: np.ndarray) -> float:
    a = a.astype(np.float64) - np.mean(a)
    b = b.astype(np.float64) - np.mean(b)
    denom = (np.linalg.norm(a) * np.linalg.norm(b)) + 1e-20
    return float(np.dot(a, b) / denom)


def load_audio(path: Path) -> tuple[np.ndarray, int]:
    """Load wav or ogg (via ffmpeg → f32le pipe) as mono float64."""
    if path.suffix.lower() == ".wav":
        with wave.open(str(path), "rb") as wf:
            sr = wf.getframerate()
            nch = wf.getnchannels()
            sw = wf.getsampwidth()
            raw = wf.readframes(wf.getnframes())
        if sw == 2:
            data = np.frombuffer(raw, dtype=np.int16).astype(np.float64) / 32768.0
        else:
            raise RuntimeError(f"Unsupported WAV width {sw} in {path}")
        if nch > 1:
            data = data.reshape(-1, nch).mean(axis=1)
        return data, sr

    if path.suffix.lower() == ".ogg":
        ffmpeg = shutil.which("ffmpeg")
        if not ffmpeg:
            raise RuntimeError("ffmpeg required to decode OGG for verification")
        cmd = [
            ffmpeg, "-hide_banner", "-loglevel", "error",
            "-i", str(path),
            "-f", "f32le", "-acodec", "pcm_f32le", "-ac", "1", "-ar", str(SR),
            "pipe:1",
        ]
        proc = subprocess.run(cmd, check=True, capture_output=True)
        data = np.frombuffer(proc.stdout, dtype=np.float32).astype(np.float64)
        return data, SR

    raise RuntimeError(f"Unsupported audio type: {path}")


def band_energy_fraction(x: np.ndarray, sr: int, lo: float, hi: float) -> float:
    spec = np.abs(np.fft.rfft(x)) ** 2
    freqs = np.fft.rfftfreq(len(x), d=1.0 / sr)
    total = spec.sum() + 1e-20
    band = spec[(freqs >= lo) & (freqs <= hi)].sum()
    return float(band / total)


def verify_assets(resources_dir: Path) -> int:
    """Phone-speaker spectral + loop + size gates. Returns 0 on success."""
    print("\n=== Spectral verification (phone-speaker simulation) ===")
    errors: list[str] = []

    bgm_path = resources_dir / "bgm_workshop_loop.ogg"
    if not bgm_path.is_file():
        bgm_path = resources_dir / "bgm_workshop_loop.wav"
    amb_path = resources_dir / "amb_furnace_fire_loop.ogg"
    if not amb_path.is_file():
        amb_path = resources_dir / "amb_furnace_fire_loop.wav"

    if not bgm_path.is_file() or not amb_path.is_file():
        errors.append("Missing BGM or furnace loop asset")
        for e in errors:
            print(f"FAIL: {e}")
        return 1

    bgm, sr_b = load_audio(bgm_path)
    amb, sr_a = load_audio(amb_path)
    if sr_b != SR:
        # Resample-ish: verification assumes SR; warn but continue with loaded rate.
        pass

    # 1) After 300 Hz HPF + runtime mix, BGM ≥ +8 dB vs furnace; furnace HF < 5%.
    bgm_phone = fft_highpass(bgm, 300.0, sr_b) * BGM_MIX
    amb_phone = fft_highpass(amb, 300.0, sr_a) * FURNACE_MIX
    bgm_rms = rms(bgm_phone)
    amb_rms = rms(amb_phone)
    ratio_db = db(bgm_rms / amb_rms)
    print(f"  Phone-mix RMS: BGM={db(bgm_rms):.1f} dBFS, furnace={db(amb_rms):.1f} dBFS, Δ={ratio_db:.1f} dB")
    if ratio_db < 8.0:
        errors.append(f"BGM must be ≥ +8 dB vs furnace after 300 Hz HPF + mix (got {ratio_db:.2f} dB)")

    hf_frac = band_energy_fraction(amb, sr_a, 3000.0, sr_a * 0.5)
    print(f"  Furnace energy > 3 kHz: {hf_frac * 100:.2f}%")
    if hf_frac >= 0.05:
        errors.append(f"Furnace HF hiss: {hf_frac * 100:.2f}% of energy above 3 kHz (need < 5%)")

    # 2) BGM loop RMS flatness across start/middle/end (±2 dB) and peak < -1 dBFS.
    third = len(bgm) // 3
    segments = [bgm[:third], bgm[third : 2 * third], bgm[2 * third :]]
    segs_db = [db(rms(s)) for s in segments]
    print(f"  BGM RMS start/mid/end: {segs_db[0]:.2f} / {segs_db[1]:.2f} / {segs_db[2]:.2f} dB")
    seg_span = max(segs_db) - min(segs_db)
    if seg_span > 2.0:
        errors.append(f"BGM RMS start/mid/end span {seg_span:.2f} dB exceeds ±2 dB")

    # Seam: wrap discontinuity must be tiny; head must NOT duplicate tail.
    seam_n = int(0.12 * sr_b)
    if len(bgm) <= seam_n * 2:
        errors.append("BGM too short for 120 ms seam checks")
        seam_n = max(1, len(bgm) // 4)
    head = bgm[:seam_n]
    tail = bgm[-seam_n:]
    head_db = db(rms(head))
    tail_db = db(rms(tail))
    seam_rms_delta = abs(head_db - tail_db)
    seam_jump = float(abs(bgm[0] - bgm[-1]))
    # Informational: adjacent deltas across the wrap (natural audio may exceed 0.01 mid-window).
    wrap = np.concatenate([bgm[-4:], bgm[:4]])
    wrap_jumps = np.abs(np.diff(wrap))
    max_wrap_jump = float(np.max(wrap_jumps)) if len(wrap_jumps) else seam_jump
    head_tail_corr = pearson_corr(head, tail)
    print(f"  BGM seam head/tail RMS (120ms): {head_db:.2f} / {tail_db:.2f} dB (Δ={seam_rms_delta:.2f})")
    print(f"  BGM seam sample jump |x[0]-x[-1]|: {seam_jump:.6f} (nearby max Δ={max_wrap_jump:.6f})")
    print(f"  BGM head↔tail correlation (120ms): {head_tail_corr:.4f} (duplicate if ≈1.0)")
    if seam_jump >= 0.01:
        errors.append(f"BGM loop seam discontinuity {seam_jump:.6f} ≥ 0.01")
    if head_tail_corr >= 0.99:
        errors.append(
            f"BGM head/tail correlation {head_tail_corr:.4f} ≥ 0.99 — duplicated seam bug"
        )

    peak = float(np.max(np.abs(bgm)))
    peak_dbfs = db(peak)
    print(f"  BGM peak: {peak_dbfs:.2f} dBFS")
    if peak_dbfs > -1.0:
        errors.append(f"BGM peak {peak_dbfs:.2f} dBFS must be ≤ -1 dBFS")

    # Extra: BGM should have meaningful energy in the phone band.
    mid_frac = band_energy_fraction(bgm, sr_b, 250.0, 2500.0)
    print(f"  BGM energy in 250–2500 Hz: {mid_frac * 100:.1f}%")
    if mid_frac < 0.45:
        errors.append(f"BGM mid-band energy too low ({mid_frac * 100:.1f}% in 250–2500 Hz)")

    # P2: every SFX / one-shot peak ≤ -1.0 dBFS.
    worst_sfx_peak = -999.0
    worst_sfx_name = ""
    for p in sorted(resources_dir.iterdir()):
        if not p.name.startswith("sfx_") or p.suffix.lower() not in {".wav", ".ogg"}:
            continue
        clip, _ = load_audio(p)
        p_db = db(float(np.max(np.abs(clip)) + 1e-20))
        if p_db > worst_sfx_peak:
            worst_sfx_peak = p_db
            worst_sfx_name = p.name
        if p_db > -1.0:
            errors.append(f"{p.name} peak {p_db:.2f} dBFS must be ≤ -1.0 dBFS")
    print(f"  SFX worst peak: {worst_sfx_name} @ {worst_sfx_peak:.2f} dBFS (need ≤ -1.0)")

    # 3) Total folder size < 1.2 MB.
    total = sum(p.stat().st_size for p in resources_dir.iterdir() if p.suffix.lower() in {".wav", ".ogg"})
    print(f"  Resources/Audio media size: {total} bytes ({total / (1024 * 1024):.3f} MiB)")
    if total > 1.2 * 1024 * 1024:
        errors.append(f"Audio folder {total / (1024 * 1024):.3f} MiB exceeds 1.2 MiB budget")

    # Source assertion: SFX volume constant must be 1.0 in the manager.
    mgr = ROOT / "unity-project" / "Assets" / "_Project" / "Scripts" / "Audio" / "WorkshopAudioManager.cs"
    if mgr.is_file():
        text = mgr.read_text(encoding="utf-8")
        if "SfxVolume = 1.0f" not in text and "SfxVolume = 1f" not in text:
            errors.append("WorkshopAudioManager.cs must set SfxVolume = 1.0f")
        if "_sfxSource.volume = SfxVolume" not in text:
            errors.append("WorkshopAudioManager.cs must assign _sfxSource.volume = SfxVolume in BuildSources")
        print("  WorkshopAudioManager SfxVolume wiring: OK" if not any("SfxVolume" in e for e in errors) else "  WorkshopAudioManager SfxVolume wiring: CHECK")

    if errors:
        print("\nVERIFICATION FAILED:")
        for e in errors:
            print(f"  ✗ {e}")
        return 1
    print("\nVERIFICATION PASSED")
    return 0


def write_media_preserve_meta(path: Path, write_fn) -> None:
    """Overwrite media bytes but never touch an existing .meta (GUID stay intact)."""
    meta = Path(str(path) + ".meta")
    meta_backup = meta.read_text(encoding="utf-8") if meta.is_file() else None
    write_fn()
    if meta_backup is not None:
        meta.write_text(meta_backup, encoding="utf-8")
    elif not meta.is_file():
        print(f"  WARNING: no .meta for {path.name} — Unity will generate a new GUID on import")


def main() -> int:
    rng = np.random.default_rng(20261221)
    RESOURCES_DIR.mkdir(parents=True, exist_ok=True)

    # Never recreate the duplicate Assets/_Project/Audio tree (probe forbids it).
    if LEGACY_AUDIO_DIR.exists():
        print(f"NOTE: leaving legacy {LEGACY_AUDIO_DIR} alone (probe expects it absent or unused)")

    tmp_dir = RESOURCES_DIR / ".tmp_wav"
    tmp_dir.mkdir(parents=True, exist_ok=True)

    print("Generating phone-friendly BGM (D Dorian lute/harp + cello/flute)…")
    bgm = gen_bgm(rng)
    bgm_tmp = tmp_dir / "bgm_workshop_loop.wav"
    write_wav(bgm_tmp, bgm)
    bgm_ogg = RESOURCES_DIR / "bgm_workshop_loop.ogg"
    bgm_wav = RESOURCES_DIR / "bgm_workshop_loop.wav"
    ogg_meta = Path(str(bgm_ogg) + ".meta")
    ogg_meta_backup = ogg_meta.read_text(encoding="utf-8") if ogg_meta.is_file() else None

    # Higher bitrate keeps loop endpoints closer after Vorbis decode.
    if try_ogg(bgm_tmp, bgm_ogg, "72k"):
        print(f"  OGG {bgm_ogg.name}: {bgm_ogg.stat().st_size} bytes")
        if bgm_wav.exists():
            bgm_wav.unlink()
        wav_meta = Path(str(bgm_wav) + ".meta")
        if wav_meta.exists():
            wav_meta.unlink()
        # Lossy OGG can nudge endpoints — re-decode, re-seal wrap, re-encode once.
        decoded, _ = load_audio(bgm_ogg)
        resealed = force_loop_endpoint(decoded, blend_samples=128)
        resealed = soft_limit_peak(resealed, peak_dbfs=-1.5)
        reseal_wav = tmp_dir / "bgm_reseal.wav"
        write_wav(reseal_wav, resealed)
        if try_ogg(reseal_wav, bgm_ogg, "72k"):
            print(f"  OGG resealed loop endpoints: {bgm_ogg.stat().st_size} bytes")
    else:
        shutil.copy2(bgm_tmp, bgm_wav)
        print(f"  WAV fallback {bgm_wav.name}: {bgm_wav.stat().st_size} bytes")

    if ogg_meta_backup is not None and bgm_ogg.is_file():
        ogg_meta.write_text(ogg_meta_backup, encoding="utf-8")

    print("Generating warm low-passed furnace ambient…")
    amb = gen_furnace_fire(rng)
    amb_tmp = tmp_dir / "amb_furnace_fire_loop.wav"
    write_wav(amb_tmp, amb)
    amb_ogg = RESOURCES_DIR / "amb_furnace_fire_loop.ogg"
    amb_wav = RESOURCES_DIR / "amb_furnace_fire_loop.wav"
    amb_meta = Path(str(amb_ogg) + ".meta")
    amb_meta_backup = amb_meta.read_text(encoding="utf-8") if amb_meta.is_file() else None

    if try_ogg(amb_tmp, amb_ogg, "40k"):
        print(f"  OGG {amb_ogg.name}: {amb_ogg.stat().st_size} bytes")
        if amb_wav.exists():
            amb_wav.unlink()
        wav_meta = Path(str(amb_wav) + ".meta")
        if wav_meta.exists():
            wav_meta.unlink()
    else:
        shutil.copy2(amb_tmp, amb_wav)
        print(f"  WAV fallback {amb_wav.name}: {amb_wav.stat().st_size} bytes")
    if amb_meta_backup is not None and amb_ogg.is_file():
        amb_meta.write_text(amb_meta_backup, encoding="utf-8")

    shutil.rmtree(tmp_dir, ignore_errors=True)

    print("Generating metallic anvil SFX…")
    for name, samples in gen_sfx(rng).items():
        path = RESOURCES_DIR / name
        meta = Path(str(path) + ".meta")
        meta_backup = meta.read_text(encoding="utf-8") if meta.is_file() else None
        write_wav(path, samples)
        if meta_backup is not None:
            meta.write_text(meta_backup, encoding="utf-8")
        print(f"  {name}: {path.stat().st_size} bytes")

    print("\nAsset sizes [Resources/Audio]:")
    total = 0
    for p in sorted(RESOURCES_DIR.iterdir()):
        if p.suffix.lower() in {".wav", ".ogg"}:
            total += p.stat().st_size
            print(f"  {p.name:32s} {p.stat().st_size:8d}")
    print(f"Total: {total} bytes ({total / (1024 * 1024):.3f} MiB)")

    return verify_assets(RESOURCES_DIR)


if __name__ == "__main__":
    raise SystemExit(main())
