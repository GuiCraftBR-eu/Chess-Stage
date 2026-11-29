(() => {
  'use strict';
  if (window.top !== window || location.protocol !== 'https:' ||
      !['chess.com', 'www.chess.com'].includes(location.hostname)) return;

  const css = __TIMER_CSS__;
  let path = location.pathname;
  let turn = null;
  let lastActiveSide = null;
  let idleClocks = { white: null, black: null };
  let badge = null;

  function removeBadge() {
    if (badge) badge.remove();
    badge = null;
    document.querySelectorAll('.chess-stage-desktop-timer').forEach(node => node.remove());
  }

  function reset() {
    removeBadge();
    turn = null;
    lastActiveSide = null;
    idleClocks = { white: null, black: null };
  }

  function clockSeconds(clock) {
    const value = clock && clock.querySelector('.clock-value');
    if (!value) return null;
    const text = value.textContent.trim();
    if (!/^\d+(?::\d{1,2}){1,2}(?:\.\d+)?$/.test(text)) return null;
    const parts = text.split(':').map(Number);
    if (parts.slice(1).some(part => part >= 60)) return null;
    return parts.reduce((total, part) => total * 60 + part, 0);
  }

  function moveSeconds(time) {
    if (!time) return null;
    const raw = time.getAttribute('data-time');
    // Chess.com represents the recorded clock difference in tenths of a second.
    if (raw !== null && /^[-+]?\d+(?:\.\d+)?$/.test(raw.trim())) return Number(raw) / 10;
    let text = time.textContent.trim().toLowerCase().replace(/\u2212/g, '-');
    const sign = text.startsWith('-') ? -1 : 1;
    text = text.replace(/^[-+]/, '').trim();
    if (!/^(?:(?:\d+(?:\.\d+)?\s*[hms])\s*)+$/.test(text)) return null;
    let seconds = 0;
    for (const token of text.matchAll(/(\d+(?:\.\d+)?)\s*([hms])/g)) {
      seconds += Number(token[1]) * ({ h: 3600, m: 60, s: 1 })[token[2]];
    }
    return sign * seconds;
  }

  function history(list) {
    const rows = [...list.querySelectorAll('.move-list-row[data-whole-move-number]')];
    const sums = { white: 0, black: 0 };
    const negatives = { white: false, black: false };
    let lastMove = null;
    for (const [index, row] of rows.entries()) {
      const number = Number(row.getAttribute('data-whole-move-number'));
      const white = row.querySelector('.white-move[data-node]');
      const black = row.querySelector('.black-move[data-node]');
      if (number !== index + 1 || !white || (!black && index !== rows.length - 1)) return null;
      for (const [side, move] of [['white', white], ['black', black]]) {
        if (!move) continue;
        const recorded = row.querySelector('.time-' + side);
        const ply = recorded && recorded.getAttribute('data-ply');
        if (ply !== null && ply !== '' && Number(ply) !== 2 * number - (side === 'white' ? 1 : 0)) return null;
        const seconds = moveSeconds(recorded);
        if (seconds === null || !Number.isFinite(seconds)) return null;
        sums[side] += seconds;
        if (seconds < 0) negatives[side] = true;
        lastMove = { side, key: move.getAttribute('data-node') + ':' + move.textContent.trim() };
      }
    }
    return { sums, negatives, lastMove };
  }

  function latestMove(list) {
    const rows = [...list.querySelectorAll('.move-list-row[data-whole-move-number]')];
    if (!rows.length) return { side: 'white', key: 'start' };
    const row = rows[rows.length - 1];
    const black = row.querySelector('.black-move[data-node]');
    const white = row.querySelector('.white-move[data-node]');
    const move = black || white;
    if (!move) return null;
    return { side: black ? 'white' : 'black', key: move.getAttribute('data-node') + ':' + move.textContent.trim() };
  }

  function historyBaseline(list, side, clock, current, opponentValue) {
    if (opponentValue === null) return null;
    const data = history(list);
    if (!data) return null;
    const other = side === 'white' ? 'black' : 'white';
    // The inactive player's clock plus their signed move differences recovers
    // the starting clock. A negative difference adds time back to the clock.
    const initial = opponentValue + data.sums[other];
    const baseline = initial - data.sums[side];
    if (!(initial > 0) || baseline < 0 || current > baseline + 2) return null;

    // On unequal-clock games the reconstructed starting clock is not shared.
    // The site's progress bar can identify a large mismatch before we use it.
    const bar = clock.querySelector('.clock-remainder');
    const width = bar && bar.style.width;
    if (width && /^\d+(?:\.\d+)?%$/.test(width) && !data.negatives.white && !data.negatives.black) {
      const shown = parseFloat(width);
      const expected = Math.min(100, 100 * current / initial);
      if (shown <= 100 && Math.abs(shown - expected) > 3 + 100 / initial) return null;
    }
    return baseline;
  }

  function formatted(seconds) {
    const elapsed = Math.max(0, Math.floor(seconds));
    const hours = Math.floor(elapsed / 3600);
    const minutes = Math.floor(elapsed / 60) % 60;
    const remaining = elapsed % 60;
    return (hours ? hours + ':' + String(minutes).padStart(2, '0') : String(minutes)) + ':' + String(remaining).padStart(2, '0');
  }

  function show(clock, elapsed, source) {
    if (!badge || !badge.isConnected || badge.parentElement !== clock) {
      removeBadge();
      badge = document.createElement('span');
      badge.className = 'chess-stage-desktop-timer';
      badge.setAttribute('role', 'timer');
      clock.appendChild(badge);
    }
    const title = source === 'partial'
      ? 'Time observed since this position was opened; earlier thinking time is unavailable.'
      : source === 'history'
        ? 'Estimated current move time from both clocks and Chess.com move times, assuming equal starting clocks.'
        : 'Current move time measured from the player clock.';
    const value = formatted(elapsed);
    if (badge.textContent !== value) badge.textContent = value;
    if (badge.title !== title) badge.title = title;
    const accessibleLabel = title + ' ' + value;
    if (badge.getAttribute('aria-label') !== accessibleLabel) badge.setAttribute('aria-label', accessibleLabel);
    if (badge.dataset.source !== source) badge.dataset.source = source;
  }

  function tick() {
    if (path !== location.pathname) { path = location.pathname; reset(); }
    if (!path.startsWith('/events') || !document.documentElement ||
        !document.documentElement.classList.contains('chess-stage-tablet') || !document.body ||
        !document.body.matches('.board-layout.events-redesign:not(.standard-layout)') ||
        !matchMedia('(min-width: 1280px) and (min-height: 700px)').matches) { reset(); return; }

    if (!document.getElementById('chess-stage-desktop-timer-style')) {
      const style = document.createElement('style');
      style.id = 'chess-stage-desktop-timer-style';
      style.textContent = css;
      document.documentElement.appendChild(style);
    }
    const list = document.querySelector('.game-sidebar-tab-moves-move-list');
    const white = document.querySelector('.player-clock.clock-white');
    const black = document.querySelector('.player-clock.clock-black');
    if (!list || !white || !black) { reset(); return; }
    if (list.querySelector('.game-result') || white.classList.contains('clock-result-visible') || black.classList.contains('clock-result-visible')) { reset(); return; }
    const isWhite = white.classList.contains('clock-player-turn');
    const isBlack = black.classList.contains('clock-player-turn');
    if (isWhite === isBlack) { removeBadge(); return; }

    const side = isWhite ? 'white' : 'black';
    const other = isWhite ? 'black' : 'white';
    const clock = isWhite ? white : black;
    const current = clockSeconds(clock);
    const opponentValue = clockSeconds(isWhite ? black : white);
    if (opponentValue !== null) idleClocks[other] = opponentValue;
    const next = latestMove(list);
    if (current === null || !next || next.side !== side) { removeBadge(); return; }
    const reconstructed = historyBaseline(list, side, clock, current, opponentValue);

    if (!turn || turn.side !== side || turn.key !== next.key) {
      const observed = lastActiveSide && lastActiveSide !== side ? idleClocks[side] : null;
      if (observed !== null && observed >= current - 1)
        turn = { side, key: next.key, baseline: observed, source: 'watched' };
      else if (reconstructed !== null)
        turn = { side, key: next.key, baseline: reconstructed, source: 'history' };
      else
        turn = { side, key: next.key, baseline: current, source: 'partial' };
      lastActiveSide = side;
    } else if (turn.source !== 'watched' && reconstructed !== null) {
      turn.baseline = reconstructed;
      turn.source = 'history';
    }
    // An arbiter's clock adjustment can invalidate an earlier observation.
    if (current > turn.baseline + 1) {
      turn.baseline = current;
      turn.source = 'partial';
    }
    show(clock, turn.baseline - current, turn.source);
  }

  tick();
  setInterval(tick, 500);
})();
