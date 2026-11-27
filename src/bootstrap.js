(() => {
  'use strict';
  if (window.top !== window) return;
  // WebView2 owns keyboard focus, so forward only the two window shortcuts.
  window.addEventListener('keydown', event => {
    if (event.repeat || !window.chrome || !window.chrome.webview) return;
    if (event.key === 'F11') {
      event.preventDefault();
      window.chrome.webview.postMessage('chess-stage-key-f11');
    } else if (event.key === 'Escape' && document.documentElement.classList.contains('chess-stage-fullscreen')) {
      event.preventDefault();
      window.chrome.webview.postMessage('chess-stage-key-escape');
    }
  }, true);

  function installFullscreenExit() {
    if (!document.body || document.getElementById('chess-stage-exit-fullscreen')) return;
    const button = document.createElement('button');
    button.id = 'chess-stage-exit-fullscreen';
    button.type = 'button';
    button.textContent = 'EXIT FULL SCREEN';
    button.setAttribute('aria-label', 'Exit full screen');
    Object.assign(button.style, {
      position: 'fixed', right: 'calc(var(--cs-ad-width, 0px) + 24px)', bottom: '21px', zIndex: '2147483647',
      boxSizing: 'border-box', height: '40px', minWidth: '140px', padding: '0 14px',
      border: '1px solid #718b70', borderRadius: '8px', alignItems: 'center', justifyContent: 'center',
      color: '#edf5e8', background: '#26362a', font: 'bold 12px Segoe UI, sans-serif',
      lineHeight: '1', letterSpacing: '.03em', cursor: 'pointer', display: 'none'
    });
    button.addEventListener('click', () => window.chrome.webview.postMessage('chess-stage-key-escape'));
    const update = () => { button.style.display = document.documentElement.classList.contains('chess-stage-fullscreen') ? 'flex' : 'none'; };
    new MutationObserver(update).observe(document.documentElement, { attributes: true, attributeFilter: ['class'] });
    document.body.appendChild(button);
    update();
  }
  if (document.readyState === 'loading') document.addEventListener('DOMContentLoaded', installFullscreenExit, { once: true });
  else installFullscreenExit();

  // Limit all page modifications to the public Chess.com Events interface.
  if (location.protocol !== 'https:' ||
      !['chess.com', 'www.chess.com'].includes(location.hostname)) return;

  const css = __TABLET_CSS__;
  let volume = __INITIAL_VOLUME__;
  let lastAudibleVolume = volume || 70;

  function setVolume(value, notifyHost) {
    volume = Math.max(0, Math.min(100, Math.round(Number(value) || 0)));
    if (volume > 0) lastAudibleVolume = volume;
    const control = document.getElementById('chess-stage-volume');
    if (control) {
      const button = control.querySelector('button');
      control.querySelector('input').value = String(volume);
      control.querySelector('output').textContent = volume + '%';
      button.setAttribute('aria-label', volume ? 'Mute broadcast' : 'Unmute broadcast');
      button.title = volume ? 'Mute broadcast' : 'Unmute broadcast';
      button.classList.toggle('muted', volume === 0);
    }
    if (notifyHost && window.chrome && window.chrome.webview)
      window.chrome.webview.postMessage('chess-stage-volume:' + volume);
  }
  window.__chessStageSetVolume = value => setVolume(value, false);

  function installVolume() {
    const stream = document.querySelector('.game-sidebar-container > .game-sidebar-stream');
    if (!stream || stream.querySelector('#chess-stage-volume')) return;
    const control = document.createElement('div');
    control.id = 'chess-stage-volume';
    control.setAttribute('role', 'group');
    control.setAttribute('aria-label', 'Broadcast volume');
    control.title = 'Controls audio in the Chess Stage window';
    control.innerHTML = '<button type="button"><svg aria-hidden="true" viewBox="0 0 24 24"><path d="M4 9v6h4l5 4V5L8 9H4zm12-1.5a6 6 0 0 1 0 9m2-11.5a10 10 0 0 1 0 14"/></svg></button>' +
      '<input type="range" min="0" max="100" step="1" aria-label="Broadcast volume">' +
      '<output aria-hidden="true"></output>';
    control.querySelector('button').addEventListener('click', () => setVolume(volume ? 0 : lastAudibleVolume, true));
    control.querySelector('input').addEventListener('input', event => setVolume(event.target.value, true));
    stream.appendChild(control);
    setVolume(volume, false);
  }
  let volumeInstallPending = false;
  function scheduleVolumeInstall() {
    if (volumeInstallPending) return;
    volumeInstallPending = true;
    requestAnimationFrame(() => { volumeInstallPending = false; installVolume(); });
  }
  // Chess.com's chart uses a short SVG viewBox. Allow it to fill the larger
  // tablet graph while restoring the site's original setting outside tablet mode.
  function resizeGraphs() {
    const tablet = document.documentElement.classList.contains('chess-stage-tablet') &&
      matchMedia('(min-width: 1280px) and (min-height: 700px)').matches;
    document.querySelectorAll('.events-game-arc-chart svg.highcharts-root').forEach(svg => {
      if (tablet) {
        if (!svg.hasAttribute('data-chess-stage-aspect')) {
          svg.setAttribute('data-chess-stage-aspect', svg.getAttribute('preserveAspectRatio') || '');
        }
        if (svg.getAttribute('preserveAspectRatio') !== 'none') svg.setAttribute('preserveAspectRatio', 'none');
      } else if (svg.hasAttribute('data-chess-stage-aspect')) {
        const original = svg.getAttribute('data-chess-stage-aspect');
        if (original) svg.setAttribute('preserveAspectRatio', original);
        else svg.removeAttribute('preserveAspectRatio');
        svg.removeAttribute('data-chess-stage-aspect');
      }
    });
  }

  // Chess.com's auto-scroll does not know that the tablet opening header is
  // sticky. Keep the selected move below it without moving the list while a
  // person is scrolling through the history manually.
  let watchedMoveList = null;
  let moveObserver = null;
  let moveResizeObserver = null;
  let lastSelectedMove = null;
  let moveVisibilityPending = false;
  // Live updates can omit a move time even when a later board refresh has it.
  // Use Chess.com's own refresh control, and only while the user is at the
  // live position: that control otherwise jumps away from a reviewed move.
  const CLOCK_RECOVERY_DELAY_MS = 15000;
  const CLOCK_RECOVERY_RETRY_MS = 45000;
  const CLOCK_RECOVERY_MAX_ATTEMPTS = 2;
  const clockRecovery = new Map();
  let clockRecoveryPath = location.pathname;
  let clockRecoveryTimer = null;
  let clockRecoveryDue = 0;
  let lastSidebarInteraction = 0;

  function clockRecoveryEnabled() {
    return watchedMoveList && watchedMoveList.isConnected &&
      document.documentElement.classList.contains('chess-stage-tablet') &&
      document.body && document.body.matches('.board-layout.events-redesign:not(.standard-layout)') &&
      matchMedia('(min-width: 1280px) and (min-height: 700px)').matches;
  }

  function pendingMoveTimes() {
    const list = watchedMoveList;
    if (!list) return [];
    if (clockRecoveryPath !== location.pathname) {
      clockRecovery.clear();
      clockRecoveryPath = location.pathname;
    }
    // Some events never supply clock data. Do not repeatedly refresh them.
    if (!list.querySelector('[data-move-list-el="timestamp"], .time-white, .time-black')) return [];
    const rows = [...list.querySelectorAll('.move-list-row[data-whole-move-number]')];
    const pending = [];
    // Keep older gaps pending if they appeared while the user was reviewing.
    for (const [index, row] of rows.entries()) {
      for (const [side, timeClass] of [['white-move', 'time-white'], ['black-move', 'time-black']]) {
        const move = row.querySelector('.' + side + '[data-node]');
        const time = row.querySelector('.' + timeClass);
        if (!move || (time && time.textContent.trim())) continue;
        const key = move.getAttribute('data-node') + ':' + move.textContent.trim();
        if (!clockRecovery.has(key) && index >= rows.length - 3)
          clockRecovery.set(key, { attempts: 0, due: Date.now() + CLOCK_RECOVERY_DELAY_MS });
        const state = clockRecovery.get(key);
        if (state && state.attempts < CLOCK_RECOVERY_MAX_ATTEMPTS) pending.push(state);
      }
    }
    return pending;
  }

  function atVisibleLiveMove() {
    const list = watchedMoveList;
    const moves = list.querySelectorAll('.move-list-row[data-whole-move-number] .main-line-ply[data-node]');
    const selected = list.querySelector('.node-highlight-content.selected');
    if (!moves.length || !selected || selected.closest('[data-node]') !== moves[moves.length - 1]) return false;
    const row = moves[moves.length - 1].closest('.move-list-row');
    const bounds = list.getBoundingClientRect();
    const opening = list.querySelector('.events-move-list-wrapper-opening');
    const top = Math.max(bounds.top, opening ? opening.getBoundingClientRect().bottom : bounds.top);
    const bottom = bounds.bottom - (parseFloat(getComputedStyle(list).paddingBottom) || 0);
    const moveBounds = row.getBoundingClientRect();
    return moveBounds.top >= top - 1 && moveBounds.bottom <= bottom + 1;
  }

  function scheduleClockRecovery() {
    if (!clockRecoveryEnabled()) return;
    const pending = pendingMoveTimes();
    if (!pending.length) return;
    const refresh = document.querySelector('.game-sidebar-footer-component button[aria-label="Reload Board"], .game-sidebar-footer-component button:has(svg[data-glyph="arrow-spin-redo"])');
    if (!refresh || refresh.disabled || !atVisibleLiveMove()) return;
    const due = Math.max(Math.min(...pending.map(state => state.due)), lastSidebarInteraction + 3000);
    if (clockRecoveryTimer !== null && clockRecoveryDue <= due) return;
    if (clockRecoveryTimer !== null) clearTimeout(clockRecoveryTimer);
    clockRecoveryDue = due;
    clockRecoveryTimer = setTimeout(() => {
      clockRecoveryTimer = null;
      if (!clockRecoveryEnabled() || !atVisibleLiveMove()) return;
      const button = document.querySelector('.game-sidebar-footer-component button[aria-label="Reload Board"], .game-sidebar-footer-component button:has(svg[data-glyph="arrow-spin-redo"])');
      if (!button || button.disabled) return;
      const now = Date.now();
      if (now < lastSidebarInteraction + 3000) { scheduleClockRecovery(); return; }
      const dueStates = pendingMoveTimes().filter(state => state.due <= now);
      if (!dueStates.length) { scheduleClockRecovery(); return; }
      for (const state of dueStates) { state.attempts++; state.due = now + CLOCK_RECOVERY_RETRY_MS; }
      button.click();
      scheduleClockRecovery();
    }, Math.max(0, due - Date.now()));
  }

  for (const type of ['pointerdown', 'wheel', 'keydown']) {
    document.addEventListener(type, event => {
      if (event.target instanceof Element && event.target.closest('.game-sidebar-container, #board-layout-chessboard')) {
        lastSidebarInteraction = Date.now();
      }
    }, { passive: true, capture: true });
  }
  function revealSelectedMove() {
    const list = watchedMoveList;
    if (!list || !list.isConnected || !document.documentElement.classList.contains('chess-stage-tablet') ||
        !matchMedia('(min-width: 1280px) and (min-height: 700px)').matches) return;
    const selected = list.querySelector('.node-highlight-content.selected');
    const row = selected && selected.closest('.move-list-row');
    if (!row) return;
    const bounds = list.getBoundingClientRect();
    const opening = list.querySelector('.events-move-list-wrapper-opening');
    const top = Math.max(bounds.top, opening ? opening.getBoundingClientRect().bottom : bounds.top);
    const bottom = bounds.bottom - (parseFloat(getComputedStyle(list).paddingBottom) || 0);
    const moveBounds = row.getBoundingClientRect();
    if (moveBounds.top < top - 1) list.scrollTop -= top - moveBounds.top;
    else if (moveBounds.bottom > bottom + 1) list.scrollTop += moveBounds.bottom - bottom;
  }
  function scheduleMoveVisibility() {
    if (moveVisibilityPending) return;
    moveVisibilityPending = true;
    requestAnimationFrame(() => {
      moveVisibilityPending = false;
      revealSelectedMove();
      requestAnimationFrame(revealSelectedMove);
    });
  }
  function watchMoveList() {
    const list = document.querySelector('.game-sidebar-tab-moves-move-list');
    if (list === watchedMoveList) return;
    if (watchedMoveList) watchedMoveList.removeEventListener('scroll', scheduleClockRecovery);
    if (moveObserver) moveObserver.disconnect();
    if (moveResizeObserver) moveResizeObserver.disconnect();
    watchedMoveList = list;
    lastSelectedMove = null;
    if (!list) return;
    moveObserver = new MutationObserver(() => {
      const selected = list.querySelector('.node-highlight-content.selected');
      const node = selected && selected.closest('[data-node]');
      const key = node ? node.getAttribute('data-node') : null;
      if (key !== lastSelectedMove) { lastSelectedMove = key; scheduleMoveVisibility(); }
      scheduleClockRecovery();
    });
    moveObserver.observe(list, { childList: true, characterData: true, subtree: true, attributes: true, attributeFilter: ['class', 'data-time'] });
    if (typeof ResizeObserver !== 'undefined') {
      moveResizeObserver = new ResizeObserver(scheduleMoveVisibility);
      moveResizeObserver.observe(list);
    }
    list.addEventListener('scroll', scheduleClockRecovery, { passive: true });
    scheduleMoveVisibility();
    scheduleClockRecovery();
  }

  function install() {
    if (!document.documentElement || document.getElementById('chess-stage-styles')) return;
    const style = document.createElement('style');
    style.id = 'chess-stage-styles';
    style.textContent = css;
    document.documentElement.appendChild(style);
    document.documentElement.classList.toggle('chess-stage-tablet', __TABLET_ENABLED__);
    new MutationObserver(() => { resizeGraphs(); scheduleClockRecovery(); }).observe(document.documentElement, { attributes: true, attributeFilter: ['class'] });
    new MutationObserver(records => {
      if (records.some(record => [...record.addedNodes].some(node => node.nodeType === 1 &&
        (node.matches('.events-game-arc-chart, svg.highcharts-root') || node.querySelector('.events-game-arc-chart, svg.highcharts-root'))))) resizeGraphs();
      if (records.some(record => (record.target.nodeType === 1 && record.target.matches('.game-sidebar-stream')) ||
        [...record.addedNodes].some(node => node.nodeType === 1 &&
          (node.matches('.game-sidebar-stream') || node.querySelector('.game-sidebar-stream'))))) scheduleVolumeInstall();
      watchMoveList();
      if (records.some(record => (record.target.nodeType === 1 && record.target.closest('.game-sidebar-footer-component')) ||
        [...record.addedNodes].some(node => node.nodeType === 1 &&
          (node.matches('.game-sidebar-footer-component') || node.querySelector('.game-sidebar-footer-component'))))) scheduleClockRecovery();
    }).observe(document.documentElement, { childList: true, subtree: true });
    window.addEventListener('resize', () => { resizeGraphs(); scheduleClockRecovery(); });
    resizeGraphs();
    installVolume();
    watchMoveList();
  }
  install();
  if (!document.getElementById('chess-stage-styles')) {
    document.addEventListener('DOMContentLoaded', install, { once: true });
  }
})();
