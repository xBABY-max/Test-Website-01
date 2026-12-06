(function () {
  const THREAT_LABELS = ['SQLi', 'DDOS', 'XSS', 'TROJAN', 'BOTNET', 'RANSOM'];
  const SAFE_LABELS = ['TLS_OK', 'LK_NODE', 'HTTP/2', 'AI_SYNC', 'SSH_KEY'];
  const POWER_LABELS = ['EMP_BLAST', 'PATCH+20'];
  const LANE_KEYS = ['A', 'S', 'D', 'F'];

  class NeuralFirewallGame {
    constructor(canvas, callbacks) {
      this.canvas = canvas;
      this.ctx = canvas.getContext('2d');
      this.callbacks = callbacks || {};
      this.running = false;
      this.soundOn = true;
      this.audioCtx = null;

      this.packets = [];
      this.lasers = [];
      this.particles = [];
      this.popups = [];

      this.score = 0;
      this.wave = 1;
      this.combo = 1;
      this.integrity = 100;
      this.shake = 0;
      this.spawnTimer = 0;
      this.elapsed = 0;
      this.lastTs = 0;
      this.rafId = null;

      this.bindInputs();
      this.drawIdleFrame();
    }

    getCyberRank(score) {
      if (score >= 4000) return 'Quantum Overlord';
      if (score >= 2200) return 'Kernel Architect';
      if (score >= 1000) return 'Firewall Sentinel';
      if (score >= 400) return 'Packet Hunter';
      return 'Script Kiddie';
    }

    initAudio() {
      if (!this.soundOn) return;
      if (!this.audioCtx) {
        const AC = window.AudioContext || window.webkitAudioContext;
        if (AC) this.audioCtx = new AC();
      }
      if (this.audioCtx && this.audioCtx.state === 'suspended') {
        this.audioCtx.resume().catch(() => {});
      }
    }

    playTone(freq, duration, type, vol) {
      if (!this.soundOn || !this.audioCtx) return;
      try {
        const osc = this.audioCtx.createOscillator();
        const gain = this.audioCtx.createGain();
        osc.type = type || 'triangle';
        osc.frequency.setValueAtTime(freq, this.audioCtx.currentTime);
        osc.frequency.exponentialRampToValueAtTime(Math.max(40, freq * 0.45), this.audioCtx.currentTime + duration);
        gain.gain.setValueAtTime(vol || 0.08, this.audioCtx.currentTime);
        gain.gain.exponentialRampToValueAtTime(0.001, this.audioCtx.currentTime + duration);
        osc.connect(gain);
        gain.connect(this.audioCtx.destination);
        osc.start();
        osc.stop(this.audioCtx.currentTime + duration);
      } catch (_) {}
    }

    toggleSound() {
      this.soundOn = !this.soundOn;
      return this.soundOn;
    }

    bindInputs() {
      this.canvas.addEventListener('pointerdown', (e) => {
        if (!this.running) return;
        const rect = this.canvas.getBoundingClientRect();
        const x = (e.clientX - rect.left) * (this.canvas.width / rect.width);
        const y = (e.clientY - rect.top) * (this.canvas.height / rect.height);
        this.handleClick(x, y);
      });

      window.addEventListener('keydown', (e) => {
        if (!this.running) return;
        const k = e.key.toUpperCase();
        let lane = -1;
        if (k === 'A' || k === '1') lane = 0;
        else if (k === 'S' || k === '2') lane = 1;
        else if (k === 'D' || k === '3') lane = 2;
        else if (k === 'F' || k === '4') lane = 3;
        if (lane >= 0) {
          e.preventDefault();
          this.fireLane(lane);
        }
      });
    }

    start() {
      if (this.callbacks.canPlay && !this.callbacks.canPlay()) {
        if (this.callbacks.onRequireAuth) this.callbacks.onRequireAuth();
        return;
      }
      this.initAudio();
      this.packets = [];
      this.lasers = [];
      this.particles = [];
      this.popups = [];
      this.score = 0;
      this.wave = 1;
      this.combo = 1;
      this.integrity = 100;
      this.shake = 0;
      this.spawnTimer = 0.4;
      this.elapsed = 0;
      this.running = true;
      this.lastTs = performance.now();
      this.syncHud();
      this.playTone(540, 0.16, 'sine', 0.09);

      if (this.rafId) cancelAnimationFrame(this.rafId);
      const loop = (ts) => {
        const dt = Math.min(0.05, (ts - this.lastTs) / 1000);
        this.lastTs = ts;
        if (this.running) {
          this.update(dt);
          this.draw();
          this.rafId = requestAnimationFrame(loop);
        }
      };
      this.rafId = requestAnimationFrame(loop);
    }

    stop(reason) {
      this.running = false;
      if (this.rafId) cancelAnimationFrame(this.rafId);
      this.draw();
      if (this.callbacks.onGameOver) {
        this.callbacks.onGameOver({
          score: this.score,
          wave: this.wave,
          reason: reason || 'Core Breached'
        });
      }
    }

    laneCenterX(lane) {
      const w = this.canvas.width;
      const laneW = w / 4;
      return laneW * lane + laneW / 2;
    }

    spawnPacket() {
      const lane = Math.floor(Math.random() * 4);
      const roll = Math.random();
      let kind = 'threat';
      let hp = 1;
      let label = THREAT_LABELS[Math.floor(Math.random() * THREAT_LABELS.length)];

      if (roll < 0.08) {
        kind = 'power';
        label = POWER_LABELS[Math.floor(Math.random() * POWER_LABELS.length)];
      } else if (roll < 0.28) {
        kind = 'safe';
        label = SAFE_LABELS[Math.floor(Math.random() * SAFE_LABELS.length)];
      } else if (this.wave >= 3 && roll > 0.88) {
        kind = 'boss';
        hp = 3;
        label = '0-DAY TITAN';
      }

      const baseSpeed = 88 + this.wave * 24 + Math.random() * 32;
      this.packets.push({
        lane,
        x: this.laneCenterX(lane),
        y: -26,
        radius: kind === 'boss' ? 30 : 22,
        speed: kind === 'boss' ? baseSpeed * 0.72 : baseSpeed,
        kind,
        hp,
        maxHp: hp,
        label
      });
    }

    handleClick(x, y) {
      // Check direct hit on any packet first
      for (let i = this.packets.length - 1; i >= 0; i--) {
        const p = this.packets[i];
        const dist = Math.hypot(x - p.x, y - p.y);
        if (dist <= p.radius + 22) {
          this.hitPacket(i);
          return;
        }
      }
      // Otherwise fire at clicked lane
      const lane = Math.max(0, Math.min(3, Math.floor((x / this.canvas.width) * 4)));
      this.fireLane(lane);
    }

    fireLane(lane) {
      const startX = this.laneCenterX(lane);
      const startY = this.canvas.height - 44;

      // Target lowest packet in that lane
      let targetIdx = -1;
      let maxY = -999;
      for (let i = 0; i < this.packets.length; i++) {
        if (this.packets[i].lane === lane && this.packets[i].y > maxY) {
          maxY = this.packets[i].y;
          targetIdx = i;
        }
      }

      if (targetIdx >= 0) {
        const p = this.packets[targetIdx];
        this.lasers.push({ x1: startX, y1: startY, x2: p.x, y2: p.y, life: 0.14, color: '#22d3ee' });
        this.hitPacket(targetIdx);
      } else {
        this.lasers.push({ x1: startX, y1: startY, x2: startX, y2: 20, life: 0.1, color: 'rgba(56,189,248,0.45)' });
        this.playTone(220, 0.06, 'sine', 0.03);
      }
    }

    hitPacket(idx) {
      const p = this.packets[idx];
      if (!p) return;

      if (p.kind === 'safe') {
        // Penalize zapping a trusted packet
        this.combo = 1;
        this.integrity = Math.max(0, this.integrity - 8);
        this.shake = 8;
        this.emitParticles(p.x, p.y, '#10b981', 12);
        this.popups.push({ x: p.x, y: p.y, text: 'FALSE POSITIVE -8%', color: '#fb7185', life: 0.9 });
        this.packets.splice(idx, 1);
        this.playTone(150, 0.2, 'sawtooth', 0.08);
        if (this.integrity <= 0) this.stop('Firewall Overloaded');
        this.syncHud();
        return;
      }

      if (p.kind === 'power') {
        this.emitParticles(p.x, p.y, '#f59e0b', 20);
        if (p.label === 'PATCH+20') {
          this.integrity = Math.min(100, this.integrity + 20);
          this.popups.push({ x: p.x, y: p.y, text: 'CORE +20%', color: '#fbbf24', life: 1.0 });
        } else {
          // EMP clears all threat packets
          let cleared = 0;
          for (let j = this.packets.length - 1; j >= 0; j--) {
            if (this.packets[j].kind === 'threat' || this.packets[j].kind === 'boss') {
              this.emitParticles(this.packets[j].x, this.packets[j].y, '#22d3ee', 12);
              this.packets.splice(j, 1);
              cleared++;
            }
          }
          const bonus = cleared * 40;
          this.score += bonus;
          this.popups.push({ x: p.x, y: p.y, text: `EMP BLAST +${bonus}`, color: '#fbbf24', life: 1.1 });
        }
        const stillIdx = this.packets.indexOf(p);
        if (stillIdx >= 0) this.packets.splice(stillIdx, 1);
        this.playTone(760, 0.22, 'triangle', 0.09);
        this.syncHud();
        return;
      }

      // Threat or Boss
      p.hp -= 1;
      if (p.hp > 0) {
        this.emitParticles(p.x, p.y, '#f43f5e', 7);
        this.playTone(420, 0.08, 'square', 0.05);
        return;
      }

      const pts = (p.kind === 'boss' ? 180 : 50) * this.combo;
      this.score += pts;
      this.combo = Math.min(8, this.combo + 1);
      this.emitParticles(p.x, p.y, p.kind === 'boss' ? '#ec4899' : '#f43f5e', p.kind === 'boss' ? 24 : 14);
      this.popups.push({ x: p.x, y: p.y, text: `+${pts}`, color: '#22d3ee', life: 0.75 });
      this.packets.splice(idx, 1);
      this.playTone(p.kind === 'boss' ? 660 : 520, 0.12, 'triangle', 0.07);
      this.syncHud();
    }

    emitParticles(x, y, color, count) {
      for (let i = 0; i < count; i++) {
        const ang = Math.random() * Math.PI * 2;
        const spd = 60 + Math.random() * 190;
        this.particles.push({
          x, y,
          vx: Math.cos(ang) * spd,
          vy: Math.sin(ang) * spd,
          life: 0.45 + Math.random() * 0.25,
          maxLife: 0.7,
          color
        });
      }
    }

    update(dt) {
      this.elapsed += dt;
      const newWave = 1 + Math.floor(this.elapsed / 12);
      if (newWave > this.wave) {
        this.wave = newWave;
        this.popups.push({
          x: this.canvas.width / 2,
          y: 90,
          text: `WAVE ${this.wave} INCOMING!`,
          color: '#a855f7',
          life: 1.3
        });
        this.playTone(880, 0.22, 'sine', 0.08);
      }

      this.spawnTimer -= dt;
      if (this.spawnTimer <= 0) {
        this.spawnPacket();
        this.spawnTimer = Math.max(0.32, 1.15 - this.wave * 0.11);
      }

      const coreY = this.canvas.height - 46;
      for (let i = this.packets.length - 1; i >= 0; i--) {
        const p = this.packets[i];
        p.y += p.speed * dt;

        if (p.y >= coreY) {
          if (p.kind === 'safe') {
            this.score += 20 * this.combo;
            this.emitParticles(p.x, coreY, '#10b981', 8);
            this.popups.push({ x: p.x, y: coreY - 12, text: 'VERIFIED +20', color: '#10b981', life: 0.65 });
            this.playTone(640, 0.07, 'sine', 0.04);
          } else if (p.kind === 'threat' || p.kind === 'boss') {
            const dmg = p.kind === 'boss' ? 30 : 16;
            this.integrity = Math.max(0, this.integrity - dmg);
            this.combo = 1;
            this.shake = 12;
            this.emitParticles(p.x, coreY, '#f43f5e', 18);
            this.popups.push({ x: p.x, y: coreY - 12, text: `BREACH -${dmg}%`, color: '#f43f5e', life: 0.9 });
            this.playTone(110, 0.25, 'sawtooth', 0.1);
          }
          this.packets.splice(i, 1);
          this.syncHud();
          if (this.integrity <= 0) {
            this.stop('Core Firewall Breached!');
            return;
          }
        }
      }

      for (let i = this.lasers.length - 1; i >= 0; i--) {
        this.lasers[i].life -= dt;
        if (this.lasers[i].life <= 0) this.lasers.splice(i, 1);
      }

      for (let i = this.particles.length - 1; i >= 0; i--) {
        const pt = this.particles[i];
        pt.x += pt.vx * dt;
        pt.y += pt.vy * dt;
        pt.life -= dt;
        if (pt.life <= 0) this.particles.splice(i, 1);
      }

      for (let i = this.popups.length - 1; i >= 0; i--) {
        this.popups[i].y -= 36 * dt;
        this.popups[i].life -= dt;
        if (this.popups[i].life <= 0) this.popups.splice(i, 1);
      }

      if (this.shake > 0) this.shake = Math.max(0, this.shake - dt * 35);
    }

    syncHud() {
      if (this.callbacks.onHud) {
        this.callbacks.onHud({
          score: this.score,
          wave: this.wave,
          combo: this.combo,
          integrity: this.integrity
        });
      }
    }

    drawIdleFrame() {
      this.draw();
    }

    draw() {
      const ctx = this.ctx;
      const w = this.canvas.width;
      const h = this.canvas.height;
      ctx.save();
      if (this.shake > 0) {
        ctx.translate((Math.random() - 0.5) * this.shake, (Math.random() - 0.5) * this.shake);
      }

      // Background grid
      ctx.fillStyle = '#050912';
      ctx.fillRect(0, 0, w, h);

      const laneW = w / 4;
      ctx.strokeStyle = 'rgba(56, 189, 248, 0.14)';
      ctx.lineWidth = 1;
      for (let l = 1; l < 4; l++) {
        ctx.beginPath();
        ctx.moveTo(laneW * l, 0);
        ctx.lineTo(laneW * l, h);
        ctx.stroke();
      }

      // Horizontal scanlines
      ctx.strokeStyle = 'rgba(148, 163, 184, 0.06)';
      for (let y = 40; y < h; y += 46) {
        ctx.beginPath();
        ctx.moveTo(0, y);
        ctx.lineTo(w, y);
        ctx.stroke();
      }

      // Firewall Core Line & Nodes
      const coreY = h - 44;
      ctx.strokeStyle = 'rgba(6, 182, 212, 0.55)';
      ctx.lineWidth = 2;
      ctx.beginPath();
      ctx.moveTo(0, coreY);
      ctx.lineTo(w, coreY);
      ctx.stroke();

      for (let l = 0; l < 4; l++) {
        const cx = this.laneCenterX(l);
        ctx.fillStyle = '#0f172a';
        ctx.strokeStyle = '#06b6d4';
        ctx.lineWidth = 2;
        ctx.beginPath();
        ctx.arc(cx, coreY, 18, 0, Math.PI * 2);
        ctx.fill();
        ctx.stroke();

        ctx.fillStyle = '#e2e8f0';
        ctx.font = '700 13px "JetBrains Mono", monospace';
        ctx.textAlign = 'center';
        ctx.textBaseline = 'middle';
        ctx.fillText(LANE_KEYS[l], cx, coreY);
      }

      // Lasers
      for (const lz of this.lasers) {
        ctx.strokeStyle = lz.color;
        ctx.lineWidth = 4;
        ctx.beginPath();
        ctx.moveTo(lz.x1, lz.y1);
        ctx.lineTo(lz.x2, lz.y2);
        ctx.stroke();
      }

      // Packets
      for (const p of this.packets) {
        let fill = '#f43f5e';
        let stroke = '#fda4af';
        if (p.kind === 'safe') { fill = '#10b981'; stroke = '#6ee7b7'; }
        else if (p.kind === 'power') { fill = '#f59e0b'; stroke = '#fde68a'; }
        else if (p.kind === 'boss') { fill = '#be185d'; stroke = '#f472b6'; }

        ctx.fillStyle = fill;
        ctx.strokeStyle = stroke;
        ctx.lineWidth = 2;
        ctx.beginPath();
        ctx.roundRect(p.x - 42, p.y - 16, 84, 32, 8);
        ctx.fill();
        ctx.stroke();

        ctx.fillStyle = '#ffffff';
        ctx.font = '700 11px "JetBrains Mono", monospace';
        ctx.textAlign = 'center';
        ctx.textBaseline = 'middle';
        const txt = p.kind === 'boss' ? `${p.label} [${p.hp}]` : p.label;
        ctx.fillText(txt, p.x, p.y);
      }

      // Particles
      for (const pt of this.particles) {
        ctx.globalAlpha = Math.max(0, pt.life / pt.maxLife);
        ctx.fillStyle = pt.color;
        ctx.beginPath();
        ctx.arc(pt.x, pt.y, 3.2, 0, Math.PI * 2);
        ctx.fill();
      }
      ctx.globalAlpha = 1;

      // Floating Popups
      for (const pop of this.popups) {
        ctx.globalAlpha = Math.min(1, pop.life * 1.4);
        ctx.fillStyle = pop.color;
        ctx.font = '700 14px "JetBrains Mono", monospace';
        ctx.textAlign = 'center';
        ctx.fillText(pop.text, pop.x, pop.y);
      }
      ctx.globalAlpha = 1;

      ctx.restore();
    }
  }

  window.NeuralFirewallGame = NeuralFirewallGame;
})();
