<script setup lang="ts">
/**
 * Khung chat-web:
 * - Web ≥1024 (WebChat.png): header 64px (logo, menu thành phố, "Phòng đã lưu", "Tin nhắn" + badge, avatar).
 * - Mobile 390 (Main.png): tab bar dưới 5 mục; ẨN khi `?embed=1` / trong WebView (app native có tab bar riêng).
 * Xử lý `chat:open` từ native: mở hội thoại theo id, hoặc mở/tạo hội thoại theo phòng.
 */
import { computed, ref, watch } from 'vue';
import { RouterView, useRouter } from 'vue-router';
import {
  AppType,
  BridgeFacade,
  type ChatOpenRequest,
  ChatHubService,
  ContextType,
  ConversationStore,
  inject,
  logoutWebSession,
  type StartConversationRequest,
  webAccountView,
} from '@phongtot/chat-core';
import { PtAccountMenu, PtIcon, PtModal, type PtIconName } from '@phongtot/chat-ui/shell';
import { isInWebView } from '@phongtot/pt-bridge';
import { LAUNCH_OPTIONS_TOKEN } from './core/launch-token';
import { LayoutService } from './core/layout.service';
import { describeOpenChatError, type OpenChatError } from './core/open-chat-error';

/** Phòng / tòa nhà đang xem, gửi kèm khi chuyển sang Hỗ trợ để admin biết người dùng hỏi về đâu. */
type SupportContext = Pick<StartConversationRequest, 'contextTypeId' | 'contextId'>;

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
/**
 * Dải "Mất kết nối / Đang kết nối lại": chỉ hiện khi đã từng kết nối rồi mất, hoặc sau 5 giây vẫn chưa nối được —
 * không nháy lên trong lúc mở chat (realtime đang nối lần đầu).
 */
const everConnected = ref(false);
const connectGraceOver = ref(false);
setTimeout(() => (connectGraceOver.value = true), 5000);
watch(
  connection,
  (s) => {
    if (s === 'connected') everConnected.value = true;
  },
  { immediate: true },
);
const showConnBanner = computed(
  () => (connection.value === 'reconnecting' || connection.value === 'disconnected') && (everConnected.value || connectGraceOver.value),
);
const showWebHeader = computed(() => layout.desktop() && !launch.embedded);
const showTabBar = computed(() => !layout.desktop() && !launch.embedded);

const tabs: readonly TabItem[] = [
  { label: 'Trang chủ', icon: 'home', href: PHONGTOT_WEB },
  { label: 'Tìm phòng', icon: 'search', href: `${PHONGTOT_WEB}/tim-phong` },
  { label: 'Tin nhắn', icon: 'message', href: null },
  { label: 'Đã lưu', icon: 'heart', href: `${PHONGTOT_WEB}/phong-da-luu` },
  { label: 'Tài khoản', icon: 'user', href: `${PHONGTOT_WEB}/tai-khoan` },
];

/** Đã có lệnh mở chat cụ thể (URL / native) → không tự mở Hỗ trợ nữa. */
let chatOpenRequested = false;

/** Mở chat thất bại → hộp thoại báo lý do (trước đây chỉ ghi console nên người dùng bấm vào không thấy gì). */
const openError = ref<(OpenChatError & { retry: () => Promise<void>; context: SupportContext }) | null>(null);
/** Số thứ tự lần mở chat: yêu cầu cũ lỗi trễ không được báo đè lên yêu cầu mới. */
let openSeq = 0;

/**
 * Đang mở thẳng một hội thoại (nút chat ở phongtot.com) → che danh sách tin nhắn cho tới khi vào hội thoại,
 * tránh màn "Tin nhắn" nháy lên rồi nhảy sang hội thoại. Tối đa 8 giây (lỗi mạng → vẫn hiện danh sách).
 */
const opening = ref(
  Boolean(launch.roomId || launch.buildingId || launch.brokerUserName || launch.targetUserName || launch.appKey === 'customer'),
);
setTimeout(() => (opening.value = false), 8000);
const hideList = computed(() => opening.value && router.currentRoute.value.name !== 'conversation');

if (launch.roomId || launch.buildingId || launch.brokerUserName || launch.targetUserName) {
  void handleChatOpen({
    roomId: launch.roomId ?? undefined,
    buildingId: launch.buildingId ?? undefined,
    targetUserName: launch.targetUserName ?? launch.brokerUserName ?? undefined,
    targetAppType: launch.targetUserName ? (launch.targetAppType ?? undefined) : undefined,
  }).finally(() => (opening.value = false));
} else if (launch.appKey === 'customer') {
  void openSupportForNewCustomer().finally(() => (opening.value = false));
}
watch(
  () => bridge.chatOpenRequest(),
  (req) => {
    if (!req) {
      return;
    }
    bridge.consumeChatOpen();
    void handleChatOpen(req);
  },
  { immediate: true },
);

function logout(): void {
  logoutWebSession();
}

/**
 * Khách vào chat không kèm môi giới / phòng và chưa có hội thoại nào (vd. khách vừa nhập SĐT) → tự mở Phòng Tốt Hỗ trợ (admin).
 * Khách đã có hội thoại thì giữ danh sách, không kéo sang Hỗ trợ. Server mở lại hội thoại hỗ trợ cũ nếu có (không tạo trùng).
 */
async function openSupportForNewCustomer(): Promise<void> {
  try {
    await conversations.load();
    if (chatOpenRequested || conversations.visible().length > 0 || router.currentRoute.value.name === 'conversation') {
      return;
    }
    // App có thể gửi chat:open (kèm môi giới) TRONG LÚC đang mở Hỗ trợ → khi đó không chuyển màn sang Hỗ trợ nữa.
    await openSupport(() => !chatOpenRequested);
  } catch (err: unknown) {
    console.warn('[chat] tải danh sách hội thoại lỗi', err);
  }
}

const VIEWED_KEY = 'pt-chat:viewed:';
const VIEWED_MAX = 100;

/**
 * Nhớ (localStorage, theo hội thoại) các trang đã báo "Khách đang xem" trên thiết bị này.
 * Trả true nếu trang CHƯA báo (và ghi nhớ lại); false nếu đã báo. localStorage lỗi → true (vẫn báo; server bỏ trùng tin cuối).
 */
function rememberPageView(conversationId: string, url: string): boolean {
  try {
    const key = VIEWED_KEY + conversationId;
    const raw = window.localStorage.getItem(key);
    const parsed: unknown = raw ? JSON.parse(raw) : [];
    const seen = Array.isArray(parsed) ? parsed.filter((x): x is string => typeof x === 'string') : [];
    if (seen.includes(url)) {
      return false;
    }
    window.localStorage.setItem(key, JSON.stringify([...seen, url].slice(-VIEWED_MAX)));
    return true;
  } catch {
    return true;
  }
}

/** Đã ghi "Khách đang xem" cho lần mở chat này chưa (mỗi lần trang phongtot.com mở khung chat chỉ ghi một lần). */
let pageViewNoted = false;

/** Khách / môi giới / chủ nhà mở chat từ trang phongtot.com (`?page=`) → server thêm tin "Khách / Môi giới / Chủ nhà đang xem: <link>" cho bên kia. */
function notePageViewOnce(conversationId: string): void {
  if (pageViewNoted || !launch.pageUrl) {
    return;
  }
  pageViewNoted = true;
  // Trên thiết bị này đã báo trang này cho hội thoại này rồi (khách xem lại tòa nhà / phòng cũ) → không ghi lại "Khách đang xem".
  if (!rememberPageView(conversationId, launch.pageUrl)) {
    return;
  }
  void conversations.notePageView(conversationId, launch.pageUrl);
}

async function openSupport(
  stillWanted: () => boolean = () => true,
  context: SupportContext = { contextTypeId: ContextType.None },
): Promise<void> {
  const seq = ++openSeq;
  openError.value = null;
  try {
    const conv = await conversations.open({ targetAppTypeId: AppType.Admin, ...context });
    if (!stillWanted()) {
      return;
    }
    notePageViewOnce(conv.id);
    await router.push({ name: 'conversation', params: { id: conv.id } });
  } catch (err: unknown) {
    console.warn('[chat] mở hội thoại hỗ trợ lỗi', err);
    if (seq === openSeq && stillWanted()) {
      // Chính Hỗ trợ không mở được → không mời bấm Hỗ trợ lần nữa.
      const info = describeOpenChatError(err, null);
      openError.value = { ...info, canContactSupport: false, context, retry: () => openSupport(stillWanted, context) };
    }
  }
}

/**
 * Mở chat theo lệnh từ URL / native. Người nhận: UserName, UserId hoặc số điện thoại (client gửi), không có thì người phụ trách phòng / tòa nhà.
 * Ngữ cảnh: phòng (ưu tiên) hoặc tòa nhà khách đang xem. Khách mà không có môi giới hợp lệ → trong app: chủ nhà của phòng (D-051),
 * trên web / phòng không có chủ nhà: server tự chuyển Phòng Tốt Hỗ trợ (ADR-0029).
 */
async function handleChatOpen(req: ChatOpenRequest): Promise<void> {
  const { conversationId, targetUserId, targetUserName, targetPhone } = req;
  const roomId = req.roomId || undefined;
  const buildingId = roomId ? undefined : req.buildingId || undefined;
  const contextId = roomId ?? buildingId;
  const contextTypeId = roomId ? ContextType.Room : buildingId ? ContextType.Building : ContextType.None;
  const seq = ++openSeq;
  openError.value = null;
  if (conversationId) {
    chatOpenRequested = true;
    await router.push({ name: 'conversation', params: { id: conversationId } });
    return;
  }
  const hasTarget = Boolean(targetUserId || targetUserName || targetPhone);
  if (!contextId && !hasTarget) {
    // Khách không kèm môi giới / phòng → Phòng Tốt Hỗ trợ.
    if (launch.appKey === 'customer') {
      chatOpenRequested = true;
      await openSupport();
    }
    return;
  }
  chatOpenRequested = true;
  // App chỉ định vai trò người nhận (`targetAppType`: broker → môi giới, host → chủ nhà; người nhận theo targetUserName).
  // Không chỉ định → mặc định: khách nhắn môi giới; môi giới nhắn chủ nhà; chủ nhà nhắn môi giới.
  const targetAppType =
    req.targetAppType === 'host'
      ? AppType.Host
      : req.targetAppType === 'broker'
        ? AppType.Broker
        : launch.appKey === 'broker'
          ? AppType.Host
          : AppType.Broker;
  try {
    const conv = await conversations.open({
      targetUserId: targetUserId ?? null,
      targetUserName: targetUserName ?? null,
      targetPhone: targetPhone ?? null,
      targetAppTypeId: hasTarget ? targetAppType : null,
      contextTypeId,
      contextId: contextId ?? null,
      inApp: isInWebView(),
    });
    notePageViewOnce(conv.id);
    await router.push({ name: 'conversation', params: { id: conv.id } });
  } catch (err: unknown) {
    console.warn('[chat] chat:open lỗi', err);
    if (seq === openSeq) {
      openError.value = {
        ...describeOpenChatError(err, hasTarget ? targetAppType : null),
        context: { contextTypeId, contextId: contextId ?? null },
        retry: () => handleChatOpen(req),
      };
    }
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
    <p v-if="showConnBanner" class="conn" role="status">
      {{ connection === 'reconnecting' ? 'Đang kết nối lại…' : 'Mất kết nối – tin sẽ được gửi khi có mạng' }}
    </p>
    <main class="main" :class="{ 'with-tabs': showTabBar }">
      <div v-if="hideList" class="opening" role="status" aria-live="polite">
        <span class="spinner" aria-hidden="true"></span>
        <span>Đang mở cuộc trò chuyện…</span>
      </div>
      <RouterView v-show="!hideList" />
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
    <PtModal :open="openError !== null" title="Chưa mở được cuộc trò chuyện" width="420px" @close="openError = null">
      <template v-if="openError">
        <p role="alert">{{ openError.message }}</p>
        <p class="error-code">Mã lỗi: {{ openError.code }}</p>
      </template>
      <template v-if="openError" #footer>
        <button type="button" class="pt-btn" @click="openError = null">Đóng</button>
        <button v-if="openError.canRetry" type="button" class="pt-btn pt-btn--primary" @click="openError.retry()">Thử lại</button>
        <button
          v-if="openError.canContactSupport"
          type="button"
          class="pt-btn"
          :class="{ 'pt-btn--primary': !openError.canRetry }"
          @click="openSupport(undefined, openError.context)"
        >
          Nhắn Phòng Tốt Hỗ trợ
        </button>
      </template>
    </PtModal>
  </component>
</template>

<style scoped lang="scss" src="./app.scss"></style>
