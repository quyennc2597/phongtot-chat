import { Injectable, inject, signal } from '@angular/core';
import { firstValueFrom } from 'rxjs';
import { ChatApiService } from '../api/chat-api.service';
import type { ConversationGreetingDto, MessageTemplateDto, SaveMyTemplateRequest } from '../models';

/**
 * TIN SOẠN SẴN của người đang chat (dùng chung web chat / WebView) — ADR-0025:
 *  - `quickQuestions`: câu hỏi gợi ý admin đặt cho vai trò này (chip trên ô soạn tin, bấm là gửi);
 *  - `templates`: mẫu tin cá nhân (môi giới / chủ nhà tự quản lý; bấm để chèn vào ô soạn);
 *  - `greeting`: lời chào riêng của mình; `greetingOf(id)`: lời chào của bên kia trong một hội thoại.
 */
@Injectable({ providedIn: 'root' })
export class TemplateStore {
  private readonly api = inject(ChatApiService);

  readonly quickQuestions = signal<readonly string[]>([]);
  readonly templates = signal<readonly MessageTemplateDto[]>([]);
  readonly canManage = signal(false);
  readonly greeting = signal<string | null>(null);
  readonly loaded = signal(false);

  /** conversationId → lời chào của bên kia (null = không có). */
  private readonly greetings = signal<Readonly<Record<string, ConversationGreetingDto | null>>>({});
  private readonly greetingRequested = new Set<string>();

  async load(): Promise<void> {
    try {
      const dto = await firstValueFrom(this.api.getMyTemplates());
      this.quickQuestions.set(dto.quickQuestions);
      this.templates.set(dto.templates);
      this.canManage.set(dto.canManage);
      this.greeting.set(dto.greeting ?? null);
    } catch (err: unknown) {
      // Không có tin soạn sẵn vẫn chat được bình thường.
      console.warn('[chat] tải tin soạn sẵn lỗi', err);
    } finally {
      this.loaded.set(true);
    }
  }

  async save(id: number | null, body: SaveMyTemplateRequest): Promise<void> {
    const saved = await firstValueFrom(id === null ? this.api.createMyTemplate(body) : this.api.updateMyTemplate(id, body));
    this.templates.update((list) => (id === null ? [...list, saved] : list.map((t) => (t.id === id ? saved : t))));
  }

  async remove(id: number): Promise<void> {
    await firstValueFrom(this.api.deleteMyTemplate(id));
    this.templates.update((list) => list.filter((t) => t.id !== id));
  }

  async saveGreeting(text: string): Promise<void> {
    await firstValueFrom(this.api.saveMyGreeting(text));
    this.greeting.set(text.trim() || null);
  }

  /** Đọc trong computed(); gọi `ensureGreeting(id)` để tải (mỗi hội thoại một lần). */
  greetingOf(conversationId: string): ConversationGreetingDto | null {
    return this.greetings()[conversationId] ?? null;
  }

  ensureGreeting(conversationId: string): void {
    if (this.greetingRequested.has(conversationId)) {
      return;
    }
    this.greetingRequested.add(conversationId);
    firstValueFrom(this.api.getConversationGreeting(conversationId))
      .then((g) => this.greetings.update((m) => ({ ...m, [conversationId]: g.text ? g : null })))
      .catch(() => this.greetingRequested.delete(conversationId));
  }
}
