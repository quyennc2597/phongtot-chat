import { AppType } from '../models/enums';
import { type RoleKind } from '../view/view-models';

/**
 * Chữ viết tắt trên avatar.
 * - Hỗ trợ (Admin): "PT" (Phòng Tốt).
 * - Tên tiếng Việt ≥ 2 từ: chữ đầu của 2 từ cuối ("Nguyễn Minh Tuấn" → "MT", "Chị Lan" → "CL").
 * - 1 từ: 2 chữ đầu ("Hà" → "HÀ" → 1 chữ nếu chỉ có 1 ký tự).
 */
export function initialsOf(name: string | null | undefined, appType?: AppType | null): string {
  if (appType === AppType.Admin) {
    return 'PT';
  }
  const words = (name ?? '')
    .trim()
    .split(/\s+/)
    .filter((w) => w.length > 0);
  if (words.length === 0) {
    return '?';
  }
  if (words.length === 1) {
    return (words[0] ?? '').slice(0, 2).toLocaleUpperCase('vi-VN');
  }
  const a = words[words.length - 2] ?? '';
  const b = words[words.length - 1] ?? '';
  return `${a.charAt(0)}${b.charAt(0)}`.toLocaleUpperCase('vi-VN');
}

/** Tên ngắn (từ cuối) cho "Tuấn đang nhập...". */
export function shortName(name: string | null | undefined): string {
  const words = (name ?? '')
    .trim()
    .split(/\s+/)
    .filter((w) => w.length > 0);
  return words[words.length - 1] ?? '';
}

/** Nhãn vai trò. `admin=true`: góc nhìn admin ("Khách" thay vì "Khách thuê"). */
export function roleLabel(appType: AppType | null | undefined, admin = false): string {
  switch (appType) {
    case AppType.Customer:
      return admin ? 'Khách' : 'Khách thuê';
    case AppType.Broker:
      return 'Môi giới';
    case AppType.Host:
      return 'Chủ nhà';
    case AppType.Admin:
      return 'Hỗ trợ';
    default:
      return '';
  }
}

export function roleKind(appType: AppType | null | undefined): RoleKind | null {
  switch (appType) {
    case AppType.Customer:
      return 'customer';
    case AppType.Broker:
      return 'broker';
    case AppType.Host:
      return 'host';
    case AppType.Admin:
      return 'support';
    default:
      return null;
  }
}

/** Dòng trạng thái dưới tên ở header: "Môi giới Phòng Tốt · Đang hoạt động". */
export function presenceLine(appType: AppType | null | undefined, online: boolean): string {
  const who =
    appType === AppType.Broker
      ? 'Môi giới Phòng Tốt'
      : appType === AppType.Host
        ? 'Phòng tốt for Host'
        : appType === AppType.Admin
          ? 'Phòng Tốt Hỗ trợ'
          : appType === AppType.Customer
            ? 'Khách thuê · app Phòng tốt'
            : '';
  const state = online ? 'Đang hoạt động' : 'Ngoại tuyến';
  return who ? `${who} · ${state}` : state;
}
