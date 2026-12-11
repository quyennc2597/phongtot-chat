<script setup lang="ts">
/**
 * Khung chat admin (AdminChat.png): nhắn với tư cách "Phòng Tốt Hỗ trợ" (tin của mình hiện "Bạn · Thu Hà (Phòng Tốt Hỗ trợ)"),
 * banner ngữ cảnh, mẫu tin, cột phải (hồ sơ, nhắn riêng người liên quan, thao tác, phòng liên quan).
 * `readOnly` (route props, /monitor, /flags): giám sát chỉ đọc — tin bị gắn cờ có "Ẩn tin nhắn" / "Bỏ qua", nút "Xuất lịch sử".
 * Gửi chữ / ảnh / tệp, trả lời, xem ảnh lớn, tải tệp, vị trí, "đang nhập", thẻ phòng: PtChatThread (libs/chat-feature).
 */
import { computed, onBeforeUnmount, ref, useTemplateRef, watch } from 'vue';
import { useRoute, useRouter } from 'vue-router';
import {
  AppType,
  BridgeFacade,
  ChatSession,
  ContextType,
  type ConversationListItemDto,
  ConversationRoomStore,
  ConversationStore,
  MessageStatus,
  MessageStore,
  assigneeOf,
  formatClock,
  initialsOf,
  inject,
  roleKind,
  roleLabel,
  toConversationHeaderView,
} from '@phongtot/chat-core';
import { PtChatThread } from '@phongtot/chat-feature';
import { type ComposerTemplate, PtAvatar, PtContextBanner, PtConversationHeader, PtIcon, PtRoomCard } from '@phongtot/chat-ui';
import { AdminStore } from '../../core/admin.store';
import TransferDialog from './TransferDialog.vue';
import { ADMIN_FEATURES } from '../../core/admin-features';

interface FlaggedItem {
  messageId: number;
  sender: string;
  time: string;
  text: string;
  reason: string;
}

interface RelatedPerson {
  participantId: number;
  name: string;
  initials: string;
  role: ReturnType<typeof roleKind>;
  description: string;
  conversationId: string | null;
}

const WORK_WEB = 'https://work.phongtot.com';
/** D-045: tạm ẩn liên kết "Quản lý phòng". */
const roomAdmin = ADMIN_FEATURES.roomAdmin;

const props = withDefaults(
  defineProps<{
    id: string;
    /** Từ route props: true ở /monitor/:id và /flags/:id. */
    readOnly?: boolean;
  }>(),
  { readOnly: false },
);

const session = inject(ChatSession);
const conversations = inject(ConversationStore);
const messages = inject(MessageStore);
const bridge = inject(BridgeFacade);
const admin = inject(AdminStore);
const rooms = inject(ConversationRoomStore);
const router = useRouter();
const route = useRoute();

const notice = ref<string | null>(null);
const busyFlag = ref<number | null>(null);
const confirmRestrict = ref(false);
/** Màn hẹp (<1280px): cột thông tin là ngăn trượt, mở bằng nút ⓘ. */
const sideOpen = ref(false);

const conv = computed<ConversationListItemDto | null>(() => admin.findConversation(props.id));
const cp = computed(() => conv.value?.counterpart ?? null);
const name = computed(() => cp.value?.displayName ?? 'Đang tải…');
const initials = computed(() => initialsOf(cp.value?.displayName, cp.value?.appTypeId));
const role = computed(() => roleKind(cp.value?.appTypeId));
const roleText = computed(() => roleLabel(cp.value?.appTypeId, true));
/** Header dùng chung: giám sát → "A ↔ B" + "Giám sát · chỉ đọc"; hộp thư → tên + nhãn vai trò + trạng thái. */
const header = computed(() => toConversationHeaderView(conv.value, { admin: true, monitor: props.readOnly }));

/** D-046: "Chưa ai nhận" / "Đang xử lý: …" + nút "Nhận xử lý" (nhận thay đồng nghiệp). */
const assignee = computed(() => (props.readOnly || !conv.value ? null : assigneeOf(conv.value)));
const claiming = ref(false);
async function claim(): Promise<void> {
  if (claiming.value) return;
  claiming.value = true;
  try {
    await admin.claim(props.id);
    flash('Bạn đã nhận xử lý hội thoại này.');
  } catch {
    flash('Nhận xử lý thất bại.');
  } finally {
    claiming.value = false;
  }
}

/** Tin đã "Ẩn"/"Bỏ qua" trong phiên → khung chat bỏ khung đỏ ngay. */
const handledFlags = computed(() => admin.handledFlags());

const flagged = computed<FlaggedItem[]>(() => {
  const handled = admin.handledFlags();
  return messages
    .messagesOf(props.id)
    .filter((m) => m.flagReason && m.status === MessageStatus.Sent && m.id > 0 && !handled.includes(m.id))
    .map((m) => ({
      messageId: m.id,
      sender: m.senderDisplayName ?? '',
      time: formatClock(m.createdAt),
      text: m.content ?? '[Tệp đính kèm]',
      reason: m.flagReason ?? 'có thể giao dịch ngoài nền tảng',
    }));
});

const templates = computed<ComposerTemplate[]>(() =>
  admin.templatesFor(cp.value?.appTypeId).map((t) => ({ id: t.id, label: t.title, body: t.body })),
);
const placeholder = computed(() => `Nhắn cho ${cp.value?.displayName ?? ''} với tư cách Phòng Tốt Hỗ trợ...`);

/** Phòng liên quan — cùng nguồn với khung chat (ConversationRoomStore: pfr-api trực tiếp → thẻ phòng → ngữ cảnh). */
const room = computed(() => rooms.roomOf(props.id, conv.value));

/** "Nhắn riêng cho người liên quan": người ở các hội thoại khác cùng ngữ cảnh phòng. */
/**
 * Người để admin "Nhắn riêng". Giám sát (A ↔ B): luôn có CẢ HAI người trong cuộc trò chuyện, rồi tới người khác cùng phòng.
 * Hộp thư: người cùng phòng (trừ người đang nhắn).
 */
const related = computed<RelatedPerson[]>(() => {
  const c = conv.value;
  if (!c) return [];
  const seen = new Set<number>(props.readOnly ? [] : [c.counterpart.participantId]);
  const out: RelatedPerson[] = [];
  const push = (
    x: { participantId: number; displayName: string; appTypeId: ConversationListItemDto['counterpart']['appTypeId'] },
    convId: string | null,
  ): void => {
    if (seen.has(x.participantId)) return;
    seen.add(x.participantId);
    out.push({
      participantId: x.participantId,
      name: x.displayName,
      initials: initialsOf(x.displayName, x.appTypeId),
      role: roleKind(x.appTypeId),
      description: roleLabel(x.appTypeId, true),
      conversationId: convId,
    });
  };
  if (props.readOnly && c.counterpart.appTypeId !== AppType.Admin) push(c.counterpart, null);
  if (c.secondParty && c.secondParty.appTypeId !== AppType.Admin) push(c.secondParty, null);
  if (c.contextId) {
    for (const other of conversations.conversations()) {
      if (other.id !== c.id && other.contextId === c.contextId) push(other.counterpart, other.id);
    }
  }
  return out.slice(0, 5);
});

/** Giám sát: hai người trong cuộc trò chuyện — nút "Nhắn riêng" ngay trên thanh tiêu đề. */
const parties = computed(() => (props.readOnly ? related.value.filter((p) => p.conversationId === null).slice(0, 2) : []));
const messaging = ref<number | null>(null);

watch(
  () => [props.id, props.readOnly] as const,
  ([id, ro]) => {
    confirmRestrict.value = false;
    sideOpen.value = false;
    if (ro) {
      // Đánh dấu giám sát TRƯỚC khi tải để hội thoại không lẫn vào "Hộp thư của tôi".
      session.watch(id).catch((err: unknown) => console.warn('[admin] JoinConversation lỗi', err));
    }
    void session.openConversation(id);
  },
  { immediate: true },
);
onBeforeUnmount(() => conversations.select(null));

const sideClose = useTemplateRef<HTMLButtonElement>('sideClose');
const thread = useTemplateRef<InstanceType<typeof PtChatThread>>('thread');

/** Mở/đóng ngăn thông tin (màn hẹp). Khi mở, đưa focus vào ngăn để Esc / Tab dùng được ngay. */
function toggleSide(): void {
  const open = !sideOpen.value;
  sideOpen.value = open;
  if (open) {
    setTimeout(() => sideClose.value?.focus(), 0);
  }
}

/** Màn hẹp: quay về danh sách (/inbox, /monitor hoặc /flags — route cha của :id). */
function backToList(): void {
  const parent = route.matched[route.matched.length - 2];
  void router.push(parent?.path ?? '/inbox');
}

function openRoomAdmin(roomId: string): void {
  window.open(`${WORK_WEB}/rooms/${encodeURIComponent(roomId)}`, '_blank', 'noopener');
}

function openContextRoom(): void {
  const r = room.value;
  if (r) openRoomAdmin(r.roomId);
}

/** Thẻ phòng ghim (giống phía khách): "Xem" mở trang phongtot.com khách đang xem; không có thì mở trong quản lý phòng. */
function viewPinnedRoom(roomId: string): void {
  const page = room.value?.roomId === roomId ? room.value.pageUrl : null;
  if (page) {
    window.open(page, '_blank', 'noopener');
    return;
  }
  openRoomAdmin(roomId);
}

/** Nút "Trả lời" trên thẻ phòng ghim: trích dẫn tin "Khách đang xem" mới nhất vào ô soạn tin. */
function replyPinnedRoom(): void {
  if (!thread.value?.replyToPageView()) {
    flash('Chưa có tin "Khách đang xem" để trả lời.');
  }
}

function openDeposit(depositId: string): void {
  window.open(`${WORK_WEB}/deposits/${encodeURIComponent(depositId)}`, '_blank', 'noopener');
}

function viewProfile(): void {
  const userId = cp.value?.userId;
  if (userId) window.open(`${WORK_WEB}/users/${encodeURIComponent(userId)}`, '_blank', 'noopener');
}

function call(): void {
  const phone = cp.value?.phone;
  if (phone) bridge.call(phone);
  else flash('Không có số điện thoại.');
}

async function resolve(): Promise<void> {
  try {
    await admin.resolve(props.id);
    flash('Đã đánh dấu đã xử lý.');
  } catch {
    flash('Thao tác thất bại.');
  }
}

async function restrict(): Promise<void> {
  const c = cp.value;
  if (!c) return;
  try {
    await admin.restrict(c.participantId);
    flash(`Đã hạn chế tài khoản ${c.displayName}.`);
  } catch {
    flash('Hạn chế tài khoản thất bại.');
  }
  confirmRestrict.value = false;
}

/** D-047: hộp thoại chọn nhân viên hỗ trợ. */
const transferOpen = ref(false);
function transfer(): void {
  transferOpen.value = true;
}
function onTransferred(name: string): void {
  transferOpen.value = false;
  flash(`Đã chuyển hội thoại cho ${name}.`);
}

/**
 * Nhắn riêng một người: mở (hoặc dùng lại) hội thoại 1-1 của đội hỗ trợ với người đó qua API admin (ghi AdminAuditLogs),
 * giữ phòng của cuộc trò chuyện đang xem, rồi chuyển sang hộp thư để soạn tin. Không gửi tin nào vào cuộc trò chuyện đang giám sát.
 */
async function messageRelated(p: RelatedPerson): Promise<void> {
  if (p.conversationId) {
    await router.push({ name: 'inbox-conversation', params: { id: p.conversationId } });
    return;
  }
  if (messaging.value !== null) return;
  const c = conv.value;
  messaging.value = p.participantId;
  try {
    const created = await admin.startConversation({
      targetParticipantId: p.participantId,
      contextTypeId: c?.contextTypeId ?? ContextType.None,
      contextId: c?.contextId ?? null,
    });
    await router.push({ name: 'inbox-conversation', params: { id: created.id } });
  } catch {
    flash('Không mở được hội thoại.');
  } finally {
    messaging.value = null;
  }
}

async function hideFlag(messageId: number): Promise<void> {
  busyFlag.value = messageId;
  try {
    await admin.hideMessage(messageId);
  } catch {
    flash('Ẩn tin nhắn thất bại.');
  } finally {
    busyFlag.value = null;
  }
}

async function dismissFlag(messageId: number): Promise<void> {
  busyFlag.value = messageId;
  try {
    await admin.dismissFlag(messageId);
  } catch {
    flash('Thao tác thất bại.');
  } finally {
    busyFlag.value = null;
  }
}

/** "Xuất lịch sử": tải JSON các tin đã tải (chỉ đọc, không gồm tệp). */
function exportHistory(): void {
  const data = messages.messagesOf(props.id).map((m) => ({
    id: m.id,
    createdAt: m.createdAt,
    sender: m.senderDisplayName,
    type: m.type,
    content: m.content,
    status: m.status,
    flagReason: m.flagReason,
  }));
  const blob = new Blob([JSON.stringify(data, null, 2)], { type: 'application/json' });
  const url = URL.createObjectURL(blob);
  const a = document.createElement('a');
  a.href = url;
  a.download = `hoi-thoai-${props.id}.json`;
  a.click();
  setTimeout(() => URL.revokeObjectURL(url), 1000);
}

function flash(text: string): void {
  notice.value = text;
  setTimeout(() => {
    if (notice.value === text) notice.value = null;
  }, 3500);
}
</script>

<template>
  <component :is="'pt-admin-conversation-page'">
    <section class="chat" aria-labelledby="ac-title">
      <PtConversationHeader
        variant="admin"
        title-id="ac-title"
        back-label="Quay lại danh sách"
        :view="header"
        :show-back="true"
        @back="backToList()"
      >
        <div class="actions">
          <button
            v-for="p in parties"
            :key="p.participantId"
            type="button"
            class="pt-btn pt-btn--teal-outline"
            :aria-label="'Nhắn riêng ' + p.name + ' (' + p.description + ')'"
            :title="'Nhắn riêng ' + p.name"
            :disabled="messaging !== null"
            @click="messageRelated(p)"
          >
            <PtIcon name="message" :size="18" />
            <span class="txt">Nhắn {{ p.description }}</span>
          </button>
          <button v-if="readOnly" type="button" class="pt-btn" aria-label="Xuất lịch sử" title="Xuất lịch sử" @click="exportHistory()">
            <PtIcon name="download" :size="18" />
            <span class="txt">Xuất lịch sử</span>
          </button>
          <template v-else>
            <button type="button" class="pt-btn" aria-label="Gọi" title="Gọi" @click="call()">
              <PtIcon name="phone" :size="18" />
              <span class="txt">Gọi</span>
            </button>
            <button type="button" class="pt-btn" aria-label="Đánh dấu đã xử lý" title="Đánh dấu đã xử lý" @click="resolve()">
              <PtIcon name="check" :size="18" />
              <span class="txt">Đánh dấu đã xử lý</span>
            </button>
          </template>
          <button
            type="button"
            class="pt-btn info-btn"
            aria-label="Thông tin người đang nhắn"
            title="Thông tin"
            aria-controls="ac-side"
            :aria-expanded="sideOpen"
            @click="toggleSide()"
          >
            <PtIcon name="info" :size="18" />
          </button>
        </div>
      </PtConversationHeader>

      <!-- D-046: ai đang xử lý; người khác đang xử lý vẫn trả lời / nhận thay được -->
      <div v-if="assignee" class="assign-bar" :class="assignee.kind" role="status">
        <span class="who">{{ assignee.label }}</span>
        <span v-if="assignee.kind === 'others'" class="hint"
          >Bạn vẫn vào chat và trả lời được; {{ conv?.assignedAdminName || 'người đó' }} vẫn phụ trách. Bấm "Nhận xử lý" để nhận về
          mình.</span
        >
        <button v-if="assignee.kind !== 'mine'" type="button" class="pt-btn small" :disabled="claiming" @click="claim()">Nhận xử lý</button>
      </div>
      <!-- Thẻ phòng ghim dưới header — cùng nguồn và cùng giao diện với khung chat của khách -->
      <div v-if="room" class="pinned">
        <PtRoomCard :room="room" :pinned="true" :replyable="!readOnly" @open-room="viewPinnedRoom($event)" @reply="replyPinnedRoom()" />
      </div>
      <PtContextBanner
        v-else-if="conv?.contextTitle"
        variant="context"
        prefix="Liên quan:"
        :highlight="conv.contextTitle"
        action-label="Xem phòng"
        @action="openContextRoom()"
      />

      <p v-if="readOnly && flagged.length > 0" class="flag-summary" role="status">
        <PtIcon name="flag" :size="14" />
        {{ flagged.length }} tin bị gắn cờ — xem khung đỏ trong cuộc trò chuyện
      </p>

      <!-- Khung chat dùng chung với web chat / WebView (libs/chat-feature) -->
      <PtChatThread
        ref="thread"
        class="thread"
        variant="admin"
        appointment-variant="web"
        :conversation-id="id"
        :conversation="conv"
        :admin="true"
        :sender-names="true"
        :cleared-flags="handledFlags"
        :can-send="!readOnly"
        :grid-columns="3"
        :with-avatars="true"
        :moderation="readOnly"
        :busy-message-id="busyFlag"
        :placeholder="placeholder"
        :templates="templates"
        :show-room-button="true"
        :greeting="false"
        @hide-flagged="hideFlag($event)"
        @dismiss-flagged="dismissFlag($event)"
        @open-room="openRoomAdmin($event.roomId)"
        @open-deposit="openDeposit($event)"
        @appointment-action="flash('Thao tác lịch hẹn thực hiện trong Phòng Tốt for Work.')"
        @notice="flash($event)"
      >
        <p v-if="notice" class="notice" role="status">{{ notice }}</p>
      </PtChatThread>
    </section>

    <!-- Nền tối chỉ để bấm chuột ra ngoài; bàn phím / trình đọc màn hình dùng nút × hoặc Esc. -->
    <button v-if="sideOpen" type="button" class="side-backdrop" tabindex="-1" aria-hidden="true" @click="sideOpen = false"></button>
    <aside
      id="ac-side"
      class="side"
      tabindex="-1"
      :class="{ open: sideOpen }"
      aria-label="Thông tin người đang nhắn"
      @keydown.esc="sideOpen = false"
    >
      <button ref="sideClose" type="button" class="icon-btn side-close" aria-label="Đóng thông tin" @click="sideOpen = false">
        <PtIcon name="close" :size="18" />
      </button>
      <section class="profile">
        <PtAvatar :initials="initials" :url="cp?.avatarUrl ?? null" :size="56" :role="role" :admin="true" />
        <h2>{{ name }}</h2>
        <p>
          {{ roleText }}
          <span v-if="cp?.phone || cp?.phoneMasked"> · {{ cp?.phone ?? cp?.phoneMasked }}</span>
        </p>
        <button type="button" class="link" @click="viewProfile()">Xem hồ sơ</button>
      </section>

      <section v-if="related.length > 0" class="block">
        <h3>Nhắn riêng cho người liên quan</h3>
        <ul class="people">
          <li v-for="p in related" :key="p.participantId">
            <PtAvatar :initials="p.initials" :size="32" :role="p.role" :admin="true" />
            <span class="pinfo">
              <strong>{{ p.name }}</strong>
              <small>{{ p.description }}</small>
            </span>
            <button
              type="button"
              class="pt-btn pt-btn--teal-outline small"
              :aria-label="'Nhắn ' + p.name"
              :disabled="messaging !== null"
              @click="messageRelated(p)"
            >
              Nhắn
            </button>
          </li>
        </ul>
      </section>

      <section v-if="!readOnly" class="block">
        <h3>Thao tác</h3>
        <button type="button" class="pt-btn full" @click="transfer()">Chuyển cho nhân viên khác</button>
        <div v-if="confirmRestrict" class="confirm" role="alertdialog" aria-label="Xác nhận hạn chế tài khoản">
          <p>Hạn chế tài khoản {{ name }}? Người này sẽ không nhắn tin được.</p>
          <div class="row">
            <button type="button" class="pt-btn" @click="confirmRestrict = false">Hủy</button>
            <button type="button" class="pt-btn pt-btn--danger" @click="restrict()">Hạn chế</button>
          </div>
        </div>
        <button v-else type="button" class="pt-btn pt-btn--danger full" @click="confirmRestrict = true">Hạn chế tài khoản</button>
      </section>

      <section v-if="room" class="related-room">
        <h3>Phòng liên quan</h3>
        <p>{{ room.title }}</p>
        <p v-if="room.price || room.availability" class="muted">
          {{ room.price }}
          <span v-if="room.price && room.availability"> · </span>
          {{ room.availability }}
        </p>
        <template v-if="room.pageUrl">
          <p class="muted">Trang phòng trên phongtot.com:</p>
          <a class="link page-url" :href="room.pageUrl" target="_blank" rel="noopener noreferrer" :title="room.pageUrl">{{
            room.pageUrl
          }}</a>
        </template>
        <button v-if="roomAdmin" type="button" class="link" @click="openRoomAdmin(room.roomId)">Mở trong quản lý phòng</button>
      </section>
    </aside>
    <TransferDialog
      :open="transferOpen"
      :conversation-id="id"
      :current-assignee-id="conv?.assignedAdminParticipantId ?? null"
      @close="transferOpen = false"
      @transferred="onTransferred($event)"
    />
  </component>
</template>

<style scoped lang="scss" src="./admin-conversation.page.scss"></style>
