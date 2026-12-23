const form = document.querySelector('.editor');
const gallery = form.querySelector('.photo-list');
const upload = form.elements.Uploads;
const statusText = form.querySelector('#photo-status');
const files = new Map();

// Rebuild the multipart file list after each move so its indexes match the hidden keys.
function syncGallery() {
    const transfer = new DataTransfer();
    const tiles = Array.from(gallery.children);
    tiles.forEach((tile, index) => {
        if (files.has(tile)) {
            tile.querySelector('input').value = 'new:' + transfer.files.length;
            transfer.items.add(files.get(tile));
        }
        tile.querySelector('img').alt = index ? 'Фото ' + (index + 1) : 'Обложка';
        tile.querySelector('[data-move="-1"]').disabled = index === 0;
        tile.querySelector('[data-move="1"]').disabled = index === tiles.length - 1;
    });
    upload.files = transfer.files;
    const bytes = Array.from(files.values()).reduce((sum, file) => sum + file.size, 0);
    const error = tiles.length > 12 ? 'Оставьте не более 12 фотографий.'
        : Array.from(files.values()).some(file => file.size > 8 * 1024 ** 2) ? 'Фотография больше 8 МБ.'
        : bytes > 24 * 1024 ** 2 ? 'Суммарный размер больше 24 МБ.' : '';
    upload.setCustomValidity(error);
    upload.required = !tiles.length;
    statusText.textContent = error || ('Фотографий ' + tiles.length + ' из 12');
}

function addControls(tile) {
    const actions = document.createElement('div');
    for (const [move, symbol, label] of [[-1, '←', 'Переместить раньше'], [1, '→', 'Переместить позже'], [0, '×', 'Убрать фото']]) {
        const button = document.createElement('button');
        button.type = 'button';
        button.dataset.move = move;
        button.textContent = symbol;
        button.setAttribute('aria-label', label);
        button.addEventListener('click', () => {
            if (!move) {
                if (files.delete(tile)) URL.revokeObjectURL(tile.querySelector('img').src);
                tile.remove();
            } else if (move < 0) {
                gallery.insertBefore(tile, tile.previousElementSibling);
            } else {
                gallery.insertBefore(tile.nextElementSibling, tile);
            }
            syncGallery();
            if (move) (button.disabled ? actions.querySelector('button:enabled') : button).focus();
            else upload.focus();
        });
        actions.append(button);
    }
    tile.append(actions);
}

gallery.querySelectorAll('.photo-tile').forEach(addControls);
upload.addEventListener('change', () => {
    for (const file of upload.files) {
        const tile = document.createElement('div');
        tile.className = 'photo-tile';
        const key = document.createElement('input');
        key.type = 'hidden';
        key.name = 'Order';
        const image = new Image();
        image.src = URL.createObjectURL(file);
        tile.append(key, image);
        files.set(tile, file);
        addControls(tile);
        gallery.append(tile);
    }
    syncGallery();
});
syncGallery();

const fields = form.querySelector('.stock-fields');
const addSize = form.querySelector('#add-size');
function syncSizes() {
    addSize.disabled = fields.children.length >= 32;
    const seen = new Set();
    for (const row of fields.children) {
        row.querySelector('button').disabled = fields.children.length === 1;
        const label = row.querySelector('[name="Labels"]');
        const size = label.value.trim().toUpperCase();
        label.setCustomValidity(seen.has(size) ? 'Этот размер уже добавлен.' : '');
        seen.add(size);
    }
}
fields.addEventListener('input', syncSizes);
fields.addEventListener('click', event => {
    if (!event.target.matches('.remove-size')) return;
    event.target.closest('.stock-field').remove();
    syncSizes();
});
addSize.addEventListener('click', () => {
    const row = fields.firstElementChild.cloneNode(true);
    row.querySelectorAll('input').forEach(input => input.value = '');
    fields.append(row);
    row.querySelector('input').focus();
    syncSizes();
});
syncSizes();

// Preview only. The server computes the authoritative price in decimal.
function updatePrice() {
    const price = form.elements.Price.valueAsNumber;
    const discount = form.elements.Discount.valueAsNumber;
    const amount = price * (100 - discount) / 100;
    form.querySelector('#sale-price').value = Number.isFinite(amount) && form.elements.Price.validity.valid
        && form.elements.Discount.validity.valid ? amount.toLocaleString('ru-RU') + ' ₽' : '—';
}
form.addEventListener('input', updatePrice);
updatePrice();

form.addEventListener('submit', async event => {
    event.preventDefault();
    const button = form.querySelector('[type=submit]');
    const alert = form.querySelector('#save-error');
    if (button.disabled) return;
    button.disabled = true;
    alert.hidden = true;
    try {
        const response = await fetch(form.action, {
            method: 'POST',
            body: new FormData(form),
            headers: { Accept: 'application/json' }
        });
        if (response.ok) {
            location.assign((await response.json()).destination);
            return;
        }
        alert.textContent = response.status === 422 ? (await response.json()).message
            : 'Не удалось сохранить товар. Проверьте доступ и размер файлов.';
    } catch {
        alert.textContent = 'Связь прервалась. Проверьте каталог перед повторным сохранением.';
    }
    alert.hidden = false;
    button.disabled = false;
});
