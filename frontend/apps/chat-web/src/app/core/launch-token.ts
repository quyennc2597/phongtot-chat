import { InjectionToken } from '@phongtot/chat-core';
import { type LaunchOptions } from './launch-options';

/** Tuỳ chọn khởi động (main.ts / main.element.ts `provide()` trước khi tạo app). */
export const LAUNCH_OPTIONS_TOKEN = new InjectionToken<LaunchOptions>('PT_CHAT_WEB_LAUNCH');
