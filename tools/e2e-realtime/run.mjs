// Test E2E realtime Phòng Tốt Chat — nhiều vai trò + giả lập WebView React Native.
//
// Chạy:   cd tools/e2e-realtime && npm install && npm test
// Biến môi trường (tuỳ chọn):
//   API_URL   (mặc định http://localhost:5080)  — backend Development (có /dev/token)
//   WEB_URL   (mặc định http://localhost:4200)  — chat-web (Vite dev server)
//   ADMIN_URL (mặc định http://localhost:4300)  — admin (Vite dev server)
//   OUT_DIR   (mặc định ../../docs/test-reports/<ngày>-realtime)
//   HEADED=1  — mở Chrome có giao diện để xem trực tiếp
//
// Mỗi "agent" là 1 browser context riêng (phiên riêng) đóng 1 vai trò. Agent trong WebView được
// giả lập đúng hợp đồng pt-bridge: window.ReactNativeWebView.postMessage + native inject `__ptBridgeReceive`.

import { chromium } from 'playwright-core';
import { mkdirSync, writeFileSync } from 'node:fs';
import { dirname, join, resolve } from 'node:path';
import { fileURLToPath } from 'node:url';
import { SEED_NAMES, unwrap } from './lib.mjs';

const HERE = dirname(fileURLToPath(import.meta.url));
const API = process.env.API_URL ?? 'http://localhost:5080';
const WEB = process.env.WEB_URL ?? 'http://localhost:4200';
const ADMIN = process.env.ADMIN_URL ?? 'http://localhost:4300';
const today = new Date().toISOString().slice(0, 10);
const OUT = resolve(process.env.OUT_DIR ?? join(HERE, '..', '..', 'docs', 'test-reports', `${today}-realtime`));
const SHOTS = join(OUT, 'img');
mkdirSync(SHOTS, { recursive: true });

const REALTIME_TIMEOUT = 15_000;
const stamp = () => new Date().toLocaleTimeString('vi-VN', { hour12: false });
const uniq = (label) => `${label} #${Math.random().toString(36).slice(2, 6)} ${stamp()}`;

// ---------------------------------------------------------------- báo cáo
const results = []; // { scenario, title, status: pass|fail|warn, detail, ms, shots: [{file, caption}] }
let current = null;
let shotSeq = 0;

async function step(scenario, title, fn) {
  current = { scenario, title, status: 'pass', detail: '', ms: 0, shots: [] };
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
  const icon = current.status === 'pass' ? 'PASS' : current.status === 'warn' ? 'WARN' : 'FAIL';
  console.log(`[${icon}] ${scenario} › ${title} (${current.ms} ms)${current.detail ? ' — ' + current.detail : ''}`);
  return current.status !== 'fail';
}

function warn(detail) {
  current.status = 'warn';
  current.detail = detail;
}

async function shot(agent, caption) {
  const file = `${String(++shotSeq).padStart(2, '0')}-${agent.key}.png`;
  await agent.page.screenshot({ path: join(SHOTS, file) });
  current?.shots.push({ file: `img/${file}`, caption: `${agent.label} — ${caption}` });
}

// ---------------------------------------------------------------- API helpers
async function devToken(userId, app, name = SEED_NAMES[userId]) {
  const q = new URLSearchParams({ userId, app, ...(name ? { name } : {}) });
  const res = await fetch(`${API}/dev/token?${q}`);
  if (!res.ok) throw new Error(`/dev/token ${res.status}`);
  return unwrap(await res.json()).accessToken;
}

async function api(userId, app, path) {
  const res = await fetch(`${API}${path}`, {
    headers: { Authorization: `Bearer ${await devToken(userId, app)}`, 'X-App-Type': app },
  });
  if (!res.ok) throw new Error(`${path} ${res.status}`);
  return unwrap(await res.json());
}

/** Hội thoại chung của 2 người (giao danh sách hội thoại của mỗi bên). */
async function sharedConversation(a, b) {
  const [la, lb] = await Promise.all([api(a.userId, a.app, '/api/conversations'), api(b.userId, b.app, '/api/conversations')]);
  const ids = new Set(lb.items.map((c) => c.id));
  const hit = la.items.find((c) => ids.has(c.id));
  if (!hit) throw new Error(`Không có hội thoại chung giữa ${a.userId} và ${b.userId}`);
  return hit.id;
}

// ---------------------------------------------------------------- agent
const WEBVIEW_INIT = `
  // = injectedJavaScriptBeforeContentLoaded của app RN (buildInjectedJavaScriptBeforeContentLoaded)
  window.__PT_EMBED__ = { platform: 'android', appVersion: 'e2e', bridgeVersion: 2 };
  window.__ptBridgeQueue = window.__ptBridgeQueue || [];
  if (typeof window.__ptBridgeReceive !== 'function') { window.__ptBridgeReceive = function (d) { window.__ptBridgeQueue.push(d); }; }
  // = react-native-webview: web gửi sang native
  window.ReactNativeWebView = { postMessage: function (s) { window.__nativePost(s); } };
  if (document.documentElement) { document.documentElement.classList.add('pt-embed'); }
`;

/** = encodeNativeToWeb của pt-bridge/native: chuỗi JS gọi __ptBridgeReceive với literal JSON đã escape. */
function encodeNativeToWeb(msg) {
  const literal = JSON.stringify(JSON.stringify(msg)).replace(/</g, '\\u003c').replace(/>/g, '\\u003e');
  return (
    '(function(){try{var d=' + literal +
    ';if(typeof window.__ptBridgeReceive==="function"){window.__ptBridgeReceive(d);}' +
    'else{(window.__ptBridgeQueue=window.__ptBridgeQueue||[]).push(d);}}catch(e){}})();true;'
  );
}

/**
 * @param {object} o
 * @param {'web'|'webview'|'admin'} o.kind
 */
async function createAgent(browser, { key, label, userId, app, name, kind }) {
  const mobile = kind === 'webview';
  const context = await browser.newContext({
    viewport: mobile ? { width: 390, height: 844 } : { width: 1366, height: 820 },
    deviceScaleFactor: 1,
    isMobile: mobile,
    hasTouch: mobile,
    locale: 'vi-VN',
  });
  const page = await context.newPage();
  const agent = { key, label, userId, app, name, kind, context, page, nativeInbox: [], consoleErrors: [], httpErrors: [] };
  page.on('console', (m) => {
    // "Failed to load resource" = lỗi HTTP, đã ghi ở httpErrors (kèm URL) — trình duyệt tự xin /favicon.ico (app không có) cũng ra dòng này.
    if (m.type() === 'error' && !m.text().startsWith('Failed to load resource')) agent.consoleErrors.push(m.text());
  });
  page.on('pageerror', (e) => agent.consoleErrors.push(e.message));
  page.on('response', (r) => {
    if (r.status() >= 400) agent.httpErrors.push(`${r.status()} ${r.request().method()} ${r.url()}`);
  });

  if (kind === 'webview') {
    // Phía "native": nhận WebToNative, trả auth:token khi web xin (auth:expired) — như ChatScreen.tsx.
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
          const token = await devToken(userId, app, name);
          await agent.sendToWeb({ type: 'auth:token', token, appType: app });
        }, 0);
      }
    });
    await page.addInitScript(WEBVIEW_INIT);
    agent.sendToWeb = (msg) => page.evaluate(encodeNativeToWeb(msg));
    await page.goto(`${WEB}/?app=${app}&embed=1#/`);
  } else if (kind === 'admin') {
    await page.goto(`${ADMIN}/inbox?as=${encodeURIComponent(userId)}`);
  } else {
    await page.goto(`${WEB}/?app=${app}&as=${encodeURIComponent(userId)}#/`);
  }
  return agent;
}

async function openConversation(agent, id) {
  if (agent.kind === 'admin') {
    await agent.page.goto(`${ADMIN}/inbox/${id}?as=${encodeURIComponent(agent.userId)}`);
  } else {
    await agent.page.evaluate((cid) => (window.location.hash = `#/c/${cid}`), id);
  }
  await composer(agent).waitFor({ timeout: REALTIME_TIMEOUT });
}

const composer = (agent) => agent.page.getByLabel('Nội dung tin nhắn').last();

async function send(agent, text) {
  const box = composer(agent);
  await box.click();
  await box.fill(text);
  // Enter = gửi ở MỌI giao diện (web, admin, WebView). Shift+Enter = xuống dòng.
  await box.press('Enter');
}

/** Dán ảnh → khung xem trước hiện, CHƯA gửi (bên kia không nhận); Enter mới gửi. */
async function pasteThenSend(sender, receiver, caption, shotPreview) {
  const before = await imageCount(receiver);
  await pasteImage(sender, caption);
  const thumbs = sender.page.getByRole('list', { name: 'Ảnh đã dán, chưa gửi' }).getByRole('img');
  await thumbs.first().waitFor({ timeout: REALTIME_TIMEOUT });
  await sender.page.waitForTimeout(1500);
  if ((await imageCount(receiver)) !== before) throw new Error('Ảnh bị gửi ngay khi dán (phải chờ Enter)');
  await shotPreview?.();
  await composer(sender).press('Enter');
  const ms = await waitImageCount(receiver, before + 1);
  if (await thumbs.count()) throw new Error('Khung xem trước không đóng sau khi gửi');
  return ms;
}

/** Chờ chữ xuất hiện ở agent khác KHÔNG reload trang → đo độ trễ realtime. */
async function expectText(agent, text, since) {
  await agent.page.getByText(text, { exact: false }).last().waitFor({ timeout: REALTIME_TIMEOUT });
  return Date.now() - since;
}

async function noDisconnectBanner(agent) {
  const banner = agent.page.getByText('Mất kết nối – tin sẽ được gửi khi có mạng');
  await agent.page.waitForTimeout(1500);
  if (await banner.isVisible()) throw new Error('Đang hiện "Mất kết nối"');
}

/** Dán 1 ảnh PNG (vẽ bằng canvas) vào ô soạn tin — giống Ctrl+V ảnh chụp màn hình. */
async function pasteImage(agent, caption) {
  await composer(agent).click();
  await agent.page.evaluate(async (text) => {
    const c = document.createElement('canvas');
    c.width = 360;
    c.height = 200;
    const g = c.getContext('2d');
    g.fillStyle = '#0ea5a4';
    g.fillRect(0, 0, 360, 200);
    g.fillStyle = '#fff';
    g.font = 'bold 22px sans-serif';
    g.fillText('Ảnh dán từ clipboard', 40, 90);
    g.font = '16px sans-serif';
    g.fillText(text, 40, 130);
    const blob = await new Promise((r) => c.toBlob(r, 'image/png'));
    const dt = new DataTransfer();
    dt.items.add(new File([blob], 'image.png', { type: 'image/png' }));
    const box = [...document.querySelectorAll('textarea')].pop();
    box.dispatchEvent(new ClipboardEvent('paste', { clipboardData: dt, bubbles: true, cancelable: true }));
  }, caption);
}

const imageCount = (agent) => agent.page.locator('pt-message-bubble img').count();

async function waitImageCount(agent, min) {
  const t0 = Date.now();
  while (Date.now() - t0 < REALTIME_TIMEOUT) {
    if ((await imageCount(agent)) >= min) return Date.now() - t0;
    await agent.page.waitForTimeout(300);
  }
  throw new Error(`Không thấy ảnh mới sau ${REALTIME_TIMEOUT / 1000}s`);
}

// ================================================================= KỊCH BẢN
const browser = await chromium.launch({ channel: 'chrome', headless: !process.env.HEADED });
const agents = [];
const make = async (o) => {
  const a = await createAgent(browser, o);
  agents.push(a);
  return a;
};

try {
  // ---------------------------------------------------------- 1. Khách ↔ Môi giới (web)
  const S1 = '1. Khách hàng ↔ Môi giới (web)';
  const khach = await make({ key: 'khach', label: 'Khách Hoàng Anh (web)', userId: 'seed-customer-hoanganh', app: 'customer', name: 'Hoàng Anh', kind: 'web' });
  const tuan = await make({ key: 'moigioi', label: 'Môi giới Tuấn (web)', userId: 'seed-broker-tuan', app: 'broker', name: 'Nguyễn Minh Tuấn', kind: 'web' });
  let convKT;

  await step(S1, 'Hai agent đăng nhập, tải danh sách hội thoại, không mất kết nối', async () => {
    await Promise.all([khach, tuan].map((a) => a.page.locator('pt-conversation-item').first().waitFor({ timeout: REALTIME_TIMEOUT })));
    await Promise.all([noDisconnectBanner(khach), noDisconnectBanner(tuan)]);
    await shot(khach, 'danh sách hội thoại');
    await shot(tuan, 'danh sách hội thoại');
  });

  await step(S1, 'Mở cùng một hội thoại ở hai bên', async () => {
    convKT = await sharedConversation(khach, tuan);
    await Promise.all([openConversation(khach, convKT), openConversation(tuan, convKT)]);
    return `conversationId = ${convKT}`;
  });

  await step(S1, 'Chỉ báo "đang nhập..." realtime', async () => {
    await composer(khach).click();
    await khach.page.keyboard.type('Em đang gõ', { delay: 60 });
    try {
      await tuan.page.getByText('đang nhập...').first().waitFor({ timeout: 6000 });
      await shot(tuan, 'thấy khách "đang nhập..."');
    } catch {
      warn('Không thấy "đang nhập..." trong 6s (tính năng phụ, không chặn)');
    }
    await composer(khach).fill('');
  });

  await step(S1, 'Khách gửi tin → môi giới nhận realtime (không reload)', async () => {
    const text = uniq('Chào anh, phòng còn trống không ạ?');
    const t0 = Date.now();
    await send(khach, text);
    const ms = await expectText(tuan, text, t0);
    await shot(khach, 'đã gửi tin');
    await shot(tuan, 'nhận tin realtime');
    return `độ trễ ${ms} ms`;
  });

  await step(S1, 'Môi giới trả lời → khách nhận realtime', async () => {
    const text = uniq('Dạ còn em nhé, chiều nay qua xem được');
    const t0 = Date.now();
    await send(tuan, text);
    const ms = await expectText(khach, text, t0);
    await shot(khach, 'nhận trả lời');
    return `độ trễ ${ms} ms`;
  });

  await step(S1, 'Trạng thái "Đã xem" hiển thị cho người gửi', async () => {
    try {
      await tuan.page.getByText('Đã xem').last().waitFor({ timeout: 8000 });
      await shot(tuan, 'tin đã được khách xem');
    } catch {
      warn('Không thấy "Đã xem" trong 8s');
    }
  });

  await step(S1, 'Dán ảnh (Ctrl+V) → hiện xem trước, CHƯA gửi; Enter → gửi, bên kia nhận realtime', async () => {
    const ms = await pasteThenSend(khach, tuan, `Khách gửi ${stamp()}`, () => shot(khach, 'ảnh vừa dán: xem trước, chưa gửi'));
    await khach.page.waitForTimeout(1200); // chờ ảnh tải xong để chụp
    await shot(khach, 'nhấn Enter: đã gửi');
    await shot(tuan, 'nhận ảnh realtime');
    return `chưa gửi khi dán; sau Enter ảnh hiện bên môi giới sau ${ms} ms`;
  });

  // ---------------------------------------------------------- 2. Admin ↔ Khách & Môi giới
  const S2 = '2. Admin ↔ Khách hàng & Môi giới';
  const admin = await make({ key: 'admin', label: 'Admin Thu Hà (Phòng Tốt for Work)', userId: 'seed-admin-thuha', app: 'admin', name: 'Thu Hà', kind: 'admin' });
  let convAK;
  let convAT;

  await step(S2, 'Admin đăng nhập, mở hộp thư', async () => {
    await admin.page.locator('pt-conversation-item').first().waitFor({ timeout: REALTIME_TIMEOUT });
    await shot(admin, 'hộp thư admin');
  });

  await step(S2, 'Admin nhắn khách → khách nhận realtime', async () => {
    convAK = await sharedConversation(admin, khach);
    await Promise.all([openConversation(admin, convAK), openConversation(khach, convAK)]);
    const text = uniq('Phòng Tốt hỗ trợ: chị cần giúp gì thêm không ạ?');
    const t0 = Date.now();
    await send(admin, text);
    const ms = await expectText(khach, text, t0);
    await shot(khach, 'nhận tin từ Phòng Tốt Hỗ trợ');
    return `độ trễ ${ms} ms`;
  });

  await step(S2, 'Khách trả lời → admin nhận realtime', async () => {
    const text = uniq('Em cảm ơn, em cần hỏi về cọc');
    const t0 = Date.now();
    await send(khach, text);
    const ms = await expectText(admin, text, t0);
    await shot(admin, 'nhận trả lời của khách');
    return `độ trễ ${ms} ms`;
  });

  await step(S2, 'Admin nhắn môi giới → môi giới nhận realtime, trả lời lại', async () => {
    convAT = await sharedConversation(admin, tuan);
    await Promise.all([openConversation(admin, convAT), openConversation(tuan, convAT)]);
    const text = uniq('Anh Tuấn cập nhật giúp giá phòng P.402');
    let t0 = Date.now();
    await send(admin, text);
    const ms1 = await expectText(tuan, text, t0);
    const reply = uniq('Dạ em cập nhật rồi ạ');
    t0 = Date.now();
    await send(tuan, reply);
    const ms2 = await expectText(admin, reply, t0);
    await shot(tuan, 'nhận tin admin');
    await shot(admin, 'nhận trả lời của môi giới');
    return `admin→MG ${ms1} ms, MG→admin ${ms2} ms`;
  });

  await step(S2, 'Admin dán ảnh → xem trước, Enter mới gửi', async () => {
    const ms = await pasteThenSend(admin, tuan, `Admin gửi ${stamp()}`, () => shot(admin, 'admin dán ảnh: xem trước'));
    await tuan.page.waitForTimeout(1200);
    await shot(tuan, 'nhận ảnh admin dán');
    return `ảnh hiện bên môi giới sau ${ms} ms`;
  });

  // ---------------------------------------------------------- 3. WebView (app RN nhúng chat)
  const S3 = '3. Tích hợp WebView (app React Native)';
  const proNam = await make({ key: 'wv-pro', label: 'App Pro – MG Lê Văn Nam (WebView)', userId: 'seed-broker-nam', app: 'broker', name: 'Lê Văn Nam', kind: 'webview' });
  const hostLan = await make({ key: 'wv-host', label: 'App Host – Chị Lan (WebView)', userId: 'seed-host-lan', app: 'host', name: 'Nguyễn Thị Lan', kind: 'webview' });
  const khachApp = await make({ key: 'wv-khach', label: 'App Khách – Đức Huy (WebView)', userId: 'seed-customer-duchuy', app: 'customer', name: 'Đức Huy', kind: 'webview' });
  let convNL;
  let convHN;

  await step(S3, 'WebView xin token qua bridge (auth:expired → auth:token), tải danh sách', async () => {
    await Promise.all([proNam, hostLan, khachApp].map((a) => a.page.locator('pt-conversation-item').first().waitFor({ timeout: REALTIME_TIMEOUT })));
    for (const a of [proNam, hostLan, khachApp]) {
      if (!a.nativeInbox.some((m) => m.type === 'auth:expired')) throw new Error(`${a.label} không gửi auth:expired`);
    }
    await shot(proNam, 'danh sách trong WebView');
    return 'cả 3 app đều nhận token từ native qua bridge';
  });

  await step(S3, 'Chế độ nhúng: ẩn tab bar & header web', async () => {
    for (const a of [proNam, hostLan, khachApp]) {
      const tab = await a.page.locator('nav.tabbar').count();
      const menu = await a.page.locator('nav.menu').count();
      if (tab + menu > 0) throw new Error(`${a.label} vẫn hiện tab bar/header web`);
    }
  });

  await step(S3, 'Web báo số chưa đọc cho native (unread:count → badge)', async () => {
    const got = [proNam, hostLan, khachApp].map((a) => a.nativeInbox.filter((m) => m.type === 'unread:count').at(-1)?.count);
    if (got.some((v) => v === undefined)) warn(`unread:count = ${JSON.stringify(got)} (có app chưa gửi)`);
    return `badge: Pro=${got[0]}, Host=${got[1]}, Khách=${got[2]}`;
  });

  await step(S3, 'App Pro: native gửi chat:open { targetUserId: chủ nhà Lan } → mở hội thoại', async () => {
    await proNam.sendToWeb({ type: 'chat:open', targetUserId: 'seed-host-lan' });
    await proNam.page.waitForURL(/#\/c\/[0-9a-f-]{36}/, { timeout: REALTIME_TIMEOUT });
    convNL = proNam.page.url().match(/#\/c\/([0-9a-f-]{36})/)[1];
    await composer(proNam).waitFor();
    await shot(proNam, 'mở hội thoại với chủ nhà Lan');
    return `conversationId = ${convNL}`;
  });

  await step(S3, 'App Host: bấm push → native gửi chat:open { conversationId } → đúng hội thoại', async () => {
    await hostLan.sendToWeb({ type: 'chat:open', conversationId: convNL });
    await hostLan.page.waitForURL(new RegExp(`#/c/${convNL}`), { timeout: REALTIME_TIMEOUT });
    await composer(hostLan).waitFor();
  });

  await step(S3, 'MG Nam (WebView) ↔ Chủ nhà Lan (WebView) chat realtime', async () => {
    const text = uniq('Chị Lan ơi, P.402 còn trống không ạ?');
    let t0 = Date.now();
    await send(proNam, text);
    const ms1 = await expectText(hostLan, text, t0);
    const reply = uniq('Còn em, khách xem được từ 17h');
    t0 = Date.now();
    await send(hostLan, reply);
    const ms2 = await expectText(proNam, reply, t0);
    await shot(proNam, 'hội thoại với chủ nhà');
    await shot(hostLan, 'hội thoại với môi giới');
    return `Pro→Host ${ms1} ms, Host→Pro ${ms2} ms`;
  });

  await step(S3, 'App Khách: "Nhắn môi giới" (chat:open { targetUserId: MG Nam }) → chat realtime', async () => {
    await khachApp.sendToWeb({ type: 'chat:open', targetUserId: 'seed-broker-nam' });
    await khachApp.page.waitForURL(/#\/c\/[0-9a-f-]{36}/, { timeout: REALTIME_TIMEOUT });
    convHN = khachApp.page.url().match(/#\/c\/([0-9a-f-]{36})/)[1];
    await proNam.sendToWeb({ type: 'chat:open', conversationId: convHN });
    await proNam.page.waitForURL(new RegExp(`#/c/${convHN}`), { timeout: REALTIME_TIMEOUT });
    await composer(proNam).waitFor();
    const text = uniq('Anh ơi em muốn xem phòng');
    const t0 = Date.now();
    await send(khachApp, text);
    const ms = await expectText(proNam, text, t0);
    await shot(khachApp, 'khách nhắn môi giới');
    await shot(proNam, 'MG nhận tin của khách');
    return `conversationId = ${convHN}, độ trễ ${ms} ms`;
  });

  await step(S3, 'Nút back trong hội thoại gửi nav:back hoặc về danh sách', async () => {
    const back = khachApp.page.getByRole('button', { name: /quay lại|trở về|back/i }).first();
    if ((await back.count()) === 0) {
      warn('Không tìm thấy nút back trong header (bỏ qua)');
      return;
    }
    await back.click();
    await khachApp.page.waitForTimeout(800);
    const navBack = khachApp.nativeInbox.some((m) => m.type === 'nav:back' || m.type === 'nav:close');
    const atList = !/#\/c\//.test(khachApp.page.url());
    if (!navBack && !atList) throw new Error('Bấm back không về danh sách và không gửi nav:back');
    return navBack ? 'web gửi nav:back cho native' : 'về danh sách hội thoại trong web';
  });

  // ---------------------------------------------------------- 4. Soạn tin, trả lời, xem ảnh lớn
  const S4 = '4. Soạn tin: Shift+Enter, trả lời tin, xem ảnh lớn';
  const bubbleWith = (agent, text) => agent.page.locator('pt-message-bubble', { hasText: text }).last();

  await step(S4, 'Shift+Enter xuống dòng (chưa gửi), Enter mới gửi', async () => {
    await Promise.all([openConversation(khach, convKT), openConversation(tuan, convKT)]);
    const l1 = uniq('Dòng 1: giá phòng');
    const l2 = 'Dòng 2: điện nước tính sao ạ?';
    const box = composer(khach);
    await box.click();
    await box.pressSequentially(l1);
    await box.press('Shift+Enter');
    await box.pressSequentially(l2);
    const value = await box.inputValue();
    if (!value.includes('\n')) throw new Error('Shift+Enter không xuống dòng');
    await khach.page.waitForTimeout(800);
    if (await tuan.page.getByText(l1).count()) throw new Error('Shift+Enter đã gửi tin');
    await shot(khach, 'Shift+Enter: 2 dòng trong ô nhập, chưa gửi');
    const t0 = Date.now();
    await box.press('Enter');
    await bubbleWith(tuan, l1).waitFor({ timeout: REALTIME_TIMEOUT });
    const both = await bubbleWith(tuan, l1).innerText();
    if (!both.includes(l2)) throw new Error('Tin nhận được thiếu dòng 2');
    await shot(tuan, 'nhận tin 2 dòng');
    return `tin 2 dòng tới môi giới sau ${Date.now() - t0} ms`;
  });

  let question;
  await step(S4, 'Môi giới bấm "Trả lời" một tin → thanh "Đang trả lời"; gửi → khách thấy trích dẫn realtime', async () => {
    question = uniq('Phòng có cho nuôi mèo không?');
    await send(khach, question);
    const target = bubbleWith(tuan, question);
    await target.waitFor({ timeout: REALTIME_TIMEOUT });
    await target.hover();
    await target.getByRole('button', { name: 'Trả lời tin nhắn' }).click();
    await tuan.page.getByText('Đang trả lời').waitFor({ timeout: REALTIME_TIMEOUT });
    await shot(tuan, 'bấm Trả lời: thanh "Đang trả lời" trên ô soạn tin');
    const answer = uniq('Dạ được nuôi mèo ạ');
    const t0 = Date.now();
    await send(tuan, answer);
    const got = bubbleWith(khach, answer);
    await got.waitFor({ timeout: REALTIME_TIMEOUT });
    const quote = got.locator('.quote');
    await quote.waitFor({ timeout: REALTIME_TIMEOUT });
    const qText = await quote.innerText();
    if (!qText.includes(question.slice(0, 20))) throw new Error(`Trích dẫn sai: ${qText}`);
    if (await tuan.page.getByText('Đang trả lời').count()) throw new Error('Thanh "Đang trả lời" không tắt sau khi gửi');
    await shot(khach, 'khách nhận câu trả lời có trích dẫn');
    await shot(tuan, 'môi giới đã gửi câu trả lời có trích dẫn');
    return `trả lời có trích dẫn tới khách sau ${Date.now() - t0} ms`;
  });

  await step(S4, 'Bấm vào trích dẫn → cuộn tới tin gốc và tô sáng', async () => {
    // Đẩy tin gốc lên trên bằng vài tin mới để kiểm tra cuộn.
    for (let i = 0; i < 3; i++) await send(khach, uniq(`tin đệm ${i + 1}`));
    await khach.page.waitForTimeout(800);
    const quote = khach.page.locator('pt-message-bubble .quote').last();
    await quote.click();
    // .first(): tin trả lời cũng chứa câu hỏi (trong trích dẫn) → tin GỐC là bong bóng đầu tiên.
    const original = khach.page.locator('pt-message-bubble', { hasText: question }).first();
    await khach.page.waitForFunction((el) => el.classList.contains('pt-flash'), await original.elementHandle(), { timeout: 3000 });
    await khach.page.waitForTimeout(300);
    await shot(khach, 'bấm trích dẫn: tin gốc được tô sáng');
    return 'tin gốc nhận class pt-flash và được cuộn vào giữa màn hình';
  });

  await step(S4, 'Bấm ảnh trong tin → xem ảnh lớn; Esc và bấm nền tối để đóng (web)', async () => {
    const tile = tuan.page.locator('pt-message-bubble .tile').last();
    await tile.click();
    const dialog = tuan.page.getByRole('dialog', { name: 'Xem ảnh' });
    await dialog.waitFor({ timeout: REALTIME_TIMEOUT });
    await dialog.locator('img').waitFor({ timeout: REALTIME_TIMEOUT });
    await tuan.page.waitForFunction(() => document.querySelector('pt-media-viewer img')?.naturalWidth > 0, null, { timeout: REALTIME_TIMEOUT });
    await shot(tuan, 'xem ảnh lớn');
    await tuan.page.keyboard.press('Escape');
    await dialog.waitFor({ state: 'detached', timeout: 3000 });
    await tile.click();
    await dialog.waitFor({ timeout: REALTIME_TIMEOUT });
    await tuan.page.mouse.click(15, 400); // vùng tối bên trái ảnh
    await dialog.waitFor({ state: 'detached', timeout: 3000 });
    return 'mở được; Esc đóng; bấm nền tối đóng';
  });

  await step(S4, 'Admin: bấm ảnh xem lớn; trả lời tin của môi giới', async () => {
    await Promise.all([openConversation(admin, convAT), openConversation(tuan, convAT)]);
    const tile = admin.page.locator('pt-message-bubble .tile').last();
    await tile.click();
    const dialog = admin.page.getByRole('dialog', { name: 'Xem ảnh' });
    await dialog.waitFor({ timeout: REALTIME_TIMEOUT });
    await admin.page.waitForFunction(() => document.querySelector('pt-media-viewer img')?.naturalWidth > 0, null, { timeout: REALTIME_TIMEOUT });
    await shot(admin, 'admin xem ảnh lớn');
    await admin.page.getByRole('button', { name: 'Đóng' }).click();
    await dialog.waitFor({ state: 'detached', timeout: 3000 });

    const q = uniq('Em xin hỗ trợ đổi lịch xem phòng');
    await send(tuan, q);
    const target = bubbleWith(admin, q);
    await target.waitFor({ timeout: REALTIME_TIMEOUT });
    await target.hover();
    await target.getByRole('button', { name: 'Trả lời tin nhắn' }).click();
    const a = uniq('Phòng Tốt đã ghi nhận, sẽ đổi sang 17h');
    await send(admin, a);
    const got = bubbleWith(tuan, a);
    await got.locator('.quote').waitFor({ timeout: REALTIME_TIMEOUT });
    await shot(admin, 'admin trả lời có trích dẫn');
    await shot(tuan, 'môi giới nhận trả lời của admin có trích dẫn');
    return 'admin xem ảnh lớn được; trả lời có trích dẫn tới môi giới realtime';
  });

  await step('5. Sức khoẻ chung', 'Không có lỗi JavaScript / lỗi HTTP từ API trong suốt phiên test', async () => {
    const js = agents.flatMap((a) => a.consoleErrors.map((e) => `${a.key}: ${e}`));
    const all = agents.flatMap((a) => a.httpErrors.map((e) => `${a.key}: ${e}`));
    // Ảnh của tin nhắn seed (DevSeeder) trỏ tới file không có trên đĩa → 404 khi hiển thị lịch sử cũ. Không do test tạo ra.
    const seedImages = all.filter((e) => /404 GET .*\/files\/.*_\d+000\.(jpg|png|webp)/.test(e));
    const http = all.filter((e) => !seedImages.includes(e));
    const note = seedImages.length ? ` Ghi chú: ${seedImages.length} lượt 404 do ảnh của tin nhắn mẫu (seed) không có file trên đĩa.` : '';
    if (js.length || http.length) {
      warn(`${js.length} lỗi JS, ${http.length} lỗi HTTP. Ví dụ: ${(js[0] ?? http[0]).slice(0, 180)}.${note}`);
      return;
    }
    if (seedImages.length) {
      warn(`Không có lỗi JS, không có lỗi API.${note}`);
      return;
    }
    return `${agents.length} agent, không có lỗi JS và không có HTTP 4xx/5xx`;
  });
} finally {
  writeReport();
  await browser.close();
}

// ---------------------------------------------------------------- HTML report
function writeReport() {
  const esc = (s) => String(s).replace(/[&<>"]/g, (c) => ({ '&': '&amp;', '<': '&lt;', '>': '&gt;', '"': '&quot;' })[c]);
  const pass = results.filter((r) => r.status === 'pass').length;
  const warnN = results.filter((r) => r.status === 'warn').length;
  const fail = results.filter((r) => r.status === 'fail').length;
  const groups = [...new Set(results.map((r) => r.scenario))];
  writeFileSync(join(OUT, 'results.json'), JSON.stringify({ date: new Date().toISOString(), api: API, web: WEB, admin: ADMIN, results }, null, 2));
  const body = groups
    .map((g) => {
      const rows = results
        .filter((r) => r.scenario === g)
        .map(
          (r) => `
      <article class="step ${r.status}">
        <header><span class="badge">${r.status.toUpperCase()}</span><h3>${esc(r.title)}</h3><span class="ms">${r.ms} ms</span></header>
        ${r.detail ? `<p class="detail">${esc(r.detail)}</p>` : ''}
        ${r.shots.length ? `<div class="shots">${r.shots.map((s) => `<figure><a href="${s.file}"><img src="${s.file}" alt="${esc(s.caption)}" loading="lazy"></a><figcaption>${esc(s.caption)}</figcaption></figure>`).join('')}</div>` : ''}
      </article>`,
        )
        .join('');
      return `<section><h2>${esc(g)}</h2>${rows}</section>`;
    })
    .join('');
  writeFileSync(
    join(OUT, 'report.html'),
    `<!doctype html><html lang="vi"><head><meta charset="utf-8"><meta name="viewport" content="width=device-width,initial-scale=1">
<title>Báo cáo test realtime</title>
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
</style></head><body><main>
<h1>Báo cáo test realtime – Phòng Tốt Chat</h1>
<p class="sub">Chạy lúc ${esc(new Date().toLocaleString('vi-VN'))} · API ${esc(API)} · chat-web ${esc(WEB)} · admin ${esc(ADMIN)} · Chrome headless, mỗi agent là một phiên đăng nhập riêng</p>
<div class="sum"><div class="p"><b>${pass}</b>Đạt</div><div class="w"><b>${warnN}</b>Cảnh báo</div><div class="f"><b>${fail}</b>Lỗi</div><div><b>${results.length}</b>Bước</div></div>
${body}
</main></body></html>`,
  );
  console.log(`\nĐạt ${pass} · Cảnh báo ${warnN} · Lỗi ${fail}\nBáo cáo: ${join(OUT, 'report.html')}`);
}
