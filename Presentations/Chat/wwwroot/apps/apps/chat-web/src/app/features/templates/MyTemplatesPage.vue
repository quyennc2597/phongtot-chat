<script setup lang="ts">
/**
 * "Mẫu tin của tôi" (môi giới / chủ nhà) — ADR-0025:
 *  - Lời chào: hiện cho người mở chat với mình (đầu cuộc trò chuyện, không lưu thành tin); trống → lời chào mặc định của Phòng Tốt.
 *  - Mẫu tin: hiện ở hàng "Mẫu tin:" trên ô soạn tin, bấm để chèn rồi sửa trước khi gửi. Chỉ mình thấy.
 *    Quản lý dạng bảng; Thêm / Sửa / Xoá qua hộp thoại.
 */
import { computed, onBeforeUnmount, ref, watch } from 'vue';
import { useRouter } from 'vue-router';
import { type MessageTemplateDto, TemplateStore, inject } from '@phongtot/chat-core';
import { PtIcon, PtModal, renterArrowLeft } from '@phongtot/chat-ui';
import { backToInbox } from '../../core/back-to-inbox';
import { LayoutService } from '../../core/layout.service';

const MAX_TEMPLATES = 50;

const store = inject(TemplateStore);
const router = useRouter();
const layout = inject(LayoutService);
// Mobile (trong app): header gradient + chừa tai thỏ giống màn Tin nhắn / hội thoại.
const desktop = computed(() => layout.desktop());

const max = MAX_TEMPLATES;
const greeting = ref('');
const formOpen = ref(false);
const editingId = ref<number | null>(null);
const deleting = ref<MessageTemplateDto | null>(null);
const title = ref('');
const body = ref('');
const busy = ref(false);
const message = ref<string | null>(null);
let messageTimer: ReturnType<typeof setTimeout> | undefined;
onBeforeUnmount(() => clearTimeout(messageTimer));
const canSave = computed(() => title.value.trim().length > 0 && body.value.trim().length > 0);

if (!store.loaded()) {
  void store.load();
}
// Đổ lời chào đã lưu vào ô soạn khi tải xong.
watch(
  () => store.greeting(),
  (g) => (greeting.value = g ?? ''),
  { immediate: true },
);

function back(): void {
  backToInbox(router);
}

function openCreate(): void {
  editingId.value = null;
  title.value = '';
  body.value = '';
  formOpen.value = true;
}

function openEdit(t: MessageTemplateDto): void {
  editingId.value = t.id;
  title.value = t.title;
  body.value = t.body;
  formOpen.value = true;
}

async function save(): Promise<void> {
  if (!canSave.value || busy.value) return;
  await run(async () => {
    await store.save(editingId.value, { title: title.value.trim(), body: body.value.trim() });
    formOpen.value = false;
  }, 'Đã lưu mẫu tin.');
}

async function confirmDelete(): Promise<void> {
  const t = deleting.value;
  if (!t || busy.value) return;
  await run(() => store.remove(t.id), `Đã xoá "${t.title}".`);
  deleting.value = null;
}

async function saveGreeting(): Promise<void> {
  await run(() => store.saveGreeting(greeting.value), greeting.value.trim() ? 'Đã lưu lời chào.' : 'Đã bỏ lời chào riêng.');
}

async function run(action: () => Promise<void>, ok: string): Promise<void> {
  busy.value = true;
  try {
    await action();
    flash(ok);
  } catch {
    flash('Thao tác thất bại. Vui lòng thử lại.');
  } finally {
    busy.value = false;
  }
}

function flash(text: string): void {
  message.value = text;
  clearTimeout(messageTimer);
  messageTimer = setTimeout(() => (message.value = null), 3000);
}
</script>

<template>
  <component :is="'pt-my-templates-page'">
    <header v-if="!desktop" class="m-head">
      <button type="button" class="m-back" aria-label="Quay lại tin nhắn" @click="back()">
        <img :src="renterArrowLeft" alt="" width="24" height="24" />
      </button>
      <h1>Mẫu tin của tôi</h1>
      <span aria-hidden="true"></span>
    </header>
    <div class="page">
      <header v-if="desktop" class="head">
        <button type="button" class="icon-btn" aria-label="Quay lại tin nhắn" @click="back()">
          <PtIcon name="chevron-left" />
        </button>
        <h1>Mẫu tin của tôi</h1>
      </header>

      <p v-if="!store.loaded()" class="muted">Đang tải…</p>
      <p v-else-if="!store.canManage()" class="muted">Chỉ môi giới và chủ nhà được tạo mẫu tin riêng.</p>
      <template v-else>
        <section class="card" aria-labelledby="greet-title">
          <h2 id="greet-title">Lời chào</h2>
          <p class="hint">
            Hiện ở đầu cuộc trò chuyện khi khách mở chat với bạn (không tính là tin đã gửi). Viết <code>{ten}</code> để chèn tên khách. Để
            trống → dùng lời chào mặc định của Phòng Tốt.
          </p>
          <label for="mt-greeting" class="pt-visually-hidden">Lời chào</label>
          <textarea
            id="mt-greeting"
            v-model="greeting"
            rows="3"
            maxlength="500"
            placeholder="Ví dụ: Chào {ten}, mình là Tuấn — môi giới khu Mỹ Đình. Bạn cần tư vấn phòng nào cứ nhắn mình nhé!"
          ></textarea>
          <div class="row-actions">
            <button type="button" class="pt-btn pt-btn--primary" :disabled="busy" @click="saveGreeting()">Lưu lời chào</button>
          </div>
        </section>

        <section class="card" aria-labelledby="tpl-title">
          <div class="sec-head">
            <div>
              <h2 id="tpl-title">Mẫu tin ({{ store.templates().length }}/{{ max }})</h2>
              <p class="hint">Hiện ở hàng "Mẫu tin:" trên ô soạn tin — bấm để chèn nội dung, sửa rồi gửi. Chỉ bạn thấy.</p>
            </div>
            <button type="button" class="pt-btn pt-btn--primary" :disabled="store.templates().length >= max" @click="openCreate()">
              <PtIcon name="plus" :size="18" />
              Thêm mẫu tin
            </button>
          </div>

          <div class="pt-table-wrap">
            <table class="pt-table">
              <caption class="pt-visually-hidden">
                Danh sách mẫu tin
              </caption>
              <thead>
                <tr>
                  <th scope="col" class="pt-table__no">#</th>
                  <th scope="col" class="c-title">Tên mẫu</th>
                  <th scope="col">Nội dung</th>
                  <th scope="col" class="pt-table__actions"><span class="pt-visually-hidden">Thao tác</span></th>
                </tr>
              </thead>
              <tbody>
                <tr v-for="(t, i) in store.templates()" :key="t.id">
                  <td class="pt-table__no">{{ i + 1 }}</td>
                  <td class="c-title" data-label="Tên mẫu">
                    <strong>{{ t.title }}</strong>
                  </td>
                  <td class="pt-table__text" data-label="Nội dung">{{ t.body }}</td>
                  <td class="pt-table__actions">
                    <button type="button" class="pt-btn pt-btn--sm" :aria-label="'Sửa mẫu ' + t.title" @click="openEdit(t)">Sửa</button>
                    <button type="button" class="pt-btn pt-btn--danger pt-btn--sm" :aria-label="'Xoá mẫu ' + t.title" @click="deleting = t">
                      Xoá
                    </button>
                  </td>
                </tr>
                <tr v-if="store.templates().length === 0">
                  <td colspan="4" class="pt-table__empty">Chưa có mẫu tin nào. Bấm "Thêm mẫu tin" để tạo.</td>
                </tr>
              </tbody>
            </table>
          </div>
        </section>
      </template>

      <p v-if="message" class="toast" role="status">{{ message }}</p>
    </div>

    <PtModal :open="formOpen" :title="editingId === null ? 'Thêm mẫu tin' : 'Sửa mẫu tin'" @close="formOpen = false">
      <form id="mt-form" class="form" @submit.prevent="save()">
        <label for="mt-title">Tên mẫu (hiện trên chip)</label>
        <input id="mt-title" v-model="title" type="text" maxlength="60" placeholder="Ví dụ: Báo giá" />
        <label for="mt-body">Nội dung</label>
        <textarea
          id="mt-body"
          v-model="body"
          rows="5"
          maxlength="2000"
          placeholder="Ví dụ: Phòng giá 3,5 triệu/tháng, điện 3.800đ/số, nước 100k/người. Bạn muốn hẹn xem lúc nào ạ?"
        ></textarea>
      </form>
      <template #footer>
        <button type="button" class="pt-btn" @click="formOpen = false">Huỷ</button>
        <button type="submit" form="mt-form" class="pt-btn pt-btn--primary" :disabled="!canSave || busy">Lưu mẫu tin</button>
      </template>
    </PtModal>

    <PtModal :open="deleting !== null" title="Xoá mẫu tin?" width="440px" @close="deleting = null">
      <p class="confirm">
        Mẫu <strong>{{ deleting?.title }}</strong> sẽ bị xoá hẳn, không khôi phục được.
      </p>
      <template #footer>
        <button type="button" class="pt-btn" @click="deleting = null">Huỷ</button>
        <button type="button" class="pt-btn pt-btn--danger" :disabled="busy" @click="confirmDelete()">Xoá</button>
      </template>
    </PtModal>
  </component>
</template>

<style scoped lang="scss" src="./my-templates.page.scss"></style>
