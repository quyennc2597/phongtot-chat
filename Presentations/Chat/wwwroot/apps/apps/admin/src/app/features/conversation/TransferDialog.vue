<script setup lang="ts">
/**
 * "Chuyển cho nhân viên khác" (D-047): danh sách nhân viên hỗ trợ lấy từ chat (`GET /api/admin/staff`, admin đã từng vào chat),
 * đang trực tuyến lên trước, kèm số hội thoại đang xử lý. Bấm một người là chuyển (`POST /api/admin/conversations/{id}/assign`).
 */
import { computed, ref, shallowRef, watch } from 'vue';
import { initialsOf, inject, normalizeSearch } from '@phongtot/chat-core';
import { PtAvatar, PtModal } from '@phongtot/chat-ui';
import type { SupportStaffDto } from '../../core/admin-api.service';
import { AdminStore } from '../../core/admin.store';

const props = defineProps<{ open: boolean; conversationId: string; currentAssigneeId: number | null }>();
const emit = defineEmits<{ close: []; transferred: [name: string] }>();

const admin = inject(AdminStore);
const staff = shallowRef<readonly SupportStaffDto[]>([]);
const loading = ref(false);
const error = ref<string | null>(null);
const busyId = ref<number | null>(null);
const keyword = ref('');

async function load(): Promise<void> {
  loading.value = true;
  error.value = null;
  try {
    staff.value = await admin.staff();
  } catch {
    error.value = 'Không tải được danh sách nhân viên.';
  } finally {
    loading.value = false;
  }
}

watch(
  () => props.open,
  (open) => {
    if (open) {
      keyword.value = '';
      void load();
    }
  },
  { immediate: true },
);

const visible = computed(() => {
  const kw = normalizeSearch(keyword.value);
  return kw ? staff.value.filter((s) => normalizeSearch(s.displayName).includes(kw)) : staff.value;
});

async function pick(s: SupportStaffDto): Promise<void> {
  if (busyId.value !== null || s.participantId === props.currentAssigneeId) return;
  busyId.value = s.participantId;
  error.value = null;
  try {
    await admin.transfer(props.conversationId, s);
    emit('transferred', s.isMe ? 'bạn' : s.displayName);
  } catch {
    error.value = 'Chuyển thất bại, thử lại sau.';
  } finally {
    busyId.value = null;
  }
}
</script>

<template>
  <PtModal
    :open="open"
    title="Chuyển cho nhân viên khác"
    subtitle="Người được chọn sẽ thấy hội thoại ở mục “Của tôi”."
    width="440px"
    @close="emit('close')"
  >
    <label for="tf-search" class="pt-visually-hidden">Tìm nhân viên</label>
    <input id="tf-search" v-model="keyword" class="search" type="search" placeholder="Tìm theo tên nhân viên..." autocomplete="off" />
    <p v-if="error" class="error" role="alert">{{ error }}</p>
    <p v-if="loading" class="state">Đang tải…</p>
    <p v-else-if="visible.length === 0" class="state">Không có nhân viên phù hợp.</p>
    <ul v-else class="staff">
      <li v-for="s in visible" :key="s.participantId">
        <button
          type="button"
          class="person"
          :disabled="busyId !== null || s.participantId === currentAssigneeId"
          :aria-label="`Chuyển cho ${s.displayName}${s.isOnline ? ', đang trực tuyến' : ''}`"
          @click="pick(s)"
        >
          <PtAvatar :initials="initialsOf(s.displayName)" :url="s.avatarUrl ?? null" :size="36" :online="s.isOnline" role="support" />
          <span class="info">
            <strong>{{ s.displayName }}<span v-if="s.isMe" class="me"> (bạn)</span></strong>
            <small> {{ s.isOnline ? 'Đang trực tuyến' : 'Ngoại tuyến' }} · đang xử lý {{ s.openAssigned }} hội thoại </small>
          </span>
          <span v-if="s.participantId === currentAssigneeId" class="tag">Đang xử lý</span>
          <span v-else-if="busyId === s.participantId" class="tag">Đang chuyển…</span>
        </button>
      </li>
    </ul>
  </PtModal>
</template>

<style scoped lang="scss">
.search {
  width: 100%;
  height: 40px;
  margin-bottom: var(--pt-space-3);
  padding: 0 var(--pt-space-3);
  border: 1px solid var(--pt-border);
  border-radius: var(--pt-radius-button);
  font-size: var(--pt-fs-input);
  background: var(--pt-input);
}

.staff {
  display: flex;
  flex-direction: column;
  gap: 2px;
  max-height: 360px;
  margin: 0;
  padding: 0;
  overflow-y: auto;
  list-style: none;
}

.person {
  display: flex;
  gap: var(--pt-space-3);
  align-items: center;
  width: 100%;
  min-height: 52px;
  padding: var(--pt-space-2);
  border: 0;
  border-radius: var(--pt-radius-button);
  text-align: left;
  color: var(--pt-ink);
  background: none;
  cursor: pointer;
}

.person:hover:not(:disabled) {
  background: var(--pt-teal-25-alt);
}

.person:disabled {
  cursor: default;
  opacity: 0.6;
}

.info {
  display: flex;
  flex: 1;
  flex-direction: column;
  min-width: 0;
}

.info strong {
  font-size: var(--pt-fs-sub);
}

.info small,
.me {
  font-size: var(--pt-fs-caption);
  font-weight: normal;
  color: var(--pt-muted);
}

.tag {
  flex: none;
  padding: 2px 8px;
  border-radius: var(--pt-radius-pill);
  font-size: var(--pt-fs-time);
  font-weight: var(--pt-fw-semibold);
  color: var(--pt-teal-dark);
  background: var(--pt-teal-25);
}

.state,
.error {
  margin: var(--pt-space-3) 0;
  font-size: var(--pt-fs-sub);
  color: var(--pt-muted);
}

.error {
  color: var(--pt-danger-fg);
}
</style>
