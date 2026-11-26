// pfr-api GIẢ LẬP cho test tích hợp "xem thông tin phòng pfr trên chat".
// Trả đúng hình dạng JSON của pfr-api thật (Newtonsoft PascalCase, ReturnResult { IsSuccess, Message, Data }):
//   GET /Apartment/Detail?id=   → Data = ApartmentDetailModel { Apartment: ApartmentItemApiModel, Building: BuildingPropertyModel }
//   GET /Building/Detail?id=    → Data = BuildingModel
//   GET /uploads/...            → ảnh phòng (SVG) theo Medias[].ServerPath + FileViewPath
//   GET /__calls                → nhật ký các request chat đã gọi (để đưa vào báo cáo)
// Chạy: node pfr-stub.mjs [port=5090]

import { createServer } from 'node:http';

const PORT = Number(process.argv[2] ?? 5090);
const SERVER = `http://localhost:${PORT}`;
const calls = [];

const media = (id, file, order) => ({
  Id: id,
  ServerPath: SERVER,
  FilePath: `wwwroot/uploads/2026/11/${file}`,
  FileViewPath: `uploads/2026/11/${file}`,
  FileType: 'image/svg+xml',
  DisplayOrder: order,
  FileName: file,
});

const BUILDINGS = {
  512: { Id: 512, Name: 'Suha Home Phú Mỹ', Address: 'Ngõ 12 Phú Mỹ', StreetNumber: '12', FullAddress: 'Ngõ 12 Phú Mỹ, Mỹ Đình 2, Nam Từ Liêm, Hà Nội', Highlight: 'Gần Keangnam, có thang máy', Url: '/toa-nha/suha-home-phu-my-512' },
  733: { Id: 733, Name: 'TA Home Trần Điền', Address: '45 Trần Điền', StreetNumber: '45', FullAddress: '45 Trần Điền, Định Công, Hoàng Mai, Hà Nội', Highlight: 'Ban công rộng', Url: '/toa-nha/ta-home-tran-dien-733' },
};

const APARTMENTS = {
  10234: { Id: 10234, BuildingId: 512, Name: 'P.402', LeaseStatusId: 1, IsActive: true, StatusId: 1, FloorNumber: 4, Acreage: 28.5, TypeId: 4, Price: 6500000.0, PromotionPrice: 6200000.0, OccupancyMax: 2, MotorcycleMax: 2, Medias: [media(2, 'p402-bep.svg', 2), media(1, 'p402-phong.svg', 1)] },
  20871: { Id: 20871, BuildingId: 733, Name: 'P.305', LeaseStatusId: 4, IsActive: true, StatusId: 1, FloorNumber: 3, Acreage: 32, TypeId: 1, Price: 5200000.0, PromotionPrice: null, OccupancyMax: 3, MotorcycleMax: 2, Medias: [media(5, 'p305.svg', 1)] },
};

const COLORS = { 'p402-phong.svg': ['#0f766e', '#99f6e4', 'Suha Home · P.402'], 'p402-bep.svg': ['#9a3412', '#fed7aa', 'P.402 · Bếp'], 'p305.svg': ['#1e3a8a', '#bfdbfe', 'TA Home · P.305'] };

function roomSvg(file) {
  const [dark, light, label] = COLORS[file] ?? ['#374151', '#e5e7eb', file];
  return `<svg xmlns="http://www.w3.org/2000/svg" width="640" height="400" viewBox="0 0 640 400">
  <rect width="640" height="400" fill="${light}"/>
  <rect x="0" y="300" width="640" height="100" fill="${dark}" opacity=".25"/>
  <rect x="60" y="70" width="170" height="150" rx="6" fill="#fff" stroke="${dark}" stroke-width="6"/>
  <line x1="145" y1="70" x2="145" y2="220" stroke="${dark}" stroke-width="4"/><line x1="60" y1="145" x2="230" y2="145" stroke="${dark}" stroke-width="4"/>
  <rect x="300" y="210" width="260" height="70" rx="10" fill="${dark}"/><rect x="300" y="180" width="80" height="40" rx="8" fill="#fff"/>
  <circle cx="520" cy="90" r="30" fill="${dark}" opacity=".5"/><rect x="516" y="120" width="8" height="90" fill="${dark}"/>
  <text x="32" y="372" font-family="Segoe UI, sans-serif" font-size="28" font-weight="700" fill="${dark}">${label} — ảnh từ pfr-api</text>
</svg>`;
}

const ok = (Data) => ({ IsSuccess: true, Message: 'Lấy dữ liệu thành công', Data });
const fail = (Message) => ({ IsSuccess: false, Message, Data: null });

createServer((req, res) => {
  const url = new URL(req.url, SERVER);
  const send = (status, body, type = 'application/json; charset=utf-8') => {
    res.writeHead(status, { 'Content-Type': type, 'Access-Control-Allow-Origin': '*' });
    res.end(typeof body === 'string' ? body : JSON.stringify(body));
  };
  if (url.pathname === '/__calls') return send(200, calls);
  if (!url.pathname.startsWith('/uploads/')) {
    calls.push({ at: new Date().toISOString(), method: req.method, path: url.pathname + url.search, auth: req.headers.authorization ? 'Bearer ***' : null });
  }

  if (url.pathname.startsWith('/uploads/')) {
    const file = url.pathname.split('/').pop();
    return COLORS[file] ? send(200, roomSvg(file), 'image/svg+xml') : send(404, 'not found', 'text/plain');
  }
  const id = Number(url.searchParams.get('id'));
  if (url.pathname.toLowerCase() === '/apartment/detail') {
    const a = APARTMENTS[id];
    if (!a) return send(400, fail('Không tìm thấy Phòng'));
    return send(200, ok({ Apartment: { ...a, Furnitures: [], Conveniences: [] }, Building: BUILDINGS[a.BuildingId] }));
  }
  if (url.pathname.toLowerCase() === '/building/detail') {
    const b = BUILDINGS[id];
    if (!b) return send(400, fail('Không tìm thấy Tòa nhà'));
    const rooms = Object.values(APARTMENTS).filter((a) => a.BuildingId === id);
    return send(200, ok({ ...b, Price: Math.min(...rooms.map((r) => r.Price)), Medias: rooms[0]?.Medias ?? [] }));
  }
  return send(404, fail('Not found'));
}).listen(PORT, () => console.log(`pfr-api stub: ${SERVER}`));
