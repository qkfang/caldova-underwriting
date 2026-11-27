// Agent page "Try it on a case": streams one agent's reply from
// /agents/{key}/process into the engage tabs (narrative, references, prompt and
// tools, input, raw output). Re-initialises after Blazor enhanced navigation.
(function () {
    'use strict';

    function init() {
        const root = document.getElementById('ap-root');
        if (!root || root.dataset.wired === '1') return;
        root.dataset.wired = '1';

        const key = root.dataset.agent;
        const btn = root.querySelector('#ap-run');
        const caseSel = root.querySelector('#ap-case');
        const question = root.querySelector('#ap-question');
        const status = root.querySelector('#ap-status');
        const scope = root.querySelector('.engage-tabs-scope');
        const label = btn.textContent;

        const fromUrl = new URLSearchParams(window.location.search).get('case');
        if (fromUrl) caseSel.value = fromUrl;

        function setStatus(text, error) {
            status.hidden = !text;
            status.textContent = text || '';
            status.classList.toggle('error', !!error);
        }

        btn.addEventListener('click', async () => {
            btn.disabled = true;
            btn.textContent = 'Processing…';
            setStatus('Running the agent on ' + caseSel.value + '…');
            const narrative = scope.querySelector('.engage-narrative-body');
            if (narrative) narrative.textContent = '';
            try {
                await window.zcAgentStream({
                    url: '/agents/' + encodeURIComponent(key) + '/process',
                    body: { caseNumber: caseSel.value, question: question.value },
                    onDelta: (_chunk, full) => window.engageTabsStreamNarrative && window.engageTabsStreamNarrative(scope, full),
                    onError: msg => setStatus('Model unavailable: ' + msg + ' — showing the result built from the case\'s records.', true),
                    onDone: env => {
                        window.engageTabsRender && window.engageTabsRender(scope, env);
                        if (env && env.mode === 'live') setStatus('Run complete on Microsoft Foundry.' + (env.note ? ' ' + env.note : ''));
                        else setStatus(env && env.note ? env.note : 'Result built from the case\'s records.', false);
                    }
                });
            } catch (e) {
                setStatus('Could not run the agent: ' + e.message, true);
            } finally {
                btn.disabled = false;
                btn.textContent = label;
            }
        });
    }

    init();
    if (!window.__apHook) {
        window.__apHook = true;
        if (typeof Blazor !== 'undefined' && typeof Blazor.addEventListener === 'function') {
            Blazor.addEventListener('enhancedload', init);
        } else {
            document.addEventListener('enhancedload', init);
        }
        document.addEventListener('DOMContentLoaded', init);
    }
})();
