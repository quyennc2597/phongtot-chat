import { provideHttpClient, withInterceptors } from '@angular/common/http';
import { type EnvironmentProviders, makeEnvironmentProviders } from '@angular/core';
import { authInterceptor } from './auth/auth-token.provider';
import { CHAT_CONFIG, type ChatConfig, DEFAULT_CHAT_CONFIG } from './config/chat-config';

/** Đăng ký chat-core cho một app: cấu hình + HttpClient (fetch) + interceptor gắn token/X-App-Type. */
export function provideChatCore(config: Partial<ChatConfig>): EnvironmentProviders {
  return makeEnvironmentProviders([
    { provide: CHAT_CONFIG, useValue: { ...DEFAULT_CHAT_CONFIG, ...config } satisfies ChatConfig },
    provideHttpClient(withInterceptors([authInterceptor])),
  ]);
}
