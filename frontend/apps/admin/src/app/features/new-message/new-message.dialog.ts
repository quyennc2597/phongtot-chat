import { A11yModule } from '@angular/cdk/a11y';
import { ChangeDetectionStrategy, Component, DestroyRef, computed, effect, inject, output, signal, untracked } from '@angular/core';
import { AppType, ContextType, type ParticipantDto, initialsOf, roleKind } from '@phongtot/chat-core';
import { AvatarComponent, PtIconComponent } from '@phongtot/chat-ui';
import { AdminStore, type RoomOption } from '../../core/admin.store';

type TargetType = typeof AppType.Customer | typeof AppType.Broker | typeof AppType.Host;

interface TargetOption {
  value: TargetType;
  title: string;
  sub: string;
  placeholder: string;
  typeLabel: string;
}

interface TemplateChip {
  key: string;
  label: string;
  body: string;
}

/** Mẫu tin mặc định theo loại người nhận (dùng khi chưa cấu hình mẫu ở /templates). */
const DEFAULT_TEMPLATES: Readonly<Record<TargetType, readonly TemplateChip[]>> = {
  [AppType.Customer]: [
    {
      key: 'c1',
      label: 'Hướng dẫn đặt cọc',
      body: 'Chào {ten}, em là nhân viên Phòng Tốt Hỗ trợ. Anh/chị vui lòng đặt cọc qua app Phòng Tốt để được bảo vệ quyền lợi nhé.',
    },
    { key: 'c2', label: 'Ưu đãi tải app', body: 'Chào {ten}, Phòng Tốt gửi anh/chị mã ưu đãi khi đặt phòng qua app.' },
  ],
  [AppType.Broker]: [
    {
      key: 'b1',
      label: 'Nhắc quy định',
      body: 'Chào {ten}, Phòng Tốt nhắc anh/chị hướng dẫn khách đặt cọc qua app, không nhận cọc trực tiếp.',
    },
    { key: 'b2', label: 'Xác minh hồ sơ', body: 'Chào {ten}, Phòng Tốt cần anh/chị bổ sung hồ sơ môi giới để hoàn tất xác minh.' },
  ],
  [AppType.Host]: [
    {
      key: 'h1',
      label: 'Nhắc đặt cọc qua app',
      body: 'Chào {ten}, em là nhân viên Phòng Tốt Hỗ trợ. Hệ thống ghi nhận khách đề nghị chuyển cọc trực tiếp cho chị...',
    },
    { key: 'h2', label: 'Xác minh giấy tờ', body: 'Chào {ten}, Phòng Tốt cần chị bổ sung giấy tờ sở hữu để xác minh tòa nhà.' },
    {
      key: 'h3',
      label: 'Cập nhật chính sách',
      body: 'Chào {ten}, Phòng Tốt cập nhật chính sách mới dành cho chủ nhà, chị xem giúp em nhé.',
    },
  ],
};

/**
 * Modal "Nhắn tin mới" (AdminNewMessage.png): 640px trên nền tối 45%.
 * 1. Gửi tới (radiogroup 3 thẻ) · 2. Chọn người nhận (chỉ 1) · 3. Gắn với phòng (không bắt buộc) · 4. Nội dung (mẫu + textarea).
 * Footer: "Gửi tới: Tên (Loại)", Hủy, "Bắt đầu trò chuyện" → POST /api/admin/conversations.
 */
@Component({
  selector: 'pt-new-message-dialog',
  imports: [A11yModule, AvatarComponent, PtIconComponent],
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './new-message.dialog.html',
  styleUrl: './new-message.dialog.scss',
})
export class NewMessageDialog {
  private readonly admin = inject(AdminStore);
  private searchTimer: ReturnType<typeof setTimeout> | null = null;
  private searchSeq = 0;

  readonly closed = output();
  readonly created = output<string>();

  protected readonly targets: readonly TargetOption[] = [
    {
      value: AppType.Customer,
      title: 'Khách hàng',
      sub: 'App Phòng tốt',
      placeholder: 'Tìm khách hàng theo tên, SĐT...',
      typeLabel: 'Khách hàng',
    },
    {
      value: AppType.Broker,
      title: 'Môi giới',
      sub: 'Phòng tốt for Pro',
      placeholder: 'Tìm môi giới theo tên, SĐT...',
      typeLabel: 'Môi giới',
    },
    {
      value: AppType.Host,
      title: 'Chủ nhà',
      sub: 'Phòng tốt for Host',
      placeholder: 'Tìm chủ nhà theo tên, tòa nhà...',
      typeLabel: 'Chủ nhà',
    },
  ];

  protected readonly target = signal<TargetType>(AppType.Host);
  protected readonly query = signal('');
  protected readonly results = signal<readonly ParticipantDto[]>([]);
  protected readonly searching = signal(false);
  protected readonly selected = signal<ParticipantDto | null>(null);
  protected readonly rooms = signal<readonly RoomOption[]>([]);
  /** Mã phòng nhập tay (khi phòng không có trong danh sách). */
  protected readonly manualRoom = signal('');
  protected readonly roomId = signal<string>('');
  protected readonly content = signal('');
  protected readonly submitting = signal(false);
  protected readonly error = signal<string | null>(null);

  protected readonly targetOption = computed(() => this.targets.find((t) => t.value === this.target()) ?? this.targets[0]);
  protected readonly templates = computed<readonly TemplateChip[]>(() => {
    const configured = this.admin.templatesFor(this.target());
    return configured.length > 0
      ? configured.map((t) => ({ key: String(t.id), label: t.title, body: t.body }))
      : DEFAULT_TEMPLATES[this.target()];
  });
  protected readonly canSubmit = computed(() => this.selected() !== null && this.content().trim().length > 0 && !this.submitting());

  constructor() {
    // Đổi loại người nhận → tìm lại, bỏ chọn.
    effect(() => {
      const t = this.target();
      untracked(() => {
        this.selected.set(null);
        this.rooms.set([]);
        this.roomId.set('');
        this.manualRoom.set('');
        this.search(t, this.query());
      });
    });
    inject(DestroyRef).onDestroy(() => {
      if (this.searchTimer) clearTimeout(this.searchTimer);
    });
  }

  protected setTarget(t: TargetType): void {
    this.target.set(t);
  }

  /** Bàn phím cho radiogroup: mũi tên trái/phải chuyển thẻ. */
  protected onTargetKey(event: KeyboardEvent, index: number): void {
    const delta =
      event.key === 'ArrowRight' || event.key === 'ArrowDown' ? 1 : event.key === 'ArrowLeft' || event.key === 'ArrowUp' ? -1 : 0;
    if (delta === 0) return;
    event.preventDefault();
    const next = this.targets[(index + delta + this.targets.length) % this.targets.length];
    if (next) this.target.set(next.value);
  }

  protected onQuery(value: string): void {
    this.query.set(value);
    if (this.searchTimer) clearTimeout(this.searchTimer);
    this.searchTimer = setTimeout(() => this.search(this.target(), value), 300);
  }

  protected pick(p: ParticipantDto): void {
    this.selected.set(p);
    const rooms = this.admin.knownRoomsOf(p);
    this.rooms.set(rooms);
    this.manualRoom.set('');
    this.roomId.set(rooms[0]?.roomId ?? '');
  }

  /** Phòng gắn với hội thoại: mã nhập tay ưu tiên hơn lựa chọn trong danh sách. */
  protected readonly effectiveRoomId = computed(() => this.manualRoom().trim() || this.roomId());

  protected useTemplate(t: TemplateChip): void {
    const name = this.selected()?.displayName.split(/\s+/).pop() ?? '';
    this.content.set(t.body.replace('{ten}', name ? `${this.honorific()} ${name}` : 'anh/chị'));
  }

  protected initials(p: ParticipantDto): string {
    return initialsOf(p.displayName, p.appType);
  }

  protected roleOf(p: ParticipantDto): ReturnType<typeof roleKind> {
    return roleKind(p.appType);
  }

  protected async submit(): Promise<void> {
    const p = this.selected();
    if (!p || !this.canSubmit()) return;
    this.submitting.set(true);
    this.error.set(null);
    try {
      const conv = await this.admin.startConversation({
        targetParticipantId: p.participantId ?? null,
        targetUserId: p.userId,
        targetAppType: p.appType,
        contextType: this.effectiveRoomId() ? ContextType.Room : ContextType.None,
        contextId: this.effectiveRoomId() || null,
        firstMessage: this.content().trim(),
      });
      this.created.emit(conv.id);
    } catch (err: unknown) {
      console.warn('[admin] nhắn tin mới lỗi', err);
      this.error.set('Không bắt đầu được cuộc trò chuyện. Vui lòng thử lại.');
    } finally {
      this.submitting.set(false);
    }
  }

  private honorific(): string {
    return this.target() === AppType.Host ? 'chị' : 'anh/chị';
  }

  private search(appType: TargetType, q: string): void {
    const seq = ++this.searchSeq;
    this.searching.set(true);
    this.admin
      .searchParticipants(appType, q.trim())
      .then((list) => {
        if (seq === this.searchSeq) this.results.set(list.slice(0, 20));
      })
      .catch(() => {
        if (seq === this.searchSeq) this.results.set([]);
      })
      .finally(() => {
        if (seq === this.searchSeq) this.searching.set(false);
      });
  }
}
