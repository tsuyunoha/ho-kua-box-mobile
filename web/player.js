// video and sound: playing, controls, seeking, volume, lock screen
const PLAY = icon('M7 4l13 8-13 8z'), PAUSE = icon('M6 4h4v16H6zM14 4h4v16h-4z');
$('prev').innerHTML = icon('M5 4h3v16H5zM20 4v16L9 12z');
$('next').innerHTML = icon('M16 4h3v16h-3zM4 4l11 8-11 8z');
$('fs').innerHTML = icon('M3 3h7v3H6v4H3zM14 3h7v7h-3V6h-4zM3 14h3v4h4v3H3zM18 14h3v7h-7v-3h4z');
function speaker() {
  const level = v && v.muted ? 0 : vol;
  $('mute').innerHTML = icon('M3 9h4l6-5v16l-6-5H3z' + (level ? 'M16 8c3 2 3 6 0 8z' : ''));
  $('vol').value = level;
  $('volnum').textContent = Math.round(level * 100) + '%';
}
// the slider shows only while the volume is being changed
let volTimer;
function volPop(on) {
  clearTimeout(volTimer);
  $('volpop').hidden = !on;
  if (on) { speaker(); volTimer = setTimeout(() => volPop(false), 2500); }
  else if ($('top').hidden && !scrubbing) $('ctl').hidden = true;
}
// iPhone / iPad ignore video.volume (some versions still report the new value), so the sound goes through Web Audio there
const ios = /iPhone|iPad|iPod/.test(navigator.userAgent) || (navigator.platform === 'MacIntel' && navigator.maxTouchPoints > 1);
const probe = el('video'); probe.volume = 0.5;
const canVol = !ios && probe.volume === 0.5;
let vol = 1, audio, gain;
// only once the volume is turned down: untouched sound keeps playing more reliably on the lock screen
function route(m) {
  if (canVol || m.routed) return;
  try {
    if (!audio) {
      if (navigator.audioSession) navigator.audioSession.type = 'playback';
      audio = new (window.AudioContext || window.webkitAudioContext)();
      gain = audio.createGain();
      gain.connect(audio.destination);
    }
    audio.resume();
    audio.createMediaElementSource(m).connect(gain);
    m.routed = true;
    gain.gain.value = vol;
  } catch {}
}
function setVolume(x) {
  vol = Math.max(0, Math.min(1, x));
  v.muted = false;
  if (canVol) v.volume = vol;
  else {
    if (vol < 1) route(v);
    if (gain) gain.gain.value = vol;
  }
  speaker();
}
$('view').addEventListener('pointerup', () => audio?.resume());

// top and bottom bars appear and disappear together
function bars(on) {
  $('top').hidden = $('ctl').hidden = $('mid').hidden = !on;
  const wide = innerWidth > innerHeight;
  immersive(!on || wide);
  clearTimeout(timer);
  if (!on) volPop(false);
  // upright with fullscreen: no auto hide, a timer cannot hide the status bar again
  if (on && !hold && v && !v.paused && (wide || !canFull)) timer = setTimeout(() => bars(false), 3000);
}
let hold = false; // after previous / next the controls stay
// a loading bar after 1 second, a warning after 15
let waitTimer, failTimer;
function wait(on) {
  if (on && waitTimer) return;
  clearTimeout(waitTimer); clearTimeout(failTimer);
  waitTimer = 0;
  $('wait').hidden = true;
  if (!on) return;
  const box = $('wait'), show = (text, busy) => { box.firstChild.textContent = text; box.lastChild.hidden = !busy; box.hidden = false; };
  waitTimer = setTimeout(() => show('處理中…', true), 1000);
  failTimer = setTimeout(() => show('無法播放：手機可能不支援這支影片', false), 15000);
}
const clock = s => Math.floor(s / 60) + ':' + String(Math.floor(s % 60)).padStart(2, '0');
// one seek at a time; while dragging use the quick keyframe seek where the browser has it
let target = null, sent = null, scrubbing = false, resume = false;
function send() {
  sent = target;
  if (scrubbing && v.fastSeek) v.fastSeek(sent); else v.currentTime = sent;
}
function seek(t) {
  if (!v || !v.duration) return;
  target = Math.max(0, Math.min(v.duration, t));
  if (!v.seeking) send();
  progress(target);
}
function scrubStart() {
  if (scrubbing) return;
  scrubbing = true;
  resume = !v.paused;
  v.pause();
}
function scrubEnd() {
  if (!scrubbing) return;
  scrubbing = false;
  if (target !== null) send();
  if (resume) v.play();
}
function progress(t = v.currentTime) {
  $('seek').value = t / v.duration * 1000 || 0;
  $('seek').style.setProperty('--p', $('seek').value / 10 + '%');
  $('time').textContent = clock(t) + ' / ' + clock(v.duration || 0);
}

function play(list, i, full, keep) {
  const f = list[i], rot = $('view').classList.contains('rot');
  // reuse the element: a new one may not be allowed to start while the screen is locked
  const tag = f.t === 'audio' ? 'audio' : 'video';
  const old = v?.tagName === tag.toUpperCase() ? v : null;
  if (v && !old) { v.pause(); v.removeAttribute('src'); v.load(); }
  openView(f.n, false, keep);
  $('view').className = rot ? 'player rot' : 'player';
  setBright(bright);
  const m = v = old || el(tag, { autoplay: true });
  m.setAttribute('playsinline', '');
  m.style.transform = '';
  zoom = 1; tx = ty = 0; target = null; scrubbing = false;
  m.playbackRate = m.defaultPlaybackRate = rate;
  if (canVol) m.volume = vol;
  else if (vol < 1) { audio?.resume(); route(m); }
  m.src = 'f/' + enc(full(f.n));
  m.play().catch(() => {});
  m.ontimeupdate = () => { if (v === m && !m.seeking && target === null) progress(); };
  m.onloadedmetadata = () => {
    if (v !== m) return;
    // sound only: the phone cannot decode the picture (common with 4K)
    if (f.t === 'video' && !m.videoWidth) return broken();
    progress();
  };
  m.onloadstart = m.onwaiting = m.onseeking = () => { if (v === m) wait(true); };
  m.onloadeddata = m.oncanplay = m.onplaying = () => { if (v === m) wait(false); };
  m.onseeked = () => { wait(false); if (target === null) return; if (target !== sent) send(); else if (!scrubbing) target = null; };
  m.onplay = () => { $('pp').innerHTML = PAUSE; if (!$('top').hidden) bars(true); };
  m.onpause = () => { pausedAt = Date.now(); $('pp').innerHTML = PLAY; clearTimeout(timer); };
  m.onended = () => { if (i + 1 < list.length) play(list, i + 1, full, true); };
  const broken = () => {
    if (v !== m) return;
    wait(false);
    m.pause();
    $('stage').replaceChildren(el('p', { className: 'fail', textContent: '無法播放，手機不支援這個格式或畫質：' + f.n }));
    $('top').hidden = $('mid').hidden = false;
    immersive(false);
  };
  m.onerror = broken;
  const skip = to => {
    if (to < 0 || to >= list.length) return;
    hold = true;
    clearTimeout(timer);
    play(list, to, full, true);
  };
  $('prev').onclick = () => skip(i - 1);
  $('next').onclick = () => skip(i + 1);
  // lock screen: title, play / pause, previous / next
  const session = navigator.mediaSession;
  if (session) {
    session.metadata = new MediaMetadata({ title: f.n, artist: '好看櫃' });
    session.setActionHandler('play', () => { audio?.resume(); m.play(); });
    session.setActionHandler('pause', () => m.pause());
    session.setActionHandler('previoustrack', i > 0 ? () => skip(i - 1) : null);
    session.setActionHandler('nexttrack', i + 1 < list.length ? () => skip(i + 1) : null);
  }
  $('pp').innerHTML = PLAY;
  $('speed').textContent = 'x' + rate;
  speaker(); progress();
  $('stage').style.height = '100%';
  $('stage').className = '';
  $('stage').onclick = null;
  if (m.parentNode !== $('stage')) $('stage').replaceChildren(m);
}
// iPhone pauses a video when the screen locks: start it again
let pausedAt = 0;
document.addEventListener('visibilitychange', () => {
  const m = v;
  if (!document.hidden || !m || m.ended || (m.paused && Date.now() - pausedAt > 500)) return;
  setTimeout(() => { if (v === m) m.play().catch(() => {}); }, 300);
});
$('pp').onclick = () => { v.paused ? v.play() : v.pause(); };
// tap or drag anywhere on the bar (iPhone's own slider ignores taps)
function seekAt(e) {
  const r = $('seek').getBoundingClientRect(), rot = $('view').classList.contains('rot');
  const x = rot ? e.clientY - r.top : e.clientX - r.left, w = rot ? r.height : r.width;
  seek((x - 11) / (w - 22) * v.duration); // 11 = half the thumb
}
$('seek').onpointerdown = e => {
  e.preventDefault();
  $('seek').setPointerCapture(e.pointerId);
  scrubStart();
  seekAt(e);
};
$('seek').onpointermove = e => { if (scrubbing) seekAt(e); };
$('seek').onpointerup = $('seek').onpointercancel = () => scrubEnd();
$('mute').onclick = () => volPop($('volpop').hidden);
$('vol').oninput = () => { setVolume(+$('vol').value); volPop(true); };
$('speed').onclick = () => {
  const steps = [1, 1.25, 1.5, 2, 2.5, 3];
  rate = steps[(steps.indexOf(rate) + 1) % steps.length];
  v.playbackRate = v.defaultPlaybackRate = rate;
  $('speed').textContent = 'x' + rate;
};
// switch between upright and sideways
$('fs').onclick = async () => {
  const box = $('view');
  if (!canFull) return box.classList.toggle('rot', !box.classList.contains('rot') && innerHeight > innerWidth); // iPhone
  const to = innerWidth > innerHeight ? 'portrait' : 'landscape';
  await immersive(true);
  screen.orientation?.lock?.(to).catch(() => {});
};
addEventListener('resize', () => { if (innerWidth > innerHeight) $('view').classList.remove('rot'); });
$('ctl').onpointerdown = $('mid').onpointerdown = () => clearTimeout(timer);
$('ctl').onpointerup = $('mid').onpointerup = () => { hold = false; bars(true); };
