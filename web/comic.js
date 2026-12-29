// comics: long strip or single pages
let pages = [], page = 0, single = localStorage.mode === 'single';

function read() {
  openView(here().split('/').pop() || $('title').textContent, true);
  page = 0;
  draw();
}
function draw() {
  const stage = $('stage');
  $('mode').textContent = single ? '改成長條' : '改成單頁';
  stage.style.height = single ? '100%' : '';
  stage.className = single ? '' : 'long';
  if (single) {
    stage.replaceChildren(el('img', { className: 'one', src: pages[page] }));
    if (pages[page + 1]) new Image().src = pages[page + 1];
    stage.onclick = e => {
      const x = e.clientX / innerWidth;
      if (x > 0.33 && x < 0.67) return toggleBar();
      page = Math.max(0, Math.min(pages.length - 1, page + (x > 0.5 ? 1 : -1)));
      draw();
    };
    return;
  }
  stage.onclick = toggleBar;
  stage.textContent = '';
  // the first pages load at once, the rest only when scrolled near
  pages.forEach((src, i) => {
    const img = el('img', { loading: i < 2 ? 'eager' : 'lazy', decoding: 'async' });
    img.onload = () => img.classList.add('ok');
    img.src = src;
    stage.append(img);
  });
  stage.children[page]?.scrollIntoView();
}

$('gear').onclick = () => { $('menu').hidden = !$('menu').hidden; };
$('mode').onclick = () => {
  if (!single) page = Math.max(0, [...$('stage').children].findIndex(i => i.getBoundingClientRect().bottom > innerHeight / 3));
  single = !single;
  localStorage.mode = single ? 'single' : 'long';
  $('menu').hidden = true;
  draw();
};
