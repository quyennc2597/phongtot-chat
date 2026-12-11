<script setup lang="ts">
/**
 * Container hội thoại 1-1 (MobileChat.png, MobileHost.png, cột giữa + cột phải WebChat.png).
 * Chỉ ghép store + UI: đọc signal → props; emit → gọi store/bridge.
 * Gửi chữ / ảnh / tệp, trả lời, xem ảnh lớn, tải tệp, vị trí, "đang nhập", thẻ phòng, chỉ đường:
 * tất cả trong PtChatThread (libs/chat-feature). Trang chỉ xử lý điều hướng native + thông báo.
 */
import { computed, onBeforeUnmount, ref, useTemplateRef, watch } from 'vue';
import { useRouter } from 'vue-router';
import {
  AppType,
  BridgeFacade,
  ChatSession,
  ConversationRoomStore,
  ConversationStatus,
  ConversationStore,
  MessageStore,
  MessageType,
  ReportReason,
  TemplateStore,
  collectMedia,
  inject,
  toConversationHeaderView,
} from '@phongtot/chat-core';
import { PtChatThread, vFocusTrap } from '@phongtot/chat-feature';
import { PtContextBanner, PtConversationHeader, PtIcon, PtRoomCard, renterCall } from '@phongtot/chat-ui';
import { isInWebView } from '@phongtot/pt-bridge';
import { backToInbox } from '../../core/back-to-inbox';
import { LAUNCH_OPTIONS_TOKEN } from '../../core/launch-token';
import { LayoutService } from '../../core/layout.service';
import RoomPanel from './RoomPanel.vue';

interface ReasonOption {
  value: ReportReason;
  label: string;
}

/** Tham số route `c/:id` (props: true). */
const props = defineProps<{ id: string }>();

const session = inject(ChatSession);
const conversations = inject(ConversationStore);
const messages = inject(MessageStore);
const bridge = inject(BridgeFacade);
const rooms = inject(ConversationRoomStore);
const templateStore = inject(TemplateStore);
const router = useRouter();
const launch = inject(LAUNCH_OPTIONS_TOKEN);
const layout = inject(LayoutService);

const menuOpen = ref(false);
const drawerOpen = ref(false);
const dialog = ref<'report' | 'block' | null>(null);
const reportReason = ref<ReportReason>(ReportReason.Scam);
const notice = ref<string | null>(null);

const reasons: readonly ReasonOption[] = [
  { value: ReportReason.Scam, label: 'Lừa đảo' },
  { value: ReportReason.OffPlatformPayment, label: 'Yêu cầu giao dịch ngoài Phòng Tốt' },
  { value: ReportReason.Abusive, label: 'Quấy rối, xúc phạm' },
  { value: ReportReason.Spam, label: 'Spam, quảng cáo' },
  { value: ReportReason.Other, label: 'Lý do khác' },
];

const desktop = computed(() => layout.desktop());
const wide = computed(() => layout.wide());
const conv = computed(() => conversations.byId(props.id) ?? null);
const counterpart = computed(() => conv.value?.counterpart ?? null);
const header = computed(() => toConversationHeaderView(conv.value));
const title = computed(() => header.value.title);

/** Hội thoại Môi giới ↔ Chủ nhà (MobileHost.png): banner bảo vệ, tên người gửi, avatar trong tin. */
const hostPair = computed(() => {
  const cp = counterpart.value?.appTypeId;
  return launch.appKey === 'host' || (launch.appKey === 'broker' && cp === AppType.Host);
});

const canSend = computed(() => {
  const c = conv.value;
  const allowed = session.canSend()[props.id];
  const blocked = c ? conversations.blocked().includes(c.counterpart.participantId) : false;
  return allowed !== false && !blocked && c?.statusId !== ConversationStatus.Locked;
});

/** Phòng của hội thoại — cùng nguồn với khung chat (ConversationRoomStore: pfr-api trực tiếp → thẻ phòng → ngữ cảnh). */
const room = computed(() => rooms.roomOf(props.id, conv.value));

/** Thẻ phòng ghim đầu danh sách tin (chỉ mobile, hội thoại khách ↔ môi giới — MobileChat.png). */
const pinnedRoom = computed(() => (desktop.value || hostPair.value ? null : room.value));

const media = computed(() => collectMedia(messages.messagesOf(props.id), messages.signedUrls()));

const composerVariant = computed(() => (desktop.value ? 'web' : 'mobile'));
const placeholder = computed(() => {
  if (desktop.value) return 'Nhập tin nhắn, Enter để gửi';
  return hostPair.value ? `Nhắn cho ${counterpart.value?.displayName ?? ''}...` : 'Gửi tin nhắn';
});
/** Câu hỏi gợi ý admin đặt cho vai trò này (trang "Mẫu tin" admin → tab "Câu hỏi gợi ý"). */
const quickReplies = computed(() => templateStore.quickQuestions());
const isHostApp = launch.appKey === 'host';

/** Mẫu tin cá nhân (môi giới / chủ nhà) — chip "Mẫu tin:" + "⚙ Cài đặt mẫu tin" mở trang Mẫu tin của tôi. */
const myTemplates = computed(() => templateStore.templates().map((t) => ({ id: t.id, label: t.title, body: t.body })));
const canManageTemplates = computed(() => templateStore.canManage());

function openTemplates(): void {
  void router.push({ name: 'my-templates' });
}

watch(
  () => props.id,
  (id) => {
    menuOpen.value = false;
    drawerOpen.value = false;
    void session.openConversation(id);
  },
  { immediate: true },
);
onBeforeUnmount(() => conversations.select(null));

// ---------------------------------------------------------------- điều hướng

/** Nút ‹ của hội thoại → luôn về Danh sách tin nhắn (kể cả trong app). Rời màn chat là nút ‹ ở Danh sách (`nav:back`). */
function back(): void {
  backToInbox(router);
}

/**
 * Nút Gọi (D-052): số điện thoại của khách / môi giới / chủ nhà đang ẨN (sau này mở theo gói trả phí) → không mở trình gọi,
 * mà ghi tin "Cuộc gọi nhỡ từ <tên người bấm gọi>" vào hội thoại (server đặt nội dung, gửi realtime + push cho người kia).
 * Khi server trả số đầy đủ (`phone`, sau khi mở gói) thì gọi thật như trước: app `nav:call`, web `tel:`.
 */
let calling = false;
async function call(): Promise<void> {
  const phone = counterpart.value?.phone;
  if (phone) {
    bridge.call(phone);
    return;
  }
  if (calling || !canSend.value) {
    if (!canSend.value) flash('Không thể gọi trong cuộc trò chuyện này.');
    return;
  }
  calling = true;
  try {
    await messages.sendPayload(props.id, MessageType.Call, { status: 'missed' });
  } catch {
    flash('Không ghi được cuộc gọi, thử lại sau.');
  } finally {
    calling = false;
  }
}

/**
 * Trên web: phòng / tòa nhà của hội thoại có link trang phongtot.com (server dựng từ pfr-api) → mở đúng trang khách đã xem.
 * Trong app (WebView) hoặc chưa có link → native / link mặc định của pt-bridge như cũ.
 */
function openRoom(roomId: string, buildingId?: string | null): void {
  const page = room.value?.roomId === roomId ? room.value.pageUrl : null;
  if (page && !isInWebView()) {
    window.open(page, '_blank', 'noopener');
    return;
  }
  bridge.openRoom(roomId, buildingId);
}

function openDeposit(depositId: string): void {
  bridge.openDeposit(depositId);
}

// ---------------------------------------------------------------- khung chat

const thread = useTemplateRef<InstanceType<typeof PtChatThread>>('thread');

/** "Ảnh và tệp đã gửi" ở cột thông tin phòng → mở bằng trình xem ảnh của khung chat. */
function openMediaByKey(key: string): void {
  thread.value?.openMediaByKey(key);
}

/** Đổi giờ / đề xuất / xác nhận lịch hẹn thuộc hệ thống lịch hẹn Phòng Tốt (chưa có API trong chat). */
function onAppointment(): void {
  flash('Thao tác lịch hẹn sẽ mở trong ứng dụng Phòng Tốt.');
}

// ---------------------------------------------------------------- báo cáo / chặn

function toggleMenu(): void {
  menuOpen.value = !menuOpen.value;
}

function openDialog(kind: 'report' | 'block'): void {
  menuOpen.value = false;
  drawerOpen.value = false;
  dialog.value = kind;
}

function closeDialog(): void {
  dialog.value = null;
}

async function submitReport(): Promise<void> {
  const cp = counterpart.value;
  const list = [...messages.messagesOf(props.id)].reverse();
  const last = list.find((m) => m.id > 0 && m.senderParticipantId === cp?.participantId);
  const target = last ?? list.find((m) => m.id > 0);
  if (!target) {
    closeDialog();
    flash('Chưa có tin nhắn để báo cáo.');
    return;
  }
  try {
    await conversations.report(target.id, reportReason.value);
    flash('Đã gửi báo cáo. Phòng Tốt sẽ xem xét trong 24 giờ.');
  } catch {
    flash('Gửi báo cáo thất bại.');
  }
  closeDialog();
}

async function confirmBlock(): Promise<void> {
  const cp = counterpart.value;
  if (!cp) return;
  try {
    await conversations.block(cp.participantId, props.id);
    flash(`Đã chặn ${cp.displayName}.`);
  } catch {
    flash('Chặn thất bại.');
  }
  closeDialog();
}

/** Môi giới / chủ nhà: nút "Trả lời" trên thẻ phòng ghim → trích dẫn tin "Khách đang xem" mới nhất. */
function replyPinnedRoom(): void {
  if (!thread.value?.replyToPageView()) {
    flash('Chưa có tin "Khách đang xem" để trả lời.');
  }
}

function flash(text: string): void {
  notice.value = text;
  setTimeout(() => {
    if (notice.value === text) notice.value = null;
  }, 3500);
}
</script>

<template>
  <component :is="'pt-conversation-page'">
    <section class="chat" aria-labelledby="conv-title">
      <PtConversationHeader title-id="conv-title" :view="header" :variant="desktop ? 'web' : 'mobile'" :show-back="!desktop" @back="back()">
        <div class="actions" :class="{ 'on-head': !desktop }">
          <template v-if="desktop">
            <button type="button" class="pt-btn" @click="call()">
              <PtIcon name="phone" :size="18" />
              Gọi
            </button>
            <button v-if="room" type="button" class="pt-btn pt-btn--primary" @click="openRoom(room.roomId, room.buildingId)">
              Đặt lịch xem
            </button>
          </template>
          <button v-else type="button" class="icon-btn" aria-label="Gọi điện" @click="call()">
            <img :src="renterCall" alt="" width="24" height="24" />
          </button>
          <button
            v-if="!wide && (desktop || hostPair)"
            type="button"
            class="icon-btn"
            aria-label="Thông tin cuộc trò chuyện"
            :aria-expanded="drawerOpen"
            @click="drawerOpen = true"
          >
            <PtIcon name="info" :size="22" />
          </button>
          <div class="menu-wrap">
            <button
              type="button"
              class="icon-btn"
              aria-label="Tuỳ chọn khác"
              aria-haspopup="menu"
              :aria-expanded="menuOpen"
              @click="toggleMenu()"
            >
              <PtIcon name="more" :size="22" />
            </button>
            <ul v-if="menuOpen" class="menu" role="menu" aria-label="Tuỳ chọn cuộc trò chuyện">
              <li role="none">
                <button type="button" role="menuitem" @click="openDialog('report')">
                  <PtIcon name="flag" :size="16" />
                  Báo cáo
                </button>
              </li>
              <li role="none">
                <button type="button" role="menuitem" class="danger" @click="openDialog('block')">
                  <PtIcon name="ban" :size="16" />
                  Chặn người này
                </button>
              </li>
            </ul>
          </div>
        </div>
      </PtConversationHeader>

      <PtContextBanner v-if="hostPair" variant="safety" text="Đặt cọc và thanh toán qua Phòng Tốt để được bảo vệ quyền lợi." />

      <!-- Khung chat dùng chung (libs/chat-feature): danh sách tin + ô soạn tin + trả lời + xem ảnh lớn -->
      <PtChatThread
        ref="thread"
        class="thread"
        :conversation-id="id"
        :sender-names="hostPair"
        :variant="composerVariant"
        :can-send="canSend"
        :grid-columns="desktop ? 3 : 2"
        :with-avatars="hostPair"
        :appointment-variant="desktop ? 'web' : 'mobile'"
        :can-respond="isHostApp"
        :placeholder="placeholder"
        :quick-replies="quickReplies"
        :templates="myTemplates"
        :can-manage-templates="canManageTemplates"
        :show-plus="!hostPair"
        :show-room-button="hostPair"
        :room-card-layout="desktop ? 'compact' : 'detail'"
        @open-room="openRoom($event.roomId, $event.buildingId)"
        @open-deposit="openDeposit($event)"
        @appointment-action="onAppointment()"
        @notice="flash($event)"
        @manage-templates="openTemplates()"
      >
        <!-- Figma "Chat tư vấn - Chi tiết": thẻ phòng nằm đầu luồng tin (cuộn cùng tin nhắn) -->
        <template v-if="pinnedRoom" #listHeader>
          <div class="pinned">
            <PtRoomCard
              :room="pinnedRoom"
              :pinned="true"
              layout="detail"
              :replyable="launch.appKey !== 'customer'"
              @open-room="openRoom($event, pinnedRoom.buildingId)"
              @reply="replyPinnedRoom()"
            />
          </div>
        </template>
        <p v-if="notice" class="notice" role="status">{{ notice }}</p>
      </PtChatThread>

      <p v-if="!canSend" class="cannot-send" role="status">Bạn không thể gửi tin trong cuộc trò chuyện này.</p>
    </section>

    <aside v-if="wide" class="side" aria-label="Thông tin phòng">
      <RoomPanel
        :room="room"
        :media="media"
        :replyable="launch.appKey !== 'customer'"
        @reply="replyPinnedRoom()"
        @view-room="openRoom($event)"
        @deposit="openRoom($event)"
        @open-media="openMediaByKey($event)"
        @report="openDialog('report')"
      />
    </aside>
    <template v-else-if="drawerOpen">
      <button type="button" class="backdrop" tabindex="-1" aria-label="Đóng thông tin phòng" @click="drawerOpen = false"></button>
      <aside
        v-focus-trap
        class="drawer"
        :class="{ 'drawer--mobile': !desktop }"
        role="dialog"
        aria-modal="true"
        aria-label="Thông tin phòng"
        @keydown.esc="drawerOpen = false"
      >
        <!-- Mobile: màn đầy đủ + nút ‹ quay lại (không dùng ×) -->
        <button v-if="!desktop" type="button" class="icon-btn back" aria-label="Quay lại" @click="drawerOpen = false">
          <PtIcon name="chevron-left" />
        </button>
        <button v-else type="button" class="icon-btn close" aria-label="Đóng" @click="drawerOpen = false">
          <PtIcon name="close" />
        </button>
        <RoomPanel
          :room="room"
          :media="media"
          :replyable="launch.appKey !== 'customer'"
          @reply="replyPinnedRoom()"
          @view-room="openRoom($event)"
          @deposit="openRoom($event)"
          @open-media="openMediaByKey($event)"
          @report="openDialog('report')"
        />
      </aside>
    </template>

    <template v-if="dialog">
      <button type="button" class="backdrop" tabindex="-1" aria-label="Đóng hộp thoại" @click="closeDialog()"></button>
      <div v-focus-trap class="dialog" role="dialog" aria-modal="true" aria-labelledby="dlg-title" @keydown.esc="closeDialog()">
        <template v-if="dialog === 'report'">
          <h2 id="dlg-title">Báo cáo cuộc trò chuyện</h2>
          <fieldset>
            <legend class="pt-visually-hidden">Lý do báo cáo</legend>
            <label v-for="r in reasons" :key="r.value" class="radio">
              <input v-model="reportReason" type="radio" name="reason" :value="r.value" />
              {{ r.label }}
            </label>
          </fieldset>
          <div class="dlg-actions">
            <button type="button" class="pt-btn" @click="closeDialog()">Hủy</button>
            <button type="button" class="pt-btn pt-btn--primary" @click="submitReport()">Gửi báo cáo</button>
          </div>
        </template>
        <template v-else>
          <h2 id="dlg-title">Chặn {{ title }}?</h2>
          <p>Hai bên sẽ không thể nhắn tin cho nhau. Bạn có thể bỏ chặn sau.</p>
          <div class="dlg-actions">
            <button type="button" class="pt-btn" @click="closeDialog()">Hủy</button>
            <button type="button" class="pt-btn pt-btn--danger" @click="confirmBlock()">Chặn</button>
          </div>
        </template>
      </div>
    </template>
  </component>
</template>

<style scoped lang="scss" src="./conversation.page.scss"></style>
