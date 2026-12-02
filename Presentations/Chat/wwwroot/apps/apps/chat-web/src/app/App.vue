<script setup lang="ts">
/**
 * Khung chat-web:
 * - Web ≥1024 (WebChat.png): header 64px (logo, menu thành phố, "Phòng đã lưu", "Tin nhắn" + badge, avatar).
 * - Mobile 390 (Main.png): tab bar dưới 5 mục; ẨN khi `?embed=1` / trong WebView (app native có tab bar riêng).
 * Xử lý `chat:open` từ native: mở hội thoại theo id, hoặc mở/tạo hội thoại theo phòng.
 */
import { computed, watch } from 'vue';
import { RouterView, useRouter } from 'vue-router';
import {
  AppType,
  BridgeFacade,
  ChatHubService,
  ContextType,
  ConversationStore,
  inject,
  logoutWebSession,
  webAccountView,
} from '@phongtot/chat-core';
import { PtAccountMenu, PtIcon, type PtIconName } from '@phongtot/chat-ui/shell';
import { LAUNCH_OPTIONS_TOKEN } from './core/launch-token';
import { LayoutService } from './core/layout.service';

interface TabItem {
  label: string;
  icon: PtIconName;
  href: string | null;
}

const PHONGTOT_WEB = 'https://phongtot.com';

const launch = inject(LAUNCH_OPTIONS_TOKEN);
const layout = inject(LayoutService);
const bridge = inject(BridgeFacade);
const conversations = inject(ConversationStore);
const hub = inject(ChatHubService);
const router = useRouter();

const home = PHONGTOT_WEB;
/** Đăng nhập bằng màn đăng nhập web → menu tài khoản (tên + Đăng xuất); trang host / WebView → không có. */
const account = webAccountView();
const unread = computed(() => conversations.totalUnread());
const connection = computed(() => hub.connectionState());
const showWebHeader = computed(() => layout.desktop() && !launch.embedded);
const showTabBar = computed(() => !layout.desktop() && !launch.embedded);

const tabs: readonly TabItem[] = [
  { label: 'Trang chủ', icon: 'home', href: PHONGTOT_WEB },
  { label: 'Tìm phòng', icon: 'search', href: `${PHONGTOT_WEB}/tim-phong` },
  { label: 'Tin nhắn', icon: 'message', href: null },
  { label: 'Đã lưu', icon: 'heart', href: `${PHONGTOT_WEB}/phong-da-luu` },
  { label: 'Tài khoản', icon: 'user', href: `${PHONGTOT_WEB}/tai-khoan` },
];

if (launch.roomId) {
  void handleChatOpen(undefined, launch.roomId);
}
watch(
  () => bridge.chatOpenRequest(),
  (req) => {
    if (!req) {
      return;
    }
    bridge.consumeChatOpen();
    void handleChatOpen(req.conversationId, req.roomId, req.targetUserId);
  },
  { immediate: true },
);

function logout(): void {
  logoutWebSession();
}

async function handleChatOpen(conversationId?: string, roomId?: string, targetUserId?: string): Promise<void> {
  if (conversationId) {
    await router.push({ name: 'conversation', params: { id: conversationId } });
    return;
  }
  if (!roomId && !targetUserId) {
    return;
  }
  // Khách nhắn môi giới; môi giới nhắn chủ nhà; chủ nhà nhắn môi giới.
  const targetAppType = launch.appKey === 'broker' ? AppType.Host : AppType.Broker;
  try {
    const conv = await conversations.open({
      targetUserId: targetUserId ?? null,
      targetAppTypeId: targetUserId ? targetAppType : null,
      contextTypeId: roomId ? ContextType.Room : ContextType.None,
      contextId: roomId ?? null,
    });
    await router.push({ name: 'conversation', params: { id: conv.id } });
  } catch (err: unknown) {
    console.warn('[chat] chat:open lỗi', err);
  }
}
</script>

<template>
  <component :is="'pt-root'" class="pt-root">
    <header v-if="showWebHeader" class="web-header">
      <a class="logo" :href="home" aria-label="Phòng tốt - Trang chủ">Phòng tốt</a>
      <nav class="menu" aria-label="Khu vực">
        <a :href="home + '/ho-chi-minh'">Hồ Chí Minh</a>
        <a :href="home + '/ha-noi'">Hà Nội</a>
        <a :href="home + '/can-ho-mini'">Căn hộ mini</a>
        <a :href="home + '/cam-nang'">Cẩm nang</a>
      </nav>
      <div class="right">
        <a :href="home + '/phong-da-luu'">Phòng đã lưu</a>
        <a class="active" href="#/" aria-current="page">
          <PtIcon name="message" :size="16" />
          Tin nhắn
          <span v-if="unread > 0" class="badge" :aria-label="unread + ' tin chưa đọc'">{{ unread }}</span>
        </a>
        <PtAccountMenu v-if="account" :name="account.name" :initials="account.initials" :subtitle="account.subtitle" @logout="logout()" />
        <a v-else class="me" :href="home + '/tai-khoan'" aria-label="Tài khoản"><PtIcon name="user" :size="18" /></a>
      </div>
    </header>
    <p v-if="connection === 'reconnecting' || connection === 'disconnected'" class="conn" role="status">
      {{ connection === 'reconnecting' ? 'Đang kết nối lại…' : 'Mất kết nối – tin sẽ được gửi khi có mạng' }}
    </p>
    <main class="main" :class="{ 'with-tabs': showTabBar }">
      <RouterView />
    </main>
    <nav v-if="showTabBar" class="tabbar" aria-label="Điều hướng chính">
      <template v-for="t in tabs" :key="t.label">
        <a v-if="t.href" class="tab" :href="t.href">
          <PtIcon :name="t.icon" :size="22" />
          <span>{{ t.label }}</span>
        </a>
        <a v-else class="tab active" href="#/" aria-current="page">
          <PtIcon :name="t.icon" :size="22" />
          <span>{{ t.label }}</span>
        </a>
      </template>
    </nav>
  </component>
</template>

<style scoped lang="scss" src="./app.scss"></style>
