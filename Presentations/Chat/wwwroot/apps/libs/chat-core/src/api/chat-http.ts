import { APP_TYPE_HEADER, AuthTokenProvider } from '../auth/auth-token.provider';
import { CHAT_CONFIG, type ChatConfig } from '../config/chat-config';
import { inject } from '../di';

export type HttpParamValue = string | number | boolean | null | undefined;

export interface HttpOptions {
  /** Query string; giá trị null/undefined bị bỏ. */
  params?: Record<string, HttpParamValue>;
  headers?: Record<string, string>;
  signal?: AbortSignal;
}

export interface UploadOptions extends HttpOptions {
  /** Tiến độ gửi 0..100 (theo `xhr.upload.onprogress`). */
  onProgress?: (percent: number) => void;
}

/**
 * Mẫu response CHUNG của mọi API backend (D-036): thành công lẫn lỗi (kể cả ngoại lệ, 401/403/404/429).
 * `ChatHttp` tự bóc `data` khi thành công và đổi lỗi thành `HttpError` — nơi gọi API không phải biết tới lớp bọc này.
 */
export interface ApiResponse<T> {
  isSuccess: boolean;
  statusCode: number;
  errorCode?: string | null;
  message?: string | null;
  data?: T | null;
  errors?: { field: string; message: string }[] | null;
  traceId?: string | null;
}

export function isApiResponse(body: unknown): body is ApiResponse<unknown> {
  return typeof body === 'object' && body !== null && 'isSuccess' in body && 'statusCode' in body;
}

/** Thông tin lỗi chuẩn hoá từ ApiResponse (giữ tên trường cũ `title` / `code` để nơi gọi không phải sửa). */
export interface ProblemDetails {
  type?: string;
  title?: string;
  status?: number;
  detail?: string;
  instance?: string;
  code?: string;
  traceId?: string;
  errors?: { field: string; message: string }[];
  [key: string]: unknown;
}

function problemOf(body: ApiResponse<unknown>): ProblemDetails {
  return {
    title: body.message ?? undefined,
    status: body.statusCode,
    code: body.errorCode ?? undefined,
    traceId: body.traceId ?? undefined,
    errors: body.errors ?? undefined,
  };
}

/** Bóc `data` của ApiResponse thành công (null → undefined); không phải ApiResponse thì trả nguyên. Lỗi → ném HttpError. */
export function unwrapApiResponse<T>(status: number, body: unknown, url?: string): T {
  if (isApiResponse(body)) {
    if (status >= 200 && status < 300 && body.isSuccess) {
      return (body.data ?? undefined) as T;
    }
    throw new HttpError(status, body, problemOf(body), url);
  }
  if (status >= 200 && status < 300) {
    return body as T;
  }
  throw new HttpError(status, body, isProblem(body) ? body : undefined, url);
}

/** Lỗi HTTP (status ≠ 2xx). `status = 0`: lỗi mạng / không tới được máy chủ. */
export class HttpError extends Error {
  constructor(
    readonly status: number,
    readonly body: unknown,
    readonly problem?: ProblemDetails,
    readonly url?: string,
  ) {
    super(problem?.title || `HTTP ${status}${url ? ` ${url}` : ''}`);
    this.name = 'HttpError';
  }
}

interface RawResponse {
  status: number;
  contentType: string | null;
  text: string;
}

function isProblem(body: unknown): body is ProblemDetails {
  return typeof body === 'object' && body !== null && ('title' in body || 'type' in body || 'status' in body);
}

function parseBody(res: RawResponse): unknown {
  if (res.status === 204 || res.text.length === 0) {
    return undefined;
  }
  const ct = res.contentType ?? '';
  if (ct.includes('json')) {
    try {
      return JSON.parse(res.text) as unknown;
    } catch {
      return res.text;
    }
  }
  return res.text;
}

function toResult<T>(res: RawResponse, url: string): T {
  return unwrapApiResponse<T>(res.status, parseBody(res), url);
}

/**
 * HTTP client của chat-core (thay HttpClient + authInterceptor của Angular, ADR-0026).
 *  - `path`: URL tuyệt đối (`http(s)://…`), đã có `apiBaseUrl` ở đầu, hoặc đường dẫn (`/api/...`) → tự thêm `apiBaseUrl`.
 *  - Request tới API chat tự gắn `Authorization: Bearer` + `X-App-Type`; 401 → xin token mới (`forceRefresh`) và thử lại
 *    1 lần; lần thử lại vẫn 401 → `AuthTokenProvider.markExpired()` (bridge gửi `auth:expired` cho native).
 *  - Trả `Promise<T>` = `data` của ApiResponse (null / thân rỗng → `undefined`); lỗi → ném `HttpError { status, problem?, body }`
 *    với `problem.title` = message, `problem.code` = errorCode.
 */
export class ChatHttp {
  private readonly config = inject(CHAT_CONFIG);
  private readonly auth = inject(AuthTokenProvider);

  get<T>(path: string, opts?: HttpOptions): Promise<T> {
    return this.request<T>('GET', path, undefined, opts);
  }

  post<T>(path: string, body?: unknown, opts?: HttpOptions): Promise<T> {
    return this.request<T>('POST', path, body, opts);
  }

  put<T>(path: string, body?: unknown, opts?: HttpOptions): Promise<T> {
    return this.request<T>('PUT', path, body, opts);
  }

  delete<T>(path: string, opts?: HttpOptions): Promise<T> {
    return this.request<T>('DELETE', path, undefined, opts);
  }

  /** POST multipart có tiến độ (XMLHttpRequest — fetch không báo tiến độ gửi). */
  upload<T>(path: string, form: FormData, opts: UploadOptions = {}): Promise<T> {
    const url = this.buildUrl(path, opts.params);
    return this.withAuth(url, (headers) => this.sendXhr(url, form, { ...opts.headers, ...headers }, opts)).then((res) =>
      toResult<T>(res, url),
    );
  }

  async request<T>(method: string, path: string, body?: unknown, opts: HttpOptions = {}): Promise<T> {
    const url = this.buildUrl(path, opts.params);
    const baseHeaders: Record<string, string> = { Accept: 'application/json, text/plain, */*', ...opts.headers };
    let payload: BodyInit | undefined;
    if (body !== undefined && body !== null) {
      if (body instanceof FormData || body instanceof Blob || body instanceof URLSearchParams || typeof body === 'string') {
        payload = body;
      } else {
        payload = JSON.stringify(body);
        if (!Object.keys(baseHeaders).some((k) => k.toLowerCase() === 'content-type')) {
          baseHeaders['Content-Type'] = 'application/json';
        }
      }
    }
    const res = await this.withAuth(url, async (authHeaders) => {
      let r: Response;
      try {
        r = await fetch(url, { method, headers: { ...baseHeaders, ...authHeaders }, body: payload, signal: opts.signal });
      } catch (err: unknown) {
        if (err instanceof DOMException && err.name === 'AbortError') {
          throw err;
        }
        throw new HttpError(0, err, undefined, url);
      }
      return { status: r.status, contentType: r.headers.get('content-type'), text: await r.text() } satisfies RawResponse;
    });
    return toResult<T>(res, url);
  }

  /** Ghép `apiBaseUrl` + query. */
  buildUrl(path: string, params?: Record<string, HttpParamValue>): string {
    const base = this.config.apiBaseUrl;
    let url = /^https?:\/\//i.test(path) || (base && path.startsWith(base)) ? path : `${base}${path.startsWith('/') ? '' : '/'}${path}`;
    if (params) {
      const qs = new URLSearchParams();
      for (const [k, v] of Object.entries(params)) {
        if (v !== null && v !== undefined) {
          qs.append(k, String(v));
        }
      }
      const s = qs.toString();
      if (s) {
        url += `${url.includes('?') ? '&' : '?'}${s}`;
      }
    }
    return url;
  }

  /** Như authInterceptor cũ: gắn token cho API chat, 401 → token mới + thử lại 1 lần, vẫn 401 → markExpired. */
  private async withAuth(url: string, send: (headers: Record<string, string>) => Promise<RawResponse>): Promise<RawResponse> {
    if (!isChatApiRequest(url, this.config)) {
      return send({});
    }
    const headersFor = (token: string): Record<string, string> => ({
      Authorization: `Bearer ${token}`,
      [APP_TYPE_HEADER]: this.config.appKey,
    });
    const first = await send(headersFor(await this.auth.getToken()));
    if (first.status !== 401) {
      return first;
    }
    const retry = await send(headersFor(await this.auth.getToken(true)));
    if (retry.status === 401) {
      this.auth.markExpired();
    }
    return retry;
  }

  private sendXhr(url: string, form: FormData, headers: Record<string, string>, opts: UploadOptions): Promise<RawResponse> {
    return new Promise<RawResponse>((resolve, reject) => {
      const xhr = new XMLHttpRequest();
      xhr.open('POST', url);
      for (const [k, v] of Object.entries(headers)) {
        xhr.setRequestHeader(k, v);
      }
      const onProgress = opts.onProgress;
      if (onProgress) {
        xhr.upload.onprogress = (ev: ProgressEvent) =>
          onProgress(ev.lengthComputable && ev.total ? Math.round((ev.loaded / ev.total) * 100) : 0);
      }
      const abort = (): void => xhr.abort();
      opts.signal?.addEventListener('abort', abort, { once: true });
      const done = (): void => opts.signal?.removeEventListener('abort', abort);
      xhr.onload = () => {
        done();
        resolve({ status: xhr.status, contentType: xhr.getResponseHeader('content-type'), text: xhr.responseText ?? '' });
      };
      xhr.onerror = () => {
        done();
        reject(new HttpError(0, null, undefined, url));
      };
      xhr.onabort = () => {
        done();
        reject(new DOMException('Upload bị huỷ.', 'AbortError'));
      };
      xhr.send(form);
    });
  }
}

/** Chỉ gắn token cho request tới API chat (không rò token sang domain khác). */
export function isChatApiRequest(url: string, config: Pick<ChatConfig, 'apiBaseUrl'>): boolean {
  if (config.apiBaseUrl && url.startsWith(config.apiBaseUrl)) {
    return true;
  }
  return url.startsWith('/api/') || url.startsWith('api/');
}
