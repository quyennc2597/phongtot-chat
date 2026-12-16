/**
 * Hợp đồng pt-bridge (WebView ↔ React Native) — PROMPT mục 12.
 * KHÔNG đổi tên sự kiện / kiểu trường nếu chưa thống nhất với đội React Native + Tech Lead.
 *
 * File này chỉ chứa kiểu + hằng số, không phụ thuộc DOM hay React Native,
 * nên dùng được ở cả chat-web (Angular) và app React Native.
 */

/**
 * Loại app đang nhúng chat (giá trị trong bridge). Mỗi vai trò là một app riêng; một tài khoản có thể có nhiều vai trò
 * nên app PHẢI nói rõ mình là app nào (server kiểm tra token có vai trò đó — ChatIdentityReader).
 * `admin` (app Phòng Tốt for Work) thêm 08/12/2026, tương thích ngược (BRIDGE_VERSION 3): WebView mở `/admin/`.
 */
export type AppType = 'customer' | 'broker' | 'host' | 'admin';

/** Mã AppType của pfr-api tương ứng (dùng cho header `X-App-Type`). */
export type PfrAppCode = 'PFR' | 'PFP' | 'PFH' | 'PFW';

export type MediaKind = 'image' | 'video';
export type FileKind = 'image' | 'video' | 'document';
export type FileSavedTo = 'gallery' | 'files';
export type FileErrorReason = 'permission_denied' | 'network' | 'expired_url' | 'storage_full' | 'unknown';
/**
 * Lý do `media:cancel`: `cancelled` = người dùng đóng picker không chọn; `upload_failed` = chọn rồi nhưng upload lỗi;
 * `permission_denied` = không có quyền camera / thư viện; `unknown` = lỗi khác.
 */
export type MediaCancelReason = 'cancelled' | 'upload_failed' | 'permission_denied' | 'unknown';

// ---------------------------------------------------------------- Native → Web

export interface AuthTokenMessage {
  type: 'auth:token';
  token: string;
  appType: AppType;
}

export interface ChatOpenMessage {
  type: 'chat:open';
  conversationId?: string;
  roomId?: string;
  /**
   * Mã tòa nhà (v7) — ngữ cảnh khi app mở chat từ màn TÒA NHÀ (không có phòng cụ thể). Có `roomId` thì `roomId` được ưu tiên.
   * Không có người nhận → server tự tìm người phụ trách tòa nhà (khách → môi giới, môi giới → chủ nhà).
   */
  buildingId?: string;
  targetUserId?: string;
  /** UserName môi giới (khách nhắn môi giới — ADR-0029). Ưu tiên hơn môi giới của phòng; sai / không có → Phòng Tốt Hỗ trợ. */
  targetUserName?: string;
  /**
   * Số điện thoại môi giới (v5 — app gửi từ màn phòng / tòa nhà). Server tra pfr-api ra đúng một tài khoản môi giới;
   * không thấy → Phòng Tốt Hỗ trợ. Dùng khi app không có UserName; có `targetUserName` / `targetUserId` thì hai trường đó được ưu tiên.
   */
  targetPhone?: string;
  /**
   * Vai trò của người nhận (v6): `broker` → nhắn môi giới, `host` → nhắn chủ nhà; người nhận lấy theo `targetUserName`
   * (hoặc `targetUserId` / `targetPhone`). Server kiểm tra tài khoản có đúng vai trò đó. Không gửi → mặc định theo app
   * (khách → môi giới, môi giới → chủ nhà, chủ nhà → môi giới).
   */
  targetAppType?: ChatTargetAppType;
}

/** Vai trò người nhận app chỉ định trong `chat:open` (v6). */
export type ChatTargetAppType = 'broker' | 'host';

export interface MediaPickedMessage {
  type: 'media:picked';
  attachmentId: number;
  key: string;
  kind: MediaKind;
  thumbKey?: string;
}

/**
 * Kết thúc lượt `media:pick` mà KHÔNG còn ảnh nào gửi tiếp (bổ sung 08/12/2026, BRIDGE_VERSION 4, tương thích ngược):
 *  - người dùng mở picker rồi huỷ (`reason: 'cancelled'`),
 *  - upload lỗi (`upload_failed`) — có thể gửi SAU vài `media:picked` thành công (web giữ các ảnh đã upload),
 *  - không có quyền (`permission_denied`).
 * Native PHẢI gửi đúng một `media:cancel` khi lượt chọn kết thúc mà chưa đủ `max` ảnh vì một trong các lý do trên;
 * nếu tất cả ảnh đã upload xong thì KHÔNG cần gửi (web tự kết thúc sau `mediaIdleMs`).
 */
export interface MediaCancelMessage {
  type: 'media:cancel';
  kind?: MediaKind;
  reason?: MediaCancelReason;
  /** Thông báo ngắn cho người dùng (tuỳ chọn, ≤ 200 ký tự). Web có câu mặc định theo `reason`. */
  message?: string;
}

export interface LocationResultMessage {
  type: 'location:result';
  lat: number;
  lng: number;
  accuracy: number;
}

export interface FileProgressMessage {
  type: 'file:progress';
  id: string;
  percent: number;
}

export interface FileDoneMessage {
  type: 'file:done';
  id: string;
  localPath: string;
  savedTo: FileSavedTo;
}

export interface FileErrorMessage {
  type: 'file:error';
  id: string;
  reason: FileErrorReason;
}

export interface AppForegroundMessage {
  type: 'app:foreground';
}

export interface AppBackgroundMessage {
  type: 'app:background';
}

export type NativeToWeb =
  | AuthTokenMessage
  | ChatOpenMessage
  | MediaPickedMessage
  | MediaCancelMessage
  | LocationResultMessage
  | FileProgressMessage
  | FileDoneMessage
  | FileErrorMessage
  | AppForegroundMessage
  | AppBackgroundMessage;

export type NativeToWebType = NativeToWeb['type'];

// ---------------------------------------------------------------- Web → Native

/**
 * Web cần token: CHƯA có token, token sắp/đã hết hạn, hoặc server từ chối (401 / `token_expired`).
 * Hợp đồng không có sự kiện "auth:request" riêng — Tech Lead chốt 19/11/2026: `auth:expired` cũng là
 * yêu cầu xin token. Native trả lời bằng `auth:token`: lần 1 gửi token hiện tại (làm mới nếu sắp hết hạn),
 * lần 2+ liên tiếp thì BẮT BUỘC làm mới qua SSO; không làm mới được → về màn đăng nhập.
 */
export interface AuthExpiredMessage {
  type: 'auth:expired';
}

export interface MediaPickMessage {
  type: 'media:pick';
  kind: MediaKind;
  max?: number;
  /**
   * Hội thoại đang mở — native cần để upload (`POST /api/files` yêu cầu conversationId).
   * Trường TUỲ CHỌN, bổ sung 19/11/2026 (Tech Lead duyệt, tương thích ngược, BRIDGE_VERSION 2).
   * Native ưu tiên trường này; thiếu thì fallback đọc URL WebView `#/c/{conversationId}`.
   */
  conversationId?: string;
}

export interface LocationRequestMessage {
  type: 'location:request';
}

export interface UnreadCountMessage {
  type: 'unread:count';
  count: number;
}

/** Mở màn Chi tiết phòng NATIVE. */
export interface NavRoomMessage {
  type: 'nav:room';
  roomId: string;
  buildingId?: string;
}

/**
 * Mở màn Chi tiết tòa nhà NATIVE (bổ sung 08/12/2026, BRIDGE_VERSION 4).
 * Web gửi khi người dùng bấm link tòa nhà (tin "Khách đang xem", thẻ tòa nhà) trong WebView — thay vì mở trang phongtot.com.
 */
export interface NavBuildingMessage {
  type: 'nav:building';
  buildingId: string;
}

/** Mở màn phiếu cọc / thanh toán NATIVE. */
export interface NavDepositMessage {
  type: 'nav:deposit';
  depositId: string;
}

export interface NavCallMessage {
  type: 'nav:call';
  phone: string;
}

export interface NavBackMessage {
  type: 'nav:back';
}

export interface NavCloseMessage {
  type: 'nav:close';
}

export interface FileDownloadMessage {
  type: 'file:download';
  id: string;
  url: string;
  fileName: string;
  mime: string;
  kind: FileKind;
  sizeBytes?: number;
}

/** Mở file đã tải bằng trình xem của máy. */
export interface FileOpenMessage {
  type: 'file:open';
  id: string;
  localPath: string;
  mime: string;
}

/** Mở bảng Chia sẻ của hệ điều hành. */
export interface FileShareMessage {
  type: 'file:share';
  id: string;
  localPath: string;
  mime: string;
}

export type WebToNative =
  | AuthExpiredMessage
  | MediaPickMessage
  | LocationRequestMessage
  | UnreadCountMessage
  | NavRoomMessage
  | NavBuildingMessage
  | NavDepositMessage
  | NavCallMessage
  | NavBackMessage
  | NavCloseMessage
  | FileDownloadMessage
  | FileOpenMessage
  | FileShareMessage;

export type WebToNativeType = WebToNative['type'];

/** Lấy kiểu message theo `type` (vd `MessageOf<NativeToWeb, 'auth:token'>`). */
export type MessageOf<U extends { type: string }, T extends U['type']> = Extract<U, { type: T }>;

// ---------------------------------------------------------------- Hằng số

export const APP_TYPES: readonly AppType[] = ['customer', 'broker', 'host', 'admin'];

export const NATIVE_TO_WEB_TYPES: readonly NativeToWebType[] = [
  'auth:token',
  'chat:open',
  'media:picked',
  'media:cancel',
  'location:result',
  'file:progress',
  'file:done',
  'file:error',
  'app:foreground',
  'app:background',
];

export const WEB_TO_NATIVE_TYPES: readonly WebToNativeType[] = [
  'auth:expired',
  'media:pick',
  'location:request',
  'unread:count',
  'nav:room',
  'nav:building',
  'nav:deposit',
  'nav:call',
  'nav:back',
  'nav:close',
  'file:download',
  'file:open',
  'file:share',
];

export const MEDIA_CANCEL_REASONS: readonly MediaCancelReason[] = ['cancelled', 'upload_failed', 'permission_denied', 'unknown'];

export const FILE_ERROR_REASONS: readonly FileErrorReason[] = ['permission_denied', 'network', 'expired_url', 'storage_full', 'unknown'];

/** appType bridge → mã AppType pfr-api (app khách = PFR, Pro/môi giới = PFP, Host = PFH, for Work/admin = PFW). */
export const PFR_APP_CODE: Readonly<Record<AppType, PfrAppCode>> = {
  customer: 'PFR',
  broker: 'PFP',
  host: 'PFH',
  admin: 'PFW',
};

/** Tên header gửi kèm mọi request REST khi JWT không có claim `app`. */
export const APP_TYPE_HEADER = 'X-App-Type';

/** Mẫu URL trang phòng trên web (fallback của `openRoom`). */
export const ROOM_WEB_URL = (roomId: string): string => `https://phongtot.com/phong/${encodeURIComponent(roomId)}`;

/** Deep link mở màn Chi tiết phòng trong app native. */
export const ROOM_DEEP_LINK = (roomId: string): string => `phongtot://room/${encodeURIComponent(roomId)}`;
