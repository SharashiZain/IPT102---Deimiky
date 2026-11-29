(function () {
    function initializePasswordToggles() {
        var toggles = document.querySelectorAll('.password-toggle');
        Array.prototype.forEach.call(toggles, function (toggle) {
            toggle.addEventListener('click', function () {
                var input = document.getElementById(toggle.getAttribute('data-target'));
                if (!input) return;

                var isVisible = input.type === 'text';
                input.type = isVisible ? 'password' : 'text';
                toggle.querySelector('img').src = isVisible ? toggle.getAttribute('data-hidden-image') : toggle.getAttribute('data-visible-image');
                toggle.setAttribute('aria-label', isVisible ? 'Show password' : 'Hide password');
            });
        });
    }

    if (document.readyState === 'loading') {
        document.addEventListener('DOMContentLoaded', initializePasswordToggles);
    } else {
        initializePasswordToggles();
    }
}());
