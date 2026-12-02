# ADR-0026: Chuyển frontend từ Angular 20 sang Vue 3

- Trạng thái: **Chấp nhận** (26/11/2026). Người dùng: "lựa chọn công nghệ rồi nên bạn đổi cho tôi sang vuejs đi". Thay ADR-0011 (Angular CLI).
- Không đổi: backend .NET 8, một app gộp (ADR-0020: chat-web ở `/`, admin ở `/admin/`, đường dẫn build `frontend/dist/<app>/browser`
  và `dist/release/<app>/browser`), pt-bridge (TS thuần), design-tokens (SCSS + `var(--pt-*)`), hợp đồng WebView, API.

## Công nghệ
Vue 3.5 (`<script setup lang="ts">`, SFC `.vue`), Vite 6 (`@vitejs/plugin-vue`), vue-router 4, vue-tsc (typecheck), vitest + @vue/test-utils,
eslint-plugin-vue, Sass (`sass-embedded`). Không dùng Pinia: store của chat-core giữ nguyên dạng lớp singleton (xem dưới).
Không còn RxJS, `@angular/*`, `@angular/cdk`.

## Cấu trúc (giữ nguyên thư mục, ranh giới lib như cũ)
| Lib / app | Vai trò | Ghi chú Vue |
|---|---|---|
| `libs/chat-core` | type:data — store, API, realtime, auth, offline, upload, view-mapper | TS thuần + `reactivity.ts` + `di.ts`, không file `.vue` |
| `libs/chat-ui` | type:ui — component hiển thị (props/emits, không gọi service) | `PtXxx.vue`, chỉ import design-tokens |
| `libs/chat-feature` | type:feature — khung chat dùng chung (`PtChatThread`), màn đăng nhập | ghép chat-core + chat-ui |
| `apps/chat-web`, `apps/admin` | trang, router, khởi động | `index.html` ở gốc app, `vite.config.ts` |

Cấu hình chung: `frontend/vite.shared.ts` (alias `@phongtot/*`, SCSS `loadPaths` = design-tokens, proxy dev tới :5080).

## Quy ước chuyển đổi (hợp đồng giữa các lib)
1. **State** — `libs/chat-core/src/reactivity.ts`: `signal / computed / effect / untracked` (API như Angular, chạy trên `shallowRef`/`computed`/
   `watchEffect` của Vue). Store đọc bằng lời gọi hàm `store.items()`; trong template Vue gọi trực tiếp `store.items()` vẫn được theo dõi.
   Cập nhật bất biến (`set`/`update`), không sửa mảng tại chỗ.
2. **DI** — `libs/chat-core/src/di.ts`: `inject(Class)` (singleton lười, constructor không tham số), `InjectionToken<T>`, `provide(token, value)`,
   `resetInjector()` cho test. Lớp bỏ `@Injectable`, giữ `private readonly api = inject(ChatApiService)`. Component Vue gọi `inject()` này
   trong `<script setup>`. `provideChatCore(config)` → hàm thường, gọi trước `createApp`.
3. **HTTP** — bỏ HttpClient/RxJS. `ChatHttp` (chat-core, `inject(ChatHttp)`): `get<T>(path, opts?)`, `post<T>(path, body?, opts?)`,
   `put<T>`, `delete<T>`; `opts = { params?: Record<string, string | number | boolean | null | undefined>, headers?: Record<string,string>,
   signal?: AbortSignal }` (param null/undefined bị bỏ). Trả `Promise<T>` (204 → `undefined`). Tự gắn `Authorization` + `X-App-Type`
   (thay authInterceptor), tự thử lại 1 lần sau khi làm mới token khi 401 (như cũ). Lỗi → ném `HttpError { status, problem?, body }`
   (`problem` = ProblemDetails nếu có). Mọi method của `ChatApiService` (và `AdminApiService`) **giữ tên, trả Promise** — bỏ `firstValueFrom`.
4. **Sự kiện** — thay `Subject/Observable`: `on(listener) => () => void` (trả hàm huỷ đăng ký).
5. **Component** — mỗi component Angular `XxxComponent` (`pt-xxx`) → `PtXxx.vue` cùng thư mục, export từ `index.ts` của lib dưới tên `PtXxx`
   (vd. `PtComposer`, `PtMessageList`, `PtChatThread`, `PtLoginPage`, `PtIcon`); trang `XxxPage` → `XxxPage.vue`.
   - `input()` → `defineProps` **cùng tên camelCase, cùng kiểu, cùng giá trị mặc định**; `input.required` → prop bắt buộc.
   - `output('x')` → `defineEmits` **cùng tên camelCase** (`emit('keywordChange', v)`; cha nghe `@keyword-change` hoặc `@keywordChange`).
   - `model()` → `defineModel`.
   - `<ng-content select="[abc]">` → slot tên `abc`; `<ng-content>` → slot mặc định.
   - Method cha gọi qua `viewChild` → `defineExpose` cùng tên.
   - `@if/@for/@switch` → `v-if/v-for/v-else`; `[class.x]` → `:class`; `[attr.x]` → `:x`; `(click)` → `@click`.
   - `host: {...}` → thuộc tính/class trên phần tử gốc; `:host` → class gốc của component (style `scoped`).
   - `@angular/cdk` virtual scroll → danh sách thường (`content-visibility: auto`) hoặc tự viết; FocusTrap → tự viết trong chat-ui.
   - **Giữ nguyên DOM quan sát được**: id, class, `aria-*`, `role`, chữ hiển thị, placeholder → bộ E2E `tools/e2e-realtime` chạy lại không sửa.
6. **Style** — `<style scoped lang="scss">`, chỉ màu `var(--pt-*)` (stylelint quét cả `.vue`). Style từng dùng `::ng-deep` → `:deep()`.
7. **Router** — chat-web: `createWebHashHistory()` (giữ `#/`, `#/c/{id}`, `#/mau-tin`); admin: `createWebHistory('/admin/')`.
   Lazy route = `() => import('./X.vue')`.
8. **Dev mode** — `isDevMode()` của chat-core (`import.meta.env.MODE !== 'production'`).
9. **Web component** — `<pt-chat app="customer">` bằng `defineCustomElement` (Vue), `npm run build:element` → `dist/chat-web-element/main.js`.

## Lệnh
`npm run start:chat-web` (4200) · `start:admin` (4300) · `build:host:dev` (VS F5) · `build:host` (publish) · `typecheck` · `lint` · `test` · `stylelint`.

## Kiểm chứng (27/11/2026)
Làm song song bởi 3 agent (A: chat-core · B: chat-ui · C: chat-feature + 2 app) theo hợp đồng ở trên, rồi tích hợp.
- `vue-tsc` 0 lỗi · `eslint .` sạch · `stylelint "**/*.{scss,vue}"` sạch · vitest 72/72 (chat-core 61, chat-ui 11) + pt-bridge 109/109.
- Build production: tải đầu chat-web ≈ 390 kB (bản Angular ≈ 500 kB); `build:element` ra `dist/chat-web-element/main.js` (+ file CSS, trang host phải nạp).
- E2E Chrome thật trên app .NET gộp (không sửa selector): realtime 25/25 (+1 cảnh báo môi trường: ảnh cũ nằm ở storage của instance khác),
  đăng nhập 13/13, khách bắt đầu chat 7/7, mẫu tin 10/10, responsive 32/32.
- Sửa kèm: `pt-bridge/vitest.config.ts` tắt `localStorage` riêng của Node ≥ 25; bộ E2E luôn gửi `name` khi xin `/dev/token`
  (thiếu `name` → backend dev lấy userId làm tên và ghi đè tên tài khoản seed trong DB dev).
