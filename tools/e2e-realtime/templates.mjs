// Test E2E tin soạn sẵn (ADR-0025): câu hỏi gợi ý + lời chào do admin đặt, mẫu tin + lời chào riêng của môi giới.
// Chrome thật, app .NET gộp ở Development (/dev/token qua ?as=). Test dọn dữ liệu nó tạo (tắt câu hỏi thử, xoá mẫu tin, bỏ lời chào riêng).
//   BASE_URL=http://localhost:5080 node templates.mjs

import { chromium } from 'playwright-core';
import { mkdirSync, writeFileSync } from 'node:fs';
import { dirname, join, resolve } from 'node:path';
import { fileURLToPath } from 'node:url';

const HERE = dirname(fileURLToPath(import.meta.url));
const BASE = (process.env.BASE_URL ?? 'http://localhost:5080').replace(/\/$/, '');
const today = new Date().toISOString().slice(0, 10);
const OUT = resolve(process.env.OUT_DIR ?? join(HERE, '..', '..', 'docs', 'test-reports', `${today}-mau-tin`));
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
const greetingBubble = (page) => page.locator('pt-message-list pt-message-bubble', { hasText: 'Lời chào tự động' }).first();

const question = `Phòng có máy giặt không? #${tag}`;
const brokerGreeting = `Chào {ten}, mình là Tuấn #${tag} — cần tư vấn phòng cứ nhắn mình nhé!`;
const tplTitle = `Báo giá ${tag}`;
const tplBody = `Phòng giá 3,5 triệu/tháng, điện 3.800đ/số #${tag}. Bạn muốn hẹn xem lúc nào ạ?`;

try {
  // ---------------------------------------------------------------- admin
  const admin = await newPage();
  await step('Admin: trang Mẫu tin có 3 tab (Mẫu tin admin · Câu hỏi gợi ý · Lời chào) + dữ liệu mặc định', async (r) => {
    await admin.goto(`${BASE}/admin/templates?as=seed-admin-thuha`);
    await admin.getByRole('tab', { name: /Câu hỏi gợi ý/ }).click();
    await admin.locator('.pt-table tbody tr', { hasText: 'Giá điện nước?' }).waitFor({ timeout: 15_000 });
    await admin.getByRole('tab', { name: /Lời chào/ }).click();
    await admin.locator('.pt-table tbody tr', { hasText: 'Phòng Tốt Hỗ trợ' }).waitFor({ timeout: 10_000 });
    const tabs = (await admin.getByRole('tab').allTextContents()).map((t) => t.trim());
    await snap(admin, r, 'admin-greetings');
    return tabs.join(' | ');
  });

  await step('Admin bấm "Thêm" → hộp thoại → thêm câu hỏi gợi ý cho Khách hàng → hiện thành dòng trong bảng', async (r) => {
    await admin.getByRole('tab', { name: /Câu hỏi gợi ý/ }).click();
    await admin.getByRole('button', { name: 'Thêm', exact: true }).click();
    const dlg = admin.getByRole('dialog');
    await dlg.waitFor({ timeout: 5_000 });
    await snap(admin, r, 'admin-add-dialog');
    await dlg.locator('#tp-target').selectOption({ label: 'Khách hàng' });
    await dlg.locator('#tp-body').fill(question);
    await dlg.getByRole('button', { name: 'Lưu' }).click();
    await dlg.waitFor({ state: 'hidden', timeout: 10_000 });
    await admin.locator('.pt-table tbody tr', { hasText: question }).waitFor({ timeout: 10_000 });
    await snap(admin, r, 'admin-quick-added');
    return `"${question}"`;
  });

  // ---------------------------------------------------------------- khách ↔ Phòng Tốt Hỗ trợ
  const customer = await newPage();
  await step('Khách mở chat Phòng Tốt Hỗ trợ → thấy LỜI CHÀO (có tên khách) + chip câu hỏi gợi ý (có câu admin vừa thêm)', async (r) => {
    await customer.goto(`${BASE}/?app=customer&as=e2e-khach-mautin-${tag}#/`);
    await customer.locator('.empty-cta button').click();
    await customer.waitForURL(/#\/c\//, { timeout: 15_000 });
    const g = greetingBubble(customer);
    await g.waitFor({ timeout: 15_000 });
    const text = (await g.innerText()).replace(/\s+/g, ' ').trim();
    expect(text.includes('Phòng Tốt Hỗ trợ') && text.includes('e2e-khach-mautin'), `lời chào: ${text}`);
    const chips = (await customer.locator('pt-composer .chips:not(.templates) .chip').allTextContents()).map((s) => s.trim());
    expect(chips.includes(question) && chips.includes('Giá điện nước?'), `chip: ${chips.join(' | ')}`);
    expect(!(await customer.locator('pt-composer .chip.manage').count()), 'khách không được có nút Quản lý mẫu tin');
    await snap(customer, r, 'customer-greeting');
    return `"${text.slice(0, 90)}…"; ${chips.length} câu hỏi gợi ý`;
  });

  await step('Khách bấm chip câu hỏi → gửi ngay; lời chào KHÔNG thành tin (admin không thấy trong hội thoại)', async () => {
    await customer.locator('pt-composer .chip', { hasText: question }).click();
    await customer.locator('pt-message-list pt-message-bubble', { hasText: question }).waitFor({ timeout: 10_000 });
    const a = await newPage();
    await a.goto(`${BASE}/admin/inbox?as=seed-admin-thuha`);
    await a.locator('pt-conversation-item', { hasText: question }).first().click();
    await a.locator('pt-message-list', { hasText: question }).waitFor({ timeout: 15_000 });
    expect((await a.locator('pt-message-list', { hasText: 'Lời chào tự động' }).count()) === 0, 'admin thấy lời chào như một tin');
    return 'tin câu hỏi tới admin; lời chào chỉ hiện phía khách';
  });

  // ---------------------------------------------------------------- môi giới tự quản lý
  const broker = await newPage();
  await step('Môi giới Tuấn: nút "Mẫu tin của tôi" → đặt lời chào riêng + thêm mẫu tin', async (r) => {
    await broker.goto(`${BASE}/?app=broker&as=seed-broker-tuan#/`);
    await broker.getByRole('button', { name: 'Mẫu tin của tôi' }).click();
    await broker.locator('#mt-greeting').waitFor({ timeout: 15_000 });
    await broker.locator('#mt-greeting').fill(brokerGreeting);
    await broker.getByRole('button', { name: 'Lưu lời chào' }).click();
    await broker.getByRole('status').filter({ hasText: 'Đã lưu lời chào' }).waitFor({ timeout: 10_000 });
    await broker.getByRole('button', { name: 'Thêm mẫu tin' }).click();
    const dlg = broker.getByRole('dialog');
    await dlg.locator('#mt-title').fill(tplTitle);
    await dlg.locator('#mt-body').fill(tplBody);
    await dlg.getByRole('button', { name: 'Lưu mẫu tin' }).click();
    await dlg.waitFor({ state: 'hidden', timeout: 10_000 });
    await broker.locator('.pt-table tbody tr', { hasText: tplTitle }).waitFor({ timeout: 10_000 });
    await snap(broker, r, 'broker-my-templates');
    return '';
  });

  await step('Môi giới mở hội thoại → hàng "Mẫu tin:" có mẫu vừa tạo + "Quản lý"; bấm mẫu → chèn vào ô soạn (chưa gửi)', async (r) => {
    await broker.getByRole('button', { name: 'Quay lại tin nhắn' }).click();
    await broker.locator('pt-conversation-item').first().click();
    const chip = broker.locator('pt-composer .chips.templates .chip', { hasText: tplTitle });
    await chip.waitFor({ timeout: 15_000 });
    expect(await broker.locator('pt-composer .chip.manage').isVisible(), 'không thấy chip Quản lý');
    await chip.click();
    const value = await broker.locator('pt-composer textarea').inputValue();
    expect(value === tplBody, `ô soạn: ${value}`);
    await snap(broker, r, 'broker-composer-template');
    await broker.locator('pt-composer textarea').fill('');
    return 'nội dung mẫu nằm trong ô soạn để sửa trước khi gửi';
  });

  await step('Khách mới nhắn phòng của Tuấn (?room=suha-phu-my-p402) → thấy LỜI CHÀO RIÊNG của Tuấn, có tên khách', async (r) => {
    const p = await newPage();
    await p.goto(`${BASE}/?app=customer&as=e2e-khach-tuan-${tag}&room=suha-phu-my-p402#/`);
    await p.waitForURL(/#\/c\//, { timeout: 15_000 });
    const g = greetingBubble(p);
    await g.waitFor({ timeout: 15_000 });
    const text = (await g.innerText()).replace(/\s+/g, ' ').trim();
    expect(text.includes(`mình là Tuấn #${tag}`) && text.includes(`e2e-khach-tuan-${tag}`), `lời chào: ${text}`);
    await snap(p, r, 'customer-broker-greeting');
    return `"${text.slice(0, 100)}…"`;
  });

  await step('Khách không quản lý được mẫu tin (API trả 403)', async () => {
    const status = await customer.evaluate(async () => {
      const token = await window.PhongTotSession.getToken();
      const res = await fetch('/api/templates/mine', {
        method: 'POST',
        headers: { Authorization: `Bearer ${token}`, 'X-App-Type': 'customer', 'Content-Type': 'application/json' },
        body: JSON.stringify({ title: 'x', body: 'y' }),
      });
      return res.status;
    });
    expect(status === 403, `HTTP ${status}`);
    return 'HTTP 403';
  });

  await step('Dọn dữ liệu thử: môi giới xoá mẫu tin (hộp xác nhận), bỏ lời chào riêng; admin sửa (tắt) rồi xoá câu hỏi thử', async (r) => {
    await broker.goto(`${BASE}/?app=broker&as=seed-broker-tuan#/mau-tin`);
    await broker.locator('.pt-table tbody tr', { hasText: tplTitle }).getByRole('button', { name: /Xoá/ }).click();
    await broker.getByRole('dialog').getByRole('button', { name: 'Xoá', exact: true }).click();
    await broker.locator('.pt-table tbody tr', { hasText: tplTitle }).waitFor({ state: 'detached', timeout: 10_000 });
    await broker.locator('#mt-greeting').fill('');
    await broker.getByRole('button', { name: 'Lưu lời chào' }).click();
    await broker.getByRole('status').filter({ hasText: 'Đã bỏ lời chào riêng' }).waitFor({ timeout: 10_000 });
    await admin.goto(`${BASE}/admin/templates?as=seed-admin-thuha`);
    await admin.getByRole('tab', { name: /Câu hỏi gợi ý/ }).click();
    const row = admin.locator('.pt-table tbody tr', { hasText: question });
    await row.getByRole('button', { name: /Sửa/ }).click();
    const dlg = admin.getByRole('dialog');
    await dlg.getByRole('checkbox', { name: 'Đang dùng' }).uncheck();
    await dlg.getByRole('button', { name: 'Lưu' }).click();
    await admin.locator('.pt-table tbody tr.pt-table__off', { hasText: question }).waitFor({ timeout: 10_000 });
    await row.getByRole('button', { name: /Xoá/ }).click();
    await snap(admin, r, 'admin-delete-confirm');
    await admin.getByRole('dialog').getByRole('button', { name: 'Xoá', exact: true }).click();
    await row.waitFor({ state: 'detached', timeout: 10_000 });
    return 'sửa → dòng mờ "Tắt"; xoá → dòng biến mất';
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
  `<!doctype html><meta charset="utf-8"><title>Tin soạn sẵn — ${today}</title>
<style>body{font:14px system-ui;margin:24px;max-width:1100px}td{vertical-align:top;padding:8px;border-bottom:1px solid #ddd}
.fail td:first-child{color:#c00}.pass td:first-child{color:#080}.d{color:#666;margin:4px 0}img{max-width:420px;border:1px solid #ccc;margin-top:6px}</style>
<h1>Tin soạn sẵn: câu hỏi gợi ý, lời chào, mẫu tin môi giới — ${pass}/${results.length} đạt</h1><p>${BASE} · ${new Date().toLocaleString('vi-VN')}</p>
<table>${rows}</table>`,
);
console.log(`\n${pass}/${results.length} đạt · Báo cáo: ${join(OUT, 'report.html')}`);
process.exit(pass === results.length ? 0 : 1);
