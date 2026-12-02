<script setup lang="ts">
/**
 * Khung admin (AdminChat.png): sidebar navy 220px — logo "Phòng tốt" trắng, "for Work · Quản trị",
 * menu (mục chọn nền trắng chữ navy, badge teal; "Bị gắn cờ" badge đỏ; mục khác chữ `--pt-navy-muted-text`).
 */
import { computed, ref, useTemplateRef } from 'vue';
import { RouterLink, RouterView } from 'vue-router';
import { ConversationStore, inject, logoutWebSession, webAccountView } from '@phongtot/chat-core';
import { PtAccountMenu, PtIcon, type PtIconName } from '@phongtot/chat-ui/shell';
import { AdminStore } from '../core/admin.store';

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

const nav: readonly NavItem[] = [
  { label: 'Tổng quan', icon: 'grid', route: null, href: `${WORK_WEB}/`, badge: null },
  { label: 'Tin nhắn', icon: 'message', route: '/inbox', href: null, badge: 'inbox' },
  { label: 'Bị gắn cờ', icon: 'flag', route: '/flags', href: null, badge: 'flags' },
  { label: 'Thông báo', icon: 'bell', route: '/broadcasts', href: null, badge: null },
  { label: 'Mẫu tin', icon: 'file', route: '/templates', href: null, badge: null },
  { label: 'Báo cáo', icon: 'chart', route: '/reports', href: null, badge: null },
  { label: 'Người dùng', icon: 'user', route: null, href: `${WORK_WEB}/users`, badge: null },
  { label: 'Quản lý phòng', icon: 'home', route: null, href: `${WORK_WEB}/rooms`, badge: null },
];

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
    <aside id="admin-nav" class="sidebar" tabindex="-1" :class="{ open: menuOpen }" @keydown.esc="menuOpen = false">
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
      <PtAccountMenu
        v-if="account"
        class="account"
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
