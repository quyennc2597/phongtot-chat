<script setup lang="ts">
/** Thông báo hàng loạt (POST /api/admin/broadcasts `{ title, body, targets[], scheduledAt }` — server gửi qua Hangfire). */
import { computed, ref, shallowRef } from 'vue';
import { RouterLink } from 'vue-router';
import { AppType, inject } from '@phongtot/chat-core';
import { AdminStore } from '../../core/admin.store';
import { withoutHiddenRoles } from '../../core/admin-features';

interface AudienceOption {
  value: AppType;
  label: string;
}

const admin = inject(AdminStore);

const audiences: readonly AudienceOption[] = withoutHiddenRoles<AudienceOption>(
  [
    { value: AppType.Customer, label: 'Khách hàng' },
    { value: AppType.Broker, label: 'Môi giới' },
    { value: AppType.Host, label: 'Chủ nhà' },
  ],
  (a) => a.value,
);

const targets = shallowRef<readonly AppType[]>(audiences.map((a) => a.value));
const title = ref('');
const body = ref('');
const scheduledAt = ref('');
const sending = ref(false);
const message = ref<string | null>(null);
const canSend = computed(() => title.value.trim().length > 0 && body.value.trim().length > 0 && targets.value.length > 0);

function toggleTarget(t: AppType): void {
  const list = targets.value;
  targets.value = list.includes(t) ? list.filter((x) => x !== t) : [...list, t];
}

async function submit(): Promise<void> {
  if (!canSend.value) return;
  sending.value = true;
  message.value = null;
  try {
    const at = scheduledAt.value;
    await admin.broadcast({
      title: title.value.trim(),
      body: body.value.trim(),
      targets: [...targets.value],
      // datetime-local là giờ máy người dùng → đổi sang ISO UTC có "Z" để server không phụ thuộc múi giờ máy chủ.
      scheduledAt: at ? new Date(at).toISOString() : null,
    });
    message.value = 'Đã xếp lịch gửi thông báo.';
    title.value = '';
    body.value = '';
    scheduledAt.value = '';
  } catch {
    message.value = 'Gửi thông báo thất bại.';
  } finally {
    sending.value = false;
  }
}
</script>

<template>
  <component :is="'pt-broadcasts-page'">
    <div class="page">
      <div class="title-row">
        <h1>Thông báo hàng loạt</h1>
        <RouterLink class="pt-btn" to="/templates" active-class="" exact-active-class="">Quản lý mẫu tin</RouterLink>
      </div>
      <p class="sub">Gửi tin từ "Phòng Tốt Hỗ trợ" tới nhiều người cùng lúc. Tin được gửi nền, có thể mất vài phút.</p>
      <form class="card" @submit.prevent="submit()">
        <fieldset>
          <legend>Gửi tới (chọn một hoặc nhiều nhóm)</legend>
          <div class="aud">
            <label v-for="a in audiences" :key="a.value" class="radio">
              <input type="checkbox" :checked="targets.includes(a.value)" @change="toggleTarget(a.value)" />
              {{ a.label }}
            </label>
          </div>
        </fieldset>
        <label for="bc-title">Tiêu đề (hiện trên thông báo đẩy)</label>
        <input id="bc-title" v-model="title" type="text" maxlength="120" />
        <label for="bc-body">Nội dung</label>
        <textarea id="bc-body" v-model="body" rows="5" maxlength="2000"></textarea>
        <label for="bc-at">Hẹn giờ gửi (để trống = gửi ngay)</label>
        <input id="bc-at" v-model="scheduledAt" type="datetime-local" />
        <p v-if="message" class="msg" role="status">{{ message }}</p>
        <div class="actions">
          <button type="submit" class="pt-btn pt-btn--primary" :disabled="!canSend || sending">
            {{ sending ? 'Đang gửi…' : 'Gửi thông báo' }}
          </button>
        </div>
      </form>
    </div>
  </component>
</template>

<style scoped lang="scss" src="./admin-form.scss"></style>
