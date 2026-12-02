<script setup lang="ts">
/**
 * MENU TÀI KHOẢN DÙNG CHUNG (web chat header / đầu danh sách, sidebar admin): avatar chữ + tên; bấm mở menu
 * (tên, dòng phụ vd. "Môi giới · 0912…", "Đăng xuất"). Esc / bấm ra ngoài để đóng.
 * `variant="dark"`: trên nền navy (sidebar admin) — 768–1279px chỉ còn avatar (sidebar thu gọn).
 * `placement="up"`: menu mở lên trên (đặt ở đáy sidebar). `compact`: chỉ avatar (đầu danh sách trên điện thoại).
 */
import { onBeforeUnmount, onMounted, ref } from 'vue';
import PtIcon from '../icon/PtIcon.vue';

let nextId = 0;

withDefaults(
  defineProps<{
    name: string;
    initials?: string;
    /** Dòng phụ trong menu (vai trò · tên đăng nhập). */
    subtitle?: string;
    variant?: 'light' | 'dark';
    placement?: 'down' | 'up';
    compact?: boolean;
  }>(),
  { initials: '?', subtitle: '', variant: 'light', placement: 'down', compact: false },
);

const emit = defineEmits<{ logout: [] }>();

const menuId = `pt-account-menu-${nextId++}`;
const open = ref(false);
const host = ref<HTMLElement | null>(null);
const trigger = ref<HTMLButtonElement | null>(null);
const logoutBtn = ref<HTMLButtonElement | null>(null);

function toggle(): void {
  const next = !open.value;
  open.value = next;
  if (next) {
    setTimeout(() => logoutBtn.value?.focus(), 0);
  }
}

function close(focusTrigger = false): void {
  if (!open.value) {
    return;
  }
  open.value = false;
  if (focusTrigger) {
    trigger.value?.focus();
  }
}

function onDocumentClick(e: MouseEvent): void {
  if (open.value && host.value && !host.value.contains(e.target as Node)) {
    close();
  }
}

onMounted(() => document.addEventListener('click', onDocumentClick));
onBeforeUnmount(() => document.removeEventListener('click', onDocumentClick));
</script>

<template>
  <component :is="'pt-account-menu'" ref="host" :class="[variant, { up: placement === 'up', compact }]" @keydown.esc="close(true)">
    <button
      ref="trigger"
      type="button"
      class="trigger"
      aria-haspopup="menu"
      :aria-expanded="open"
      :aria-controls="menuId"
      :aria-label="'Tài khoản: ' + name"
      :title="name"
      @click="toggle"
    >
      <span class="avatar" aria-hidden="true">{{ initials }}</span>
      <span class="name">{{ name }}</span>
      <PtIcon class="chev" name="more" :size="18" />
    </button>
    <div v-if="open" :id="menuId" class="menu" role="menu" :aria-label="'Tài khoản ' + name">
      <div class="who">
        <strong>{{ name }}</strong>
        <span v-if="subtitle">{{ subtitle }}</span>
      </div>
      <button ref="logoutBtn" type="button" role="menuitem" class="item danger" @click="emit('logout')">
        <PtIcon name="logout" :size="18" />
        Đăng xuất
      </button>
    </div>
  </component>
</template>

<style scoped lang="scss">
pt-account-menu {
  position: relative;
  display: inline-flex;
}

.trigger {
  display: inline-flex;
  gap: var(--pt-space-2);
  align-items: center;
  max-width: 220px;
  min-height: var(--pt-touch);
  padding: 0 var(--pt-space-2);
  border: 0;
  border-radius: var(--pt-radius-button);
  color: var(--pt-ink);
  background: none;
}

.trigger:hover {
  background: var(--pt-input);
}

.avatar {
  display: inline-flex;
  flex: none;
  align-items: center;
  justify-content: center;
  width: 32px;
  height: 32px;
  border-radius: 50%;
  font-size: var(--pt-fs-caption);
  font-weight: var(--pt-fw-bold);
  color: var(--pt-on-accent);
  background: var(--pt-navy);
}

.name {
  overflow: hidden;
  font-size: var(--pt-fs-sub);
  font-weight: var(--pt-fw-medium);
  white-space: nowrap;
  text-overflow: ellipsis;
}

.chev {
  flex: none;
  color: var(--pt-muted);
}

pt-account-menu.compact .name,
pt-account-menu.compact .chev {
  display: none;
}

.menu {
  position: absolute;
  top: calc(100% + 6px);
  right: 0;
  z-index: 70;
  min-width: 220px;
  padding: var(--pt-space-2);
  border: 1px solid var(--pt-border);
  border-radius: var(--pt-radius-button);
  color: var(--pt-ink);
  background: var(--pt-surface);
  box-shadow: var(--pt-shadow-modal);
}

pt-account-menu.up .menu {
  inset: auto auto calc(100% + 6px) 0;
}

.who {
  display: flex;
  flex-direction: column;
  gap: 2px;
  padding: var(--pt-space-2) var(--pt-space-3) var(--pt-space-3);
  border-bottom: 1px solid var(--pt-divider);
}

.who span {
  font-size: var(--pt-fs-caption);
  color: var(--pt-muted);
}

.item {
  display: flex;
  gap: var(--pt-space-2);
  align-items: center;
  width: 100%;
  min-height: var(--pt-touch);
  margin-top: var(--pt-space-1);
  padding: 0 var(--pt-space-3);
  border: 0;
  border-radius: var(--pt-radius-input);
  font-size: var(--pt-fs-body);
  text-align: left;
  color: var(--pt-ink);
  background: none;
}

.item:hover,
.item:focus-visible {
  background: var(--pt-input);
}

.item.danger {
  color: var(--pt-danger-fg);
}

/* ---- trên nền navy (sidebar admin) ---- */
pt-account-menu.dark {
  display: flex;
}

pt-account-menu.dark .trigger {
  width: 100%;
  max-width: none;
  color: var(--pt-navy-muted-text);
}

pt-account-menu.dark .trigger:hover {
  background: var(--pt-navy-dark-2);
}

pt-account-menu.dark .avatar {
  color: var(--pt-navy-dark);
  background: var(--pt-teal);
}

pt-account-menu.dark .name {
  flex: 1;
  text-align: left;
  color: var(--pt-on-accent);
}

pt-account-menu.dark .chev {
  color: var(--pt-navy-muted-text);
}

/* Sidebar thu gọn (768–1279px): chỉ avatar. */
@media (768px <= width < 1280px) {
  pt-account-menu.dark .trigger {
    justify-content: center;
    padding: 0;
  }

  pt-account-menu.dark .name,
  pt-account-menu.dark .chev {
    display: none;
  }
}
</style>
