// Test E2E đăng nhập web bằng tài khoản Phòng Tốt (web chat + admin) trên Chrome thật — ADR-0023.
// MỌI loại tài khoản (khách thuê, môi giới, chủ nhà, admin) đăng nhập được ở cả / và /admin/; phiên giữ bằng cookie HttpOnly.
//
// Chạy (app .NET gộp ở Development — backend dev đăng nhập bằng tài khoản seed, mật khẩu bất kỳ):
//   BASE_URL=http://localhost:5080 node login.mjs
// Lưu ý: POST /api/auth/login giới hạn 10 lần / 5 phút / IP — bộ test dùng 8 lần.

import { chromium } from 'playwright-core';
import { mkdirSync, writeFileSync } from 'node:fs';
import { dirname, join, resolve } from 'node:path';
import { fileURLToPath } from 'node:url';

const HERE = dirname(fileURLToPath(import.meta.url));
const BASE = (process.env.BASE_URL ?? 'http://localhost:5080').replace(/\/$/, '');
const today = new Date().toISOString().slice(0, 10);
const OUT = resolve(process.env.OUT_DIR ?? join(HERE, '..', '..', 'docs', 'test-reports', `${today}-dang-nhap`));
const SHOTS = join(OUT, 'img');
mkdirSync(SHOTS, { recursive: true });

const results = [];
let seq = 0;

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

/** Ghi lại X-App-Type của các request /api/ (trừ /api/auth) để kiểm tra vai trò đã chọn. */
function trackAppType(page) {
  const seen = new Set();
  page.on('request', (req) => {
    const u = req.url();
    if (u.includes('/api/') && !u.includes('/api/auth/')) {
      const h = req.headers()['x-app-type'];
      if (h) seen.add(h);
    }
  });
  return seen;
}

async function fillLogin(page, user, pass = 'mat-khau-bat-ky') {
  await page.locator('#pt-login-user').fill(user);
  await page.locator('#pt-login-pass').fill(pass);
  await page.getByRole('button', { name: 'Đăng nhập', exact: true }).click();
}

/** Mở menu tài khoản (avatar + tên) rồi bấm "Đăng xuất". */
async function logoutVia(page) {
  await page.locator('pt-account-menu:visible .trigger').click();
  await page.getByRole('menuitem', { name: 'Đăng xuất' }).click();
}

const roleButton = (page, label) => page.locator('pt-login-page .role', { has: page.locator('strong', { hasText: label }) });

const browser = await chromium.launch({ channel: 'chrome', headless: !process.env.HEADED });
const jsErrors = [];
const newPage = async (viewport = { width: 1280, height: 800 }) => {
  const ctx = await browser.newContext({ viewport });
  const page = await ctx.newPage();
  page.on('pageerror', (e) => jsErrors.push(e.message));
  return page;
};

try {
  // ---------------------------------------------------------------- web chat
  const web = await newPage();
  await step('Web chat: chưa đăng nhập → hiện màn đăng nhập (không vào thẳng chat)', async (r) => {
    await web.goto(`${BASE}/`);
    await web.locator('#pt-login-user').waitFor({ timeout: 15_000 });
    expect((await web.locator('pt-inbox-page').count()) === 0, 'app chat đã khởi động khi chưa đăng nhập');
    await snap(web, r, 'web-login');
    return 'form "Số điện thoại hoặc tên đăng nhập" + "Mật khẩu"';
  });

  await step('Sai tài khoản → báo lỗi của Phòng Tốt, vẫn ở màn đăng nhập', async (r) => {
    await fillLogin(web, 'khong-ton-tai');
    const err = web.locator('pt-login-page .error');
    await err.waitFor({ timeout: 10_000 });
    const text = (await err.textContent())?.trim();
    expect(text && text.length > 0, 'không có thông báo lỗi');
    await snap(web, r, 'web-login-error');
    return `"${text}"`;
  });

  await step('KHÁCH HÀNG ("hoanganh", 1 vai trò) → vào thẳng danh sách tin nhắn, X-App-Type = customer', async () => {
    const seen = trackAppType(web);
    await fillLogin(web, 'hoanganh');
    await web.locator('pt-inbox-page').waitFor({ timeout: 15_000 });
    await web.locator('pt-conversation-item').first().waitFor({ timeout: 15_000 });
    expect((await web.locator('pt-login-page').count()) === 0, 'màn đăng nhập chưa được gỡ');
    expect(seen.has('customer') && seen.size === 1, `X-App-Type = ${[...seen].join(',')}`);
    return 'không hỏi vai trò; danh sách hội thoại tải được';
  });

  await step('Tải lại trang → vẫn đăng nhập (cookie HttpOnly); JS không đọc được token', async () => {
    await web.reload();
    await web.locator('pt-inbox-page').waitFor({ timeout: 15_000 });
    expect((await web.locator('pt-login-page').count()) === 0, 'lại hiện màn đăng nhập');
    const stored = await web.evaluate(() => JSON.stringify(localStorage) + JSON.stringify(sessionStorage) + document.cookie);
    expect(!/eyJ[A-Za-z0-9_-]{10,}/.test(stored), 'JS đọc được JWT');
    const c = (await web.context().cookies()).find((x) => x.name === 'pt_chat_session');
    expect(c && c.httpOnly && c.sameSite === 'Strict' && c.path === '/api/auth', `cookie: ${JSON.stringify(c)}`);
    return 'cookie pt_chat_session: HttpOnly, SameSite=Strict, Path=/api/auth';
  });

  await step('Menu tài khoản trên header hiện tên + vai trò; Đăng xuất → màn đăng nhập; tải lại vẫn ở màn đăng nhập', async (r) => {
    await web.locator('pt-account-menu:visible .trigger').click();
    const who = (await web.locator('pt-account-menu .who').innerText()).replace(/s+/g, ' ').trim();
    expect(who.includes('Hoàng Anh') && who.includes('Khách thuê'), `menu: ${who}`);
    await snap(web, r, 'web-account-menu');
    await web.getByRole('menuitem', { name: 'Đăng xuất' }).click();
    await web.locator('#pt-login-user').waitFor({ timeout: 15_000 });
    await web.reload();
    await web.locator('#pt-login-user').waitFor({ timeout: 15_000 });
    expect(!(await web.context().cookies()).some((x) => x.name === 'pt_chat_session'), 'cookie phiên còn');
    return `menu: "${who}"; cookie đã xoá`;
  });

  await step('MÔI GIỚI + CHỦ NHÀ ("quocbao") → màn chọn vai trò (Khách thuê · Môi giới · Chủ nhà)', async (r) => {
    await fillLogin(web, 'quocbao');
    await web.getByRole('heading', { name: 'Chọn vai trò' }).waitFor({ timeout: 15_000 });
    const labels = (await web.locator('pt-login-page .role strong').allTextContents()).map((s) => s.trim());
    expect(
      labels.includes('Khách thuê') && labels.includes('Môi giới') && labels.includes('Chủ nhà') && labels.length === 3,
      `vai trò: ${labels.join(', ')}`,
    );
    await snap(web, r, 'web-choose-role');
    return labels.join(' · ');
  });

  await step('Chọn "Môi giới" → chat với X-App-Type = broker; tải lại giữ đúng vai trò', async () => {
    const seen = trackAppType(web);
    await roleButton(web, /^Môi giới$/).click();
    await web.locator('pt-inbox-page').waitFor({ timeout: 15_000 });
    await web.waitForTimeout(1200);
    expect(seen.has('broker') && seen.size === 1, `X-App-Type = ${[...seen].join(',')}`);
    seen.clear();
    await web.reload();
    await web.locator('pt-inbox-page').waitFor({ timeout: 15_000 });
    await web.waitForTimeout(1200);
    expect((await web.locator('pt-login-page').count()) === 0, 'hỏi lại đăng nhập / vai trò');
    expect(seen.has('broker') && seen.size === 1, `sau tải lại X-App-Type = ${[...seen].join(',')}`);
    return 'vai trò nhớ ở cookie HttpOnly pt_chat_app (không phải token)';
  });

  // ---------------------------------------------------------------- admin
  const adminUser = await newPage();
  await step('ADMIN đăng nhập ở web chat ("thuha.admin") → chọn "Quản trị" → sang /admin/ không phải đăng nhập lại', async (r) => {
    await adminUser.goto(`${BASE}/`);
    await fillLogin(adminUser, 'thuha.admin');
    await adminUser.getByRole('heading', { name: 'Chọn vai trò' }).waitFor({ timeout: 15_000 });
    const labels = (await adminUser.locator('pt-login-page .role strong').allTextContents()).map((s) => s.trim());
    expect(labels.some((l) => l.startsWith('Quản trị')), `vai trò: ${labels.join(', ')}`);
    await snap(adminUser, r, 'web-choose-admin');
    await roleButton(adminUser, /^Quản trị/).click();
    await adminUser.waitForURL(/\/admin\//, { timeout: 15_000 });
    await adminUser.locator('pt-admin-inbox-page').waitFor({ timeout: 15_000 });
    await adminUser.locator('pt-conversation-item').first().waitFor({ timeout: 15_000 });
    expect((await adminUser.locator('pt-login-page').count()) === 0, 'admin lại hỏi đăng nhập');
    return `vai trò: ${labels.join(' · ')} → Hộp thư admin`;
  });

  const admin = await newPage();
  await step('/admin/: chưa đăng nhập → màn đăng nhập "Quản trị chat"', async (r) => {
    await admin.goto(`${BASE}/admin/`);
    await admin.locator('#pt-login-user').waitFor({ timeout: 15_000 });
    expect((await admin.locator('pt-admin-inbox-page').count()) === 0, 'admin đã khởi động khi chưa đăng nhập');
    await snap(admin, r, 'admin-login');
    return '';
  });

  await step('KHÁCH HÀNG đăng nhập ở /admin/ ("hoanganh") → đăng nhập được, sang web chat với vai trò khách', async (r) => {
    const seen = trackAppType(admin);
    await fillLogin(admin, 'hoanganh');
    await admin.locator('pt-inbox-page').waitFor({ timeout: 15_000 });
    await admin.waitForTimeout(1200);
    expect(!new URL(admin.url()).pathname.startsWith('/admin'), `vẫn ở ${admin.url()}`);
    expect(seen.has('customer') && !seen.has('admin'), `X-App-Type = ${[...seen].join(',')}`);
    await snap(admin, r, 'admin-customer-redirect');
    return 'không vào giao diện quản trị; chat với tư cách khách';
  });

  await step('ADMIN đăng nhập thẳng ở /admin/ → Hộp thư; menu tài khoản ở sidebar → Đăng xuất về màn đăng nhập', async (r) => {
    const p = await newPage();
    await p.goto(`${BASE}/admin/`);
    await fillLogin(p, 'thuha.admin');
    await p.locator('pt-admin-inbox-page').waitFor({ timeout: 15_000 });
    await p.locator('pt-account-menu .trigger').click();
    await p.getByRole('menuitem', { name: 'Đăng xuất' }).waitFor();
    await snap(p, r, 'admin-account-menu');
    await p.getByRole('menuitem', { name: 'Đăng xuất' }).click();
    await p.locator('#pt-login-user').waitFor({ timeout: 15_000 });
    return 'đã đăng xuất khỏi admin';
  });

  await step('Điện thoại (375px): màn đăng nhập không tràn; menu tài khoản ở đầu danh sách → Đăng xuất', async (r) => {
    const phone = await newPage({ width: 375, height: 812 });
    await phone.goto(`${BASE}/`);
    await phone.locator('#pt-login-user').waitFor({ timeout: 15_000 });
    const overflow = await phone.evaluate(() => document.documentElement.scrollWidth - window.innerWidth);
    expect(overflow <= 0, `tràn ${overflow}px`);
    await fillLogin(phone, 'lan.host');
    // Chủ nhà luôn có thêm vai trò Khách thuê → chọn vai trò.
    await roleButton(phone, /^Chủ nhà$/).click();
    await phone.locator('pt-inbox-page').waitFor({ timeout: 15_000 });
    await phone.locator('pt-account-menu:visible .trigger').click();
    await snap(phone, r, 'phone-account-menu');
    await phone.getByRole('menuitem', { name: 'Đăng xuất' }).click();
    await phone.locator('#pt-login-user').waitFor({ timeout: 15_000 });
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
  `<!doctype html><meta charset="utf-8"><title>Đăng nhập web — ${today}</title>
<style>body{font:14px system-ui;margin:24px;max-width:1100px}td{vertical-align:top;padding:8px;border-bottom:1px solid #ddd}
.fail td:first-child{color:#c00}.pass td:first-child{color:#080}.d{color:#666;margin:4px 0}img{max-width:420px;border:1px solid #ccc;margin-top:6px}</style>
<h1>Đăng nhập web bằng tài khoản Phòng Tốt — ${pass}/${results.length} đạt</h1><p>${BASE} · ${new Date().toLocaleString('vi-VN')}</p>
<table>${rows}</table>`,
);
console.log(`\n${pass}/${results.length} đạt · Báo cáo: ${join(OUT, 'report.html')}`);
process.exit(pass === results.length ? 0 : 1);
