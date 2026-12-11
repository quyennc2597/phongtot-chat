<script setup lang="ts">
/**
 * Ô soạn tin.
 * - mobile (Figma "Phòngtốt for Renter" → "Khung chat"): hàng câu hỏi nhanh, nút (+), ô nhập nền xám bo 8 có mặt cười,
 *   nút gửi (máy bay giấy teal) chỉ hiện khi đã gõ. Nút (+) đã chọn ảnh nên không có nút ảnh riêng.
 * - web (WebChat.png): icon đính kèm, icon ảnh, ô "Nhập tin nhắn, Enter để gửi", nút "Gửi".
 * - admin (AdminChat.png): hàng "Mẫu tin:" (chip viền teal), đính kèm, thẻ phòng, ô nhập, nút "Gửi".
 * Không gọi service: chọn ảnh trong WebView → phát `requestImage` (container gọi bridge); web → input file.
 */
import { computed, onBeforeUnmount, onMounted, ref, shallowRef, watch } from 'vue';
import addCircle from '../assets/renter/add-circle.svg';
import faceSmile from '../assets/renter/face-smile.svg';
import sendIcon from '../assets/renter/send.svg';
import PtIcon from '../icon/PtIcon.vue';
import type { ReplyQuoteView } from '../models/view-models';
import { type ComposerTemplate, type ComposerVariant, MAX_PASTED_IMAGES, pastedImages } from './types';

interface PastedImage {
  id: number;
  file: File;
  /** object URL để xem trước; thu hồi khi bỏ / gửi / huỷ component. */
  url: string;
}

let seq = 0;

const props = withDefaults(
  defineProps<{
    variant?: ComposerVariant;
    placeholder?: string;
    quickReplies?: readonly string[];
    templates?: readonly ComposerTemplate[];
    /** Hiện chip "⚙ Cài đặt mẫu tin" / "+ Tạo mẫu tin" (môi giới, chủ nhà) → phát `manageTemplates`. */
    canManageTemplates?: boolean;
    disabled?: boolean;
    /** true trong WebView: bấm ảnh → `requestImage` (native chọn + upload) thay vì input file. */
    nativePicker?: boolean;
    showRoomButton?: boolean;
    showPlus?: boolean;
    /** Tin đang được trả lời (hiện thanh "Đang trả lời …" phía trên ô nhập). */
    replyTo?: ReplyQuoteView | null;
  }>(),
  {
    variant: 'mobile',
    placeholder: 'Nhập tin nhắn...',
    quickReplies: () => [],
    templates: () => [],
    canManageTemplates: false,
    disabled: false,
    nativePicker: false,
    showRoomButton: false,
    showPlus: true,
    replyTo: null,
  },
);

const emit = defineEmits<{
  send: [text: string];
  manageTemplates: [];
  /** Bấm × trên thanh "Đang trả lời" hoặc Esc. */
  cancelReply: [];
  typing: [];
  pickImages: [files: File[]];
  pickFiles: [files: File[]];
  requestImage: [];
  roomCard: [];
  plus: [];
}>();

const text = ref('');
/** Ảnh dán từ clipboard: hiện xem trước, CHỈ gửi khi bấm Enter / "Gửi" (Esc hoặc × để bỏ). */
const pasted = shallowRef<readonly PastedImage[]>([]);
const canSend = computed(() => text.value.trim().length > 0 || pasted.value.length > 0);
let pasteSeq = 0;
const inputId = `pt-composer-${++seq}`;
const box = ref<HTMLTextAreaElement | null>(null);
const imageInput = ref<HTMLInputElement | null>(null);
const fileInput = ref<HTMLInputElement | null>(null);

// Bấm "Trả lời" trên một tin → đưa con trỏ vào ô nhập.
onMounted(() => {
  if (props.replyTo) box.value?.focus();
});
watch(
  () => props.replyTo,
  (r) => {
    if (r) box.value?.focus();
  },
  { flush: 'post' },
);
onBeforeUnmount(() => clearPasted());

function onInput(e: Event): void {
  const value = (e.target as HTMLTextAreaElement).value;
  text.value = value;
  if (value.length > 0) {
    emit('typing');
  }
  autoGrow();
}

/** Esc: bỏ ảnh đã dán trước; không có ảnh thì huỷ trả lời. */
function onEscape(): void {
  if (pasted.value.length > 0) {
    clearPasted();
  } else if (props.replyTo) {
    emit('cancelReply');
  }
}

/** Enter = gửi, Shift+Enter = xuống dòng (mọi giao diện). Đang gõ bộ gõ IME (isComposing) thì không gửi. */
function onEnter(e: KeyboardEvent): void {
  if (e.shiftKey || e.isComposing) {
    return;
  }
  e.preventDefault();
  submit();
}

function submit(): void {
  if (props.disabled) {
    return;
  }
  const value = text.value.trim();
  const images = pasted.value.map((p) => p.file);
  if (!value && images.length === 0) {
    return;
  }
  // Chữ trước, ảnh sau: khi đang trả lời, trích dẫn gắn vào tin chữ (trang cha xoá trạng thái trả lời sau lần gửi đầu).
  if (value) {
    emit('send', value);
  }
  if (images.length > 0) {
    emit('pickImages', images);
    clearPasted();
  }
  text.value = '';
  if (box.value) {
    box.value.value = '';
  }
  autoGrow();
}

function removePasted(id: number): void {
  const item = pasted.value.find((p) => p.id === id);
  if (item) {
    URL.revokeObjectURL(item.url);
    pasted.value = pasted.value.filter((p) => p.id !== id);
  }
  box.value?.focus();
}

function clearPasted(): void {
  for (const p of pasted.value) {
    URL.revokeObjectURL(p.url);
  }
  if (pasted.value.length > 0) {
    pasted.value = [];
  }
}

function useTemplate(t: ComposerTemplate): void {
  text.value = t.body;
  const el = box.value;
  if (el) {
    el.value = t.body;
    el.focus();
  }
  autoGrow();
}

function pickImage(): void {
  if (props.nativePicker) {
    emit('requestImage');
  } else {
    imageInput.value?.click();
  }
}

/**
 * Dán ảnh từ clipboard (Ctrl+V / Cmd+V, ảnh chụp màn hình, "Copy image" trên trình duyệt) → thêm vào khung
 * xem trước, KHÔNG gửi ngay. Tối đa {@link MAX_PASTED_IMAGES} ảnh. Clipboard chỉ có chữ → dán bình thường.
 */
function onPaste(event: ClipboardEvent): void {
  if (props.disabled) {
    return;
  }
  const images = pastedImages(event.clipboardData);
  if (images.length === 0) {
    return;
  }
  event.preventDefault();
  const room = MAX_PASTED_IMAGES - pasted.value.length;
  const added = images.slice(0, Math.max(room, 0)).map((file) => ({ id: ++pasteSeq, file, url: URL.createObjectURL(file) }));
  pasted.value = [...pasted.value, ...added];
}

function onFiles(e: Event, kind: 'image' | 'file'): void {
  const el = e.target as HTMLInputElement;
  const files = el.files ? Array.from(el.files) : [];
  el.value = '';
  if (files.length === 0) {
    return;
  }
  if (kind === 'image') {
    emit('pickImages', files);
  } else {
    emit('pickFiles', files);
  }
}

function autoGrow(): void {
  const el = box.value;
  if (!el) {
    return;
  }
  el.style.height = 'auto';
  el.style.height = `${Math.min(el.scrollHeight, 120)}px`;
}
</script>

<template>
  <component :is="'pt-composer'">
    <div v-if="quickReplies.length > 0" class="chips" role="group" aria-label="Câu hỏi nhanh">
      <button v-for="q in quickReplies" :key="q" type="button" class="chip" :disabled="disabled" @click="emit('send', q)">{{ q }}</button>
    </div>
    <div v-if="templates.length > 0 || canManageTemplates" class="chips templates" role="group" aria-label="Mẫu tin">
      <span class="tpl-label">Mẫu tin:</span>
      <!-- Nút cài đặt đứng đầu để luôn thấy, dù có nhiều mẫu -->
      <button v-if="canManageTemplates" type="button" class="chip manage" @click="emit('manageTemplates')">
        {{ templates.length > 0 ? '⚙ Cài đặt mẫu tin' : '+ Tạo mẫu tin' }}
      </button>
      <button
        v-for="t in templates"
        :key="t.id"
        type="button"
        class="chip teal"
        :disabled="disabled"
        :title="t.label"
        @click="useTemplate(t)"
      >
        {{ t.label }}
      </button>
    </div>
    <div v-if="replyTo" class="replying" role="status">
      <PtIcon name="reply" :size="16" />
      <div class="r-body">
        <span class="r-title"
          >Đang trả lời <b>{{ replyTo.senderName }}</b></span
        >
        <span class="r-text">{{ replyTo.preview }}</span>
      </div>
      <button type="button" class="r-close" aria-label="Huỷ trả lời" @click="emit('cancelReply')">
        <PtIcon name="close" :size="16" />
      </button>
    </div>
    <div v-if="pasted.length > 0" class="preview">
      <ul class="thumbs" aria-label="Ảnh đã dán, chưa gửi">
        <li v-for="(p, i) in pasted" :key="p.id" class="thumb">
          <img :src="p.url" :alt="'Ảnh dán ' + (i + 1)" />
          <button type="button" class="remove" :aria-label="'Bỏ ảnh ' + (i + 1)" @click="removePasted(p.id)">
            <PtIcon name="close" :size="14" />
          </button>
        </li>
      </ul>
      <p class="hint">Enter hoặc "Gửi" để gửi {{ pasted.length }} ảnh · Esc để bỏ</p>
    </div>
    <div class="bar" :class="variant">
      <button
        v-if="variant === 'mobile' && showPlus"
        type="button"
        class="icon"
        aria-label="Thêm"
        :disabled="disabled"
        @click="emit('plus')"
      >
        <img :src="addCircle" alt="" width="24" height="24" />
      </button>
      <button
        v-if="variant !== 'mobile'"
        type="button"
        class="icon"
        aria-label="Đính kèm tệp"
        :disabled="disabled"
        @click="fileInput?.click()"
      >
        <PtIcon name="paperclip" :size="20" />
      </button>
      <button
        v-if="variant !== 'admin' && !(variant === 'mobile' && showPlus)"
        type="button"
        class="icon"
        aria-label="Gửi ảnh"
        :disabled="disabled"
        @click="pickImage"
      >
        <PtIcon name="image" :size="22" />
      </button>
      <button v-if="showRoomButton" type="button" class="icon" aria-label="Gửi thẻ phòng" :disabled="disabled" @click="emit('roomCard')">
        <PtIcon name="home" :size="20" />
      </button>
      <label class="pt-visually-hidden" :for="inputId">Nội dung tin nhắn</label>
      <div class="field">
        <textarea
          :id="inputId"
          ref="box"
          rows="1"
          :placeholder="placeholder"
          :value="text"
          :disabled="disabled"
          maxlength="4000"
          @input="onInput"
          @keydown.enter.exact="onEnter"
          @keydown.esc="onEscape"
          @paste="onPaste"
        ></textarea>
        <!-- Mobile: mặt cười trong ô nhập (Figma) — bấm để mở bàn phím, chọn emoji từ bàn phím máy -->
        <button
          v-if="variant === 'mobile'"
          type="button"
          class="smile"
          aria-label="Biểu tượng cảm xúc"
          :disabled="disabled"
          @click="box?.focus()"
        >
          <img :src="faceSmile" alt="" width="22" height="22" />
        </button>
      </div>
      <button
        v-if="variant === 'mobile'"
        v-show="canSend"
        type="button"
        class="send-icon"
        aria-label="Gửi"
        :disabled="disabled"
        @click="submit"
      >
        <img :src="sendIcon" alt="" width="24" height="24" />
      </button>
      <button v-else type="button" class="send" :disabled="disabled || !canSend" @click="submit">Gửi</button>
    </div>
    <input
      ref="imageInput"
      type="file"
      class="pt-visually-hidden"
      tabindex="-1"
      aria-hidden="true"
      accept="image/jpeg,image/png,image/webp,image/heic"
      multiple
      @change="onFiles($event, 'image')"
    />
    <input
      ref="fileInput"
      type="file"
      class="pt-visually-hidden"
      tabindex="-1"
      aria-hidden="true"
      accept="application/pdf,video/mp4,video/quicktime,image/*"
      @change="onFiles($event, 'file')"
    />
  </component>
</template>

<style scoped lang="scss">
pt-composer {
  display: block;
  padding: var(--pt-space-2) var(--pt-space-4) var(--pt-space-3);
  background: var(--pt-surface);
  border-top: 1px solid var(--pt-border);
}

.chips {
  display: flex;
  gap: var(--pt-space-2);
  align-items: center;
  padding-bottom: var(--pt-space-2);
  overflow-x: auto;
  scrollbar-width: none;
}

.chip {
  flex: none;
  height: var(--pt-quick-chip-height);
  padding: 0 var(--pt-space-3);
  border: 1px solid var(--pt-border);
  border-radius: var(--pt-radius-chip);
  font-size: var(--pt-fs-sub);
  white-space: nowrap;
  color: var(--pt-ink);
  background: var(--pt-surface);
}

/* Mẫu tin: xuống dòng + cuộn dọc có thanh cuộn (cuộn ngang ẩn thanh thì chuột máy tính không kéo được). */
.chips.templates {
  flex-wrap: wrap;
  max-height: calc(var(--pt-quick-chip-height) * 2 + var(--pt-space-2) * 2);
  overflow: hidden auto;
  scrollbar-width: thin;
}

.chips.templates .chip.teal {
  max-width: 240px;
  overflow: hidden;
  text-overflow: ellipsis;
}

.chip.teal {
  border-color: var(--pt-teal);
  color: var(--pt-teal-dark);
}

.chip.manage {
  border-style: dashed;
  color: var(--pt-muted);
}

.tpl-label {
  flex: none;
  font-size: var(--pt-fs-caption);
  color: var(--pt-muted);
}

.replying {
  display: flex;
  gap: var(--pt-space-2);
  align-items: center;
  margin-bottom: var(--pt-space-2);
  padding: 6px 6px 6px 10px;
  border-left: 3px solid var(--pt-teal);
  border-radius: 8px;
  color: var(--pt-muted-2);
  background: var(--pt-input);
}

.r-body {
  display: flex;
  flex: 1;
  flex-direction: column;
  min-width: 0;
  font-size: var(--pt-fs-caption);
  line-height: 1.4;
}

.r-title {
  color: var(--pt-ink);
}

.r-text {
  overflow: hidden;
  text-overflow: ellipsis;
  white-space: nowrap;
  color: var(--pt-muted);
}

.r-close {
  display: inline-flex;
  flex: none;
  align-items: center;
  justify-content: center;
  width: 32px;
  height: 32px;
  padding: 0;
  border: 0;
  border-radius: 50%;
  color: var(--pt-muted-2);
  background: none;
}

.preview {
  padding-bottom: var(--pt-space-2);
}

.thumbs {
  display: flex;
  gap: var(--pt-space-2);
  margin: 0;
  padding: 0;
  overflow-x: auto;
  list-style: none;
}

.thumb {
  position: relative;
  flex: none;
  width: 88px;
  height: 88px;
}

.thumb img {
  display: block;
  width: 100%;
  height: 100%;
  border: 1px solid var(--pt-border);
  border-radius: var(--pt-radius-input);
  object-fit: cover;
  background: var(--pt-input);
}

.remove {
  position: absolute;
  top: 4px;
  right: 4px;
  display: inline-flex;
  align-items: center;
  justify-content: center;
  width: 24px;
  height: 24px;
  padding: 0;
  border: 0;
  border-radius: 50%;
  color: var(--pt-on-accent);
  background: var(--pt-overlay-play);
}

.hint {
  margin: var(--pt-space-1) 0 0;
  font-size: var(--pt-fs-caption);
  color: var(--pt-muted);
}

.bar {
  display: flex;
  gap: var(--pt-space-2);
  align-items: center;
}

.icon {
  display: inline-flex;
  flex: none;
  align-items: center;
  justify-content: center;
  width: var(--pt-touch);
  height: var(--pt-touch);
  border: 0;
  border-radius: 50%;
  color: var(--pt-muted-2);
  background: none;
}

.field {
  display: contents;
}

textarea {
  flex: 1;
  min-width: 0;
  min-height: var(--pt-touch);
  max-height: 120px;
  padding: 11px var(--pt-space-4);
  border: 0;
  border-radius: var(--pt-radius-pill);
  font-size: var(--pt-fs-input);
  line-height: 1.5;
  resize: none;
  color: var(--pt-ink);
  background: var(--pt-input);
}

.web textarea,
.admin textarea {
  border-radius: var(--pt-radius-input);
}

textarea::placeholder {
  color: var(--pt-muted);
}

/* ---- mobile (Figma "Khung chat": nền trắng, bóng phía trên, (+) · ô nhập #F8F7F6 bo 8 · gửi) ---- */
pt-composer:has(> .bar.mobile) {
  padding: var(--pt-space-3) var(--pt-space-4) calc(env(safe-area-inset-bottom, 0px) + var(--pt-space-3));
  border-top: 0;
  box-shadow: var(--pt-m-shadow-composer);
}

.bar.mobile {
  gap: 0;
}

.bar.mobile .icon {
  width: 40px;
  height: 40px;
}

.bar.mobile .field {
  display: flex;
  flex: 1;
  gap: var(--pt-space-2);
  align-items: center;
  min-width: 0;
  padding: var(--pt-space-2) var(--pt-space-3);
  border-radius: var(--pt-space-2);
  background: var(--pt-m-bg);
}

.bar.mobile textarea {
  min-height: 16px;
  padding: 0;
  border-radius: 0;
  line-height: 16px;
  color: var(--pt-m-text);
  caret-color: var(--pt-m-primary);
  background: transparent;
}

.bar.mobile textarea::placeholder {
  color: var(--pt-m-text-extra);
}

.smile {
  display: inline-flex;
  flex: none;
  align-items: center;
  justify-content: center;
  width: 24px;
  height: 24px;
  padding: 0;
  border: 0;
  background: none;
}

.send-icon {
  display: inline-flex;
  flex: none;
  align-items: center;
  justify-content: center;
  width: 40px;
  height: 40px;
  padding: 0;
  border: 0;
  background: none;
}

.send {
  flex: none;
  min-width: 60px;
  height: var(--pt-touch);
  padding: 0 var(--pt-space-4);
  border: 0;
  border-radius: var(--pt-radius-button-lg);
  font-weight: var(--pt-fw-bold);
  color: var(--pt-on-accent);
  background: var(--pt-teal);
}

button[disabled] {
  cursor: not-allowed;
  opacity: 0.6;
}
</style>
