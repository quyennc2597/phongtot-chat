import { AppType } from '@phongtot/chat-core';

/**
 * Bật / tắt tạm chức năng trên trang admin (D-045). Chỉ ẩn giao diện — API và dữ liệu giữ nguyên; bật lại = đổi `true`.
 * - `broker`: môi giới (chip lọc, nhắn mới, thông báo, mẫu tin, cặp giám sát có môi giới).
 * - `roomAdmin`: "Quản lý phòng" (menu + liên kết "Mở trong quản lý phòng").
 */
export const ADMIN_FEATURES = {
  broker: false,
  roomAdmin: false,
} as const;

/** Bỏ lựa chọn "Môi giới" khi chức năng môi giới đang ẩn. */
export function withoutHiddenRoles<T>(items: readonly T[], appTypeOf: (item: T) => AppType | null | string): readonly T[] {
  if (ADMIN_FEATURES.broker) {
    return items;
  }
  return items.filter((item) => {
    const v = appTypeOf(item);
    return v !== AppType.Broker && v !== String(AppType.Broker);
  });
}
