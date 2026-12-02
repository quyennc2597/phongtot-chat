// Thiết lập chung cho Vitest (ADR-0026: không còn Angular JIT compiler).
// Mỗi test tự gọi `resetInjector()` của chat-core khi cần container DI sạch.
export {};
