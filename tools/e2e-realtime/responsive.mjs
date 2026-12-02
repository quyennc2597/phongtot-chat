// Kiểm tra RESPONSIVE: chụp mọi màn (web chat + admin) ở 4 cỡ màn hình, phát hiện tràn ngang / phần tử bị cắt.
// Chạy: BASE_URL=http://localhost:5082 node responsive.mjs   (app .NET gộp: web ở /, admin ở /admin/)
import { chromium } from 'playwright-core';
import { mkdirSync, writeFileSync } from 'node:fs';
import { join, resolve, dirname } from 'node:path';
import { fileURLToPath } from 'node:url';
import { SEED_NAMES, unwrap } from './lib.mjs';

const HERE = dirname(fileURLToPath(import.meta.url));
const BASE = process.env.BASE_URL ?? 'http://localhost:5080';
const today = new Date().toISOString().slice(0, 10);
const OUT = resolve(process.env.OUT_DIR ?? join(HERE, '..', '..', 'docs', 'test-reports', `${today}-responsive`));
mkdirSync(join(OUT, 'img'), { recursive: true });

const SIZES = [
  { key: 'phone', label: 'Điện thoại 375×812', width: 375, height: 812, mobile: true },
  { key: 'tablet', label: 'Tablet 768×1024', width: 768, height: 1024, mobile: true },
  { key: 'laptop', label: 'Laptop nhỏ 1024×768', width: 1024, height: 768, mobile: false },
  { key: 'desktop', label: 'Desktop 1366×820', width: 1366, height: 820, mobile: false },
];

async function apiToken(userId, app) {
  const q = new URLSearchParams({ userId, app, ...(SEED_NAMES[userId] ? { name: SEED_NAMES[userId] } : {}) });
  const r = await fetch(`${BASE}/dev/token?${q}`);
  return unwrap(await r.json()).accessToken;
}

async function firstConversation(userId, app) {
  const t = await apiToken(userId, app);
  const r = await fetch(`${BASE}/api/conversations?limit=5`, { headers: { Authorization: `Bearer ${t}`, 'X-App-Type': app } });
  return unwrap(await r.json()).items[0]?.id;
}

const webConv = await firstConversation('seed-customer-hoanganh', 'customer');
const adminConv = await firstConversation('seed-admin-thuha', 'admin');
const SCREENS = [
  { key: 'web-list', label: 'Web chat – danh sách', url: `${BASE}/?app=customer&as=seed-customer-hoanganh#/` },
  { key: 'web-chat', label: 'Web chat – hội thoại', url: `${BASE}/?app=customer&as=seed-customer-hoanganh#/c/${webConv}` },
  { key: 'admin-inbox', label: 'Admin – hộp thư', url: `${BASE}/admin/inbox?as=seed-admin-thuha` },
  { key: 'admin-chat', label: 'Admin – hội thoại', url: `${BASE}/admin/inbox/${adminConv}?as=seed-admin-thuha` },
  { key: 'admin-monitor', label: 'Admin – giám sát', url: `${BASE}/admin/monitor?as=seed-admin-thuha` },
  { key: 'admin-flags', label: 'Admin – bị gắn cờ', url: `${BASE}/admin/flags?as=seed-admin-thuha` },
  { key: 'admin-broadcasts', label: 'Admin – thông báo hàng loạt', url: `${BASE}/admin/broadcasts?as=seed-admin-thuha` },
  { key: 'admin-templates', label: 'Admin – mẫu tin', url: `${BASE}/admin/templates?as=seed-admin-thuha` },
];

const browser = await chromium.launch({ channel: 'chrome', headless: !process.env.HEADED });
const results = [];
try {
  for (const s of SCREENS) {
    for (const z of SIZES) {
      const ctx = await browser.newContext({ viewport: { width: z.width, height: z.height }, isMobile: z.mobile, hasTouch: z.mobile, locale: 'vi-VN' });
      const page = await ctx.newPage();
      const errors = [];
      page.on('pageerror', (e) => errors.push(e.message));
      await page.goto(s.url);
      await page.waitForTimeout(2500);
      // Tràn ngang: trang rộng hơn màn hình, hoặc phần tử hiển thị lòi ra ngoài mép phải.
      const check = await page.evaluate(() => {
        const vw = document.documentElement.clientWidth;
        const docOverflow = document.documentElement.scrollWidth - vw;
        const offenders = [];
        for (const el of document.querySelectorAll('body *')) {
          const r = el.getBoundingClientRect();
          const st = getComputedStyle(el);
          if (r.width === 0 || r.height === 0 || st.visibility === 'hidden' || st.position === 'fixed') continue;
          if (r.right > vw + 2 || r.left < -2) {
            // bỏ qua phần tử nằm trong vùng cuộn ngang có chủ đích (chips, thumbs…)
            let p = el.parentElement;
            let inScroller = false;
            while (p) {
              const ps = getComputedStyle(p);
              if ((ps.overflowX === 'auto' || ps.overflowX === 'scroll' || ps.overflowX === 'hidden') && p.getBoundingClientRect().right <= vw + 2) {
                inScroller = true;
                break;
              }
              p = p.parentElement;
            }
            if (!inScroller) offenders.push(`${el.tagName.toLowerCase()}${el.className && typeof el.className === 'string' ? '.' + el.className.trim().split(/\s+/).join('.') : ''} (${Math.round(r.left)}→${Math.round(r.right)})`);
          }
        }
        return { docOverflow, offenders: offenders.slice(0, 6), count: offenders.length };
      });
      const file = `img/${s.key}-${z.key}.png`;
      await page.screenshot({ path: join(OUT, file) });
      const ok = check.docOverflow <= 2 && check.count === 0 && errors.length === 0;
      results.push({ screen: s.label, size: z.label, ok, file, ...check, errors });
      console.log(`[${ok ? 'OK  ' : 'LỖI '}] ${s.label} @ ${z.label}${ok ? '' : ` — tràn ${check.docOverflow}px, ${check.count} phần tử ra ngoài: ${check.offenders.join(', ')}${errors.length ? ' JS: ' + errors[0] : ''}`}`);
      await ctx.close();
    }
  }
  // ---------------------------------------------------------------- thao tác trên màn nhỏ
  const flows = [];
  async function flow(name, size, fn) {
    const ctx = await browser.newContext({ viewport: { width: size.width, height: size.height }, isMobile: size.mobile, hasTouch: size.mobile, locale: 'vi-VN' });
    const page = await ctx.newPage();
    const shots = [];
    const shot = async (caption) => {
      const file = `img/flow-${flows.length + 1}-${shots.length + 1}.png`;
      await page.screenshot({ path: join(OUT, file) });
      shots.push({ file, caption });
    };
    let ok = true;
    let detail = '';
    try {
      detail = (await fn(page, shot)) ?? '';
    } catch (e) {
      ok = false;
      detail = String(e.message ?? e).split('\n')[0];
    }
    flows.push({ name: `${name} (${size.label})`, ok, detail, shots });
    console.log(`[${ok ? 'OK  ' : 'LỖI '}] ${name} (${size.label})${detail ? ' — ' + detail : ''}`);
    await ctx.close();
  }
  const [phone, tablet, laptop] = SIZES;

  await flow('Admin điện thoại: bấm ☰ mở menu, chọn "Bị gắn cờ"', phone, async (page, shot) => {
    await page.goto(`${BASE}/admin/inbox?as=seed-admin-thuha`);
    const menu = page.getByRole('navigation', { name: 'Quản trị' });
    if (await menu.isVisible()) throw new Error('Menu đang mở sẵn trên điện thoại');
    await page.getByRole('button', { name: 'Mở menu' }).click();
    await menu.waitFor({ state: 'visible' });
    await page.waitForTimeout(300);
    await shot('bấm ☰: menu trượt ra');
    await menu.getByRole('link', { name: /Bị gắn cờ/ }).click();
    await page.waitForURL(/\/admin\/flags/);
    await page.waitForTimeout(500);
    if (await menu.isVisible()) throw new Error('Menu không tự đóng sau khi chọn');
    await shot('đã sang "Bị gắn cờ", menu tự đóng');
    return 'menu mở/đóng đúng, điều hướng được';
  });

  await flow('Admin tablet: danh sách → bấm hội thoại → ← quay lại', tablet, async (page, shot) => {
    await page.goto(`${BASE}/admin/inbox?as=seed-admin-thuha`);
    const item = page.locator('pt-conversation-item').first();
    await item.waitFor();
    await shot('một cột: chỉ danh sách');
    await item.click();
    const back = page.getByRole('button', { name: 'Quay lại danh sách' });
    await back.waitFor({ state: 'visible' });
    if (await page.locator('section.list').isVisible()) throw new Error('Danh sách vẫn hiện khi mở hội thoại');
    await page.waitForTimeout(800);
    await shot('mở hội thoại: chiếm toàn bộ, có nút ←');
    await back.click();
    await item.waitFor({ state: 'visible' });
    return 'chuyển qua lại danh sách ↔ hội thoại đúng';
  });

  await flow('Admin laptop nhỏ: bấm ⓘ mở cột thông tin, Esc đóng', laptop, async (page, shot) => {
    await page.goto(`${BASE}/admin/inbox/${adminConv}?as=seed-admin-thuha`);
    const side = page.getByRole('complementary', { name: 'Thông tin người đang nhắn' });
    await page.getByRole('button', { name: 'Thông tin người đang nhắn' }).waitFor();
    if (await side.isVisible()) throw new Error('Cột thông tin hiện sẵn ở 1024px');
    await page.getByRole('button', { name: 'Thông tin người đang nhắn' }).click();
    await side.waitFor({ state: 'visible' });
    await page.waitForTimeout(300);
    await shot('bấm ⓘ: ngăn thông tin trượt ra');
    const focused = await page.evaluate(() => document.activeElement?.getAttribute('aria-label'));
    if (focused !== 'Đóng thông tin') throw new Error(`Focus không vào ngăn thông tin (đang ở: ${focused})`);
    await page.keyboard.press('Escape');
    await side.waitFor({ state: 'hidden' });
    return 'mở bằng ⓘ, focus vào ngăn, Esc đóng';
  });

  await flow('Admin điện thoại: soạn & gửi tin trong hội thoại', phone, async (page, shot) => {
    await page.goto(`${BASE}/admin/inbox/${adminConv}?as=seed-admin-thuha`);
    const box = page.getByLabel('Nội dung tin nhắn').last();
    await box.waitFor();
    const text = `Tin thử responsive ${Date.now() % 10000}`;
    await box.fill(text);
    await box.press('Enter');
    await page.locator('pt-message-bubble', { hasText: text }).last().waitFor();
    await page.waitForTimeout(500);
    await shot('gửi tin trên điện thoại');
    return 'gửi được, ô soạn tin không bị che';
  });
  writeFileSync(join(OUT, 'flows.json'), JSON.stringify(flows, null, 2));
  globalThis.__flows = flows;
} finally {
  await browser.close();
}

const esc = (t) => String(t).replace(/[&<>"]/g, (c) => ({ '&': '&amp;', '<': '&lt;', '>': '&gt;', '"': '&quot;' })[c]);
const bad = results.filter((r) => !r.ok).length;
writeFileSync(join(OUT, 'results.json'), JSON.stringify(results, null, 2));
writeFileSync(
  join(OUT, 'report.html'),
  `<!doctype html><html lang="vi"><head><meta charset="utf-8"><meta name="viewport" content="width=device-width,initial-scale=1"><title>Kiểm tra responsive</title>
<style>body{margin:0;font:14px/1.5 system-ui,sans-serif;background:#f5f7f8;color:#111827}main{max-width:1400px;margin:0 auto;padding:24px 16px}
h1{font-size:24px;margin:0 0 4px}.sub{color:#6b7280;margin:0 0 20px}h2{font-size:18px;margin:28px 0 10px}
.row{display:flex;gap:12px;align-items:flex-start;overflow-x:auto;padding-bottom:8px}figure{margin:0;flex:none;background:#fff;border:1px solid #e5e7eb;border-radius:8px;padding:8px}
figure.bad{border:2px solid #dc2626}figure img{display:block;height:360px;width:auto;border:1px solid #e5e7eb}figcaption{font-size:12px;color:#374151;margin-top:6px;max-width:300px}
.ok{color:#0f9d58;font-weight:700}.ko{color:#dc2626;font-weight:700}</style></head><body><main>
<h1>Kiểm tra responsive – Phòng Tốt Chat</h1><p class="sub">${esc(new Date().toLocaleString('vi-VN'))} · ${esc(BASE)} · ${results.length - bad}/${results.length} đạt · ${SIZES.map((z) => z.label).join(', ')}</p>
${SCREENS.map(
  (s) => `<h2>${esc(s.label)}</h2><div class="row">${results
    .filter((r) => r.screen === s.label)
    .map(
      (r) => `<figure class="${r.ok ? '' : 'bad'}"><a href="${r.file}"><img src="${r.file}" alt="${esc(r.screen + ' ' + r.size)}" loading="lazy"></a>
<figcaption><b>${esc(r.size)}</b> — ${r.ok ? '<span class="ok">Đạt</span>' : `<span class="ko">Lỗi</span>: tràn ngang ${r.docOverflow}px; ${esc(r.offenders.join(', '))}`}</figcaption></figure>`,
    )
    .join('')}</div>`,
).join('')}
<h2>Thao tác trên màn nhỏ</h2>
${(globalThis.__flows ?? [])
  .map(
    (f) => `<h3 style="font-size:15px;margin:18px 0 6px">${f.ok ? '<span class="ok">Đạt</span>' : '<span class="ko">Lỗi</span>'} · ${esc(f.name)}${f.detail ? ' — ' + esc(f.detail) : ''}</h3>
<div class="row">${f.shots.map((s) => `<figure><a href="${s.file}"><img src="${s.file}" alt="${esc(s.caption)}" loading="lazy"></a><figcaption>${esc(s.caption)}</figcaption></figure>`).join('')}</div>`,
  )
  .join('')}
</main></body></html>`,
);
console.log(`\n${results.length - bad}/${results.length} đạt · Báo cáo: ${join(OUT, 'report.html')}`);
