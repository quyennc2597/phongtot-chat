import { HttpErrorResponse, type HttpInterceptorFn, type HttpRequest } from '@angular/common/http';
import { Injectable, inject, signal } from '@angular/core';
import { catchError, from, switchMap, throwError } from 'rxjs';
import { BridgeFacade } from '../bridge/bridge.facade';
import { CHAT_CONFIG, type ChatConfig } from '../config/chat-config';

export const APP_TYPE_HEADER = 'X-App-Type';

/**
 * Nguồn token duy nhất cho REST + SignalR.
 * - Web: lấy từ phiên đăng nhập Phòng Tốt (BridgeFacade → pt-bridge webTokenProvider).
 * - WebView: native gửi `auth:token` qua pt-bridge; hết hạn → `auth:expired`.
 * Token chỉ nằm trong bộ nhớ (pt-bridge giữ), KHÔNG localStorage/sessionStorage, KHÔNG đọc từ URL.
 */
@Injectable({ providedIn: 'root' })
export class AuthTokenProvider {
  private readonly bridge = inject(BridgeFacade);
  private readonly config = inject(CHAT_CONFIG);

  /** true sau khi server trả 401 hai lần liên tiếp (UI hiện "Phiên đăng nhập hết hạn"). */
  readonly expired = signal(false);

  async getToken(forceRefresh = false): Promise<string> {
    const token = await this.bridge.getToken(forceRefresh);
    this.expired.set(false);
    return token;
  }

  get appKey(): string {
    return this.config.appKey;
  }

  markExpired(): void {
    this.expired.set(true);
    this.bridge.notifyAuthExpired();
  }
}

function isChatApiRequest(url: string, config: ChatConfig): boolean {
  if (config.apiBaseUrl && url.startsWith(config.apiBaseUrl)) {
    return true;
  }
  return url.startsWith('/api/') || url.startsWith('api/');
}

function withAuth(req: HttpRequest<unknown>, token: string, appKey: string): HttpRequest<unknown> {
  return req.clone({ setHeaders: { Authorization: `Bearer ${token}`, [APP_TYPE_HEADER]: appKey } });
}

/** Gắn `Authorization` + `X-App-Type` cho request tới API chat; 401 → xin token mới và thử lại 1 lần. */
export const authInterceptor: HttpInterceptorFn = (req, next) => {
  const auth = inject(AuthTokenProvider);
  const config = inject(CHAT_CONFIG);
  if (!isChatApiRequest(req.url, config)) {
    return next(req);
  }
  return from(auth.getToken()).pipe(
    switchMap((token) => next(withAuth(req, token, config.appKey))),
    catchError((err: unknown) => {
      if (!(err instanceof HttpErrorResponse) || err.status !== 401) {
        return throwError(() => err);
      }
      return from(auth.getToken(true)).pipe(
        switchMap((token) => next(withAuth(req, token, config.appKey))),
        catchError((retryErr: unknown) => {
          if (retryErr instanceof HttpErrorResponse && retryErr.status === 401) {
            auth.markExpired();
          }
          return throwError(() => retryErr);
        }),
      );
    }),
  );
};
