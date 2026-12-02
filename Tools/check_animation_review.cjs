// Data and gallery initialization checks without a browser or external packages.
const fs = require('node:fs');
const path = require('node:path');
const vm = require('node:vm');
const assert = require('node:assert/strict');
const folder = path.resolve(__dirname, '../Documentation/AnimationReview');
const data = JSON.parse(fs.readFileSync(path.join(folder, 'inventory.json'), 'utf8'));
assert.equal(data.units.length, 109);
let frames = 0;
for (const unit of data.units) {
  for (const effect of unit.effects) {
    assert.equal(effect.unresolved, 0, effect.name);
    for (const frame of effect.frames) {
      const png = fs.readFileSync(path.resolve(folder, frame.image));
      const width = png.readUInt32BE(16), height = png.readUInt32BE(20);
      assert(frame.width > 0 && frame.height > 0);
      assert(frame.x >= 0 && frame.y >= 0);
      assert(frame.x + frame.width <= width && frame.y + frame.height <= height, effect.name);
      frames++;
    }
  }
}
const html = fs.readFileSync(path.join(folder, 'index.html'), 'utf8');
const script = html.match(/<script>([\s\S]*?)<\/script>/)[1];
let draws = 0;
const context = new Proxy({}, {get: (_, key) => key === 'drawImage' ? () => draws++ : () => {}, set: () => true});
class Element {
  constructor() { this.children = []; this.style = {}; this.value = ''; this.checked = false; }
  append(...nodes) { this.children.push(...nodes); if (!this.value && this.children[0]?.value !== undefined) this.value = this.children[0].value; }
  replaceChildren(...nodes) { this.children = []; this.value = ''; this.append(...nodes); }
  addEventListener() {}
  setAttribute() {}
  getContext() { return context; }
}
const elements = new Map();
const get = id => { if (!elements.has(id)) elements.set(id, new Element()); return elements.get(id); };
get('speed').value = '1'; get('mode').value = 'aligned';
const sandbox = vm.createContext({
  document: {getElementById: get, createElement: () => new Element()},
  performance: {now: () => 0}, requestAnimationFrame: () => {},
  Option: function (text, value) { this.text = text; this.value = String(value); },
  Image: class { constructor() { this.complete = true; this.naturalWidth = 1; } },
});
vm.runInContext(script, sandbox);
assert.equal(get('units').children.length, 109, 'initial roster');
assert(!get('notice').textContent.startsWith('페이지 초기화 실패'), get('notice').textContent);
get('pilots').checked = true;
vm.runInContext('filter()', sandbox);
assert.equal(get('units').children.length, 6);
get('units').value = 'cloyster';
vm.runInContext('selectUnit()', sandbox);
assert.equal(get('effect').children.length, 2, 'flight and impact');
assert.equal(get('cards').children.length, 10);
draws = 0;
vm.runInContext('elapsed = .5; views.forEach(draw)', sandbox);
assert.equal(draws, 10, 'candidate cards must draw bodies only');
vm.runInContext('renderEffectPanel()', sandbox);
assert.equal(draws, 11, 'effect must draw once in the separate panel');
get('timeline').value = '0.6';
vm.runInContext('paused=true; scrubbing=true; views.forEach(draw);renderEffectPanel()', sandbox);
assert.equal(vm.runInContext('sampleTime()', sandbox), 0.6);
console.log(`PASS: ${frames} effect frame references in bounds; gallery initializes; 6 pilots; body-only cards; one separate VFX panel; timeline scrubs.`);
