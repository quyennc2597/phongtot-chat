import { type AppType, type ContextType, type ConversationStatus, type ConversationType } from './enums';

/** Khớp `CounterpartDto` (ConversationDto.cs). */
export interface CounterpartDto {
  participantId: number;
  displayName: string;
  avatarUrl?: string | null;
  appTypeId: AppType;
  phoneMasked?: string | null;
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
}

export type ConversationFilterKey = 'all' | 'unread' | 'support';

/** Body `POST /api/conversations` (StartConversationCommand). */
export interface StartConversationRequest {
  targetParticipantId?: number | null;
  targetUserId?: string | null;
  targetAppTypeId?: AppType | null;
  contextTypeId: ContextType;
  contextId?: string | null;
}
