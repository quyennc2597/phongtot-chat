// Hàm dùng chung cho các bộ test E2E (agent nhiều vai trò, giả lập WebView RN, chụp ảnh, báo cáo HTML).
import { chromium } from 'playwright-core';
import { mkdirSync, writeFileSync } from 'node:fs';
import { join } from 'node:path';

/** Tên thật của tài khoản seed — token thiếu `name` làm backend lấy userId làm tên hiển thị và GHI ĐÈ vào DB dev. */
export const SEED_NAMES = {
  'seed-broker-tuan': 'Nguyễn Minh Tuấn',
  'seed-broker-thuha': 'Trần Thu Hà',
  'seed-broker-nam': 'Lê Văn Nam',
  'seed-quocbao': 'Phạm Quốc Bảo',
  'seed-customer-hoanganh': 'Hoàng Anh',
  'seed-customer-ngocmai': 'Ngọc Mai',
  'seed-customer-duchuy': 'Đức Huy',
  'seed-host-lan': 'Nguyễn Thị Lan',
  'seed-host-thanhthu': 'Vũ Thanh Thu',
  'seed-admin-thuha': 'Thu Hà',
};

export const TIMEOUT = 15_000;
export const stamp = () => new Date().toLocaleTimeString('vi-VN', { hour12: false });
export const uniq = (label) => `${label} #${Math.random().toString(36).slice(2, 6)} ${stamp()}`;

export function createRun({ title, outDir, api, web, admin }) {
  const SHOTS = join(outDir, 'img');
  mkdirSync(SHOTS, { recursive: true });
  const results = [];
  const notes = []; // { heading, html }
  let current = null;
  let shotSeq = 0;
  const agents = [];
  let browser;

  const run = {
    api,
    web,
    admin,
    agents,
    results,
    async start() {
      browser = await chromium.launch({ channel: 'chrome', headless: !process.env.HEADED });
    },
    async step(scenario, name, fn) {
      current = { scenario, title: name, status: 'pass', detail: '', ms: 0, shots: [] };
      const t0 = Date.now();
      try {
        const detail = await fn();
        if (typeof detail === 'string' && detail) current.detail = detail;
      } catch (err) {
        current.status = 'fail';
        current.detail = String(err?.message ?? err).split('\n')[0];
      }
      current.ms = Date.now() - t0;
      results.push(current);
      const icon = { pass: 'PASS', warn: 'WARN', fail: 'FAIL' }[current.status];
      console.log(`[${icon}] ${scenario} › ${name} (${current.ms} ms)${current.detail ? ' — ' + current.detail : ''}`);
      return current.status !== 'fail';
    },
    warn(detail) {
      current.status = 'warn';
      current.detail = detail;
    },
    async shot(agent, caption, locator) {
      const file = `${String(++shotSeq).padStart(2, '0')}-${agent.key}.png`;
      if (locator) await locator.screenshot({ path: join(SHOTS, file) });
      else await agent.page.screenshot({ path: join(SHOTS, file) });
      current?.shots.push({ file: `img/${file}`, caption: `${agent.label} — ${caption}` });
    },
    note(heading, html) {
      notes.push({ heading, html });
    },
    async devToken(userId, app, name = SEED_NAMES[userId]) {
      const q = new URLSearchParams({ userId, app, ...(name ? { name } : {}) });
      const res = await fetch(`${api}/dev/token?${q}`);
      if (!res.ok) throw new Error(`/dev/token ${res.status}`);
      return unwrap(await res.json()).accessToken;
    },
    async call(agentOrUser, method, path, body) {
      const { userId, app, name } = agentOrUser;
      const res = await fetch(`${api}${path}`, {
        method,
        headers: { Authorization: `Bearer ${await run.devToken(userId, app, name)}`, 'X-App-Type': app, ...(body ? { 'Content-Type': 'application/json' } : {}) },
        body: body ? JSON.stringify(body) : undefined,
      });
      const text = await res.text();
      const json = text ? JSON.parse(text) : null;
      // Mẫu response chung (D-036): thành công → body = data; lỗi → giữ cả khối (errorCode, message…).
      return { status: res.status, body: json?.isSuccess === true ? json.data : json, raw: json };
    },
    async agent(o) {
      const a = await createAgent(browser, run, o);
      agents.push(a);
      return a;
    },
    async close() {
      await browser?.close();
    },
    writeReport(subtitle) {
      writeReport({ title, subtitle, outDir, results, notes, api, web, admin });
    },
  };
  return run;
}

const WEBVIEW_INIT = `
  window.__PT_EMBED__ = { platform: 'android', appVersion: 'e2e', bridgeVersion: 2 };
  window.__ptBridgeQueue = window.__ptBridgeQueue || [];
  if (typeof window.__ptBridgeReceive !== 'function') { window.__ptBridgeReceive = function (d) { window.__ptBridgeQueue.push(d); }; }
  window.ReactNativeWebView = { postMessage: function (s) { window.__nativePost(s); } };
  if (document.documentElement) { document.documentElement.classList.add('pt-embed'); }
`;

/** = encodeNativeToWeb của pt-bridge/native. */
export function encodeNativeToWeb(msg) {
  const literal = JSON.stringify(JSON.stringify(msg)).replace(/</g, '\\u003c').replace(/>/g, '\\u003e');
  return (
    '(function(){try{var d=' + literal +
    ';if(typeof window.__ptBridgeReceive==="function"){window.__ptBridgeReceive(d);}' +
    'else{(window.__ptBridgeQueue=window.__ptBridgeQueue||[]).push(d);}}catch(e){}})();true;'
  );
}

async function createAgent(browser, run, { key, label, userId, app, name, kind }) {
  const mobile = kind === 'webview';
  const context = await browser.newContext({
    viewport: mobile ? { width: 390, height: 844 } : { width: 1366, height: 820 },
    isMobile: mobile,
    hasTouch: mobile,
    locale: 'vi-VN',
  });
  const page = await context.newPage();
  const agent = { key, label, userId, app, name, kind, context, page, nativeInbox: [], consoleErrors: [], httpErrors: [] };
  page.on('console', (m) => {
    if (m.type() === 'error' && !m.text().startsWith('Failed to load resource')) agent.consoleErrors.push(m.text());
  });
  page.on('pageerror', (e) => agent.consoleErrors.push(e.message));
  page.on('response', (r) => {
    if (r.status() >= 400) agent.httpErrors.push(`${r.status()} ${r.request().method()} ${r.url()}`);
  });
  if (kind === 'webview') {
    await page.exposeBinding('__nativePost', (_src, raw) => {
      let msg;
      try {
        msg = JSON.parse(raw);
      } catch {
        return;
      }
      agent.nativeInbox.push(msg);
      if (msg.type === 'auth:expired') {
        setTimeout(async () => {
          const token = await run.devToken(userId, app, name);
          await agent.sendToWeb({ type: 'auth:token', token, appType: app });
        }, 0);
      }
    });
    await page.addInitScript(WEBVIEW_INIT);
    agent.sendToWeb = (msg) => page.evaluate(encodeNativeToWeb(msg));
    await page.goto(`${run.web}/?app=${app}&embed=1#/`);
  } else if (kind === 'admin') {
    await page.goto(`${run.admin}/inbox?as=${encodeURIComponent(userId)}`);
  } else {
    await page.goto(`${run.web}/?app=${app}&as=${encodeURIComponent(userId)}#/`);
  }
  return agent;
}

export const composer = (agent) => agent.page.getByLabel('Nội dung tin nhắn').last();

export async function openConversation(agent, id) {
  if (agent.kind === 'admin') {
    await agent.page.goto(`${agent.page.url().split('/inbox')[0]}/inbox/${id}?as=${encodeURIComponent(agent.userId)}`);
  } else {
    await agent.page.evaluate((cid) => (window.location.hash = `#/c/${cid}`), id);
  }
  await composer(agent).waitFor({ timeout: TIMEOUT });
}

export async function send(agent, text) {
  const box = composer(agent);
  await box.click();
  await box.fill(text);
  await box.press('Enter');
  if (agent.kind === 'webview') await agent.page.getByRole('button', { name: 'Gửi', exact: true }).last().click();
}

function writeReport({ title, subtitle, outDir, results, notes, api, web, admin }) {
  const esc = (s) => String(s).replace(/[&<>"]/g, (c) => ({ '&': '&amp;', '<': '&lt;', '>': '&gt;', '"': '&quot;' })[c]);
  const count = (s) => results.filter((r) => r.status === s).length;
  const groups = [...new Set(results.map((r) => r.scenario))];
  writeFileSync(join(outDir, 'results.json'), JSON.stringify({ date: new Date().toISOString(), api, web, admin, results }, null, 2));
  const body = groups
    .map(
      (g) =>
        `<section><h2>${esc(g)}</h2>${results
          .filter((r) => r.scenario === g)
          .map(
            (r) => `<article class="step ${r.status}"><header><span class="badge">${r.status.toUpperCase()}</span><h3>${esc(r.title)}</h3><span class="ms">${r.ms} ms</span></header>
${r.detail ? `<p class="detail">${esc(r.detail)}</p>` : ''}
${r.shots.length ? `<div class="shots">${r.shots.map((s) => `<figure><a href="${s.file}"><img src="${s.file}" alt="${esc(s.caption)}" loading="lazy"></a><figcaption>${esc(s.caption)}</figcaption></figure>`).join('')}</div>` : ''}</article>`,
          )
          .join('')}</section>`,
    )
    .join('');
  const notesHtml = notes.map((n) => `<section><h2>${esc(n.heading)}</h2>${n.html}</section>`).join('');
  writeFileSync(
    join(outDir, 'report.html'),
    `<!doctype html><html lang="vi"><head><meta charset="utf-8"><meta name="viewport" content="width=device-width,initial-scale=1">
<title>${esc(title)}</title>
<style>
:root{--bg:#f5f7f8;--card:#fff;--ink:#111827;--muted:#6b7280;--line:#e5e7eb;--pass:#0f9d58;--warn:#d97706;--fail:#dc2626}
body{margin:0;background:var(--bg);color:var(--ink);font:15px/1.5 system-ui,-apple-system,"Segoe UI",sans-serif}
main{max-width:1180px;margin:0 auto;padding:24px 16px 64px}
h1{margin:0 0 4px;font-size:26px}.sub{color:var(--muted);margin:0 0 20px}
.sum{display:flex;gap:12px;flex-wrap:wrap;margin-bottom:28px}.sum div{background:var(--card);border:1px solid var(--line);border-radius:10px;padding:10px 16px}
.sum b{font-size:22px;display:block}.sum .p b{color:var(--pass)}.sum .w b{color:var(--warn)}.sum .f b{color:var(--fail)}
h2{font-size:19px;margin:32px 0 12px}
.step{background:var(--card);border:1px solid var(--line);border-left:4px solid var(--pass);border-radius:10px;padding:12px 16px;margin:10px 0}
.step.warn{border-left-color:var(--warn)}.step.fail{border-left-color:var(--fail)}
.step header{display:flex;align-items:center;gap:10px}.step h3{font-size:15px;margin:0;flex:1}
.badge{font-size:11px;font-weight:700;color:#fff;background:var(--pass);border-radius:4px;padding:2px 6px}
.warn .badge{background:var(--warn)}.fail .badge{background:var(--fail)}
.ms{color:var(--muted);font-size:12px}.detail{margin:6px 0 0;color:#374151;font-size:14px}
.shots{display:flex;gap:12px;flex-wrap:wrap;margin-top:10px}
figure{margin:0;flex:1 1 300px;max-width:560px}figure img{width:100%;border:1px solid var(--line);border-radius:8px;display:block}
figcaption{font-size:12px;color:var(--muted);margin-top:4px}
table{border-collapse:collapse;width:100%;background:var(--card);font-size:13px}td,th{border:1px solid var(--line);padding:6px 8px;text-align:left;vertical-align:top}
code,pre{font-family:Consolas,monospace;font-size:12px}pre{background:var(--card);border:1px solid var(--line);border-radius:8px;padding:10px;overflow-x:auto}
</style></head><body><main>
<h1>${esc(title)}</h1>
<p class="sub">${esc(subtitle ?? '')} · Chạy lúc ${esc(new Date().toLocaleString('vi-VN'))} · API ${esc(api)} · chat-web ${esc(web)}${admin ? ' · admin ' + esc(admin) : ''}</p>
<div class="sum"><div class="p"><b>${count('pass')}</b>Đạt</div><div class="w"><b>${count('warn')}</b>Cảnh báo</div><div class="f"><b>${count('fail')}</b>Lỗi</div><div><b>${results.length}</b>Bước</div></div>
${body}${notesHtml}
</main></body></html>`,
  );
  console.log(`\nĐạt ${count('pass')} · Cảnh báo ${count('warn')} · Lỗi ${count('fail')}\nBáo cáo: ${join(outDir, 'report.html')}`);
}

/** Bóc `data` của mẫu response chung (D-036) — `{ isSuccess, statusCode, errorCode, message, data, errors, traceId }`. */
export function unwrap(json) {
  return json && typeof json === 'object' && 'isSuccess' in json ? json.data : json;
}
