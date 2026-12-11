<script setup lang="ts">
/**
 * Container danh sách hội thoại (Main.png mobile / cột trái WebChat.png).
 * Cột danh sách là `PtConversationList` dùng chung (chat-ui) — trang chỉ nối store + điều hướng.
 * Mobile: hội thoại mở đè toàn màn hình (danh sách giữ nguyên vị trí cuộn bên dưới).
 * Desktop: lưới [360px danh sách][khung chat + cột phải] với <RouterView>.
 */
import { computed } from 'vue';
import { RouterView, useRoute, useRouter } from 'vue-router';
import {
  AppType,
  BridgeFacade,
  ContextType,
  ConversationStore,
  TemplateStore,
  inject,
  logoutWebSession,
  toConversationItemView,
  webAccountView,
} from '@phongtot/chat-core';
import { type ConversationItemView, PtAccountMenu, PtConversationList, PtIcon, renterArrowLeft } from '@phongtot/chat-ui';
import { LAUNCH_OPTIONS_TOKEN } from '../../core/launch-token';
import { LayoutService } from '../../core/layout.service';

const store = inject(ConversationStore);
const templateStore = inject(TemplateStore);
const router = useRouter();
const route = useRoute();
const layout = inject(LayoutService);
const bridge = inject(BridgeFacade);

/** Đang mở hội thoại con (`#/c/:id`). */
const hasChild = computed(() => route.matched.length > 1);
const isCustomer = inject(LAUNCH_OPTIONS_TOKEN).appKey === 'customer';
/** Menu tài khoản (tên + Đăng xuất): chỉ khi đăng nhập bằng màn đăng nhập web (WebView / trang host tự quản lý phiên). */
const account = webAccountView();
const desktop = computed(() => layout.desktop());
/** Trong app (WebView): nút ‹ ở Danh sách tin nhắn → `nav:back` để app rời màn chat. Web thường không có nút này. */
const showBack = computed(() => bridge.inWebView());

const items = computed<ConversationItemView[]>(() => {
  const now = new Date();
  return store.visible().map((c) => toConversationItemView(c, { now }));
});

function setKeyword(value: string): void {
  store.setKeyword(value);
}

function reload(): void {
  void store.load().catch(() => undefined);
}

function loadMore(): void {
  void store.loadMore().catch(() => undefined);
}

function openTemplates(): void {
  void router.push({ name: 'my-templates' });
}

function back(): void {
  bridge.back();
}

function logout(): void {
  logoutWebSession();
}

function open(id: string): void {
  void router.push({ name: 'conversation', params: { id } });
}

/** Nút ✎ / "Nhắn Phòng Tốt Hỗ trợ": mở (hoặc tạo) hội thoại hỗ trợ — người dùng không tự tìm người lạ (ChatPolicy). */
async function compose(): Promise<void> {
  try {
    const conv = await store.open({ targetAppTypeId: AppType.Admin, contextTypeId: ContextType.None });
    await router.push({ name: 'conversation', params: { id: conv.id } });
  } catch (err: unknown) {
    console.warn('[chat] mở hội thoại hỗ trợ lỗi', err);
  }
}
</script>

<template>
  <component :is="'pt-inbox-page'">
    <section class="list" :aria-hidden="hasChild && !desktop ? 'true' : undefined" aria-labelledby="inbox-title">
      <PtConversationList
        :items="items"
        :selected-id="store.selectedId()"
        :variant="desktop ? 'web' : 'mobile'"
        :keyword="store.keyword()"
        :search-placeholder="desktop ? undefined : 'Tìm kiếm...'"
        :loading="store.loading()"
        :error="store.error()"
        @keyword-change="setKeyword($event)"
        @search-settled="reload()"
        @select-item="open($event)"
        @near-end="loadMore()"
        @retry="reload()"
      >
        <!-- Mobile (Figma "Tin nhắn"): header cùng khối gradient với ô tìm kiếm -->
        <template #head>
          <header class="head" :class="{ mobile: !desktop }">
            <div class="head-title">
              <button v-if="showBack" type="button" class="back" aria-label="Quay lại" @click="back()">
                <img v-if="!desktop" :src="renterArrowLeft" alt="" width="24" height="24" />
                <PtIcon v-else name="chevron-left" />
              </button>
            </div>
            <h1 id="inbox-title">Tin nhắn</h1>
            <div class="head-actions">
              <button
                v-if="templateStore.canManage()"
                type="button"
                class="tpl-btn"
                title="Cài đặt mẫu tin trả lời nhanh"
                @click="openTemplates()"
              >
                <PtIcon name="layers" :size="18" />
                <span>Mẫu tin</span>
              </button>
              <button type="button" class="compose" aria-label="Nhắn Phòng Tốt Hỗ trợ" title="Nhắn Phòng Tốt Hỗ trợ" @click="compose()">
                <PtIcon name="compose" :size="22" />
              </button>
              <PtAccountMenu
                v-if="account && !desktop"
                :compact="true"
                :name="account.name"
                :initials="account.initials"
                :subtitle="account.subtitle"
                @logout="logout()"
              />
            </div>
          </header>
        </template>
        <template #listEmpty>
          <div class="empty-cta">
            <button type="button" class="pt-btn pt-btn--primary" @click="compose()">Nhắn Phòng Tốt Hỗ trợ</button>
            <p v-if="isCustomer">
              Muốn hỏi môi giới về một phòng? Bấm <strong>“Nhắn môi giới”</strong> ở trang phòng trên Phòng Tốt — phòng chưa có môi giới thì
              Phòng Tốt Hỗ trợ sẽ trả lời bạn.
            </p>
          </div>
        </template>
      </PtConversationList>
    </section>

    <section class="detail" :class="{ 'open-mobile': hasChild && !desktop }">
      <RouterView />
      <div v-if="!hasChild && desktop" class="placeholder">
        <PtIcon name="message" :size="40" />
        <p>Chọn một cuộc trò chuyện để bắt đầu</p>
      </div>
    </section>
  </component>
</template>

<style scoped lang="scss" src="./inbox.page.scss"></style>
