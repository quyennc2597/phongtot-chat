// Điểm vào nhẹ của chat-ui cho KHUNG APP (nạp ngay khi mở trang): icon + menu tài khoản + hộp thoại.
// Không kéo cả thư viện (danh sách, khung chat…) vào gói tải đầu — các trang lazy import `@phongtot/chat-ui`.
export * from './icon/icons';
export { default as PtIcon } from './icon/PtIcon.vue';
export { default as PtAccountMenu } from './account-menu/PtAccountMenu.vue';
export { default as PtModal } from './modal/PtModal.vue';
