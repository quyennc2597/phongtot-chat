import type { ConversationItemVariant } from '../conversation-item/types';

/** Chip lọc danh sách (khoá do trang đặt: bộ lọc, vai trò, cặp vai trò…). */
export interface ConversationListChip {
  key: string;
  label: string;
  /** Số hiện sau nhãn (vd. "Chưa đọc · 3"); 0 / không truyền → ẩn. */
  badge?: number;
}

export type ConversationListVariant = ConversationItemVariant;
