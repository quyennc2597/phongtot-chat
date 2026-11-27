import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { AppType, type MessageTemplateDto, TemplateKind, roleLabel } from '@phongtot/chat-core';
import { AdminStore } from '../../core/admin.store';

interface TabDef {
  kind: TemplateKind;
  label: string;
  intro: string;
  /** Câu hỏi gợi ý / lời chào: chỉ một ô nội dung (tên = nội dung rút gọn). */
  bodyOnly: boolean;
  bodyLabel: string;
  bodyMax: number;
  targetLabel: string;
  targets: readonly { value: AppType | null; label: string }[];
}

const TABS: readonly TabDef[] = [
  {
    kind: TemplateKind.AdminReply,
    label: 'Mẫu tin admin',
    intro: 'Mẫu tin dùng khi nhắn với tư cách Phòng Tốt Hỗ trợ — hiện ở hàng "Mẫu tin:" của ô soạn tin admin, lọc theo người nhận.',
    bodyOnly: false,
    bodyLabel: 'Nội dung',
    bodyMax: 2000,
    targetLabel: 'Dành cho người nhận',
    targets: [
      { value: null, label: 'Mọi người nhận' },
      { value: AppType.Customer, label: 'Khách hàng' },
      { value: AppType.Broker, label: 'Môi giới' },
      { value: AppType.Host, label: 'Chủ nhà' },
    ],
  },
  {
    kind: TemplateKind.QuickQuestion,
    label: 'Câu hỏi gợi ý',
    intro: 'Danh sách câu trả lời / câu hỏi mặc định hiện thành chip trên ô soạn tin của người dùng — bấm là gửi ngay.',
    bodyOnly: true,
    bodyLabel: 'Câu hỏi (tối đa 150 ký tự)',
    bodyMax: 150,
    targetLabel: 'Hiện cho',
    targets: [
      { value: AppType.Customer, label: 'Khách hàng' },
      { value: AppType.Broker, label: 'Môi giới' },
      { value: AppType.Host, label: 'Chủ nhà' },
      { value: null, label: 'Mọi người dùng' },
    ],
  },
  {
    kind: TemplateKind.Greeting,
    label: 'Lời chào',
    intro:
      'Lời chào mở đầu hiện ở đầu cuộc trò chuyện khi khách mở chat (không lưu thành tin). Viết {ten} để chèn tên người mở chat. ' +
      'Môi giới / chủ nhà có thể đặt lời chào riêng (ưu tiên hơn lời chào mặc định ở đây).',
    bodyOnly: true,
    bodyLabel: 'Lời chào (tối đa 500 ký tự)',
    bodyMax: 500,
    targetLabel: 'Lời chào của',
    targets: [
      { value: AppType.Admin, label: 'Phòng Tốt Hỗ trợ' },
      { value: AppType.Broker, label: 'Môi giới (mặc định)' },
      { value: AppType.Host, label: 'Chủ nhà (mặc định)' },
    ],
  },
];

/**
 * Trang "Mẫu tin" (admin) — ADR-0025: 3 tab dùng chung một biểu mẫu:
 * mẫu tin admin · câu hỏi gợi ý cho khách / môi giới / chủ nhà · lời chào mặc định (Phòng Tốt Hỗ trợ, môi giới, chủ nhà).
 */
@Component({
  selector: 'pt-templates-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <div class="page">
      <h1>Mẫu tin nhắn</h1>
      <div class="tabs" role="tablist" aria-label="Loại mẫu tin">
        @for (t of tabs; track t.kind) {
          <button
            type="button"
            role="tab"
            class="tab"
            [class.active]="tab().kind === t.kind"
            [attr.aria-selected]="tab().kind === t.kind"
            (click)="selectTab(t)"
          >
            {{ t.label }} · {{ countOf(t.kind) }}
          </button>
        }
      </div>
      <p class="sub">{{ tab().intro }}</p>

      <ul class="list">
        @for (t of items(); track t.id) {
          <li [class.off]="!t.isActive">
            <div class="info">
              @if (!tab().bodyOnly) {
                <strong>{{ t.title }}</strong> ·
              }
              <span>{{ targetText(t) }}</span>
              <small>{{ t.body }}</small>
            </div>
            <button type="button" class="pt-btn" [attr.aria-label]="'Sửa ' + t.title" (click)="edit(t)">Sửa</button>
          </li>
        } @empty {
          <li>Chưa có mục nào.</li>
        }
      </ul>

      <form class="card" (submit)="$event.preventDefault(); save()">
        <h2>{{ editingId() === null ? 'Thêm' : 'Sửa' }} — {{ tab().label.toLowerCase() }}</h2>
        @if (!tab().bodyOnly) {
          <label for="tp-title">Tên mẫu (hiện trên chip)</label>
          <input #ti id="tp-title" type="text" maxlength="60" [value]="title()" (input)="title.set(ti.value)" />
        }
        <label for="tp-target">{{ tab().targetLabel }}</label>
        <select #tg id="tp-target" (change)="target.set(parseTarget(tg.value))">
          @for (o of tab().targets; track o.label) {
            <option [value]="o.value ?? ''" [selected]="target() === o.value">{{ o.label }}</option>
          }
        </select>
        <label for="tp-body">{{ tab().bodyLabel }}</label>
        <textarea
          #bo
          id="tp-body"
          [attr.rows]="tab().bodyOnly ? 2 : 4"
          [attr.maxlength]="tab().bodyMax"
          [value]="body()"
          (input)="body.set(bo.value)"
        ></textarea>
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
  styles: `
    .tabs {
      display: flex;
      flex-wrap: wrap;
      gap: var(--pt-space-2);
      margin-top: var(--pt-space-3);
    }

    .tab {
      min-height: var(--pt-touch);
      padding: 0 var(--pt-space-4);
      border: 1px solid var(--pt-border);
      border-radius: var(--pt-radius-chip);
      font-size: var(--pt-fs-sub);
      color: var(--pt-ink);
      background: var(--pt-surface);
    }

    .tab.active {
      border-color: var(--pt-navy);
      font-weight: var(--pt-fw-semibold);
      color: var(--pt-on-accent);
      background: var(--pt-navy);
    }
  `,
})
export class TemplatesPage {
  private readonly admin = inject(AdminStore);

  protected readonly tabs = TABS;
  protected readonly tab = signal<TabDef>(TABS[0] as TabDef);

  protected readonly items = computed(() =>
    this.admin
      .templates()
      .filter((t) => (t.kind ?? TemplateKind.AdminReply) === this.tab().kind)
      .sort((a, b) => a.sortOrder - b.sortOrder),
  );
  protected readonly editingId = signal<number | null>(null);
  protected readonly title = signal('');
  protected readonly body = signal('');
  protected readonly target = signal<AppType | null>(null);
  protected readonly active = signal(true);
  protected readonly message = signal<string | null>(null);
  protected readonly canSave = computed(() => this.body().trim().length > 0 && (this.tab().bodyOnly || this.title().trim().length > 0));

  protected countOf(kind: TemplateKind): number {
    return this.admin.templates().filter((t) => (t.kind ?? TemplateKind.AdminReply) === kind).length;
  }

  protected selectTab(t: TabDef): void {
    this.tab.set(t);
    this.reset();
    this.message.set(null);
  }

  protected targetText(t: MessageTemplateDto): string {
    const o = this.tab().targets.find((x) => x.value === (t.targetAppType ?? null));
    return o?.label ?? (t.targetAppType ? roleLabel(t.targetAppType, true) : 'Mọi người');
  }

  protected parseTarget(value: string): AppType | null {
    const n = Number(value);
    return value !== '' && (n === AppType.Customer || n === AppType.Broker || n === AppType.Host || n === AppType.Admin) ? n : null;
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
    this.target.set(this.tab().targets[0]?.value ?? null);
    this.active.set(true);
  }

  protected async save(): Promise<void> {
    if (!this.canSave()) return;
    const tab = this.tab();
    const id = this.editingId();
    const existing = id === null ? undefined : this.items().find((t) => t.id === id);
    const body = this.body().trim();
    // Câu hỏi gợi ý / lời chào: tên = nội dung rút gọn (tên chỉ để hiện trong danh sách).
    const title = tab.bodyOnly ? (body.length > 60 ? `${body.slice(0, 57)}…` : body) : this.title().trim();
    try {
      await this.admin.saveTemplate(id, {
        title,
        body,
        targetAppType: this.target(),
        isActive: this.active(),
        sortOrder: existing?.sortOrder ?? this.items().length + 1,
        kind: tab.kind,
      });
      this.message.set('Đã lưu.');
      this.reset();
    } catch {
      this.message.set('Lưu thất bại. Kiểm tra nội dung và thử lại.');
    }
  }
}
