// NotesApp site scripts
(function () {
    "use strict";

    // Auto-dismiss success alerts after 4 seconds
    window.setTimeout(function () {
        document.querySelectorAll(".alert.auto-dismiss").forEach(function (el) {
            if (window.bootstrap && bootstrap.Alert) {
                bootstrap.Alert.getOrCreateInstance(el).close();
            }
        });
    }, 4000);

    // Confirmation for destructive forms (class="js-confirm" data-confirm="...")
    document.addEventListener("submit", function (e) {
        var form = e.target;
        if (form.classList && form.classList.contains("js-confirm")) {
            var message = form.getAttribute("data-confirm") || "Are you sure?";
            if (!window.confirm(message)) {
                e.preventDefault();
            }
        }
    });
})();
