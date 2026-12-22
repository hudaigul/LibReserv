for (const form of document.querySelectorAll('.role-picker')) {
    const userType = form.querySelector('select[name="userTypeId"]');
    const choices = Array.from(form.querySelectorAll('input[type=checkbox]'));
    function checkRoles() {
        const typeChanged = !userType.selectedOptions[0]?.defaultSelected;
        const permissionsChanged = choices.some(box => box.checked !== box.defaultChecked);
        form.querySelector('button').disabled = !userType.value || !(typeChanged || permissionsChanged);
    }
    form.addEventListener('change', checkRoles);
    checkRoles();
}

for (const form of document.querySelectorAll('form[data-edit]')) {
    const field = form.querySelector('select, input:not([type="hidden"])');
    const original = field.dataset.original ?? field.value;
    const updateButton = form.querySelector('button');
    function checkChange() {
        updateButton.disabled = field.value.trim() === original || !field.value.trim();
    }
    field.addEventListener('input', checkChange);
    checkChange();
}

for (const form of document.querySelectorAll('form[data-confirm]')) {
    form.addEventListener('submit', event => {
        if (!window.confirm(form.dataset.confirm)) event.preventDefault();
    });
}

const seatTools = document.querySelector('#seat-tools');
if (seatTools) {
    const area = seatTools.querySelector('select');
    const number = seatTools.querySelector('#Number');
    const rows = document.querySelectorAll('[data-area][data-number]');
    function filterSeats(suggestNumber) {
        const taken = new Set();
        let count = 0;
        let inactive = 0;
        for (const row of rows) {
            row.hidden = !!area.value && row.dataset.area !== area.value;
            if (row.hidden) continue;
            if (row.dataset.active === "false") inactive++;
            else {
                count++;
                taken.add(Number(row.dataset.number));
            }
        }
        document.querySelector('#seat-count').textContent = count + ' aktif · ' + inactive + ' pasif koltuk';
        if (!number) return;
        number.disabled = !area.value;
        seatTools.querySelector('button').disabled = !area.value;
        if (suggestNumber && area.value) {
            let next = 1;
            while (taken.has(next)) next++;
            number.value = next <= 9999 ? next : '';
        }
    }
    area.addEventListener('change', () => filterSeats(true));
    filterSeats(!seatTools.querySelector('.field-validation-error'));
}
