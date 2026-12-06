/* =====================================================================================
   Themes (incl. fun ones), Settings page, topology layouts, compact access points
   ===================================================================================== */

/* ---------- themes ---------- */
// css: page colours (CSS variables). svg: drawing colours. emoji: device icons replaced by an emoji. mascots: canvas decoration.
const THEMES = {
  midnight: { name: 'Midnight', note: 'The default – calm dark blue-grey', css: {}, svg: {} },
  daylight: { name: 'Daylight', note: 'Light and professional', css: { '--bg': '#f3f5f8', '--panel': '#ffffff', '--panel2': '#eef1f5', '--panel3': '#e4e9ef', '--border': '#d5dce4', '--border2': '#c2ccd7', '--text': '#1d2733', '--muted': '#5c6b7a', '--dim': '#8794a2', '--accent': '#1f8f83', '--accent2': '#17736a', '--grid': '#d9dfe6' },
    svg: { node: '#ffffff', nodeStroke: '#b7c2ce', text: '#1d2733', sub: '#56677a', sub2: '#7a8898', canvas: '#f3f5f8', pl: '#33414f', plStroke: '#f3f5f8', fw: '#fde8ec', router: '#efe9fb', ap: '#e6f1fc', root: '#fff3d6', blockedNode: '#fde9e7' } },
  nord: { name: 'Nord', note: 'Cool arctic blues', css: { '--bg': '#2e3440', '--panel': '#3b4252', '--panel2': '#434c5e', '--panel3': '#4c566a', '--border': '#4c566a', '--border2': '#5e6a80', '--text': '#eceff4', '--muted': '#a9b3c4', '--dim': '#7b879b', '--accent': '#88c0d0', '--accent2': '#5e9fb2', '--grid': '#3b4252' },
    svg: { node: '#3b4252', nodeStroke: '#5e6a80', text: '#eceff4', sub: '#c3cad6', sub2: '#a9b3c4', canvas: '#2e3440', plStroke: '#2e3440' } },
  alien: { name: 'Alien invasion', fun: true, note: 'Neon green on deep space purple', css: { '--bg': '#0b0618', '--panel': '#150c2b', '--panel2': '#1d1238', '--panel3': '#271a48', '--border': '#33215c', '--border2': '#4a3283', '--text': '#e9ffe2', '--muted': '#a6d99a', '--dim': '#7aa86f', '--accent': '#39ff14', '--accent2': '#2bc40f', '--grid': '#22134a' },
    svg: { node: '#170d33', nodeStroke: '#4a3283', text: '#e9ffe2', sub: '#9df58a', sub2: '#7aa86f', canvas: '#0b0618', plStroke: '#0b0618', pl: '#c8ffb8' },
    emoji: { switch: '👾', router: '🛸', firewall: '👽', ap: '📡' }, mascots: ['👽', '🛸', '🪐', '✨', '🌌'], flyer: '🛸' },
  jungle: { name: 'Jungle', fun: true, note: 'Monkeys, parrots and mango', css: { '--bg': '#0c1d12', '--panel': '#11291a', '--panel2': '#173421', '--panel3': '#1e412a', '--border': '#285536', '--border2': '#356c46', '--text': '#f1f7e8', '--muted': '#b7cf9f', '--dim': '#86a072', '--accent': '#ffb703', '--accent2': '#e09a00', '--grid': '#163019' },
    svg: { node: '#132c1c', nodeStroke: '#356c46', text: '#f1f7e8', sub: '#cfe3b5', sub2: '#9db786', canvas: '#0c1d12', plStroke: '#0c1d12', pl: '#ffe8a8' },
    emoji: { switch: '🐢', router: '🦉', firewall: '🦍', ap: '🦜' }, mascots: ['🐒', '🦜', '🌴', '🐍', '🍌'], flyer: '🦜' },
  ocean: { name: 'Deep ocean', fun: true, note: 'Octopus, whales and coral', css: { '--bg': '#031b2e', '--panel': '#06263f', '--panel2': '#0a3150', '--panel3': '#0e3c61', '--border': '#13507d', '--border2': '#1b6699', '--text': '#e2f7ff', '--muted': '#9fd2ea', '--dim': '#6a9db6', '--accent': '#00e5ff', '--accent2': '#00b8cc', '--grid': '#062b47' },
    svg: { node: '#062a45', nodeStroke: '#1b6699', text: '#e2f7ff', sub: '#a9dcf2', sub2: '#7fb3cc', canvas: '#031b2e', plStroke: '#031b2e', pl: '#ffd2c8' },
    emoji: { switch: '🐙', router: '🐳', firewall: '🦈', ap: '🐠' }, mascots: ['🐙', '🐠', '🐳', '🫧', '🐚'], flyer: '🐋' },
  unicorn: { name: 'Unicorn disco', fun: true, note: 'Pink, lilac and rainbows', css: { '--bg': '#231029', '--panel': '#2f1638', '--panel2': '#3a1c46', '--panel3': '#472355', '--border': '#5a2d6b', '--border2': '#74398a', '--text': '#fff0fb', '--muted': '#f0b8e6', '--dim': '#c08ab5', '--accent': '#ff7ad9', '--accent2': '#e05bbd', '--grid': '#33183d' },
    svg: { node: '#311739', nodeStroke: '#74398a', text: '#fff0fb', sub: '#ffc4ee', sub2: '#d39ac7', canvas: '#231029', plStroke: '#231029', pl: '#ffe0f6' },
    emoji: { switch: '🦄', router: '🌈', firewall: '🐉', ap: '🧚' }, mascots: ['🦄', '🌈', '✨', '🍭', '💖'], flyer: '🦄' },
  spacecats: { name: 'Space cats', fun: true, note: 'Cats in rockets, obviously', css: { '--bg': '#0f1030', '--panel': '#17184a', '--panel2': '#1e2058', '--panel3': '#272a6b', '--border': '#33378a', '--border2': '#4146a6', '--text': '#fff8e1', '--muted': '#ffd98a', '--dim': '#c4a866', '--accent': '#ffcc00', '--accent2': '#e0b000', '--grid': '#1a1c50' },
    svg: { node: '#181a4d', nodeStroke: '#4146a6', text: '#fff8e1', sub: '#ffe3a3', sub2: '#cdb57a', canvas: '#0f1030', plStroke: '#0f1030', pl: '#fff1c2' },
    emoji: { switch: '🐱', router: '🚀', firewall: '🐯', ap: '🛰️' }, mascots: ['🐱', '🚀', '🌙', '⭐', '🪐'], flyer: '🚀' },
  retro: { name: 'Retro terminal', fun: true, note: 'Green phosphor, 1983', css: { '--bg': '#020a02', '--panel': '#051205', '--panel2': '#081a08', '--panel3': '#0c240c', '--border': '#134d13', '--border2': '#1d6b1d', '--text': '#5dff5d', '--muted': '#3fbf3f', '--dim': '#2a8a2a', '--accent': '#5dff5d', '--accent2': '#2fd12f', '--amber': '#ffb000', '--sans': 'ui-monospace, Consolas, monospace', '--grid': '#0b200b' },
    svg: { node: '#041004', nodeStroke: '#1d6b1d', text: '#7dff7d', sub: '#3fbf3f', sub2: '#2a8a2a', canvas: '#020a02', plStroke: '#020a02', pl: '#5dff5d', font: 'Consolas,ui-monospace,monospace' },
    mascots: ['▓', '░', '▒'], flyer: '👾' },
};
const SVGDEF = { node: '#1b242e', nodeStroke: '#36475a', text: '#e6edf3', sub: '#8a9aab', sub2: '#6f8193', canvas: '#0e1318', pl: '#b9c6d3', plStroke: '#0e1318', fw: '#3a1f26', router: '#2a2440', ap: '#16283a', root: '#3a3015', blockedNode: '#2c1d1f', font: '"Segoe UI",system-ui,Arial,sans-serif' };
const curTheme = () => THEMES[setting('theme', 'midnight')] || THEMES.midnight;
const TH = () => ({ ...SVGDEF, ...curTheme().svg });
function applyTheme() {
  const t = curTheme(); const root = document.documentElement;
  for (const k of ['--bg', '--panel', '--panel2', '--panel3', '--border', '--border2', '--text', '--muted', '--dim', '--accent', '--accent2', '--amber', '--sans', '--grid']) root.style.removeProperty(k);
  for (const [k, v] of Object.entries(t.css)) root.style.setProperty(k, v);
  document.body.dataset.theme = setting('theme', 'midnight');
  // canvas decoration for the fun themes: a faint repeating pattern of the theme's mascots
  if (t.mascots && setting('mascots', true)) {
    const m = t.mascots; const cells = [[30, 40], [120, 95], [70, 160], [175, 30], [200, 150]];
    const svg = `<svg xmlns="http://www.w3.org/2000/svg" width="240" height="200"><g opacity="0.09" font-size="22">${cells.map(([x, y], i) => `<text x="${x}" y="${y}">${m[i % m.length]}</text>`).join('')}</g></svg>`;
    root.style.setProperty('--mascots', `url("data:image/svg+xml;charset=utf-8,${encodeURIComponent(svg)}")`);
  } else root.style.setProperty('--mascots', 'none');
  startFlyer();
}
let flyerTimer = null;
function startFlyer() {
  clearInterval(flyerTimer); $('#flyer')?.remove();
  const t = curTheme(); if (!t.flyer || !setting('animations', true)) return;
  const fly = () => {
    if (ui.tab !== 'topology' || document.hidden) return;
    const cw = $('#cw'); if (!cw) return;
    const el = document.createElement('div'); el.id = 'flyer'; el.textContent = t.flyer;
    el.style.top = (15 + Math.random() * 60) + '%';
    cw.appendChild(el); setTimeout(() => el.remove(), 9000);
  };
  setTimeout(fly, 2500); flyerTimer = setInterval(fly, 45000);
}

/* ---------- Settings page ---------- */
function renderSettings(pg) {
  $('#btnSettings')?.classList.add('on');
  const st = APP ? appSettings() : (P.settings ||= {});
  const sel = (id, opts, cur) => `<select id="${id}">${opts.map(([v, l]) => `<option value="${v}" ${String(v) === String(cur) ? 'selected' : ''}>${esc(l)}</option>`).join('')}</select>`;
  const chk = (id, on, label, hint) => `<label class="chk setrow"><input type="checkbox" id="${id}" ${on ? 'checked' : ''}><span>${label}${hint ? `<div class="muted" style="font-size:11.5px">${hint}</div>` : ''}</span></label>`;
  const po = APP ? pingOpts() : null;
  const themeCard = ([k, t]) => { const c = { ...SVGDEF, ...t.svg }; const css = { '--accent': '#3fb6a8', ...t.css };
    return `<button class="theme-card ${setting('theme', 'midnight') === k ? 'on' : ''}" data-theme="${k}" style="background:${css['--bg'] || '#0e1318'};border-color:${css['--border2'] || '#36475a'};color:${css['--text'] || '#d8e0e8'}">
      <div class="tc-top"><span class="tc-dot" style="background:${css['--accent']}"></span><span class="tc-dot" style="background:${c.nodeStroke}"></span><span class="tc-dot" style="background:${c.node}"></span>
        <span style="margin-left:auto;font-size:18px">${t.mascots && t.fun ? t.mascots.slice(0, 3).join('') : ''}</span></div>
      <div class="tc-name">${esc(t.name)}</div><div class="tc-note" style="color:${css['--muted'] || '#8a9aab'}">${esc(t.note)}</div></button>`; };
  pg.innerHTML = `<h2>Settings</h2>
    <p class="lead">Settings are saved with the project in the data folder on this PC.</p>
    <div class="card"><h3 style="margin-top:0">Appearance</h3>
      <div class="theme-grid"><div class="muted tg-h">Professional</div>${Object.entries(THEMES).filter(([, t]) => !t.fun).map(themeCard).join('')}
        <div class="muted tg-h">Fun</div>${Object.entries(THEMES).filter(([, t]) => t.fun).map(themeCard).join('')}</div>
      <div style="margin-top:12px;display:flex;gap:22px;flex-wrap:wrap">
        ${chk('stMascots', setting('mascots', true), 'Decorate the drawing background', 'Fun themes only')}
        ${chk('stAnim', setting('animations', true), 'Little visitor flies across the drawing now and then', 'Fun themes only')}
      </div></div>
    <div class="grid2" style="margin-top:14px">
      <div class="card"><h3 style="margin-top:0">Mouse &amp; SSH</h3><div class="form">
        <label>Double-click on a device</label>${sel('stDbl', [['ssh', 'Open an SSH session'], ['panel', 'Open the side panel'], ['none', 'Do nothing']], setting('dblClick', 'ssh'))}
        ${APP ? `<label>SSH client</label>${sel('stSsh', [['auto', 'SecureCRT if installed, else Windows OpenSSH'], ['securecrt', 'SecureCRT'], ['openssh', 'Windows OpenSSH console']], st.sshClient)}` : ''}
        <label>Snap devices to grid</label>${sel('stSnap', [[0, 'Off'], [10, '10 px'], [20, '20 px'], [40, '40 px']], setting('snap', 0))}
      </div></div>
      <div class="card"><h3 style="margin-top:0">Drawing</h3><div class="form">
        <label>Default colours</label>${sel('stColor', [['stp', 'STP role'], ['tc', 'Topology changes'], ['vendor', 'Vendor'], ['role', 'Device role']], setting('colorBy', 'stp'))}
        <label>Access points</label>${sel('stApMode', [['icon', 'Small icon (add AP columns to show text)'], ['box', 'Full box like other devices']], setting('apMode', 'icon'))}
      </div>
        ${chk('stAps', setting('showAPs', true), 'Add access points found via LLDP')}
        ${chk('stPorts', setting('showPorts', true), 'Show port numbers on cables')}
        ${chk('stHideBlk', setting('hideBlocked', false), 'Hide STP-blocked cables (show the active tree only)')}
      </div>
      ${APP ? `<div class="card"><h3 style="margin-top:0">Collecting</h3><div class="form">
        <label>Switches at a time</label>${sel('stPar', [[1, '1'], [2, '2'], [4, '4'], [6, '6 (default)'], [8, '8'], [12, '12'], [16, '16']], st.parallel)}
      </div>
        ${chk('stLegacy', st.legacy, 'Allow old SSH algorithms', 'diffie-hellman-group1/14-sha1, ssh-rsa, hmac-sha1/md5 – needed for older switches')}
        ${chk('stSave', st.saveLogin, 'Save logins (encrypted with Windows DPAPI)')}
        ${chk('stAuto', st.autoCollect, 'Collect automatically after a scan')}
        ${chk('stUnknown', st.tryUnknown, 'Also try hosts the scan could not identify')}
      </div>
      <div class="card"><h3 style="margin-top:0">Ping defaults</h3><div class="form">
        <label>Seconds between pings</label>${sel('stPgInt', [[0.2, '0.2 s'], [0.5, '0.5 s'], [1, '1 s'], [2, '2 s'], [5, '5 s'], [10, '10 s'], [30, '30 s'], [60, '60 s']], po.interval)}
        <label>Total pings</label>${sel('stPgCnt', [[10, '10'], [100, '100'], [1000, '1 000'], [10000, '10 000'], [0, 'Unlimited']], po.count)}
        <label>Timeout</label>${sel('stPgTo', [[500, '500 ms'], [1000, '1 000 ms'], [2000, '2 000 ms'], [5000, '5 000 ms']], po.timeout)}
      </div></div>
      <div class="card"><h3 style="margin-top:0">About</h3><div class="kv"><div>Version</div><div>${esc(APP.version)}</div><div>Data folder</div><div class="mono" style="word-break:break-all">${esc(APP.dataDir || '')}</div></div>
        <div class="row" style="margin-top:10px;gap:6px"><button class="btn sm" onclick="api('/api/open',{what:'data'})">Open data folder</button><button class="btn sm" onclick="go('creds')">🔑 Credentials</button></div></div>` : ''}
    </div>`;
  const S = (k, v) => { P.settings ||= {}; P.settings[k] = v; save(); };
  $$('[data-theme]', pg).forEach(b => b.onclick = () => { S('theme', b.dataset.theme); applyTheme(); renderSettings(pg); toast(`Theme: ${THEMES[b.dataset.theme].name}`); });
  $('#stMascots').onchange = e => { S('mascots', e.target.checked); applyTheme(); };
  $('#stAnim').onchange = e => { S('animations', e.target.checked); startFlyer(); };
  $('#stDbl').onchange = e => S('dblClick', e.target.value);
  $('#stSnap').onchange = e => S('snap', +e.target.value);
  $('#stColor').onchange = e => { S('colorBy', e.target.value); ui.colorBy = e.target.value; };
  $('#stApMode').onchange = e => S('apMode', e.target.value);
  $('#stAps').onchange = e => setShowAPs(e.target.checked);
  $('#stPorts').onchange = e => { S('showPorts', e.target.checked); ui.showPorts = e.target.checked; };
  $('#stHideBlk').onchange = e => S('hideBlocked', e.target.checked);
  if (APP) {
    $('#stSsh').onchange = e => { st.sshClient = e.target.value; save(); };
    $('#stPar').onchange = e => { st.parallel = +e.target.value; save(); };
    $('#stLegacy').onchange = e => { st.legacy = e.target.checked; save(); };
    $('#stSave').onchange = e => { st.saveLogin = e.target.checked; save(); };
    $('#stAuto').onchange = e => { st.autoCollect = e.target.checked; save(); };
    $('#stUnknown').onchange = e => { st.tryUnknown = e.target.checked; save(); };
    $('#stPgInt').onchange = e => { po.interval = +e.target.value; save(); };
    $('#stPgCnt').onchange = e => { po.count = +e.target.value; save(); };
    $('#stPgTo').onchange = e => { po.timeout = +e.target.value; save(); };
  }
}

/* ---------- compact access points ---------- */
const AP_COLS = [['apName', 'Name'], ['apIp', 'IP'], ['apModel', 'Model'], ['apPort', 'Switch port'], ['apIfName', 'Port names on AP cables']];
const apCompact = S => S.kind === 'ap' && setting('apMode', 'icon') === 'icon';
function apLabelLines(S) {
  const c = setting('nodeCols', {}); const out = [];
  if (c.apName) out.push(S.hostname);
  if (c.apIp && S.ip) out.push(S.ip);
  if (c.apModel && (S.model || modelName(S))) out.push(modelName(S) || S.model);
  if (c.apPort) { const n = neighborsOf(S.id, S.siteId)[0]; if (n) { const o = swById(n.other.sw); if (o) out.push(`${o.hostname} ${n.other.port || ''}`.trim()); } }
  return out;
}
// device icons stay the same in every theme (fun themes only change colours and decoration)
function deviceGlyph(kind, color) { return nodeIcon(kind, color); }
function apNodeSvg(S, isSel) {
  const th = TH(); const lines = apLabelLines(S);
  const stroke = isSel ? '#3fb6a8' : '#4c9be8';
  return `<g class="nd" data-node="${S.id}" transform="translate(${S.x - 18},${S.y - 18})" style="cursor:${ui.linkMode ? 'crosshair' : 'grab'}">
    <circle class="box" cx="18" cy="18" r="17" fill="${th.ap}" stroke="${stroke}" stroke-width="${isSel ? 2.4 : 1.4}"/>
    <g transform="translate(5,5)">${deviceGlyph('ap', null)}</g>
    ${S.ip && PING[S.ip] ? `<circle cx="31" cy="31" r="4.5" fill="${PING[S.ip].ms >= 0 ? '#3fcf8e' : '#e5574f'}" stroke="${th.canvas}" stroke-width="1.5"/>` : ''}
    ${lines.map((l, i) => `<text x="18" y="${50 + i * 13}" text-anchor="middle" font-size="${i ? 9.5 : 10.5}" fill="${i ? th.sub : th.text}" style="paint-order:stroke;stroke:${th.canvas};stroke-width:3px">${esc(l)}</text>`).join('')}
    <title>${esc(S.hostname)}${S.ip ? '\n' + esc(S.ip) : ''}${S.model ? '\n' + esc(S.model) : ''}${S.notes ? '\n' + esc(S.notes) : ''}</title></g>`;
}

/* ---------- topology layouts: each layout keeps its own positions per site ---------- */
const LAYOUTS = [['free', 'Free (your own)'], ['tree', 'STP tree'], ['ltr', 'Root on the left'], ['radial', 'Radial from root'], ['layers', 'Layers by role'], ['organic', 'Organic'], ['grid', 'Grid']];
function layoutGaps(sws) { return { gx: Math.max(225, Math.max(...sws.map(nodeW)) + 40), gy: Math.max(165, Math.max(...sws.map(nodeH)) + 100) }; }
function computeTree(sws) {
  const pos = {}; const { depth, start } = depthMap(); const levels = {};
  for (const s of sws) { const d = depth[s.id]; (levels[d == null ? 99 : d] ||= []).push(s); }
  const keys = Object.keys(levels).map(Number).sort((a, b) => a - b); const { gx, gy } = layoutGaps(sws);
  keys.forEach((k, li) => {
    let row = levels[k];
    if (li > 0) { const bary = s => { const ns = neighborsOf(s.id).map(x => pos[x.other.sw]?.x).filter(v => v != null); return ns.length ? ns.reduce((a, b) => a + b, 0) / ns.length : 1e9; }; row = row.map(s => [s, bary(s)]).sort((a, b) => a[1] - b[1] || a[0].hostname.localeCompare(b[0].hostname)).map(a => a[0]); }
    else row.sort((a, b) => (a === start ? -1 : b === start ? 1 : a.hostname.localeCompare(b.hostname)));
    const per = k === 99 ? 8 : 12;
    row.forEach((s, i) => { const sub = Math.floor(i / per), j = i % per, cnt = Math.min(per, row.length - sub * per); pos[s.id] = { x: Math.round((j - (cnt - 1) / 2) * gx), y: Math.round((li + sub * 0.55) * gy + (k === 99 ? 60 : 0)) }; });
  });
  return pos;
}
/** root bridge on the left, every hop one column further right */
function computeLtr(sws) {
  const pos = {}; const { depth, start } = depthMap(); const cols = {};
  for (const s of sws) { const d = depth[s.id]; (cols[d == null ? 99 : d] ||= []).push(s); }
  const mw = Math.max(...sws.map(nodeW)), gy = Math.max(...sws.map(nodeH)) + 26;
  const keys = Object.keys(cols).map(Number).sort((a, b) => a - b);
  let colX = 0;
  keys.forEach((k, ci) => {
    let col = cols[k];
    if (ci > 0) { const bary = s => { const ns = neighborsOf(s.id).map(x => pos[x.other.sw]?.y).filter(v => v != null); return ns.length ? ns.reduce((a, b) => a + b, 0) / ns.length : 1e9; }; col = col.map(s => [s, bary(s)]).sort((a, b) => a[1] - b[1] || a[0].hostname.localeCompare(b[0].hostname)).map(a => a[0]); }
    else col.sort((a, b) => (a === start ? -1 : b === start ? 1 : a.hostname.localeCompare(b.hostname)));
    const per = 14;   // very tall columns wrap into extra columns next to each other
    const subs = Math.ceil(col.length / per);
    if (k === 99) colX += 80;
    col.forEach((s, i) => { const sub = Math.floor(i / per), j = i % per, cnt = Math.min(per, col.length - sub * per); pos[s.id] = { x: Math.round(colX + sub * (mw + 30)), y: Math.round((j - (cnt - 1) / 2) * gy) }; });
    colX += subs * (mw + 30) + 110;
  });
  return pos;
}
function computeRadial(sws) {
  const pos = {}; if (!sws.length) return pos;
  const { depth, start } = depthMap(); const root = start && sws.includes(start) ? start : sws[0];
  pos[root.id] = { x: 0, y: 0 };
  const byD = {}; for (const s of sws) if (s !== root) { const d = depth[s.id]; (byD[d == null || d === 0 ? 99 : d] ||= []).push(s); }
  const avgW = sws.reduce((a, s) => a + nodeW(s), 0) / sws.length;
  let r = 0; const ang = { [root.id]: -Math.PI / 2 };
  for (const k of Object.keys(byD).map(Number).sort((a, b) => a - b)) {
    const row = byD[k];
    const mean = s => { const a = neighborsOf(s.id).map(x => ang[x.other.sw]).filter(v => v != null); return a.length ? Math.atan2(a.reduce((p, v) => p + Math.sin(v), 0), a.reduce((p, v) => p + Math.cos(v), 0)) : 9; };
    row.sort((a, b) => mean(a) - mean(b) || a.hostname.localeCompare(b.hostname));
    r = Math.max(r + 280, row.length * (avgW + 40) / (2 * Math.PI));
    const a0 = row.length === 1 ? mean(row[0]) % 9 || -Math.PI / 2 : -Math.PI / 2;
    row.forEach((s, j) => { const a = a0 + 2 * Math.PI * j / row.length; ang[s.id] = a; pos[s.id] = { x: Math.round(Math.cos(a) * r), y: Math.round(Math.sin(a) * r * 0.72) }; });
  }
  return pos;
}
function computeLayers(sws) {
  const pos = {}; const { gx, gy } = layoutGaps(sws);
  const rowOf = s => { const k = s.kind || 'switch'; if (k === 'firewall' || k === 'router') return 0; if (k === 'ap') return 5; return { core: 1, distribution: 2, access: 3 }[s.role] ?? 4; };
  const rows = {}; for (const s of sws) (rows[rowOf(s)] ||= []).push(s);
  Object.keys(rows).map(Number).sort((a, b) => a - b).forEach((k, li) => {
    const bary = s => { const ns = neighborsOf(s.id).map(x => pos[x.other.sw]?.x).filter(v => v != null); return ns.length ? ns.reduce((a, b) => a + b, 0) / ns.length : 1e9; };
    const row = rows[k].map(s => [s, bary(s)]).sort((a, b) => a[1] - b[1] || a[0].hostname.localeCompare(b[0].hostname)).map(a => a[0]);
    const per = k === 5 ? 16 : 12, step = k === 5 ? 90 : gx;
    row.forEach((s, i) => { const sub = Math.floor(i / per), j = i % per, cnt = Math.min(per, row.length - sub * per); pos[s.id] = { x: Math.round((j - (cnt - 1) / 2) * step), y: Math.round((li + sub * 0.5) * gy) }; });
  });
  return pos;
}
function computeOrganic(sws) {
  const pos = computeTree(sws); const n = sws.length; if (n < 2) return pos;
  const P0 = sws.map(s => ({ id: s.id, x: pos[s.id].x + (Math.random() - 0.5) * 10, y: pos[s.id].y + (Math.random() - 0.5) * 10, w: nodeW(s), h: nodeH(s) }));
  const idx = Object.fromEntries(P0.map((p, i) => [p.id, i]));
  const edges = siteLinks().map(l => [idx[l.a.sw], idx[l.b.sw]]).filter(([a, b]) => a != null && b != null && a !== b);
  // ideal edge length from the typical (median) device width - keeps the drawing compact
  const ws = P0.map(p => p.w).sort((a, b) => a - b), med = ws[Math.floor(ws.length / 2)];
  const k = med * 0.62 + 34; let temp = k * 1.5;
  const iters = n > 300 ? 120 : 300;
  for (let it = 0; it < iters; it++) {
    const dx = new Float64Array(n), dy = new Float64Array(n);
    for (let i = 0; i < n; i++) for (let j = i + 1; j < n; j++) {
      let x = P0[i].x - P0[j].x, y = P0[i].y - P0[j].y; let d = Math.hypot(x, y) || 0.1;
      const near = d < (P0[i].w + P0[j].w) / 2 + 24;   // push apart only as much as needed to avoid overlap
      const f = k * k / d * (near ? 2.5 : 0.55);
      dx[i] += x / d * f; dy[i] += y / d * f; dx[j] -= x / d * f; dy[j] -= y / d * f;
    }
    for (const [a, b] of edges) { const x = P0[a].x - P0[b].x, y = P0[a].y - P0[b].y, d = Math.hypot(x, y) || 0.1, f = d * d / k; dx[a] -= x / d * f; dy[a] -= y / d * f; dx[b] += x / d * f; dy[b] += y / d * f; }
    // gentle pull towards the centre keeps the drawing compact
    let cx = 0, cy = 0; for (const q of P0) { cx += q.x; cy += q.y; } cx /= n; cy /= n;
    for (let i = 0; i < n; i++) { dx[i] -= (P0[i].x - cx) * 0.06; dy[i] -= (P0[i].y - cy) * 0.06; }
    for (let i = 0; i < n; i++) { const d = Math.hypot(dx[i], dy[i]) || 1; P0[i].x += dx[i] / d * Math.min(d, temp); P0[i].y += dy[i] / d * Math.min(d, temp) * 0.8; }
    temp *= 0.985;
  }
  // devices without any cable: a tidy row under the drawing instead of drifting away
  const deg = new Array(n).fill(0); for (const [a, b] of edges) { deg[a]++; deg[b]++; }
  const con = P0.filter((p, i) => deg[i] > 0), lone = P0.filter((p, i) => !deg[i]);
  if (con.length && lone.length) {
    const x0 = Math.min(...con.map(p => p.x)), y1 = Math.max(...con.map(p => p.y + p.h / 2));
    const step = Math.max(...lone.map(p => p.w)) + 30;
    lone.forEach((p, i) => { p.x = x0 + (i % 8) * step; p.y = y1 + 120 + Math.floor(i / 8) * 90; });
  }
  const out = {}; for (const p of P0) out[p.id] = { x: Math.round(p.x), y: Math.round(p.y) };
  return out;
}
function computeGrid(sws) {
  const pos = {}; const { gx, gy } = layoutGaps(sws);
  const ord = { firewall: 0, router: 1, switch: 2, ap: 3 }, rord = { core: 0, distribution: 1, access: 2, other: 3 };
  const list = sws.slice().sort((a, b) => (ord[a.kind || 'switch'] - ord[b.kind || 'switch']) || ((rord[a.role] ?? 4) - (rord[b.role] ?? 4)) || a.hostname.localeCompare(b.hostname));
  const cols = Math.max(1, Math.ceil(Math.sqrt(list.length * 1.7)));
  list.forEach((s, i) => { pos[s.id] = { x: (i % cols) * gx, y: Math.floor(i / cols) * gy * 0.8 }; });
  return pos;
}
const computeLayout = (mode, sws) => ({ ltr: computeLtr, tree: computeTree, radial: computeRadial, layers: computeLayers, organic: computeOrganic, grid: computeGrid })[mode]?.(sws) || {};
const LAYOUT_V = { organic: 2 };   // bump to recalculate a layout type after its algorithm changed
function rememberLayout(s) {
  s.layouts ||= {}; const cur = s.layoutMode || 'free';
  s.layouts[cur] = { v: LAYOUT_V[cur] || 1, pos: Object.fromEntries(siteSw(s.id).map(d => [d.id, [d.x, d.y]])), bend: Object.fromEntries(P.links.filter(l => l.siteId === s.id && l.bend).map(l => [l.id, l.bend])) };
}
function switchLayout(mode) {
  const s = site(); if ((s.layoutMode || 'free') === mode) return;
  rememberLayout(s); s.layoutMode = mode;
  const L0 = s.layouts[mode]; const L = L0 && (L0.v || 1) === (LAYOUT_V[mode] || 1) ? L0 : null; const sws = siteSw();
  const missing = !L || sws.some(d => !L.pos?.[d.id]);
  const calc = missing && mode !== 'free' ? computeLayout(mode, sws) : null;
  for (const d of sws) { const p = L?.pos?.[d.id]; if (p) { d.x = p[0]; d.y = p[1]; } else if (calc?.[d.id]) { d.x = calc[d.id].x; d.y = calc[d.id].y; } }
  for (const l of P.links) if (l.siteId === s.id) l.bend = L?.bend?.[l.id] || null;
  save(); renderTopology($('#main')); fit();
}
function rearrange() {
  const s = site(), mode = s.layoutMode || 'free';
  if (mode === 'free') return autoLayout();
  const sws = siteSw(); const before = sws.map(d => [d.id, d.x, d.y]);
  const pos = computeLayout(mode, sws);
  for (const d of sws) if (pos[d.id]) { d.x = pos[d.id].x; d.y = pos[d.id].y; }
  for (const l of P.links) if (l.siteId === s.id) l.bend = null;
  save(); drawTopo(); fit();
  toast(`Re-arranged (${LAYOUTS.find(x => x[0] === mode)[1]}).`, { action: 'Undo', onAction: () => { for (const [id, x, y] of before) { const d = swById(id); if (d) { d.x = x; d.y = y; } } save(); drawTopo(); } });
}
function copyLayoutToFree() {
  const s = site(); if ((s.layoutMode || 'free') === 'free') return;
  s.layouts ||= {}; s.layouts.free = { pos: Object.fromEntries(siteSw().map(d => [d.id, [d.x, d.y]])), bend: {} };
  save(); toast('This arrangement is now also your Free layout.');
}

/* ---------- scan results learn the vendor from collected output ---------- */
function scanLearn(sw) {
  if (typeof JOB === 'undefined' || !JOB.scan || !sw?.ip) return;
  for (const x of JOB.scan.items) {
    if (x.ip !== sw.ip && x.ip !== sw.data?.target) continue;
    if (sw.vendor && sw.vendor !== 'unknown' && x.vendor !== sw.vendor) { x.vendor = sw.vendor; x.how = 'identified when collecting'; }
    if (!x.hostname && sw.hostname && !isIp(sw.hostname)) x.hostname = sw.hostname;
    if (sw.data?.version && !x.sysdescr) x.sysdescr = [sw.model, sw.data.version].filter(Boolean).join(' ');
  }
}

/* ---------- find a device on the topology ---------- */
function findMatches(q) {
  q = q.trim().toLowerCase(); if (!q) return [];
  const hit = s => [s.hostname, s.ip, devSerial(s), s.model, modelName(s), devMac(s), s.notes].filter(Boolean).join(' ').toLowerCase();
  const list = P.switches.filter(s => hit(s).includes(q));
  return list.sort((a, b) => (a.siteId === site().id ? 0 : 1) - (b.siteId === site().id ? 0 : 1) || (a.hostname.toLowerCase().startsWith(q) ? 0 : 1) - (b.hostname.toLowerCase().startsWith(q) ? 0 : 1) || a.hostname.localeCompare(b.hostname));
}
function findDim(S) { const q = (ui.find || '').trim().toLowerCase(); if (!q) return false; return !findMatches(q).includes(S); }
function gotoDevice(sw) {
  if (!sw) return;
  const other = sw.siteId !== site().id;
  if (other) { P.activeSiteId = sw.siteId; ui.sel = { type: 'sw', id: sw.id }; ui.multi.clear(); render(); }
  ui.sel = { type: 'sw', id: sw.id }; ui.multi.clear();
  const v = site().view; v.k = Math.max(v.k, 0.9);
  drawTopo(); renderPanel(); centerOn(sw);
}
function bindFind() {
  const inp = $('#tbFind'), box = $('#findList'); if (!inp) return;
  let sel = 0, list = [];
  const paint = () => {
    list = findMatches(inp.value).slice(0, 10);
    if (!inp.value.trim()) { box.hidden = true; return; }
    box.hidden = false;
    box.innerHTML = list.length ? list.map((s, i) => `<div class="fi ${i === sel ? 'on' : ''}" data-fi="${i}"><b>${esc(s.hostname)}</b> <span class="muted mono">${esc(s.ip || '')}</span>${s.siteId !== site().id ? ` <span class="badge info">${esc(P.sites.find(x => x.id === s.siteId)?.name || '')}</span>` : ''}<div class="muted" style="font-size:11px">${esc([modelName(s) || s.model, devSerial(s)].filter(Boolean).join(' · '))}</div></div>`).join('')
      : '<div class="muted" style="padding:6px 8px">No device found</div>';
    $$('[data-fi]', box).forEach(d => d.onmousedown = e => { e.preventDefault(); pick(+d.dataset.fi); });
  };
  const pick = i => { const s = list[i]; if (!s) return; box.hidden = true; gotoDevice(s); };
  inp.oninput = () => { ui.find = inp.value; sel = 0; paint(); drawTopo(); };
  inp.onkeydown = e => {
    if (e.key === 'ArrowDown') { sel = Math.min(list.length - 1, sel + 1); paint(); e.preventDefault(); }
    else if (e.key === 'ArrowUp') { sel = Math.max(0, sel - 1); paint(); e.preventDefault(); }
    else if (e.key === 'Enter') { pick(sel); e.preventDefault(); }
    else if (e.key === 'Escape') { inp.value = ''; ui.find = ''; box.hidden = true; drawTopo(); inp.blur(); }
    e.stopPropagation();
  };
  inp.onfocus = () => { if (inp.value) paint(); };
  inp.onblur = () => setTimeout(() => box.hidden = true, 150);
}

/* ---------- device drawing: icon on top, text below ---------- */
const ICON_W = 54, ICON_H = 38, LABEL_Y = 32;
function shade(hex, f) { const n = parseInt((hex || '#5f6f80').slice(1), 16); let r = n >> 16, g = (n >> 8) & 255, b = n & 255; const t = f < 0 ? 0 : 255, p = Math.abs(f); r = Math.round((t - r) * p + r); g = Math.round((t - g) * p + g); b = Math.round((t - b) * p + b); return `rgb(${r},${g},${b})`; }
/** tile icon in the style of network diagrams: switch = arrows, L3 switch = arrows in four directions, router = round, firewall = bricks */
function tileIcon(kind, color, l3) {
  const W = ICON_W, H = ICON_H;
  const base = kind === 'firewall' ? '#b8475e' : kind === 'router' ? '#7d5cc4' : kind === 'ap' ? '#3c82c9' : (color || '#4f6d8c');
  const g = `<linearGradient id="tg${kind}${base.replace(/\W/g, '')}" x1="0" y1="0" x2="0" y2="1"><stop offset="0" stop-color="${shade(base, 0.28)}"/><stop offset="1" stop-color="${shade(base, -0.22)}"/></linearGradient>`;
  const fill = `url(#tg${kind}${base.replace(/\W/g, '')})`, w = '#ffffff';
  const arrow = (x1, y1, x2, y2) => { const a = Math.atan2(y2 - y1, x2 - x1), h = 5; return `<path d="M${x1} ${y1}L${x2} ${y2}" stroke="${w}" stroke-width="2.2" stroke-linecap="round"/><path d="M${x2} ${y2}L${x2 - h * Math.cos(a - 0.55)} ${y2 - h * Math.sin(a - 0.55)}L${x2 - h * Math.cos(a + 0.55)} ${y2 - h * Math.sin(a + 0.55)}Z" fill="${w}"/>`; };
  let body, inner;
  if (kind === 'router') { body = `<ellipse cx="${W / 2}" cy="${H / 2}" rx="${H / 2 + 4}" ry="${H / 2 - 1}" fill="${fill}" stroke="${shade(base, -0.4)}"/>`; inner = arrow(W / 2 - 4, H / 2 - 4, W / 2 - 13, H / 2 - 12) + arrow(W / 2 + 4, H / 2 + 4, W / 2 + 13, H / 2 + 12) + arrow(W / 2 + 13, H / 2 - 12, W / 2 + 4, H / 2 - 4) + arrow(W / 2 - 13, H / 2 + 12, W / 2 - 4, H / 2 + 4); }
  else if (kind === 'firewall') { body = `<rect x="2" y="1" width="${W - 4}" height="${H - 2}" rx="4" fill="${fill}" stroke="${shade(base, -0.4)}"/>`; inner = `<path d="M2 ${H / 3}H${W - 2}M2 ${2 * H / 3}H${W - 2}M${W / 3} 1V${H / 3}M${2 * W / 3} 1V${H / 3}M${W / 6} ${H / 3}V${2 * H / 3}M${W / 2} ${H / 3}V${2 * H / 3}M${5 * W / 6} ${H / 3}V${2 * H / 3}M${W / 3} ${2 * H / 3}V${H - 1}M${2 * W / 3} ${2 * H / 3}V${H - 1}" stroke="${w}" stroke-opacity=".75" stroke-width="1.6"/>`; }
  else if (kind === 'ap') { body = `<rect x="6" y="1" width="${W - 12}" height="${H - 2}" rx="${H / 2}" fill="${fill}" stroke="${shade(base, -0.4)}"/>`; inner = `<circle cx="${W / 2}" cy="${H - 11}" r="2.6" fill="${w}"/><path d="M${W / 2 - 6} ${H - 16}a8 8 0 0 1 12 0M${W / 2 - 11} ${H - 21}a15 15 0 0 1 22 0" stroke="${w}" stroke-width="2.2" fill="none" stroke-linecap="round"/>`; }
  else {
    body = `<rect x="1" y="1" width="${W - 2}" height="${H - 2}" rx="5" fill="${fill}" stroke="${shade(base, -0.4)}"/><path d="M4 4H${W - 4}" stroke="${w}" stroke-opacity=".22" stroke-width="1.5"/>`;
    inner = l3 ? arrow(W / 2 - 3, H / 2 - 3, W / 2 - 14, H / 2 - 12) + arrow(W / 2 + 3, H / 2 + 3, W / 2 + 14, H / 2 + 12) + arrow(W / 2 + 14, H / 2 - 12, W / 2 + 3, H / 2 - 3) + arrow(W / 2 - 14, H / 2 + 12, W / 2 - 3, H / 2 + 3)
      : arrow(13, 13, W - 13, 13) + arrow(W - 13, H - 13, 13, H - 13);
  }
  return { defs: g, svg: body + inner };
}
function nodeBadge(x, y, text, bg, title) { const w = text.length * 6.6 + 12; return `<g transform="translate(${x},${y})"><rect width="${w}" height="17" rx="8.5" fill="${bg}"/><text x="${w / 2}" y="12.5" text-anchor="middle" font-size="10" font-weight="800" fill="#0e1318">${esc(text)}</text>${title ? `<title>${esc(title)}</title>` : ''}</g>`; }
/** one device in the drawing (everything except compact access points) */
function nodeSvg(S, o) {
  const { I, isRoot, isSel, fill, stroke, th } = o;
  const kind = S.kind || 'switch'; const W = nodeW(S), H = nodeH(S);
  const lines = nodeLines(S, I);
  const x = S.x - W / 2, y = S.y - H / 2, ix = (W - ICON_W) / 2;
  const st = S.data?.stack, mc = S.data?.mclag;
  const ic = tileIcon(kind, kind === 'switch' ? VCOLOR[S.vendor || ''] : null, !!S.data?.l3?.isL3);
  // stacked: copies of the tile behind (like stacked boxes); MC-LAG / VSX: small chain badge
  const stackBack = st ? [2, 1].slice(0, Math.min(2, st.count - 1)).map(i => `<g transform="translate(${ix + i * 6},${-i * 6})" opacity="${0.55 + (2 - i) * 0.15}">${ic.svg}</g>`).join('') : '';
  const right = [];
  if (isRoot) right.push(['ROOT', '#e3a83f', 'Root bridge of ' + (o.instId || 'the instance')]);
  if (I?.tcCount >= 1000) right.push([fmtK(I.tcCount), I.tcCount >= 10000 ? '#e5574f' : '#c98a2b', `${fmtN(I.tcCount)} topology changes`]);
  const tags = [];
  if (st) tags.push([`${st.tech === 'StackWise Virtual' ? 'SVL' : 'STACK'} ×${st.count}`, '#6fb3f2', `${st.tech}: members ${st.members.join(', ')}`]);
  if (mc) tags.push([mc.type === 'Distributed trunking' ? 'DT' : mc.type.toUpperCase(), '#b79cf0', `${mc.type}${mc.role ? ' · ' + mc.role : ''}${mc.peerIp ? ' · keepalive peer ' + mc.peerIp : ''}${mc.isl ? ' · ISL ' + mc.isl : ''}`]);
  if (kind === 'firewall') tags.push(['FIREWALL', '#c2566b']); else if (kind === 'router') tags.push(['ROUTER / GW', '#a07be0']);
  if (S.rogue) tags.push(['UNKNOWN', '#e5574f']); else if (S.data?.l3?.isL3 && kind === 'switch') tags.push(['L3', '#4c9be8', 'Layer 3: routes or IP interfaces besides management']);
  let rx = W + 6; const rightSvg = right.map(([t, c, ti]) => { rx -= t.length * 6.6 + 14; return nodeBadge(rx, LABEL_Y - 9, t, c, ti); }).join('');
  let tx = ix + ICON_W + (st ? 14 : 4); const tagSvg = tags.map(([t, c, ti]) => { const s2 = nodeBadge(tx, 2, t, c, ti); tx += t.length * 6.6 + 16; return s2; }).join('');
  const bad = ifBad(S), dr = driftInfo(S);
  return `<g class="nd" data-node="${S.id}" transform="translate(${x},${y})" style="cursor:${ui.linkMode ? 'crosshair' : 'pointer'}" ${findDim(S) ? 'opacity=".18"' : S.stub ? 'opacity=".85"' : ''}>
    <defs>${ic.defs}</defs>
    <rect class="box" x="0" y="${LABEL_Y}" width="${W}" height="${H - LABEL_Y}" rx="7" fill="${fill}" stroke="${stroke}" stroke-width="${isSel || isRoot || S.rogue ? 2.2 : 1.2}" ${S.stub || S.rogue ? 'stroke-dasharray="5 4"' : ''}/>
    ${stackBack}<g transform="translate(${ix},0)">${ic.svg}</g>
    <text x="${W / 2}" y="${LABEL_Y + 18}" text-anchor="middle" font-size="12.5" font-weight="700" fill="${th.text}">${esc(lines[0])}</text>
    ${lines.slice(1).map((l, i) => `<text x="${W / 2}" y="${LABEL_Y + 33 + i * 14}" text-anchor="middle" font-size="${i ? 10 : 10.5}" fill="${i ? th.sub2 : th.sub}">${esc(l)}</text>`).join('')}
    ${tagSvg}${rightSvg}
    ${bad.length ? `<g transform="translate(-8,${LABEL_Y - 9})"><rect width="${String(bad.length).length * 7 + 26}" height="17" rx="8.5" fill="${bad.some(q => q.sev === 'crit') ? '#e5574f' : '#c98a2b'}"/><text x="${(String(bad.length).length * 7 + 26) / 2}" y="12.5" text-anchor="middle" font-size="10" font-weight="800" fill="#0e1318">⚠ ${bad.length}</text><title>${bad.length} interface(s) need attention</title></g>` : ''}
    ${S.ip && PING[S.ip] ? `<circle cx="${W - 10}" cy="${H - 10}" r="4.5" fill="${PING[S.ip].ms >= 0 ? '#3fcf8e' : '#e5574f'}" stroke="${th.canvas}" stroke-width="1.5"><title>${PING[S.ip].ms >= 0 ? 'Ping ' + PING[S.ip].ms + ' ms' : 'No ping reply'} (${new Date(PING[S.ip].t).toLocaleTimeString()})</title></circle>` : ''}
    ${dr?.bad ? `<g transform="translate(-8,${H - 9})"><rect width="58" height="17" rx="8.5" fill="#e5574f"/><text x="29" y="12.5" text-anchor="middle" font-size="10" font-weight="800" fill="#0e1318">⏱ CLOCK</text><title>Clock is ${fmtSec(dr.sec).trim()} off</title></g>` : ''}
    <title>${esc(S.hostname)}${S.ip ? '\n' + esc(S.ip) : ''}${st ? `\n${st.tech}: ${st.count} members` : ''}${mc ? `\n${mc.type}${mc.role ? ' ' + mc.role : ''}${mcPeer(S) ? ' · peer ' + mcPeer(S).hostname : ''}` : ''}${I ? `\nRoot port: ${I.rootPort || (isRoot ? '(root)' : '–')}\nTC: ${fmtN(I.tcCount)}` : ''}${S.ip && setting('dblClick', 'ssh') === 'ssh' ? '\nDouble-click to open an SSH session' : ''}</title>
  </g>`;
}
/** MC-LAG / VSX peer of a device in the same site (keepalive IP, management IP or LLDP on the ISL) */
function mcPeer(S) {
  const mc = S.data?.mclag; if (!mc) return null;
  const list = siteSw(S.siteId).filter(x => x !== S);
  if (mc.peerIp) { const p = list.find(x => x.ip === mc.peerIp || x.data?.l3?.ifs?.some(i => i.ip === mc.peerIp) || x.data?.mclag?.peerIp && (x.data.l3?.ifs?.some(i => i.ip === mc.peerIp))); if (p) return p; }
  const cand = list.filter(x => x.data?.mclag && x.data.mclag.type === mc.type);
  const linked = cand.filter(x => neighborsOf(S.id, S.siteId).some(n => n.other.sw === x.id));
  return linked.length === 1 ? linked[0] : cand.length === 1 ? cand[0] : null;
}
/** dashed outline around MC-LAG / VSX pairs */
function pairOutlines(sws) {
  const done = new Set(); let out = '';
  for (const S of sws) {
    if (done.has(S.id) || !S.data?.mclag) continue;
    const P2 = mcPeer(S); if (!P2 || !sws.includes(P2)) continue;
    done.add(S.id); done.add(P2.id);
    const b = [S, P2].map(d => [d.x - nodeW(d) / 2, d.y - nodeH(d) / 2, d.x + nodeW(d) / 2, d.y + nodeH(d) / 2]);
    const x0 = Math.min(b[0][0], b[1][0]) - 16, y0 = Math.min(b[0][1], b[1][1]) - 26, x1 = Math.max(b[0][2], b[1][2]) + 16, y1 = Math.max(b[0][3], b[1][3]) + 14;
    const t = S.data.mclag.type;
    out += `<g class="pairbox" pointer-events="none"><rect x="${x0}" y="${y0}" width="${x1 - x0}" height="${y1 - y0}" rx="14" fill="#b79cf0" fill-opacity=".06" stroke="#b79cf0" stroke-opacity=".7" stroke-width="1.5" stroke-dasharray="7 5"/>
      <text x="${x0 + 12}" y="${y0 + 14}" font-size="10.5" font-weight="700" fill="#b79cf0">${esc(t === 'VSX' ? 'VSX pair' : t === 'vPC' ? 'vPC pair' + (S.data.mclag.domain ? ' · domain ' + S.data.mclag.domain : '') : t === 'Distributed trunking' ? 'Distributed trunking pair' : 'MC-LAG pair')}</text></g>`;
  }
  return out;
}

/* ---------- interface findings as a readable table ---------- */
function ifFindingTable(rows, max = 50) {
  const one = f => { const [what, ...how] = f.t.split(' – '); return `<div class="fprob ${f.sev}"><span class="fdot"></span><b>${esc(what)}</b>${how.length ? `<span class="muted"> – ${esc(how.join(' – '))}</span>` : ''}</div>`; };
  return `<table class="ftab"><thead><tr><th>Port</th><th>Description</th><th>Problem</th></tr></thead><tbody>${rows.slice(0, max).map(r => `<tr class="${r.sev}"><td class="mono">${esc(r.port)}</td><td>${esc(r.desc || '')}</td><td>${r.flags.map(one).join('')}</td></tr>`).join('')}</tbody></table>${rows.length > max ? `<div class="muted" style="font-size:12px;margin-top:4px">… and ${rows.length - max} more – see the Interfaces tab</div>` : ''}`;
}
/** body of a finding: a table for interface problems, otherwise the preformatted list */
function insBody(x, clipLines) {
  if (x.ifRows?.length) return `<div style="margin-top:6px">${ifFindingTable(x.ifRows, clipLines ? 8 : 50)}</div>`;
  if (!x.list) return '';
  return clipLines ? clip(`<pre style="margin:6px 0 0">${esc(x.list)}</pre>`, clipLines) : `<pre>${esc(x.list)}</pre>`;
}

/* ---------- layout changes are saved by hand ----------
   Moving devices or cable bends, switching layout, re-arranging and map (background) changes stay on screen
   but are only written to the project when you press "Save layout". Everything else saves automatically. */
const LAYOUT_SNAP = {};
function snapLayout(s) {
  LAYOUT_SNAP[s.id] = { mode: s.layoutMode || 'free', layouts: JSON.stringify(s.layouts || {}),
    pos: Object.fromEntries(siteSw(s.id).map(d => [d.id, [d.x, d.y]])),
    bend: Object.fromEntries(P.links.filter(l => l.siteId === s.id).map(l => [l.id, l.bend || null])),
    bg: s.bg ? { ...s.bg } : null };
}
function snapAll() { for (const k of Object.keys(LAYOUT_SNAP)) delete LAYOUT_SNAP[k]; for (const s of P.sites) snapLayout(s); updateLayoutBar(); }
function layoutDirty(s) {
  const sn = LAYOUT_SNAP[s.id]; if (!sn) { snapLayout(s); return false; }
  if ((s.layoutMode || 'free') !== sn.mode) return true;
  for (const d of P.switches) { if (d.siteId !== s.id) continue; const p = sn.pos[d.id]; if (p && (p[0] !== d.x || p[1] !== d.y)) return true; }
  for (const l of P.links) if (l.siteId === s.id && l.id in sn.bend && JSON.stringify(sn.bend[l.id]) !== JSON.stringify(l.bend || null)) return true;
  const a = sn.bg, b = s.bg; if (!!a !== !!b) return true;
  if (a && b && (a.img !== b.img || a.x !== b.x || a.y !== b.y || (a.scale || 1) !== (b.scale || 1) || a.opacity !== b.opacity)) return true;
  return false;
}
/** the project as it is written to disk: unsaved layout changes are replaced by the last saved layout */
function projectForSave() {
  const dirty = new Set(P.sites.filter(layoutDirty).map(s => s.id));
  updateLayoutBar(dirty);
  if (!dirty.size) return P;
  return { ...P,
    sites: P.sites.map(s => { if (!dirty.has(s.id)) return s; const sn = LAYOUT_SNAP[s.id]; return { ...s, layoutMode: sn.mode, layouts: JSON.parse(sn.layouts), bg: sn.bg }; }),
    switches: P.switches.map(d => { if (!dirty.has(d.siteId)) return d; const p = LAYOUT_SNAP[d.siteId].pos[d.id]; return p ? { ...d, x: p[0], y: p[1] } : d; }),
    links: P.links.map(l => { if (!dirty.has(l.siteId)) return l; const sn = LAYOUT_SNAP[l.siteId]; return l.id in sn.bend ? { ...l, bend: sn.bend[l.id] } : l; }) };
}
function updateLayoutBar(dirty) {
  const el = $('#layoutBar'); if (!el) return;
  dirty ||= new Set(P.sites.filter(layoutDirty).map(s => s.id));
  const here = dirty.has(site().id), others = [...dirty].filter(i => i !== site().id).length;
  el.innerHTML = here ? `<button class="btn sm primary pulse" id="tbSaveLayout" title="Write the positions, layout and map of this site to the project">💾 Save layout</button><button class="btn sm" id="tbDiscard" title="Go back to the last saved layout">↶ Discard</button><span class="muted" style="font-size:11.5px">unsaved layout${others ? ` · ${others} other site(s) too` : ''}</span>`
    : others ? `<span class="muted" style="font-size:11.5px">${others} other site(s) have unsaved layout changes</span>` : '';
  if ($('#tbSaveLayout')) $('#tbSaveLayout').onclick = saveLayout;
  if ($('#tbDiscard')) $('#tbDiscard').onclick = discardLayout;
}
function saveLayout() { snapLayout(site()); save(true); updateLayoutBar(); toast('Layout saved.'); }
async function discardLayout() {
  const s = site(), sn = LAYOUT_SNAP[s.id]; if (!sn) return;
  if (!await confirmBox('Discard layout changes', 'Go back to the last saved positions, layout and map of this site?', 'Discard', true)) return;
  s.layoutMode = sn.mode; s.layouts = JSON.parse(sn.layouts); s.bg = sn.bg ? { ...sn.bg } : null;
  for (const d of siteSw(s.id)) { const p = sn.pos[d.id]; if (p) { d.x = p[0]; d.y = p[1]; } }
  for (const l of P.links) if (l.siteId === s.id && l.id in sn.bend) l.bend = sn.bend[l.id];
  ui.bgEdit = false; save(); renderTopology($('#main')); toast('Layout changes discarded.');
}
window.addEventListener('beforeunload', e => { if (P.sites.some(layoutDirty)) { e.preventDefault(); e.returnValue = ''; } });

/* ---------- site tab: right-click menu ---------- */
function cloneSite(s) {
  const ns = JSON.parse(JSON.stringify({ ...s, bg: null })); ns.bg = s.bg ? { ...s.bg } : null;
  ns.id = uid(); ns.name = s.name + ' (copy)'; delete ns.removed;
  const map = {};
  for (const d of siteSw(s.id)) { const c = JSON.parse(JSON.stringify(d)); c.id = newUuid(); c.uuid = c.id; c.siteId = ns.id; map[d.id] = c.id; P.switches.push(c); }
  const lmap = {};
  for (const l of P.links.filter(l => l.siteId === s.id)) { const c = JSON.parse(JSON.stringify(l)); c.id = uid(); lmap[l.id] = c.id; c.siteId = ns.id; c.a.sw = map[c.a.sw]; c.b.sw = map[c.b.sw]; P.links.push(c); }
  for (const L of Object.values(ns.layouts || {})) {
    if (L.pos) L.pos = Object.fromEntries(Object.entries(L.pos).filter(([k]) => map[k]).map(([k, v]) => [map[k], v]));
    if (L.bend) L.bend = Object.fromEntries(Object.entries(L.bend).filter(([k]) => lmap[k]).map(([k, v]) => [lmap[k], v]));
  }
  P.sites.splice(P.sites.indexOf(s) + 1, 0, ns); P.activeSiteId = ns.id; ui.sel = null; ui.multi.clear();
  snapLayout(ns); save(); render(); toast(`Cloned to “${esc(ns.name)}” – ${Object.keys(map).length} device(s). Rename it in Site settings.`);
}
document.addEventListener('contextmenu', e => {
  const t = e.target.closest('[data-site]'); if (!t) return;
  e.preventDefault();
  const s = P.sites.find(x => x.id === t.dataset.site); if (!s) return;
  const open = () => { if (P.activeSiteId !== s.id) { P.activeSiteId = s.id; ui.sel = null; ui.multi.clear(); save(); render(); } };
  showCtx(e.clientX, e.clientY, [
    { key: 'open', label: 'Open', fn: open },
    { key: 'set', label: 'Rename / site settings…', fn: () => { open(); siteSettings(); } },
    { key: 'clone', label: 'Clone site', fn: () => cloneSite(s) },
    { key: 'del', label: 'Delete site…', cls: 'danger', fn: () => { open(); deleteSite(); } },
  ], s.name);
});
