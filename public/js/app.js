(function () {
  const state = {
    siteConfig: null,
    news: [],
    knowledge: [],
    currentUser: null,
    regionFilter: 'ALL',
    categoryFilter: 'ALL',
    searchQuery: '',
    authMode: 'signin', // 'signin' | 'signup'
    challengeToken: '',
    sliderPassed: false,
    usernameAvailable: false,
    googlePendingCredential: '',
    googleNeedsUsername: false,
    game: null
  };

  const $ = (id) => document.getElementById(id);

  function showToast(msg) {
    const box = document.createElement('div');
    box.className = 'toast';
    box.textContent = msg;
    $('toastContainer').appendChild(box);
    setTimeout(() => {
      box.style.opacity = '0';
      setTimeout(() => box.remove(), 240);
    }, 3400);
  }

  async function api(url, opts) {
    const res = await fetch(url, {
      credentials: 'same-origin',
      headers: { 'Content-Type': 'application/json', ...(opts && opts.headers ? opts.headers : {}) },
      ...opts
    });
    const data = await res.json().catch(() => ({ ok: false, error: 'Invalid server response' }));
    if (!res.ok) {
      throw new Error(data.error || `HTTP ${res.status}`);
    }
    return data;
  }

  function escapeHtml(str) {
    return String(str || '')
      .replace(/&/g, '&amp;')
      .replace(/</g, '&lt;')
      .replace(/>/g, '&gt;')
      .replace(/"/g, '&quot;')
      .replace(/'/g, '&#39;');
  }

  function formatRelativeTime(iso) {
    if (!iso) return 'Just now';
    const d = new Date(iso);
    if (isNaN(d.getTime())) return 'Recently';
    const diffSec = Math.floor((Date.now() - d.getTime()) / 1000);
    if (diffSec < 60) return 'Just now';
    if (diffSec < 3600) return `${Math.floor(diffSec / 60)}m ago`;
    if (diffSec < 86400) return `${Math.floor(diffSec / 3600)}h ago`;
    return d.toLocaleDateString(undefined, { month: 'short', day: 'numeric' });
  }

  // ================= THEME TOGGLE (TOP NAVBAR) =================
  function initTheme() {
    const saved = localStorage.getItem('tp_theme') || 'dark';
    applyTheme(saved);
    $('themeToggleBtn').addEventListener('click', () => {
      const next = document.documentElement.getAttribute('data-theme') === 'dark' ? 'light' : 'dark';
      applyTheme(next);
      localStorage.setItem('tp_theme', next);
    });
  }

  function applyTheme(theme) {
    document.documentElement.setAttribute('data-theme', theme);
    $('themeToggleLabel').textContent = theme === 'dark' ? 'Dark' : 'Light';
  }

  // ================= HERO NEURAL PARTICLE CANVAS =================
  function initHeroCanvas() {
    const canvas = $('heroCanvas');
    if (!canvas) return;
    const ctx = canvas.getContext('2d');
    let particles = [];

    function resize() {
      canvas.width = canvas.offsetWidth || window.innerWidth;
      canvas.height = canvas.offsetHeight || 480;
      const count = Math.min(55, Math.floor(canvas.width / 24));
      particles = Array.from({ length: count }, () => ({
        x: Math.random() * canvas.width,
        y: Math.random() * canvas.height,
        vx: (Math.random() - 0.5) * 0.55,
        vy: (Math.random() - 0.5) * 0.55,
        r: 1.5 + Math.random() * 1.8
      }));
    }

    function step() {
      ctx.clearRect(0, 0, canvas.width, canvas.height);
      const isDark = document.documentElement.getAttribute('data-theme') === 'dark';
      const dotColor = isDark ? 'rgba(34, 211, 238, 0.55)' : 'rgba(2, 132, 199, 0.45)';
      const lineBase = isDark ? '56, 189, 248' : '2, 132, 199';

      for (let i = 0; i < particles.length; i++) {
        const p = particles[i];
        p.x += p.vx;
        p.y += p.vy;
        if (p.x < 0 || p.x > canvas.width) p.vx *= -1;
        if (p.y < 0 || p.y > canvas.height) p.vy *= -1;

        ctx.fillStyle = dotColor;
        ctx.beginPath();
        ctx.arc(p.x, p.y, p.r, 0, Math.PI * 2);
        ctx.fill();

        for (let j = i + 1; j < particles.length; j++) {
          const q = particles[j];
          const d = Math.hypot(p.x - q.x, p.y - q.y);
          if (d < 130) {
            ctx.strokeStyle = `rgba(${lineBase}, ${(1 - d / 130) * 0.22})`;
            ctx.lineWidth = 1;
            ctx.beginPath();
            ctx.moveTo(p.x, p.y);
            ctx.lineTo(q.x, q.y);
            ctx.stroke();
          }
        }
      }
      requestAnimationFrame(step);
    }

    resize();
    window.addEventListener('resize', resize);
    step();
  }

  // ================= SCROLL PROGRESS & REVEAL =================
  function initScrollEffects() {
    window.addEventListener('scroll', () => {
      const docH = document.documentElement.scrollHeight - window.innerHeight;
      const pct = docH > 0 ? (window.scrollY / docH) * 100 : 0;
      $('scrollProgress').style.width = `${pct}%`;
    }, { passive: true });

    const observer = new IntersectionObserver((entries) => {
      entries.forEach((entry) => {
        if (entry.isIntersecting) {
          entry.target.classList.add('visible');
        }
      });
    }, { threshold: 0.08 });

    document.querySelectorAll('.reveal').forEach((el) => observer.observe(el));
  }

  // ================= BOOTSTRAP & RENDERING =================
  async function loadBootstrap() {
    try {
      const data = await api('/api/bootstrap');
      state.siteConfig = data.siteConfig;
      state.news = data.news || [];
      state.knowledge = data.knowledge || [];
      state.currentUser = data.currentUser || null;

      renderSiteConfig();
      renderAuthState();
      renderNews();
      renderKnowledge();
      updateTelemetry();
      initGoogleIdentityIfConfigured();
    } catch (err) {
      showToast('Failed to load site data: ' + err.message);
    }
  }

  function renderSiteConfig() {
    const cfg = state.siteConfig;
    if (!cfg) return;
    $('navSiteName').textContent = cfg.siteName || 'TechPulse LK';
    $('footerSiteName').textContent = cfg.siteName || 'TechPulse LK';
    $('navTagline').textContent = cfg.tagline || 'Sri Lanka & Global Tech Hub';
    $('announcementText').textContent = cfg.announcement || '';
    $('heroBadge').textContent = cfg.heroBadge || '';
    $('heroTitle').textContent = cfg.heroTitle || '';
    $('heroSubtitle').textContent = cfg.heroSubtitle || '';
    $('statSyncInterval').textContent = `${cfg.autoUpdateHours || 24}h`;
    document.title = `${cfg.siteName} — ${cfg.tagline}`;
  }

  function updateTelemetry() {
    const lk = state.news.filter((n) => n.region === 'LK').length;
    const gl = state.news.filter((n) => n.region === 'GLOBAL').length;
    $('statLkCount').textContent = lk;
    $('statGlobalCount').textContent = gl;
    $('statKnowledgeCount').textContent = state.knowledge.length;

    const cfg = state.siteConfig;
    if (cfg && cfg.lastNewsSyncAt) {
      $('lastSyncTime').textContent = formatRelativeTime(cfg.lastNewsSyncAt);
    } else {
      $('lastSyncTime').textContent = 'Syncing now...';
    }

    if (cfg && cfg.nextNewsSyncAt) {
      const ms = new Date(cfg.nextNewsSyncAt).getTime() - Date.now();
      if (ms > 0) {
        const hrs = Math.floor(ms / 3600000);
        const mins = Math.floor((ms % 3600000) / 60000);
        $('nextSyncCountdown').textContent = `${hrs}h ${mins}m`;
      } else {
        $('nextSyncCountdown').textContent = 'Due soon';
      }
    }

    // Breaking Ticker
    const topHeadlines = state.news.slice(0, 10);
    if (topHeadlines.length > 0) {
      $('tickerTrack').innerHTML = topHeadlines
        .map((n) => `<span><strong>${n.region === 'LK' ? '🇱🇰 LK' : '🌍 GLOBAL'}</strong> • ${escapeHtml(n.title)}</span>`)
        .join('');
    }
  }

  function renderAuthState() {
    const u = state.currentUser;
    if (u) {
      $('authGuestActions').classList.add('hidden');
      $('authUserPanel').classList.remove('hidden');
      $('userHandleText').textContent = `@${u.username}`;
      $('userScoreText').textContent = `Best: ${u.highScore || 0}`;
      $('userAvatarInitial').textContent = (u.username || 'U')[0].toUpperCase();
      $('userAvatarInitial').style.background = u.avatarColor || '#06b6d4';

      // Unlock Mini-Game
      $('gameLockOverlay').classList.add('hidden');
      $('navGameLockBadge').textContent = '🎮';
      $('playerStatsBar').classList.remove('hidden');
      $('gameOperatorName').textContent = `@${u.username}`;
      $('gamePersonalBest').textContent = u.highScore || 0;
      $('gameCyberRank').textContent = state.game ? state.game.getCyberRank(u.highScore || 0) : 'Script Kiddie';

      // Admin Studio visible ONLY to Admin
      if (u.role === 'admin') {
        $('navAdminBtn').classList.remove('hidden');
      } else {
        $('navAdminBtn').classList.add('hidden');
      }
    } else {
      $('authGuestActions').classList.remove('hidden');
      $('authUserPanel').classList.add('hidden');
      $('navAdminBtn').classList.add('hidden');
      $('gameLockOverlay').classList.remove('hidden');
      $('navGameLockBadge').textContent = '🔒';
      $('playerStatsBar').classList.add('hidden');
      if (state.game && state.game.running) {
        state.game.stop('Signed Out');
      }
    }
  }

  function renderNews() {
    const grid = $('newsGrid');
    const q = state.searchQuery.toLowerCase();
    const filtered = state.news.filter((n) => {
      if (state.regionFilter !== 'ALL' && n.region !== state.regionFilter) return false;
      if (state.categoryFilter !== 'ALL' && n.category !== state.categoryFilter) return false;
      if (q) {
        const hay = `${n.title} ${n.summary} ${n.source} ${n.category}`.toLowerCase();
        if (!hay.includes(q)) return false;
      }
      return true;
    });

    if (filtered.length === 0) {
      grid.innerHTML = `<div class="news-card"><p>No matching tech releases found. Try clearing your filter or search.</p></div>`;
      return;
    }

    grid.innerHTML = filtered.map((n, idx) => {
      const regionBadge = n.region === 'LK'
        ? `<span class="region-tag region-lk">🇱🇰 SRI LANKA</span>`
        : `<span class="region-tag region-global">🌍 GLOBAL</span>`;
      const pin = n.isPinned ? `📌 ` : '';
      return `
        <article class="news-card" style="animation-delay:${Math.min(idx * 35, 300)}ms">
          <div class="card-badges">
            ${regionBadge}
            <span class="cat-tag">${escapeHtml(n.category)}</span>
          </div>
          <h3>${pin}${escapeHtml(n.title)}</h3>
          <p>${escapeHtml(n.summary)}</p>
          <div class="card-footer">
            <span>${escapeHtml(n.source)} • ${formatRelativeTime(n.publishedAt)}</span>
            <button class="btn-link read-news-btn" data-news-id="${escapeHtml(n.id)}" type="button">Read Brief →</button>
          </div>
        </article>
      `;
    }).join('');

    grid.querySelectorAll('.read-news-btn').forEach((btn) => {
      btn.addEventListener('click', () => {
        const item = state.news.find((x) => x.id === btn.dataset.newsId);
        if (item) openNewsReader(item);
      });
    });
  }

  function renderKnowledge() {
    const grid = $('knowledgeGrid');
    grid.innerHTML = state.knowledge.map((k) => `
      <article class="knowledge-card" data-know-id="${escapeHtml(k.id)}">
        <div class="card-badges">
          <span class="diff-badge">${escapeHtml(k.difficulty)}</span>
          <span class="cat-tag">${escapeHtml(k.readTime)}</span>
        </div>
        <h3>${escapeHtml(k.title)}</h3>
        <p>${escapeHtml(k.summary)}</p>
        <div class="tag-row">
          ${(k.tags || []).map((t) => `<span class="tag-chip">#${escapeHtml(t)}</span>`).join('')}
        </div>
        <div class="card-footer">
          <span>${escapeHtml(k.category)}</span>
          <span class="read-link">Open Guide →</span>
        </div>
      </article>
    `).join('');

    grid.querySelectorAll('.knowledge-card').forEach((card) => {
      card.addEventListener('click', () => {
        const art = state.knowledge.find((x) => x.id === card.dataset.knowId);
        if (art) openKnowledgeReader(art);
      });
    });
  }

  function openNewsReader(item) {
    $('readerMeta').innerHTML = `
      <span class="region-tag ${item.region === 'LK' ? 'region-lk' : 'region-global'}">${item.region === 'LK' ? '🇱🇰 SRI LANKA' : '🌍 GLOBAL'}</span>
      <span class="diff-badge">${escapeHtml(item.category)}</span>
      <span class="cat-tag">${escapeHtml(item.source)} • ${formatRelativeTime(item.publishedAt)}</span>
    `;
    $('readerTitle').textContent = item.title;
    $('readerBody').innerHTML = `<p>${escapeHtml(item.summary)}</p>`;
    $('readerFooter').innerHTML = item.url && item.url !== '#'
      ? `<span>Auto-synced Tech Release</span><a class="btn btn-primary btn-sm" href="${escapeHtml(item.url)}" target="_blank" rel="noopener noreferrer">Open Original Source ↗</a>`
      : `<span>TechPulse LK Editorial</span>`;
    $('readerModal').classList.remove('hidden');
  }

  function openKnowledgeReader(art) {
    $('readerMeta').innerHTML = `
      <span class="diff-badge">${escapeHtml(art.difficulty)}</span>
      <span class="cat-tag">${escapeHtml(art.category)} • ${escapeHtml(art.readTime)}</span>
    `;
    $('readerTitle').textContent = art.title;

    const htmlLines = (art.content || '').split('\n').map((line) => {
      const tr = line.trim();
      if (!tr) return '';
      if (tr.startsWith('## ')) return `<h4>${escapeHtml(tr.slice(3))}</h4>`;
      if (tr.startsWith('- ')) return `<li>${formatInlineBold(tr.slice(2))}</li>`;
      return `<p>${formatInlineBold(tr)}</p>`;
    }).join('');

    $('readerBody').innerHTML = htmlLines;
    $('readerFooter').innerHTML = `<span>Author: ${escapeHtml(art.author || 'TechPulse Editorial')}</span><span>Updated ${formatRelativeTime(art.updatedAt)}</span>`;
    $('readerModal').classList.remove('hidden');
  }

  function formatInlineBold(text) {
    let safe = escapeHtml(text);
    safe = safe.replace(/\*\*(.+?)\*\*/g, '<strong>$1</strong>');
    safe = safe.replace(/`(.+?)`/g, '<code>$1</code>');
    return safe;
  }

  // ================= AUTH & BOT VERIFIER =================
  async function fetchBotChallenge() {
    $('challengeQuestion').textContent = 'Loading check...';
    $('challengeAnswer').value = '';
    $('humanSlider').value = 0;
    state.sliderPassed = false;
    $('sliderStatusText').textContent = 'Slide all the way right to unlock →';
    $('sliderStatusText').classList.remove('verified');
    try {
      const res = await api('/api/auth/challenge');
      state.challengeToken = res.challenge.challengeToken;
      $('challengeQuestion').textContent = res.challenge.question;
    } catch (err) {
      $('challengeQuestion').textContent = 'Error loading check. Click Refresh.';
    }
  }

  function openAuthModal(mode) {
    state.authMode = mode === 'signup' ? 'signup' : 'signin';
    $('authErrorBox').classList.add('hidden');
    $('googleFlowBox').classList.add('hidden');
    $('googleUsernameGroup').classList.add('hidden');
    state.googlePendingCredential = '';
    state.googleNeedsUsername = false;
    updateAuthModeUI();
    fetchBotChallenge();
    $('authModal').classList.remove('hidden');
  }

  function updateAuthModeUI() {
    const isUp = state.authMode === 'signup';
    $('tabSignIn').classList.toggle('active', !isUp);
    $('tabSignUp').classList.toggle('active', isUp);
    $('signUpUsernameGroup').classList.toggle('hidden', !isUp);
    $('authModalTitle').textContent = isUp ? 'Create Free TechPulse Account' : 'Sign In to TechPulse LK';
    $('authEmailLabel').textContent = isUp ? 'Email Address' : 'Email or Username';
    $('authEmail').placeholder = isUp ? 'you@example.com' : 'you@example.com or @username';
    $('authSubmitBtn').textContent = isUp ? 'Create Account' : 'Sign In';
  }

  let usernameTimer = null;
  async function checkUsernameLive(inputEl, statusEl) {
    const val = inputEl.value.trim();
    if (!val) {
      statusEl.textContent = 'Usernames are unique and cannot repeat.';
      statusEl.className = 'field-hint';
      return false;
    }
    try {
      const res = await api(`/api/auth/check-username?username=${encodeURIComponent(val)}`);
      statusEl.textContent = res.reason;
      statusEl.className = `field-hint ${res.valid && res.available ? 'hint-ok' : 'hint-err'}`;
      return res.valid && res.available;
    } catch {
      return false;
    }
  }

  function initGoogleIdentityIfConfigured() {
    const clientId = state.siteConfig && state.siteConfig.googleClientId;
    if (clientId && window.google && window.google.accounts && window.google.accounts.id) {
      try {
        window.google.accounts.id.initialize({
          client_id: clientId,
          callback: handleGoogleCredentialResponse
        });
        window.google.accounts.id.renderButton($('googleGisBtnWrap'), {
          theme: 'outline',
          size: 'large',
          width: 380
        });
        $('googleGisBtnWrap').classList.remove('hidden');
        $('googleCustomBtn').classList.add('hidden');
      } catch (_) {}
    } else {
      $('googleGisBtnWrap').classList.add('hidden');
      $('googleCustomBtn').classList.remove('hidden');
    }
  }

  async function handleGoogleCredentialResponse(response) {
    state.googlePendingCredential = response.credential || '';
    $('googleFlowBox').classList.remove('hidden');
    $('googleEmailInput').parentElement.classList.add('hidden');
    $('googleFlowNote').textContent = 'Google token verified! Complete the security check below and click Verify & Continue.';
  }

  function initAuthEvents() {
    $('openSignInBtn').addEventListener('click', () => openAuthModal('signin'));
    $('openSignUpBtn').addEventListener('click', () => openAuthModal('signup'));
    $('gameLoginBtn').addEventListener('click', () => openAuthModal('signin'));
    $('gameSignupBtn').addEventListener('click', () => openAuthModal('signup'));
    $('closeAuthModal').addEventListener('click', () => $('authModal').classList.add('hidden'));

    $('tabSignIn').addEventListener('click', () => { state.authMode = 'signin'; updateAuthModeUI(); });
    $('tabSignUp').addEventListener('click', () => { state.authMode = 'signup'; updateAuthModeUI(); });

    $('refreshChallengeBtn').addEventListener('click', fetchBotChallenge);

    $('humanSlider').addEventListener('input', (e) => {
      if (Number(e.target.value) >= 95) {
        e.target.value = 100;
        state.sliderPassed = true;
        $('sliderStatusText').textContent = '✓ Human Slider Verified';
        $('sliderStatusText').classList.add('verified');
      } else {
        state.sliderPassed = false;
        $('sliderStatusText').textContent = 'Slide all the way right to unlock →';
        $('sliderStatusText').classList.remove('verified');
      }
    });

    $('authUsername').addEventListener('input', () => {
      clearTimeout(usernameTimer);
      usernameTimer = setTimeout(() => checkUsernameLive($('authUsername'), $('usernameCheckMsg')), 250);
    });

    $('googleUsernameInput').addEventListener('input', () => {
      clearTimeout(usernameTimer);
      usernameTimer = setTimeout(() => checkUsernameLive($('googleUsernameInput'), $('googleUsernameStatus')), 250);
    });

    // Google Custom Button (works immediately locally or with GIS)
    $('googleCustomBtn').addEventListener('click', () => {
      $('googleFlowBox').classList.remove('hidden');
      $('googleEmailInput').parentElement.classList.remove('hidden');
      $('googleUsernameGroup').classList.add('hidden');
      state.googleNeedsUsername = false;
      $('googleFlowNote').textContent = state.siteConfig && state.siteConfig.googleClientId
        ? 'Continue with Google:'
        : 'Google Sign-In (Local OAuth Mode — Admin can add live Google Client ID in Admin Studio):';
    });

    $('googleFlowCancelBtn').addEventListener('click', () => {
      $('googleFlowBox').classList.add('hidden');
      state.googlePendingCredential = '';
      state.googleNeedsUsername = false;
    });

    $('googleFlowSubmitBtn').addEventListener('click', async () => {
      $('authErrorBox').classList.add('hidden');
      try {
        const res = await api('/api/auth/google', {
          method: 'POST',
          body: JSON.stringify({
            credential: state.googlePendingCredential,
            demoEmail: $('googleEmailInput').value.trim(),
            username: state.googleNeedsUsername ? $('googleUsernameInput').value.trim() : '',
            challengeToken: state.challengeToken,
            challengeAnswer: $('challengeAnswer').value.trim(),
            honeypot: $('hpWebsite').value,
            sliderPassed: state.sliderPassed
          })
        });

        if (res.needsUsername) {
          state.googleNeedsUsername = true;
          $('googleUsernameGroup').classList.remove('hidden');
          $('googleUsernameInput').value = res.suggestedUsername || '';
          $('googleFlowNote').textContent = `Welcome ${res.email}! Choose a unique @username (cannot repeat):`;
          checkUsernameLive($('googleUsernameInput'), $('googleUsernameStatus'));
          await fetchBotChallenge();
          return;
        }

        state.currentUser = res.user;
        renderAuthState();
        $('authModal').classList.add('hidden');
        showToast(`Signed in via Google as @${res.user.username}!`);
      } catch (err) {
        $('authErrorBox').textContent = err.message;
        $('authErrorBox').classList.remove('hidden');
        fetchBotChallenge();
      }
    });

    $('authForm').addEventListener('submit', async (e) => {
      e.preventDefault();
      $('authErrorBox').classList.add('hidden');

      const endpoint = state.authMode === 'signup' ? '/api/auth/register' : '/api/auth/login';
      const payload = {
        username: $('authUsername').value.trim(),
        email: $('authEmail').value.trim(),
        identifier: $('authEmail').value.trim(),
        password: $('authPassword').value,
        challengeToken: state.challengeToken,
        challengeAnswer: $('challengeAnswer').value.trim(),
        honeypot: $('hpWebsite').value,
        sliderPassed: state.sliderPassed
      };

      try {
        const res = await api(endpoint, {
          method: 'POST',
          body: JSON.stringify(payload)
        });
        state.currentUser = res.user;
        renderAuthState();
        $('authModal').classList.add('hidden');
        $('authPassword').value = '';
        showToast(state.authMode === 'signup'
          ? `Account created! Welcome @${res.user.username}`
          : `Welcome back, @${res.user.username}!`);
      } catch (err) {
        $('authErrorBox').textContent = err.message;
        $('authErrorBox').classList.remove('hidden');
        fetchBotChallenge();
      }
    });

    $('logoutBtn').addEventListener('click', async () => {
      await api('/api/auth/logout', { method: 'POST', body: '{}' }).catch(() => {});
      state.currentUser = null;
      renderAuthState();
      showToast('Signed out securely.');
    });
  }

  // ================= MINI-GAME WIRING =================
  function initGame() {
    const canvas = $('gameCanvas');
    if (!canvas || !window.NeuralFirewallGame) return;

    state.game = new window.NeuralFirewallGame(canvas, {
      canPlay: () => Boolean(state.currentUser),
      onRequireAuth: () => openAuthModal('signin'),
      onHud: (hud) => {
        $('hudScore').textContent = hud.score;
        $('hudWave').textContent = hud.wave;
        $('hudCombo').textContent = `x${hud.combo}`;
        $('hudIntegrityBar').style.width = `${hud.integrity}%`;
        $('hudIntegrityText').textContent = `${hud.integrity}%`;
      },
      onGameOver: async ({ score, wave, reason }) => {
        $('gameBannerTitle').textContent = `${reason} — Final Score: ${score}`;
        $('gameBannerDesc').textContent = `Reached Wave ${wave}. Launch again to beat your record!`;
        $('gameBannerOverlay').classList.remove('hidden');

        if (state.currentUser && score > 0) {
          try {
            const res = await api('/api/game/score', {
              method: 'POST',
              body: JSON.stringify({ score })
            });
            state.currentUser.highScore = res.highScore;
            state.currentUser.gamesPlayed = res.gamesPlayed;
            renderAuthState();
            showToast(`Mission logged! Personal Best: ${res.highScore}`);
          } catch (_) {}
        }
      }
    });

    const launch = () => {
      if (!state.currentUser) {
        openAuthModal('signin');
        return;
      }
      $('gameBannerOverlay').classList.add('hidden');
      state.game.start();
    };

    $('gameStartBtn').addEventListener('click', launch);
    $('gameOverlayStartBtn').addEventListener('click', launch);
    $('gameSoundBtn').addEventListener('click', () => {
      const on = state.game.toggleSound();
      $('gameSoundBtn').textContent = on ? '🔊 Sound On' : '🔇 Muted';
    });
  }

  // ================= ADMIN STUDIO (ADMIN ONLY) =================
  function openAdminStudio() {
    if (!state.currentUser || state.currentUser.role !== 'admin') {
      showToast('Admin privileges required.');
      return;
    }
    const cfg = state.siteConfig || {};
    $('cfgSiteName').value = cfg.siteName || '';
    $('cfgTagline').value = cfg.tagline || '';
    $('cfgAnnouncement').value = cfg.announcement || '';
    $('cfgHeroBadge').value = cfg.heroBadge || '';
    $('cfgAutoHours').value = cfg.autoUpdateHours || 24;
    $('cfgHeroTitle').value = cfg.heroTitle || '';
    $('cfgHeroSubtitle').value = cfg.heroSubtitle || '';
    $('cfgGoogleClientId').value = cfg.googleClientId || '';

    renderAdminNewsList();
    renderAdminKnowledgeList();
    loadAdminUsers();
    $('adminModal').classList.remove('hidden');
  }

  function renderAdminNewsList() {
    $('adminNewsList').innerHTML = state.news.slice(0, 30).map((n) => `
      <div class="admin-list-item">
        <div>
          <strong>${n.isPinned ? '📌 ' : ''}[${n.region}]</strong> ${escapeHtml(n.title)}
          <small class="field-hint">${escapeHtml(n.source)} • ${escapeHtml(n.category)}</small>
        </div>
        <button class="btn btn-danger btn-sm adm-del-news" data-id="${escapeHtml(n.id)}" type="button">Delete</button>
      </div>
    `).join('');

    $('adminNewsList').querySelectorAll('.adm-del-news').forEach((b) => {
      b.addEventListener('click', async () => {
        await api(`/api/admin/news?id=${encodeURIComponent(b.dataset.id)}`, { method: 'DELETE' });
        state.news = state.news.filter((x) => x.id !== b.dataset.id);
        renderNews();
        updateTelemetry();
        renderAdminNewsList();
        showToast('News item deleted.');
      });
    });
  }

  function renderAdminKnowledgeList() {
    $('adminKnowledgeList').innerHTML = state.knowledge.map((k) => `
      <div class="admin-list-item">
        <div>
          <strong>${escapeHtml(k.title)}</strong>
          <small class="field-hint">${escapeHtml(k.category)} • ${escapeHtml(k.difficulty)}</small>
        </div>
        <button class="btn btn-danger btn-sm adm-del-know" data-id="${escapeHtml(k.id)}" type="button">Delete</button>
      </div>
    `).join('');

    $('adminKnowledgeList').querySelectorAll('.adm-del-know').forEach((b) => {
      b.addEventListener('click', async () => {
        await api(`/api/admin/knowledge?id=${encodeURIComponent(b.dataset.id)}`, { method: 'DELETE' });
        state.knowledge = state.knowledge.filter((x) => x.id !== b.dataset.id);
        renderKnowledge();
        updateTelemetry();
        renderAdminKnowledgeList();
        showToast('Knowledge guide deleted.');
      });
    });
  }

  async function loadAdminUsers() {
    try {
      const res = await api('/api/admin/users');
      $('adminUsersTbody').innerHTML = (res.users || []).map((u) => `
        <tr>
          <td><strong>@${escapeHtml(u.username)}</strong></td>
          <td>${escapeHtml(u.email)}</td>
          <td>${escapeHtml(u.provider)}</td>
          <td class="${u.isLoggedIn ? 'status-online' : 'status-offline'}">${u.isLoggedIn ? '● Active Session' : 'Offline'}</td>
          <td>${escapeHtml(u.role)}</td>
          <td>${u.highScore || 0} (${u.gamesPlayed || 0} runs)</td>
          <td>
            <button class="btn btn-ghost btn-sm adm-toggle-role" data-id="${escapeHtml(u.id)}" data-role="${u.role === 'admin' ? 'user' : 'admin'}" type="button">
              Make ${u.role === 'admin' ? 'User' : 'Admin'}
            </button>
          </td>
        </tr>
      `).join('');

      $('adminUsersTbody').querySelectorAll('.adm-toggle-role').forEach((btn) => {
        btn.addEventListener('click', async () => {
          try {
            await api('/api/admin/users/role', {
              method: 'POST',
              body: JSON.stringify({ userId: btn.dataset.id, role: btn.dataset.role })
            });
            loadAdminUsers();
            showToast('User role updated.');
          } catch (err) {
            showToast(err.message);
          }
        });
      });
    } catch (err) {
      $('adminUsersTbody').innerHTML = `<tr><td colspan="7">${escapeHtml(err.message)}</td></tr>`;
    }
  }

  function initAdminEvents() {
    $('navAdminBtn').addEventListener('click', openAdminStudio);
    $('closeAdminModal').addEventListener('click', () => $('adminModal').classList.add('hidden'));

    document.querySelectorAll('.admin-tab').forEach((tab) => {
      tab.addEventListener('click', () => {
        document.querySelectorAll('.admin-tab').forEach((t) => t.classList.remove('active'));
        document.querySelectorAll('.admin-pane').forEach((p) => p.classList.add('hidden'));
        tab.classList.add('active');
        $(`adminTab-${tab.dataset.adminTab}`).classList.remove('hidden');
        if (tab.dataset.adminTab === 'users') loadAdminUsers();
      });
    });

    $('adminConfigForm').addEventListener('submit', async (e) => {
      e.preventDefault();
      try {
        const res = await api('/api/admin/config', {
          method: 'POST',
          body: JSON.stringify({
            siteName: $('cfgSiteName').value,
            tagline: $('cfgTagline').value,
            announcement: $('cfgAnnouncement').value,
            heroBadge: $('cfgHeroBadge').value,
            autoUpdateHours: Number($('cfgAutoHours').value) || 24,
            heroTitle: $('cfgHeroTitle').value,
            heroSubtitle: $('cfgHeroSubtitle').value,
            googleClientId: $('cfgGoogleClientId').value
          })
        });
        state.siteConfig = res.siteConfig;
        renderSiteConfig();
        initGoogleIdentityIfConfigured();
        showToast('Site configuration saved!');
      } catch (err) {
        showToast(err.message);
      }
    });

    $('adminSyncNewsBtn').addEventListener('click', async () => {
      $('adminSyncStatus').textContent = 'Fetching live Sri Lanka & Global tech feeds...';
      try {
        const res = await api('/api/admin/news/sync', { method: 'POST', body: '{}' });
        state.news = res.news || [];
        if (state.siteConfig) {
          state.siteConfig.lastNewsSyncAt = res.lastNewsSyncAt;
          state.siteConfig.nextNewsSyncAt = res.nextNewsSyncAt;
        }
        renderNews();
        updateTelemetry();
        renderAdminNewsList();
        $('adminSyncStatus').textContent = `Synced! Added ${res.sync.added || 0} new stories.`;
        showToast(`Live sync complete (+${res.sync.added || 0} new stories)`);
      } catch (err) {
        $('adminSyncStatus').textContent = err.message;
      }
    });

    $('adminNewsForm').addEventListener('submit', async (e) => {
      e.preventDefault();
      try {
        const res = await api('/api/admin/news', {
          method: 'POST',
          body: JSON.stringify({
            title: $('admNewsTitle').value,
            region: $('admNewsRegion').value,
            category: $('admNewsCategory').value,
            source: $('admNewsSource').value,
            url: $('admNewsUrl').value,
            summary: $('admNewsSummary').value,
            isPinned: $('admNewsPinned').checked
          })
        });
        state.news.unshift(res.item);
        $('adminNewsForm').reset();
        renderNews();
        updateTelemetry();
        renderAdminNewsList();
        showToast('News story published!');
      } catch (err) {
        showToast(err.message);
      }
    });

    $('adminKnowledgeForm').addEventListener('submit', async (e) => {
      e.preventDefault();
      try {
        const res = await api('/api/admin/knowledge', {
          method: 'POST',
          body: JSON.stringify({
            title: $('admKnowTitle').value,
            category: $('admKnowCat').value,
            difficulty: $('admKnowDiff').value,
            readTime: $('admKnowReadTime').value,
            tags: $('admKnowTags').value,
            summary: $('admKnowSummary').value,
            content: $('admKnowContent').value
          })
        });
        state.knowledge.unshift(res.article);
        $('adminKnowledgeForm').reset();
        renderKnowledge();
        updateTelemetry();
        renderAdminKnowledgeList();
        showToast('Knowledge guide published!');
      } catch (err) {
        showToast(err.message);
      }
    });
  }

  // ================= FILTER & MODAL EVENTS =================
  function initFiltersAndModals() {
    document.querySelectorAll('.tab-btn').forEach((btn) => {
      btn.addEventListener('click', () => {
        document.querySelectorAll('.tab-btn').forEach((b) => b.classList.remove('active'));
        btn.classList.add('active');
        state.regionFilter = btn.dataset.region;
        renderNews();
      });
    });

    document.querySelectorAll('.pill-btn').forEach((btn) => {
      btn.addEventListener('click', () => {
        document.querySelectorAll('.pill-btn').forEach((b) => b.classList.remove('active'));
        btn.classList.add('active');
        state.categoryFilter = btn.dataset.category;
        renderNews();
      });
    });

    $('newsSearchInput').addEventListener('input', (e) => {
      state.searchQuery = e.target.value.trim();
      renderNews();
    });

    $('closeReaderModal').addEventListener('click', () => $('readerModal').classList.add('hidden'));

    // Close modals on backdrop click
    ['authModal', 'readerModal', 'adminModal'].forEach((id) => {
      $(id).addEventListener('click', (e) => {
        if (e.target.id === id) $(id).classList.add('hidden');
      });
    });
  }

  // ================= INIT =================
  document.addEventListener('DOMContentLoaded', () => {
    initTheme();
    initHeroCanvas();
    initScrollEffects();
    initFiltersAndModals();
    initAuthEvents();
    initGame();
    initAdminEvents();
    loadBootstrap();
  });
})();
