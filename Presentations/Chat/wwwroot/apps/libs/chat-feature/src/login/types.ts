import type { AppKey, WebSessionInfo } from '@phongtot/chat-core';

/** Kết quả màn đăng nhập: token + vai trò đã chọn + thông tin phiên. */
export interface WebLoginOutcome {
  token: string;
  app: AppKey;
  session: WebSessionInfo;
}
