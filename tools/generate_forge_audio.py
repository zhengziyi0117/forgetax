#!/usr/bin/env python3
"""Generate compact ForgeTax workshop audio assets for Unity WeChat Mini Game (WebGL2).

Writes WAV sources under unity-project/Assets/_Project/Audio/ and identical
copies under Resources/Audio/ for Resources.Load at runtime. BGM / ambient loops
are also encoded to OGG Vorbis via ffmpeg when available to keep package size small.

Total source budget target: < 1.2 MB.
"""

from __future__ import annotations

import math
import os
import random
import shutil
import struct
import subprocess
import sys
import wave
from pathlib import Path

import numpy as np

SR = 22050
ROOT = Path(__file__).resolve().parents[1]
AUDIO_DIR = ROOT / "unity-project" / "Assets" / "_Project" / "Audio"
RESOURCES_DIR = ROOT / "unity-project" / "Assets" / "_Project" / "Resources" / "Audio"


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


def make_seamless(x: np.ndarray, cross_ms: float = 40.0) -> np.ndarray:
    """Crossfade loop ends for seamless looping."""
    n = max(1, int(SR * cross_ms / 1000.0))
    if len(x) <= n * 2:
        return x
    out = x.copy()
    fade = np.linspace(0.0, 1.0, n, dtype=np.float64)
    head = out[:n].copy()
    tail = out[-n:].copy()
    out[-n:] = tail * (1.0 - fade) + head * fade
    return out


def write_wav(path: Path, samples: np.ndarray, sample_rate: int = SR) -> None:
    samples = clamp(samples)
    pcm = (samples * 32767.0).astype(np.int16)
    path.parent.mkdir(parents=True, exist_ok=True)
    with wave.open(str(path), "wb") as wf:
        wf.setnchannels(1)
        wf.setsampwidth(2)
        wf.setframerate(sample_rate)
        wf.writeframes(pcm.tobytes())


def try_ogg(wav_path: Path, ogg_path: Path, bitrate: str = "72k") -> bool:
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


def lowpass(x: np.ndarray, alpha: float) -> np.ndarray:
    y = np.zeros_like(x)
    acc = 0.0
    for i, v in enumerate(x):
        acc = acc * (1.0 - alpha) + v * alpha
        y[i] = acc
    return y


def bandpass_noise(n: int, rng: np.random.Generator, alpha_hi: float, alpha_lo: float) -> np.ndarray:
    raw = noise(n, rng)
    hi = lowpass(raw, alpha_hi)
    lo = lowpass(raw, alpha_lo)
    return hi - lo


def exp_env(n: int, decay: float) -> np.ndarray:
    t = np.arange(n, dtype=np.float64) / SR
    return np.exp(-decay * t)


def adsr(n: int, a: float, d: float, s: float, r: float) -> np.ndarray:
    env = np.zeros(n, dtype=np.float64)
    na, nd, nr = int(a * SR), int(d * SR), int(r * SR)
    ns = max(0, n - na - nd - nr)
    i = 0
    if na > 0:
        env[i:i + na] = np.linspace(0.0, 1.0, na)
        i += na
    if nd > 0:
        env[i:i + nd] = np.linspace(1.0, s, nd)
        i += nd
    if ns > 0:
        env[i:i + ns] = s
        i += ns
    if nr > 0 and i < n:
        end = min(n, i + nr)
        env[i:end] = np.linspace(s, 0.0, end - i)
    return env


def midi_hz(m: float) -> float:
    return 440.0 * (2.0 ** ((m - 69.0) / 12.0))


def plucked(freq: float, duration: float, rng: np.random.Generator, brightness: float = 0.55) -> np.ndarray:
    """Karplus-Strong-ish warm plucked string."""
    n = int(duration * SR)
    delay = max(2, int(SR / freq))
    buf = rng.uniform(-1.0, 1.0, delay)
    buf = lowpass(buf, brightness)
    out = np.zeros(n, dtype=np.float64)
    idx = 0
    for i in range(n):
        out[i] = buf[idx]
        avg = 0.996 * 0.5 * (buf[idx] + buf[(idx + 1) % delay])
        buf[idx] = avg
        idx = (idx + 1) % delay
    return out * adsr(n, 0.004, 0.08, 0.55, max(0.05, duration - 0.15))


def soft_pad(freqs: list[float], duration: float) -> np.ndarray:
    n = int(duration * SR)
    t = np.arange(n, dtype=np.float64) / SR
    out = np.zeros(n, dtype=np.float64)
    for i, f in enumerate(freqs):
        amp = 0.22 / (1.0 + 0.35 * i)
        out += amp * np.sin(2 * math.pi * f * t + 0.15 * i)
        out += amp * 0.35 * np.sin(2 * math.pi * f * 2.0 * t)
        # slow chorus wobble
        out += amp * 0.12 * np.sin(2 * math.pi * (f * 1.003) * t)
    env = adsr(n, 0.8, 1.2, 0.75, 1.5)
    return out * env


def gen_bgm(rng: np.random.Generator) -> np.ndarray:
    """~36s dark-medieval blacksmith workshop loop in D Dorian / A minor warmth."""
    duration = 36.0
    n = int(duration * SR)
    out = np.zeros(n, dtype=np.float64)

    # D Dorian palette (D E F G A B C) with A-minor color
    roots = [62, 65, 67, 69, 72, 74]  # D4 F4 G4 A4 C5 D5 midi-ish
    pattern = [
        62, 65, 69, 74, 69, 65,
        67, 69, 72, 74, 72, 69,
        65, 69, 72, 77, 72, 69,
        62, 67, 69, 74, 69, 65,
    ]
    beat = 0.5  # seconds per pluck
    t0 = 0.0
    for step in range(int(duration / beat)):
        note = pattern[step % len(pattern)]
        # gentle variation
        if rng.random() < 0.08:
            note += 12 if rng.random() < 0.5 else -12
        freq = midi_hz(note)
        clip = plucked(freq, 1.35, rng, brightness=0.42 + 0.08 * math.sin(step * 0.3))
        start = int(t0 * SR)
        end = min(n, start + len(clip))
        out[start:end] += clip[: end - start] * 0.28
        # occasional low drone pluck
        if step % 8 == 0:
            bass = plucked(midi_hz(50), 2.2, rng, brightness=0.28) * 0.22
            endb = min(n, start + len(bass))
            out[start:endb] += bass[: endb - start]
        t0 += beat

    # warm cello/drone pad (D2 / A2 / F2)
    pad = soft_pad([midi_hz(38), midi_hz(45), midi_hz(41), midi_hz(50)], duration) * 0.55
    out += pad

    # soft hearth bed under music
    crackle = bandpass_noise(n, rng, 0.18, 0.03) * 0.035
    out += crackle

    # gentle tavern-ish fifth shimmer every 4 bars
    t = np.arange(n, dtype=np.float64) / SR
    shimmer = 0.03 * np.sin(2 * math.pi * midi_hz(81) * t) * (0.5 + 0.5 * np.sin(2 * math.pi * t / 8.0))
    shimmer *= np.clip(np.sin(2 * math.pi * t / 16.0), 0.0, 1.0)
    out += shimmer

    out = make_seamless(out, cross_ms=80.0)
    peak = np.max(np.abs(out)) + 1e-9
    out = out / peak * 0.72
    return fade_edges(out, 12.0)


def gen_furnace_fire(rng: np.random.Generator) -> np.ndarray:
    duration = 12.0
    n = int(duration * SR)
    # layered crackle + low rumble
    crackle = bandpass_noise(n, rng, 0.35, 0.08)
    # sparse pops
    pops = np.zeros(n, dtype=np.float64)
    i = 0
    while i < n:
        gap = int(rng.integers(int(0.05 * SR), int(0.35 * SR)))
        i += gap
        if i >= n:
            break
        width = int(rng.integers(40, 220))
        end = min(n, i + width)
        env = np.hanning(end - i)
        pops[i:end] += env * rng.uniform(0.3, 1.0) * bandpass_noise(end - i, rng, 0.6, 0.2)
    rumble = lowpass(noise(n, rng), 0.02) * 0.55
    t = np.arange(n, dtype=np.float64) / SR
    breath = 0.15 * np.sin(2 * math.pi * 0.12 * t) * lowpass(noise(n, rng), 0.04)
    out = crackle * 0.22 + pops * 0.35 + rumble * 0.45 + breath
    out = make_seamless(out, cross_ms=60.0)
    peak = np.max(np.abs(out)) + 1e-9
    return fade_edges(out / peak * 0.55, 10.0)


def metallic_impact(
    rng: np.random.Generator,
    duration: float,
    partials: list[tuple[float, float]],
    noise_amt: float,
    decay: float,
    bright: bool = True,
) -> np.ndarray:
    n = int(duration * SR)
    t = np.arange(n, dtype=np.float64) / SR
    out = np.zeros(n, dtype=np.float64)
    for f, a in partials:
        out += a * np.sin(2 * math.pi * f * t)
        if bright:
            out += a * 0.25 * np.sin(2 * math.pi * f * 1.997 * t)
    # transient
    transient = noise(n, rng) * np.exp(-t * 90.0) * noise_amt
    if bright:
        transient = lowpass(transient, 0.45)
    else:
        transient = lowpass(transient, 0.12)
    out = (out * exp_env(n, decay) + transient) * adsr(n, 0.001, 0.02, 0.7, duration * 0.55)
    peak = np.max(np.abs(out)) + 1e-9
    return fade_edges(out / peak * 0.9, 4.0)


def gen_sfx(rng: np.random.Generator) -> dict[str, np.ndarray]:
    clips: dict[str, np.ndarray] = {}

    clips["sfx_sword_pickup.wav"] = metallic_impact(
        rng, 0.55,
        [(1480, 0.45), (2210, 0.28), (3120, 0.18), (880, 0.15)],
        noise_amt=0.55, decay=7.5, bright=True,
    )

    clips["sfx_sword_place.wav"] = metallic_impact(
        rng, 0.42,
        [(180, 0.55), (320, 0.35), (540, 0.18)],
        noise_amt=0.7, decay=9.0, bright=False,
    ) * 0.95 + lowpass(noise(int(0.42 * SR), rng), 0.08) * exp_env(int(0.42 * SR), 14.0) * 0.2

    clips["sfx_hammer_hit_success.wav"] = metallic_impact(
        rng, 0.65,
        [(520, 0.5), (1180, 0.38), (1960, 0.22), (2620, 0.12)],
        noise_amt=0.6, decay=8.0, bright=True,
    )

    # rich harmonic chord + shimmer
    great = metallic_impact(
        rng, 0.95,
        [(660, 0.42), (990, 0.28), (1320, 0.32), (1980, 0.22), (2640, 0.14)],
        noise_amt=0.55, decay=5.5, bright=True,
    )
    n = len(great)
    t = np.arange(n, dtype=np.float64) / SR
    shimmer = 0.18 * np.sin(2 * math.pi * 3960 * t) * np.exp(-t * 4.2)
    clips["sfx_hammer_hit_great.wav"] = clamp(great + shimmer)

    clips["sfx_hammer_hit_maintain.wav"] = metallic_impact(
        rng, 0.48,
        [(440, 0.48), (880, 0.28), (1320, 0.14)],
        noise_amt=0.5, decay=10.0, bright=True,
    )

    clips["sfx_hammer_hit_damage.wav"] = metallic_impact(
        rng, 0.55,
        [(210, 0.55), (370, 0.3), (510, 0.15)],
        noise_amt=0.85, decay=12.0, bright=False,
    )

    # shatter + low crunch
    n = int(0.85 * SR)
    t = np.arange(n, dtype=np.float64) / SR
    shatter = bandpass_noise(n, rng, 0.55, 0.15) * np.exp(-t * 6.5)
    rings = (
        0.35 * np.sin(2 * math.pi * 1400 * t) * np.exp(-t * 9.0)
        + 0.22 * np.sin(2 * math.pi * 2100 * t) * np.exp(-t * 11.0)
    )
    crunch = lowpass(noise(n, rng), 0.06) * np.exp(-t * 4.0) * 0.55
    clips["sfx_hammer_hit_destroy.wav"] = clamp(shatter * 0.7 + rings + crunch)

    # bellows whoosh + ember sizzle
    n = int(0.9 * SR)
    t = np.arange(n, dtype=np.float64) / SR
    whoosh = lowpass(noise(n, rng), 0.05) * np.sin(math.pi * np.clip(t / 0.9, 0, 1))
    # rising band
    sizzle = bandpass_noise(n, rng, 0.4, 0.12) * (0.2 + 0.8 * (t / 0.9)) * np.exp(-np.maximum(0, t - 0.45) * 3.0)
    clips["sfx_furnace_preheat.wav"] = clamp(whoosh * 0.75 + sizzle * 0.45)

    # warm brass bell
    n = int(1.4 * SR)
    t = np.arange(n, dtype=np.float64) / SR
    bell = (
        0.55 * np.sin(2 * math.pi * 784 * t)
        + 0.32 * np.sin(2 * math.pi * 1568 * t)
        + 0.18 * np.sin(2 * math.pi * 2352 * t)
        + 0.10 * np.sin(2 * math.pi * 3136 * t)
    ) * np.exp(-t * 3.4)
    clips["sfx_bell_tribute.wav"] = fade_edges(clamp(bell), 6.0)

    # arcane golden chime
    n = int(0.85 * SR)
    t = np.arange(n, dtype=np.float64) / SR
    relic = (
        0.4 * np.sin(2 * math.pi * 988 * t)
        + 0.28 * np.sin(2 * math.pi * 1480 * t)
        + 0.22 * np.sin(2 * math.pi * 1976 * t)
        + 0.12 * np.sin(2 * math.pi * 2960 * t)
    ) * np.exp(-t * 4.0)
    relic += 0.08 * np.sin(2 * math.pi * 1174 * t) * np.exp(-t * 2.5)
    clips["sfx_relic_pickup.wav"] = fade_edges(clamp(relic), 5.0)

    # soft wooden/stone UI tap
    n = int(0.08 * SR)
    t = np.arange(n, dtype=np.float64) / SR
    tap = lowpass(noise(n, rng), 0.25) * np.exp(-t * 70.0)
    tap += 0.35 * np.sin(2 * math.pi * 420 * t) * np.exp(-t * 55.0)
    clips["sfx_ui_click.wav"] = fade_edges(clamp(tap * 2.2), 2.0)

    # deep dragon growl for failed tribute / boss entrance
    clips["sfx_dragon_growl.wav"] = gen_dragon_growl(rng)

    return clips


def gen_dragon_growl(rng: np.random.Generator) -> np.ndarray:
    """Deep sub-bass rumble + gritty filtered harmonic roar (~0.70s)."""
    n = int(0.70 * SR)
    t = np.arange(n, dtype=np.float64) / SR
    u = t / 0.70
    env = np.sin(math.pi * u) ** 0.75
    freq = 78.0 - 24.0 * u + 3.5 * np.sin(2 * math.pi * 19.0 * t)
    phase = 2 * math.pi * np.cumsum(freq) / SR
    sub = 0.62 * np.sin(phase) + 0.28 * np.sin(2.0 * phase) + 0.14 * np.sin(3.0 * phase)
    grit = lowpass(noise(n, rng), 0.18) * (0.45 + 0.25 * np.sin(2 * math.pi * 27.0 * t))
    growl = (sub + grit * 0.55) * env
    return fade_edges(clamp(growl * 0.92), 12.0)


# Stable GUIDs so re-running the generator does not churn Unity refs.
GUIDS = {
    "Audio": "aed5f448ace2015ce37e015c55dcf243",
    "ResourcesAudio": "779fa146cc785a89a0213302f4c920f0",
    "bgm_workshop_loop.wav": "0554fed1906f35832b9552865d6b3bc3",
    "bgm_workshop_loop.ogg": "b1c2d3e4f5a60718293a4b5c6d7e8f90",
    "amb_furnace_fire_loop.wav": "de38c9a0c66dede9da4c7a83920af159",
    "amb_furnace_fire_loop.ogg": "c2d3e4f5a60718293a4b5c6d7e8f9011",
    "sfx_sword_pickup.wav": "0893cb7d3ec7c96115ad6a4b1c9e4334",
    "sfx_sword_place.wav": "18a4dc8e4fd8d07226be7b5c2d0f5445",
    "sfx_hammer_hit_success.wav": "29b5ed9f5ge9e18337cf8c6d3e106556",
    "sfx_hammer_hit_great.wav": "3ac6fea06hf0f29448dg9d7e4f217667",
    "sfx_hammer_hit_maintain.wav": "4bd70fb17ig1g3a559eh0e8f5g328778",
    "sfx_hammer_hit_damage.wav": "5ce810c28jh2h4b66afi1f9g6h439889",
    "sfx_hammer_hit_destroy.wav": "6df921d39ki3i5c77bgj2g0h7i54099a",
    "sfx_furnace_preheat.wav": "7e0a32e4alj4j6d88chk3h1i8j651aab",
    "sfx_bell_tribute.wav": "8f1b43f5bmk5k7e99dil4i2j9k762bbc",
    "sfx_relic_pickup.wav": "902c5406cnl6l8faaejm5j3kal873ccd",
    "sfx_ui_click.wav": "a13d6517dom7m9gbbfkn6k4lbm984dde",
    "sfx_dragon_growl.wav": "b24e7628e1a2b3c4d5e6f708192a3b4c",
}

# Unity meta GUIDs must be 32 hex chars — fix any non-hex from typos above.
def _norm_guid(key: str, raw: str) -> str:
    hex_only = "".join(c for c in raw if c in "0123456789abcdef")
    if len(hex_only) >= 32:
        return hex_only[:32]
    h = __import__("hashlib").md5(key.encode()).hexdigest()
    return h


for k, v in list(GUIDS.items()):
    GUIDS[k] = _norm_guid(k, v)


def audio_meta(guid: str, streaming: bool, force_mono: bool = True, quality: float = 0.45) -> str:
    load_type = 2 if streaming else 0  # Streaming vs DecompressOnLoad
    preload = 0 if streaming else 1
    return f"""fileFormatVersion: 2
guid: {guid}
AudioImporter:
  externalObjects: {{}}
  serializedVersion: 7
  defaultSettings:
    loadType: {load_type}
    sampleRateSetting: 0
    sampleRateOverride: 22050
    compressionFormat: 1
    quality: {quality:.2f}
    conversionMode: 0
  platformSettingOverrides:
    13:
      loadType: {load_type}
      sampleRateSetting: 1
      sampleRateOverride: 22050
      compressionFormat: 1
      quality: {quality:.2f}
      conversionMode: 0
  forceToMono: {1 if force_mono else 0}
  normalize: 1
  preloadAudioData: {preload}
  loadInBackground: {1 if streaming else 0}
  ambisonic: 0
  3D: 0
  userData: 
  assetBundleName: 
  assetBundleVariant: 
"""


def folder_meta(guid: str) -> str:
    return f"""fileFormatVersion: 2
guid: {guid}
folderAsset: yes
DefaultImporter:
  externalObjects: {{}}
  userData: 
  assetBundleName: 
  assetBundleVariant: 
"""


def write_meta_for(path: Path, streaming: bool) -> None:
    name = path.name
    guid = GUIDS.get(name) or _norm_guid(name, "")
    quality = 0.42 if streaming else 0.50
    path.with_suffix(path.suffix + ".meta").write_text(
        audio_meta(guid, streaming=streaming, quality=quality), encoding="utf-8"
    )


def mirror_to_resources(src: Path) -> None:
    RESOURCES_DIR.mkdir(parents=True, exist_ok=True)
    dst = RESOURCES_DIR / src.name
    shutil.copy2(src, dst)
    meta_src = src.with_suffix(src.suffix + ".meta")
    if meta_src.is_file():
        # Resources copy needs its own GUID to avoid Unity duplicate-guid issues
        content = meta_src.read_text(encoding="utf-8")
        res_key = "res:" + src.name
        new_guid = _norm_guid(res_key, "")
        lines = []
        for line in content.splitlines():
            if line.startswith("guid:"):
                lines.append(f"guid: {new_guid}")
            else:
                lines.append(line)
        dst.with_suffix(dst.suffix + ".meta").write_text("\n".join(lines) + "\n", encoding="utf-8")


def main() -> int:
    rng = np.random.default_rng(20260321)
    AUDIO_DIR.mkdir(parents=True, exist_ok=True)
    RESOURCES_DIR.mkdir(parents=True, exist_ok=True)

    # Folder metas: Assets/_Project/Audio.meta and Assets/_Project/Resources/Audio.meta
    (AUDIO_DIR.parent / "Audio.meta").write_text(folder_meta(GUIDS["Audio"]), encoding="utf-8")
    (RESOURCES_DIR.parent / "Audio.meta").write_text(folder_meta(GUIDS["ResourcesAudio"]), encoding="utf-8")

    tmp_dir = AUDIO_DIR / ".tmp_wav"
    tmp_dir.mkdir(parents=True, exist_ok=True)

    print("Generating BGM…")
    bgm = gen_bgm(rng)
    bgm_tmp = tmp_dir / "bgm_workshop_loop.wav"
    write_wav(bgm_tmp, bgm)
    bgm_ogg = AUDIO_DIR / "bgm_workshop_loop.ogg"
    bgm_wav = AUDIO_DIR / "bgm_workshop_loop.wav"
    if try_ogg(bgm_tmp, bgm_ogg, "64k"):
        write_meta_for(bgm_ogg, streaming=True)
        print(f"  OGG {bgm_ogg.name}: {bgm_ogg.stat().st_size} bytes")
        # Drop bulky PCM master — OGG is the shipped loop asset.
        if bgm_wav.exists():
            bgm_wav.unlink()
        meta_wav = Path(str(bgm_wav) + ".meta")
        if meta_wav.exists():
            meta_wav.unlink()
    else:
        shutil.copy2(bgm_tmp, bgm_wav)
        write_meta_for(bgm_wav, streaming=True)
        print(f"  WAV fallback {bgm_wav.name}: {bgm_wav.stat().st_size} bytes")

    print("Generating furnace ambient…")
    amb = gen_furnace_fire(rng)
    amb_tmp = tmp_dir / "amb_furnace_fire_loop.wav"
    write_wav(amb_tmp, amb)
    amb_ogg = AUDIO_DIR / "amb_furnace_fire_loop.ogg"
    amb_wav = AUDIO_DIR / "amb_furnace_fire_loop.wav"
    if try_ogg(amb_tmp, amb_ogg, "48k"):
        write_meta_for(amb_ogg, streaming=True)
        print(f"  OGG {amb_ogg.name}: {amb_ogg.stat().st_size} bytes")
        if amb_wav.exists():
            amb_wav.unlink()
        meta_wav = Path(str(amb_wav) + ".meta")
        if meta_wav.exists():
            meta_wav.unlink()
    else:
        shutil.copy2(amb_tmp, amb_wav)
        write_meta_for(amb_wav, streaming=True)
        print(f"  WAV fallback {amb_wav.name}: {amb_wav.stat().st_size} bytes")

    shutil.rmtree(tmp_dir, ignore_errors=True)

    print("Generating SFX…")
    for name, samples in gen_sfx(rng).items():
        path = AUDIO_DIR / name
        write_wav(path, samples)
        write_meta_for(path, streaming=False)
        print(f"  {name}: {path.stat().st_size} bytes")

    # Prefer OGG for loops in Resources (smaller); keep WAV SFX.
    preferred = []
    for wav_name, ogg_name in [
        ("bgm_workshop_loop.wav", "bgm_workshop_loop.ogg"),
        ("amb_furnace_fire_loop.wav", "amb_furnace_fire_loop.ogg"),
    ]:
        ogg = AUDIO_DIR / ogg_name
        wav = AUDIO_DIR / wav_name
        preferred.append(ogg if ogg.is_file() else wav)

    sfx_names = [
        "sfx_sword_pickup.wav",
        "sfx_sword_place.wav",
        "sfx_hammer_hit_success.wav",
        "sfx_hammer_hit_great.wav",
        "sfx_hammer_hit_maintain.wav",
        "sfx_hammer_hit_damage.wav",
        "sfx_hammer_hit_destroy.wav",
        "sfx_furnace_preheat.wav",
        "sfx_bell_tribute.wav",
        "sfx_relic_pickup.wav",
        "sfx_ui_click.wav",
        "sfx_dragon_growl.wav",
    ]
    for name in sfx_names:
        preferred.append(AUDIO_DIR / name)

    # Mirror runtime-needed clips into Resources/Audio
    # For loops: prefer OGG only in Resources to save WeChat package size;
    # keep WAV masters in Audio/.
    for path in preferred:
        mirror_to_resources(path)

    # Also mirror WAV masters of loops into Audio only (already there).
    # Remove bulky WAV loops from Resources if OGG exists.
    for wav_name, ogg_name in [
        ("bgm_workshop_loop.wav", "bgm_workshop_loop.ogg"),
        ("amb_furnace_fire_loop.wav", "amb_furnace_fire_loop.ogg"),
    ]:
        if (RESOURCES_DIR / ogg_name).is_file():
            for extra in (RESOURCES_DIR / wav_name, Path(str(RESOURCES_DIR / wav_name) + ".meta")):
                if extra.exists():
                    extra.unlink()

    total = 0
    print("\nAsset sizes:")
    for folder in (AUDIO_DIR, RESOURCES_DIR):
        print(f"[{folder}]")
        for p in sorted(folder.iterdir()):
            if p.suffix.lower() in {".wav", ".ogg"}:
                total += p.stat().st_size
                print(f"  {p.name:32s} {p.stat().st_size:8d}")
    # Count unique content roughly via Audio folder only for budget
    audio_only = sum(p.stat().st_size for p in AUDIO_DIR.iterdir() if p.suffix.lower() in {".wav", ".ogg"})
    print(f"\nAudio/ source total: {audio_only} bytes ({audio_only / (1024 * 1024):.2f} MiB)")
    print(f"All wav/ogg on disk (incl. Resources mirrors): {total} bytes ({total / (1024 * 1024):.2f} MiB)")
    if audio_only > 1.2 * 1024 * 1024:
        print("WARNING: Audio/ exceeds 1.2 MiB budget — consider dropping WAV loops and keeping OGG only.", file=sys.stderr)
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
