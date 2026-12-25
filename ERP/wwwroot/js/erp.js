// Dropdown menus: only one open at a time; close on an outside click or Escape.
const menus = [...document.querySelectorAll('details.menu')];
document.addEventListener('click', e => menus.forEach(m => { if (!m.contains(e.target)) m.open = false; }));
document.addEventListener('keydown', e => {
  if (e.key !== 'Escape') return;
  menus.filter(m => m.open).forEach(m => { m.open = false; m.querySelector('summary').focus(); });
});

// The page list is a dropdown on small screens and always open on large ones.
const pages = document.querySelector('details.pages');
if (pages) {
  const wide = matchMedia('(min-width: 860px)');
  const fit = () => { pages.open = wide.matches; };
  wide.addEventListener('change', fit); fit();
}

// Filter dropdowns above each list.
document.querySelectorAll('[data-list]').forEach(list => {
  const filters = [...list.querySelectorAll('[data-filter]')];
  const rows = [...list.querySelectorAll('tbody tr')];
  const empty = list.querySelector('.empty');
  const update = () => {
    rows.forEach(r => { r.hidden = filters.some(f => f.value && r.getAttribute('data-' + f.dataset.filter) !== f.value); });
    if (empty) empty.hidden = rows.some(r => !r.hidden);
  };
  filters.forEach(f => f.addEventListener('change', update));
  update();
});

// Choosing a request or an order fills in the quantity that is left.
const quantity = document.querySelector('input[name="qty"]');
document.querySelectorAll('select').forEach(s => s.addEventListener('change', () => {
  const left = s.selectedOptions[0]?.dataset.qty;
  if (left && quantity) quantity.value = left;
}));

// Prevent a double click from saving twice.
document.querySelectorAll('form').forEach(f => f.addEventListener('submit', () =>
  setTimeout(() => f.querySelectorAll('button').forEach(b => { b.disabled = true; }))));
