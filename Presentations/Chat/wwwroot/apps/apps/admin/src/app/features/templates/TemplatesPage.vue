<script setup lang="ts">
/**
 * Trang "Mẫu tin" (admin) — ADR-0025: 3 tab, mỗi tab là một bảng; Thêm / Sửa / Xoá qua hộp thoại:
 * mẫu tin admin · câu hỏi gợi ý cho khách / môi giới / chủ nhà · lời chào mặc định (Phòng Tốt Hỗ trợ, môi giới, chủ nhà).
 */
import { computed, onBeforeUnmount, ref, shallowRef } from 'vue';
import { AppType, type MessageTemplateDto, TemplateKind, inject, roleLabel } from '@phongtot/chat-core';
import { PtIcon, PtModal } from '@phongtot/chat-ui';
import { AdminStore } from '../../core/admin.store';
import { withoutHiddenRoles } from '../../core/admin-features';

interface TabDef {
  kind: TemplateKind;
  label: string;
  intro: string;
  /** Câu hỏi gợi ý / lời chào: chỉ một ô nội dung (tên = nội dung rút gọn). */
  bodyOnly: boolean;
  /** Tiêu đề cột nội dung trong bảng. */
  bodyColumn: string;
  bodyLabel: string;
  bodyMax: number;
  targetLabel: string;
  targets: readonly { value: AppType | null; label: string }[];
}

const TABS: readonly TabDef[] = [
  {
    kind: TemplateKind.AdminReply,
    label: 'Mẫu tin admin',
    intro: 'Mẫu tin dùng khi nhắn với tư cách Phòng Tốt Hỗ trợ — hiện ở hàng "Mẫu tin:" của ô soạn tin admin, lọc theo người nhận.',
    bodyOnly: false,
    bodyColumn: 'Nội dung',
    bodyLabel: 'Nội dung',
    bodyMax: 2000,
    targetLabel: 'Dành cho người nhận',
    targets: [
      { value: null, label: 'Mọi người nhận' },
      { value: AppType.Customer, label: 'Khách hàng' },
      { value: AppType.Broker, label: 'Môi giới' },
      { value: AppType.Host, label: 'Chủ nhà' },
    ],
  },
  {
    kind: TemplateKind.QuickQuestion,
    label: 'Câu hỏi gợi ý',
    intro: 'Danh sách câu trả lời / câu hỏi mặc định hiện thành chip trên ô soạn tin của người dùng — bấm là gửi ngay.',
    bodyOnly: true,
    bodyColumn: 'Câu hỏi',
    bodyLabel: 'Câu hỏi (tối đa 150 ký tự)',
    bodyMax: 150,
    targetLabel: 'Hiện cho',
    targets: [
      { value: AppType.Customer, label: 'Khách hàng' },
      { value: AppType.Broker, label: 'Môi giới' },
      { value: AppType.Host, label: 'Chủ nhà' },
      { value: null, label: 'Mọi người dùng' },
    ],
  },
  {
    kind: TemplateKind.Greeting,
    label: 'Lời chào',
    intro:
      'Lời chào mở đầu hiện ở đầu cuộc trò chuyện khi khách mở chat (không lưu thành tin). Viết {ten} để chèn tên người mở chat. ' +
      'Môi giới / chủ nhà có thể đặt lời chào riêng (ưu tiên hơn lời chào mặc định ở đây).',
    bodyOnly: true,
    bodyColumn: 'Lời chào',
    bodyLabel: 'Lời chào (tối đa 500 ký tự)',
    bodyMax: 500,
    targetLabel: 'Lời chào của',
    targets: [
      { value: AppType.Admin, label: 'Phòng Tốt Hỗ trợ' },
      { value: AppType.Broker, label: 'Môi giới (mặc định)' },
      { value: AppType.Host, label: 'Chủ nhà (mặc định)' },
    ],
  },
];

const admin = inject(AdminStore);

const tabs = TABS;
const tab = shallowRef<TabDef>(TABS[0] as TabDef);
/** Lựa chọn trong hộp thoại (D-045: ẩn "Môi giới"); bảng vẫn hiện đúng nhãn mẫu cũ của môi giới. */
const targetOptions = computed(() => withoutHiddenRoles(tab.value.targets, (o) => o.value));

const items = computed(() =>
  admin
    .templates()
    .filter((t) => (t.typeId ?? TemplateKind.AdminReply) === tab.value.kind)
    .sort((a, b) => a.sortOrder - b.sortOrder),
);

// Hộp thoại thêm / sửa.
const formOpen = ref(false);
const editingId = ref<number | null>(null);
const title = ref('');
const body = ref('');
const target = ref<AppType | null>(null);
const active = ref(true);
const formError = ref<string | null>(null);
const busy = ref(false);
const canSave = computed(() => body.value.trim().length > 0 && (tab.value.bodyOnly || title.value.trim().length > 0));

// Hộp thoại xác nhận xoá.
const deleting = ref<MessageTemplateDto | null>(null);

const message = ref<string | null>(null);
let messageTimer: ReturnType<typeof setTimeout> | undefined;
onBeforeUnmount(() => clearTimeout(messageTimer));

function countOf(kind: TemplateKind): number {
  return admin.templates().filter((t) => (t.typeId ?? TemplateKind.AdminReply) === kind).length;
}

function selectTab(t: TabDef): void {
  tab.value = t;
  formOpen.value = false;
  deleting.value = null;
}

function targetText(t: MessageTemplateDto): string {
  const o = tab.value.targets.find((x) => x.value === (t.targetAppTypeId ?? null));
  return o?.label ?? (t.targetAppTypeId ? roleLabel(t.targetAppTypeId, true) : 'Mọi người');
}

/** Tên hiện trong nút / hộp xác nhận: mẫu tin admin dùng tên mẫu, còn lại dùng nội dung. */
function nameOf(t: MessageTemplateDto): string {
  return tab.value.bodyOnly ? t.body : t.title;
}

function parseTarget(value: string): AppType | null {
  const n = Number(value);
  return value !== '' && (n === AppType.Customer || n === AppType.Broker || n === AppType.Host || n === AppType.Admin) ? n : null;
}

function openCreate(): void {
  editingId.value = null;
  title.value = '';
  body.value = '';
  target.value = targetOptions.value[0]?.value ?? null;
  active.value = true;
  formError.value = null;
  formOpen.value = true;
}

function openEdit(t: MessageTemplateDto): void {
  editingId.value = t.id;
  title.value = t.title;
  body.value = t.body;
  target.value = t.targetAppTypeId ?? null;
  active.value = t.isActive;
  formError.value = null;
  formOpen.value = true;
}

function flash(text: string): void {
  message.value = text;
  clearTimeout(messageTimer);
  messageTimer = setTimeout(() => (message.value = null), 3000);
}

async function save(): Promise<void> {
  if (!canSave.value || busy.value) return;
  const def = tab.value;
  const id = editingId.value;
  const existing = id === null ? undefined : items.value.find((t) => t.id === id);
  const text = body.value.trim();
  // Câu hỏi gợi ý / lời chào: tên = nội dung rút gọn (tên chỉ để hiện trong danh sách).
  const name = def.bodyOnly ? (text.length > 60 ? `${text.slice(0, 57)}…` : text) : title.value.trim();
  busy.value = true;
  formError.value = null;
  try {
    await admin.saveTemplate(id, {
      title: name,
      body: text,
      targetAppTypeId: target.value,
      isActive: active.value,
      sortOrder: existing?.sortOrder ?? items.value.length + 1,
      typeId: def.kind,
    });
    formOpen.value = false;
    flash('Đã lưu.');
  } catch {
    formError.value = 'Lưu thất bại. Kiểm tra nội dung và thử lại.';
  } finally {
    busy.value = false;
  }
}

async function confirmDelete(): Promise<void> {
  const t = deleting.value;
  if (!t || busy.value) return;
  busy.value = true;
  try {
    await admin.deleteTemplate(t.id);
    flash('Đã xoá.');
  } catch {
    flash('Xoá thất bại. Vui lòng thử lại.');
  } finally {
    deleting.value = null;
    busy.value = false;
  }
}
</script>

<template>
  <component :is="'pt-templates-page'">
    <div class="page">
      <h1>Mẫu tin nhắn</h1>
      <div class="tabs" role="tablist" aria-label="Loại mẫu tin">
        <button
          v-for="t in tabs"
          :key="t.kind"
          type="button"
          role="tab"
          class="tab"
          :class="{ active: tab.kind === t.kind }"
          :aria-selected="tab.kind === t.kind"
          @click="selectTab(t)"
        >
          {{ t.label }} · {{ countOf(t.kind) }}
        </button>
      </div>

      <div class="toolbar">
        <p class="sub">{{ tab.intro }}</p>
        <button type="button" class="pt-btn pt-btn--primary" @click="openCreate()">
          <PtIcon name="plus" :size="18" />
          Thêm
        </button>
      </div>

      <div class="pt-table-wrap">
        <table class="pt-table">
          <caption class="pt-visually-hidden">
            {{
              tab.label
            }}
          </caption>
          <thead>
            <tr>
              <th scope="col" class="pt-table__no">#</th>
              <th v-if="!tab.bodyOnly" scope="col" class="c-title">Tên mẫu</th>
              <th scope="col">{{ tab.bodyColumn }}</th>
              <th scope="col" class="c-target">{{ tab.targetLabel }}</th>
              <th scope="col" class="c-status">Trạng thái</th>
              <th scope="col" class="pt-table__actions"><span class="pt-visually-hidden">Thao tác</span></th>
            </tr>
          </thead>
          <tbody>
            <tr v-for="(t, i) in items" :key="t.id" :class="{ 'pt-table__off': !t.isActive }">
              <td class="pt-table__no">{{ i + 1 }}</td>
              <td v-if="!tab.bodyOnly" class="c-title" data-label="Tên mẫu">
                <strong>{{ t.title }}</strong>
              </td>
              <td class="pt-table__text" :data-label="tab.bodyColumn">{{ t.body }}</td>
              <td class="c-target" :data-label="tab.targetLabel">{{ targetText(t) }}</td>
              <td class="c-status" data-label="Trạng thái">
                <span class="pt-badge" :class="{ 'pt-badge--on': t.isActive }">{{ t.isActive ? 'Đang dùng' : 'Tắt' }}</span>
              </td>
              <td class="pt-table__actions">
                <button type="button" class="pt-btn pt-btn--sm" :aria-label="'Sửa ' + nameOf(t)" @click="openEdit(t)">Sửa</button>
                <button type="button" class="pt-btn pt-btn--danger pt-btn--sm" :aria-label="'Xoá ' + nameOf(t)" @click="deleting = t">
                  Xoá
                </button>
              </td>
            </tr>
            <tr v-if="items.length === 0">
              <td :colspan="tab.bodyOnly ? 5 : 6" class="pt-table__empty">Chưa có mục nào. Bấm "Thêm" để tạo.</td>
            </tr>
          </tbody>
        </table>
      </div>

      <p v-if="message" class="toast" role="status">{{ message }}</p>
    </div>

    <PtModal :open="formOpen" :title="(editingId === null ? 'Thêm' : 'Sửa') + ' — ' + tab.label.toLowerCase()" @close="formOpen = false">
      <form id="tp-form" class="form" @submit.prevent="save()">
        <template v-if="!tab.bodyOnly">
          <label for="tp-title">Tên mẫu (hiện trên chip)</label>
          <input id="tp-title" v-model="title" type="text" maxlength="60" />
        </template>
        <label for="tp-target">{{ tab.targetLabel }}</label>
        <select id="tp-target" :value="target ?? ''" @change="target = parseTarget(($event.target as HTMLSelectElement).value)">
          <option v-for="o in targetOptions" :key="o.label" :value="o.value ?? ''">{{ o.label }}</option>
        </select>
        <label for="tp-body">{{ tab.bodyLabel }}</label>
        <textarea id="tp-body" v-model="body" :rows="tab.bodyOnly ? 3 : 5" :maxlength="tab.bodyMax"></textarea>
        <label class="radio">
          <input v-model="active" type="checkbox" />
          Đang dùng
        </label>
        <p v-if="formError" class="err" role="alert">{{ formError }}</p>
      </form>
      <template #footer>
        <button type="button" class="pt-btn" @click="formOpen = false">Hủy</button>
        <button type="submit" form="tp-form" class="pt-btn pt-btn--primary" :disabled="!canSave || busy">Lưu</button>
      </template>
    </PtModal>

    <PtModal :open="deleting !== null" title="Xoá mục này?" width="440px" @close="deleting = null">
      <p class="confirm">
        <strong>{{ deleting ? nameOf(deleting) : '' }}</strong> sẽ bị xoá hẳn, không khôi phục được. Muốn tạm ẩn thì bấm "Sửa" và bỏ chọn
        "Đang dùng".
      </p>
      <template #footer>
        <button type="button" class="pt-btn" @click="deleting = null">Hủy</button>
        <button type="button" class="pt-btn pt-btn--danger" :disabled="busy" @click="confirmDelete()">Xoá</button>
      </template>
    </PtModal>
  </component>
</template>

<style scoped lang="scss" src="../broadcasts/admin-form.scss"></style>
<style scoped lang="scss" src="./templates.page.scss"></style>
