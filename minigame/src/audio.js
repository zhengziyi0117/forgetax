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
      if (this.ctx) {
        this._buildNoiseBuffer();
      }
    }
    if (this.ctx && this.ctx.state === 'suspended' && typeof this.ctx.resume === 'function') {
      try {
        this.ctx.resume();
      } catch (e) {
        // ignore
      }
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
      for (let i = 0; i < len; i++) {
        data[i] = Math.random() * 2 - 1;
      }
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
      osc.frequency.exponentialRampToValueAtTime(240, now + 0.045);
      gain.gain.setValueAtTime(0.08, now);
      gain.gain.exponentialRampToValueAtTime(0.001, now + 0.05);
      osc.connect(gain);
      gain.connect(ctx.destination);
      osc.start(now);
      osc.stop(now + 0.055);
    } catch (e) {}
  }

  playBellows() {
    const ctx = this.ensureContext();
    if (!ctx || !this.noiseBuffer) return;
    const now = ctx.currentTime;
    try {
      const src = ctx.createBufferSource();
      src.buffer = this.noiseBuffer;
      const filter = ctx.createBiquadFilter();
      filter.type = 'bandpass';
      filter.frequency.setValueAtTime(280, now);
      filter.frequency.exponentialRampToValueAtTime(980, now + 0.14);
      filter.frequency.exponentialRampToValueAtTime(340, now + 0.30);
      filter.Q.value = 1.6;

      const gain = ctx.createGain();
      gain.gain.setValueAtTime(0.001, now);
      gain.gain.linearRampToValueAtTime(0.22, now + 0.07);
      gain.gain.exponentialRampToValueAtTime(0.001, now + 0.32);

      src.connect(filter);
      filter.connect(gain);
      gain.connect(ctx.destination);
      src.start(now);
      src.stop(now + 0.34);
    } catch (e) {}
  }

  playHammer(tier, quality, success) {
    const ctx = this.ensureContext();
    if (!ctx) return;
    const now = ctx.currentTime;
    try {
      // 随阶位升高的金属共鸣基频
      const baseFreq = 260 + Math.min(tier, 12) * 34;
      const ratios = quality === 'sweet' ? [1, 2.0, 3.01, 4.78] : quality === 'golden' ? [1, 2.41, 3.92] : [1, 2.76, 5.1];
      const dur = quality === 'sweet' ? 0.52 : quality === 'golden' ? 0.42 : 0.28;

      ratios.forEach((ratio, idx) => {
        const osc = ctx.createOscillator();
        const gain = ctx.createGain();
        osc.type = idx === 0 ? 'triangle' : 'sine';
        const f = baseFreq * ratio;
        osc.frequency.setValueAtTime(f * 1.03, now);
        osc.frequency.exponentialRampToValueAtTime(f, now + 0.03);
        const amp = (idx === 0 ? 0.24 : 0.12 / idx) * (success ? 1 : 0.65);
        gain.gain.setValueAtTime(amp, now);
        gain.gain.exponentialRampToValueAtTime(0.0008, now + dur / (1 + idx * 0.35));
        osc.connect(gain);
        gain.connect(ctx.destination);
        osc.start(now);
        osc.stop(now + dur);
      });

      // 锤击瞬态冲击声
      if (this.noiseBuffer) {
        const src = ctx.createBufferSource();
        src.buffer = this.noiseBuffer;
        const hp = ctx.createBiquadFilter();
        hp.type = 'highpass';
        hp.frequency.value = 1800;
        const ng = ctx.createGain();
        ng.gain.setValueAtTime(0.18, now);
        ng.gain.exponentialRampToValueAtTime(0.001, now + 0.045);
        src.connect(hp);
        hp.connect(ng);
        ng.connect(ctx.destination);
        src.start(now);
        src.stop(now + 0.05);
      }
    } catch (e) {}
  }

  playQuench() {
    const ctx = this.ensureContext();
    if (!ctx || !this.noiseBuffer) return;
    const now = ctx.currentTime;
    try {
      const src = ctx.createBufferSource();
      src.buffer = this.noiseBuffer;
      const bp = ctx.createBiquadFilter();
      bp.type = 'bandpass';
      bp.frequency.setValueAtTime(3200, now);
      bp.frequency.exponentialRampToValueAtTime(1100, now + 0.38);
      bp.Q.value = 0.9;
      const gain = ctx.createGain();
      gain.gain.setValueAtTime(0.20, now);
      gain.gain.exponentialRampToValueAtTime(0.001, now + 0.40);
      src.connect(bp);
      bp.connect(gain);
      gain.connect(ctx.destination);
      src.start(now);
      src.stop(now + 0.42);
    } catch (e) {}
  }

  playShatter() {
    const ctx = this.ensureContext();
    if (!ctx) return;
    const now = ctx.currentTime;
    try {
      const freqs = [920, 610, 385, 220];
      freqs.forEach((f, i) => {
        const osc = ctx.createOscillator();
        const g = ctx.createGain();
        osc.type = 'sawtooth';
        osc.frequency.setValueAtTime(f, now + i * 0.025);
        osc.frequency.exponentialRampToValueAtTime(f * 0.48, now + 0.24 + i * 0.03);
        g.gain.setValueAtTime(0.11, now + i * 0.025);
        g.gain.exponentialRampToValueAtTime(0.001, now + 0.28 + i * 0.03);
        osc.connect(g);
        g.connect(ctx.destination);
        osc.start(now + i * 0.025);
        osc.stop(now + 0.32 + i * 0.03);
      });
      if (this.noiseBuffer) {
        const src = ctx.createBufferSource();
        src.buffer = this.noiseBuffer;
        const hp = ctx.createBiquadFilter();
        hp.type = 'highpass';
        hp.frequency.value = 1400;
        const ng = ctx.createGain();
        ng.gain.setValueAtTime(0.26, now);
        ng.gain.exponentialRampToValueAtTime(0.001, now + 0.22);
        src.connect(hp);
        hp.connect(ng);
        ng.connect(ctx.destination);
        src.start(now);
        src.stop(now + 0.24);
      }
    } catch (e) {}
  }

  playTrance() {
    const ctx = this.ensureContext();
    if (!ctx) return;
    const now = ctx.currentTime;
    // 中国五声音阶（D5 E5 G5 A5 D6）
    const notes = [587.33, 659.25, 783.99, 880.0, 1174.66];
    try {
      notes.forEach((freq, i) => {
        const osc = ctx.createOscillator();
        const g = ctx.createGain();
        osc.type = 'sine';
        const t = now + i * 0.065;
        osc.frequency.setValueAtTime(freq, t);
        g.gain.setValueAtTime(0.001, t);
        g.gain.linearRampToValueAtTime(0.14, t + 0.02);
        g.gain.exponentialRampToValueAtTime(0.001, t + 0.42);
        osc.connect(g);
        g.connect(ctx.destination);
        osc.start(t);
        osc.stop(t + 0.45);
      });
    } catch (e) {}
  }

  playCoin() {
    const ctx = this.ensureContext();
    if (!ctx) return;
    const now = ctx.currentTime;
    try {
      [1180, 1568].forEach((freq, i) => {
        const osc = ctx.createOscillator();
        const g = ctx.createGain();
        osc.type = 'sine';
        const t = now + i * 0.06;
        osc.frequency.setValueAtTime(freq, t);
        g.gain.setValueAtTime(0.12, t);
        g.gain.exponentialRampToValueAtTime(0.001, t + 0.22);
        osc.connect(g);
        g.connect(ctx.destination);
        osc.start(t);
        osc.stop(t + 0.24);
      });
    } catch (e) {}
  }

  playSlash(hitTarget) {
    const ctx = this.ensureContext();
    if (!ctx) return;
    const now = ctx.currentTime;
    try {
      if (this.noiseBuffer) {
        const src = ctx.createBufferSource();
        src.buffer = this.noiseBuffer;
        const bp = ctx.createBiquadFilter();
        bp.type = 'bandpass';
        bp.frequency.setValueAtTime(2400, now);
        bp.frequency.exponentialRampToValueAtTime(520, now + 0.14);
        bp.Q.value = 1.4;
        const g = ctx.createGain();
        g.gain.setValueAtTime(0.18, now);
        g.gain.exponentialRampToValueAtTime(0.001, now + 0.15);
        src.connect(bp);
        bp.connect(g);
        g.connect(ctx.destination);
        src.start(now);
        src.stop(now + 0.16);
      }
      if (hitTarget) {
        const osc = ctx.createOscillator();
        const g = ctx.createGain();
        osc.type = 'triangle';
        osc.frequency.setValueAtTime(360, now + 0.02);
        osc.frequency.exponentialRampToValueAtTime(110, now + 0.10);
        g.gain.setValueAtTime(0.18, now + 0.02);
        g.gain.exponentialRampToValueAtTime(0.001, now + 0.11);
        osc.connect(g);
        g.connect(ctx.destination);
        osc.start(now + 0.02);
        osc.stop(now + 0.12);
      }
    } catch (e) {}
  }
}

module.exports = { SoundEngine };
