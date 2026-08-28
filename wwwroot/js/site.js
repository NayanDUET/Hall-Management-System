// ==========================================================================
// Smart Hall Management System — small progressive enhancements.
// Everything here is optional; the app works without JavaScript.
// ==========================================================================

(function () {
    'use strict';

    document.addEventListener('DOMContentLoaded', function () {

        // Auto-dismiss flash messages so they do not pile up on long pages.
        document.querySelectorAll('.alert-dismissible.fade.show').forEach(function (alert) {
            if (alert.classList.contains('alert-warning') || alert.classList.contains('alert-danger')) {
                return; // Warnings and errors stay until the user closes them.
            }

            window.setTimeout(function () {
                if (window.bootstrap && window.bootstrap.Alert) {
                    window.bootstrap.Alert.getOrCreateInstance(alert).close();
                }
            }, 6000);
        });

        // Confirm destructive or irreversible actions.
        // Any element with data-confirm="..." gets a browser confirmation first.
        document.querySelectorAll('[data-confirm]').forEach(function (el) {
            el.addEventListener('click', function (event) {
                if (!window.confirm(el.getAttribute('data-confirm'))) {
                    event.preventDefault();
                    event.stopPropagation();
                }
            });
        });

        // Filter bars submit on change, so there is no separate Apply button to hunt for.
        document.querySelectorAll('form[data-autosubmit] select, form[data-autosubmit] input[type="checkbox"]')
            .forEach(function (control) {
                control.addEventListener('change', function () {
                    control.form.submit();
                });
            });

        // Room capacity and room type describe the same thing; keep them in step.
        var capacity = document.querySelector('#Capacity');
        var roomType = document.querySelector('#RoomType');

        if (capacity && roomType) {
            capacity.addEventListener('change', function () {
                var beds = parseInt(capacity.value, 10);
                var match = Array.prototype.find.call(roomType.options, function (option) {
                    return parseInt(option.value, 10) === beds;
                });

                if (match) {
                    roomType.value = match.value;
                }
            });

            roomType.addEventListener('change', function () {
                var beds = parseInt(roomType.value, 10);
                if (!isNaN(beds) && beds > 0) {
                    capacity.value = beds;
                }
            });
        }

        // Enable Bootstrap tooltips wherever they are declared.
        if (window.bootstrap && window.bootstrap.Tooltip) {
            document.querySelectorAll('[data-bs-toggle="tooltip"]').forEach(function (el) {
                new window.bootstrap.Tooltip(el);
            });
        }
    });
})();
