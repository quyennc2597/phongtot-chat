/**
 * DI tối giản thay Angular `inject()` (ADR-0026). Mỗi trang (chat-web / admin) là một app → một container toàn cục.
 *
 *  - Lớp service/store: `inject(ChatApiService)` → singleton, tạo lười bằng `new X()` (constructor không tham số;
 *    phụ thuộc lấy bằng `inject()` ở field, y như trước).
 *  - Giá trị cấu hình: `const CHAT_CONFIG = new InjectionToken<ChatConfig>('...')`, app gọi `provide(CHAT_CONFIG, value)`
 *    trước khi dùng; token có `factory` thì tự tạo khi chưa provide.
 *  - Test: `resetInjector()` giữa các test; `provide(ChatApiService, fake)` để thay bằng bản giả.
 *  - Component Vue gọi `inject()` này trong `<script setup>` (không dùng provide/inject của Vue cho service).
 */
export class InjectionToken<T> {
  constructor(
    readonly description: string,
    readonly options?: { factory?: () => T },
  ) {}

  toString(): string {
    return `InjectionToken(${this.description})`;
  }
}

export type Type<T> = new () => T;
export type Token<T> = Type<T> | InjectionToken<T>;

const instances = new Map<Token<unknown>, unknown>();
const creating = new Set<Token<unknown>>();

export function inject<T>(token: Token<T>): T {
  if (instances.has(token)) {
    return instances.get(token) as T;
  }
  if (creating.has(token)) {
    throw new Error(`[di] phụ thuộc vòng: ${String((token as { name?: string }).name ?? token)}`);
  }
  creating.add(token);
  try {
    let value: T;
    if (token instanceof InjectionToken) {
      const factory = token.options?.factory;
      if (!factory) {
        throw new Error(`[di] chưa provide ${token.toString()}`);
      }
      value = factory();
    } else {
      value = new token();
    }
    instances.set(token, value);
    return value;
  } finally {
    creating.delete(token);
  }
}

/** Đăng ký sẵn một giá trị (cấu hình, hoặc bản giả trong test). Ghi đè giá trị cũ. */
export function provide<T>(token: Token<T>, value: T): void {
  instances.set(token, value);
}

/** Xoá toàn bộ singleton — chỉ dùng trong test. */
export function resetInjector(): void {
  instances.clear();
  creating.clear();
}
