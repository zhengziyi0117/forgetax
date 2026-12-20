'use strict';

// 纯 WebAudio 合成音效（兼容微信 wx.createWebAudioContext 与浏览器 AudioContext）
class SoundEngine {
  constructor(platform) {
    this.platform = platform;
    this.ctx = null;
    this.muted = false;
    this.noiseBuffer = null;
  }

  ensureContext() {
    if (this.muted) return null;
    if (!this.ctx) {
      this.ctx = this.platform.createAudioContext();
      if (this.ctx) this._buildNoiseBuffer();
    }
    if (this.ctx && this.ctx.state === 'suspended' && typeof this.ctx.resume === 'function') {
      try { this.ctx.resume(); } catch (e) {}
    }
    return this.ctx;
  }

  unlock() {
    this.ensureContext();
  }

  setMuted(flag) {
    this.muted = !!flag;
  }

  _buildNoiseBuffer() {
    try {
      const sr = this.ctx.sampleRate || 44100;
      const len = Math.floor(sr * 0.5);
      const buf = this.ctx.createBuffer(1, len, sr);
      const data = buf.getChannelData(0);
      for (let i = 0; i < len; i++) data[i] = Math.random() * 2 - 1;
      this.noiseBuffer = buf;
    } catch (e) {
      this.noiseBuffer = null;
    }
  }

  playClick() {
    const ctx = this.ensureContext();
    if (!ctx) return;
    const now = ctx.currentTime;
    try {
      const osc = ctx.createOscillator();
      const gain = ctx.createGain();
      osc.type = 'triangle';
      osc.frequency.setValueAtTime(520, now);
      osc.frequency.exponentialRampToValueAtTime(240, now + 0.04);
      gain.gain.setValueAtTime(0.07, now);
      gain.gain.exponentialRampToValueAtTime(0.001, now + 0.045);
      osc.connect(gain);
      gain.connect(ctx.destination);
      osc.start(now);
      osc.stop(now + 0.05);
    } catch (e) {}
  }

  playPreheat() {
    const ctx = this.ensureContext();
    if (!ctx || !this.noiseBuffer) return;
    const now = ctx.currentTime;
    try {
      const src = ctx.createBufferSource();
      src.buffer = this.noiseBuffer;
      const filter = ctx.createBiquadFilter();
      filter.type = 'bandpass';
      filter.frequency.setValueAtTime(280, now);
      filter.frequency.exponentialRampToValueAtTime(980, now + 0.24);
      filter.Q.value = 1.6;
      const gain = ctx.createGain();
      gain.gain.setValueAtTime(0.01, now);
      gain.gain.linearRampToValueAtTime(0.18, now + 0.08);
      gain.gain.exponentialRampToValueAtTime(0.001, now + 0.34);
      src.connect(filter);
      filter.connect(gain);
      gain.connect(ctx.destination);
      src.start(now);
      src.stop(now + 0.36);
    } catch (e) {}
  }

  playHammer(level, outcome) {
    const ctx = this.ensureContext();
    if (!ctx) return;
    const now = ctx.currentTime;
    const baseFreq = 260 + Math.min(level || 0, 30) * 18;
    try {
      // 铁砧金属主音
      const osc = ctx.createOscillator();
      const gain = ctx.createGain();
      osc.type = outcome === 'damage' ? 'sawtooth' : 'triangle';
      const startF = outcome === 'great' ? baseFreq * 1.45 : (outcome === 'damage' ? baseFreq * 0.65 : baseFreq);
      osc.frequency.setValueAtTime(startF, now);
      osc.frequency.exponentialRampToValueAtTime(startF * 0.55, now + 0.16);
      gain.gain.setValueAtTime(outcome === 'great' ? 0.18 : 0.13, now);
      gain.gain.exponentialRampToValueAtTime(0.001, now + 0.18);
      osc.connect(gain);
      gain.connect(ctx.destination);
      osc.start(now);
      osc.stop(now + 0.19);

      // 高频泛音
      const osc2 = ctx.createOscillator();
      const gain2 = ctx.createGain();
      osc2.type = 'sine';
      osc2.frequency.setValueAtTime(startF * 2.4, now);
      gain2.gain.setValueAtTime(outcome === 'great' ? 0.12 : 0.06, now);
      gain2.gain.exponentialRampToValueAtTime(0.001, now + 0.22);
      osc2.connect(gain2);
      gain2.connect(ctx.destination);
      osc2.start(now);
      osc2.stop(now + 0.24);

      if (outcome === 'great') {
        const chime = ctx.createOscillator();
        const cg = ctx.createGain();
        chime.type = 'sine';
        chime.frequency.setValueAtTime(1180, now + 0.04);
        chime.frequency.exponentialRampToValueAtTime(1760, now + 0.2);
        cg.gain.setValueAtTime(0.09, now + 0.04);
        cg.gain.exponentialRampToValueAtTime(0.001, now + 0.28);
        chime.connect(cg);
        cg.connect(ctx.destination);
        chime.start(now + 0.04);
        chime.stop(now + 0.3);
      }
    } catch (e) {}
  }

  playShatter() {
    const ctx = this.ensureContext();
    if (!ctx) return;
    const now = ctx.currentTime;
    try {
      if (this.noiseBuffer) {
        const src = ctx.createBufferSource();
        src.buffer = this.noiseBuffer;
        const filter = ctx.createBiquadFilter();
        filter.type = 'highpass';
        filter.frequency.setValueAtTime(1400, now);
        const gain = ctx.createGain();
        gain.gain.setValueAtTime(0.24, now);
        gain.gain.exponentialRampToValueAtTime(0.001, now + 0.32);
        src.connect(filter);
        filter.connect(gain);
        gain.connect(ctx.destination);
        src.start(now);
        src.stop(now + 0.35);
      }
      const osc = ctx.createOscillator();
      const gain = ctx.createGain();
      osc.type = 'sawtooth';
      osc.frequency.setValueAtTime(220, now);
      osc.frequency.exponentialRampToValueAtTime(52, now + 0.35);
      gain.gain.setValueAtTime(0.16, now);
      gain.gain.exponentialRampToValueAtTime(0.001, now + 0.38);
      osc.connect(gain);
      gain.connect(ctx.destination);
      osc.start(now);
      osc.stop(now + 0.4);
    } catch (e) {}
  }

  playFrenzyStart() {
    const ctx = this.ensureContext();
    if (!ctx) return;
    const now = ctx.currentTime;
    try {
      const notes = [440, 554, 659, 880];
      for (let i = 0; i < notes.length; i++) {
        const osc = ctx.createOscillator();
        const gain = ctx.createGain();
        osc.type = 'triangle';
        osc.frequency.setValueAtTime(notes[i], now + i * 0.05);
        gain.gain.setValueAtTime(0.1, now + i * 0.05);
        gain.gain.exponentialRampToValueAtTime(0.001, now + i * 0.05 + 0.32);
        osc.connect(gain);
        gain.connect(ctx.destination);
        osc.start(now + i * 0.05);
        osc.stop(now + i * 0.05 + 0.34);
      }
    } catch (e) {}
  }

  playBell() {
    const ctx = this.ensureContext();
    if (!ctx) return;
    const now = ctx.currentTime;
    try {
      const freqs = [220, 440, 659];
      for (let i = 0; i < freqs.length; i++) {
        const osc = ctx.createOscillator();
        const gain = ctx.createGain();
        osc.type = 'sine';
        osc.frequency.setValueAtTime(freqs[i], now);
        gain.gain.setValueAtTime(i === 0 ? 0.18 : 0.08, now);
        gain.gain.exponentialRampToValueAtTime(0.001, now + 0.85);
        osc.connect(gain);
        gain.connect(ctx.destination);
        osc.start(now);
        osc.stop(now + 0.9);
      }
    } catch (e) {}
  }

  playCoin() {
    const ctx = this.ensureContext();
    if (!ctx) return;
    const now = ctx.currentTime;
    try {
      const osc = ctx.createOscillator();
      const gain = ctx.createGain();
      osc.type = 'sine';
      osc.frequency.setValueAtTime(980, now);
      osc.frequency.setValueAtTime(1320, now + 0.06);
      gain.gain.setValueAtTime(0.1, now);
      gain.gain.exponentialRampToValueAtTime(0.001, now + 0.22);
      osc.connect(gain);
      gain.connect(ctx.destination);
      osc.start(now);
      osc.stop(now + 0.24);
    } catch (e) {}
  }

  playUndo() {
    const ctx = this.ensureContext();
    if (!ctx) return;
    const now = ctx.currentTime;
    try {
      const osc = ctx.createOscillator();
      const gain = ctx.createGain();
      osc.type = 'sine';
      osc.frequency.setValueAtTime(720, now);
      osc.frequency.exponentialRampToValueAtTime(340, now + 0.18);
      gain.gain.setValueAtTime(0.1, now);
      gain.gain.exponentialRampToValueAtTime(0.001, now + 0.2);
      osc.connect(gain);
      gain.connect(ctx.destination);
      osc.start(now);
      osc.stop(now + 0.22);
    } catch (e) {}
  }

  playSlash(isUltimate) {
    const ctx = this.ensureContext();
    if (!ctx) return;
    const now = ctx.currentTime;
    try {
      if (this.noiseBuffer) {
        const src = ctx.createBufferSource();
        src.buffer = this.noiseBuffer;
        const filter = ctx.createBiquadFilter();
        filter.type = 'bandpass';
        filter.frequency.setValueAtTime(isUltimate ? 2200 : 1400, now);
        filter.frequency.exponentialRampToValueAtTime(320, now + (isUltimate ? 0.35 : 0.16));
        const gain = ctx.createGain();
        gain.gain.setValueAtTime(isUltimate ? 0.24 : 0.15, now);
        gain.gain.exponentialRampToValueAtTime(0.001, now + (isUltimate ? 0.38 : 0.18));
        src.connect(filter);
        filter.connect(gain);
        gain.connect(ctx.destination);
        src.start(now);
        src.stop(now + (isUltimate ? 0.4 : 0.2));
      }
      const osc = ctx.createOscillator();
      const gain = ctx.createGain();
      osc.type = isUltimate ? 'sawtooth' : 'triangle';
      osc.frequency.setValueAtTime(isUltimate ? 880 : 520, now);
      osc.frequency.exponentialRampToValueAtTime(110, now + (isUltimate ? 0.38 : 0.14));
      gain.gain.setValueAtTime(isUltimate ? 0.16 : 0.1, now);
      gain.gain.exponentialRampToValueAtTime(0.001, now + (isUltimate ? 0.4 : 0.16));
      osc.connect(gain);
      gain.connect(ctx.destination);
      osc.start(now);
      osc.stop(now + (isUltimate ? 0.42 : 0.18));
    } catch (e) {}
  }

  playDragonRoar() {
    const ctx = this.ensureContext();
    if (!ctx) return;
    const now = ctx.currentTime;
    try {
      const osc = ctx.createOscillator();
      const gain = ctx.createGain();
      osc.type = 'sawtooth';
      osc.frequency.setValueAtTime(140, now);
      osc.frequency.exponentialRampToValueAtTime(55, now + 0.55);
      gain.gain.setValueAtTime(0.2, now);
      gain.gain.exponentialRampToValueAtTime(0.001, now + 0.6);
      osc.connect(gain);
      gain.connect(ctx.destination);
      osc.start(now);
      osc.stop(now + 0.62);
    } catch (e) {}
  }
}

module.exports = { SoundEngine };
