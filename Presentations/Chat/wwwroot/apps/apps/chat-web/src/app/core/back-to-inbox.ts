import type { Router } from 'vue-router';

/**
 * Nút ‹ ở màn con (hội thoại, Mẫu tin) → về Danh sách tin nhắn mà KHÔNG chồng thêm lịch sử.
 *  - Vừa đi từ danh sách vào → `router.back()` (lịch sử gọn: phím Back Android ở danh sách thoát hẳn màn chat).
 *  - Mở thẳng (push / `chat:open` / link) → `replace('/')`: danh sách thay chỗ màn hiện tại, không quay vòng lại màn cũ.
 */
export function backToInbox(router: Router): void {
  const state: unknown = typeof history === 'undefined' ? null : history.state;
  const prev = state && typeof state === 'object' ? (state as { back?: unknown }).back : null;
  if (prev === '/') {
    router.back();
    return;
  }
  void router.replace('/');
}
