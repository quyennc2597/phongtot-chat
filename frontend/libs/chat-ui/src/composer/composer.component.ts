import {
  ChangeDetectionStrategy,
  Component,
  DestroyRef,
  type ElementRef,
  computed,
  effect,
  inject,
  input,
  output,
  signal,
  untracked,
  viewChild,
} from '@angular/core';
import { PtIconComponent } from '../icon/pt-icon.component';
import { type ReplyQuoteView } from '../models/view-models';

export type ComposerVariant = 'mobile' | 'web' | 'admin';

/** Định dạng ảnh server nhận (khớp `accept` của input ảnh). */
const PASTE_IMAGE_TYPES = new Set(['image/jpeg', 'image/png', 'image/webp', 'image/heic']);

/** Lấy file ảnh trong clipboard; đặt tên có đuôi đúng (ảnh chụp màn hình thường tên "image.png" hoặc rỗng). */
export function pastedImages(data: DataTransfer | null): File[] {
  if (!data) {
    return [];
  }
  const files: File[] = [];
  for (const item of Array.from(data.items)) {
    if (item.kind !== 'file' || !PASTE_IMAGE_TYPES.has(item.type)) {
      continue;
    }
    const file = item.getAsFile();
    if (!file) {
      continue;
    }
    const ext = item.type.split('/')[1] === 'jpeg' ? 'jpg' : item.type.split('/')[1];
    const name = file.name && file.name !== 'image.png' ? file.name : `anh-dan-${Date.now()}-${files.length + 1}.${ext}`;
    files.push(new File([file], name, { type: item.type, lastModified: Date.now() }));
  }
  return files;
}

/** Số ảnh dán tối đa chờ gửi cùng lúc. */
export const MAX_PASTED_IMAGES = 10;

interface PastedImage {
  id: number;
  file: File;
  /** object URL để xem trước; thu hồi khi bỏ / gửi / huỷ component. */
  url: string;
}

export interface ComposerTemplate {
  id: number | string;
  label: string;
  body: string;
}

/**
 * Ô soạn tin.
 * - mobile (MobileChat.png): hàng câu hỏi nhanh (chip 32px), nút "+", nút ảnh, ô nhập viên thuốc 44px, nút gửi tròn teal.
 * - web (WebChat.png): icon đính kèm, icon ảnh, ô "Nhập tin nhắn, Enter để gửi", nút "Gửi".
 * - admin (AdminChat.png): hàng "Mẫu tin:" (chip viền teal), đính kèm, thẻ phòng, ô nhập, nút "Gửi".
 * Không gọi service: chọn ảnh trong WebView → phát `requestImage` (container gọi bridge); web → input file.
 */
@Component({
  selector: 'pt-composer',
  imports: [PtIconComponent],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    @if (quickReplies().length > 0) {
      <div class="chips" role="group" aria-label="Câu hỏi nhanh">
        @for (q of quickReplies(); track q) {
          <button type="button" class="chip" [disabled]="disabled()" (click)="send.emit(q)">{{ q }}</button>
        }
      </div>
    }
    @if (templates().length > 0 || canManageTemplates()) {
      <div class="chips templates" role="group" aria-label="Mẫu tin">
        <span class="tpl-label">Mẫu tin:</span>
        @for (t of templates(); track t.id) {
          <button type="button" class="chip teal" [disabled]="disabled()" (click)="useTemplate(t)">{{ t.label }}</button>
        }
        @if (canManageTemplates()) {
          <button type="button" class="chip manage" (click)="manageTemplates.emit()">
            {{ templates().length > 0 ? 'Quản lý' : '+ Tạo mẫu tin' }}
          </button>
        }
      </div>
    }
    @if (replyTo(); as r) {
      <div class="replying" role="status">
        <pt-icon name="reply" [size]="16" />
        <div class="r-body">
          <span class="r-title"
            >Đang trả lời <b>{{ r.senderName }}</b></span
          >
          <span class="r-text">{{ r.preview }}</span>
        </div>
        <button type="button" class="r-close" aria-label="Huỷ trả lời" (click)="cancelReply.emit()">
          <pt-icon name="close" [size]="16" />
        </button>
      </div>
    }
    @if (pasted().length > 0) {
      <div class="preview">
        <ul class="thumbs" aria-label="Ảnh đã dán, chưa gửi">
          @for (p of pasted(); track p.id; let i = $index) {
            <li class="thumb">
              <img [src]="p.url" [alt]="'Ảnh dán ' + (i + 1)" />
              <button type="button" class="remove" [attr.aria-label]="'Bỏ ảnh ' + (i + 1)" (click)="removePasted(p.id)">
                <pt-icon name="close" [size]="14" />
              </button>
            </li>
          }
        </ul>
        <p class="hint">Enter hoặc "Gửi" để gửi {{ pasted().length }} ảnh · Esc để bỏ</p>
      </div>
    }
    <div class="bar" [class]="variant()">
      @if (variant() === 'mobile' && showPlus()) {
        <button type="button" class="icon" aria-label="Thêm" [disabled]="disabled()" (click)="plus.emit()">
          <pt-icon name="plus" />
        </button>
      }
      @if (variant() !== 'mobile') {
        <button type="button" class="icon" aria-label="Đính kèm tệp" [disabled]="disabled()" (click)="fileInput.click()">
          <pt-icon name="paperclip" [size]="20" />
        </button>
      }
      @if (variant() !== 'admin') {
        <button type="button" class="icon" aria-label="Gửi ảnh" [disabled]="disabled()" (click)="pickImage()">
          <pt-icon name="image" [size]="22" />
        </button>
      }
      @if (showRoomButton()) {
        <button type="button" class="icon" aria-label="Gửi thẻ phòng" [disabled]="disabled()" (click)="roomCard.emit()">
          <pt-icon name="home" [size]="20" />
        </button>
      }
      <label class="pt-visually-hidden" [for]="inputId()">Nội dung tin nhắn</label>
      <textarea
        #box
        rows="1"
        [id]="inputId()"
        [placeholder]="placeholder()"
        [value]="text()"
        [disabled]="disabled()"
        maxlength="4000"
        (input)="onInput(box.value)"
        (keydown.enter)="onEnter($event)"
        (keydown.escape)="onEscape()"
        (paste)="onPaste($event)"
      ></textarea>
      @if (variant() === 'mobile') {
        <button type="button" class="send-round" aria-label="Gửi" [disabled]="disabled() || !canSend()" (click)="submit()">
          <pt-icon name="send" [size]="20" />
        </button>
      } @else {
        <button type="button" class="send" [disabled]="disabled() || !canSend()" (click)="submit()">Gửi</button>
      }
    </div>
    <input
      #imageInput
      type="file"
      class="pt-visually-hidden"
      tabindex="-1"
      aria-hidden="true"
      accept="image/jpeg,image/png,image/webp,image/heic"
      multiple
      (change)="onFiles(imageInput, 'image')"
    />
    <input
      #fileInput
      type="file"
      class="pt-visually-hidden"
      tabindex="-1"
      aria-hidden="true"
      accept="application/pdf,video/mp4,video/quicktime,image/*"
      (change)="onFiles(fileInput, 'file')"
    />
  `,
  styles: `
    :host {
      display: block;
      padding: var(--pt-space-2) var(--pt-space-4) var(--pt-space-3);
      background: var(--pt-surface);
      border-top: 1px solid var(--pt-border);
    }

    .chips {
      display: flex;
      gap: var(--pt-space-2);
      align-items: center;
      padding-bottom: var(--pt-space-2);
      overflow-x: auto;
      scrollbar-width: none;
    }

    .chip {
      flex: none;
      height: var(--pt-quick-chip-height);
      padding: 0 var(--pt-space-3);
      border: 1px solid var(--pt-border);
      border-radius: var(--pt-radius-chip);
      font-size: var(--pt-fs-sub);
      white-space: nowrap;
      color: var(--pt-ink);
      background: var(--pt-surface);
    }

    .chip.teal {
      border-color: var(--pt-teal);
      color: var(--pt-teal-dark);
    }

    .chip.manage {
      border-style: dashed;
      color: var(--pt-muted);
    }

    .tpl-label {
      flex: none;
      font-size: var(--pt-fs-caption);
      color: var(--pt-muted);
    }

    .replying {
      display: flex;
      gap: var(--pt-space-2);
      align-items: center;
      margin-bottom: var(--pt-space-2);
      padding: 6px 6px 6px 10px;
      border-left: 3px solid var(--pt-teal);
      border-radius: 8px;
      color: var(--pt-muted-2);
      background: var(--pt-input);
    }

    .r-body {
      display: flex;
      flex: 1;
      flex-direction: column;
      min-width: 0;
      font-size: var(--pt-fs-caption);
      line-height: 1.4;
    }

    .r-title {
      color: var(--pt-ink);
    }

    .r-text {
      overflow: hidden;
      text-overflow: ellipsis;
      white-space: nowrap;
      color: var(--pt-muted);
    }

    .r-close {
      display: inline-flex;
      flex: none;
      align-items: center;
      justify-content: center;
      width: 32px;
      height: 32px;
      padding: 0;
      border: 0;
      border-radius: 50%;
      color: var(--pt-muted-2);
      background: none;
    }

    .preview {
      padding-bottom: var(--pt-space-2);
    }

    .thumbs {
      display: flex;
      gap: var(--pt-space-2);
      margin: 0;
      padding: 0;
      overflow-x: auto;
      list-style: none;
    }

    .thumb {
      position: relative;
      flex: none;
      width: 88px;
      height: 88px;
    }

    .thumb img {
      display: block;
      width: 100%;
      height: 100%;
      border: 1px solid var(--pt-border);
      border-radius: var(--pt-radius-input);
      object-fit: cover;
      background: var(--pt-input);
    }

    .remove {
      position: absolute;
      top: 4px;
      right: 4px;
      display: inline-flex;
      align-items: center;
      justify-content: center;
      width: 24px;
      height: 24px;
      padding: 0;
      border: 0;
      border-radius: 50%;
      color: var(--pt-on-accent);
      background: var(--pt-overlay-play);
    }

    .hint {
      margin: var(--pt-space-1) 0 0;
      font-size: var(--pt-fs-caption);
      color: var(--pt-muted);
    }

    .bar {
      display: flex;
      gap: var(--pt-space-2);
      align-items: center;
    }

    .icon {
      display: inline-flex;
      flex: none;
      align-items: center;
      justify-content: center;
      width: var(--pt-touch);
      height: var(--pt-touch);
      border: 0;
      border-radius: 50%;
      color: var(--pt-muted-2);
      background: none;
    }

    textarea {
      flex: 1;
      min-width: 0;
      min-height: var(--pt-touch);
      max-height: 120px;
      padding: 11px var(--pt-space-4);
      border: 0;
      border-radius: var(--pt-radius-pill);
      font-size: var(--pt-fs-body);
      line-height: 1.5;
      resize: none;
      color: var(--pt-ink);
      background: var(--pt-input);
    }

    .web textarea,
    .admin textarea {
      border-radius: var(--pt-radius-input);
    }

    textarea::placeholder {
      color: var(--pt-muted);
    }

    .send-round {
      display: inline-flex;
      flex: none;
      align-items: center;
      justify-content: center;
      width: var(--pt-touch);
      height: var(--pt-touch);
      border: 0;
      border-radius: 50%;
      color: var(--pt-on-accent);
      background: var(--pt-teal);
    }

    .send {
      flex: none;
      min-width: 60px;
      height: var(--pt-touch);
      padding: 0 var(--pt-space-4);
      border: 0;
      border-radius: var(--pt-radius-button-lg);
      font-weight: var(--pt-fw-bold);
      color: var(--pt-on-accent);
      background: var(--pt-teal);
    }

    button[disabled] {
      cursor: not-allowed;
      opacity: 0.6;
    }
  `,
})
export class ComposerComponent {
  private static seq = 0;

  readonly variant = input<ComposerVariant>('mobile');
  readonly placeholder = input<string>('Nhập tin nhắn...');
  readonly quickReplies = input<readonly string[]>([]);
  readonly templates = input<readonly ComposerTemplate[]>([]);
  /** Hiện chip "Quản lý" / "+ Tạo mẫu tin" (môi giới, chủ nhà) → phát `manageTemplates`. */
  readonly canManageTemplates = input<boolean>(false);
  readonly manageTemplates = output();
  readonly disabled = input<boolean>(false);
  /** true trong WebView: bấm ảnh → `requestImage` (native chọn + upload) thay vì input file. */
  readonly nativePicker = input<boolean>(false);
  readonly showRoomButton = input<boolean>(false);
  readonly showPlus = input<boolean>(true);
  /** Tin đang được trả lời (hiện thanh "Đang trả lời …" phía trên ô nhập). */
  readonly replyTo = input<ReplyQuoteView | null>(null);

  readonly send = output<string>();
  /** Bấm × trên thanh "Đang trả lời" hoặc Esc. */
  readonly cancelReply = output();
  readonly typing = output();
  readonly pickImages = output<File[]>();
  readonly pickFiles = output<File[]>();
  readonly requestImage = output();
  readonly roomCard = output();
  readonly plus = output();

  protected readonly text = signal('');
  /** Ảnh dán từ clipboard: hiện xem trước, CHỈ gửi khi bấm Enter / "Gửi" (Esc hoặc × để bỏ). */
  protected readonly pasted = signal<readonly PastedImage[]>([]);
  protected readonly canSend = computed(() => this.text().trim().length > 0 || this.pasted().length > 0);
  private pasteSeq = 0;
  protected readonly inputId = signal(`pt-composer-${++ComposerComponent.seq}`);
  private readonly box = viewChild.required<ElementRef<HTMLTextAreaElement>>('box');
  private readonly imageInput = viewChild.required<ElementRef<HTMLInputElement>>('imageInput');

  protected onInput(value: string): void {
    this.text.set(value);
    if (value.length > 0) {
      this.typing.emit();
    }
    this.autoGrow();
  }

  constructor() {
    inject(DestroyRef).onDestroy(() => this.clearPasted());
    // Bấm "Trả lời" trên một tin → đưa con trỏ vào ô nhập.
    effect(() => {
      if (this.replyTo()) {
        untracked(() => this.box().nativeElement.focus());
      }
    });
  }

  /** Esc: bỏ ảnh đã dán trước; không có ảnh thì huỷ trả lời. */
  protected onEscape(): void {
    if (this.pasted().length > 0) {
      this.clearPasted();
    } else if (this.replyTo()) {
      this.cancelReply.emit();
    }
  }

  /** Enter = gửi, Shift+Enter = xuống dòng (mọi giao diện). Đang gõ bộ gõ IME (isComposing) thì không gửi. */
  protected onEnter(event: Event): void {
    const e = event as KeyboardEvent;
    if (e.shiftKey || e.isComposing) {
      return;
    }
    e.preventDefault();
    this.submit();
  }

  protected submit(): void {
    if (this.disabled()) {
      return;
    }
    const value = this.text().trim();
    const images = this.pasted().map((p) => p.file);
    if (!value && images.length === 0) {
      return;
    }
    // Chữ trước, ảnh sau: khi đang trả lời, trích dẫn gắn vào tin chữ (trang cha xoá trạng thái trả lời sau lần gửi đầu).
    if (value) {
      this.send.emit(value);
    }
    if (images.length > 0) {
      this.pickImages.emit(images);
      this.clearPasted();
    }
    this.text.set('');
    this.box().nativeElement.value = '';
    this.autoGrow();
  }

  protected removePasted(id: number): void {
    const item = this.pasted().find((p) => p.id === id);
    if (item) {
      URL.revokeObjectURL(item.url);
      this.pasted.update((list) => list.filter((p) => p.id !== id));
    }
    this.box().nativeElement.focus();
  }

  protected clearPasted(): void {
    for (const p of this.pasted()) {
      URL.revokeObjectURL(p.url);
    }
    if (this.pasted().length > 0) {
      this.pasted.set([]);
    }
  }

  protected useTemplate(t: ComposerTemplate): void {
    this.text.set(t.body);
    const el = this.box().nativeElement;
    el.value = t.body;
    el.focus();
    this.autoGrow();
  }

  protected pickImage(): void {
    if (this.nativePicker()) {
      this.requestImage.emit();
    } else {
      this.imageInput().nativeElement.click();
    }
  }

  /**
   * Dán ảnh từ clipboard (Ctrl+V / Cmd+V, ảnh chụp màn hình, "Copy image" trên trình duyệt) → thêm vào khung
   * xem trước, KHÔNG gửi ngay. Tối đa {@link MAX_PASTED_IMAGES} ảnh. Clipboard chỉ có chữ → dán bình thường.
   */
  protected onPaste(event: ClipboardEvent): void {
    if (this.disabled()) {
      return;
    }
    const images = pastedImages(event.clipboardData);
    if (images.length === 0) {
      return;
    }
    event.preventDefault();
    const room = MAX_PASTED_IMAGES - this.pasted().length;
    const added = images.slice(0, Math.max(room, 0)).map((file) => ({ id: ++this.pasteSeq, file, url: URL.createObjectURL(file) }));
    this.pasted.update((list) => [...list, ...added]);
  }

  protected onFiles(el: HTMLInputElement, kind: 'image' | 'file'): void {
    const files = el.files ? Array.from(el.files) : [];
    el.value = '';
    if (files.length === 0) {
      return;
    }
    if (kind === 'image') {
      this.pickImages.emit(files);
    } else {
      this.pickFiles.emit(files);
    }
  }

  private autoGrow(): void {
    const el = this.box().nativeElement;
    el.style.height = 'auto';
    el.style.height = `${Math.min(el.scrollHeight, 120)}px`;
  }
}
