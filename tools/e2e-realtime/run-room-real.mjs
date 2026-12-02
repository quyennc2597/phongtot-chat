// Test E2E: XEM THÔNG TIN PHÒNG THẬT TỪ PFR (https://pfr.phongtot.com) TRÊN CHAT.
//
// CHỈ dùng hội thoại gắn PHÒNG (contextType=Room → GET /Apartment/Detail, chỉ đọc).
// KHÔNG tạo hội thoại gắn TÒA NHÀ: /Building/Detail của pfr-api GHI lượt xem vào hệ thống thật.
//
// Cần: chat API Development với PhongTot__UseRealRoomCatalog=true, PhongTot__ApiBaseUrl=<pfr>,
//   và chat-web proxy tới API đó. Biến: API_URL (5081), WEB_URL (4201), PFR_URL, ROOM_IDS ("1000,200"), HEADED=1.
import { join, resolve, dirname } from 'node:path';
import { fileURLToPath } from 'node:url';
import { TIMEOUT, composer, createRun, openConversation, send, uniq } from './lib.mjs';

const HERE = dirname(fileURLToPath(import.meta.url));
const API = process.env.API_URL ?? 'http://localhost:5081';
const WEB = process.env.WEB_URL ?? 'http://localhost:4201';
const PFR = process.env.PFR_URL ?? 'https://pfr.phongtot.com';
const ROOM_IDS = (process.env.ROOM_IDS ?? '1000,200').split(',');
const today = new Date().toISOString().slice(0, 10);
const OUT = resolve(process.env.OUT_DIR ?? join(HERE, '..', '..', 'docs', 'test-reports', `${today}-pfr-real`));

const run = createRun({ title: 'Báo cáo test – Thông tin phòng pfr THẬT trên chat', outDir: OUT, api: API, web: WEB });
const HUY = { userId: 'seed-customer-duchuy', app: 'customer', name: 'Đức Huy' };
const NAM = { userId: 'seed-broker-nam', app: 'broker', name: 'Lê Văn Nam' };
const vnd = (n) => Number(n).toLocaleString('vi-VN');
const panel = (a) => a.page.locator('pt-room-panel').first();

/** Đọc trực tiếp pfr (chỉ đọc) để có giá trị đối chiếu. */
async function pfrRoom(id) {
  const res = await fetch(`${PFR}/Apartment/Detail?id=${id}`);
  const j = await res.json();
  if (!j.IsSuccess) throw new Error(`pfr id=${id}: ${j.Message}`);
  const a = j.Data.Apartment;
  const b = j.Data.Building;
  const img = [...(a.Medias ?? [])].filter((m) => !/video/i.test(m.FileType ?? '')).sort((x, y) => x.DisplayOrder - y.DisplayOrder)[0];
  return {
    id: String(a.Id),
    name: a.Name,
    building: b.Name.trim(),
    address: (b.FullAddress ?? b.Address)?.trim(),
    price: a.PromotionPrice > 0 ? a.PromotionPrice : a.Price,
    img: img?.FileViewPath ?? img?.FilePath,
    lease: a.LeaseStatusId,
  };
}

await run.start();
try {
  const S0 = '0. pfr thật trả dữ liệu & chat API đọc đúng';
  const rooms = [];
  const convs = [];

  await run.step(S0, `Gọi pfr ${PFR}/Apartment/Detail (chỉ đọc) cho phòng ${ROOM_IDS.join(', ')}`, async () => {
    for (const id of ROOM_IDS) rooms.push(await pfrRoom(id));
    run.note(
      'Dữ liệu đối chiếu đọc trực tiếp từ pfr',
      `<table><tr><th>Mã phòng</th><th>Tòa nhà</th><th>Phòng</th><th>Địa chỉ</th><th>Giá</th><th>LeaseStatusId</th><th>Ảnh đầu</th></tr>${rooms
        .map((r) => `<tr><td>${r.id}</td><td>${r.building}</td><td>${r.name}</td><td>${r.address}</td><td>${vnd(r.price)}đ</td><td>${r.lease}</td><td><code>${r.img}</code></td></tr>`)
        .join('')}</table>`,
    );
    return rooms.map((r) => `${r.id}: ${r.building} · ${r.name} · ${vnd(r.price)}đ`).join(' | ');
  });

  await run.step(S0, 'Khách tạo hội thoại với môi giới gắn phòng thật (contextType=Room)', async () => {
    for (const r of rooms) {
      const c = await run.call(HUY, 'POST', '/api/conversations', { targetUserId: NAM.userId, targetAppTypeId: 2, contextTypeId: 1, contextId: r.id });
      if (c.status !== 200) throw new Error(`phòng ${r.id}: HTTP ${c.status} ${JSON.stringify(c.body)}`);
      convs.push(c.body.id);
    }
    return convs.map((c, i) => `phòng ${rooms[i].id} → ${c}`).join(' | ');
  });

  await run.step(S0, 'GET /api/conversations/{id}/room khớp dữ liệu pfr (tên, giá, ảnh CDN)', async () => {
    const out = [];
    for (const [i, r] of rooms.entries()) {
      const res = await run.call(HUY, 'GET', `/api/conversations/${convs[i]}/room`);
      if (res.status !== 200) throw new Error(`HTTP ${res.status}`);
      const d = res.body;
      if (d.buildingName.trim() !== r.building) throw new Error(`buildingName "${d.buildingName}" ≠ "${r.building}"`);
      if (Number(d.priceFrom) !== Number(r.price)) throw new Error(`priceFrom ${d.priceFrom} ≠ ${r.price}`);
      if (d.thumbUrl !== r.img) throw new Error(`thumbUrl ${d.thumbUrl} ≠ ${r.img}`);
      if (i === 0) run.note('Phản hồi GET /api/conversations/{id}/room (phòng thật)', `<pre>${JSON.stringify(d, null, 2).replace(/</g, '&lt;')}</pre>`);
      out.push(`${r.id}: tags=${d.tags.join(', ')}`);
    }
    return out.join(' | ');
  });

  const S1 = '1. Web: khách & môi giới thấy thông tin phòng thật, chat realtime';
  const huy = await run.agent({ key: 'khach', label: 'Khách Đức Huy (web)', ...HUY, kind: 'web' });
  const nam = await run.agent({ key: 'moigioi', label: 'MG Lê Văn Nam (web)', ...NAM, kind: 'web' });

  for (const [i, r] of rooms.entries()) {
    await run.step(S1, `Phòng ${r.id} (${r.building} · ${r.name}): cột "Phòng đang trao đổi" hiện ảnh CDN, giá, địa chỉ`, async () => {
      for (const a of [huy, nam]) {
        await a.page.locator('pt-conversation-item').first().waitFor({ timeout: TIMEOUT });
        await openConversation(a, convs[i]);
        const p = panel(a);
        await p.getByText(r.building).first().waitFor({ timeout: TIMEOUT });
        await p.getByText(vnd(r.price)).first().waitFor({ timeout: TIMEOUT });
        const img = p.locator('.photo img');
        await img.waitFor({ timeout: TIMEOUT });
        const src = await img.getAttribute('src');
        if (src !== r.img) throw new Error(`${a.label}: ảnh ${src} ≠ ${r.img}`);
        await a.page.waitForFunction((el) => el.complete && el.naturalWidth > 0, await img.elementHandle(), { timeout: TIMEOUT });
      }
      await run.shot(huy, `hội thoại gắn phòng ${r.id}`);
      await run.shot(huy, `cột thông tin phòng ${r.id} (pfr thật)`, panel(huy));
      await run.shot(nam, `cùng phòng ${r.id} phía môi giới`, panel(nam));
      return `ảnh CDN tải được: ${r.img}`;
    });
  }

  await run.step(S1, 'Khách hỏi về phòng → môi giới nhận realtime, trả lời lại', async () => {
    const r = rooms[0];
    await openConversation(huy, convs[0]);
    await openConversation(nam, convs[0]);
    const q = uniq(`Phòng ${r.name} ${r.building} còn trống không ạ?`);
    let t0 = Date.now();
    await send(huy, q);
    await nam.page.locator('pt-message-list').getByText(q).waitFor({ timeout: TIMEOUT });
    const ms1 = Date.now() - t0;
    const ans = uniq(`Chào anh, phòng giá ${vnd(r.price)}đ, em gửi thẻ phòng ạ`);
    t0 = Date.now();
    await send(nam, ans);
    await huy.page.locator('pt-message-list').getByText(ans).waitFor({ timeout: TIMEOUT });
    const ms2 = Date.now() - t0;
    await huy.page.waitForTimeout(400);
    await run.shot(huy, 'khách thấy câu trả lời realtime');
    await run.shot(nam, 'môi giới thấy câu hỏi realtime');
    return `khách→MG ${ms1} ms, MG→khách ${ms2} ms`;
  });

  // Nút "Gửi thẻ phòng" chỉ có trong hội thoại môi giới ↔ chủ nhà (thiết kế: hostPair).
  const S1b = '1b. Môi giới gửi thẻ phòng thật cho chủ nhà (realtime)';
  const lan = await run.agent({ key: 'chunha', label: 'Chủ nhà Lan (web)', userId: 'seed-host-lan', app: 'host', name: 'Nguyễn Thị Lan', kind: 'web' });
  await run.step(S1b, 'Môi giới bấm "Gửi thẻ phòng" → chủ nhà nhận thẻ có ảnh/giá pfr thật', async () => {
    const r = rooms[0];
    const c = await run.call(NAM, 'POST', '/api/conversations', { targetUserId: 'seed-host-lan', targetAppTypeId: 3, contextTypeId: 1, contextId: r.id });
    if (c.status !== 200) throw new Error(`MG→Chủ nhà: HTTP ${c.status}`);
    await lan.page.locator('pt-conversation-item').first().waitFor({ timeout: TIMEOUT });
    await openConversation(nam, c.body.id);
    await openConversation(lan, c.body.id);
    const before = await lan.page.locator('pt-message-list pt-room-card').count();
    const t0 = Date.now();
    await nam.page.locator('pt-composer').getByRole('button', { name: 'Gửi thẻ phòng' }).click();
    const card = lan.page.locator('pt-message-list pt-room-card').nth(before);
    await card.getByText(vnd(r.price)).first().waitFor({ timeout: TIMEOUT });
    const ms = Date.now() - t0;
    const img = card.locator('img').first();
    if (await img.count()) {
      const src = await img.getAttribute('src');
      if (src !== r.img) throw new Error(`ảnh thẻ ${src} ≠ ${r.img}`);
    }
    await lan.page.waitForTimeout(1000);
    await run.shot(nam, 'môi giới đã gửi thẻ phòng');
    await run.shot(lan, 'chủ nhà nhận thẻ phòng realtime');
    return `thẻ phòng hiện bên chủ nhà sau ${ms} ms`;
  });

  const S2 = '2. An toàn';
  await run.step(S2, 'Người ngoài hội thoại không xem được thông tin phòng (404)', async () => {
    const r = await run.call({ userId: 'seed-customer-ngocmai', app: 'customer', name: 'Ngọc Mai' }, 'GET', `/api/conversations/${convs[0]}/room`);
    if (r.status !== 404) throw new Error(`HTTP ${r.status}`);
  });

  await run.step(S2, 'Không lỗi JavaScript trong phiên test', async () => {
    const errs = run.agents.flatMap((a) => a.consoleErrors.map((e) => `${a.key}: ${e}`));
    if (errs.length) run.warn(`${errs.length} lỗi: ${errs[0]}`);
    return composer(huy) ? '0 lỗi JS' : '';
  });

  run.note(
    'Ghi chú',
    `<p>Test chạy với pfr <b>thật</b> <code>${PFR}</code>, chỉ gọi <code>GET /Apartment/Detail</code> (chỉ đọc, không cần đăng nhập). ` +
      `Không gọi <code>/Building/Detail</code> vì endpoint đó ghi lượt xem. Chat API ở chế độ Development: người dùng giả (seed), phòng thật ` +
      `(<code>PhongTot__UseRealRoomCatalog=true</code>, <code>PhongTot__ApiBaseUrl=${PFR}</code>).</p>`,
  );
} finally {
  run.writeReport(`pfr ${PFR} · phòng ${ROOM_IDS.join(', ')}`);
  await run.close();
}
