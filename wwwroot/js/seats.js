(() => {
    const filters = document.querySelector('#seat-filters');
    if (!filters) return;

    const results = document.querySelector('#seat-results');
    const feedback = document.querySelector('#seat-feedback');
    let lookup;
    let submitting = false;

    function syncSelection() {
        const confirmation = results.querySelector('.seat-confirm');
        if (!confirmation) return;

        const selected = results.querySelector('input[name="seatId"]:checked');
        const label = results.querySelector('.seat-selection-label');
        label.textContent = selected
            ? `Koltuk ${selected.dataset.seatNumber} seçildi.`
            : 'Plandan bir koltuk seç.';
        confirmation.disabled = !selected || submitting;
    }

    function say(message) {
        feedback.textContent = message;
    }

    function reportError(xhr) {
        if (xhr.status === 401) {
            say('Oturum sona erdi. Yeniden giriş yapmak için sayfayı yenile.');
        } else if (xhr.status === 403) {
            say('Bu işlem için yetkin yok.');
        } else {
            say(xhr.responseJSON?.message || 'İşlem tamamlanamadı. Tekrar dene.');
        }
    }

    function showSeats() {
        lookup?.abort();
        results.replaceChildren();
        results.setAttribute('aria-busy', 'true');

        lookup = $.ajax({
            url: filters.dataset.resultsUrl,
            method: 'POST',
            data: $(filters).serialize(),
            dataType: 'html'
        }).done(html => {
            $(results).html(html);
            syncSelection();
        }).fail((xhr, status) => {
            if (status !== 'abort') reportError(xhr);
        }).always(() => {
            results.removeAttribute('aria-busy');
        });
    }

    filters.addEventListener('change', () => {
        if (!filters.checkValidity()) {
            lookup?.abort();
            results.replaceChildren();
            say('Rezervasyon aralığında geçerli bir tarih seç.');
            return;
        }
        say('');
        showSeats();
    });

    $(filters).on('submit', event => {
        event.preventDefault();
        say('');
        showSeats();
    });

    results.addEventListener('change', event => {
        if (event.target.matches('input[name="seatId"]')) syncSelection();
    });
    syncSelection();

    $(results).on('submit', '.reserve-form', function (event) {
        event.preventDefault();
        if (submitting || results.getAttribute('aria-busy') === 'true' ||
            !this.querySelector('input[name="seatId"]:checked')) return;

        submitting = true;
        syncSelection();
        $.ajax({
            url: this.action,
            method: 'POST',
            data: $(this).serialize(),
            dataType: 'json'
        }).done(data => {
            say(data.message);
            if (filters.checkValidity()) showSeats();
        }).fail(xhr => {
            reportError(xhr);
            if (xhr.status === 409 && filters.checkValidity()) showSeats();
        }).always(() => {
            submitting = false;
            syncSelection();
        });
    });
})();
