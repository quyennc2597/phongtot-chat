<script setup lang="ts">
/**
 * Hộp thư của tôi (AdminChat.png): cột danh sách `PtConversationList` dùng chung (tìm kiếm, chip Tất cả/Khách hàng/Môi giới/Chủ nhà)
 * + khung chat với tư cách Phòng Tốt Hỗ trợ (route con `/inbox/:id`).
 */
import { computed } from 'vue';
import { RouterView, useRoute, useRouter } from 'vue-router';
import { type AdminAssignmentFilter, AppType, ConversationStore, inject, toConversationItemView } from '@phongtot/chat-core';
import { type ConversationItemView, type ConversationListChip, PtConversationList, PtIcon } from '@phongtot/chat-ui';
import AdminTopBar from '../../layout/AdminTopBar.vue';
import { withoutHiddenRoles } from '../../core/admin-features';

/** Chip vai trò: khoá 'all' hoặc mã AppType. */
const ROLE_CHIPS: readonly ConversationListChip[] = [
  { key: 'all', label: 'Tất cả' },
  { key: String(AppType.Customer), label: 'Khách hàng' },
  { key: String(AppType.Broker), label: 'Môi giới' },
  { key: String(AppType.Host), label: 'Chủ nhà' },
];

/** D-046: lọc theo người đang xử lý — admin khác vẫn thấy hội thoại đồng nghiệp đang xử lý và nhận thay được. */
const ASSIGN_TABS: readonly { key: AdminAssignmentFilter; label: string }[] = [
  { key: 'all', label: 'Tất cả' },
  { key: 'unassigned', label: 'Chưa ai nhận' },
  { key: 'mine', label: 'Của tôi' },
  { key: 'others', label: 'Của người khác' },
];

const store = inject(ConversationStore);
const router = useRouter();
const route = useRoute();

const hasChild = computed(() => route.matched.length > 1);
const chips = withoutHiddenRoles(ROLE_CHIPS, (c) => c.key);
const activeChip = computed(() => {
  const role = store.role();
  return role === null ? 'all' : String(role);
});

const items = computed<ConversationItemView[]>(() => {
  const now = new Date();
  return store.visible().map((c) => toConversationItemView(c, { now, admin: true }));
});

function setRole(key: string): void {
  store.setRole(key === 'all' ? null : (Number(key) as AppType));
}

function setKeyword(value: string): void {
  store.setKeyword(value);
}

function reload(): void {
  void store.load().catch(() => undefined);
}

function loadMore(): void {
  void store.loadMore().catch(() => undefined);
}

function open(id: string): void {
  void router.push({ name: 'inbox-conversation', params: { id } });
}
</script>

<template>
  <component :is="'pt-admin-inbox-page'">
    <AdminTopBar active="inbox" :class="{ 'hide-narrow': hasChild }" />

    <div class="layout" :class="{ 'has-child': hasChild }">
      <section class="list" aria-label="Hộp thư của tôi">
        <div class="assign-tabs" role="radiogroup" aria-label="Lọc theo người xử lý">
          <button
            v-for="t in ASSIGN_TABS"
            :key="t.key"
            type="button"
            role="radio"
            :class="{ active: store.assigned() === t.key }"
            :aria-checked="store.assigned() === t.key"
            @click="store.setAssigned(t.key)"
          >
            {{ t.label }}
          </button>
        </div>
        <PtConversationList
          variant="admin"
          search-placeholder="Tên, SĐT, mã tòa nhà..."
          chips-label="Lọc theo vai trò"
          empty-text="Không có hội thoại."
          no-match-text="Không có hội thoại."
          :items="items"
          :selected-id="store.selectedId()"
          :keyword="store.keyword()"
          :chips="chips"
          :active-chip="activeChip"
          :loading="store.loading()"
          @keyword-change="setKeyword($event)"
          @search-settled="reload()"
          @chip-change="setRole($event)"
          @select-item="open($event)"
          @near-end="loadMore()"
        />
      </section>

      <section class="detail">
        <RouterView />
        <div v-if="!hasChild" class="placeholder">
          <PtIcon name="message" :size="40" />
          <p>Chọn một hội thoại hoặc bấm "Nhắn tin mới"</p>
        </div>
      </section>
    </div>
  </component>
</template>

<style scoped lang="scss" src="./inbox.page.scss"></style>
