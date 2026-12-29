// folder list: loading, cards, swipe back, pull to refresh, new folder notice. Loaded last: it starts the page
const child = {}, scrolls = {}, lists = {};
let shown = '', mixed = false;
function load(path) {
  return lists[path] ||= fetch('list?p=' + encodeURIComponent(path)).then(res => {
    if (!res.ok) throw 0;
    return res.json();
  }).then(data => {
    // fetch the first pages ahead of time
    data.files.filter(f => f.t === 'image').slice(0, 2).forEach(f => new Image().src = 'f/' + enc(path ? path + '/' + f.n : f.n));
    return data;
  }).catch(e => { delete lists[path]; throw e; });
}

function go(path) {
  scrolls[shown] = scrollY;
  location.hash = enc(path);
}
function goUp() {
  const p = here();
  if (!p) return;
  child[parent(p)] = p;
  go(parent(p));
}

async function show() {
  const path = here();
  closeView();
  settings(false);
  shown = path;
  $('up').hidden = !path;
  let data;
  try { data = await load(path); }
  catch { $('grid').textContent = ''; $('files').replaceChildren(el('p', { textContent: '連不到電腦，或資料夾不存在' })); return; }
  if (path !== here()) return;
  $('grid').textContent = $('files').textContent = '';
  $('title').textContent = [data.root, ...path.split('/').filter(Boolean)].join(' / ');
  const full = n => path ? path + '/' + n : n;
  const card = (name, p, kind, click) => {
    const box = el('div', { onclick: click }), pic = el('div', { className: 'pic ' + kind });
    const img = el('img', { loading: 'lazy', src: 'c/' + enc(p) });
    img.onerror = () => img.remove();
    pic.append(img);
    box.append(pic, name);
    if (!kind) box.ontouchstart = () => load(p).catch(() => {});
    $('grid').append(box);
  };
  for (const n of data.dirs) card(n, full(n), '', () => go(full(n)));
  if (!path && !data.dirs.length) $('files').append(el('p', { textContent: '電腦還沒有加入要開放的資料夾' }));
  const videos = data.files.filter(f => f.t === 'video'), sounds = data.files.filter(f => f.t === 'audio');
  const images = data.files.filter(f => f.t === 'image');
  videos.forEach((f, i) => card(f.n, full(f.n), 'video', () => play(videos, i, full)));
  sounds.forEach((f, i) => $('files').append(el('p', { textContent: '♪ ' + f.n, onclick: () => play(sounds, i, full) })));
  pages = images.map(f => 'f/' + enc(full(f.n)));
  // only images: a comic, opened at once. Next to folders or videos: a line in the list, so those stay reachable
  mixed = data.dirs.length + videos.length + sounds.length > 0;
  if (images.length && !mixed) return read();
  if (images.length) $('files').prepend(el('p', { textContent: '▤ 看圖片（' + images.length + ' 張）', onclick: read }));
  scrollTo(0, scrolls[path] || 0);
}

$('up').onclick = goUp;
// leave the video or comic: back to the list, or to the parent folder when the list holds nothing else
const leave = () => { if (v || mixed) closeView(); else goUp(); };
$('close').onclick = leave;

// swipe right: parent folder; swipe left: back into the folder just left
let start = null;
addEventListener('touchstart', e => { start = e.touches.length === 1 ? e.touches[0] : null; }, { passive: true });
addEventListener('touchend', e => {
  if (!start || v || !$('settings').hidden || (window.visualViewport?.scale || 1) > 1.05) return;
  const dx = e.changedTouches[0].clientX - start.clientX, dy = e.changedTouches[0].clientY - start.clientY;
  start = null;
  if (Math.abs(dx) < 70 || Math.abs(dx) < 2 * Math.abs(dy)) return;
  if (dx > 0) $('view').hidden ? goUp() : leave();
  else if (child[here()] !== undefined) go(child[here()]);
});
onhashchange = show;
boot('讀取清單…', 95, '重試', () => location.reload());
show().finally(() => { $('boot').hidden = true; });

// reload only once the computer answers: leaving this page earlier shows a blank screen for as long as the connection takes
let updating = 0;
async function update() {
  const id = ++updating;
  const stop = () => { updating++; $('boot').hidden = true; };
  boot('連接電腦中…', 5, '取消', stop);
  while (id === updating) {
    const cut = new AbortController(), timer = setTimeout(() => cut.abort(), 5000);
    try {
      const res = await fetch('roots', { cache: 'no-store', signal: cut.signal });
      if (id !== updating) return;
      if (res.ok) { boot('更新中…', 10); return location.reload(); }
    } catch {}
    clearTimeout(timer);
    if (id !== updating) return;
    boot('連不到電腦，自動重試中… 請確認電腦開著、好看櫃程式正在執行', 5, '取消', stop);
    await new Promise(next => setTimeout(next, 2000));
  }
}

// pull down at the top of a list page and let go: reload the whole app
let from = null, pull = 0;
addEventListener('touchstart', e => {
  const free = $('boot').hidden && e.touches.length === 1 && scrollY <= 0 && $('view').hidden && $('settings').hidden && (window.visualViewport?.scale || 1) <= 1.05;
  from = free ? e.touches[0] : null;
  pull = 0;
}, { passive: true });
addEventListener('touchmove', e => {
  if (!from) return;
  if (e.touches.length !== 1 || scrollY > 0) from = null;
  const dx = from ? e.touches[0].clientX - from.clientX : 0, dy = from ? e.touches[0].clientY - from.clientY : 0;
  pull = dy > 2 * Math.abs(dx) ? dy : 0;
  $('pull').hidden = pull < 20;
  $('pull').style.transform = `translate(-50%,${Math.min(pull / 2, 80)}px) rotate(${pull * 2}deg)`;
  $('pull').classList.toggle('ready', pull > 110);
}, { passive: true });
for (const type of ['touchend', 'touchcancel']) addEventListener(type, () => {
  const go = type === 'touchend' && pull > 110;
  from = null; pull = 0;
  $('pull').hidden = true;
  if (go) update();
});

// a folder newly shared on the computer: tell the user to pull down
let known;
async function check() {
  if (document.hidden) return;
  try {
    const res = await fetch('roots', { cache: 'no-store' });
    if (!res.ok) return;
    const names = await res.json();
    known ||= names;
    $('news').hidden = names.every(n => known.includes(n));
  } catch {}
}
check();
setInterval(check, 10000);
document.addEventListener('visibilitychange', check);
