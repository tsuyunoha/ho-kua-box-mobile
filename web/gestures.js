// fingers on the video: seek, brightness, volume, zoom
// web pages cannot change the screen's brightness: a black layer over the video dims it instead
let bright = 1;
function setBright(x) {
  bright = Math.max(0.1, Math.min(1, x));
  $('dim').style.opacity = 1 - bright;
}
let zoom = 1, tx = 0, ty = 0;
const zoomTo = () => v && (v.style.transform = `translate(${tx}px,${ty}px) scale(${zoom})`);

// one finger: tap for bars, drag sideways to seek, up/down for brightness (left half) or volume (right half), pan when zoomed; two fingers: zoom
const fingers = new Map();
let drag = null;
const local = e => $('view').classList.contains('rot') ? [e.clientY, innerWidth - e.clientX] : [e.clientX, e.clientY];
function begin(moved) {
  const p = [...fingers.values()], w = $('stage').clientWidth, h = $('stage').clientHeight;
  const x = p.reduce((s, q) => s + q[0], 0) / p.length, y = p.reduce((s, q) => s + q[1], 0) / p.length;
  drag = { x, y, w, h, zoom, tx, ty, time: v.currentTime, vol: v.muted ? 0 : vol, bright, moved, d: p[1] ? Math.hypot(p[0][0] - p[1][0], p[0][1] - p[1][1]) : 0 };
}
$('stage').onpointerdown = e => { if (!v) return; fingers.set(e.pointerId, local(e)); begin(fingers.size > 1); };
$('stage').onpointermove = e => {
  if (!v || !fingers.has(e.pointerId)) return;
  fingers.set(e.pointerId, local(e));
  const p = [...fingers.values()], g = drag;
  const x = p.reduce((s, q) => s + q[0], 0) / p.length, y = p.reduce((s, q) => s + q[1], 0) / p.length;
  if (Math.hypot(x - g.x, y - g.y) > 10) g.moved = true;
  if (g.d) {
    zoom = Math.max(1, Math.min(5, g.zoom * Math.hypot(p[0][0] - p[1][0], p[0][1] - p[1][1]) / g.d));
    tx = x - g.w / 2 - (g.x - g.w / 2 - g.tx) * zoom / g.zoom;
    ty = y - g.h / 2 - (g.y - g.h / 2 - g.ty) * zoom / g.zoom;
  } else if (zoom > 1) { tx = g.tx + x - g.x; ty = g.ty + y - g.y; }
  else {
    if (!g.moved) return;
    g.axis ||= Math.abs(x - g.x) > Math.abs(y - g.y) ? 'x' : 'y';
    if (g.axis === 'y') {
      const change = (g.y - y) / (g.h * 0.6);
      if (g.x < g.w / 2) { // the side where the finger started
        setBright(g.bright + change);
        tip('亮度 ' + Math.round(bright * 100) + '%', true);
      } else {
        setVolume(g.vol + change);
        tip('音量 ' + Math.round(vol * 100) + '%', true);
      }
    } else if (v.duration) {
      scrubStart();
      seek(g.time + (x - g.x) / g.w * v.duration);
      $('ctl').hidden = false;
      tip(clock(target ?? v.currentTime) + ' / ' + clock(v.duration));
    }
    return;
  }
  const mx = (zoom - 1) * g.w / 2, my = (zoom - 1) * g.h / 2;
  tx = Math.max(-mx, Math.min(mx, tx)); ty = Math.max(-my, Math.min(my, ty));
  zoomTo();
};
$('stage').onpointerup = $('stage').onpointercancel = e => {
  if (!v || !fingers.delete(e.pointerId)) return;
  if (fingers.size) return begin(true);
  if (zoom < 1.05) { zoom = 1; tx = ty = 0; zoomTo(); }
  $('tip').classList.add('fade');
  scrubEnd();
  if (!drag.moved && e.type === 'pointerup') { hold = false; bars($('top').hidden); }
  else if ($('top').hidden && $('volpop').hidden) $('ctl').hidden = true;
};

function tip(text, center) {
  $('tip').textContent = text;
  $('tip').className = center ? 'center' : '';
  $('tip').hidden = false;
}
