// Underwriting Workbench — renders a run of Caldova Life's underwriting agent
// team from the /workbench/stream/{sessionId} Server-Sent Events: stages, the
// case plan, each agent step (streamed text, tools, citations), the systems
// lane, the human approval gate and the outcome. Re-initialises after Blazor
// enhanced navigation.
(function () {
    'use strict';

    const esc = s => String(s ?? '').replace(/[&<>"']/g, c => ({ '&': '&amp;', '<': '&lt;', '>': '&gt;', '"': '&quot;', "'": '&#39;' }[c]));
    const strip = (t, hold) => (typeof window.zcStripSourceMarkers === 'function' ? window.zcStripSourceMarkers(t, hold) : t);
    const md = (el, text) => (typeof window.zcRenderMarkdown === 'function' ? window.zcRenderMarkdown(el, text) : Promise.resolve(el.textContent = text));

    function init() {
        const root = document.getElementById('wb-root');
        if (!root || root.dataset.wired === '1') return;
        root.dataset.wired = '1';

        const feed = root.querySelector('#wb-feed');
        const detail = root.querySelector('#wb-detail');
        const runBtn = root.querySelector('#wb-run');
        const resetBtn = root.querySelector('#wb-reset');
        const offlineBox = root.querySelector('#wb-offline');
        const sysList = root.querySelector('#wb-syslist');
        const sysCount = root.querySelector('#wb-sys-count');
        const sysDistinct = root.querySelector('#wb-sys-distinct');
        const sysMcp = root.querySelector('#wb-sys-mcp');

        let selected = null;
        let running = false;
        let source = null;
        let lastIndex = -1;
        let sessionId = null;
        let gateCard = null;
        const steps = new Map();
        const systemsSeen = new Set();
        let mcpCalls = 0;
        let actions = 0;

        // ── Case selection ────────────────────────────────────────────────
        async function selectCase(caseNumber) {
            if (running) return;
            selected = caseNumber;
            root.querySelectorAll('.wb-case').forEach(b => b.classList.toggle('selected', b.dataset.case === caseNumber));
            runBtn.disabled = false;
            try {
                const res = await fetch('/api/cases/' + encodeURIComponent(caseNumber));
                const c = await res.json();
                detail.hidden = false;
                detail.innerHTML =
                    '<h3>' + esc(c.summary.icon) + ' ' + esc(c.life.name) + ', ' + esc(c.life.age) + '</h3>' +
                    '<div>' + esc(c.life.occupation) + ' · ' + esc(c.life.state) + ' · ' + esc(c.life.income) + '</div>' +
                    '<span class="k">Request</span>' + esc(c.summary.requestType) + ' — ' + esc(c.summary.channel) +
                    '<span class="k">Adviser</span>' + esc(c.adviser) +
                    '<span class="k">Covers</span><ul>' + c.covers.map(cv => '<li>' + esc(cv.cover) + ': <strong>' + esc(cv.amount) + '</strong>' + (cv.existing ? ' (now ' + esc(cv.existing) + ')' : '') + '</li>').join('') + '</ul>' +
                    (c.disclosures.length ? '<span class="k">Disclosures</span><ul>' + c.disclosures.map(d => '<li>' + esc(d.topic) + ': ' + esc(d.detail || d.answer) + '</li>').join('') + '</ul>' : '<span class="k">Disclosures</span>None') +
                    '<span class="k">Path through the systems</span>' + esc(c.flow) +
                    '<div class="wb-story">' + esc(c.story) + '</div>';
            } catch (e) {
                detail.hidden = false;
                detail.textContent = 'Could not load the case: ' + e.message;
            }
        }

        root.querySelectorAll('.wb-case').forEach(btn => btn.addEventListener('click', () => selectCase(btn.dataset.case)));
        const fromUrl = new URLSearchParams(window.location.search).get('case');
        if (fromUrl) selectCase(fromUrl);

        // ── Run ───────────────────────────────────────────────────────────
        runBtn.addEventListener('click', async () => {
            if (!selected || running) return;
            running = true;
            runBtn.disabled = true;
            runBtn.innerHTML = '<span class="spinner-dot"></span> The team is working…';
            resetRun();
            try {
                const res = await fetch('/workbench/start', {
                    method: 'POST', headers: { 'Content-Type': 'application/json' },
                    body: JSON.stringify({ caseNumber: selected, offline: !!(offlineBox && offlineBox.checked) })
                });
                const data = await res.json();
                if (!res.ok) throw new Error(data.error || ('HTTP ' + res.status));
                sessionId = data.sessionId;
                connect();
            } catch (e) {
                addInfo('Could not start the run: ' + e.message, 'mode');
                finish();
            }
        });

        function resetRun() {
            feed.innerHTML = '';
            steps.clear();
            gateCard = null;
            lastIndex = -1;
            systemsSeen.clear();
            mcpCalls = 0;
            actions = 0;
            sysList.innerHTML = '';
            updateCounters();
            root.querySelectorAll('.wb-stage').forEach(s => s.classList.remove('active', 'done', 'skipped'));
        }

        function finish() {
            running = false;
            runBtn.disabled = !selected;
            runBtn.innerHTML = '▶ Run the underwriting team again';
            resetBtn.hidden = false;
            if (source) { source.close(); source = null; }
        }

        function connect() {
            if (source) source.close();
            source = new EventSource('/workbench/stream/' + encodeURIComponent(sessionId) + '?from=' + (lastIndex + 1));
            const kinds = ['session', 'info', 'mode', 'stage', 'plan', 'step-start', 'step-reset', 'delta', 'step-done', 'system', 'gate', 'decision', 'outcome', 'error', 'done'];
            kinds.forEach(k => source.addEventListener(k, ev => {
                let msg;
                try { msg = JSON.parse(ev.data); } catch (_) { return; }
                if (msg.index <= lastIndex) return;
                lastIndex = msg.index;
                handle(msg.kind, msg.data || {});
            }));
            source.onerror = () => {
                if (!running) return;
                source.close();
                setTimeout(() => { if (running) connect(); }, 1200);
            };
        }

        // ── Event handling ────────────────────────────────────────────────
        function handle(kind, d) {
            switch (kind) {
                case 'session': return addInfo('Run started for ' + d.caseNumber + ' — ' + d.lifeInsured + ' (' + d.mode + ').');
                case 'info': return addInfo(d.text);
                case 'mode': return addInfo('Switched to offline: ' + d.reason, 'mode');
                case 'stage': return setStage(d.stage, d.status);
                case 'plan': return addPlan(d);
                case 'step-start': return startStep(d);
                case 'step-reset': return resetStep(d);
                case 'delta': return deltaStep(d);
                case 'step-done': return doneStep(d);
                case 'system': return addSystem(d);
                case 'gate': return addGate(d);
                case 'decision': return markDecision(d);
                case 'outcome': return addOutcome(d);
                case 'error': return addInfo('⚠️ ' + d.message, 'mode');
                case 'done': return finish();
            }
        }

        function append(el) {
            feed.appendChild(el);
            el.scrollIntoView({ behavior: 'smooth', block: 'nearest' });
        }

        function addInfo(text, cls) {
            const el = document.createElement('div');
            el.className = 'wb-info' + (cls ? ' ' + cls : '');
            el.textContent = text;
            append(el);
        }

        function setStage(stage, status) {
            const el = root.querySelector('.wb-stage[data-stage="' + stage + '"]');
            if (!el) return;
            el.classList.toggle('active', status === 'active');
            el.classList.toggle('done', status === 'done');
            if (stage === 'Decide' && status === 'done') {
                ['Evidence', 'Assess'].forEach(s => {
                    const x = root.querySelector('.wb-stage[data-stage="' + s + '"]');
                    if (x && !x.classList.contains('done')) x.classList.add('skipped');
                });
            }
        }

        function addPlan(d) {
            const el = document.createElement('div');
            el.className = 'uw-card wb-plan';
            const names = { evidence: '📎 Evan — evidence', medical: '🩺 Mira — medical', financial: '💼 Fiona — financial', reinsurance: '🌐 Rhys — reinsurance' };
            el.innerHTML =
                '<div class="wb-plan-head"><span class="wb-plan-route">🧭 Case plan: ' + (d.route === 'stp' ? '⚡ straight-through (STP)' : 'referral') + '</span>' +
                '<span class="uw-pill muted">priority ' + esc(d.priority) + '</span>' +
                '<span class="uw-pill info">approver: ' + esc(d.approver) + '</span>' +
                '<span class="uw-pill muted">' + esc(d.source) + '</span></div>' +
                (d.specialists && d.specialists.length ? '<div style="margin-top:.45rem;display:flex;gap:.4rem;flex-wrap:wrap">' + d.specialists.map(s => '<span class="uw-chip" style="--accent:#64748b">' + esc(names[s] || s) + '</span>').join('') + '</div>' : '') +
                (d.reasons && d.reasons.length ? '<ul>' + d.reasons.slice(0, 6).map(r => '<li>' + esc(r) + '</li>').join('') + '</ul>' : '') +
                (d.corrections && d.corrections.length ? '<ul>' + d.corrections.map(r => '<li class="corr">Guardrail: ' + esc(r) + '</li>').join('') + '</ul>' : '');
            append(el);
        }

        function startStep(d) {
            const card = document.createElement('div');
            card.className = 'uw-card wb-step';
            card.style.setProperty('--accent', d.accent);
            card.innerHTML =
                '<div class="wb-step-head"><span class="wb-step-icon">' + esc(d.icon) + '</span>' +
                '<div><div class="wb-step-title">' + esc(d.persona) + "'s agent — " + esc(d.title) + '</div>' +
                '<div class="wb-step-sub">' + esc(d.name) + ' · supports ' + esc(d.persona) + ', ' + esc(d.role) + ' · ' + esc(d.caseDate) + '</div></div>' +
                '<div class="wb-step-badges"><span class="spinner-dot"></span><span class="uw-pill ' + (d.mode === 'live' ? 'live' : 'offline') + '">' + (d.mode === 'live' ? 'Foundry' : 'offline') + '</span></div></div>' +
                '<div class="wb-step-body streaming"></div>' +
                '<div class="wb-step-foot" hidden></div>';

            // Two specialists running at once share a row.
            const running = [...steps.values()].filter(s => !s.done);
            if (running.length > 0) {
                const other = running[running.length - 1].card;
                let row = other.parentElement.classList.contains('wb-parallel') ? other.parentElement : null;
                if (!row) {
                    row = document.createElement('div');
                    row.className = 'wb-parallel';
                    other.replaceWith(row);
                    row.appendChild(other);
                }
                row.appendChild(card);
            } else {
                append(card);
            }
            steps.set(d.stepId, { card, text: '', done: false });
        }

        function resetStep(d) {
            const s = steps.get(d.stepId);
            if (!s || s.done) return;
            s.text = '';
            s.card.querySelector('.wb-step-body').textContent = '';
        }

        function deltaStep(d) {
            const s = steps.get(d.stepId);
            if (!s || s.done) return;
            s.text += d.text;
            const body = s.card.querySelector('.wb-step-body');
            body.textContent = strip(s.text, true);
            body.scrollTop = body.scrollHeight;
        }

        function doneStep(d) {
            const s = steps.get(d.stepId);
            if (!s) return;
            s.done = true;
            const body = s.card.querySelector('.wb-step-body');
            body.classList.remove('streaming');
            md(body, strip(d.text || s.text, false)).then(() => {
                body.querySelectorAll('a[href^="/letters/"]').forEach(a => a.target = '_blank');
            });
            const spinner = s.card.querySelector('.wb-step-badges .spinner-dot');
            if (spinner) spinner.remove();
            const foot = s.card.querySelector('.wb-step-foot');
            const tools = (d.tools || []);
            const cites = (d.citations || []).filter(c => c && (c.title || c.url));
            foot.hidden = false;
            foot.innerHTML =
                '<span>⏱ ' + (Math.round((d.durationMs || 0) / 100) / 10) + ' s</span>' +
                (tools.length ? '<span>Tools:</span>' + tools.map(t => '<span class="wb-tool ' + (t.kind === 'foundry' ? 'foundry' : '') + '">' + esc(t.name) + '</span>').join('') : '') +
                (cites.length ? '<span>Cited:</span>' + cites.slice(0, 6).map(c => c.url && /^https?:/i.test(c.url)
                    ? '<a class="wb-cite" href="' + esc(c.url) + '" target="_blank" rel="noopener">' + esc(c.title || c.url) + '</a>'
                    : '<span class="wb-cite">' + esc(c.title) + '</span>').join('') : '') +
                (d.input ? '<details><summary>Prompt sent to <code>' + esc(d.agentId) + '</code>' + (d.responseId ? ' · response ' + esc(d.responseId) : '') + '</summary><pre>' + esc(d.input) + '</pre></details>' : '');
        }

        function addSystem(d) {
            if (sysList.querySelector('.wb-info')) sysList.innerHTML = '';
            actions++;
            systemsSeen.add(d.system);
            if (/·|'s agent/.test(d.actor || '')) mcpCalls++;
            updateCounters();
            const li = document.createElement('li');
            li.className = 'wb-sys ' + (d.kind || 'read');
            li.innerHTML =
                '<span class="wb-sys-icon">' + esc(d.icon) + '</span>' +
                '<div><div class="wb-sys-name">' + esc(d.system) + ' · <span class="wb-sys-op">' + esc(d.operation) + '</span></div>' +
                '<div class="wb-sys-summary">' + esc(d.summary) + '</div>' +
                '<div class="wb-sys-actor">' + esc(d.time) + ' · ' + esc(d.actor) + '</div></div>';
            sysList.appendChild(li);
            sysList.scrollTop = sysList.scrollHeight;
        }

        function updateCounters() {
            sysCount.textContent = actions;
            sysDistinct.textContent = systemsSeen.size;
            sysMcp.textContent = mcpCalls;
        }

        function addGate(d) {
            const el = document.createElement('div');
            el.className = 'uw-card wb-gate';
            el.innerHTML =
                '<h3>👤 Approval needed — ' + esc(d.approver) + '</h3>' +
                '<p><strong>' + esc(d.outcome) + '</strong> · ' + esc(d.level) + ' authority: ' + esc(d.reason) + '.</p>' +
                '<table><thead><tr><th>Cover</th><th>Applied for</th><th>Offered</th><th>Terms</th></tr></thead><tbody>' +
                (d.covers || []).map(c => '<tr><td>' + esc(c.cover) + '</td><td>' + esc(c.requested) + '</td><td>' + esc(c.offered) + '</td><td>' + esc(c.terms) + (c.offered === '—' ? '' : ' · ' + esc((c.rateBasis || '').toLowerCase())) + '</td></tr>').join('') +
                '</tbody></table>' +
                (d.proposedPremium ? '<p>Premium: ' + esc(d.standardPremium) + ' at standard → <strong>' + esc(d.proposedPremium) + '</strong> a year (illustrative).</p>' : '') +
                '<ul>' + (d.reasons || []).map(r => '<li>' + esc(r) + '</li>').join('') + '</ul>' +
                '<p>You are acting as <strong>' + esc(d.approver) + '</strong>. Nothing is issued until you decide.</p>' +
                '<textarea placeholder="Note for the file (optional)"></textarea>' +
                '<div class="wb-gate-actions">' +
                '<button type="button" class="uw-btn uw-btn-solid" data-act="approve">✔ Approve the recommendation</button>' +
                '<button type="button" class="uw-btn uw-btn-ghost" data-act="return">↩ Return for review</button>' +
                '</div>';
            el.querySelectorAll('button[data-act]').forEach(b => b.addEventListener('click', async () => {
                el.querySelectorAll('button').forEach(x => x.disabled = true);
                const note = el.querySelector('textarea').value;
                try {
                    const res = await fetch('/workbench/' + encodeURIComponent(sessionId) + '/decision', {
                        method: 'POST', headers: { 'Content-Type': 'application/json' },
                        body: JSON.stringify({ action: b.dataset.act, note })
                    });
                    if (!res.ok) throw new Error((await res.json()).error || ('HTTP ' + res.status));
                } catch (e) {
                    el.querySelectorAll('button').forEach(x => x.disabled = false);
                    alert('Could not record the decision: ' + e.message);
                }
            }));
            gateCard = el;
            append(el);
        }

        function markDecision(d) {
            if (!gateCard) return;
            const approved = d.action === 'approved';
            gateCard.classList.add(approved ? 'decided' : 'returned');
            const actions = gateCard.querySelector('.wb-gate-actions');
            const note = gateCard.querySelector('textarea');
            if (note) note.remove();
            if (actions) actions.outerHTML = '<p><strong>' + (approved ? '✔ Approved' : '↩ Returned for review') + '</strong> by ' + esc(d.approver) + (d.note ? ' — "' + esc(d.note) + '"' : '') + '.</p>';
        }

        function addOutcome(d) {
            const el = document.createElement('div');
            el.className = 'uw-card wb-outcome ' + (d.kind || '');
            const m = d.metrics || {};
            el.innerHTML =
                '<span class="uw-pill ' + esc(d.kind) + '">Outcome</span>' +
                '<h3>' + esc(d.label) + '</h3>' +
                '<p>' + esc(d.summary) + (d.issue ? '<br/><small>' + esc(d.issue) + '</small>' : '') + '</p>' +
                (d.letters && d.letters.length ? '<div class="wb-letters">' + d.letters.map(l => '<a class="uw-btn uw-btn-outline" target="_blank" href="' + esc(l.url) + '">✉️ ' + esc(l.title) + '</a>').join('') + '</div>' : '') +
                '<div class="wb-metrics">' +
                metric(m.agentSteps, 'agent steps') + metric(m.systemsTouched, 'systems') + metric(m.systemActions, 'system actions') +
                metric(m.humanTouches, 'human touches') + metric(m.businessDays, 'business days (case)') + metric(m.elapsed, 'this run') +
                '</div>';
            append(el);
        }

        const metric = (v, l) => '<div class="wb-metric"><div class="v">' + esc(v) + '</div><div class="l">' + esc(l) + '</div></div>';
    }

    init();
    if (!window.__wbHook) {
        window.__wbHook = true;
        if (typeof Blazor !== 'undefined' && typeof Blazor.addEventListener === 'function') {
            Blazor.addEventListener('enhancedload', init);
        } else {
            document.addEventListener('enhancedload', init);
        }
        document.addEventListener('DOMContentLoaded', init);
    }
})();
