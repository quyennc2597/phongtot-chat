import { type AppType, type ContextType, type ConversationStatus, type ConversationType } from './enums';

/** Khớp `CounterpartDto` (ConversationDto.cs). */
export interface CounterpartDto {
  participantId: number;
  displayName: string;
  avatarUrl?: string | null;
  appTypeId: AppType;
  phoneMasked?: string | null;
  /** Số đầy đủ — chỉ server trả cho admin. */
  phone?: string | null;
  isOnline: boolean;
  userId?: string | null;
}

/** Khớp `ConversationListItemDto`. Thời gian là chuỗi ISO UTC. */
export interface ConversationListItemDto {
  id: string;
  typeId: ConversationType;
  statusId: ConversationStatus;
  contextTypeId: ContextType;
  contextId?: string | null;
  contextTitle?: string | null;
  lastMessageId?: number | null;
  lastMessageAt?: string | null;
  lastMessagePreview?: string | null;
  lastMessageIsMine: boolean;
  unreadCount: number;
  isFlagged: boolean;
  assignedAdminParticipantId?: number | null;
  /** (Chỉ admin, D-046) Ai đang xử lý theo góc nhìn người xem. */
  assignment?: AdminAssignmentKey | null;
  /** (Chỉ admin) Tên nhân viên đang xử lý. */
  assignedAdminName?: string | null;
  counterpart: CounterpartDto;
  /** Chỉ có ở admin giám sát: người thứ hai của cặp. */
  secondParty?: CounterpartDto | null;
}

export interface ConversationPage {
  items: ConversationListItemDto[];
  nextCursor?: string | null;
}

export interface MemberReadStateDto {
  participantId: number;
  lastReadMessageId: number;
}

/** Khớp `ConversationDetailDto` (GetConversation.cs). */
export interface ConversationDetailDto {
  conversation: ConversationListItemDto;
  readStates: MemberReadStateDto[];
  canSend: boolean;
  /** Participant của người đang xem (D-048) — tách tin "Bạn" với tin đồng nghiệp admin. */
  viewerParticipantId?: number;
}

/** Khớp `ConversationRoomDto` (GetConversationRoom.cs) — phòng / tòa nhà lấy trực tiếp từ pfr-api. */
export interface ConversationRoomDto {
  roomId: string;
  buildingId: string | null;
  buildingName: string;
  roomTitle: string | null;
  address: string | null;
  priceFrom: number | null;
  availableRooms: number | null;
  thumbUrl: string | null;
  tags: string[];
  /** Link trang tòa nhà trên phongtot.com khách đã xem (server dựng từ pfr-api). */
  pageUrl?: string | null;
}

export type ConversationFilterKey = 'all' | 'unread' | 'support';

/** Hộp thư admin: người đang xử lý hội thoại (D-046). */
export type AdminAssignmentKey = 'unassigned' | 'mine' | 'others';
/** Bộ lọc "Chưa ai nhận / Của tôi / Của người khác" ('all' = không lọc). */
export type AdminAssignmentFilter = 'all' | AdminAssignmentKey;

/** Body `POST /api/conversations` (StartConversationCommand). */
export interface StartConversationRequest {
  targetParticipantId?: number | null;
  targetUserId?: string | null;
  /** UserName pfr-api của người nhận (vd. môi giới do trang phongtot.com gửi — ADR-0029); server tự tra UserId + kiểm tra vai trò. */
  targetUserName?: string | null;
  /** Số điện thoại người nhận (môi giới do app gửi); server tra pfr-api, ưu tiên thấp hơn targetUserName / targetUserId. */
  targetPhone?: string | null;
  targetAppTypeId?: AppType | null;
  contextTypeId: ContextType;
  contextId?: string | null;
  /** D-051: đang chạy trong WebView app — server quyết định dự phòng (khách không có môi giới phù hợp → chủ nhà của phòng). */
  inApp?: boolean;
}
