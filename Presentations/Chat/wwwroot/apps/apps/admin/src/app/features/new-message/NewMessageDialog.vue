<script setup lang="ts">
/**
 * Modal "Nhắn tin mới" (AdminNewMessage.png): 640px trên nền tối 45%.
 * 1. Gửi tới (radiogroup 3 thẻ) · 2. Chọn người nhận (chỉ 1) · 3. Gắn với phòng (không bắt buộc) · 4. Nội dung (mẫu + textarea).
 * Footer: "Gửi tới: Tên (Loại)", Hủy, "Bắt đầu trò chuyện" → POST /api/admin/conversations.
 */
import { computed, onBeforeUnmount, ref, shallowRef, watch } from 'vue';
import { AppType, ContextType, type ParticipantDto, initialsOf, inject, roleKind } from '@phongtot/chat-core';
import { vFocusTrap } from '@phongtot/chat-feature';
import { PtAvatar, PtIcon } from '@phongtot/chat-ui';
import { AdminStore, type RoomOption } from '../../core/admin.store';
import { withoutHiddenRoles } from '../../core/admin-features';

type TargetType = typeof AppType.Customer | typeof AppType.Broker | typeof AppType.Host;

interface TargetOption {
  value: TargetType;
  title: string;
  sub: string;
  placeholder: string;
  typeLabel: string;
}

interface TemplateChip {
  key: string;
  label: string;
  body: string;
}

/** Mẫu tin mặc định theo loại người nhận (dùng khi chưa cấu hình mẫu ở /templates). */
const DEFAULT_TEMPLATES: Readonly<Record<TargetType, readonly TemplateChip[]>> = {
  [AppType.Customer]: [
    {
      key: 'c1',
      label: 'Hướng dẫn đặt cọc',
      body: 'Chào {ten}, em là nhân viên Phòng Tốt Hỗ trợ. Anh/chị vui lòng đặt cọc qua app Phòng Tốt để được bảo vệ quyền lợi nhé.',
    },
    { key: 'c2', label: 'Ưu đãi tải app', body: 'Chào {ten}, Phòng Tốt gửi anh/chị mã ưu đãi khi đặt phòng qua app.' },
  ],
  [AppType.Broker]: [
    {
      key: 'b1',
      label: 'Nhắc quy định',
      body: 'Chào {ten}, Phòng Tốt nhắc anh/chị hướng dẫn khách đặt cọc qua app, không nhận cọc trực tiếp.',
    },
    { key: 'b2', label: 'Xác minh hồ sơ', body: 'Chào {ten}, Phòng Tốt cần anh/chị bổ sung hồ sơ môi giới để hoàn tất xác minh.' },
  ],
  [AppType.Host]: [
    {
      key: 'h1',
      label: 'Nhắc đặt cọc qua app',
      body: 'Chào {ten}, em là nhân viên Phòng Tốt Hỗ trợ. Hệ thống ghi nhận khách đề nghị chuyển cọc trực tiếp cho chị...',
    },
    { key: 'h2', label: 'Xác minh giấy tờ', body: 'Chào {ten}, Phòng Tốt cần chị bổ sung giấy tờ sở hữu để xác minh tòa nhà.' },
    {
      key: 'h3',
      label: 'Cập nhật chính sách',
      body: 'Chào {ten}, Phòng Tốt cập nhật chính sách mới dành cho chủ nhà, chị xem giúp em nhé.',
    },
  ],
};

const emit = defineEmits<{ closed: []; created: [conversationId: string] }>();

const admin = inject(AdminStore);
let searchTimer: ReturnType<typeof setTimeout> | null = null;
let searchSeq = 0;

const targets: readonly TargetOption[] = withoutHiddenRoles<TargetOption>(
  [
    {
      value: AppType.Customer,
      title: 'Khách hàng',
      sub: 'App Phòng tốt',
      placeholder: 'Tìm khách hàng theo tên, SĐT...',
      typeLabel: 'Khách hàng',
    },
    {
      value: AppType.Broker,
      title: 'Môi giới',
      sub: 'Phòng tốt for Pro',
      placeholder: 'Tìm môi giới theo tên, SĐT...',
      typeLabel: 'Môi giới',
    },
    {
      value: AppType.Host,
      title: 'Chủ nhà',
      sub: 'Phòng tốt for Host',
      placeholder: 'Tìm chủ nhà theo tên, tòa nhà...',
      typeLabel: 'Chủ nhà',
    },
  ],
  (t) => t.value,
);

const target = ref<TargetType>(AppType.Host);
const query = ref('');
const results = shallowRef<readonly ParticipantDto[]>([]);
const searching = ref(false);
const selected = shallowRef<ParticipantDto | null>(null);
const rooms = shallowRef<readonly RoomOption[]>([]);
/** Mã phòng nhập tay (khi phòng không có trong danh sách). */
const manualRoom = ref('');
const roomId = ref('');
const content = ref('');
const submitting = ref(false);
const error = ref<string | null>(null);

const targetOption = computed(() => targets.find((t) => t.value === target.value) ?? targets[0]);
const templates = computed<readonly TemplateChip[]>(() => {
  const configured = admin.templatesFor(target.value);
  return configured.length > 0
    ? configured.map((t) => ({ key: String(t.id), label: t.title, body: t.body }))
    : DEFAULT_TEMPLATES[target.value];
});
const canSubmit = computed(() => selected.value !== null && content.value.trim().length > 0 && !submitting.value);
/** Phòng gắn với hội thoại: mã nhập tay ưu tiên hơn lựa chọn trong danh sách. */
const effectiveRoomId = computed(() => manualRoom.value.trim() || roomId.value);

// Đổi loại người nhận → tìm lại, bỏ chọn.
watch(
  target,
  (t) => {
    selected.value = null;
    rooms.value = [];
    roomId.value = '';
    manualRoom.value = '';
    search(t, query.value);
  },
  { immediate: true },
);
onBeforeUnmount(() => {
  if (searchTimer) clearTimeout(searchTimer);
});

function setTarget(t: TargetType): void {
  target.value = t;
}

/** Bàn phím cho radiogroup: mũi tên trái/phải chuyển thẻ. */
function onTargetKey(event: KeyboardEvent, index: number): void {
  const delta = event.key === 'ArrowRight' || event.key === 'ArrowDown' ? 1 : event.key === 'ArrowLeft' || event.key === 'ArrowUp' ? -1 : 0;
  if (delta === 0) return;
  event.preventDefault();
  const next = targets[(index + delta + targets.length) % targets.length];
  if (next) target.value = next.value;
}

function onQuery(value: string): void {
  query.value = value;
  if (searchTimer) clearTimeout(searchTimer);
  searchTimer = setTimeout(() => search(target.value, value), 300);
}

function pick(p: ParticipantDto): void {
  selected.value = p;
  const list = admin.knownRoomsOf(p);
  rooms.value = list;
  manualRoom.value = '';
  roomId.value = list[0]?.roomId ?? '';
}

function useTemplate(t: TemplateChip): void {
  const name = selected.value?.displayName.split(/\s+/).pop() ?? '';
  content.value = t.body.replace('{ten}', name ? `${honorific()} ${name}` : 'anh/chị');
}

function initials(p: ParticipantDto): string {
  return initialsOf(p.displayName, p.appTypeId);
}

function roleOf(p: ParticipantDto): ReturnType<typeof roleKind> {
  return roleKind(p.appTypeId);
}

async function submit(): Promise<void> {
  const p = selected.value;
  if (!p || !canSubmit.value) return;
  submitting.value = true;
  error.value = null;
  try {
    const conv = await admin.startConversation({
      targetParticipantId: p.participantId ?? null,
      targetUserId: p.userId,
      targetAppTypeId: p.appTypeId,
      contextTypeId: effectiveRoomId.value ? ContextType.Room : ContextType.None,
      contextId: effectiveRoomId.value || null,
      firstMessage: content.value.trim(),
    });
    emit('created', conv.id);
  } catch (err: unknown) {
    console.warn('[admin] nhắn tin mới lỗi', err);
    error.value = 'Không bắt đầu được cuộc trò chuyện. Vui lòng thử lại.';
  } finally {
    submitting.value = false;
  }
}

function honorific(): string {
  return target.value === AppType.Host ? 'chị' : 'anh/chị';
}

function search(appType: TargetType, q: string): void {
  const seq = ++searchSeq;
  searching.value = true;
  admin
    .searchParticipants(appType, q.trim())
    .then((list) => {
      if (seq === searchSeq) results.value = list.slice(0, 20);
    })
    .catch(() => {
      if (seq === searchSeq) results.value = [];
    })
    .finally(() => {
      if (seq === searchSeq) searching.value = false;
    });
}
</script>

<template>
  <component :is="'pt-new-message-dialog'">
    <button type="button" class="backdrop" tabindex="-1" aria-label="Đóng" @click="emit('closed')"></button>
    <div
      v-focus-trap
      class="modal"
      role="dialog"
      aria-modal="true"
      aria-labelledby="nm-title"
      aria-describedby="nm-sub"
      @keydown.esc="emit('closed')"
    >
      <header class="head">
        <div>
          <h2 id="nm-title">Nhắn tin mới</h2>
          <p id="nm-sub">Nhắn riêng 1-1 với tư cách Phòng Tốt Hỗ trợ</p>
        </div>
        <button type="button" class="close" aria-label="Đóng" @click="emit('closed')">
          <PtIcon name="close" :size="20" />
        </button>
      </header>

      <div class="body">
        <h3 id="nm-step1" class="step">1. Gửi tới</h3>
        <div class="targets" role="radiogroup" aria-labelledby="nm-step1">
          <button
            v-for="(t, i) in targets"
            :key="t.value"
            type="button"
            role="radio"
            class="target"
            :class="{ active: target === t.value }"
            :aria-checked="target === t.value"
            :tabindex="target === t.value ? 0 : -1"
            @click="setTarget(t.value)"
            @keydown="onTargetKey($event, i)"
          >
            <strong>{{ t.title }}</strong>
            <span>{{ t.sub }}</span>
          </button>
        </div>

        <h3 id="nm-step2" class="step">2. Chọn người nhận</h3>
        <div class="search">
          <PtIcon name="search" :size="16" />
          <label for="nm-search" class="pt-visually-hidden">Tìm người nhận</label>
          <input
            id="nm-search"
            type="search"
            autocomplete="off"
            :placeholder="targetOption?.placeholder ?? ''"
            :value="query"
            @input="onQuery(($event.target as HTMLInputElement).value)"
          />
        </div>
        <ul class="people" role="radiogroup" aria-labelledby="nm-step2" :aria-busy="searching">
          <li v-for="p in results" :key="p.userId">
            <button
              type="button"
              role="radio"
              class="person"
              :class="{ active: selected?.userId === p.userId }"
              :aria-checked="selected?.userId === p.userId"
              @click="pick(p)"
            >
              <span class="radio-dot" aria-hidden="true"></span>
              <PtAvatar :initials="initials(p)" :url="p.avatarUrl ?? null" :size="36" :role="roleOf(p)" :admin="true" />
              <span class="pinfo">
                <strong>{{ p.displayName }}</strong>
                <small v-if="p.description">{{ p.description }}</small>
              </span>
              <span v-if="p.phone || p.phoneMasked" class="phone">{{ p.phone ?? p.phoneMasked }}</span>
            </button>
          </li>
          <li v-if="results.length === 0" class="empty">{{ searching ? 'Đang tìm…' : 'Không tìm thấy người phù hợp.' }}</li>
        </ul>

        <h3 class="step"><label for="nm-room">3. Gắn với phòng</label> <span class="opt">(không bắt buộc)</span></h3>
        <div class="select">
          <PtIcon name="home" :size="16" />
          <select id="nm-room" v-model="roomId" :disabled="rooms.length === 0">
            <option value="">
              {{ rooms.length === 0 ? 'Chưa có phòng đã trao đổi' : '— Không gắn phòng —' }}
            </option>
            <option v-for="r in rooms" :key="r.roomId" :value="r.roomId">{{ r.title }}</option>
          </select>
          <PtIcon name="chevron-down" :size="16" />
        </div>
        <label class="manual" for="nm-room-code">
          Hoặc nhập mã phòng
          <input id="nm-room-code" v-model="manualRoom" type="text" maxlength="64" placeholder="Mã phòng, vd 402" />
        </label>

        <div class="step row">
          <h3 id="nm-step4"><label for="nm-content">4. Nội dung</label></h3>
          <div class="tpls" role="group" aria-label="Mẫu tin">
            <button v-for="t in templates" :key="t.key" type="button" class="tpl" @click="useTemplate(t)">{{ t.label }}</button>
          </div>
        </div>
        <textarea id="nm-content" v-model="content" rows="3" maxlength="4000" placeholder="Nhập nội dung tin nhắn đầu tiên..."></textarea>
        <p v-if="error" class="error" role="alert">{{ error }}</p>
      </div>

      <footer class="foot">
        <p class="to">
          Gửi tới:
          <strong v-if="selected">{{ selected.displayName }} ({{ targetOption?.typeLabel }})</strong>
          <span v-else>chưa chọn</span>
        </p>
        <button type="button" class="pt-btn" @click="emit('closed')">Hủy</button>
        <button type="button" class="pt-btn pt-btn--primary" :disabled="!canSubmit" @click="submit()">
          {{ submitting ? 'Đang gửi…' : 'Bắt đầu trò chuyện' }}
        </button>
      </footer>
    </div>
  </component>
</template>

<style scoped lang="scss" src="./new-message.dialog.scss"></style>
