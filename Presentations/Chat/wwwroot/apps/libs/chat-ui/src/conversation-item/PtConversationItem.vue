<script setup lang="ts">
/**
 * Một dòng hội thoại (Main.png / WebChat.png / AdminChat.png).
 * Dòng 1: tên + nhãn vai trò + giờ; dòng 2: (icon nhà) ngữ cảnh + (admin) nhãn "Đang xử lý"; dòng 3: tin cuối (đậm nếu chưa đọc) + badge.
 */
import { computed } from 'vue';
import PtAvatar from '../avatar/PtAvatar.vue';
import PtIcon from '../icon/PtIcon.vue';
import type { ConversationItemView } from '../models/view-models';
import PtRoleTag from '../role-tag/PtRoleTag.vue';
import type { ConversationItemVariant } from './types';

const props = withDefaults(defineProps<{ item: ConversationItemView; selected?: boolean; variant?: ConversationItemVariant }>(), {
  selected: false,
  variant: 'mobile',
});

const emit = defineEmits<{ selectItem: [id: string] }>();

const mobile = computed(() => props.variant === 'mobile');
const avatarSize = computed(() => (mobile.value ? 42 : props.variant === 'web' ? 44 : 40));
/** Mobile (Figma "Chatbox"): một dòng tên "Tên - Tòa nhà", không nhãn vai trò / dòng ngữ cảnh riêng. */
const title = computed(() => (mobile.value && props.item.context ? `${props.item.name} - ${props.item.context}` : props.item.name));
const ariaLabel = computed(() => {
  const c = props.item;
  const unread = c.unread > 0 ? `, ${c.unread} tin chưa đọc` : '';
  const assignee = c.assignee ? `, ${c.assignee.label}` : '';
  return `${c.name}${c.roleLabel ? ` (${c.roleLabel})` : ''}${assignee}, ${c.time}: ${c.preview}${unread}`;
});
</script>

<template>
  <component :is="'pt-conversation-item'">
    <button
      type="button"
      class="row"
      :class="[variant, { selected, unread: item.unread > 0 }]"
      :aria-current="selected ? 'true' : undefined"
      :aria-label="ariaLabel"
      @click="emit('selectItem', item.id)"
    >
      <PtAvatar
        :initials="item.initials"
        :url="item.avatarUrl"
        :size="avatarSize"
        :online="item.online && variant !== 'admin'"
        :role="item.role"
        :admin="variant === 'admin'"
        :online-tone="mobile ? 'teal' : 'green'"
      />
      <span class="body">
        <span class="line1">
          <span class="name">{{ title }}</span>
          <PtRoleTag v-if="item.roleLabel && !mobile" :role="item.role" :label="item.roleLabel" :admin="variant === 'admin'" />
          <span v-if="item.flagged" class="flag" title="Bị gắn cờ"><PtIcon name="flag" :size="12" /></span>
          <span class="time">{{ item.time }}</span>
        </span>
        <span v-if="!mobile && (item.context || item.assignee)" class="line2">
          <PtIcon v-if="variant === 'mobile' && item.context" name="home" :size="13" />
          <span class="ellipsis ctx">{{ item.context }}</span>
          <span v-if="item.assignee" class="assignee" :class="item.assignee.kind">{{ item.assignee.label }}</span>
        </span>
        <span class="line3">
          <span class="preview ellipsis">{{ item.preview }}</span>
          <span v-if="item.unread > 0" class="badge">{{ item.unread > 99 ? '99+' : item.unread }}</span>
        </span>
      </span>
    </button>
  </component>
</template>

<style scoped lang="scss">
pt-conversation-item {
  display: block;
}

.row {
  display: flex;
  gap: var(--pt-space-3);
  align-items: center;
  width: 100%;
  min-height: var(--pt-touch);
  padding: var(--pt-space-3) var(--pt-space-4);
  text-align: left;
  background: var(--pt-surface);
  border: 0;
  border-bottom: 1px solid var(--pt-divider);
  color: var(--pt-ink);
}

.row:hover {
  background: var(--pt-teal-25-alt);
}

.row.selected {
  background: var(--pt-teal-25);
}

.row.web,
.row.admin {
  gap: var(--pt-space-3);
  border-bottom: 0;
}

.row.admin {
  border-bottom: 1px solid var(--pt-divider);
}

.body {
  display: flex;
  flex: 1;
  flex-direction: column;
  gap: 2px;
  min-width: 0;
}

.line1,
.line2,
.line3 {
  display: flex;
  gap: 6px;
  align-items: center;
  min-width: 0;
}

.name {
  overflow: hidden;
  font-size: var(--pt-fs-name);
  font-weight: var(--pt-fw-semibold);
  white-space: nowrap;
  text-overflow: ellipsis;
}

.web .name,
.admin .name {
  font-size: var(--pt-fs-name-sm);
}

.time {
  margin-left: auto;
  padding-left: var(--pt-space-2);
  font-size: var(--pt-fs-caption);
  color: var(--pt-muted);
  white-space: nowrap;
}

.flag {
  display: inline-flex;
  color: var(--pt-danger-fg);
}

.line2 {
  font-size: var(--pt-fs-caption);
  color: var(--pt-muted);
}

.line3 {
  font-size: var(--pt-fs-body);
  color: var(--pt-muted);
}

.web .line3,
.admin .line3 {
  font-size: var(--pt-fs-sub);
}

.ctx {
  flex: 1;
}

/* ---- mobile (Figma "Phòngtốt for Renter" → Chat - Flows → "Chatbox") ---- */
.row.mobile {
  position: relative;
  gap: var(--pt-space-2);
  padding: var(--pt-space-3) var(--pt-space-4);
  border-bottom: 0;
  color: var(--pt-m-text);
  background: transparent;
}

/* Kẻ ngăn bắt đầu sau avatar (x = 16 + 51), như Figma. */
.row.mobile::after {
  position: absolute;
  right: var(--pt-space-4);
  bottom: 0;
  left: 67px;
  height: 1px;
  content: '';
  background: var(--pt-m-divider);
}

pt-conversation-item:last-child .row.mobile::after {
  display: none;
}

.row.mobile:hover,
.row.mobile.selected {
  background: var(--pt-teal-25-alt);
}

.row.mobile .body {
  gap: 0;
}

.row.mobile .name {
  font-size: 16px;
  font-weight: var(--pt-fw-medium);
  line-height: 1.5;
}

.row.mobile .time {
  font-size: var(--pt-fs-caption);
  line-height: 1.5;
  color: var(--pt-m-text);
}

.row.mobile .line3 {
  font-size: var(--pt-fs-caption);
  line-height: 1.5;
  color: var(--pt-m-text-extra);
}

.row.mobile.unread .preview {
  font-weight: var(--pt-fw-regular);
  color: var(--pt-m-text-extra);
}

.row.mobile .badge {
  min-width: 12px;
  height: 12px;
  padding: 0 3px;
  font-size: 8px;
  line-height: 12px;
  background: var(--pt-m-alert);
}

/* Nhãn "Đang xử lý" (admin, D-046) — không thêm dòng để chiều cao dòng không đổi. */
.assignee {
  flex: none;
  max-width: 55%;
  padding: 1px 6px;
  overflow: hidden;
  border-radius: var(--pt-radius-pill);
  font-size: var(--pt-fs-time);
  font-weight: var(--pt-fw-semibold);
  white-space: nowrap;
  text-overflow: ellipsis;
  color: var(--pt-muted-2);
  background: var(--pt-input);
}

.assignee.unassigned {
  color: var(--pt-pending-fg);
  background: var(--pt-pending-bg);
}

.assignee.mine {
  color: var(--pt-teal-dark);
  background: var(--pt-teal-25);
}

.unread .preview {
  font-weight: var(--pt-fw-semibold);
  color: var(--pt-ink);
}

.ellipsis {
  overflow: hidden;
  white-space: nowrap;
  text-overflow: ellipsis;
}

.preview {
  flex: 1;
}

.badge {
  display: inline-flex;
  align-items: center;
  justify-content: center;
  min-width: var(--pt-badge);
  height: var(--pt-badge);
  padding: 0 6px;
  margin-left: auto;
  border-radius: var(--pt-radius-pill);
  font-size: var(--pt-fs-time);
  font-weight: var(--pt-fw-bold);
  color: var(--pt-on-accent);
  background: var(--pt-teal);
}
</style>
