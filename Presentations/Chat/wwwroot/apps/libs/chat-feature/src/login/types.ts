import type { AppKey, WebSessionInfo } from '@phongtot/chat-core';

/** Kết quả màn đăng nhập: token + vai trò đã chọn + thông tin phiên. */
export interface WebLoginOutcome {
  token: string;
  app: AppKey;
  session: WebSessionInfo;
}

/**
 * Thông tin khách CHƯA đăng nhập do trang / app tích hợp truyền sang (D-057): `?customerPhone=&customerFullName=&customerUserName=`.
 * Chỉ dùng khi không có token / phiên: có SĐT → tự vào chat như khách vãng lai (ADR-0027); không có → điền sẵn form.
 * Không phải danh tính: server cấp khách mới `guest-…`, `userName` chỉ ghép vào tên hiển thị.
 */
export interface GuestHint {
  phone: string | null;
  fullName: string | null;
  userName: string | null;
}
