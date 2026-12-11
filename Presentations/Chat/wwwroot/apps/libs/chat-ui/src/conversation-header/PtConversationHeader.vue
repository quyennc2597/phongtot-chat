<script setup lang="ts">
/**
 * HEADER HỘI THOẠI DÙNG CHUNG (web chat mobile/desktop, WebView, admin hộp thư + giám sát):
 * nút ← (tuỳ chọn), avatar, tên (+ nhãn vai trò ở admin), dòng trạng thái có chấm online.
 * Dữ liệu dựng bằng `toConversationHeaderView` (chat-core). Nút thao tác bên phải do trang đặt vào slot mặc định.
 */
import { computed } from 'vue';
import renterArrowLeft from '../assets/renter/arrow-left.svg';
import PtAvatar from '../avatar/PtAvatar.vue';
import PtIcon from '../icon/PtIcon.vue';
import type { ConversationHeaderView } from '../models/view-models';
import PtRoleTag from '../role-tag/PtRoleTag.vue';
import type { ConversationHeaderVariant } from './types';

const props = withDefaults(
  defineProps<{
    view: ConversationHeaderView;
    variant?: ConversationHeaderVariant;
    /** id của tên — trang dùng cho `aria-labelledby` của vùng chat. */
    titleId?: string;
    showBack?: boolean;
    backLabel?: string;
  }>(),
  { variant: 'mobile', titleId: 'conv-title', showBack: false, backLabel: 'Quay lại' },
);

const emit = defineEmits<{ back: [] }>();

const admin = computed(() => props.variant === 'admin');
const mobile = computed(() => props.variant === 'mobile');
const avatarSize = computed(() => (props.variant === 'web' ? 44 : mobile.value ? 36 : 40));
</script>

<template>
  <component :is="'pt-conversation-header'" :class="variant">
    <button v-if="showBack" type="button" class="back" :aria-label="backLabel" @click="emit('back')">
      <img v-if="mobile" :src="renterArrowLeft" alt="" width="24" height="24" />
      <PtIcon v-else name="chevron-left" />
    </button>
    <PtAvatar
      :initials="view.initials"
      :url="view.avatarUrl"
      :size="avatarSize"
      :role="view.role"
      :admin="admin"
      :online="mobile && view.online"
      online-tone="teal"
    />
    <div class="who">
      <h2 class="name-line">
        <span :id="titleId" class="name">{{ view.title }}</span>
        <PtRoleTag v-if="view.roleLabel" class="tag" :role="view.role" :label="view.roleLabel" :admin="admin" />
      </h2>
      <p v-if="view.subtitle" class="presence">
        <span v-if="view.online && !mobile" class="dot" aria-hidden="true"></span>
        {{ view.subtitle }}
      </p>
    </div>
    <slot />
  </component>
</template>

<style scoped lang="scss">
pt-conversation-header {
  display: flex;
  flex: none;
  gap: var(--pt-space-2);
  align-items: center;
  padding: var(--pt-space-2) var(--pt-space-2) var(--pt-space-2) var(--pt-space-1);
  border-bottom: 1px solid var(--pt-border);
  background: var(--pt-surface);
}

.back {
  display: inline-flex;
  flex: none;
  align-items: center;
  justify-content: center;
  width: var(--pt-touch);
  height: var(--pt-touch);
  padding: 0;
  border: 0;
  border-radius: 50%;
  color: var(--pt-ink);
  background: none;
}

.who {
  flex: 1;
  min-width: 0;
}

.name-line {
  display: flex;
  gap: var(--pt-space-2);
  align-items: center;
  margin: 0;
  font-size: 16px;
  font-weight: var(--pt-fw-semibold);
}

.name {
  overflow: hidden;
  white-space: nowrap;
  text-overflow: ellipsis;
}

.presence {
  overflow: hidden;
  margin: 0;
  font-size: var(--pt-fs-caption);
  color: var(--pt-muted);
  white-space: nowrap;
  text-overflow: ellipsis;
}

.dot {
  display: inline-block;
  width: 8px;
  height: 8px;
  margin-right: 6px;
  border-radius: 50%;
  background: var(--pt-online);
}

/* ---- mobile (Figma "Phòngtốt for Renter" → Chat - Flows → "Chat tư vấn - Chi tiết") ----
   Nền gradient, chữ trắng; nút thao tác (gọi...) do trang đặt vào slot cũng màu trắng. */
pt-conversation-header.mobile {
  gap: 6px;
  padding: calc(env(safe-area-inset-top, 0px) + var(--pt-space-2)) var(--pt-space-4) var(--pt-space-3);
  border-bottom: 0;
  color: var(--pt-on-accent);
  background: var(--pt-m-head-conv);
}

pt-conversation-header.mobile .back {
  width: 40px;
  height: 40px;
  margin-right: -6px; /* Figma: nút ‹ sát avatar */
  border-radius: var(--pt-radius-button-lg);
  backdrop-filter: blur(2px);
}

pt-conversation-header.mobile .name-line {
  font-size: 16px;
  font-weight: var(--pt-fw-medium);
  line-height: 1.5;
}

pt-conversation-header.mobile .presence {
  font-size: 10px;
  line-height: 1.5;
  color: var(--pt-on-accent);
}

/* ---- web desktop (WebChat.png) ---- */
pt-conversation-header.web {
  gap: var(--pt-space-3);
  padding: var(--pt-space-4) var(--pt-space-5);
  border-bottom-color: var(--pt-divider);
}

pt-conversation-header.web .name-line {
  font-size: var(--pt-fs-name);
}

/* ---- admin (AdminChat.png) ---- */
pt-conversation-header.admin {
  gap: var(--pt-space-3);
  padding: var(--pt-space-4);
  border-bottom-color: var(--pt-divider);
}

pt-conversation-header.admin .presence {
  font-size: var(--pt-fs-sub);
}

/* Admin: danh sách và hội thoại nằm cạnh nhau từ 1024px → ẩn nút ←. */
@media (width >= 1024px) {
  pt-conversation-header.admin .back {
    display: none;
  }
}

@media (width < 1024px) {
  pt-conversation-header.admin .back {
    margin-left: -8px;
  }
}

@media (width < 768px) {
  pt-conversation-header.admin {
    gap: var(--pt-space-2);
    padding: var(--pt-space-2) var(--pt-space-3);
  }

  pt-conversation-header.admin .tag {
    display: none;
  }
}
</style>
