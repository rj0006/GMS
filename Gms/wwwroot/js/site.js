// Shared frontend helpers. Loaded on every page.
// Rule: nothing here binds to page elements that may not exist; helpers are called by pages.
(function (window, document, $) {
    'use strict';

    const TG = window.TG = window.TG || {};
    const SAFE_METHODS = ['GET', 'HEAD', 'OPTIONS', 'TRACE'];

    const meta = name => document.querySelector(`meta[name="${name}"]`)?.content || '';
    const csrfToken = () => meta('csrf-token');
    const timeZone = () => meta('tg-timezone') || 'Asia/Kolkata';

    // escaping
    const ESC = { '&': '&amp;', '<': '&lt;', '>': '&gt;', '"': '&quot;', "'": '&#39;' };
    TG.esc = v => (v === null || v === undefined) ? '' : String(v).replace(/[&<>"']/g, c => ESC[c]);

    // toast
    window.showToast = function (title, message, bgClass = 'bg-primary') {
        let host = document.getElementById('tgToastHost');
        if (!host) {
            host = document.createElement('div');
            host.id = 'tgToastHost';
            host.className = 'toast-container position-fixed top-0 end-0 p-3';
            host.style.zIndex = '1100';
            document.body.appendChild(host);
        }
        const el = document.createElement('div');
        el.className = `toast align-items-center border-0 text-white ${bgClass}`;
        el.setAttribute('role', 'alert');
        el.setAttribute('aria-live', 'assertive');
        el.setAttribute('aria-atomic', 'true');
        el.innerHTML =
            `<div class="d-flex"><div class="toast-body"><strong>${TG.esc(title)}</strong>` +
            (message ? `<div>${TG.esc(message)}</div>` : '') +
            `</div><button type="button" class="btn-close btn-close-white me-2 m-auto" data-bs-dismiss="toast" aria-label="Close"></button></div>`;
        host.appendChild(el);
        el.addEventListener('hidden.bs.toast', () => el.remove());
        new bootstrap.Toast(el, { delay: 5000 }).show();
    };

    // confirm dialog (Promise<boolean>)
    TG.confirm = function (message, { title = 'Please confirm', okText = 'OK', okClass = 'btn-primary' } = {}) {
        return new Promise(resolve => {
            const wrap = document.createElement('div');
            wrap.innerHTML =
                `<div class="modal fade" tabindex="-1" aria-hidden="true"><div class="modal-dialog modal-dialog-centered">` +
                `<div class="modal-content"><div class="modal-header"><h5 class="modal-title">${TG.esc(title)}</h5>` +
                `<button type="button" class="btn-close" data-bs-dismiss="modal" aria-label="Close"></button></div>` +
                `<div class="modal-body">${TG.esc(message)}</div>` +
                `<div class="modal-footer"><button type="button" class="btn btn-outline-secondary" data-bs-dismiss="modal">Cancel</button>` +
                `<button type="button" class="btn ${okClass}" data-tg-ok>${TG.esc(okText)}</button></div></div></div></div>`;
            const el = wrap.firstChild;
            document.body.appendChild(el);
            const modal = new bootstrap.Modal(el);
            let result = false;
            el.querySelector('[data-tg-ok]').addEventListener('click', () => { result = true; modal.hide(); });
            el.addEventListener('hidden.bs.modal', () => { modal.dispose(); el.remove(); resolve(result); });
            modal.show();
        });
    };

    // asks for a cancellation reason (Promise<string|null>)
    TG.askReason = function (message, { title = 'Cancel', okText = 'Cancel it' } = {}) {
        return new Promise(resolve => {
            const wrap = document.createElement('div');
            wrap.innerHTML =
                `<div class="modal fade" tabindex="-1" aria-hidden="true"><div class="modal-dialog modal-dialog-centered"><form class="modal-content" novalidate>` +
                `<div class="modal-header"><h5 class="modal-title">${TG.esc(title)}</h5><button type="button" class="btn-close" data-bs-dismiss="modal" aria-label="Close"></button></div>` +
                `<div class="modal-body"><p class="mb-2">${TG.esc(message)}</p><label class="form-label">Reason *</label>` +
                `<textarea class="form-control" rows="2" maxlength="300"></textarea></div>` +
                `<div class="modal-footer"><button type="button" class="btn btn-light" data-bs-dismiss="modal">Close</button>` +
                `<button type="submit" class="btn btn-danger">${TG.esc(okText)}</button></div></form></div></div>`;
            const el = wrap.firstChild;
            document.body.appendChild(el);
            const modal = new bootstrap.Modal(el);
            let result = null;
            el.querySelector('form').addEventListener('submit', e => {
                e.preventDefault();
                const text = el.querySelector('textarea').value.trim();
                if (!text) { window.showToast('Please check', 'Give a reason.', 'bg-warning text-dark'); return; }
                result = text;
                modal.hide();
            });
            el.addEventListener('hidden.bs.modal', () => { modal.dispose(); el.remove(); resolve(result); });
            modal.show();
        });
    };

    // formatters (en-IN)
    const inr = new Intl.NumberFormat('en-IN', { style: 'currency', currency: 'INR', minimumFractionDigits: 2 });
    TG.formatINR = v => (v === null || v === undefined || v === '') ? '' : inr.format(Number(v));
    TG.formatNumber = (v, digits = 2) => (v === null || v === undefined || v === '') ? ''
        : new Intl.NumberFormat('en-IN', { minimumFractionDigits: digits, maximumFractionDigits: digits }).format(Number(v));

    // Pure dates ("2026-04-01") are shown as-is; date-times (UTC) in the tenant's time zone.
    TG.formatDate = function (v) {
        if (!v) return '';
        const pure = /^\d{4}-\d{2}-\d{2}$/.test(v);
        const d = new Date(pure ? v + 'T00:00:00Z' : v);
        return new Intl.DateTimeFormat('en-IN', {
            day: '2-digit', month: 'short', year: 'numeric', timeZone: pure ? 'UTC' : timeZone()
        }).format(d);
    };
    TG.formatDateTime = v => !v ? '' : new Intl.DateTimeFormat('en-IN', {
        day: '2-digit', month: 'short', year: 'numeric', hour: '2-digit', minute: '2-digit', timeZone: timeZone()
    }).format(new Date(v));

    TG.formatTime = v => !v ? '' : new Intl.DateTimeFormat('en-IN', { hour: '2-digit', minute: '2-digit', hour12: true, timeZone: timeZone() }).format(new Date(v));
    TG.timeValue = v => !v ? '' : new Intl.DateTimeFormat('en-GB', { hour: '2-digit', minute: '2-digit', hour12: false, timeZone: timeZone() }).format(new Date(v));

    // global fetch wrapper: CSRF header + toast for >= 500 only
    const nativeFetch = window.fetch.bind(window);
    window.fetch = async function (input, init = {}) {
        const request = input instanceof Request ? input : null;
        const url = new URL(request ? request.url : String(input), location.href);
        const sameOrigin = url.origin === location.origin;
        const options = { ...init };

        if (sameOrigin) {
            const headers = new Headers(options.headers || (request ? request.headers : undefined));
            const method = (options.method || (request ? request.method : 'GET')).toUpperCase();
            if (!SAFE_METHODS.includes(method)) headers.set('X-CSRF-TOKEN', csrfToken());
            headers.set('X-Requested-With', 'XMLHttpRequest');
            options.headers = headers;
            options.credentials = options.credentials || 'same-origin';
        }

        const response = await nativeFetch(input, options);
        if (sameOrigin && response.status >= 500) {
            let message = 'Something went wrong. Please try again.';
            try {
                const body = await response.clone().json();
                if (body && body.message) message = body.message;
            } catch { /* not JSON */ }
            window.showToast('Error', message, 'bg-danger');
        }
        return response;
    };

    // JSON call to our API; never throws. Returns { ok, status, success, message, data, serverError }. 401 goes to sign-in.
    TG.api = async function (url, { method = 'GET', body, form } = {}) {
        const init = { method, headers: { 'Accept': 'application/json' } };
        const wy = TG.workingYear();
        if (wy) init.headers['X-Working-Year'] = String(wy.id);
        if (form) {
            init.body = form;
        } else if (body !== undefined) {
            init.headers['Content-Type'] = 'application/json';
            init.body = JSON.stringify(body);
        }

        let response;
        try {
            response = await fetch(url, init);
        } catch {
            window.showToast('Network error', 'Please check your connection and try again.', 'bg-danger');
            return { ok: false, status: 0, success: false, message: null, data: null, serverError: true };
        }

        if (response.status === 401 && !url.startsWith('/api/auth/') && url !== '/admin/api/login') {
            location.href = url.startsWith('/admin/')
                ? '/admin/login'
                : '/?returnUrl=' + encodeURIComponent(location.pathname + location.search);
            return { ok: false, status: 401, success: false, message: null, data: null, serverError: true };
        }

        let payload = null;
        try { payload = await response.json(); } catch { /* empty body */ }
        return {
            ok: response.ok,
            status: response.status,
            success: !!(payload && payload.success),
            message: payload ? payload.message : null,
            data: payload ? payload.data : null,
            serverError: response.status >= 500
        };
    };

    // Local toast for a TG.api result (< 500). Returns result.success.
    TG.notify = function (result, successTitle = 'Saved') {
        if (result.serverError) return false; // already handled globally
        if (result.success) {
            window.showToast(successTitle, result.message || '', 'bg-success');
            return true;
        }
        const title = result.status === 403 ? 'Access denied' : 'Please check';
        window.showToast(title, result.message || 'The request could not be completed.', 'bg-warning text-dark');
        return false;
    };

    // jQuery: CSRF header + toast for 403 and >= 500
    if ($) {
        $.ajaxSetup({
            beforeSend: function (xhr, settings) {
                if (!settings.crossDomain && !SAFE_METHODS.includes((settings.type || 'GET').toUpperCase())) {
                    xhr.setRequestHeader('X-CSRF-TOKEN', csrfToken());
                }
            }
        });
        $(document).ajaxError(function (event, xhr) {
            const message = xhr.responseJSON && xhr.responseJSON.message;
            if (xhr.status === 403) {
                window.showToast('Access denied', message || 'You do not have permission for this action.', 'bg-warning text-dark');
            } else if (xhr.status >= 500) {
                window.showToast('Error', message || 'Something went wrong. Please try again.', 'bg-danger');
            }
        });
    }

    // A QR code dialog for a link from the server. Needs lib/qrcode/qrcode.js on the page.
    // load: URL of an API that returns { url }; renew (optional): URL (POST) that makes a new code and returns { url }.
    TG.qrDialog = function ({ title, help, load, renew }) {
        let modal, image, svg = '';
        const show = url => {
            const qr = qrcode(0, 'M');
            qr.addData(url);
            qr.make();
            svg = qr.createSvgTag({ cellSize: 6, margin: 2, scalable: true });
            image.innerHTML = svg;
        };
        function build() {
            const host = document.createElement('div');
            host.innerHTML = `<div class="modal fade" tabindex="-1" aria-hidden="true"><div class="modal-dialog modal-sm modal-dialog-centered"><div class="modal-content">
                <div class="modal-header"><h5 class="modal-title">${TG.esc(title)}</h5><button type="button" class="btn-close" data-bs-dismiss="modal" aria-label="Close"></button></div>
                <div class="modal-body text-center"><div class="mx-auto" style="max-width: 240px;" data-qr-image></div><p class="small text-muted mt-2 mb-0">${TG.esc(help)}</p></div>
                <div class="modal-footer">${renew ? '<button type="button" class="btn btn-light me-auto" data-qr-new>New code</button>' : ''}
                <button type="button" class="btn btn-primary" data-qr-print><i class="bi bi-printer me-1"></i>Print</button></div></div></div></div>`;
            document.body.appendChild(host);
            const el = host.firstElementChild;
            image = el.querySelector('[data-qr-image]');
            modal = new bootstrap.Modal(el);
            el.querySelector('[data-qr-print]').addEventListener('click', () => {
                const w = window.open('', '_blank');
                if (!w) return;
                w.document.write(`<title>${TG.esc(title)}</title><body style="font-family:sans-serif;text-align:center;padding:40px"><h2>${TG.esc(title)}</h2><div style="width:320px;margin:auto">${svg}</div><p>${TG.esc(help)}</p>`);
                w.document.close();
                w.focus();
                w.print();
            });
            const newBtn = el.querySelector('[data-qr-new]');
            if (newBtn) newBtn.addEventListener('click', async () => {
                if (!await TG.confirm('Make a new QR code? The printed code will stop working.', { okText: 'New code' })) return;
                const result = await TG.api(renew, { method: 'POST' });
                if (TG.notify(result, 'Done')) show(result.data.url);
            });
        }
        return {
            async open() {
                const result = await TG.api(load);
                if (!result.success) { TG.notify(result); return; }
                if (!modal) build();
                show(result.data.url);
                modal.show();
            }
        };
    };

    // Plan, discount, paid now and mode fields with the fee shown; used by add member, renew and convert lead.
    TG.planFields = async function (box, { required = false, withStart = true } = {}) {
        const plans = (await TG.api('/api/plans/options')).data || [];
        const money = (name, label) => `<div class="col-6"><label class="form-label">${label}</label><input name="${name}" type="number" min="0" step="0.01" data-type="number" class="form-control" value="0"></div>`;
        box.innerHTML = `
            <div class="col-12"><label class="form-label">Plan${required ? ' *' : ''}</label>
                <select name="planId" data-type="number" class="form-select"${required ? ' required' : ''}><option value="">${required ? 'Select plan…' : 'No plan now'}</option>
                ${plans.map(p => `<option value="${p.id}" data-price="${p.price}">${TG.esc(p.name)} · ${p.durationDays} days · ${TG.formatINR(p.price)}</option>`).join('')}</select></div>
            ${withStart ? '<div class="col-12"><label class="form-label">Start date</label><input name="startDate" type="date" class="form-control"><div class="form-text">Leave empty to start today, or after the current plan ends.</div></div>' : ''}
            ${money('discount', 'Discount')}${money('amountPaid', 'Paid now')}
            <div class="col-6"><label class="form-label">Mode</label><select name="mode" class="form-select"><option value="CASH">Cash</option><option value="UPI">UPI</option><option value="CARD">Card</option><option value="BANK">Bank</option></select></div>
            <div class="col-6"><label class="form-label">Reference no.</label><input name="referenceNo" class="form-control" maxlength="100"></div>
            <div class="col-12"><div class="small text-muted" data-net></div></div>`;
        const sel = box.querySelector('[name=planId]'), disc = box.querySelector('[name=discount]'), paid = box.querySelector('[name=amountPaid]'), out = box.querySelector('[data-net]');
        const calc = () => {
            const price = Number(sel.selectedOptions[0]?.dataset.price || 0), net = Math.max(0, price - Number(disc.value || 0));
            out.textContent = price ? `Fee to pay: ${TG.formatINR(net)}` : '';
            paid.value = net;
        };
        sel.addEventListener('change', calc);
        disc.addEventListener('input', calc);
    };

    // forms
    // Reads named inputs into an object. Checkbox → bool, number → number, blank → null.
    TG.readForm = function (form) {
        const result = {};
        form.querySelectorAll('[name]').forEach(el => {
            if (el.type === 'checkbox') result[el.name] = el.checked;
            else if (el.value.trim() === '') result[el.name] = null;
            else if (el.type === 'number' || el.dataset.type === 'number') result[el.name] = Number(el.value);
            else result[el.name] = el.value.trim();
        });
        return result;
    };

    // Fills named inputs from an object (keys match input names).
    TG.fillForm = function (form, data) {
        form.querySelectorAll('[name]').forEach(el => {
            const v = data ? data[el.name] : null;
            if (el.type === 'checkbox') el.checked = !!v;
            else el.value = (v === null || v === undefined) ? '' : v;
        });
    };

    // Disables a button while an async action runs.
    TG.busy = async function (button, action) {
        if (button.disabled) return;
        button.disabled = true;
        try { return await action(); } finally { button.disabled = false; }
    };

    // dashboard widgets: each loads alone and fails alone
    TG.widget = async function (el, url, render) {
        const body = el.querySelector('.tg-widget-body') || el;
        body.innerHTML = '<div class="text-muted small p-3"><span class="spinner-border spinner-border-sm me-2"></span>Loading…</div>';
        const result = await TG.api(url);
        if (!result.success) {
            body.innerHTML = '<div class="text-muted small p-3"><i class="bi bi-exclamation-circle me-1"></i>Could not load. <a href="#" data-tg-retry>Retry</a></div>';
            body.querySelector('[data-tg-retry]').addEventListener('click', e => {
                e.preventDefault();
                TG.widget(el, url, render);
            });
            return;
        }
        body.innerHTML = render(result.data);
    };

    // list builder: server-side paging, table on md+, cards on small screens
    // Server-paged list: table on md+, cards on phones. render() returns HTML, so escape user data with TG.esc.
    TG.list = function (opts) {
        const container = typeof opts.container === 'string' ? document.querySelector(opts.container) : opts.container;
        const find = sel => sel ? (typeof sel === 'string' ? document.querySelector(sel) : sel) : null;
        const searchInput = find(opts.searchInput);
        const fromInput = find(opts.fromDate);
        const toInput = find(opts.toDate);
        const state = { page: 1, pageSize: opts.pageSize || 20, sortBy: opts.sortBy || '', sortDir: opts.sortDir || 'asc', rows: [], seq: 0 };
        const cell = (col, row) => col.render ? col.render(row) : TG.esc(row[col.key]);

        container.innerHTML =
            `<div class="tg-table-wrap d-none d-md-block"><table class="table table-sm table-hover align-middle mb-0 tg-table">` +
            `<thead><tr>${opts.columns.map(c =>
                `<th class="${c.className || ''}${c.sortable ? ' tg-sortable' : ''}" ${c.sortable ? `data-sort="${TG.esc(c.key)}"` : ''}>${TG.esc(c.title)}</th>`
            ).join('')}${opts.actions ? '<th class="text-end">Actions</th>' : ''}</tr></thead><tbody></tbody></table></div>` +
            `<div class="tg-cards d-md-none"></div>` +
            `<div class="tg-pager"><div class="tg-pager-info small text-muted"></div><nav><ul class="pagination pagination-sm mb-0"></ul></nav></div>`;

        const tbody = container.querySelector('tbody');
        const cards = container.querySelector('.tg-cards');
        const info = container.querySelector('.tg-pager-info');
        const pager = container.querySelector('.pagination');
        const colCount = opts.columns.length + (opts.actions ? 1 : 0);

        function markSort() {
            container.querySelectorAll('th[data-sort]').forEach(th => {
                th.classList.toggle('tg-sort-asc', th.dataset.sort === state.sortBy && state.sortDir === 'asc');
                th.classList.toggle('tg-sort-desc', th.dataset.sort === state.sortBy && state.sortDir === 'desc');
            });
        }

        async function load() {
            const seq = ++state.seq;
            const params = new URLSearchParams({ page: state.page, pageSize: state.pageSize });
            if (searchInput && searchInput.value.trim()) params.set('search', searchInput.value.trim());
            if (state.sortBy) { params.set('sortBy', state.sortBy); params.set('sortDir', state.sortDir); }
            if (fromInput && fromInput.value) params.set('fromDate', fromInput.value);
            if (toInput && toInput.value) params.set('toDate', toInput.value);
            if (opts.params) Object.entries(opts.params()).forEach(([k, v]) => {
                if (v !== null && v !== undefined && v !== '') params.set(k, v);
            });

            tbody.innerHTML = `<tr><td colspan="${colCount}" class="text-muted small py-3">Loading…</td></tr>`;
            const result = await TG.api(`${opts.url}?${params}`);
            if (seq !== state.seq) return; // a newer request is on its way

            if (!result.success) {
                const msg = result.status === 403 ? 'You do not have permission to view this list.' : 'Could not load the list.';
                tbody.innerHTML = `<tr><td colspan="${colCount}" class="text-danger small py-3">${msg}</td></tr>`;
                cards.innerHTML = `<div class="text-danger small py-3">${msg}</div>`;
                info.textContent = '';
                pager.innerHTML = '';
                return;
            }
            render(result.data);
        }

        function render(paged) {
            state.rows = paged.data || [];
            if (opts.onLoad) opts.onLoad(paged);
            const empty = `<div class="tg-empty"><i class="bi bi-inbox"></i>${TG.esc(opts.emptyText || 'No records found.')}</div>`;

            tbody.innerHTML = state.rows.length === 0
                ? `<tr><td colspan="${colCount}">${empty}</td></tr>`
                : state.rows.map(row =>
                    `<tr>${opts.columns.map(c => `<td class="${c.className || ''}">${cell(c, row)}</td>`).join('')}` +
                    (opts.actions ? `<td class="text-end text-nowrap">${opts.actions(row)}</td>` : '') + `</tr>`).join('');

            cards.innerHTML = state.rows.length === 0
                ? empty
                : state.rows.map(row =>
                    `<div class="tg-list-card">` +
                    (opts.cardTitle ? `<div class="fw-semibold mb-2">${opts.cardTitle(row)}</div>` : '') +
                    opts.columns.filter(c => c.card !== false).map(c =>
                        `<div class="tg-card-row"><span>${TG.esc(c.title)}</span><span>${cell(c, row)}</span></div>`).join('') +
                    (opts.actions ? `<div class="tg-card-actions">${opts.actions(row)}</div>` : '') +
                    `</div>`).join('');

            const pages = Math.max(1, Math.ceil(paged.recordsFiltered / state.pageSize));
            const first = paged.recordsFiltered === 0 ? 0 : (state.page - 1) * state.pageSize + 1;
            const last = Math.min(state.page * state.pageSize, paged.recordsFiltered);
            info.textContent = `Showing ${first}–${last} of ${paged.recordsFiltered}` +
                (paged.recordsFiltered !== paged.recordsTotal ? ` (filtered from ${paged.recordsTotal})` : '');

            const start = Math.max(1, Math.min(state.page - 2, pages - 4));
            const end = Math.min(pages, start + 4);
            const item = (label, page, disabled, active) =>
                `<li class="page-item${disabled ? ' disabled' : ''}${active ? ' active' : ''}">` +
                `<a class="page-link" href="#" data-page="${page}">${label}</a></li>`;
            let html = item('‹', state.page - 1, state.page <= 1, false);
            for (let p = start; p <= end; p++) html += item(p, p, false, p === state.page);
            html += item('›', state.page + 1, state.page >= pages, false);
            pager.innerHTML = html;
            markSort();
        }

        pager.addEventListener('click', e => {
            const link = e.target.closest('[data-page]');
            if (!link) return;
            e.preventDefault();
            if (link.parentElement.classList.contains('disabled') || link.parentElement.classList.contains('active')) return;
            state.page = Number(link.dataset.page);
            load();
        });

        container.querySelector('thead').addEventListener('click', e => {
            const th = e.target.closest('th[data-sort]');
            if (!th) return;
            state.sortDir = state.sortBy === th.dataset.sort && state.sortDir === 'asc' ? 'desc' : 'asc';
            state.sortBy = th.dataset.sort;
            state.page = 1;
            load();
        });

        let timer;
        if (searchInput) searchInput.addEventListener('input', () => {
            clearTimeout(timer);
            timer = setTimeout(() => { state.page = 1; load(); }, 300);
        });
        [fromInput, toInput].forEach(input => input && input.addEventListener('change', () => { state.page = 1; load(); }));

        load();

        return {
            reload(resetPage = false) { if (resetPage) state.page = 1; return load(); },
            rows: () => state.rows,
            find: id => state.rows.find(r => String(r.id) === String(id))
        };
    };

    // sign-in form (company login and platform admin login)
    // Disables a "send code" button for a while and counts down on it.
    TG.cooldown = function (button, seconds) {
        let left = seconds;
        button.disabled = true;
        const tick = setInterval(() => {
            button.textContent = --left > 0 ? `Resend in ${left}s` : 'Resend code';
            if (left <= 0) { clearInterval(tick); button.disabled = false; }
        }, 1000);
    };

    TG.loginForm = function (opts) {
        const form = document.querySelector(opts.form);
        const errorBox = document.querySelector(opts.errorBox);
        const toggle = opts.passwordToggle && document.querySelector(opts.passwordToggle);
        const password = opts.password && document.querySelector(opts.password);

        if (toggle && password) toggle.addEventListener('click', () => {
            const show = password.type === 'password';
            password.type = show ? 'text' : 'password';
            toggle.innerHTML = `<i class="bi ${show ? 'bi-eye-slash' : 'bi-eye'}"></i>`;
            toggle.setAttribute('aria-label', show ? 'Hide password' : 'Show password');
        });

        const showError = msg => { errorBox.textContent = msg; errorBox.classList.remove('d-none'); };
        // Optional sign-in with a code sent by email (opts.otp): the same form, the password box swaps for a code box.
        let otpMode = false;
        if (opts.otp) {
            const q = sel => document.querySelector(sel);
            const mode = q(opts.otp.mode), send = q(opts.otp.send), hint = q(opts.otp.hint);
            mode.addEventListener('click', () => {
                otpMode = !otpMode;
                q(opts.otp.passwordBox).classList.toggle('d-none', otpMode);
                q(opts.otp.box).classList.toggle('d-none', !otpMode);
                mode.textContent = otpMode ? 'Sign in with password' : 'Sign in with a code sent to my email';
                errorBox.classList.add('d-none');
            });
            send.addEventListener('click', async () => {
                const login = form.querySelector('[name=login]').value.trim();
                if (!login) { showError('Please enter your login or email first.'); return; }
                errorBox.classList.add('d-none');
                const result = await TG.busy(send, () => TG.api(opts.otp.sendUrl, { method: 'POST', body: { login } }));
                if (!result) return;
                if (!result.success) { if (!result.serverError) showError(result.message || 'The code could not be sent.'); return; }
                hint.textContent = result.message;
                form.querySelector('[name=code]').focus();
                TG.cooldown(send, 30);
            });
        }

        form.addEventListener('submit', async e => {
            e.preventDefault();
            const data = TG.readForm(form);
            if (otpMode) { delete data.password; data.code = (data.code || '').trim(); } else delete data.code;
            if (!data.login || !(otpMode ? data.code : data.password)) { showError(otpMode ? 'Please enter your login and the code.' : 'Please enter your login and password.'); return; }

            await TG.busy(document.querySelector(opts.submit), async () => {
                const url = (otpMode ? opts.otp.url : opts.url) + (opts.returnUrl ? '?returnUrl=' + encodeURIComponent(opts.returnUrl) : '');
                const result = await TG.api(url, { method: 'POST', body: data });
                if (result.success) { location.href = result.data.redirectUrl; return; }
                if (!result.serverError) showError(result.message || 'Sign in failed.');
            });
        });
    };

    // page frame: side menu
    // Desktop (>= 1200): full menu or icon rail (remembered). Tablet: icon rail, expands over the page.
    // Phone: hidden drawer. Classes live on <html>: tg-collapsed / tg-expanded / tg-open.
    const root = document.documentElement;
    const frameMode = () => window.innerWidth >= 1200 ? 'desktop' : window.innerWidth >= 768 ? 'tablet' : 'phone';
    const closeOverlayMenu = () => root.classList.remove('tg-expanded', 'tg-open');

    // Icon rail (desktop, menu collapsed): a group shows its pages as a flyout. It opens after a short pause on hover (at once when another
    // flyout is open, or on a click), stays while the pointer is on the icon or the flyout, and closes a moment after the pointer leaves.
    const railMode = () => frameMode() === 'desktop' && root.classList.contains('tg-collapsed');
    const sidebar = document.querySelector('.tg-sidebar');
    let flyItem = null, flyTimer = 0;
    const closeFly = () => {
        clearTimeout(flyTimer);
        if (flyItem) { flyItem.classList.remove('tg-fly-open'); flyItem = null; }
    };
    const openFly = item => {
        if (flyItem === item || !railMode()) return;
        closeFly();
        flyItem = item;
        item.classList.add('tg-fly-open');
        const panel = item.querySelector(':scope > .collapse');
        const top = document.querySelector('.tg-topbar').offsetHeight;
        panel.style.left = sidebar.getBoundingClientRect().right + 'px';
        panel.style.maxHeight = window.innerHeight - top - 16 + 'px';
        panel.style.top = Math.max(top + 8, Math.min(item.getBoundingClientRect().top, window.innerHeight - panel.offsetHeight - 8)) + 'px';
    };
    document.querySelectorAll('.tg-side-scroll > .tg-nav > .tg-nav-item').forEach(item => {
        if (!item.querySelector(':scope > .collapse')) return;
        item.addEventListener('mouseenter', () => {
            if (!railMode()) return;
            clearTimeout(flyTimer);
            flyTimer = setTimeout(() => openFly(item), flyItem ? 0 : 80);
        });
        item.addEventListener('mouseleave', () => {
            clearTimeout(flyTimer);
            if (flyItem === item) flyTimer = setTimeout(closeFly, 250);
        });
        item.addEventListener('focusin', () => openFly(item));
        item.addEventListener('focusout', e => { if (!item.contains(e.relatedTarget)) closeFly(); });
    });

    document.addEventListener('click', e => {
        // In the rail a click on a group opens its flyout (touch screens have no hover) instead of Bootstrap's collapse; groups inside the flyout still open.
        const group = railMode() && e.target.closest('.tg-side-scroll > .tg-nav > .tg-nav-item > .tg-nav-toggle');
        if (group) {
            e.stopPropagation();
            e.preventDefault();
            openFly(group.parentElement);
        }
    }, true);

    document.addEventListener('click', e => {
        if (flyItem && (e.target.closest('.tg-fly-open .tg-nav-link[href]') || !e.target.closest('.tg-fly-open'))) closeFly();
        if (e.target.closest('[data-tg-sidebar-toggle]')) {
            closeFly();
            const mode = frameMode();
            if (mode === 'desktop') {
                const collapsed = root.classList.toggle('tg-collapsed');
                try { localStorage.setItem('tg.sidebar', collapsed ? 'collapsed' : 'expanded'); } catch { /* storage blocked */ }
            } else {
                root.classList.toggle(mode === 'tablet' ? 'tg-expanded' : 'tg-open');
            }
            return;
        }
        if (e.target.closest('[data-tg-sidebar-close]')) {
            closeOverlayMenu();
            return;
        }
        // Tablet rail: tapping a group opens the full menu so its items are readable.
        if (frameMode() === 'tablet' && !root.classList.contains('tg-expanded') && e.target.closest('.tg-sidebar .tg-nav-toggle')) {
            root.classList.add('tg-expanded');
        }
    });

    document.addEventListener('keydown', e => { if (e.key === 'Escape') { closeOverlayMenu(); closeFly(); } });
    window.addEventListener('resize', () => { closeFly(); if (frameMode() === 'desktop') closeOverlayMenu(); });


    // Menu search (Ctrl+K or /): every page by its name or its group, arrow keys and Enter to open.
    const menuSearch = document.getElementById('tgMenuSearch');
    if (menuSearch) {
        const scroller = document.querySelector('.tg-side-scroll');
        const tree = scroller.querySelector('.tg-nav:not(.tg-side-results)');
        const results = document.getElementById('tgMenuResults');
        const pages = [...tree.querySelectorAll('a.tg-nav-link[href]')].map(a => {
            const path = [];
            for (let item = a.closest('.tg-nav-item').parentElement.closest('.tg-nav-item'); item; item = item.parentElement.closest('.tg-nav-item'))
                path.unshift(item.querySelector(':scope > .tg-nav-toggle .tg-nav-text')?.textContent.trim() || '');
            return { href: a.getAttribute('href'), title: a.dataset.title || a.textContent.trim(), path: path.filter(Boolean).join(' › '),
                     icon: a.querySelector('.tg-nav-icon')?.className || '' };
        });
        const mark = (text, q) => {
            const i = text.toLowerCase().indexOf(q);
            return i < 0 ? TG.esc(text) : TG.esc(text.slice(0, i)) + '<mark>' + TG.esc(text.slice(i, i + q.length)) + '</mark>' + TG.esc(text.slice(i + q.length));
        };
        let hit = 0;
        const links = () => [...results.querySelectorAll('a.tg-nav-link')];
        const showHit = () => links().forEach((a, i) => { a.classList.toggle('tg-hit', i === hit); if (i === hit) a.scrollIntoView({ block: 'nearest' }); });
        const search = () => {
            const q = menuSearch.value.trim().toLowerCase();
            tree.classList.toggle('d-none', !!q);
            results.classList.toggle('d-none', !q);
            if (!q) return;
            const found = pages.filter(p => p.title.toLowerCase().includes(q) || p.path.toLowerCase().includes(q))
                .sort((a, b) => a.title.toLowerCase().indexOf(q) === 0 ? -1 : b.title.toLowerCase().indexOf(q) === 0 ? 1 : 0);
            hit = 0;
            results.innerHTML = found.length ? found.map(p => `<li class="tg-nav-item"><a class="tg-nav-link" href="${TG.esc(p.href)}">
                ${p.icon ? `<i class="${TG.esc(p.icon)}" aria-hidden="true"></i>` : '<span class="tg-nav-dot" aria-hidden="true"></span>'}
                <span class="tg-nav-text">${mark(p.title, q)}</span>${p.path ? `<span class="tg-nav-path">${mark(p.path, q)}</span>` : ''}</a></li>`).join('')
                : '<li class="tg-side-empty">No page matches.</li>';
            showHit();
        };
        const openSearch = () => {
            const mode = frameMode();
            if (mode === 'desktop' && root.classList.contains('tg-collapsed')) {
                root.classList.remove('tg-collapsed');
                try { localStorage.setItem('tg.sidebar', 'expanded'); } catch { /* storage blocked */ }
            } else if (mode !== 'desktop') {
                root.classList.add(mode === 'tablet' ? 'tg-expanded' : 'tg-open');
            }
            menuSearch.focus();
            menuSearch.select();
        };
        menuSearch.addEventListener('input', search);
        menuSearch.addEventListener('keydown', e => {
            const count = links().length;
            if (e.key === 'ArrowDown' && count) { e.preventDefault(); hit = (hit + 1) % count; showHit(); }
            else if (e.key === 'ArrowUp' && count) { e.preventDefault(); hit = (hit - 1 + count) % count; showHit(); }
            else if (e.key === 'Enter' && count) { e.preventDefault(); TG.navigate(links()[hit].getAttribute('href')); menuSearch.value = ''; search(); }
            else if (e.key === 'Escape') { e.stopPropagation(); menuSearch.value = ''; search(); menuSearch.blur(); }
        });
        document.querySelector('[data-tg-menu-search]').addEventListener('click', openSearch);
        TG.openMenuSearch = openSearch;
        const active = tree.querySelector('.tg-nav-link.active');
        if (active) scroller.scrollTop = Math.max(0, active.getBoundingClientRect().top - scroller.getBoundingClientRect().top - scroller.clientHeight / 2);
    }

    // Ctrl+K or / opens the menu search, also from a page shown in a workspace tab (same origin, so the top window is reachable).
    document.addEventListener('keydown', e => {
        const typing = e.target.closest && e.target.closest('input, textarea, select, [contenteditable="true"]');
        if (!((e.ctrlKey || e.metaKey) && e.key.toLowerCase() === 'k' || (e.key === '/' && !typing))) return;
        let open = null;
        try { open = window.top.TG && window.top.TG.openMenuSearch; } catch { /* another origin */ }
        if (!open) return;
        e.preventDefault();
        open();
    });

    // Opens a page; the tabbed workspace (workspace.js) replaces it to open the page in a tab.
    TG.navigate = url => { location.href = url; };

    // searchable dropdown: upgrades a <select> in place, so value, options and change events keep working
    TG.combo = function (select, { placeholder = 'Type to search…', max = 100 } = {}) {
        if (select._tgCombo) return select._tgCombo;
        const setValue = Object.getOwnPropertyDescriptor(HTMLSelectElement.prototype, 'value').set;
        const wrap = document.createElement('div');
        wrap.className = 'tg-combo';
        const input = document.createElement('input');
        input.type = 'text';
        input.autocomplete = 'off';
        input.placeholder = placeholder;
        input.className = select.className.replace('form-select', 'form-control');
        input.setAttribute('aria-label', select.getAttribute('aria-label') || select.labels?.[0]?.textContent?.replace('*', '').trim() || 'Select');
        select.before(wrap);
        wrap.append(input, select);
        select.classList.add('tg-combo-native');
        select.tabIndex = -1;
        const list = document.createElement('div');
        list.className = 'tg-combo-list d-none';
        document.body.appendChild(list);
        let active = -1;
        let shown = [];

        const selectedText = () => select.value === '' ? '' : (select.selectedOptions[0]?.textContent || '');
        const sync = () => {
            input.value = selectedText();
            input.disabled = select.disabled;
            wrap.classList.toggle('d-none', select.classList.contains('d-none'));
        };
        const close = () => { list.classList.add('d-none'); active = -1; };
        const place = () => {
            const r = input.getBoundingClientRect();
            const below = window.innerHeight - r.bottom;
            list.style.left = r.left + 'px';
            list.style.minWidth = r.width + 'px';
            if (below < 180 && r.top > below) { list.style.top = 'auto'; list.style.bottom = (window.innerHeight - r.top + 2) + 'px'; }
            else { list.style.bottom = 'auto'; list.style.top = (r.bottom + 2) + 'px'; }
        };
        const paint = () => {
            list.innerHTML = shown.length
                ? shown.map((o, i) => `<div class="tg-combo-item${i === active ? ' active' : ''}" data-i="${i}">${TG.esc(o.text)}</div>`).join('')
                : '<div class="tg-combo-empty">No match</div>';
            list.querySelector('.active')?.scrollIntoView({ block: 'nearest' });
        };
        const open = (filter) => {
            const q = (filter || '').trim().toLowerCase();
            shown = [...select.options].filter(o => o.value !== '' && (!q || o.textContent.toLowerCase().includes(q))).slice(0, max)
                .map(o => ({ value: o.value, text: o.textContent }));
            active = shown.length && q ? 0 : -1;
            paint();
            place();
            list.classList.remove('d-none');
        };
        const choose = i => {
            const o = shown[i];
            if (!o) return;
            const changed = select.value !== o.value;
            setValue.call(select, o.value);
            sync();
            close();
            if (changed) select.dispatchEvent(new Event('change', { bubbles: true }));
        };

        input.addEventListener('focus', () => { input.select(); open(''); });
        input.addEventListener('click', () => { if (list.classList.contains('d-none')) open(''); });
        input.addEventListener('input', () => open(input.value));
        input.addEventListener('keydown', e => {
            if (e.key === 'ArrowDown' || e.key === 'ArrowUp') {
                e.preventDefault();
                if (list.classList.contains('d-none')) open(input.value);
                active = shown.length ? (active + (e.key === 'ArrowDown' ? 1 : -1) + shown.length) % shown.length : -1;
                paint();
            } else if (e.key === 'Enter' && !list.classList.contains('d-none')) {
                e.preventDefault();
                choose(active >= 0 ? active : 0);
            } else if (e.key === 'Escape') {
                if (!list.classList.contains('d-none')) e.stopPropagation();
                close();
                sync();
            } else if (e.key === 'Tab' && active >= 0) {
                choose(active);
            }
        });
        input.addEventListener('blur', () => {
            close();
            if (input.value.trim() === '' && select.value !== '') {
                setValue.call(select, '');
                select.dispatchEvent(new Event('change', { bubbles: true }));
            }
            sync();
        });
        list.addEventListener('mousedown', e => {
            e.preventDefault();
            const item = e.target.closest('.tg-combo-item');
            if (item) choose(Number(item.dataset.i));
        });
        window.addEventListener('resize', () => { if (!list.classList.contains('d-none')) place(); });
        document.addEventListener('scroll', () => { if (!list.classList.contains('d-none')) place(); }, true);

        const desc = Object.getOwnPropertyDescriptor(HTMLSelectElement.prototype, 'value');
        Object.defineProperty(select, 'value', { get() { return desc.get.call(this); }, set(v) { desc.set.call(this, v); sync(); }, configurable: true });
        new MutationObserver(sync).observe(select, { childList: true, attributes: true, attributeFilter: ['class', 'disabled'] });
        select._tgCombo = { sync, input };
        sync();
        return select._tgCombo;
    };

    // upgrades every select marked data-combo inside a container (default: whole page)
    TG.combo.auto = (root = document) => root.querySelectorAll('select[data-combo]').forEach(s => TG.combo(s));

    // Search-as-you-type (jQuery UI): the server returns [{ id, name, meta }]; the picked id goes to the hidden input (change event fired).
    // Text that was not picked is cleared on blur, unless allowFree (id 0, text kept, e.g. consignment items).
    TG.autoComplete = function (input, hidden, url, { params, onSelect, allowFree = false } = {}) {
        const el = typeof input === 'string' ? document.getElementById(input) : input;
        const hid = typeof hidden === 'string' ? document.getElementById(hidden) : hidden;
        const $input = $(el);
        const setId = (id, notify = true) => {
            if (hid.value === String(id)) return;
            hid.value = id;
            if (notify) hid.dispatchEvent(new Event('change', { bubbles: true }));
        };
        const buildUrl = term => {
            const p = new URLSearchParams(Object.entries((typeof params === 'function' ? params() : params) || {}).filter(([, v]) => v !== null && v !== undefined && v !== ''));
            p.set('q', term);
            return url + (url.includes('?') ? '&' : '?') + p.toString();
        };
        el.setAttribute('autocomplete', 'new-password');
        // Bound before the widget: Enter here only picks from the list, it never submits the form.
        el.addEventListener('keydown', e => { if (e.key === 'Enter') e.preventDefault(); });
        $input.autocomplete({
            minLength: 0,
            delay: 250,
            autoFocus: true,
            source: async (req, res) => {
                const r = await TG.api(buildUrl(req.term));
                res((r.data || []).map(x => ({ label: x.name, value: x.name, id: String(x.id), raw: x })));
            },
            open: () => $input.autocomplete('widget').css({ zIndex: $input.closest('.modal').length ? 2100 : 1050, minWidth: $input.outerWidth() + 'px' }),
            focus: e => e.preventDefault(),
            select: (e, ui) => {
                el.value = ui.item.label;
                if (onSelect) onSelect(ui.item.raw, el);
                setId(ui.item.id);
                return false;
            }
        });
        $input.autocomplete('instance')._renderItem = (ul, item) => $('<li>').append(
            `<div><div class="fw-medium">${TG.esc(item.label)}</div>${item.raw.meta ? `<div class="small text-muted">${TG.esc(item.raw.meta)}</div>` : ''}</div>`).appendTo(ul);
        el.addEventListener('focus', () => { if (!el.value) $input.autocomplete('search', ''); });
        el.addEventListener('input', () => setId(allowFree ? 0 : ''));
        el.addEventListener('blur', () => {
            if (!el.value.trim()) { el.value = ''; setId(allowFree ? 0 : ''); return; }
            if (!allowFree && !hid.value) el.value = '';
        });
        return {
            set(id, name) { el.value = name || ''; setId(id || (allowFree ? 0 : ''), false); },
            clear() { el.value = ''; setId(allowFree ? 0 : '', false); }
        };
    };

    // Free-text autocomplete for inputs matching selector inside root (rows may be added later).
    // Picking a suggestion calls cfg.pick(input, item); typed text that matches nothing is kept as it is.
    TG.suggest = function (root, selector, cfg) {
        const max = cfg.max || 30;
        const list = document.createElement('div');
        list.className = 'tg-combo-list d-none';
        document.body.appendChild(list);
        let input = null, shown = [], active = -1;
        const isOpen = () => !list.classList.contains('d-none');
        const close = () => { list.classList.add('d-none'); active = -1; };
        const place = () => {
            const r = input.getBoundingClientRect(), below = window.innerHeight - r.bottom;
            list.style.left = r.left + 'px';
            list.style.minWidth = Math.max(r.width, 280) + 'px';
            if (below < 200 && r.top > below) { list.style.top = 'auto'; list.style.bottom = (window.innerHeight - r.top + 2) + 'px'; }
            else { list.style.bottom = 'auto'; list.style.top = (r.bottom + 2) + 'px'; }
        };
        const paint = () => {
            const q = input.value.trim().toLowerCase();
            shown = cfg.source(input).filter(it => !q || cfg.text(it).toLowerCase().includes(q)).slice(0, max);
            if (!shown.length) { close(); return; }
            active = Math.min(active, shown.length - 1);
            list.innerHTML = shown.map((it, i) => `<div class="tg-combo-item${i === active ? ' active' : ''}" data-i="${i}">${cfg.option ? cfg.option(it) : TG.esc(cfg.text(it))}</div>`).join('');
            place();
            list.classList.remove('d-none');
            list.querySelector('.active')?.scrollIntoView({ block: 'nearest' });
        };
        const choose = i => {
            const it = shown[i];
            if (!it) return;
            input.value = cfg.text(it);
            close();
            cfg.pick(input, it);
        };
        root.addEventListener('focusin', e => { if (e.target.matches(selector)) { input = e.target; active = -1; paint(); } });
        root.addEventListener('input', e => { if (e.target.matches(selector)) { input = e.target; active = input.value.trim() ? 0 : -1; paint(); } });
        root.addEventListener('focusout', e => { if (e.target.matches(selector)) close(); });
        root.addEventListener('keydown', e => {
            if (!e.target.matches(selector) || !isOpen()) return;
            if (e.key === 'ArrowDown' || e.key === 'ArrowUp') {
                e.preventDefault();
                active = (active + (e.key === 'ArrowDown' ? 1 : -1) + shown.length) % shown.length;
                paint();
            } else if (e.key === 'Enter' && active >= 0) {
                e.preventDefault();
                choose(active);
            } else if (e.key === 'Escape') {
                e.stopPropagation();
                close();
            }
        });
        list.addEventListener('mousedown', e => {
            e.preventDefault();
            const el = e.target.closest('.tg-combo-item');
            if (el) choose(Number(el.dataset.i));
        });
        window.addEventListener('resize', () => { if (isOpen()) place(); });
        document.addEventListener('scroll', () => { if (isOpen()) place(); }, true);
    };

    // One suggestion row for TG.pickList: number and right-side figure, route, then extra details.
    TG.pickOption = ({ no, date, right, from, to, details = [] }) =>
        `<div class="tg-pick-opt"><div class="tg-pick-opt-top"><span class="fw-semibold">${TG.esc(no)}</span>${date ? `<span class="text-muted small">${TG.esc(TG.formatDate(date))}</span>` : ''}<span class="ms-auto small fw-medium">${right || ''}</span></div>`
        + (from || to ? `<div class="small"><i class="bi bi-geo-alt text-muted me-1"></i>${TG.esc(from || '-')} <i class="bi bi-arrow-right mx-1 text-muted"></i> ${TG.esc(to || '-')}</div>` : '')
        + (details.filter(Boolean).length ? `<div class="small text-muted">${details.filter(Boolean).map(d => TG.esc(d)).join(' · ')}</div>` : '') + '</div>';

    // Picks documents from a long list: search, tick one or many suggestions, "Add selected"; picked rows show below with remove.
    // Enter on an exact document number adds it at once (barcode friendly).
    TG.pickList = function (host, cfg) {
        const key = cfg.key || 'id';
        const max = cfg.max || 50;
        let items = [], picked = [], ticked = new Set(), shown = [], active = -1, hint = cfg.noneText || 'Nothing to add.';
        const uid = 'pick_' + Math.random().toString(36).slice(2, 8);
        host.innerHTML = `<section class="tg-trip-sec tg-pick">
            <div class="tg-trip-sec-head"><span class="tg-circle tg-soft-${cfg.tone || 'primary'}"><i class="bi ${cfg.icon || 'bi-list-check'}"></i></span>
                <div><div class="fw-semibold">${TG.esc(cfg.title || 'Items')}</div><div class="small text-muted" data-pick-meta></div></div></div>
            <div class="tg-trip-sec-form"><div class="row g-2 align-items-end">
                <div class="col"><label for="${uid}" class="form-label small mb-1">${TG.esc(cfg.label || 'Search')}${cfg.optional ? '' : ' *'}</label>
                    <input id="${uid}" type="search" class="form-control" autocomplete="off" placeholder="${TG.esc(cfg.placeholder || 'Type to search…')}" data-validate-skip></div>
                <div class="col-auto"><button type="button" class="btn btn-primary" disabled><i class="bi bi-plus-lg me-1"></i>Add</button></div>
                <div class="col-12"><div class="form-text mt-0">Tick one or many and press Enter, or type a full number and press Enter.</div></div></div></div>
            <div class="tg-table-wrap"><table class="table tg-table align-middle mb-0"><thead><tr><th>No</th>${cfg.columns.map(c => `<th class="${c.cls || ''}">${TG.esc(c.title)}</th>`).join('')}<th></th></tr></thead><tbody></tbody></table></div>
            </section>`;
        const input = host.querySelector('input'), addBtn = host.querySelector('button'), body = host.querySelector('tbody'), sum = host.querySelector('[data-pick-meta]');
        const list = document.createElement('div');
        list.className = 'tg-combo-list tg-pick-list d-none';
        document.body.appendChild(list);
        const idOf = it => String(it[key]);
        const isPicked = it => picked.some(p => idOf(p) === idOf(it));

        const place = () => {
            const r = input.getBoundingClientRect(), below = window.innerHeight - r.bottom;
            list.style.left = r.left + 'px';
            list.style.width = r.width + 'px';
            if (below < 220 && r.top > below) { list.style.top = 'auto'; list.style.bottom = (window.innerHeight - r.top + 2) + 'px'; }
            else { list.style.bottom = 'auto'; list.style.top = (r.bottom + 2) + 'px'; }
        };
        const close = () => list.classList.add('d-none');
        const refreshButton = () => { addBtn.disabled = ticked.size === 0; addBtn.innerHTML = `<i class="bi bi-plus-lg me-1"></i>Add${ticked.size ? ` (${ticked.size})` : ''}`; };
        const paint = (keepActive) => {
            const q = input.value.trim().toLowerCase();
            const free = items.filter(it => !isPicked(it));
            shown = free.filter(it => !q || cfg.search(it).toLowerCase().includes(q)).slice(0, max);
            if (!keepActive) active = q && shown.length ? 0 : -1;
            active = Math.min(active, shown.length - 1);
            list.innerHTML = !free.length ? `<div class="tg-combo-empty">${TG.esc(hint)}</div>`
                : !shown.length ? '<div class="tg-combo-empty">No match</div>'
                : `<label class="tg-pick-item tg-pick-all"><input type="checkbox" class="form-check-input" data-pick-all ${shown.every(it => ticked.has(idOf(it))) ? 'checked' : ''}> Select all shown (${shown.length})</label>`
                  + shown.map((it, i) => `<label class="tg-pick-item${i === active ? ' active' : ''}"><input type="checkbox" class="form-check-input" data-pick="${TG.esc(idOf(it))}" ${ticked.has(idOf(it)) ? 'checked' : ''}><div class="tg-pick-body">${cfg.option(it)}</div></label>`).join('');
            place();
            list.classList.remove('d-none');
            list.querySelector('.tg-pick-item.active')?.scrollIntoView({ block: 'nearest' });
        };
        const showSum = () => {
            sum.textContent = picked.length ? (cfg.summary ? cfg.summary(picked) : `${picked.length} added`) : '0 added';
            if (cfg.onChange) cfg.onChange(picked);
        };
        const render = () => {
            body.innerHTML = picked.length
                ? picked.map((it, n) => `<tr><td class="text-muted">${n + 1}</td>${cfg.columns.map(c => `<td class="${c.cls || ''}">${c.render(it)}</td>`).join('')}
                    <td class="text-end"><button type="button" class="btn btn-light btn-sm text-danger" data-pick-remove="${TG.esc(idOf(it))}" aria-label="Remove"><i class="bi bi-x-lg"></i></button></td></tr>`).join('')
                : `<tr><td colspan="${cfg.columns.length + 2}" class="text-muted small p-3">${TG.esc(cfg.emptyText || 'Nothing added yet. Search above to add.')}</td></tr>`;
            showSum();
        };
        const add = list2 => {
            list2.forEach(it => { if (!isPicked(it)) picked.push(it); });
            ticked.clear();
            refreshButton();
            render();
        };

        input.addEventListener('focus', () => paint());
        input.addEventListener('input', () => paint());
        // Enter adds the ticked rows, else an exact number typed in, else the highlighted row.
        input.addEventListener('keydown', e => {
            if (e.key === 'Escape') { if (!list.classList.contains('d-none')) e.stopPropagation(); close(); return; }
            if (e.key === 'ArrowDown' || e.key === 'ArrowUp') {
                e.preventDefault();
                if (shown.length) active = (active + (e.key === 'ArrowDown' ? 1 : -1) + shown.length) % shown.length;
                paint(true);
                return;
            }
            if (e.key !== 'Enter') return;
            e.preventDefault();
            const q = input.value.trim().toLowerCase();
            const exact = q && items.find(it => !isPicked(it) && cfg.match && cfg.match(it).toLowerCase() === q);
            const chosen = ticked.size ? items.filter(it => ticked.has(idOf(it))) : exact ? [exact] : active >= 0 && shown[active] ? [shown[active]] : [];
            if (!chosen.length) return;
            add(chosen);
            input.value = '';
            if (items.every(isPicked)) close(); else paint();
        });
        input.addEventListener('blur', close);
        list.addEventListener('mousedown', e => e.preventDefault());
        list.addEventListener('change', e => {
            const t = e.target;
            if (t.matches('[data-pick-all]')) shown.forEach(it => t.checked ? ticked.add(idOf(it)) : ticked.delete(idOf(it)));
            else if (t.matches('[data-pick]')) t.checked ? ticked.add(t.dataset.pick) : ticked.delete(t.dataset.pick);
            refreshButton();
            paint(true);
        });
        addBtn.addEventListener('mousedown', e => e.preventDefault());
        addBtn.addEventListener('click', () => { add(items.filter(it => ticked.has(idOf(it)))); input.value = ''; close(); });
        body.addEventListener('click', e => {
            const b = e.target.closest('[data-pick-remove]');
            if (!b) return;
            picked = picked.filter(it => idOf(it) !== b.dataset.pickRemove);
            render();
        });
        window.addEventListener('resize', () => { if (!list.classList.contains('d-none')) place(); });
        document.addEventListener('scroll', () => { if (!list.classList.contains('d-none')) place(); }, true);

        render();
        return {
            setItems(next, noneText) { items = next || []; picked = []; ticked.clear(); hint = noneText || cfg.noneText || 'Nothing to add.'; input.value = ''; refreshButton(); render(); },
            picked: () => picked.slice(),
            refresh: showSum,
            clear() { picked = []; ticked.clear(); input.value = ''; refreshButton(); render(); }
        };
    };

    // working financial year (top bar chip): the user picks it, the server checks access on every entry
    const iso = d => new Date(d.getTime() - d.getTimezoneOffset() * 60000).toISOString().slice(0, 10);
    TG.workingYear = () => { try { return JSON.parse(localStorage.getItem('tg.fy')) || null; } catch { return null; } };
    TG.today = () => {
        const t = iso(new Date()), y = TG.workingYear();
        return y && (t < y.startDate || t > y.endDate) ? (t < y.startDate ? y.startDate : y.endDate) : t;
    };

    // date range button with calendar and quick ranges; keeps the two date inputs (hidden) as the values lists read
    TG.dateRange = function (fromInput, toInput) {
        const F = 'DD/MM/YYYY';
        const btn = document.createElement('button');
        btn.type = 'button';
        btn.className = 'btn btn-light tg-daterange';
        fromInput.before(btn);
        fromInput.classList.add('d-none');
        toInput.classList.add('d-none');
        const label = (a, b) => { btn.innerHTML = `<i class="bi bi-calendar3 me-2"></i><span>${a ? `${a.format(F)} - ${b.format(F)}` : 'All dates'}</span>`; };
        label();
        const fy = moment().month() >= 3 ? moment().month(3).startOf('month') : moment().subtract(1, 'year').month(3).startOf('month');
        const $btn = $(btn);
        $btn.daterangepicker({
            locale: { format: F, cancelLabel: 'Clear' },
            autoUpdateInput: false, showDropdowns: true, alwaysShowCalendars: true, opens: 'right',
            ranges: {
                'Today': [moment(), moment()],
                'Yesterday': [moment().subtract(1, 'day'), moment().subtract(1, 'day')],
                'Last 7 Days': [moment().subtract(6, 'day'), moment()],
                'Last 30 Days': [moment().subtract(29, 'day'), moment()],
                'This Month': [moment().startOf('month'), moment().endOf('month')],
                'Last Month': [moment().subtract(1, 'month').startOf('month'), moment().subtract(1, 'month').endOf('month')],
                'This Financial Year': [fy, moment()]
            }
        });
        const set = (a, b) => {
            fromInput.value = a ? a.format('YYYY-MM-DD') : '';
            toInput.value = b ? b.format('YYYY-MM-DD') : '';
            label(a, b);
            fromInput.dispatchEvent(new Event('change', { bubbles: true }));
        };
        const wy = TG.workingYear(), pastYear = wy && (moment().format('YYYY-MM-DD') < wy.startDate || moment().format('YYYY-MM-DD') > wy.endDate);
        const start = pastYear ? moment(wy.startDate) : moment().subtract(29, 'day'), end = pastYear ? moment(wy.endDate) : moment();
        $btn.data('daterangepicker').setStartDate(start);
        $btn.data('daterangepicker').setEndDate(end);
        fromInput.value = start.format('YYYY-MM-DD');
        toInput.value = end.format('YYYY-MM-DD');
        label(start, end);
        $btn.on('apply.daterangepicker', (e, p) => set(p.startDate, p.endDate));
        $btn.on('cancel.daterangepicker', () => set(null, null));
        return btn;
    };

    // single image picker with preview; the page reads getFile() and isRemoved() when saving
    TG.imageUpload = function (root, { accept = 'image/png,image/jpeg,image/webp', maxMb = 1, onChange, readOnly = false } = {}) {
        root.innerHTML =
            `<div class="tg-imgup"><img class="tg-imgup-img d-none" alt="Preview"><div class="tg-imgup-none"><i class="bi bi-image"></i><span>No image</span></div></div>` +
            `<input type="file" class="d-none" accept="${accept}">` +
            `<div class="d-flex gap-2 justify-content-end mt-2${readOnly ? ' d-none' : ''}"><button type="button" class="btn btn-light btn-sm" data-imgup-remove>Remove</button>` +
            `<button type="button" class="btn btn-primary btn-sm" data-imgup-pick><i class="bi bi-upload me-1"></i>Choose</button></div>`;
        const img = root.querySelector('img');
        const none = root.querySelector('.tg-imgup-none');
        const input = root.querySelector('input');
        let removed = false;
        const show = url => { img.classList.toggle('d-none', !url); none.classList.toggle('d-none', !!url); if (url) img.src = url; else img.removeAttribute('src'); };
        root.querySelector('[data-imgup-pick]').addEventListener('click', () => input.click());
        root.querySelector('[data-imgup-remove]').addEventListener('click', () => { input.value = ''; removed = true; show(null); onChange?.(); });
        input.addEventListener('change', () => {
            const file = input.files[0];
            if (!file) return;
            if (!accept.split(',').includes(file.type)) { window.showToast('Error', 'This file type is not allowed.', 'bg-danger'); input.value = ''; return; }
            if (file.size > maxMb * 1048576) { window.showToast('Error', `The file must be ${maxMb} MB or smaller.`, 'bg-danger'); input.value = ''; return; }
            removed = false;
            show(URL.createObjectURL(file));
            onChange?.();
        });
        return {
            setExisting(url) { removed = false; input.value = ''; show(url); },
            getFile: () => input.files[0] || null,
            isRemoved: () => removed && !input.files[0],
            reset() { removed = false; input.value = ''; show(null); }
        };
    };

    // form validation: a field is required when it has the required attribute or its label ends with *
    TG.validate = (function () {
        const SKIP = ['hidden', 'checkbox', 'radio', 'file', 'button', 'submit', 'reset'];
        const labelOf = el => (el.id && document.querySelector(`label[for="${el.id}"]`)) || null;
        const isRequired = el => el.required || el.dataset.required === 'true' || /\*\s*$/.test(labelOf(el)?.textContent || '');
        const visual = el => el._tgCombo ? el._tgCombo.input : el;
        const mark = (el, bad) => { el.classList.toggle('is-invalid', bad); visual(el).classList.toggle('is-invalid', bad); };
        const problem = el => {
            const v = (el.value || '').trim();
            if (v === '') return isRequired(el);
            if (el.type === 'email') return !/^[^\s@]+@[^\s@]+\.[^\s@]+$/.test(v);
            if (el.pattern) return !new RegExp(`^(?:${el.pattern})$`).test(v);
            if (el.type === 'number') return (el.min !== '' && Number(v) < Number(el.min)) || (el.max !== '' && Number(v) > Number(el.max));
            return false;
        };
        function check(form) {
            let first = null;
            form.querySelectorAll('input, select, textarea').forEach(el => {
                const skip = el.closest('[data-validate-skip]');
                if (skip && skip !== form && form.contains(skip)) return;
                if (el.disabled || SKIP.includes(el.type) || el.closest('.d-none') || (el.closest('.tg-combo') && !el._tgCombo)) return;
                const bad = problem(el);
                mark(el, bad);
                if (bad && !first) first = el;
            });
            if (first) visual(first).focus();
            return !first;
        }
        function stars(root = document) {
            root.querySelectorAll('label').forEach(l => {
                if (l.querySelector('.tg-req') || !/\*\s*$/.test(l.textContent)) return;
                const last = [...l.childNodes].reverse().find(n => n.nodeType === 3 && /\*\s*$/.test(n.textContent));
                if (!last) return;
                const span = document.createElement('span');
                span.className = 'tg-req';
                span.textContent = '*';
                last.textContent = last.textContent.replace(/\s*\*\s*$/, ' ');
                last.after(span);
            });
        }
        const clear = el => {
            const field = el._tgCombo ? el : (el.closest('.tg-combo')?.querySelector('select') || el);
            if (field.classList.contains('is-invalid') && !problem(field)) mark(field, false);
        };
        document.addEventListener('input', e => clear(e.target));
        document.addEventListener('change', e => clear(e.target));
        document.addEventListener('show.bs.modal', e => e.target.querySelectorAll('.is-invalid').forEach(el => el.classList.remove('is-invalid')));
        document.addEventListener('submit', e => {
            const form = e.target;
            if (form.matches && form.matches('form') && !form.hasAttribute('data-no-validate') && !check(form)) {
                e.preventDefault();
                e.stopImmediatePropagation();
            }
        }, true);
        let queued = false;
        new MutationObserver(() => { if (!queued) { queued = true; requestAnimationFrame(() => { queued = false; stars(); }); } })
            .observe(document.documentElement, { childList: true, subtree: true });
        document.addEventListener('DOMContentLoaded', () => stars());
        return { check, stars, clear: form => form.querySelectorAll('.is-invalid').forEach(el => el.classList.remove('is-invalid')) };
    })();

    document.addEventListener('DOMContentLoaded', () => TG.combo.auto());

    // logout (company and platform admin)
    document.addEventListener('click', async e => {
        const btn = e.target.closest('[data-tg-logout]');
        if (!btn) return;
        e.preventDefault();
        const admin = btn.dataset.tgLogout === 'admin';
        await TG.api(admin ? '/admin/api/logout' : '/api/auth/logout', { method: 'POST', body: {} });
        location.href = admin ? '/admin/login' : '/login';
    });

    // change own password (user menu)
    document.addEventListener('click', e => {
        if (!e.target.closest('[data-tg-change-password]')) return;
        e.preventDefault();
        const host = document.createElement('div');
        host.innerHTML = `<div class="modal fade" tabindex="-1" aria-labelledby="cp_title" aria-hidden="true"><div class="modal-dialog modal-dialog-centered">
            <form class="modal-content" novalidate>
                <div class="modal-header"><h5 class="modal-title" id="cp_title">Change password</h5><button type="button" class="btn-close" data-bs-dismiss="modal" aria-label="Close"></button></div>
                <div class="modal-body">
                    <div class="mb-2"><label for="cp_new" class="form-label">New password *</label><input id="cp_new" type="password" class="form-control" autocomplete="new-password" required>
                        <div class="form-text">At least 8 characters with a letter and a digit.</div></div>
                    <div><label for="cp_confirm" class="form-label">Confirm new password *</label><input id="cp_confirm" type="password" class="form-control" autocomplete="new-password" required></div>
                </div>
                <div class="modal-footer"><button type="button" class="btn btn-light" data-bs-dismiss="modal">Close</button><button type="submit" class="btn btn-primary">Change password</button></div>
            </form></div></div>`;
        document.body.appendChild(host);
        const el = host.firstElementChild, form = el.querySelector('form'), modal = new bootstrap.Modal(el);
        el.addEventListener('hidden.bs.modal', () => host.remove());
        TG.validate.stars(el);
        form.addEventListener('submit', async ev => {
            ev.preventDefault();
            const pwd = form.querySelector('#cp_new').value;
            if (!pwd) return;
            if (pwd !== form.querySelector('#cp_confirm').value) { showToast('Please check', 'The new passwords do not match.', 'bg-warning text-dark'); return; }
            await TG.busy(form.querySelector('[type=submit]'), async () => {
                if (TG.notify(await TG.api('/api/auth/change-password', { method: 'POST', body: { newPassword: pwd } }), 'Done')) modal.hide();
            });
        });
        modal.show();
    });
})(window, document, window.jQuery);
