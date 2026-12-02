import { pauseTracking, resetTracking } from '@vue/reactivity';
import { type WatchStopHandle, computed as vueComputed, getCurrentScope, onScopeDispose, shallowRef, triggerRef, watchEffect } from 'vue';

/**
 * Trạng thái dạng "signal" chạy trên reactivity của Vue (ADR-0026).
 *
 * Store của chat-core giữ API đọc bằng lời gọi hàm (`store.items()`), giống nhau ở store, component Vue và test:
 *  - đọc trong template / `computed` / `effect` của Vue đều được theo dõi (bên trong là `shallowRef`);
 *  - cập nhật bất biến: `set(next)` / `update(fn)` — KHÔNG sửa mảng/đối tượng tại chỗ.
 */
export type Signal<T> = () => T;

export interface WritableSignal<T> extends Signal<T> {
  set(value: T): void;
  update(fn: (current: T) => T): void;
  asReadonly(): Signal<T>;
}

export interface SignalOptions<T> {
  /** Mặc định `Object.is`. Trả true → không báo thay đổi. */
  equal?: (a: T, b: T) => boolean;
}

export function signal<T>(initial: T, options?: SignalOptions<T>): WritableSignal<T> {
  const ref = shallowRef(initial);
  const equal = options?.equal;
  const write = (next: T): void => {
    if (equal) {
      if (equal(ref.value, next)) return;
      ref.value = next;
      triggerRef(ref);
      return;
    }
    ref.value = next;
  };
  const read = (() => ref.value) as WritableSignal<T>;
  read.set = write;
  read.update = (fn) => write(fn(ref.value));
  read.asReadonly = () => () => ref.value;
  return read;
}

/** Giá trị dẫn xuất, lười và có cache (Vue `computed`). */
export function computed<T>(fn: () => T): Signal<T> {
  const c = vueComputed(fn);
  return () => c.value;
}

/** Đọc signal mà không đăng ký theo dõi (dùng bên trong `effect`/`computed`). */
export function untracked<T>(fn: () => T): T {
  pauseTracking();
  try {
    return fn();
  } finally {
    resetTracking();
  }
}

export interface EffectRef {
  destroy(): void;
}

/**
 * Chạy lại `fn` khi signal đã đọc thay đổi. Gọi trong `setup()` của component → tự dừng khi unmount;
 * gọi trong store singleton → sống cùng app (gọi `destroy()` nếu cần dừng).
 * `fn` có thể nhận `onCleanup` để huỷ việc của lần chạy trước.
 */
export function effect(fn: (onCleanup: (cleanup: () => void) => void) => void): EffectRef {
  const stop: WatchStopHandle = watchEffect((onCleanup) => fn(onCleanup), { flush: 'post' });
  if (getCurrentScope()) {
    onScopeDispose(stop);
  }
  return { destroy: stop };
}
