// Test E2E: XEM THÔNG TIN PHÒNG TỪ PFR-API TRÊN CHAT.
//
// Cần: pfr-api (thật dev hoặc stub: `node pfr-stub.mjs 5090`), chat API Development với
//   PhongTot__UseRealRoomCatalog=true, PhongTot__ApiBaseUrl=<pfr-api>, và chat-web proxy tới API đó.
// Biến môi trường: API_URL (5081), WEB_URL (4201), PFR_URL (5090), OUT_DIR, HEADED=1.
import { join, resolve, dirname } from 'node:path';
import { fileURLToPath } from 'node:url';
import { TIMEOUT, composer, createRun, openConversation } from './lib.mjs';

const HERE = dirname(fileURLToPath(import.meta.url));
const API = process.env.API_URL ?? 'http://localhost:5081';
const WEB = process.env.WEB_URL ?? 'http://localhost:4201';
const PFR = process.env.PFR_URL ?? 'http://localhost:5090';
const today = new Date().toISOString().slice(0, 10);
const OUT = resolve(process.env.OUT_DIR ?? join(HERE, '..', '..', 'docs', 'test-reports', `${today}-pfr-room`));

const run = createRun({ title: 'Báo cáo test – Xem thông tin phòng pfr-api trên chat', outDir: OUT, api: API, web: WEB });
const ROOM_402 = { id: '10234', title: 'Suha Home Phú Mỹ · P.402', price: '6.200.000', tags: ['28.5 m²', 'Tầng 4', 'Đang trống'] };
const ROOM_305 = { id: '20871', buildingId: '733', title: 'TA Home Trần Điền · P.305', price: '5.200.000' };

const HUY = { userId: 'seed-customer-duchuy', app: 'customer', name: 'Đức Huy' };
const NAM = { userId: 'seed-broker-nam', app: 'broker', name: 'Lê Văn Nam' };
const TUAN = { userId: 'seed-broker-tuan', app: 'broker', name: 'Nguyễn Minh Tuấn' };

const panel = (a) => a.page.locator('pt-room-panel');

async function expectPanel(a, room) {
  const p = panel(a).first();
  await p.getByText(room.title).waitFor({ timeout: TIMEOUT });
  await p.getByText(room.price).first().waitFor({ timeout: TIMEOUT });
  const img = p.locator('.photo img');
  await img.waitFor({ timeout: TIMEOUT });
  const src = await img.getAttribute('src');
  if (!src?.startsWith(PFR)) throw new Error(`Ảnh không lấy từ pfr-api: ${src}`);
  await a.page.waitForFunction((el) => el.complete && el.naturalWidth > 0, await img.elementHandle(), { timeout: TIMEOUT });
  for (const t of room.tags ?? []) await p.getByText(t, { exact: true }).waitFor({ timeout: TIMEOUT });
  return src;
}

await run.start();
try {
  let convHN;
  let convNL;

  // ------------------------------------------------------------- chuẩn bị
  const S0 = '0. Chuẩn bị dữ liệu';
  await run.step(S0, 'Tạo/mở hội thoại gắn phòng pfr (POST /api/conversations, contextType=Room)', async () => {
    const a = await run.call(HUY, 'POST', '/api/conversations', { targetUserId: NAM.userId, targetAppTypeId: 2, contextTypeId: 1, contextId: ROOM_402.id });
    if (a.status !== 200) throw new Error(`Khách→MG: HTTP ${a.status} ${JSON.stringify(a.body)}`);
    convHN = a.body.id;
    const b = await run.call(NAM, 'POST', '/api/conversations', { targetUserId: 'seed-host-lan', targetAppTypeId: 3, contextTypeId: 1, contextId: ROOM_305.id });
    if (b.status !== 200) throw new Error(`MG→Chủ nhà: HTTP ${b.status} ${JSON.stringify(b.body)}`);
    convNL = b.body.id;
    return `Khách Huy ↔ MG Nam (phòng ${ROOM_402.id}): ${convHN} · contextTitle="${a.body.contextTitle}" | MG Nam ↔ Chủ nhà Lan (phòng ${ROOM_305.id}): ${convNL}`;
  });

  await run.step(S0, 'API GET /api/conversations/{id}/room trả dữ liệu pfr', async () => {
    const r = await run.call(HUY, 'GET', `/api/conversations/${convHN}/room`);
    if (r.status !== 200) throw new Error(`HTTP ${r.status}`);
    run.note('Phản hồi mẫu GET /api/conversations/{id}/room', `<pre>${JSON.stringify(r.body, null, 2).replace(/</g, '&lt;')}</pre>`);
    return `${r.body.buildingName} · ${r.body.roomTitle} · ${r.body.priceFrom}đ · tags=${r.body.tags.join(', ')}`;
  });

  // ------------------------------------------------------------- 1. web
  const S1 = '1. Web: cột "Phòng đang trao đổi" hiển thị dữ liệu pfr';
  const huy = await run.agent({ key: 'khach-web', label: 'Khách Đức Huy (web)', ...HUY, kind: 'web' });
  const nam = await run.agent({ key: 'mg-web', label: 'MG Lê Văn Nam (web)', ...NAM, kind: 'web' });

  await run.step(S1, 'Khách mở hội thoại → thấy ảnh, tên, địa chỉ, giá ưu đãi, tag từ pfr', async () => {
    await huy.page.locator('pt-conversation-item').first().waitFor({ timeout: TIMEOUT });
    await openConversation(huy, convHN);
    const src = await expectPanel(huy, ROOM_402);
    await huy.page.getByText('Mỹ Đình 2, Nam Từ Liêm').first().waitFor({ timeout: TIMEOUT });
    await run.shot(huy, 'màn hình hội thoại');
    await run.shot(huy, 'cột "Phòng đang trao đổi" (dữ liệu pfr)', panel(huy).first());
    return `ảnh: ${src}`;
  });

  await run.step(S1, 'Môi giới mở cùng hội thoại → cùng thông tin phòng', async () => {
    await nam.page.locator('pt-conversation-item').first().waitFor({ timeout: TIMEOUT });
    await openConversation(nam, convHN);
    await expectPanel(nam, ROOM_402);
    await run.shot(nam, 'thông tin phòng phía môi giới');
  });

  // ------------------------------------------------------------- 2. thẻ phòng
  const S2 = '2. Gửi thẻ phòng (dữ liệu pfr) realtime: MG → Chủ nhà (WebView app Host)';
  const lan = await run.agent({ key: 'host-wv', label: 'Chủ nhà Lan (WebView app Host)', userId: 'seed-host-lan', app: 'host', name: 'Nguyễn Thị Lan', kind: 'webview' });

  await run.step(S2, 'MG bấm "Gửi thẻ phòng" → chủ nhà nhận thẻ có ảnh/giá pfr ngay', async () => {
    await openConversation(nam, convNL);
    await lan.page.locator('pt-conversation-item').first().waitFor({ timeout: TIMEOUT });
    await lan.sendToWeb({ type: 'chat:open', conversationId: convNL });
    await composer(lan).waitFor({ timeout: TIMEOUT });
    const before = await lan.page.locator('pt-message-list pt-room-card').count();
    const t0 = Date.now();
    await nam.page.getByRole('button', { name: 'Gửi thẻ phòng' }).click();
    const card = lan.page.locator('pt-message-list pt-room-card').nth(before);
    await card.getByText(ROOM_305.title).waitFor({ timeout: TIMEOUT });
    const ms = Date.now() - t0;
    await card.getByText(ROOM_305.price).waitFor({ timeout: TIMEOUT });
    const img = card.locator('img').first();
    if ((await img.count()) && !(await img.getAttribute('src'))?.startsWith(PFR)) throw new Error('Ảnh thẻ không lấy từ pfr');
    await lan.page.waitForTimeout(800);
    await run.shot(nam, 'đã gửi thẻ phòng P.305');
    await run.shot(lan, 'nhận thẻ phòng realtime');
    return `thẻ phòng hiện bên chủ nhà sau ${ms} ms`;
  });

  await run.step(S2, 'Chủ nhà bấm "Xem" trên thẻ → web gửi nav:room cho app mở màn phòng native', async () => {
    const n0 = lan.nativeInbox.length;
    await lan.page.locator('pt-message-list pt-room-card').last().getByRole('button', { name: /Xem phòng/ }).click();
    await lan.page.waitForTimeout(500);
    const nav = lan.nativeInbox.slice(n0).find((m) => m.type === 'nav:room');
    if (!nav) throw new Error('Không có nav:room');
    if (nav.roomId !== ROOM_305.id) throw new Error(`nav:room sai roomId: ${JSON.stringify(nav)}`);
    return `native nhận ${JSON.stringify(nav)}`;
  });

  // ------------------------------------------------------------- 3. app Khách
  const S3 = '3. App Khách (WebView): "Nhắn môi giới" từ màn chi tiết phòng native';
  const mai = await run.agent({ key: 'khach-wv', label: 'Khách Ngọc Mai (WebView app Khách)', userId: 'seed-customer-ngocmai', app: 'customer', name: 'Ngọc Mai', kind: 'webview' });
  let convMN;

  await run.step(S3, 'Native gửi chat:open { roomId, targetUserId } → mở hội thoại gắn phòng, thẻ ghim có dữ liệu pfr', async () => {
    await mai.page.locator('pt-conversation-item').first().waitFor({ timeout: TIMEOUT });
    await mai.sendToWeb({ type: 'chat:open', roomId: ROOM_305.id, targetUserId: NAM.userId });
    await mai.page.waitForURL(/#\/c\/[0-9a-f-]{36}/, { timeout: TIMEOUT });
    convMN = mai.page.url().match(/#\/c\/([0-9a-f-]{36})/)[1];
    const pinned = mai.page.locator('.pinned pt-room-card');
    await pinned.getByText(ROOM_305.title).waitFor({ timeout: TIMEOUT });
    await pinned.getByText(ROOM_305.price).waitFor({ timeout: TIMEOUT });
    await mai.page.waitForTimeout(800);
    await run.shot(mai, 'hội thoại mới, thẻ phòng ghim từ pfr');
    return `conversationId = ${convMN}`;
  });

  await run.step(S3, 'Bấm "Xem" trên thẻ ghim → nav:room { roomId, buildingId }', async () => {
    const n0 = mai.nativeInbox.length;
    await mai.page.locator('.pinned pt-room-card').getByRole('button', { name: /Xem phòng/ }).click();
    await mai.page.waitForTimeout(500);
    const nav = mai.nativeInbox.slice(n0).find((m) => m.type === 'nav:room');
    if (!nav || nav.roomId !== ROOM_305.id) throw new Error(`nav:room: ${JSON.stringify(nav)}`);
    if (nav.buildingId && nav.buildingId !== ROOM_305.buildingId) throw new Error(`buildingId sai: ${nav.buildingId}`);
    return `native nhận ${JSON.stringify(nav)}`;
  });

  // ------------------------------------------------------------- 4. bảo mật / lỗi
  const S4 = '4. Bảo mật & xử lý lỗi';
  await run.step(S4, 'Người KHÔNG thuộc hội thoại gọi /room → 404 (không lộ thông tin)', async () => {
    const r = await run.call(TUAN, 'GET', `/api/conversations/${convHN}/room`);
    if (r.status !== 404) throw new Error(`Mong đợi 404, nhận ${r.status}`);
    return 'MG Tuấn (không phải thành viên) → 404';
  });

  await run.step(S4, 'Phòng không có trên pfr-api (id 999999) + có targetUserId → hành vi khi tạo hội thoại', async () => {
    const r = await run.call(HUY, 'POST', '/api/conversations', { targetUserId: NAM.userId, targetAppTypeId: 2, contextTypeId: 1, contextId: '999999' });
    if (r.status >= 400) return `bị từ chối: HTTP ${r.status}`;
    const room = await run.call(HUY, 'GET', `/api/conversations/${r.body.id}/room`);
    await openConversation(huy, r.body.id);
    await run.shot(huy, 'hội thoại gắn phòng 999999 (không có trên pfr)', panel(huy).first());
    run.warn(
      `RỦI RO (thiết kế hiện tại): vẫn tạo được hội thoại (HTTP ${r.status}), contextTitle rỗng, /room → ${room.status}. ` +
        'ConversationOpener cố ý chấp nhận khi pfr-api không trả phòng (để chat chạy khi pfr lỗi) nên roomId sai/giả vẫn lọt.',
    );
  });

  await run.step(S4, 'Hội thoại có phòng không tồn tại trên pfr (dữ liệu seed) → /room 404, giao diện vẫn hiện tên đã lưu', async () => {
    const HOANGANH = { userId: 'seed-customer-hoanganh', app: 'customer', name: 'Hoàng Anh' };
    const list = await run.call(HOANGANH, 'GET', '/api/conversations?limit=50');
    const seeded = list.body.items.find((c) => c.contextTypeId === 1 && c.contextTitle && !/^\d+$/.test(c.contextId ?? ''));
    if (!seeded) {
      run.warn('Không có hội thoại seed gắn phòng để kiểm tra');
      return;
    }
    const r = await run.call(HOANGANH, 'GET', `/api/conversations/${seeded.id}/room`);
    if (r.status !== 404) throw new Error(`Mong đợi 404, nhận ${r.status}`);
    const ha = await run.agent({ key: 'khach-web-2', label: 'Khách Hoàng Anh (web)', ...HOANGANH, kind: 'web' });
    await ha.page.locator('pt-conversation-item').first().waitFor({ timeout: TIMEOUT });
    await openConversation(ha, seeded.id);
    await panel(ha).first().getByText(seeded.contextTitle.split(' · ')[0]).first().waitFor({ timeout: TIMEOUT });
    await run.shot(ha, 'pfr không có phòng → hiện tên đã lưu, không lỗi', panel(ha).first());
    return `contextId="${seeded.contextId}" → 404, panel hiện "${seeded.contextTitle}"`;
  });

  // ------------------------------------------------------------- 5. pfr-api calls
  const S5 = '5. Lời gọi chat → pfr-api';
  await run.step(S5, 'Chat chỉ gọi endpoint đọc của pfr (/Apartment/Detail) và có cache 5 phút', async () => {
    const calls = await (await fetch(`${PFR}/__calls`)).json();
    const rows = calls.map((c) => `<tr><td>${c.at.slice(11, 19)}</td><td>${c.method}</td><td><code>${c.path}</code></td><td>${c.auth ?? '—'}</td></tr>`).join('');
    run.note('Nhật ký request chat → pfr-api (stub)', `<table><tr><th>Giờ (UTC)</th><th>Method</th><th>Đường dẫn</th><th>Authorization</th></tr>${rows}</table>`);
    const writes = calls.filter((c) => c.method !== 'GET' || /\/Building\/Detail/i.test(c.path));
    const per = {};
    for (const c of calls) per[c.path] = (per[c.path] ?? 0) + 1;
    const dup = Object.entries(per).filter(([, n]) => n > 1);
    if (writes.length) run.warn(`Có ${writes.length} lời gọi /Building/Detail (endpoint này GHI lượt xem ở pfr-api)`);
    else if (dup.length) run.warn(`Gọi lặp (cache?): ${dup.map(([p, n]) => `${p}×${n}`).join(', ')}`);
    return `${calls.length} lời gọi: ${Object.entries(per).map(([p, n]) => `${p}×${n}`).join(', ')}`;
  });

  await run.step(S5, 'Không có lỗi JavaScript trên các agent', async () => {
    const js = run.agents.flatMap((a) => a.consoleErrors.map((e) => `${a.key}: ${e}`));
    if (js.length) run.warn(`${js.length} lỗi JS, ví dụ: ${js[0].slice(0, 180)}`);
    return js.length ? '' : `${run.agents.length} agent, 0 lỗi JS`;
  });
} finally {
  run.note(
    'Luồng tích hợp pfr-api → chat',
    `<ol>
<li><b>Gắn phòng vào hội thoại</b>: app/web gọi <code>POST /api/conversations { contextType: 1 (Room), contextId: &lt;Apartment.Id pfr&gt;, targetUserId }</code>
 (app native: <code>chat:open { roomId, targetUserId }</code>). Chat gọi pfr <code>GET /Apartment/Detail?id=</code> để lưu sẵn tên phòng (ContextTitle).</li>
<li><b>Xem thông tin phòng</b>: chat-web gọi <code>GET /api/conversations/{id}/room</code> (MỚI) → chat-server gọi pfr <code>/Apartment/Detail</code> (cache 5 phút) →
 cột "Phòng đang trao đổi" hiện ảnh (Medias[0] = ServerPath + FileViewPath), tên tòa · phòng, FullAddress, giá (ưu tiên PromotionPrice), tag diện tích/tầng/trạng thái.</li>
<li><b>Thẻ phòng</b>: gửi <code>MessageType=RoomCard { roomId }</code> → server lấy dữ liệu pfr, lưu snapshot vào tin, phát realtime.</li>
<li><b>Bấm "Xem"</b>: web gửi bridge <code>nav:room { roomId, buildingId }</code> → app mở màn Chi tiết phòng native.</li>
</ol>
<p><b>Cấu hình</b> (biến môi trường): <code>PhongTot__ApiBaseUrl</code> = URL pfr-api; production <code>PhongTot__UseFake=false</code>;
 dev dùng tài khoản giả + phòng thật: <code>PhongTot__UseFake=true</code> + <code>PhongTot__UseRealRoomCatalog=true</code>; ảnh đường dẫn tương đối: <code>PhongTot__MediaBaseUrl</code>.</p>`,
  );
  run.note(
    'Phát hiện khi đọc mã pfr-api',
    `<ul>
<li><b>/Building/Detail GHI dữ liệu</b> (BuildingService.BuildingDetail → SaveViewAsync + TrackAreaAsync): mỗi lần chat lấy tòa nhà sẽ cộng lượt xem. Đề nghị pfr-api thêm endpoint đọc thuần cho service-to-service.</li>
<li><b>Building.UserName / Manager đã bị comment</b> trong BuildingPropertyModel → chat không biết môi giới/chủ nhà phụ trách phòng; "Nhắn môi giới" phải luôn truyền <code>targetUserId</code>.</li>
<li>Không có trường ảnh đại diện; ảnh nằm trong <code>Medias</code> (đã sửa PfrRoomCatalog đọc đúng). Trước khi sửa, ảnh phòng luôn trống.</li>
<li>Phòng không tồn tại không được cache → mỗi lần mở hội thoại gọi lại pfr (xem nhật ký: id 999999, suha-phu-my-p402). Đề nghị cache âm ngắn (1 phút).</li>
<li>Trạng thái "Sắp trống" (LeaseStatus=4) hiện "Còn 1 phòng" giống "Đang trống" — cân nhắc hiển thị riêng.</li>
</ul>`,
  );
  run.writeReport('pfr-api: stub cùng định dạng JSON với pfr-api thật (ApartmentDetailModel, PascalCase)');
  await run.close();
}
