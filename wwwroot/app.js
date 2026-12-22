const $ = selector => document.querySelector(selector);
const form = $('form'), dialog = $('dialog'), filter = $('#filter'), search = $('#search');
const sort = $('#sort');
let breeds = [], listings = [], ownerView = false;

const themeButton = $('#theme');
const systemDark = matchMedia('(prefers-color-scheme: dark)');
const root = document.documentElement;

function updateThemeButton() {
    const dark = root.style.colorScheme ? root.style.colorScheme === 'dark' : systemDark.matches;
    themeButton.setAttribute('aria-pressed', String(dark));
}

themeButton.onclick = () => {
    const theme = themeButton.getAttribute('aria-pressed') === 'true' ? 'light' : 'dark';
    root.style.colorScheme = theme;
    updateThemeButton();
    try { localStorage.setItem('theme', theme); } catch { /* Keep the choice for this page. */ }
};
systemDark.addEventListener('change', updateThemeButton);
updateThemeButton();

function element(parent, tag, content) {
    const child = document.createElement(tag);
    child.textContent = content;
    parent.append(child);
    return child;
}

function switchView(owners, breed = '') {
    ownerView = owners;
    $('#browse').setAttribute('aria-pressed', !owners);
    $('#owners').setAttribute('aria-pressed', owners);
    search.value = '';
    search.placeholder = owners ? 'Search by city, name or sex' : 'Search breeds';
    filter.replaceChildren(new Option(owners ? 'All breeds' : 'All groups', ''));
    if (owners) {
        for (const b of breeds) filter.add(new Option(b.name, b.id));
    } else {
        for (const group of new Set(breeds.map(b => b.group))) filter.add(new Option(group, group));
    }
    filter.value = breed;
    render();
}

function render() {
    const grid = $('#grid');
    grid.replaceChildren();
    const query = search.value.trim().toLowerCase();
    for (const b of breeds) {
        if (filter.value && filter.value !== (ownerView ? b.id : b.group)) continue;
        const matches = listings.filter(entry => entry.dog.breed === b.id);
        if (ownerView) {
            for (const {dog, id} of matches) {
                if (![dog.city, dog.name, dog.sex].some(s => s.toLowerCase().startsWith(query) ||
                    (s !== dog.sex && s.toLowerCase().includes(query)))) continue;
                const body = element(element(grid, 'article', ''), 'div', '');
                element(body, 'small', b.name);
                element(body, 'h2', dog.name);
                element(body, 'b', [dog.city, dog.sex, dog.age + ' years'].join(' · '));
                element(body, 'p', dog.notes);
                const contact = element(body, 'a', 'Email owner ↗');
                contact.className = 'link';
                contact.href = 'mailto:' + encodeURIComponent(dog.email).replace('%40', '@') +
                    '?subject=' + encodeURIComponent('Kindred Dogs inquiry about ' + dog.name);
                const remove = element(body, 'button', 'Remove listing');
                remove.className = 'remove';
                remove.onclick = () => removeListing(id);
            }
        } else if (b.name.toLowerCase().includes(query)) {
            const card = element(grid, 'article', '');
            const image = element(card, 'img', '');
            image.alt = b.name;
            image.loading = 'lazy';
            image.onerror = () => image.remove();
            image.src = 'https://images.dog.ceo/breeds/' + b.photo;
            const body = element(card, 'div', '');
            element(body, 'small', b.group.toUpperCase());
            element(body, 'h2', b.name);
            element(body, 'p', b.description);
            element(body, 'a', 'AKC breed guide ↗').href = 'https://www.akc.org/dog-breeds/' + b.id + '/';
            element(body, 'button', 'View owners (' + matches.length + ') →').onclick = () => {
                switchView(true, b.id);
                $('nav').scrollIntoView();
            };
        }
    }
    if (sort.value !== 'default') {
        const direction = sort.value === 'asc' ? 1 : -1;
        const name = card => card.querySelector('h2').textContent;
        const cards = [...grid.children];
        cards.sort((a, b) => direction * name(a).localeCompare(name(b), 'en', { sensitivity: 'base' }));
        grid.append(...cards);
    }
    const count = grid.childElementCount;
    $('#status').textContent = count ? count + (ownerView ? ' listing' : ' breed') + (count === 1 ? '' : 's')
        : ownerView ? 'No matching listings. Try another search or list your dog.' : 'No matching breeds.';
}

class RateLimitError extends Error {}

function checkResponse(response) {
    if (response.status === 429) {
        const seconds = response.headers.get('Retry-After');
        throw new RateLimitError(seconds ? `Too many requests. Try again in ${seconds} seconds.`
                                : 'Too many requests. Try again shortly.');
    }
    if (!response.ok) throw new Error();
}

async function removeListing(id) {
    const code = prompt('Enter your private removal code to delete this listing.');
    if (!code) return;
    try {
        const result = await fetch('/api/listings/' + id, {method:'DELETE', headers:{'X-Removal-Code':code.trim()}});
        checkResponse(result);
        listings = listings.filter(entry => entry.id !== id);
        render();
    } catch (error) {
        alert(error instanceof RateLimitError ? error.message : 'Could not remove this listing. Check your code and connection.');
    }
}

$('#close').onclick = () => dialog.close();
$('#add').onclick = () => {
    form.hidden = false;
    $('#receipt').hidden = true;
    $('#error').textContent = '';
    if (ownerView && filter.value) form.elements.breed.value = filter.value;
    dialog.showModal();
};
form.onsubmit = async event => {
    event.preventDefault();
    const dog = Object.fromEntries(new FormData(form));
    dog.age = Number(dog.age);
    dog.publishEmail = form.elements.publishEmail.checked;
    const button = form.querySelector('button');
    button.disabled = true;
    try {
        const result = await fetch('/api/listings', {
            method:'POST', headers:{'Content-Type':'application/json'}, body:JSON.stringify(dog)
        });
        checkResponse(result);
        const {listing, removalCode} = await result.json();
        listings.unshift(listing);
        $('code').textContent = removalCode;
        form.reset();
        form.hidden = true;
        $('#receipt').hidden = false;
        if (!dialog.open) dialog.showModal();
        switchView(true, dog.breed);
    } catch (error) {
        $('#error').textContent = error instanceof RateLimitError ? error.message : 'Could not publish. Check your details and connection.';
    } finally {
        button.disabled = false;
    }
};

async function load() {
    $('#add').disabled = true;
    try {
        [breeds, listings] = await Promise.all(['breeds','listings'].map(async path => {
            const response = await fetch('/api/' + path);
            checkResponse(response);
            return response.json();
        }));
        for (const b of breeds) form.elements.breed.add(new Option(b.name, b.id));
        $('#add').disabled = false;
        $('#owners').onclick = () => switchView(true);
        $('#browse').onclick = () => switchView(false);
        search.oninput = filter.onchange = sort.onchange = render;
        switchView(false);
    } catch (error) {
        $('#status').textContent = error instanceof RateLimitError ? error.message : 'Directory unavailable. Reload to try again.';
    }
}
load();
