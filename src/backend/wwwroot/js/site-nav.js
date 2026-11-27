// Header dropdowns (<details class="pnav-dd">) and the desk's action menus
// (<details class="d-menu">) behave like menus: only one open at a time, and
// they close on outside click, on Escape and when a link or action inside
// them is chosen. Also collapses the mobile menu after a link is chosen.
(function () {
    var MENUS = 'details.pnav-dd, details.d-menu';

    function closeAll(except) {
        document.querySelectorAll('details.pnav-dd[open], details.d-menu[open]').forEach(function (d) {
            if (d !== except) d.removeAttribute('open');
        });
    }

    document.addEventListener('click', function (e) {
        var link = e.target.closest && e.target.closest('.site-header a');
        var dd = e.target.closest && e.target.closest(MENUS);
        var action = e.target.closest && e.target.closest('.d-menu-body button, .d-menu-body a');
        if (action) {
            closeAll(null);
            return;
        }
        if (link) {
            closeAll(null);
            var toggle = document.getElementById('site-nav-toggle');
            if (toggle) toggle.checked = false;
            return;
        }
        closeAll(dd);
    });

    document.addEventListener('keydown', function (e) {
        if (e.key === 'Escape') closeAll(null);
    });

    document.addEventListener('toggle', function (e) {
        var d = e.target;
        if (d && d.matches && d.matches(MENUS) && d.open) closeAll(d);
    }, true);
})();
