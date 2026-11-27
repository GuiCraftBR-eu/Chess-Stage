'use strict';
const checkbox = document.getElementById('enabled');
const status = document.getElementById('status');
function render(enabled) {
  checkbox.checked = enabled;
  status.textContent = enabled ? 'Tablet view is on for event games.' : 'Tablet view is off.';
}
browser.storage.local.get({ tabletEnabled: true }).then(settings => render(settings.tabletEnabled !== false)).catch(() => {
  status.textContent = 'Could not load settings.';
});
checkbox.addEventListener('change', async () => {
  checkbox.disabled = true;
  try {
    await browser.storage.local.set({ tabletEnabled: checkbox.checked });
    render(checkbox.checked);
  } catch (_) {
    checkbox.checked = !checkbox.checked;
    status.textContent = 'Could not save settings.';
  } finally { checkbox.disabled = false; }
});
