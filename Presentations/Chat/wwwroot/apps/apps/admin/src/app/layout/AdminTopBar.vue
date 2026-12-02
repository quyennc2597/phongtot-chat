<script setup lang="ts">
/**
 * Thanh trên của màn Tin nhắn admin: H1 "Tin nhắn", segmented tab "Hộp thư của tôi · 12" | "Giám sát hội thoại · 1.284",
 * nút "Thông báo hàng loạt" (viền) và "+ Nhắn tin mới" (teal, mở modal 8.6).
 */
import { computed, ref } from 'vue';
import { RouterLink, useRouter } from 'vue-router';
import { ConversationStore, inject } from '@phongtot/chat-core';
import { PtIcon } from '@phongtot/chat-ui';
import { AdminStore } from '../core/admin.store';
import { formatCount } from '../core/format-count';
import NewMessageDialog from '../features/new-message/NewMessageDialog.vue';

withDefaults(defineProps<{ active?: 'inbox' | 'monitor' }>(), { active: 'inbox' });

const admin = inject(AdminStore);
const conversations = inject(ConversationStore);
const router = useRouter();

const dialogOpen = ref(false);

const inboxCount = computed(() => formatCount(admin.counts()?.myInbox ?? conversations.conversations().length));
const monitorCount = computed(() => formatCount(admin.counts()?.monitored ?? admin.monitorItems().length));

function onCreated(conversationId: string): void {
  dialogOpen.value = false;
  void router.push({ name: 'inbox-conversation', params: { id: conversationId } });
}
</script>

<template>
  <component :is="'pt-admin-top-bar'">
    <div class="bar">
      <h1>Tin nhắn</h1>
      <nav class="seg" aria-label="Chế độ xem">
        <RouterLink
          to="/inbox"
          :class="{ active: active === 'inbox' }"
          :aria-current="active === 'inbox' ? 'page' : undefined"
          active-class=""
          exact-active-class=""
        >
          Hộp thư của tôi · {{ inboxCount }}
        </RouterLink>
        <RouterLink
          to="/monitor"
          :class="{ active: active === 'monitor' }"
          :aria-current="active === 'monitor' ? 'page' : undefined"
          active-class=""
          exact-active-class=""
        >
          Giám sát hội thoại · {{ monitorCount }}
        </RouterLink>
      </nav>
      <div class="right">
        <RouterLink
          class="pt-btn"
          to="/broadcasts"
          aria-label="Thông báo hàng loạt"
          title="Thông báo hàng loạt"
          active-class=""
          exact-active-class=""
        >
          <PtIcon name="send" :size="18" />
          <span class="txt">Thông báo hàng loạt</span>
        </RouterLink>
        <button type="button" class="pt-btn pt-btn--primary" aria-label="Nhắn tin mới" title="Nhắn tin mới" @click="dialogOpen = true">
          <PtIcon name="plus" :size="18" />
          <span class="txt">Nhắn tin mới</span>
        </button>
      </div>
    </div>
    <NewMessageDialog v-if="dialogOpen" @closed="dialogOpen = false" @created="onCreated($event)" />
  </component>
</template>

<style scoped lang="scss" src="./admin-top-bar.scss"></style>
