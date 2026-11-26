import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { RouterLink } from '@angular/router';
import { AppType } from '@phongtot/chat-core';
import { AdminStore } from '../../core/admin.store';

interface AudienceOption {
  value: AppType;
  label: string;
}

/** Thông báo hàng loạt (POST /api/admin/broadcasts `{ title, body, targets[], scheduledAt }` — server gửi qua Hangfire). */
@Component({
  selector: 'pt-broadcasts-page',
  imports: [RouterLink],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <div class="page">
      <div class="title-row">
        <h1>Thông báo hàng loạt</h1>
        <a class="pt-btn" routerLink="/templates">Quản lý mẫu tin</a>
      </div>
      <p class="sub">Gửi tin từ "Phòng Tốt Hỗ trợ" tới nhiều người cùng lúc. Tin được gửi nền, có thể mất vài phút.</p>
      <form class="card" (submit)="$event.preventDefault(); submit()">
        <fieldset>
          <legend>Gửi tới (chọn một hoặc nhiều nhóm)</legend>
          <div class="aud">
            @for (a of audiences; track a.value) {
              <label class="radio">
                <input type="checkbox" [checked]="targets().includes(a.value)" (change)="toggleTarget(a.value)" />
                {{ a.label }}
              </label>
            }
          </div>
        </fieldset>
        <label for="bc-title">Tiêu đề (hiện trên thông báo đẩy)</label>
        <input #t id="bc-title" type="text" maxlength="120" [value]="title()" (input)="title.set(t.value)" />
        <label for="bc-body">Nội dung</label>
        <textarea #b id="bc-body" rows="5" maxlength="2000" [value]="body()" (input)="body.set(b.value)"></textarea>
        <label for="bc-at">Hẹn giờ gửi (để trống = gửi ngay)</label>
        <input #at id="bc-at" type="datetime-local" [value]="scheduledAt()" (input)="scheduledAt.set(at.value)" />
        @if (message(); as m) {
          <p class="msg" role="status">{{ m }}</p>
        }
        <div class="actions">
          <button type="submit" class="pt-btn pt-btn--primary" [disabled]="!canSend() || sending()">
            {{ sending() ? 'Đang gửi…' : 'Gửi thông báo' }}
          </button>
        </div>
      </form>
    </div>
  `,
  styleUrl: './admin-form.scss',
})
export class BroadcastsPage {
  private readonly admin = inject(AdminStore);

  protected readonly audiences: readonly AudienceOption[] = [
    { value: AppType.Customer, label: 'Khách hàng' },
    { value: AppType.Broker, label: 'Môi giới' },
    { value: AppType.Host, label: 'Chủ nhà' },
  ];

  protected readonly targets = signal<readonly AppType[]>([AppType.Customer, AppType.Broker, AppType.Host]);
  protected readonly title = signal('');
  protected readonly body = signal('');
  protected readonly scheduledAt = signal('');
  protected readonly sending = signal(false);
  protected readonly message = signal<string | null>(null);
  protected readonly canSend = computed(() => this.title().trim().length > 0 && this.body().trim().length > 0 && this.targets().length > 0);

  protected toggleTarget(t: AppType): void {
    this.targets.update((list) => (list.includes(t) ? list.filter((x) => x !== t) : [...list, t]));
  }

  protected async submit(): Promise<void> {
    if (!this.canSend()) return;
    this.sending.set(true);
    this.message.set(null);
    try {
      const at = this.scheduledAt();
      await this.admin.broadcast({
        title: this.title().trim(),
        body: this.body().trim(),
        targets: [...this.targets()],
        // datetime-local là giờ máy người dùng → đổi sang ISO UTC có "Z" để server không phụ thuộc múi giờ máy chủ.
        scheduledAt: at ? new Date(at).toISOString() : null,
      });
      this.message.set('Đã xếp lịch gửi thông báo.');
      this.title.set('');
      this.body.set('');
      this.scheduledAt.set('');
    } catch {
      this.message.set('Gửi thông báo thất bại.');
    } finally {
      this.sending.set(false);
    }
  }
}
