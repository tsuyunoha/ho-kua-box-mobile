// theme, font and text size, kept on this phone
const themes = { night: '松影', sea: '深海', paper: '米紙', celadon: '青瓷' };
const fonts = { iansui: '芫荽', huninn: '粉圓', wenkai: '霞鶩文楷' };
function look() {
  const root = document.documentElement;
  const theme = themes[localStorage.theme] ? localStorage.theme : 'night';
  const font = fonts[localStorage.font] ? localStorage.font : 'iansui';
  const size = localStorage.size || 16;
  root.dataset.theme = theme;
  root.style.setProperty('--font', font);
  root.style.setProperty('--size', size + 'px');
  $('size').value = size;
  const css = getComputedStyle(root), bg = css.getPropertyValue('--bg').trim(), ink = css.getPropertyValue('--text').trim();
  document.querySelector('meta[name=theme-color]').content = bg;
  // for the loading screen of the next start, which shows before style.css has arrived
  localStorage.bg = bg; localStorage.ink = ink;
  root.style.background = bg;
  root.style.setProperty('--bootbg', bg);
  root.style.setProperty('--boottext', ink);
  for (const b of $('themes').children) b.classList.toggle('on', b.dataset.theme === theme);
  for (const b of $('fonts').children) b.classList.toggle('on', b.value === font);
}
for (const [id, name] of Object.entries(themes)) {
  const b = el('button', { textContent: name, onclick: () => { localStorage.theme = id; look(); } });
  b.dataset.theme = id;
  $('themes').append(b);
}
for (const [id, name] of Object.entries(fonts)) {
  const b = el('button', { textContent: name, value: id, onclick: () => { localStorage.font = id; look(); } });
  b.style.fontFamily = id;
  $('fonts').append(b);
}
$('size').oninput = () => { localStorage.size = $('size').value; look(); };
function settings(on) { $('settings').hidden = $('shade').hidden = !on; }
$('setting').onclick = () => settings($('settings').hidden);
$('shade').onclick = () => settings(false);
look();
