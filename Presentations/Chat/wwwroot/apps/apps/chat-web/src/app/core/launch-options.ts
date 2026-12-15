import { type AppKey, parseAppKey } from '@phongtot/chat-core';
import { isInWebView, isParentHost } from '@phongtot/pt-bridge';

/**
 * Tuỳ chọn khởi động đọc từ URL: `?app=customer|broker|host`, `?embed=1`, `?room=<mã phòng>`, `?building=<mã tòa nhà>`,
 * `?broker=<UserName môi giới>` (nút "Chat ngay" / nút chat nổi ở phongtot.com → mở hội thoại với môi giới client gửi, không có thì
 * môi giới của phòng / tòa nhà; không có môi giới hoặc môi giới không hợp lệ → Phòng Tốt Hỗ trợ — server kiểm tra, ADR-0029).
 * Có cả `room` và `building` → dùng `room`. KHÔNG đọc token từ URL.
 * `?targetUserName=<UserName>&targetAppType=broker|host` (D-055/D-056): nhắn đúng người theo vai trò, như `chat:open` của app;
 * dùng cho mọi vai trò (server kiểm tra quyền + vai trò). `?auth=parent`: iframe nhận token từ trang cha (main.ts).
 */
export interface LaunchOptions {
  appKey: Exclude<AppKey, 'admin'>;
  embedded: boolean;
  roomId: string | null;
  /** Mã tòa nhà khách đang xem (chỉ dùng khi không có `roomId`). */
  buildingId: string | null;
  /** UserName pfr-api của môi giới. */
  brokerUserName: string | null;
  /** Link trang phongtot.com khách đang xem (`?page=`); server kiểm tra tên miền trước khi ghi "Khách đang xem". */
  pageUrl: string | null;
  /** UserName người nhận (`?targetUserName=`), mọi vai trò. */
  targetUserName: string | null;
  /** Vai trò người nhận (`?targetAppType=broker|host`). */
  targetAppType: 'broker' | 'host' | null;
}

const ID_PATTERN = /^[\w.-]{1,64}$/;
const USERNAME_PATTERN = /^[\w.@+-]{1,64}$/;

function readParam(name: string): string | null {
  if (typeof window === 'undefined') {
    return null;
  }
  const fromSearch = new URLSearchParams(window.location.search).get(name);
  if (fromSearch !== null) {
    return fromSearch;
  }
  // HashLocationStrategy: tham số có thể nằm sau dấu # (vd "#/?app=broker").
  const hash = window.location.hash;
  const q = hash.indexOf('?');
  return q >= 0 ? new URLSearchParams(hash.slice(q + 1)).get(name) : null;
}

/** Chỉ nhận link http(s) tuyệt đối, tối đa 500 ký tự, bỏ phần `#` (server kiểm tra lại tên miền). */
function readPageUrl(raw: string | null): string | null {
  const value = raw?.trim() ?? '';
  if (!value || value.length > 1000) {
    return null;
  }
  try {
    const u = new URL(value);
    if (u.protocol !== 'http:' && u.protocol !== 'https:') {
      return null;
    }
    u.hash = '';
    const clean = u.toString();
    return clean.length <= 500 ? clean : null;
  } catch {
    return null;
  }
}

export function readLaunchOptions(fallbackApp: string | null = null): LaunchOptions {
  const key = parseAppKey(readParam('app') ?? fallbackApp);
  const appKey = key === null || key === 'admin' ? 'customer' : key;
  const embedded =
    readParam('embed') === '1' ||
    isInWebView() ||
    isParentHost() ||
    (typeof document !== 'undefined' && document.documentElement.classList.contains('pt-embed'));
  if (embedded && typeof document !== 'undefined') {
    document.documentElement.classList.add('pt-embed');
  }
  const room = readParam('room')?.trim() ?? '';
  const roomId = ID_PATTERN.test(room) ? room : null;
  const building = readParam('building')?.trim() ?? '';
  const buildingId = roomId === null && ID_PATTERN.test(building) ? building : null;
  // Chỉ khách nhắn môi giới mới dùng `broker`; chỉ lấy mã — tên / ảnh môi giới luôn lấy từ server.
  const broker = readParam('broker')?.trim() ?? '';
  const brokerUserName = (appKey === 'customer' || appKey === 'host') && USERNAME_PATTERN.test(broker) ? broker : null;
  const pageUrl = readPageUrl(readParam('page'));
  const target = readParam('targetUserName')?.trim() ?? '';
  const targetUserName = USERNAME_PATTERN.test(target) ? target : null;
  const rawType = readParam('targetAppType');
  const targetAppType = rawType === 'broker' || rawType === 'host' ? rawType : null;
  return { appKey, embedded, roomId, buildingId, brokerUserName, pageUrl, targetUserName, targetAppType };
}
