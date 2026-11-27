import { ChangeDetectionStrategy, Component, type ElementRef, computed, effect, inject, signal, untracked, viewChild } from '@angular/core';
import { Router } from '@angular/router';
import { type MessageTemplateDto, TemplateStore } from '@phongtot/chat-core';
import { PtIconComponent } from '@phongtot/chat-ui';

const MAX_TEMPLATES = 50;

/**
 * "Mẫu tin của tôi" (môi giới / chủ nhà) — ADR-0025:
 *  - Lời chào: hiện cho người mở chat với mình (đầu cuộc trò chuyện, không lưu thành tin); trống → lời chào mặc định của Phòng Tốt.
 *  - Mẫu tin: hiện ở hàng "Mẫu tin:" trên ô soạn tin, bấm để chèn rồi sửa trước khi gửi. Chỉ mình thấy.
 */
@Component({
  selector: 'pt-my-templates-page',
  imports: [PtIconComponent],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <div class="page">
      <header class="head">
        <button type="button" class="icon-btn" aria-label="Quay lại tin nhắn" (click)="back()">
          <pt-icon name="chevron-left" />
        </button>
        <h1>Mẫu tin của tôi</h1>
      </header>

      @if (!store.loaded()) {
        <p class="muted">Đang tải…</p>
      } @else if (!store.canManage()) {
        <p class="muted">Chỉ môi giới và chủ nhà được tạo mẫu tin riêng.</p>
      } @else {
        <section class="card" aria-labelledby="greet-title">
          <h2 id="greet-title">Lời chào</h2>
          <p class="hint">
            Hiện ở đầu cuộc trò chuyện khi khách mở chat với bạn (không tính là tin đã gửi). Viết <code>{{ '{ten}' }}</code> để chèn tên
            khách. Để trống → dùng lời chào mặc định của Phòng Tốt.
          </p>
          <label for="mt-greeting" class="pt-visually-hidden">Lời chào</label>
          <textarea
            #greet
            id="mt-greeting"
            rows="3"
            maxlength="500"
            placeholder="Ví dụ: Chào {ten}, mình là Tuấn — môi giới khu Mỹ Đình. Bạn cần tư vấn phòng nào cứ nhắn mình nhé!"
            [value]="greeting()"
            (input)="greeting.set(greet.value)"
          ></textarea>
          <div class="row-actions">
            <button type="button" class="pt-btn pt-btn--primary" [disabled]="busy()" (click)="saveGreeting()">Lưu lời chào</button>
          </div>
        </section>

        <section class="card" aria-labelledby="tpl-title">
          <h2 id="tpl-title">Mẫu tin ({{ store.templates().length }}/{{ max }})</h2>
          <p class="hint">Hiện ở hàng "Mẫu tin:" trên ô soạn tin — bấm để chèn nội dung, sửa rồi gửi. Chỉ bạn thấy.</p>
          <ul class="list">
            @for (t of store.templates(); track t.id) {
              <li>
                <div class="info">
                  <strong>{{ t.title }}</strong>
                  <small>{{ t.body }}</small>
                </div>
                <div class="item-actions">
                  <button type="button" class="pt-btn" [attr.aria-label]="'Sửa mẫu ' + t.title" (click)="edit(t)">Sửa</button>
                  <button type="button" class="pt-btn danger" [attr.aria-label]="'Xoá mẫu ' + t.title" (click)="remove(t)">Xoá</button>
                </div>
              </li>
            } @empty {
              <li class="muted">Chưa có mẫu tin nào.</li>
            }
          </ul>

          <form class="form" (submit)="$event.preventDefault(); save()">
            <h3>{{ editingId() === null ? 'Thêm mẫu tin' : 'Sửa mẫu tin' }}</h3>
            <label for="mt-title">Tên mẫu (hiện trên chip)</label>
            <input
              #ti
              id="mt-title"
              type="text"
              maxlength="60"
              placeholder="Ví dụ: Báo giá"
              [value]="title()"
              (input)="title.set(ti.value)"
            />
            <label for="mt-body">Nội dung</label>
            <textarea
              #bo
              id="mt-body"
              rows="4"
              maxlength="2000"
              placeholder="Ví dụ: Phòng giá 3,5 triệu/tháng, điện 3.800đ/số, nước 100k/người. Bạn muốn hẹn xem lúc nào ạ?"
              [value]="body()"
              (input)="body.set(bo.value)"
            ></textarea>
            <div class="row-actions">
              @if (editingId() !== null) {
                <button type="button" class="pt-btn" (click)="reset()">Huỷ</button>
              }
              <button type="submit" class="pt-btn pt-btn--primary" [disabled]="!canSave() || busy()">Lưu mẫu tin</button>
            </div>
          </form>
        </section>
      }

      @if (message(); as m) {
        <p class="toast" role="status">{{ m }}</p>
      }
    </div>
  `,
  styles: `
    :host {
      display: block;
      flex: 1;
      min-height: 0;
      overflow-y: auto;
      background: var(--pt-bg);
    }

    .page {
      display: flex;
      flex-direction: column;
      gap: var(--pt-space-4);
      width: min(760px, 100%);
      margin: 0 auto;
      padding: var(--pt-space-4);
    }

    .head {
      display: flex;
      gap: var(--pt-space-2);
      align-items: center;
    }

    h1 {
      font-family: var(--pt-font-heading);
      font-size: var(--pt-fs-h1-web);
      font-weight: var(--pt-fw-bold);
    }

    .icon-btn {
      display: inline-flex;
      align-items: center;
      justify-content: center;
      width: var(--pt-touch);
      height: var(--pt-touch);
      padding: 0;
      border: 0;
      border-radius: 50%;
      color: var(--pt-ink);
      background: none;
    }

    .card {
      display: flex;
      flex-direction: column;
      gap: var(--pt-space-2);
      padding: var(--pt-space-4);
      border: 1px solid var(--pt-border);
      border-radius: var(--pt-radius-panel);
      background: var(--pt-surface);
    }

    h2 {
      font-size: var(--pt-fs-name);
      font-weight: var(--pt-fw-semibold);
    }

    h3 {
      margin-top: var(--pt-space-2);
      font-size: var(--pt-fs-body);
      font-weight: var(--pt-fw-semibold);
    }

    .hint,
    .muted {
      font-size: var(--pt-fs-sub);
      color: var(--pt-muted);
    }

    .form {
      display: flex;
      flex-direction: column;
      gap: var(--pt-space-2);
      padding-top: var(--pt-space-3);
      border-top: 1px solid var(--pt-divider);
    }

    label {
      font-size: var(--pt-fs-sub);
      font-weight: var(--pt-fw-medium);
    }

    input,
    textarea {
      width: 100%;
      padding: var(--pt-space-2) var(--pt-space-3);
      border: 1px solid var(--pt-border);
      border-radius: var(--pt-radius-input);
      font: inherit;
      color: var(--pt-ink);
      background: var(--pt-surface);
    }

    input {
      height: var(--pt-touch);
    }

    textarea {
      resize: vertical;
    }

    .list {
      display: flex;
      flex-direction: column;
      margin: 0;
      padding: 0;
      list-style: none;
    }

    .list li {
      display: flex;
      gap: var(--pt-space-3);
      align-items: center;
      padding: var(--pt-space-3) 0;
      border-bottom: 1px solid var(--pt-divider);
    }

    .info {
      display: flex;
      flex: 1;
      flex-direction: column;
      gap: 2px;
      min-width: 0;
    }

    .info small {
      overflow: hidden;
      font-size: var(--pt-fs-sub);
      color: var(--pt-muted);
      white-space: nowrap;
      text-overflow: ellipsis;
    }

    .item-actions,
    .row-actions {
      display: flex;
      flex-wrap: wrap;
      gap: var(--pt-space-2);
      justify-content: flex-end;
    }

    .danger {
      color: var(--pt-danger-fg);
    }

    .toast {
      position: fixed;
      bottom: var(--pt-space-6);
      left: 50%;
      z-index: 50;
      padding: var(--pt-space-2) var(--pt-space-4);
      border-radius: var(--pt-radius-pill);
      font-size: var(--pt-fs-sub);
      color: var(--pt-on-accent);
      background: var(--pt-ink);
      transform: translateX(-50%);
    }

    @media (width < 768px) {
      .list li {
        flex-direction: column;
        align-items: stretch;
      }
    }
  `,
})
export class MyTemplatesPage {
  protected readonly store = inject(TemplateStore);
  private readonly router = inject(Router);

  protected readonly max = MAX_TEMPLATES;
  protected readonly greeting = signal('');
  protected readonly editingId = signal<number | null>(null);
  protected readonly title = signal('');
  protected readonly body = signal('');
  protected readonly busy = signal(false);
  protected readonly message = signal<string | null>(null);
  protected readonly canSave = computed(() => this.title().trim().length > 0 && this.body().trim().length > 0);

  private readonly titleInput = viewChild<ElementRef<HTMLInputElement>>('ti');

  constructor() {
    if (!this.store.loaded()) {
      void this.store.load();
    }
    // Đổ lời chào đã lưu vào ô soạn khi tải xong.
    effect(() => {
      const g = this.store.greeting();
      untracked(() => this.greeting.set(g ?? ''));
    });
  }

  protected back(): void {
    void this.router.navigate(['/']);
  }

  protected edit(t: MessageTemplateDto): void {
    this.editingId.set(t.id);
    this.title.set(t.title);
    this.body.set(t.body);
    setTimeout(() => this.titleInput()?.nativeElement.focus(), 0);
  }

  protected reset(): void {
    this.editingId.set(null);
    this.title.set('');
    this.body.set('');
  }

  protected async save(): Promise<void> {
    if (!this.canSave()) return;
    await this.run(async () => {
      await this.store.save(this.editingId(), { title: this.title().trim(), body: this.body().trim() });
      this.reset();
    }, 'Đã lưu mẫu tin.');
  }

  protected async remove(t: MessageTemplateDto): Promise<void> {
    await this.run(() => this.store.remove(t.id), `Đã xoá "${t.title}".`);
    if (this.editingId() === t.id) this.reset();
  }

  protected async saveGreeting(): Promise<void> {
    await this.run(() => this.store.saveGreeting(this.greeting()), this.greeting().trim() ? 'Đã lưu lời chào.' : 'Đã bỏ lời chào riêng.');
  }

  private async run(action: () => Promise<void>, ok: string): Promise<void> {
    this.busy.set(true);
    try {
      await action();
      this.flash(ok);
    } catch {
      this.flash('Thao tác thất bại. Vui lòng thử lại.');
    } finally {
      this.busy.set(false);
    }
  }

  private flash(text: string): void {
    this.message.set(text);
    setTimeout(() => {
      if (this.message() === text) this.message.set(null);
    }, 3000);
  }
}
