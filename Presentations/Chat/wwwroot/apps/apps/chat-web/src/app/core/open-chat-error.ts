import { AppType, HttpError } from '@phongtot/chat-core';

/** Nội dung hộp thoại "không mở được cuộc trò chuyện". */
export interface OpenChatError {
  message: string;
  /** Mã để hỗ trợ tra nguyên nhân (errorCode của server, hoặc `HTTP_<status>` / `network`). Không chứa dữ liệu cá nhân. */
  code: string;
  /** Lỗi tạm thời (mạng, máy chủ) → cho bấm "Thử lại". */
  canRetry: boolean;
  /** Cho bấm "Nhắn Phòng Tốt Hỗ trợ" (không có khi chính tài khoản đang bị hạn chế / khoá). */
  canContactSupport: boolean;
}

/** Chính người gửi bị hạn chế / không có quyền dùng vai trò này → hộp thư Hỗ trợ cũng bị server từ chối. */
const SENDER_BLOCKED = new Set(['participant_restricted', 'participant_banned', 'app_not_allowed']);

function roleName(target: AppType | null): string {
  switch (target) {
    case AppType.Host:
      return 'Chủ nhà';
    case AppType.Broker:
      return 'Môi giới';
    default:
      return 'Người nhận';
  }
}

/**
 * Đổi lỗi của `POST /api/conversations` thành câu cho người dùng.
 * @param target vai trò người nhận đã chỉ định; null = server tự tìm người phụ trách phòng / tòa nhà, hoặc đang mở Hỗ trợ.
 */
export function describeOpenChatError(err: unknown, target: AppType | null): OpenChatError {
  if (!(err instanceof HttpError)) {
    return { message: 'Không mở được cuộc trò chuyện. Vui lòng thử lại.', code: 'unknown', canRetry: true, canContactSupport: true };
  }
  if (err.status === 0) {
    return {
      message: 'Không có kết nối mạng. Vui lòng kiểm tra mạng rồi thử lại.',
      code: 'network',
      canRetry: true,
      canContactSupport: false,
    };
  }

  const code = err.problem?.code || `HTTP_${err.status}`;
  if (err.status >= 500 || err.status === 429 || err.status === 409) {
    return { message: 'Hệ thống đang bận. Vui lòng thử lại sau ít phút.', code, canRetry: true, canContactSupport: true };
  }
  if (err.status === 401) {
    return { message: 'Phiên đăng nhập đã hết hạn. Vui lòng đăng nhập lại.', code, canRetry: true, canContactSupport: false };
  }
  if (target !== null && (code === 'invalid_target_role' || code === 'not_found')) {
    return { message: `${roleName(target)} này chưa có tài khoản nhận tin nhắn.`, code, canRetry: false, canContactSupport: true };
  }
  return {
    message: err.problem?.title || 'Không mở được cuộc trò chuyện.',
    code,
    canRetry: false,
    canContactSupport: !SENDER_BLOCKED.has(code),
  };
}
