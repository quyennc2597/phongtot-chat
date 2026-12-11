<script setup lang="ts">
/**
 * KHUNG CHAT TRỰC TIẾP DÙNG CHUNG (web chat, WebView app, admin hộp thư + giám sát).
 * Sửa hành vi chat ở ĐÂY là mọi màn đều được sửa:
 *  - dựng danh sách tin (buildMessageRows), "đang nhập…", tải tin cũ, gửi lại tin lỗi;
 *  - gửi chữ (Enter gửi, Shift+Enter xuống dòng), ảnh (chọn / dán: xem trước rồi mới gửi; trong WebView chọn qua native), tệp, video;
 *  - trả lời tin (thanh "Đang trả lời", trích dẫn, bấm trích dẫn → cuộn tới tin gốc);
 *  - bấm ảnh / video → xem cỡ lớn; tải tệp (qua bridge nếu trong app); mở vị trí; chỉ đường lịch hẹn; gửi thẻ phòng.
 * Trang chỉ xử lý phần THỰC SỰ khác nhau qua emit: mở phòng / đặt cọc (app native vs Phòng Tốt for Work),
 * thao tác lịch hẹn khác "chỉ đường", ẩn / bỏ qua tin bị gắn cờ. Thông báo ngắn đi ra qua `notice`.
 * Trang gọi `openMediaByKey` / `sendImages` qua ref (defineExpose).
 */
import { computed, onBeforeUnmount, ref, shallowRef, watch } from 'vue';
import {
  BridgeFacade,
  ChatHubService,
  ChatSession,
  type ConversationListItemDto,
  ConversationRoomStore,
  ConversationStore,
  type MessageReplyDto,
  MessageStore,
  MessageType,
  TemplateStore,
  UploadLimitsStore,
  buildMessageRows,
  inject,
  parsePayload,
  replyRefOf,
  systemLinkOf,
  toReplyQuote,
} from '@phongtot/chat-core';
import {
  type AppointmentActionEvent,
  type AppointmentCardVariant,
  type ComposerTemplate,
  type ComposerVariant,
  type ImageOpenEvent,
  type MessageRow,
  type MessageView,
  PtComposer,
  PtMediaViewer,
  PtMessageList,
} from '@phongtot/chat-ui';

const MAPS = 'https://www.google.com/maps/search/?api=1&query=';

const props = withDefaults(
  defineProps<{
    conversationId: string;
    /** Hội thoại (admin lấy từ danh sách giám sát). Không truyền → lấy từ ConversationStore. */
    conversation?: ConversationListItemDto | null;
    // ---- cách hiển thị danh sách tin
    /** Hiện tên người gửi phía trên bong bóng người khác (admin, cặp chủ nhà). */
    senderNames?: boolean;
    /** Góc nhìn admin ("Bạn · Thu Hà (Phòng Tốt Hỗ trợ)"). */
    admin?: boolean;
    /** Admin giám sát chỉ đọc: bên phải là secondParty; tin bị gắn cờ có "Ẩn" / "Bỏ qua". */
    moderation?: boolean;
    /** Tin đã ẩn / bỏ qua cờ trong phiên → bỏ khung đỏ ngay, không chờ messageUpdated. */
    clearedFlags?: readonly number[];
    busyMessageId?: number | null;
    gridColumns?: number;
    withAvatars?: boolean;
    appointmentVariant?: AppointmentCardVariant;
    canRespond?: boolean;
    /** Bố cục thẻ phòng trong tin: `detail` = Figma mobile (mã phòng, trạng thái, giá); `compact` = web / admin. */
    roomCardLayout?: 'compact' | 'detail';
    // ---- ô soạn tin
    variant?: ComposerVariant;
    /** false → ẩn ô soạn tin và nút "Trả lời" (giám sát chỉ đọc, hội thoại khoá…). */
    canSend?: boolean;
    placeholder?: string;
    quickReplies?: readonly string[];
    templates?: readonly ComposerTemplate[];
    showPlus?: boolean;
    showRoomButton?: boolean;
    /** Môi giới / chủ nhà: chip "⚙ Cài đặt mẫu tin" cá nhân → `manageTemplates` (trang mở trang quản lý). */
    canManageTemplates?: boolean;
    /** Hiện lời chào của bên kia ở đầu cuộc trò chuyện (web chat / WebView). Admin: false. */
    greeting?: boolean;
  }>(),
  {
    conversation: null,
    senderNames: false,
    admin: false,
    moderation: false,
    clearedFlags: () => [],
    busyMessageId: null,
    gridColumns: 2,
    withAvatars: false,
    appointmentVariant: 'mobile',
    canRespond: false,
    roomCardLayout: 'compact',
    variant: 'web',
    canSend: true,
    placeholder: 'Nhập tin nhắn...',
    quickReplies: () => [],
    templates: () => [],
    showPlus: true,
    showRoomButton: false,
    canManageTemplates: false,
    greeting: true,
  },
);

const emit = defineEmits<{
  openRoom: [value: { roomId: string; buildingId: string | null }];
  openDeposit: [depositId: string];
  /** Thao tác lịch hẹn khác "chỉ đường" (chỉ đường đã xử lý ở đây). */
  appointmentAction: [event: AppointmentActionEvent];
  hideFlagged: [messageId: number];
  dismissFlagged: [messageId: number];
  /** Thông báo ngắn cho người dùng (lỗi tải tệp, chưa gắn phòng…) — trang hiển thị. */
  notice: [text: string];
  manageTemplates: [];
}>();

/** `listHeader`: nội dung đầu luồng tin, cuộn cùng tin nhắn (vd. thẻ phòng của hội thoại trên mobile). */
defineSlots<{ default?: () => unknown; listHeader?: () => unknown }>();

const hub = inject(ChatHubService);
const messages = inject(MessageStore);
const conversations = inject(ConversationStore);
const rooms = inject(ConversationRoomStore);
const templateStore = inject(TemplateStore);
const uploadLimits = inject(UploadLimitsStore);
// Số ảnh tối đa mỗi lần gửi: appsettings Files:MaxImagesPerPick (tải một lần, lỗi → mặc định 9).
void uploadLimits.load();
const session = inject(ChatSession);
const bridge = inject(BridgeFacade);

const nativePicker = computed(() => bridge.inWebView());

const conv = computed(() => props.conversation ?? conversations.byId(props.conversationId) ?? null);

/** Phòng của hội thoại (pfr-api trực tiếp → thẻ phòng → ngữ cảnh) — cùng nguồn với cột thông tin của trang. */
const room = computed(() => rooms.roomOf(props.conversationId, conv.value));

const hasOlder = computed(() => (messages.pageOf(props.conversationId)?.nextBefore ?? null) !== null);

/**
 * Lời chào của bên kia (ADR-0025): dòng đầu cuộc trò chuyện, KHÔNG phải tin thật (messageId 0 → không trả lời / không tính đã xem).
 * Chỉ hiện khi đã ở đầu lịch sử (không còn tin cũ hơn để tải).
 */
const greetingRow = computed<MessageRow | null>(() => {
  const id = props.conversationId;
  const g = props.greeting ? templateStore.greetingOf(id) : null;
  if (!g?.text || hasOlder.value) {
    return null;
  }
  const view: MessageView = {
    key: `greeting-${id}`,
    messageId: 0,
    kind: 'text',
    mine: false,
    senderName: `${g.senderName ?? ''} · Lời chào tự động`.replace(/^ · /, ''),
    senderRole: null,
    senderRoleLabel: '',
    senderInitials: null,
    text: g.text,
    time: '',
    state: 'sent',
    seen: false,
    images: [],
    video: null,
    file: null,
    room: null,
    appointment: null,
    deposit: null,
    location: null,
    uploadProgress: null,
    flagReason: null,
    retryKeys: [],
    messageIds: [],
    replyTo: null,
  };
  return { key: view.key, dateLabel: null, message: view };
});

const rows = computed<MessageRow[]>(() => {
  const id = props.conversationId;
  const built = buildMessageRows(messages.messagesOf(id), {
    conversation: conv.value,
    signedUrls: messages.signedUrls(),
    readStates: messages.readStates()[id],
    showSenderNames: props.senderNames,
    admin: props.admin,
    monitor: props.moderation,
    viewerParticipantId: messages.viewerId(),
  });
  const cleared = props.clearedFlags;
  const shown =
    cleared.length === 0
      ? built
      : built.map((r) => (r.message && cleared.includes(r.message.messageId) ? { ...r, message: { ...r.message, flagReason: null } } : r));
  // Tin "Khách đang xem" ghi trước khi server chụp thông tin phòng (không có `room` trong payload) → dùng phòng của hội thoại để vẫn có thẻ + ảnh.
  const ctxRoom = room.value;
  const withRoom = ctxRoom
    ? shown.map((r) =>
        r.message?.kind === 'system' && r.message.systemLink && !r.message.room
          ? { ...r, message: { ...r.message, room: { ...ctxRoom, pageUrl: r.message.systemLink } } }
          : r,
      )
    : shown;
  const greet = greetingRow.value;
  return greet ? [greet, ...withRoom] : withRoom;
});

/** "đang nhập…" (tên gọi cuối); tick mỗi giây để tự tắt khi hết hạn. */
const tick = ref(Date.now());
const typingName = computed(() => {
  void tick.value;
  const name = messages.typingIn(props.conversationId);
  return name ? (name.split(/\s+/).pop() ?? name) : null;
});

/** Tin đang được trả lời. Xoá sau lần gửi đầu tiên hoặc khi đổi hội thoại. */
const replying = shallowRef<MessageReplyDto | null>(null);
const replyQuote = computed(() => (replying.value ? toReplyQuote(replying.value) : null));
const viewer = shallowRef<{ url: string; video: boolean } | null>(null);

watch(
  () => props.conversationId,
  () => {
    replying.value = null;
    viewer.value = null;
  },
);
// Lấy phòng trực tiếp từ pfr-api khi mở hội thoại / khi hội thoại gắn phòng mới.
watch(conv, (c) => rooms.ensure(c), { immediate: true });
// Lời chào của bên kia (mỗi hội thoại tải một lần).
watch(
  () => [props.conversationId, props.greeting] as const,
  ([id, greet]) => {
    if (greet) {
      templateStore.ensureGreeting(id);
    }
  },
  { immediate: true },
);
const timer = setInterval(() => (tick.value = Date.now()), 1000);
onBeforeUnmount(() => clearInterval(timer));

// ---------------------------------------------------------------- gửi

function sendText(text: string): void {
  void messages.sendText(props.conversationId, text, takeReply());
}

/** Public: gửi ảnh từ nguồn khác (vd. kéo thả). Trả lời đang chọn gắn vào ảnh đầu. */
function sendImages(files: File[]): void {
  const max = uploadLimits.maxImagesPerPick();
  if (files.length > max) {
    emit('notice', `Mỗi lần chỉ gửi được tối đa ${max} ảnh — đã gửi ${max} ảnh đầu.`);
  }
  void messages.sendImages(props.conversationId, files.slice(0, max), takeReply());
}

function sendFiles(files: File[]): void {
  const id = props.conversationId;
  const images = files.filter((f) => f.type.startsWith('image/'));
  if (images.length > 0) {
    sendImages(images);
  }
  for (const f of files) {
    if (f.type.startsWith('video/')) {
      void messages.sendVideo(id, f);
    } else if (!f.type.startsWith('image/')) {
      void messages.sendFile(id, f);
    }
  }
}

/** Câu báo mặc định khi native kết thúc lượt chọn ảnh bằng `media:cancel` (huỷ chọn thì im lặng). */
const MEDIA_CANCEL_NOTICE: Readonly<Record<'upload_failed' | 'permission_denied' | 'unknown', string>> = {
  upload_failed: 'Tải ảnh lên thất bại. Vui lòng thử lại.',
  permission_denied: 'Ứng dụng chưa được cấp quyền truy cập ảnh / camera.',
  unknown: 'Không chọn được ảnh. Vui lòng thử lại.',
};

/** Nút ảnh / "+": trong WebView native chọn + upload rồi trả attachment; trên web trả File. */
async function requestImage(): Promise<void> {
  const id = props.conversationId;
  try {
    const result = await bridge.chooseImage(id, uploadLimits.maxImagesPerPick());
    if (result.source === 'web') {
      sendImages(result.files);
      return;
    }
    // Native báo `media:cancel`: vẫn gửi các ảnh đã upload xong trước khi lỗi.
    for (const item of result.items) {
      const type = item.kind === 'video' ? MessageType.Video : MessageType.Image;
      await messages.sendPayload(id, type, { attachmentId: item.attachmentId, key: item.key, thumbKey: item.thumbKey ?? null });
    }
    const cancel = result.cancel;
    if (cancel && cancel.reason !== 'cancelled') {
      emit('notice', cancel.message ?? MEDIA_CANCEL_NOTICE[cancel.reason]);
    }
  } catch (err: unknown) {
    console.warn('[chat] chọn ảnh lỗi', err);
  }
}

/**
 * Link trang tòa nhà khách đã xem ("Khách đang xem"): trong app (WebView) gửi `nav:building` để mở màn tòa nhà native
 * thay vì mở trang web; thiếu mã tòa nhà → màn phòng native. Web thường → mở trang phongtot.com ở tab mới.
 */
function openPage(e: { url: string; roomId: string | null; buildingId: string | null }): void {
  if (bridge.inWebView()) {
    if (e.buildingId) {
      bridge.openBuilding(e.buildingId);
      return;
    }
    if (e.roomId) {
      emit('openRoom', { roomId: e.roomId, buildingId: null });
      return;
    }
  }
  window.open(e.url, '_blank', 'noopener');
}

function sendRoomCard(): void {
  const r = room.value;
  if (r) {
    void messages.sendPayload(props.conversationId, MessageType.RoomCard, { roomId: r.roomId });
  } else {
    emit('notice', 'Cuộc trò chuyện chưa gắn với phòng nào.');
  }
}

/** Lấy và xoá trạng thái trả lời (chỉ tin gửi đầu tiên mang trích dẫn). */
function takeReply(): MessageReplyDto | null {
  const r = replying.value;
  replying.value = null;
  return r;
}

function retry(keys: string[]): void {
  for (const k of keys) {
    void messages.retry(k);
  }
}

function loadOlder(): void {
  void messages.loadOlder(props.conversationId).catch(() => undefined);
}

// ---------------------------------------------------------------- trả lời

function startReply(view: MessageView): void {
  const m = messages.messagesOf(props.conversationId).find((x) => x.clientMsgId === view.key);
  if (m && m.id > 0) {
    replying.value = replyRefOf(m);
  }
}

/**
 * Public (nút "Trả lời" trên thẻ phòng ghim): trích dẫn tin hệ thống "Khách đang xem" mới nhất (có `pageUrl`).
 * Trả false nếu hội thoại chưa có tin đó (hoặc không được gửi).
 */
function replyToPageView(): boolean {
  if (!props.canSend) {
    return false;
  }
  const msgs = messages.messagesOf(props.conversationId);
  for (let i = msgs.length - 1; i >= 0; i--) {
    const m = msgs[i];
    if (m && m.type === MessageType.System && m.id > 0 && systemLinkOf(m.payload)) {
      replying.value = replyRefOf(m);
      return true;
    }
  }
  return false;
}

// ---------------------------------------------------------------- tệp, vị trí, lịch hẹn

async function download(attachmentId: number): Promise<void> {
  try {
    const dto = await session.getDownloadUrl(attachmentId);
    const kind = dto.mime.startsWith('image/') ? 'image' : dto.mime.startsWith('video/') ? 'video' : 'document';
    await bridge.downloadFile(
      { id: String(attachmentId), url: dto.url, fileName: dto.fileName, mime: dto.mime, kind, sizeBytes: dto.sizeBytes },
      async () => (await session.getDownloadUrl(attachmentId)).url,
    );
  } catch (err: unknown) {
    console.warn('[chat] tải tệp lỗi', err);
    emit('notice', 'Không tải được tệp. Vui lòng thử lại.');
  }
}

function openLocation(messageKey: string): void {
  const m = messages.messagesOf(props.conversationId).find((x) => x.clientMsgId === messageKey);
  const p = m ? parsePayload(m.type, m.payload) : null;
  if (p?.kind === 'location') {
    window.open(`${MAPS}${p.data.lat},${p.data.lng}`, '_blank', 'noopener');
  }
}

function onAppointment(e: AppointmentActionEvent): void {
  if (e.action === 'directions') {
    const r = room.value;
    window.open(`${MAPS}${encodeURIComponent(r?.address || r?.title || '')}`, '_blank', 'noopener');
    return;
  }
  emit('appointmentAction', e);
}

// ---------------------------------------------------------------- xem ảnh / video lớn

function openImage(e: ImageOpenEvent): void {
  const msgs = messages.messagesOf(props.conversationId);
  const start = msgs.findIndex((m) => m.clientMsgId === e.messageKey);
  const target = start >= 0 ? msgs[start + e.index] : undefined;
  if (!target) {
    return;
  }
  const p = parsePayload(target.type, target.payload);
  const key = p.kind === 'attachment' ? p.data.key : null;
  const video = target.type === MessageType.Video;
  const show = (): void => {
    const url = (key ? messages.signedUrls()[key] : undefined) ?? target.localPreviewUrl;
    if (url) {
      viewer.value = { url, video };
    }
  };
  if (key && !messages.signedUrls()[key]) {
    void messages.ensureSignedUrls([key]).then(show);
  } else {
    show();
  }
}

/** Mở ảnh theo key (vd. "Ảnh và tệp đã gửi" ở cột thông tin phòng) — trang gọi qua ref. */
function openMediaByKey(key: string): void {
  const url = messages.signedUrls()[key];
  if (url) {
    viewer.value = { url, video: false };
    return;
  }
  void messages.ensureSignedUrls([key]).then(() => {
    const u = messages.signedUrls()[key];
    if (u) {
      viewer.value = { url: u, video: false };
    }
  });
}

defineExpose({ openMediaByKey, sendImages, room, replyToPageView });
</script>

<template>
  <component :is="'pt-chat-thread'" class="pt-chat-thread" :class="{ 'pt-mobile': variant === 'mobile' }">
    <PtMessageList
      class="messages"
      :rows="rows"
      :grid-columns="gridColumns"
      :with-avatars="withAvatars"
      :appointment-variant="appointmentVariant"
      :can-respond="canRespond"
      :typing-name="typingName"
      :has-older="hasOlder"
      :moderation="moderation"
      :busy-message-id="busyMessageId"
      :replyable="canSend"
      :room-card-layout="roomCardLayout"
      @load-older="loadOlder()"
      @retry="retry($event)"
      @reply="startReply($event)"
      @open-image="openImage($event)"
      @download="download($event)"
      @open-location="openLocation($event)"
      @open-room="emit('openRoom', $event)"
      @open-page="openPage($event)"
      @open-deposit="emit('openDeposit', $event)"
      @appointment-action="onAppointment($event)"
      @hide-flagged="emit('hideFlagged', $event)"
      @dismiss-flagged="emit('dismissFlagged', $event)"
    >
      <template v-if="$slots.listHeader" #ptListHeader><slot name="listHeader" /></template>
    </PtMessageList>
    <slot />
    <PtComposer
      v-if="canSend"
      :variant="variant"
      :placeholder="placeholder"
      :quick-replies="quickReplies"
      :templates="templates"
      :can-manage-templates="canManageTemplates"
      :native-picker="nativePicker"
      :show-plus="showPlus"
      :show-room-button="showRoomButton"
      :reply-to="replyQuote"
      @cancel-reply="replying = null"
      @send="sendText($event)"
      @typing="hub.typing(conversationId)"
      @pick-images="sendImages($event)"
      @pick-files="sendFiles($event)"
      @request-image="requestImage()"
      @plus="requestImage()"
      @room-card="sendRoomCard()"
      @manage-templates="emit('manageTemplates')"
    />
    <PtMediaViewer v-if="viewer" :url="viewer.url" :video="viewer.video" :back="variant === 'mobile'" @closed="viewer = null" />
  </component>
</template>

<style scoped lang="scss">
.pt-chat-thread {
  display: flex;
  flex: 1;
  flex-direction: column;
  min-width: 0;
  min-height: 0;
}

.messages {
  flex: 1;
  min-height: 0;

  /* Trang cha đổi nền danh sách tin bằng biến --chat-thread-bg. */
  background: var(--chat-thread-bg, transparent);
}
</style>
