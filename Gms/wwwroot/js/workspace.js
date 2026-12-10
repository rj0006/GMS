// Tabbed workspace (desktop and tablet): menu pages open in tabs, each in its own frame, so moving between open modules
// needs no reload and keeps half-filled forms. The page the browser loaded is the first tab. Phones keep normal pages.
(function (window, document) {
    'use strict';

    if (window.self !== window.top || window.innerWidth < 768) return;
    const main = document.querySelector('.tg-main');
    const content = document.querySelector('.tg-content');
    if (!main || !content) return;

    const MAX_TABS = 8;
    const KEY = 'tg.tabs';
    const clean = url => {
        const u = new URL(url, location.origin);
        u.searchParams.delete('embed');
        return u.pathname + u.search;
    };
    const titleOf = doc => (doc.title || '').split(' - ')[0] || 'Page';

    const bar = document.createElement('div');
    bar.className = 'tg-wstabs';
    bar.setAttribute('role', 'tablist');
    bar.setAttribute('aria-label', 'Open pages');
    const frames = document.createElement('div');
    frames.className = 'tg-wsframes';
    main.prepend(bar);
    main.append(frames);
    document.documentElement.classList.add('tg-workspace');

    // A modal of the first tab covers only the tab area, as in the other tabs (their frame is that area).
    const fitModals = () => {
        const style = document.documentElement.style;
        style.setProperty('--tg-ws-left', main.getBoundingClientRect().left + 'px');
        style.setProperty('--tg-ws-top', bar.getBoundingClientRect().bottom + 'px');
    };
    document.addEventListener('show.bs.modal', fitModals);
    window.addEventListener('resize', fitModals);

    let tabs = [];
    let active = null;
    let seq = 0;

    const save = () => {
        try { sessionStorage.setItem(KEY, JSON.stringify(tabs.map(t => ({ url: t.url, title: t.title })))); } catch { /* storage blocked */ }
    };

    function markMenu(url) {
        const path = url.split('?')[0].toLowerCase();
        document.querySelectorAll('.tg-sidebar a.tg-nav-link[href]').forEach(a => {
            const href = a.getAttribute('href');
            const on = href === url || href.split('?')[0].toLowerCase() === path && !href.includes('?');
            a.classList.toggle('active', on);
            if (on) a.setAttribute('aria-current', 'page'); else a.removeAttribute('aria-current');
        });
    }

    function render() {
        bar.innerHTML = tabs.map(t => `<div class="tg-wstab${t === active ? ' active' : ''}" role="tab" aria-selected="${t === active}" data-tab="${t.id}" title="${TG.esc(t.title)}">
            <span class="tg-wstab-text">${TG.esc(t.title)}</span>
            <button type="button" class="tg-wstab-close" data-close="${t.id}" aria-label="Close ${TG.esc(t.title)}"><i class="bi bi-x"></i></button></div>`).join('');
        bar.querySelector('.tg-wstab.active')?.scrollIntoView({ block: 'nearest', inline: 'nearest' });
    }

    function frameFor(tab) {
        if (tab.native || tab.frame) return;
        const f = document.createElement('iframe');
        f.className = 'tg-wsframe';
        f.title = tab.title;
        f.src = tab.url;
        f.addEventListener('load', () => {
            try {
                tab.url = clean(f.contentWindow.location.href);
                tab.title = titleOf(f.contentDocument);
                f.title = tab.title;
                if (f.contentWindow.location.pathname.toLowerCase() === '/login') { location.href = '/login'; return; }
            } catch { /* another origin */ }
            if (tab === active) { history.replaceState(null, '', tab.url); document.title = tab.title + ' - ' + baseTitle; markMenu(tab.url); }
            render();
            save();
        });
        frames.append(f);
        tab.frame = f;
    }

    function activate(tab) {
        active = tab;
        tab.used = ++seq;
        frameFor(tab);
        content.classList.toggle('d-none', !tab.native);
        tabs.forEach(t => t.frame && t.frame.classList.toggle('d-none', t !== tab));
        history.replaceState(null, '', tab.url);
        document.title = tab.title + ' - ' + baseTitle;
        markMenu(tab.url);
        render();
        save();
    }

    function open(url) {
        url = clean(url);
        const found = tabs.find(t => t.url.toLowerCase() === url.toLowerCase());
        if (found) { activate(found); return; }
        if (tabs.length >= MAX_TABS) {
            const oldest = tabs.filter(t => t !== active).sort((a, b) => a.used - b.used)[0];
            if (oldest) close(oldest, true);
        }
        const link = [...document.querySelectorAll('.tg-sidebar a.tg-nav-link[href]')].find(a => a.getAttribute('href') === url);
        const tab = { id: ++seq, url, title: link ? (link.dataset.title || link.textContent.trim()) : 'Page', used: 0 };
        tabs.push(tab);
        activate(tab);
    }

    function close(tab, quiet) {
        const i = tabs.indexOf(tab);
        if (i < 0) return;
        tabs.splice(i, 1);
        if (tab.frame) tab.frame.remove();
        if (tab.native) content.innerHTML = '';
        if (quiet) return;
        if (!tabs.length) { open('/Dashboard'); return; }
        if (tab === active) activate(tabs[Math.min(i, tabs.length - 1)]);
        else { render(); save(); }
    }

    const baseTitle = document.title.split(' - ').slice(1).join(' - ') || document.title;
    const here = clean(location.href);
    let stored = [];
    try { stored = JSON.parse(sessionStorage.getItem(KEY) || '[]'); } catch { /* storage blocked */ }
    stored.forEach(s => {
        if (s.url.toLowerCase() !== here.toLowerCase()) tabs.push({ id: ++seq, url: s.url, title: s.title, used: 0 });
    });
    const first = { id: ++seq, url: here, title: titleOf(document), native: true, used: 0 };
    const at = stored.findIndex(s => s.url.toLowerCase() === here.toLowerCase());
    tabs.splice(at < 0 ? tabs.length : Math.min(at, tabs.length), 0, first);
    activate(first);

    TG.navigate = open;
    bar.addEventListener('click', e => {
        const x = e.target.closest('[data-close]');
        if (x) { close(tabs.find(t => t.id === Number(x.dataset.close))); return; }
        const t = e.target.closest('[data-tab]');
        if (t) activate(tabs.find(tab => tab.id === Number(t.dataset.tab)));
    });
    bar.addEventListener('auxclick', e => {
        const t = e.target.closest('[data-tab]');
        if (e.button === 1 && t) close(tabs.find(tab => tab.id === Number(t.dataset.tab)));
    });

    // Right click on a tab: close the other tabs or all of them.
    const menu = document.createElement('div');
    menu.className = 'tg-wsmenu d-none';
    menu.innerHTML = '<button type="button" data-act="others">Close other tabs</button><button type="button" data-act="all">Close all tabs</button>';
    document.body.append(menu);
    let menuTab = null;
    const hideMenu = () => menu.classList.add('d-none');
    bar.addEventListener('contextmenu', e => {
        const t = e.target.closest('[data-tab]');
        if (!t) return;
        e.preventDefault();
        menuTab = tabs.find(tab => tab.id === Number(t.dataset.tab));
        menu.style.left = e.clientX + 'px';
        menu.style.top = e.clientY + 'px';
        menu.classList.remove('d-none');
    });
    menu.addEventListener('click', e => {
        const act = e.target.closest('[data-act]');
        if (!act || !menuTab) return;
        hideMenu();
        if (act.dataset.act === 'others') {
            tabs.filter(t => t !== menuTab).forEach(t => close(t, true));
            activate(menuTab);
        } else {
            [...tabs].forEach(t => close(t, true));
            open('/Dashboard');
        }
    });
    document.addEventListener('click', e => { if (!menu.contains(e.target)) hideMenu(); });
    document.addEventListener('keydown', e => { if (e.key === 'Escape') hideMenu(); });

    // Menu links and the brand open (or switch to) a tab; Ctrl, Shift or middle click still open a real browser tab.
    document.addEventListener('click', e => {
        const a = e.target.closest('.tg-sidebar a.tg-nav-link[href], a.tg-topbar-brand[href]');
        if (!a || e.ctrlKey || e.metaKey || e.shiftKey || e.button !== 0) return;
        e.preventDefault();
        document.documentElement.classList.remove('tg-expanded', 'tg-open');
        open(a.getAttribute('href'));
    });
})(window, document);
