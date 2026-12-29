// shared by all scripts: helpers, open / close the full-screen view, fullscreen
const $ = id => document.getElementById(id);
const enc = p => p.split('/').map(encodeURIComponent).join('/');
const el = (tag, props) => Object.assign(document.createElement(tag), props);
const here = () => decodeURIComponent(location.hash.slice(1));
const parent = p => p.split('/').slice(0, -1).join('/');
let v = null, timer, rate = 1;

function openView(name, gear, keep) {
  $('view').hidden = false;
  $('tip').hidden = true;
  $('menu').hidden = true;
  wait(false);
  // switching videos keeps the controls as they are
  if (!keep) {
    $('top').hidden = $('ctl').hidden = $('mid').hidden = true;
    hold = false;
    immersive(true);
  }
  clearTimeout(volTimer);
  $('volpop').hidden = true;
  $('name').textContent = name;
  $('gear').hidden = !gear;
  document.body.style.overflow = 'hidden';
}
function closeView() {
  $('view').hidden = true;
  $('view').className = '';
  $('dim').style.opacity = 0; // comics are not dimmed
  if (v) { v.pause(); v.removeAttribute('src'); v.load(); v = null; }
  fingers.clear();
  // leave nothing behind on the lock screen
  if (navigator.mediaSession) { navigator.mediaSession.metadata = null; navigator.mediaSession.playbackState = 'none'; }
  audio?.suspend();
  clearTimeout(timer);
  wait(false);
  immersive(false);
  $('stage').textContent = '';
  document.body.style.overflow = '';
}
// web pages can only hide the phone's status bar through fullscreen (not on iPhone)
const canFull = !!document.documentElement.requestFullscreen;
function immersive(on) {
  if (!canFull || on === !!document.fullscreenElement) return Promise.resolve();
  return (on ? document.documentElement.requestFullscreen({ navigationUI: 'hide' }) : document.exitFullscreen()).catch(() => {});
}
// the status bar shows and hides together with the exit button
const toggleBar = () => {
  const on = $('top').hidden;
  $('top').hidden = !on;
  $('menu').hidden = true;
  immersive(!on);
};
// left fullscreen with the back gesture: show the exit button too
document.addEventListener('fullscreenchange', () => {
  if (document.fullscreenElement || $('view').hidden || !$('top').hidden) return;
  $('top').hidden = false;
  if (v) $('ctl').hidden = $('mid').hidden = false;
});

const icon = d => `<svg viewBox="0 0 24 24"><path fill-rule="evenodd" d="${d}"/></svg>`;
// same gear as ClaudeManager
$('setting').innerHTML = $('gear').innerHTML = icon('M19.4 13V11L21.5 9.4 19.5 5.9 17 6.9 15.3 5.9 15 3H11L10.6 5.9 8.9 6.9 6.4 5.9 4.4 9.4 6.5 11V13L4.4 14.6 6.4 18.1 8.9 17.1 10.6 18.1 11 21H15L15.4 18.1 17.1 17.1 19.6 18.1 21.6 14.6ZM9.5 12a3.5 3.5 0 1 0 7 0a3.5 3.5 0 1 0-7 0Z');
