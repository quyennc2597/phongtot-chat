// Test E2E: KHÁCH HÀNG MỚI (chưa có hội thoại nào) bắt đầu chat — Phòng Tốt Hỗ trợ, môi giới theo phòng,
// phòng chưa có môi giới → mặc định Phòng Tốt Hỗ trợ. Chrome thật, app .NET gộp ở Development (/dev/token qua ?as=).
//   BASE_URL=http://localhost:5080 node customer-start.mjs

import { chromium } from 'playwright-core';
import { mkdirSync, writeFileSync } from 'node:fs';
import { dirname, join, resolve } from 'node:path';
import { fileURLToPath } from 'node:url';

const HERE = dirname(fileURLToPath(import.meta.url));
const BASE = (process.env.BASE_URL ?? 'http://localhost:5080').replace(/\/$/, '');
const today = new Date().toISOString().slice(0, 10);
const OUT = resolve(process.env.OUT_DIR ?? join(HERE, '..', '..', 'docs', 'test-reports', `${today}-khach-bat-dau-chat`));
const SHOTS = join(OUT, 'img');
mkdirSync(SHOTS, { recursive: true });

const results = [];
let seq = 0;
const tag = Math.random().toString(36).slice(2, 6);

async function step(title, fn) {
  const t0 = Date.now();
  const r = { title, status: 'pass', detail: '', ms: 0, shot: null };
  try {
    r.detail = (await fn(r)) ?? '';
  } catch (err) {
    r.status = 'fail';
    r.detail = String(err?.message ?? err).split('\n')[0];
  }
  r.ms = Date.now() - t0;
  results.push(r);
  console.log(`[${r.status === 'pass' ? 'PASS' : 'FAIL'}] ${title} (${r.ms} ms)${r.detail ? ' — ' + r.detail : ''}`);
}

async function snap(page, r, name) {
  const file = `${String(++seq).padStart(2, '0')}-${name}.png`;
  await page.screenshot({ path: join(SHOTS, file) });
  r.shot = file;
}

function expect(cond, msg) {
  if (!cond) throw new Error(msg);
}

const browser = await chromium.launch({ channel: 'chrome', headless: !process.env.HEADED });
const jsErrors = [];
const newPage = async (viewport = { width: 1280, height: 800 }) => {
  const page = await (await browser.newContext({ viewport })).newPage();
  page.on('pageerror', (e) => jsErrors.push(e.message));
  return page;
};
const headerName = (page) => page.locator('pt-conversation-header .name').first();

try {
  const userId = `e2e-khach-moi-${tag}`;
  const customer = await newPage();

  await step('Khách mới, danh sách trống → có nút "Nhắn Phòng Tốt Hỗ trợ" (máy tính) + hướng dẫn nhắn môi giới', async (r) => {
    await customer.goto(`${BASE}/?app=customer&as=${userId}#/`);
    await customer.locator('pt-inbox-page').waitFor({ timeout: 15_000 });
    const cta = customer.locator('.empty-cta button', { hasText: 'Nhắn Phòng Tốt Hỗ trợ' });
    await cta.waitFor({ timeout: 15_000 });
    expect(await customer.getByRole('button', { name: 'Nhắn Phòng Tốt Hỗ trợ' }).first().isVisible(), 'không thấy nút ở đầu danh sách');
    const hint = (await customer.locator('.empty-cta p').innerText()).trim();
    expect(hint.includes('Nhắn môi giới'), `hướng dẫn: ${hint}`);
    await snap(customer, r, 'empty-cta');
    return 'nút ở đầu danh sách + nút giữa danh sách trống';
  });

  const msg = `Em cần hỗ trợ #${tag}`;
  await step('Bấm "Nhắn Phòng Tốt Hỗ trợ" → mở hội thoại với Phòng Tốt Hỗ trợ, gửi tin', async (r) => {
    await customer.locator('.empty-cta button').click();
    await customer.waitForURL(/#\/c\//, { timeout: 15_000 });
    await headerName(customer).waitFor({ timeout: 15_000 });
    const name = (await headerName(customer).innerText()).trim();
    expect(name.includes('Phòng Tốt'), `đang nhắn với: ${name}`);
    await customer.locator('pt-composer textarea').fill(msg);
    await customer.keyboard.press('Enter');
    await customer.locator('pt-message-list', { hasText: msg }).waitFor({ timeout: 10_000 });
    await snap(customer, r, 'support-chat');
    return `đang nhắn với "${name}"`;
  });

  await step('Admin (Thu Hà) thấy tin của khách mới trong Hộp thư (realtime)', async () => {
    const admin = await newPage();
    await admin.goto(`${BASE}/admin/inbox?as=seed-admin-thuha`);
    await admin.locator('pt-admin-inbox-page').waitFor({ timeout: 15_000 });
    await admin.locator('pt-conversation-item', { hasText: msg }).first().waitFor({ timeout: 15_000 });
    return 'hội thoại hỗ trợ xuất hiện trong hộp thư admin';
  });

  await step('Khách mở link phòng CÓ môi giới (?room=suha-phu-my-p402) → nhắn đúng môi giới phụ trách', async (r) => {
    const p = await newPage();
    await p.goto(`${BASE}/?app=customer&as=e2e-khach-phong-${tag}&room=suha-phu-my-p402#/`);
    await p.waitForURL(/#\/c\//, { timeout: 15_000 });
    await headerName(p).waitFor({ timeout: 15_000 });
    const name = (await headerName(p).innerText()).trim();
    expect(name.includes('Tuấn'), `đang nhắn với: ${name}`);
    await snap(p, r, 'room-broker');
    return `"${name}" (môi giới phòng P.402)`;
  });

  await step('Khách mở link phòng CHƯA có môi giới (?room=cau-giay-p101) → mặc định Phòng Tốt Hỗ trợ, giữ ngữ cảnh phòng', async (r) => {
    const p = await newPage();
    await p.goto(`${BASE}/?app=customer&as=e2e-khach-phong2-${tag}&room=cau-giay-p101#/`);
    await p.waitForURL(/#\/c\//, { timeout: 15_000 });
    await headerName(p).waitFor({ timeout: 15_000 });
    const name = (await headerName(p).innerText()).trim();
    expect(name.includes('Phòng Tốt'), `đang nhắn với: ${name}`);
    await snap(p, r, 'room-no-broker');
    return `"${name}"`;
  });

  await step('Điện thoại (375px): nút ✎ ở đầu danh sách mở Phòng Tốt Hỗ trợ', async (r) => {
    const p = await newPage({ width: 375, height: 812 });
    await p.goto(`${BASE}/?app=customer&as=e2e-khach-dt-${tag}#/`);
    await p.locator('pt-inbox-page').waitFor({ timeout: 15_000 });
    await p.locator('.head .compose').click();
    await p.waitForURL(/#\/c\//, { timeout: 15_000 });
    await headerName(p).waitFor({ timeout: 15_000 });
    const name = (await headerName(p).innerText()).trim();
    expect(name.includes('Phòng Tốt'), `đang nhắn với: ${name}`);
    await snap(p, r, 'phone-support');
    return '';
  });

  await step('Không có lỗi JavaScript', async () => {
    expect(jsErrors.length === 0, jsErrors.slice(0, 2).join(' | '));
    return '';
  });
} finally {
  await browser.close();
}

const pass = results.filter((r) => r.status === 'pass').length;
writeFileSync(join(OUT, 'results.json'), JSON.stringify({ base: BASE, date: new Date().toISOString(), results }, null, 2));
const rows = results
  .map(
    (r) =>
      `<tr class="${r.status}"><td>${r.status === 'pass' ? '✔' : '✘'}</td><td>${r.title}<div class="d">${r.detail}</div>${
        r.shot ? `<img src="img/${r.shot}" alt="">` : ''
      }</td><td>${r.ms} ms</td></tr>`,
  )
  .join('\n');
writeFileSync(
  join(OUT, 'report.html'),
  `<!doctype html><meta charset="utf-8"><title>Khách bắt đầu chat — ${today}</title>
<style>body{font:14px system-ui;margin:24px;max-width:1100px}td{vertical-align:top;padding:8px;border-bottom:1px solid #ddd}
.fail td:first-child{color:#c00}.pass td:first-child{color:#080}.d{color:#666;margin:4px 0}img{max-width:420px;border:1px solid #ccc;margin-top:6px}</style>
<h1>Khách hàng mới bắt đầu chat — ${pass}/${results.length} đạt</h1><p>${BASE} · ${new Date().toLocaleString('vi-VN')}</p>
<table>${rows}</table>`,
);
console.log(`\n${pass}/${results.length} đạt · Báo cáo: ${join(OUT, 'report.html')}`);
process.exit(pass === results.length ? 0 : 1);
