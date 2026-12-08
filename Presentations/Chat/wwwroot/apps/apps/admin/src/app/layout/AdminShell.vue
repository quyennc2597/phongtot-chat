<script setup lang="ts">
/**
 * Khung admin (AdminChat.png): sidebar navy 220px — logo "Phòng tốt" trắng, "for Work · Quản trị",
 * menu (mục chọn nền trắng chữ navy, badge teal; "Bị gắn cờ" badge đỏ; mục khác chữ `--pt-navy-muted-text`).
 */
import { computed, onBeforeUnmount, ref, useTemplateRef } from 'vue';
import { RouterLink, RouterView } from 'vue-router';
import { ConversationStore, inject, logoutWebSession, webAccountView } from '@phongtot/chat-core';
import { PtAccountMenu, PtIcon, type PtIconName } from '@phongtot/chat-ui/shell';
import { AdminStore } from '../core/admin.store';
import { ADMIN_FEATURES } from '../core/admin-features';

interface NavItem {
  label: string;
  icon: PtIconName;
  route: string | null;
  href: string | null;
  badge: 'inbox' | 'flags' | null;
}

const WORK_WEB = 'https://work.phongtot.com';

const admin = inject(AdminStore);
const conversations = inject(ConversationStore);

const allNav: readonly NavItem[] = [
  { label: 'Tổng quan', icon: 'grid', route: null, href: `${WORK_WEB}/`, badge: null },
  { label: 'Tin nhắn', icon: 'message', route: '/inbox', href: null, badge: 'inbox' },
  { label: 'Bị gắn cờ', icon: 'flag', route: '/flags', href: null, badge: 'flags' },
  { label: 'Thông báo', icon: 'bell', route: '/broadcasts', href: null, badge: null },
  { label: 'Mẫu tin', icon: 'file', route: '/templates', href: null, badge: null },
  { label: 'Báo cáo', icon: 'chart', route: '/reports', href: null, badge: null },
  { label: 'Người dùng', icon: 'user', route: null, href: `${WORK_WEB}/users`, badge: null },
  { label: 'Quản lý phòng', icon: 'home', route: null, href: `${WORK_WEB}/rooms`, badge: null },
];
/** D-045: tạm ẩn "Quản lý phòng". */
const nav = allNav.filter((n) => ADMIN_FEATURES.roomAdmin || n.label !== 'Quản lý phòng');

/** Menu tài khoản (tên + Đăng xuất) khi đăng nhập bằng màn đăng nhập web (không có khi nhúng trong Phòng Tốt for Work). */
const account = webAccountView();

function logout(): void {
  logoutWebSession();
}

/** Menu trượt trên điện thoại. */
const menuOpen = ref(false);
const menuClose = useTemplateRef<HTMLButtonElement>('menuClose');

/** Mở menu và đưa focus vào trong (Esc đóng, Tab đi trong menu). */
function openMenu(): void {
  menuOpen.value = true;
  setTimeout(() => menuClose.value?.focus(), 0);
}

/**
 * Thu gọn / mở rộng menu (≥768px). Chưa chọn → theo màn hình: ≥1280px mở rộng, 768–1279px thu gọn.
 * Lựa chọn của người dùng nhớ trong localStorage.
 */
const NAV_PREF_KEY = 'pt-admin:nav';
type NavPref = 'collapsed' | 'expanded';
function readNavPref(): NavPref | null {
  try {
    const v = localStorage.getItem(NAV_PREF_KEY);
    return v === 'collapsed' || v === 'expanded' ? v : null;
  } catch {
    return null;
  }
}
const navPref = ref<NavPref | null>(readNavPref());
const wideQuery = window.matchMedia('(width >= 1280px)');
const mobileQuery = window.matchMedia('(width < 768px)');
const wide = ref(wideQuery.matches);
const mobile = ref(mobileQuery.matches);
function onMedia(): void {
  wide.value = wideQuery.matches;
  mobile.value = mobileQuery.matches;
}
wideQuery.addEventListener('change', onMedia);
mobileQuery.addEventListener('change', onMedia);
onBeforeUnmount(() => {
  wideQuery.removeEventListener('change', onMedia);
  mobileQuery.removeEventListener('change', onMedia);
});
/** Sidebar đang thu gọn (chỉ có nghĩa ≥768px; điện thoại dùng menu trượt). */
const rail = computed(() => !mobile.value && (navPref.value ?? (wide.value ? 'expanded' : 'collapsed')) === 'collapsed');
function toggleRail(): void {
  navPref.value = rail.value ? 'expanded' : 'collapsed';
  try {
    localStorage.setItem(NAV_PREF_KEY, navPref.value);
  } catch {
    // chế độ riêng tư: chỉ nhớ trong phiên
  }
}

const inboxBadge = computed(() => admin.counts()?.myInboxUnread ?? conversations.unreadConversations());
const flagBadge = computed(() => admin.counts()?.flagged ?? 0);
</script>

<template>
  <component :is="'pt-admin-root'">
    <!-- Điện thoại (<768px): thanh trên có nút ☰ mở menu trượt. -->
    <header class="mobile-bar">
      <button type="button" class="menu-btn" aria-label="Mở menu" :aria-expanded="menuOpen" aria-controls="admin-nav" @click="openMenu()">
        <PtIcon name="menu" :size="22" />
        <span v-if="inboxBadge + flagBadge > 0" class="dot" aria-hidden="true"></span>
      </button>
      <span class="logo">Phòng tốt</span>
      <span class="sub">for Work</span>
    </header>
    <!-- Nền tối chỉ để bấm chuột ra ngoài; bàn phím / trình đọc màn hình dùng nút × hoặc Esc. -->
    <button v-if="menuOpen" type="button" class="backdrop" tabindex="-1" aria-hidden="true" @click="menuOpen = false"></button>
    <aside id="admin-nav" class="sidebar" tabindex="-1" :class="{ open: menuOpen, rail }" @keydown.esc="menuOpen = false">
      <div class="brand">
        <span class="logo">Phòng tốt</span>
        <span class="sub">for Work · Quản trị</span>
        <button ref="menuClose" type="button" class="close-btn" aria-label="Đóng menu" @click="menuOpen = false">
          <PtIcon name="close" :size="20" />
        </button>
      </div>
      <nav aria-label="Quản trị">
        <ul>
          <li v-for="item in nav" :key="item.label">
            <RouterLink v-if="item.route" v-slot="{ href, navigate, isActive }" :to="item.route" custom>
              <a
                :href="href"
                :class="{ active: isActive }"
                :aria-current="isActive ? 'page' : undefined"
                :title="item.label"
                @click="
                  navigate($event);
                  menuOpen = false;
                "
              >
                <PtIcon :name="item.icon" :size="20" />
                <span class="label">{{ item.label }}</span>
                <span v-if="item.badge === 'inbox' && inboxBadge > 0" class="badge" :aria-label="inboxBadge + ' chưa đọc'">{{
                  inboxBadge
                }}</span>
                <span v-if="item.badge === 'flags' && flagBadge > 0" class="badge red" :aria-label="flagBadge + ' bị gắn cờ'">{{
                  flagBadge
                }}</span>
              </a>
            </RouterLink>
            <a v-else :href="item.href ?? undefined" :title="item.label">
              <PtIcon :name="item.icon" :size="20" />
              <span class="label">{{ item.label }}</span>
            </a>
          </li>
        </ul>
      </nav>
      <button
        type="button"
        class="collapse-btn"
        :aria-expanded="!rail"
        aria-controls="admin-nav"
        :title="rail ? 'Mở rộng menu' : 'Thu gọn menu'"
        @click="toggleRail()"
      >
        <PtIcon :name="rail ? 'chevron-right' : 'chevron-left'" :size="20" />
        <span class="label">{{ rail ? 'Mở rộng menu' : 'Thu gọn menu' }}</span>
      </button>
      <PtAccountMenu
        v-if="account"
        class="account"
        :compact="rail"
        variant="dark"
        placement="up"
        :name="account.name"
        :initials="account.initials"
        :subtitle="account.subtitle"
        @logout="logout()"
      />
    </aside>
    <main class="content">
      <RouterView />
    </main>
  </component>
</template>

<style scoped lang="scss" src="./admin-shell.scss"></style>
