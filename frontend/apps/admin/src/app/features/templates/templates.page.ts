import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { AppType, type MessageTemplateDto, roleLabel } from '@phongtot/chat-core';
import { AdminStore } from '../../core/admin.store';

/** Quản lý mẫu tin (GET/POST/PUT /api/admin/templates) — hiện ở hàng "Mẫu tin:" của composer và modal "Nhắn tin mới". */
@Component({
  selector: 'pt-templates-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <div class="page">
      <h1>Mẫu tin nhắn</h1>
      <p class="sub">Mẫu tin dùng khi nhắn với tư cách Phòng Tốt Hỗ trợ, lọc theo loại người nhận.</p>
      <ul class="list">
        @for (t of templates(); track t.id) {
          <li [class.off]="!t.isActive">
            <div class="info">
              <strong>{{ t.title }}</strong> · <span>{{ audienceLabel(t) }}</span>
              <small>{{ t.body }}</small>
            </div>
            <button type="button" class="pt-btn" [attr.aria-label]="'Sửa mẫu ' + t.title" (click)="edit(t)">Sửa</button>
          </li>
        } @empty {
          <li>Chưa có mẫu tin nào.</li>
        }
      </ul>

      <form class="card" (submit)="$event.preventDefault(); save()">
        <h2>{{ editingId() === null ? 'Thêm mẫu tin' : 'Sửa mẫu tin' }}</h2>
        <label for="tp-title">Tên mẫu (hiện trên chip)</label>
        <input #ti id="tp-title" type="text" maxlength="60" [value]="title()" (input)="title.set(ti.value)" />
        <label for="tp-target">Dành cho</label>
        <select #tg id="tp-target" (change)="target.set(parseTarget(tg.value))">
          <option value="" [selected]="target() === null">Mọi người nhận</option>
          <option [value]="customer" [selected]="target() === customer">Khách hàng</option>
          <option [value]="broker" [selected]="target() === broker">Môi giới</option>
          <option [value]="host" [selected]="target() === host">Chủ nhà</option>
        </select>
        <label for="tp-body">Nội dung</label>
        <textarea #bo id="tp-body" rows="4" maxlength="2000" [value]="body()" (input)="body.set(bo.value)"></textarea>
        <label class="radio">
          <input type="checkbox" [checked]="active()" (change)="active.set(!active())" />
          Đang dùng
        </label>
        @if (message(); as m) {
          <p class="msg" role="status">{{ m }}</p>
        }
        <div class="actions">
          @if (editingId() !== null) {
            <button type="button" class="pt-btn" (click)="reset()">Hủy</button>
          }
          <button type="submit" class="pt-btn pt-btn--primary" [disabled]="!canSave()">Lưu</button>
        </div>
      </form>
    </div>
  `,
  styleUrl: '../broadcasts/admin-form.scss',
})
export class TemplatesPage {
  private readonly admin = inject(AdminStore);

  protected readonly customer = AppType.Customer;
  protected readonly broker = AppType.Broker;
  protected readonly host = AppType.Host;

  protected readonly templates = computed(() => [...this.admin.templates()].sort((a, b) => a.sortOrder - b.sortOrder));
  protected readonly editingId = signal<number | null>(null);
  protected readonly title = signal('');
  protected readonly body = signal('');
  protected readonly target = signal<AppType | null>(null);
  protected readonly active = signal(true);
  protected readonly message = signal<string | null>(null);
  protected readonly canSave = computed(() => this.title().trim().length > 0 && this.body().trim().length > 0);

  protected audienceLabel(t: MessageTemplateDto): string {
    return t.targetAppType ? roleLabel(t.targetAppType, true) : 'Mọi người nhận';
  }

  protected parseTarget(value: string): AppType | null {
    const n = Number(value);
    return n === AppType.Customer || n === AppType.Broker || n === AppType.Host ? n : null;
  }

  protected edit(t: MessageTemplateDto): void {
    this.editingId.set(t.id);
    this.title.set(t.title);
    this.body.set(t.body);
    this.target.set(t.targetAppType ?? null);
    this.active.set(t.isActive);
  }

  protected reset(): void {
    this.editingId.set(null);
    this.title.set('');
    this.body.set('');
    this.target.set(null);
    this.active.set(true);
  }

  protected async save(): Promise<void> {
    if (!this.canSave()) return;
    const id = this.editingId();
    const existing = id === null ? undefined : this.admin.templates().find((t) => t.id === id);
    try {
      await this.admin.saveTemplate(id, {
        title: this.title().trim(),
        body: this.body().trim(),
        targetAppType: this.target(),
        isActive: this.active(),
        sortOrder: existing?.sortOrder ?? this.admin.templates().length + 1,
      });
      this.message.set('Đã lưu mẫu tin.');
      this.reset();
    } catch {
      this.message.set('Lưu mẫu tin thất bại.');
    }
  }
}
