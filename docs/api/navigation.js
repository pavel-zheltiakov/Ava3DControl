// Navigation is ordinary HTML; this only adds filtering, anchor selection and the mobile toggle.
(() => {
  const side = document.querySelector('.side');
  const toggle = document.querySelector('.sidebar-toggle');
  if (!side || !toggle) return;

  document.documentElement.classList.add('has-doc-nav');
  toggle.hidden = false;
  toggle.textContent = side.querySelector('.api-toc') ? 'Browse APIs' : 'Browse 3D Guide';
  const closeNavigation = () => {
    side.classList.remove('is-open');
    toggle.setAttribute('aria-expanded', 'false');
  };
  toggle.addEventListener('click', () => {
    toggle.setAttribute('aria-expanded', String(side.classList.toggle('is-open')));
  });
  side.addEventListener('keydown', event => {
    if (event.key === 'Escape' && side.classList.contains('is-open')) {
      closeNavigation();
      toggle.focus();
    }
  });
  side.addEventListener('click', event => {
    if (event.target.closest('a') && window.matchMedia('(max-width: 900px)').matches) {
      closeNavigation();
      // A same-page member link should leave focus at its destination, not in the hidden drawer.
      const link = event.target.closest('a');
      const target = new URL(link.href);
      if (target.pathname === location.pathname && target.hash) {
        const row = document.getElementById(decodeURIComponent(target.hash.slice(1)));
        if (row) {
          row.setAttribute('tabindex', '-1');
          row.focus({ preventScroll: true });
        }
      }
    }
  });

  const filter = side.querySelector('#api-filter');
  if (filter) {
    side.querySelector('.api-search').hidden = false;
    const topics = [...side.querySelectorAll('.api-topic')];
    const status = side.querySelector('.filter-status');
    let savedState;
    const normalize = text => text.toLowerCase().replace(/[^a-z0-9]+/g, ' ').trim();
    filter.addEventListener('input', () => {
      const words = normalize(filter.value).split(' ').filter(Boolean);
      if (!words.length) {
        side.querySelectorAll('#api-tree [hidden]').forEach(node => { node.hidden = false; });
        if (savedState) savedState.forEach(([node, open]) => { node.open = open; });
        savedState = undefined;
        status.hidden = true;
        status.textContent = '';
        return;
      }
      if (!savedState) savedState = [...side.querySelectorAll('#api-tree details')].map(node => [node, node.open]);
      const matches = text => words.every(word => normalize(text).includes(word));
      let count = 0;
      topics.forEach(topic => {
        let topicMatches = 0;
        topic.querySelectorAll('.api-type').forEach(type => {
          const name = `${topic.dataset.name} ${type.dataset.name}`;
          const typeMatches = matches(name);
          let memberMatches = 0;
          type.querySelectorAll('.member-group').forEach(group => {
            let groupMatches = 0;
            group.querySelectorAll('.api-member').forEach(member => {
              const show = typeMatches || matches(`${name} ${member.textContent}`);
              member.hidden = !show;
              if (show) groupMatches++;
            });
            group.hidden = groupMatches === 0;
            group.open = !typeMatches && groupMatches > 0;
            memberMatches += groupMatches;
          });
          type.hidden = !typeMatches && memberMatches === 0;
          type.querySelector('.type-node').open = !typeMatches && memberMatches > 0;
          if (!type.hidden) topicMatches++;
        });
        topic.hidden = topicMatches === 0;
        topic.open = topicMatches > 0;
        count += topicMatches;
      });
      status.hidden = false;
      status.textContent = count ? `${count} matching ${count === 1 ? 'type' : 'types'}` : 'No APIs found. Try another name.';
    });
    filter.addEventListener('keydown', event => {
      if (event.key === 'Escape' && filter.value) {
        event.stopPropagation();
        filter.value = '';
        filter.dispatchEvent(new Event('input'));
      }
    });
  }

  const markLocation = () => {
    let hash;
    try { hash = decodeURIComponent(location.hash); } catch { return; }
    document.querySelectorAll('.api-member a, .article-toc a').forEach(link => {
      const url = new URL(link.href);
      const selected = Boolean(hash) && url.pathname === location.pathname && decodeURIComponent(url.hash) === hash;
      link.classList.toggle('current-member', selected);
      if (selected) {
        link.setAttribute('aria-current', 'location');
        for (let parent = link.parentElement; parent && parent !== side; parent = parent.parentElement) {
          if (parent.tagName === 'DETAILS') parent.open = true;
        }
      } else {
        link.removeAttribute('aria-current');
      }
    });
  };
  markLocation();
  window.addEventListener('hashchange', markLocation);

  // Keep the selected API visible within its own scroll panel without moving the article.
  const selected = side.querySelector('.current-member') || side.querySelector('[data-current]');
  const scrollPanel = side.querySelector('#api-tree') || side;
  if (selected && window.matchMedia('(min-width: 901px)').matches) {
    scrollPanel.scrollTop = Math.max(0, selected.getBoundingClientRect().top - scrollPanel.getBoundingClientRect().top + scrollPanel.scrollTop - 40);
  }
})();
