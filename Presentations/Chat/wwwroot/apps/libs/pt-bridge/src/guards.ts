/**
 * Type guard cho message bridge. Dùng ở cả hai phía:
 *  - web: kiểm tra message native gửi vào (NativeToWeb),
 *  - native: kiểm tra message WebView gửi ra (WebToNative).
 * Nguyên tắc: message không đúng hợp đồng → trả false (bị bỏ qua), KHÔNG ném lỗi.
 */
import {
  APP_TYPES,
  FILE_ERROR_REASONS,
  MEDIA_CANCEL_REASONS,
  type AppType,
  type FileErrorReason,
  type FileKind,
  type MediaCancelReason,
  type MediaKind,
  type NativeToWeb,
  type WebToNative,
} from './types';

type Rec = Record<string, unknown>;

const isRecord = (v: unknown): v is Rec => typeof v === 'object' && v !== null && !Array.isArray(v);
const isStr = (v: unknown): v is string => typeof v === 'string';
const isNonEmptyStr = (v: unknown): v is string => typeof v === 'string' && v.length > 0;
const isNum = (v: unknown): v is number => typeof v === 'number' && Number.isFinite(v);
const optStr = (v: unknown): boolean => v === undefined || isStr(v);
/** SĐT: chỉ chữ số, khoảng trắng, dấu chấm, gạch, ngoặc và '+' đầu; tối đa 20 ký tự (server chuẩn hoá + kiểm tra lại). */
const optPhone = (v: unknown): boolean => v === undefined || (isStr(v) && /^\+?[\d\s.()-]{7,20}$/.test(v));
const optNum = (v: unknown): boolean => v === undefined || isNum(v);
const optTargetAppType = (v: unknown): boolean => v === undefined || v === 'broker' || v === 'host';

export const isAppType = (v: unknown): v is AppType => APP_TYPES.includes(v as AppType);
const isMediaKind = (v: unknown): v is MediaKind => v === 'image' || v === 'video';
const isFileKind = (v: unknown): v is FileKind => v === 'image' || v === 'video' || v === 'document';
const isMediaCancelReason = (v: unknown): v is MediaCancelReason => MEDIA_CANCEL_REASONS.includes(v as MediaCancelReason);
const isFileErrorReason = (v: unknown): v is FileErrorReason => FILE_ERROR_REASONS.includes(v as FileErrorReason);

/** Kiểm tra một giá trị bất kỳ có đúng là NativeToWeb hợp lệ. */
export function isNativeToWeb(v: unknown): v is NativeToWeb {
  if (!isRecord(v) || !isStr(v['type'])) return false;
  switch (v['type']) {
    case 'auth:token':
      return isNonEmptyStr(v['token']) && isAppType(v['appType']);
    case 'chat:open':
      return (
        optStr(v['conversationId']) &&
        optStr(v['roomId']) &&
        optStr(v['buildingId']) &&
        optStr(v['targetUserId']) &&
        optStr(v['targetUserName']) &&
        optPhone(v['targetPhone']) &&
        optTargetAppType(v['targetAppType'])
      );
    case 'media:picked':
      return isNum(v['attachmentId']) && isNonEmptyStr(v['key']) && isMediaKind(v['kind']) && optStr(v['thumbKey']);
    case 'media:cancel':
      return (
        (v['kind'] === undefined || isMediaKind(v['kind'])) &&
        (v['reason'] === undefined || isMediaCancelReason(v['reason'])) &&
        (v['message'] === undefined || (isStr(v['message']) && v['message'].length <= 200))
      );
    case 'location:result':
      return isNum(v['lat']) && isNum(v['lng']) && isNum(v['accuracy']);
    case 'file:progress':
      return isNonEmptyStr(v['id']) && isNum(v['percent']);
    case 'file:done':
      return isNonEmptyStr(v['id']) && isStr(v['localPath']) && (v['savedTo'] === 'gallery' || v['savedTo'] === 'files');
    case 'file:error':
      return isNonEmptyStr(v['id']) && isFileErrorReason(v['reason']);
    case 'app:foreground':
    case 'app:background':
      return true;
    default:
      return false;
  }
}

/** Kiểm tra một giá trị bất kỳ có đúng là WebToNative hợp lệ. */
export function isWebToNative(v: unknown): v is WebToNative {
  if (!isRecord(v) || !isStr(v['type'])) return false;
  switch (v['type']) {
    case 'auth:expired':
    case 'location:request':
    case 'nav:back':
    case 'nav:close':
      return true;
    case 'media:pick':
      return isMediaKind(v['kind']) && optNum(v['max']) && optStr(v['conversationId']);
    case 'unread:count':
      return isNum(v['count']) && (v['count'] as number) >= 0;
    case 'nav:room':
      return isNonEmptyStr(v['roomId']) && optStr(v['buildingId']);
    case 'nav:building':
      return isNonEmptyStr(v['buildingId']);
    case 'nav:deposit':
      return isNonEmptyStr(v['depositId']);
    case 'nav:call':
      return isNonEmptyStr(v['phone']);
    case 'file:download':
      return (
        isNonEmptyStr(v['id']) &&
        isNonEmptyStr(v['url']) &&
        isNonEmptyStr(v['fileName']) &&
        isStr(v['mime']) &&
        isFileKind(v['kind']) &&
        optNum(v['sizeBytes'])
      );
    case 'file:open':
    case 'file:share':
      return isNonEmptyStr(v['id']) && isNonEmptyStr(v['localPath']) && isStr(v['mime']);
    default:
      return false;
  }
}

/**
 * Parse dữ liệu thô (chuỗi JSON hoặc object) rồi kiểm tra bằng guard.
 * Trả `null` nếu không parse được hoặc không đúng hợp đồng.
 */
export function parseMessage<T>(raw: unknown, guard: (v: unknown) => v is T): T | null {
  let value: unknown = raw;
  if (typeof raw === 'string') {
    // Giới hạn kích thước để tránh message rác cỡ lớn.
    if (raw.length === 0 || raw.length > 64 * 1024) return null;
    try {
      value = JSON.parse(raw);
    } catch {
      return null;
    }
  }
  return guard(value) ? value : null;
}
