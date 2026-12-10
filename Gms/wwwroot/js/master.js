// Config-driven master screen: server-paged list plus an add/edit modal. Configs live in js/pages/masters/.
(function () {
    'use strict';

    const $ = id => document.getElementById(id);
    const fid = name => 'm_f_' + name;

    function hintHtml(f) {
        return f.hint ? `<div class="form-text">${TG.esc(f.hint)}</div>` : '';
    }

    function fieldHtml(f) {
        if (f.html) return `<div class="col-12" data-field="${f.key || ''}">${f.html}</div>`;
        if (f.section) return `<div class="col-12" data-field="${f.key || ''}"><div class="tg-form-section-title mb-0 mt-2">${TG.esc(f.section)}</div></div>`;
        const id = fid(f.name);
        const col = `col-12 col-md-${f.col || 6}`;
        const num = f.numeric ? ' data-type="number"' : '';
        const req = f.required ? ' required' : '';
        const max = f.maxlength ? ` maxlength="${f.maxlength}"` : '';

        if (f.type === 'autocomplete') {
            return `<div class="${col}" data-field="${f.name}"><label for="${id}_text" class="form-label">${TG.esc(f.label)}${f.required ? ' *' : ''}</label>
                <input id="${id}_text" class="form-control" placeholder="${TG.esc(f.placeholder || 'Type to search…')}"${req}><input type="hidden" id="${id}" name="${f.name}" data-type="number">${hintHtml(f)}</div>`;
        }

        if (f.type === 'checkbox') {
            return `<div class="${col}" data-field="${f.name}"><div class="form-check form-switch pt-md-2">
                <input id="${id}" name="${f.name}" type="checkbox" class="form-check-input" role="switch">
                <label for="${id}" class="form-check-label">${TG.esc(f.label)}</label></div>${hintHtml(f)}</div>`;
        }

        let input;
        if (f.type === 'select') {
            input = `<select id="${id}" name="${f.name}" class="form-select"${num}${req}></select>`;
        } else if (f.type === 'textarea') {
            input = `<textarea id="${id}" name="${f.name}" class="form-control" rows="2"${max}></textarea>`;
        } else {
            const extra = (f.step ? ` step="${f.step}"` : '') + (f.min !== undefined ? ` min="${f.min}"` : '') +
                (f.placeholder ? ` placeholder="${TG.esc(f.placeholder)}"` : '') + (f.inputmode ? ` inputmode="${f.inputmode}"` : '');
            input = `<input id="${id}" name="${f.name}" type="${f.type || 'text'}" class="form-control${f.upper ? ' text-uppercase' : ''}"${num}${req}${max}${extra} autocomplete="off">`;
        }
        return `<div class="${col}" data-field="${f.name}"><label for="${id}" class="form-label">${TG.esc(f.label)}${f.required ? ' *' : ''}</label>${input}${hintHtml(f)}</div>`;
    }

    function optionLabel(f, o) {
        if (typeof f.optionLabel === 'function') return f.optionLabel(o);
        return o[f.optionLabel || 'name'];
    }

    TG.master = function (cfg) {
        const fields = cfg.fields;
        const host = $('m_modalHost');
        let editing = null;
        let loaded = false;

        host.innerHTML = `<div class="modal fade" id="m_modal" tabindex="-1" aria-labelledby="m_modalTitle" aria-hidden="true">
            <div class="modal-dialog modal-${cfg.modalSize || 'lg'} modal-dialog-centered modal-dialog-scrollable">
                <form class="modal-content" id="m_form" novalidate>
                    <div class="modal-header"><h5 class="modal-title" id="m_modalTitle"></h5>
                        <button type="button" class="btn-close" data-bs-dismiss="modal" aria-label="Close"></button></div>
                    <div class="modal-body"><fieldset id="m_fieldset"><div class="row g-3">${fields.map(fieldHtml).join('')}</div></fieldset></div>
                    <div class="modal-footer"><button type="button" class="btn btn-light" data-bs-dismiss="modal">Close</button>
                        <button id="m_save" type="submit" class="btn btn-primary">Save</button></div>
                </form></div></div>`;

        const form = $('m_form');
        const modal = new bootstrap.Modal($('m_modal'));
        const named = fields.filter(f => f.name);
        // { type: 'autocomplete', url, params, textField }: server search; textField is the row property holding the shown name.
        const searches = fields.filter(f => f.type === 'autocomplete')
            .map(f => ({ f, ac: TG.autoComplete(fid(f.name) + '_text', fid(f.name), f.url, { params: f.params }) }));

        const list = TG.list({
            container: '#m_list',
            url: cfg.apiUrl,
            searchInput: '#m_search',
            sortBy: cfg.sortBy,
            params: cfg.params,
            columns: cfg.columns,
            cardTitle: cfg.cardTitle,
            emptyText: cfg.emptyText,
            actions: r => (cfg.rowActions ? cfg.rowActions(r) : '') +
                `<button type="button" class="btn btn-light btn-sm" data-m-edit="${r.id}"><i class="bi ${cfg.canEdit ? 'bi-pencil' : 'bi-eye'}"></i> ${cfg.canEdit ? 'Edit' : 'View'}</button>`
        });

        async function loadOptions() {
            await Promise.all(named.filter(f => f.type === 'select').map(async f => {
                let items = f.options;
                if (f.optionsUrl) {
                    const result = await TG.api(f.optionsUrl);
                    items = ((f.optionsKey ? result.data?.[f.optionsKey] : result.data) || []).map(o => [o[f.optionValue || 'id'], optionLabel(f, o)]);
                }
                const blank = f.blank === false ? '' : `<option value="">${TG.esc(f.blank || 'Select…')}</option>`;
                $(fid(f.name)).innerHTML = blank + (items || []).map(([v, l]) => `<option value="${TG.esc(v)}">${TG.esc(l)}</option>`).join('');
                if (f.combo || f.optionsUrl || (items || []).length > 7) TG.combo($(fid(f.name)));
            }));
        }

        function applyVisibility() {
            const data = TG.readForm(form);
            fields.forEach(f => {
                if (!f.showIf) return;
                form.querySelector(`[data-field="${f.name || f.key}"]`).classList.toggle('d-none', !f.showIf(data));
            });
        }

        function applyLocks(data) {
            const locked = new Set(cfg.lockedFields ? cfg.lockedFields(data) : []);
            named.forEach(f => {
                $(fid(f.name)).disabled = locked.has(f.name);
                if (f.type === 'autocomplete') $(fid(f.name) + '_text').disabled = locked.has(f.name);
            });
        }

        form.addEventListener('input', applyVisibility);
        form.addEventListener('change', applyVisibility);

        async function open(id) {
            editing = id;
            await loadOptions();
            let data = Object.assign({ isActive: true }, cfg.defaults || {});
            if (id) {
                const result = await TG.api(`${cfg.apiUrl}/${id}`);
                if (!result.success) { TG.notify(result); return; }
                data = result.data;
            }
            const canSave = id ? cfg.canEdit : cfg.canAdd;
            $('m_modalTitle').textContent = `${id ? (canSave ? 'Edit' : 'View') : 'Add'} ${cfg.entity}`;
            TG.fillForm(form, data);
            searches.forEach(s => s.ac.set(data[s.f.name], data[s.f.textField]));
            applyVisibility();
            $('m_fieldset').disabled = !canSave;
            $('m_save').classList.toggle('d-none', !canSave);
            if (canSave) applyLocks(data);
            if (cfg.onOpen) cfg.onOpen(data, form);
            modal.show();
        }

        form.addEventListener('submit', async e => {
            e.preventDefault();
            const data = TG.readForm(form);
            fields.forEach(f => {
                if (f.name && f.showIf && !f.showIf(data)) data[f.name] = f.type === 'checkbox' ? false : (f.hiddenValue !== undefined ? f.hiddenValue : null);
                if (f.name && f.hiddenValue !== undefined && data[f.name] === null) data[f.name] = f.hiddenValue;
            });
            const problem = cfg.beforeSave ? cfg.beforeSave(data, editing) : null;
            if (problem) { showToast('Please check', problem, 'bg-warning text-dark'); return; }

            await TG.busy($('m_save'), async () => {
                const result = editing
                    ? await TG.api(`${cfg.apiUrl}/${editing}`, { method: 'PUT', body: data })
                    : await TG.api(cfg.apiUrl, { method: 'POST', body: data });
                if (TG.notify(result)) {
                    list.reload();
                    if (cfg.reopenAfterAdd && !editing && result.data) await open(result.data); else modal.hide();
                }
            });
        });

        $('m_list').addEventListener('click', e => {
            const btn = e.target.closest('[data-m-edit]');
            if (btn) open(Number(btn.dataset.mEdit));
        });

        const add = $('m_add');
        if (add) add.addEventListener('click', () => open(null));

        const wanted = Number(new URLSearchParams(location.search).get('open'));
        if (wanted) open(wanted);

        loaded = true;
        return { reload: () => list.reload(), open, list, isLoaded: () => loaded };
    };

    TG.yesNoBadge = (value, yes = 'Yes', no = 'No') =>
        value ? `<span class="tg-badge tg-soft-success">${yes}</span>` : `<span class="tg-badge tg-soft-danger">${no}</span>`;

    TG.statusBadge = active => TG.yesNoBadge(active, 'Active', 'Inactive');
})();
