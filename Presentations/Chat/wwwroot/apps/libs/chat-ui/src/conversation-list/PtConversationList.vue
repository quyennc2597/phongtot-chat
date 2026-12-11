<script setup lang="ts">
/**
 * CỘT DANH SÁCH HỘI THOẠI DÙNG CHUNG (web chat mobile/desktop, admin "Hộp thư của tôi", "Giám sát", "Bị gắn cờ").
 * Ô tìm kiếm (khử dội 400ms), chip lọc, trạng thái lỗi / rỗng, danh sách cuộn + "tải thêm" khi gần cuối.
 * Chỉ hiển thị: trang đọc store và xử lý emit. Phần thêm ở hàng chip (vd. "Chỉ tin bị gắn cờ") qua slot `listExtra`.
 *
 * Thay cdk-virtual-scroll: danh sách thường (`content-visibility: auto` cho dòng ngoài màn hình). Chỉ số dòng đầu đang thấy
 * ước theo chiều cao dòng chuẩn như itemSize cũ → `nearEnd` khi chỉ số + 15 ≥ số dòng (phát một lần khi gắn, sau đó khi chỉ số đổi).
 */
import { computed, onBeforeUnmount, onMounted, ref } from 'vue';
import PtConversationItem from '../conversation-item/PtConversationItem.vue';
import searchIcon from '../assets/renter/search.svg';
import PtIcon from '../icon/PtIcon.vue';
import type { ConversationItemView } from '../models/view-models';
import type { ConversationListChip, ConversationListVariant } from './types';

const SEARCH_DEBOUNCE_MS = 400;
const LOAD_MORE_THRESHOLD = 15;
let nextId = 0;

const props = withDefaults(
  defineProps<{
    items: readonly ConversationItemView[];
    selectedId?: string | null;
    variant?: ConversationListVariant;
    keyword?: string;
    searchPlaceholder?: string;
    searchLabel?: string;
    chips?: readonly ConversationListChip[];
    activeChip?: string | null;
    chipsLabel?: string;
    loading?: boolean;
    error?: string | null;
    emptyText?: string;
    noMatchText?: string;
  }>(),
  {
    selectedId: null,
    variant: 'mobile',
    keyword: '',
    searchPlaceholder: 'Tìm theo tên, tòa nhà...',
    searchLabel: 'Tìm hội thoại',
    chips: () => [],
    activeChip: null,
    chipsLabel: 'Lọc hội thoại',
    loading: false,
    error: null,
    emptyText: 'Chưa có tin nhắn nào.',
    noMatchText: 'Không tìm thấy hội thoại phù hợp.',
  },
);

const emit = defineEmits<{
  /** Gõ tìm kiếm — phát NGAY (lọc tại chỗ). */
  keywordChange: [keyword: string];
  /** Gõ tìm kiếm — phát sau 400ms ngừng gõ (gọi server). */
  searchSettled: [keyword: string];
  chipChange: [key: string];
  selectItem: [id: string];
  /** Cuộn gần cuối danh sách → trang tải trang tiếp theo. */
  nearEnd: [];
  retry: [];
}>();

/** `head`: tiêu đề trang đặt CÙNG khối với ô tìm kiếm (mobile: chung nền gradient — Figma "Tin nhắn"). */
defineSlots<{ head?: () => unknown; listExtra?: () => unknown; listEmpty?: () => unknown }>();

const searchId = `pt-conv-search-${nextId++}`;
const itemSize = computed(() => ({ mobile: 85, web: 76, admin: 80 })[props.variant]);
const viewport = ref<HTMLElement | null>(null);

let timer: ReturnType<typeof setTimeout> | null = null;
let lastIndex = -1;

function onInput(e: Event): void {
  const value = (e.target as HTMLInputElement).value;
  emit('keywordChange', value);
  if (timer) clearTimeout(timer);
  timer = setTimeout(() => emit('searchSettled', value.trim()), SEARCH_DEBOUNCE_MS);
}

function checkNearEnd(): void {
  const el = viewport.value;
  const index = el ? Math.floor(el.scrollTop / itemSize.value) : 0;
  if (index === lastIndex) {
    return;
  }
  lastIndex = index;
  if (index + LOAD_MORE_THRESHOLD >= props.items.length) {
    emit('nearEnd');
  }
}

onMounted(checkNearEnd);
onBeforeUnmount(() => {
  if (timer) clearTimeout(timer);
});
</script>

<template>
  <component :is="'pt-conversation-list'" :class="variant">
    <div class="top">
      <slot name="head" />
      <div class="search">
        <img v-if="variant === 'mobile'" :src="searchIcon" alt="" width="24" height="24" />
        <PtIcon v-else name="search" :size="18" />
        <label :for="searchId" class="pt-visually-hidden">{{ searchLabel }}</label>
        <input :id="searchId" type="search" autocomplete="off" :placeholder="searchPlaceholder" :value="keyword" @input="onInput" />
      </div>
    </div>

    <div v-if="chips.length > 0" class="chips" role="radiogroup" :aria-label="chipsLabel">
      <button
        v-for="chip in chips"
        :key="chip.key"
        type="button"
        role="radio"
        class="chip"
        :class="{ active: activeChip === chip.key }"
        :aria-checked="activeChip === chip.key"
        @click="emit('chipChange', chip.key)"
      >
        {{ chip.label }}
        <span v-if="chip.badge"> · {{ chip.badge }}</span>
      </button>
      <slot name="listExtra" />
    </div>

    <div v-if="error" class="state" role="alert">
      <p>{{ error }}</p>
      <button type="button" class="pt-btn" @click="emit('retry')">Thử lại</button>
    </div>
    <div v-else-if="!loading && items.length === 0" class="state">
      <p>{{ keyword ? noMatchText : emptyText }}</p>
      <slot v-if="!keyword" name="listEmpty" />
    </div>

    <div ref="viewport" class="viewport" :style="{ '--pt-conv-item-size': `${itemSize}px` }" @scroll.passive="checkNearEnd">
      <PtConversationItem
        v-for="c in items"
        :key="c.id"
        :item="c"
        :selected="c.id === selectedId"
        :variant="variant"
        @select-item="emit('selectItem', $event)"
      />
    </div>
  </component>
</template>

<style scoped lang="scss">
pt-conversation-list {
  display: flex;
  flex: 1;
  flex-direction: column;
  min-height: 0;
}

.top {
  display: contents;
}

.search {
  display: flex;
  gap: var(--pt-space-2);
  align-items: center;
  height: var(--pt-touch);
  margin: 0 var(--pt-space-4) var(--pt-space-3);
  padding: 0 var(--pt-space-3);
  border-radius: var(--pt-radius-input);
  color: var(--pt-muted);
  background: var(--pt-input);
}

.search input {
  flex: 1;
  min-width: 0;
  height: 100%;
  border: 0;
  outline: 0;
  font-size: var(--pt-fs-input);
  color: var(--pt-ink);
  background: transparent;
}

.search input::placeholder {
  color: var(--pt-muted);
}

.chips {
  display: flex;
  gap: var(--pt-space-2);
  align-items: center;
  padding: 0 var(--pt-space-4) var(--pt-space-3);
  overflow-x: auto;
}

.chip {
  position: relative;
  flex: none;
  height: var(--pt-chip-height);
  padding: 0 var(--pt-space-4);
  border: 1px solid var(--pt-border);
  border-radius: var(--pt-radius-chip);
  font-size: var(--pt-fs-body);
  font-weight: var(--pt-fw-medium);
  color: var(--pt-ink);
  background: var(--pt-surface);
}

.chip.active {
  border-color: var(--pt-ink);
  font-weight: var(--pt-fw-bold);
  color: var(--pt-on-accent);
  background: var(--pt-ink);
}

.viewport {
  flex: 1;
  min-height: 0;
  overflow-y: auto;
  overscroll-behavior: contain;
  border-top: 1px solid var(--pt-divider);
}

/* Thay cuộn ảo: dòng ngoài màn hình không vẽ, giữ chỗ bằng chiều cao dòng chuẩn. */
.viewport > pt-conversation-item {
  content-visibility: auto;
  contain-intrinsic-size: auto var(--pt-conv-item-size);
}

.state {
  padding: var(--pt-space-6) var(--pt-space-4);
  color: var(--pt-muted);
  text-align: center;
}

.state button {
  margin-top: var(--pt-space-3);
}

/* ---- mobile (Figma "Phòngtốt for Renter" → Chat - Flows → "Tin nhắn") ---- */
pt-conversation-list.mobile {
  background: var(--pt-m-bg);
}

pt-conversation-list.mobile .top {
  display: flex;
  flex: none;
  flex-direction: column;
  gap: var(--pt-space-1);
  padding: 0 0 var(--pt-space-3);
  background: var(--pt-m-head);
}

pt-conversation-list.mobile .search {
  height: 40px;
  margin: 0 var(--pt-space-4);
  padding: var(--pt-space-2) var(--pt-space-4);
  border-radius: var(--pt-space-2);
  background: var(--pt-surface);
}

pt-conversation-list.mobile .search input {
  font-size: var(--pt-fs-input);
  line-height: 16px;
  color: var(--pt-m-text);
}

pt-conversation-list.mobile .search input::placeholder {
  color: var(--pt-m-text-extra);
}

pt-conversation-list.mobile .viewport {
  padding: var(--pt-space-3) 0;
  border-top: 0;
}

pt-conversation-list.mobile .state {
  color: var(--pt-m-text-extra);
}

/* ---- web desktop (WebChat.png) ---- */
pt-conversation-list.web .search {
  margin: 0 var(--pt-space-4) var(--pt-space-4);
  border-radius: var(--pt-radius-button);
}

pt-conversation-list.web .viewport {
  border-top: 0;
}

/* ---- admin (AdminChat.png) ---- */
pt-conversation-list.admin .search {
  margin: var(--pt-space-3) var(--pt-space-3) var(--pt-space-2);
  border-radius: var(--pt-radius-button);
}

pt-conversation-list.admin .chips {
  flex-wrap: wrap;
  gap: 6px;
  padding: 0 var(--pt-space-3) var(--pt-space-3);
  overflow-x: visible;
  border-bottom: 1px solid var(--pt-divider);
}

pt-conversation-list.admin .chip {
  flex: initial;
  height: 34px;
  padding: 0 var(--pt-space-3);
  font-size: var(--pt-fs-sub);
  font-weight: var(--pt-fw-regular);
}

pt-conversation-list.admin .chip.active {
  border-color: var(--pt-navy);
  font-weight: var(--pt-fw-semibold);
  background: var(--pt-navy);
}

/* Vùng chạm ≥ 44px (PROMPT mục 7) mà vẫn giữ kích thước hiển thị như mockup. */
pt-conversation-list.admin .chip::after {
  position: absolute;
  inset: -6px -2px;
  content: '';
}

pt-conversation-list.admin .viewport {
  border-top: 0;
}

pt-conversation-list.admin .state {
  padding: var(--pt-space-5);
}
</style>
