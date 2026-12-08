<script setup lang="ts">
/**
 * Giám sát hội thoại (tab "Giám sát hội thoại", /monitor) và "Bị gắn cờ" (/flags, route props flagged=true).
 * Cùng bố cục + cùng `PtConversationList` với hộp thư nhưng CHỈ ĐỌC; mở hội thoại → `AdminConversationPage` với readOnly.
 */
import { computed, ref, watch } from 'vue';
import { RouterView, useRoute, useRouter } from 'vue-router';
import { ConversationStore, inject, toConversationItemView } from '@phongtot/chat-core';
import { type ConversationItemView, type ConversationListChip, PtConversationList, PtIcon } from '@phongtot/chat-ui';
import { AdminStore } from '../../core/admin.store';
import AdminTopBar from '../../layout/AdminTopBar.vue';
import { ADMIN_FEATURES } from '../../core/admin-features';

/** Chip cặp vai trò: khoá 'all' hoặc mã cặp gửi lên server (`pair`). */
const PAIR_CHIPS: readonly ConversationListChip[] = [
  { key: 'all', label: 'Tất cả' },
  { key: '1-2', label: 'Khách ↔ Môi giới' },
  { key: '2-3', label: 'Môi giới ↔ Chủ nhà' },
];

/** Route props: true ở /flags. */
const props = withDefaults(defineProps<{ flagged?: boolean }>(), { flagged: false });

const admin = inject(AdminStore);
const conversations = inject(ConversationStore);
const router = useRouter();
const route = useRoute();

const pair = ref<string | null>(null);
const onlyFlagged = ref(false);
/** Ô tìm kiếm (hiện ngay) và từ khoá đã khử dội gửi lên server (`q`). */
const keyword = ref('');
const query = ref('');
const hasChild = computed(() => route.matched.length > 1);
/** D-045: ẩn môi giới → hai cặp đều có môi giới, bỏ cả hàng chip. */
const chips = ADMIN_FEATURES.broker ? PAIR_CHIPS : [];

const items = computed<ConversationItemView[]>(() => {
  const now = new Date();
  return admin.monitorItems().map((c) => {
    const v = toConversationItemView(c, { now, admin: true });
    return c.secondParty
      ? { ...v, name: `${c.counterpart.displayName} ↔ ${c.secondParty.displayName}`, preview: c.lastMessagePreview ?? '' }
      : v;
  });
});

const filters = computed(() => ({
  flagged: props.flagged || onlyFlagged.value ? true : null,
  pair: pair.value,
  q: query.value || null,
}));

watch(filters, (f) => void admin.loadMonitor(f).catch(() => undefined), { immediate: true });

function open(id: string): void {
  void router.push({ name: props.flagged ? 'flags-conversation' : 'monitor-conversation', params: { id } });
}

function loadMore(): void {
  if (admin.monitorCursor()) {
    void admin.loadMonitor(filters.value, true).catch(() => undefined);
  }
}
</script>

<template>
  <component :is="'pt-monitor-page'">
    <AdminTopBar active="monitor" :class="{ 'hide-narrow': hasChild }" />
    <div class="layout" :class="{ 'has-child': hasChild }">
      <section class="list" :aria-label="flagged ? 'Hội thoại bị gắn cờ' : 'Giám sát hội thoại'">
        <PtConversationList
          variant="admin"
          search-label="Tìm hội thoại giám sát"
          search-placeholder="Tên, SĐT, mã tòa nhà..."
          chips-label="Lọc theo cặp vai trò"
          empty-text="Không có hội thoại."
          no-match-text="Không có hội thoại."
          :items="items"
          :selected-id="conversations.selectedId()"
          :keyword="keyword"
          :chips="chips"
          :active-chip="pair ?? 'all'"
          :loading="admin.monitorLoading()"
          @keyword-change="keyword = $event"
          @search-settled="query = $event"
          @chip-change="pair = $event === 'all' ? null : $event"
          @select-item="open($event)"
          @near-end="loadMore()"
        >
          <template #listExtra>
            <label class="toggle">
              <input type="checkbox" :checked="onlyFlagged" @change="onlyFlagged = !onlyFlagged" />
              Chỉ tin bị gắn cờ
            </label>
          </template>
        </PtConversationList>
      </section>
      <section class="detail">
        <RouterView />
        <div v-if="!hasChild" class="placeholder">
          <PtIcon name="eye" :size="40" />
          <p>Chọn hội thoại để giám sát (chỉ đọc)</p>
        </div>
      </section>
    </div>
  </component>
</template>

<style scoped lang="scss" src="../inbox/inbox.page.scss"></style>
<style scoped lang="scss" src="./monitor.page.scss"></style>
