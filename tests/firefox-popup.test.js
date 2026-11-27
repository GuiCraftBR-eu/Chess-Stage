'use strict';
const assert = require('assert');
const fs = require('fs');
const vm = require('vm');

async function scenario(initial, failSave) {
  let handler;
  let saved;
  const checkbox = { checked: false, disabled: false, addEventListener: (_, f) => { handler = f; } };
  const status = { textContent: '' };
  const browser = { storage: { local: {
    get: async () => ({ tabletEnabled: initial }),
    set: async value => { if (failSave) throw new Error('test'); saved = value; }
  } } };
  const document = { getElementById: id => id === 'enabled' ? checkbox : status };
  vm.runInNewContext(fs.readFileSync('firefox/popup.js', 'utf8'), { browser, document });
  await new Promise(resolve => setImmediate(resolve));
  assert.strictEqual(checkbox.checked, initial);
  assert.match(status.textContent, initial ? /on/ : /off/);
  checkbox.checked = !initial;
  await handler();
  assert.strictEqual(checkbox.disabled, false);
  if (failSave) {
    assert.strictEqual(checkbox.checked, initial);
    assert.match(status.textContent, /Could not save/);
  } else {
    assert.strictEqual(saved.tabletEnabled, !initial);
    assert.match(status.textContent, initial ? /off/ : /on/);
  }
}

(async () => {
  await scenario(true, false);
  await scenario(false, false);
  await scenario(true, true);
  console.log('PASS Firefox popup enable, disable, and storage failure');
})().catch(error => { console.error(error); process.exitCode = 1; });
