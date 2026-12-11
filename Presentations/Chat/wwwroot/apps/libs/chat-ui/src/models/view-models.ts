// =============================================================================
// View model cho component hiển thị. BẢN SAO CẤU TRÚC của `libs/chat-core/src/view/view-models.ts`
// (chat-ui không được import chat-core và ngược lại — TypeScript so khớp theo cấu trúc).
// Sửa file này thì sửa y hệt file bên chat-core.
// =============================================================================

export type RoleKind = 'customer' | 'broker' | 'host' | 'support';

export interface ConversationItemView {
  id: string;
  name: string;
  initials: string;
  avatarUrl: string | null;
  role: RoleKind | null;
  roleLabel: string;
  online: boolean;
  time: string;
  context: string | null;
  preview: string;
  unread: number;
  flagged: boolean;
  /** (Admin) Người đang xử lý; null/không có → không hiện. */
  assignee?: AssigneeView | null;
}

/** Nhãn "Đang xử lý" trên dòng hội thoại admin (D-046). */
export interface AssigneeView {
  kind: 'unassigned' | 'mine' | 'others';
  label: string;
}

export type BubbleState = 'sending' | 'failed' | 'sent';

export interface ImageTileView {
  key: string;
  url: string | null;
  alt: string;
}

export interface VideoView {
  posterUrl: string | null;
  duration: string;
}

export interface FileView {
  attachmentId: number;
  name: string;
  size: string;
  mime: string;
}

export interface RoomCardView {
  roomId: string;
  buildingId: string | null;
  title: string;
  /** Tên tòa nhà / tên phòng tách riêng (thẻ bố cục `detail` — Figma mobile). Không có → chỉ dùng `title`. */
  buildingName?: string;
  roomTitle?: string | null;
  address: string;
  price: string;
  availability: string;
  thumbUrl: string | null;
  /** Tag nổi bật (cột phải web): "Nội thất hiện đại", "Vị trí trung tâm"... */
  tags: string[];
  /** Link trang tòa nhà trên phongtot.com khách đã xem khi bấm chat (chỉ có khi lấy trực tiếp từ server). */
  pageUrl?: string | null;
}

export type AppointmentStatusKind = 'confirmed' | 'requested' | 'other';

export interface AppointmentView {
  id: string;
  title: string;
  subtitle: string;
  status: AppointmentStatusKind;
}

export interface DepositView {
  id: string;
  title: string;
  subtitle: string;
  amount: string;
  statusLabel: string;
  pending: boolean;
}

export interface LocationView {
  label: string;
  lat: number;
  lng: number;
}

export type MessageKind = 'text' | 'images' | 'video' | 'file' | 'location' | 'room' | 'appointment' | 'deposit' | 'call' | 'system' | 'hidden';

export interface MessageView {
  /** clientMsgId của tin đầu tiên trong nhóm. */
  key: string;
  messageId: number;
  kind: MessageKind;
  mine: boolean;
  /** Dòng tên phía trên bong bóng (null = không hiện). */
  senderName: string | null;
  senderRole: RoleKind | null;
  senderRoleLabel: string;
  /** Chữ viết tắt avatar bên trái (chỉ tin đầu chuỗi của người khác khi cần). */
  senderInitials: string | null;
  text: string | null;
  time: string;
  state: BubbleState;
  seen: boolean;
  images: ImageTileView[];
  video: VideoView | null;
  file: FileView | null;
  room: RoomCardView | null;
  appointment: AppointmentView | null;
  deposit: DepositView | null;
  location: LocationView | null;
  uploadProgress: number | null;
  flagReason: string | null;
  /** clientMsgId các tin lỗi trong nhóm (để "Thử lại"). */
  retryKeys: string[];
  /** Id server của mọi tin trong nhóm (lưới ảnh gộp nhiều tin) — để nhảy tới tin được trích dẫn. */
  messageIds: number[];
  /** Trích dẫn tin được trả lời (null = không trả lời). */
  replyTo: ReplyQuoteView | null;
  /** Tin hệ thống có link (vd. "Khách đang xem: <trang phongtot.com>"): bấm để mở. */
  systemLink?: string | null;
}

/** Trích dẫn tin được trả lời: hiện trên bong bóng và trên ô soạn tin khi đang trả lời. */
export interface ReplyQuoteView {
  messageId: number;
  senderName: string;
  preview: string;
  /** Tin gốc đã bị ẩn/thu hồi. */
  unavailable: boolean;
}

/** Một dòng trong danh sách tin: nhãn ngày HOẶC tin. */
export interface MessageRow {
  key: string;
  dateLabel: string | null;
  message: MessageView | null;
}

/** Header hội thoại (web chat, WebView, admin hộp thư + giám sát) — dựng bằng `toConversationHeaderView`. */
export interface ConversationHeaderView {
  title: string;
  initials: string;
  avatarUrl: string | null;
  role: RoleKind | null;
  /** Nhãn vai trò cạnh tên (chỉ admin); null → ẩn. */
  roleLabel: string | null;
  online: boolean;
  /** Dòng phụ: trạng thái online / "Giám sát · chỉ đọc". */
  subtitle: string;
}
