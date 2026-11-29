// Native Chromium UI regression. HTTP responses are test fixtures, never Unity evidence.
'use strict';
const assert = require('node:assert/strict');
const { createHash } = require('node:crypto');
const fs = require('node:fs');
const { parseArgs } = require('node:util');
const { values } = parseArgs({ options: {
  html: { type: 'string' }, browser: { type: 'string' }, playwright: { type: 'string' },
} });
async function main() {
  const html = fs.readFileSync(values.html);
  const browser = await require(values.playwright).chromium.launch({ executablePath: values.browser,
    args: ['--no-sandbox', '--disable-dev-shm-usage'] });
  try {
    const page = await browser.newPage({ viewport: { width: 1007, height: 601 } });
    page.setDefaultTimeout(5000);
    const problems = [], mutations = [], conditionCalls = [];
    page.on('pageerror', error => problems.push(error.message));
    const revisions = { muehle: 4, aschestrasse: 19, aschengrenze: 2 };
    const shown = new Map();
    const layout = area => ({ area, revision: revisions[area], previewCondition: shown.get(area) || '', pieces: [], reserved: [], canUndo: false });
    const areas = Object.keys(revisions).map(key => ({ key, label: key, extent: 40, pieces: 0 }));
    let playing = false, held, started, rejectNext = false, failAreaOnce = false;
    let mapRace = false, heldMap, startedMap;
    const oldMapRequest = new Promise(resolve => { startedMap = resolve; });
    const mapInfo = stamp => ({ stamp, width: 1, height: 1, ppm: 1, u0: 0, v0: 0 });
    const mapImage = color => ({ contentType: "image/svg+xml",
      body: `<svg xmlns="http://www.w3.org/2000/svg" width="1" height="1"><rect width="1" height="1" fill="${color}"/></svg>` });
    const slowRequest = new Promise(resolve => { started = resolve; });
    await page.route('**/*', async route => {
      const req = route.request(), url = new URL(req.url());
      if (url.origin !== 'http://ashen-browser.test') return route.abort();
      if (url.pathname === '/') return route.fulfill({ contentType: 'text/html; charset=utf-8', body: html });
      const endpoint = url.pathname.replace('/api/x/', '');
      const data = req.postDataJSON() || {};
      if (req.method() === 'POST') mutations.push(endpoint);
      let json;
      switch (endpoint) {
        case 'state': json = { playing, areas, previewArea: 'muehle', liveArea: 'muehle' }; break;
        case 'catalog': json = { categories: [], entries: [], forest: [] }; break;
        case 'layout': json = layout(url.searchParams.get('area')); break;
        case 'preview':
          if (failAreaOnce) {
            failAreaOnce = false;
            return route.fulfill({ status: 503, json: { ok: false, error: 'Fixture area preview busy' } });
          }
          json = layout(data.area); break;
        case 'map/info': json = mapRace ? mapInfo('ruined-image') : null; break;
        case 'map/render': json = mapRace ? mapInfo('secured-image') : null; break;
        case 'map/image':
          if (url.searchParams.get('v') === 'ruined-image') { heldMap = route; startedMap(); return; }
          return route.fulfill(mapImage('blue'));
        case 'condition/preview':
          conditionCalls.push(data);
          if (data.key === 'Contested') { held = route; started(); return; }
          if (rejectNext) {
            rejectNext = false;
            shown.set(data.area, 'Ruined'); // Current Editor readback differs from the previous DOM value.
            return route.fulfill({ status: 503, json: { ok: false, error: 'Fixture projection failure' } });
          }
          shown.set(data.area, data.key);
          json = layout(data.area); break;
        default: problems.push('Unexpected route: ' + endpoint); return route.abort();
      }
      return route.fulfill({ contentType: 'application/json', body: JSON.stringify(json) });
    });
    await page.addInitScript(() => {
      localStorage.setItem('bau.helpSeen', '1'); localStorage.setItem('bau.noticeSeen', '1');
    });
    await page.goto('http://ashen-browser.test/?bau#t=fixture-only');
    const control = page.getByLabel('Gebietszustand im Editor');
    await control.waitFor({state: 'visible'});
    await page.waitForFunction(() => document.querySelector('#area').value === 'muehle' && !S.busy && S.rev === 4);
    await page.evaluate(() => {
      const field = document.querySelector('#condition'), change = field.onchange;
      field.onchange = event => (window.conditionCompletion = change.call(field, event));
    });
    for (const key of ['Ruined', 'Secured', '']) {
      await control.selectOption(key);
      await page.waitForFunction(() => !document.querySelector('#condition').disabled);
      assert.deepEqual(conditionCalls.at(-1), { area: 'muehle', revision: 4, key });
    }
    // An older image may finish after another condition is already visible in the same area.
    await control.selectOption('Ruined');
    await page.evaluate(() => window.conditionCompletion);
    mapRace = true;
    await page.evaluate(() => { window.staleMapLoad = loadMap(false); });
    await oldMapRequest;
    await control.selectOption('Secured');
    await page.evaluate(() => window.conditionCompletion);
    assert.equal(await page.evaluate(() => S.map.stamp), 'secured-image');
    await heldMap.fulfill(mapImage('red'));
    await page.evaluate(() => window.staleMapLoad);
    assert.equal(await page.evaluate(() => S.map.stamp), 'secured-image',
      'An older condition image must not replace the image for the current condition');
    mapRace = false;
    await control.selectOption('');
    await page.evaluate(() => window.conditionCompletion);
    rejectNext = true;
    const previewCount = mutations.filter(x => x === 'preview').length;
    await control.selectOption('Secured');
    await page.evaluate(() => window.conditionCompletion);
    assert.equal(await control.inputValue(), 'Ruined', 'The selector must show the condition read back after failure');
    assert.equal(mutations.filter(x => x === 'preview').length, previewCount, 'Reading the condition may not rebuild the scene');
    // A response for the old area arrives after previewing another area.
    await control.selectOption('Contested');
    await slowRequest;
    await page.locator('#area').selectOption('aschestrasse');
    await page.waitForFunction(() => S.layout.area === 'aschestrasse' && !S.busy);
    await held.fulfill({ json: layout('muehle') });
    await page.evaluate(() => window.conditionCompletion);
    await control.selectOption('Secured');
    await page.waitForFunction(() => !document.querySelector('#condition').disabled);
    assert.deepEqual(conditionCalls.at(-1), { area: 'aschestrasse', revision: 19, key: 'Secured' });
    failAreaOnce = true;
    await page.locator('#area').selectOption('muehle');
    await page.waitForFunction(() => S.layout.area === 'muehle' && !document.querySelector('#condition').disabled,
      null, {timeout: 7000});
    await control.selectOption('Ruined');
    await page.evaluate(() => window.conditionCompletion);
    assert.deepEqual(conditionCalls.at(-1), { area: 'muehle', revision: 4, key: 'Ruined' });
    await page.locator('#area').selectOption('aschengrenze');
    await control.waitFor({state:'hidden'});
    await page.locator('#area').selectOption('muehle');
    await control.waitFor({state:'visible'});
    playing = true;
    await control.waitFor({state:'hidden'});
    assert.deepEqual(problems, []);
    assert.deepEqual([...new Set(mutations)].sort(), ['condition/preview', 'map/render', 'preview']);
    console.log(JSON.stringify({ browser: browser.version(), htmlSha256: createHash('sha256').update(html).digest('hex'),
      transport: 'intercepted test responses', unityRuntimeVerified: false, passed: true, staleConditionImageRejected: true, conditionCalls }, null, 2));
  } finally {
    await browser.close();
  }
}
main().catch(error => { console.error(error); process.exitCode = 1; });
