import { Injectable } from '@angular/core';
import Dexie, { type Table } from 'dexie';
import { type SendMessageRequest } from '../models';

/** Một tin chờ gửi (lưu IndexedDB để không mất khi tắt app/mất mạng). */
export interface OutboxItem extends SendMessageRequest {
  /** ISO — thứ tự gửi lại. */
  createdAt: string;
  attempts: number;
  /** true nếu server từ chối (lỗi nghiệp vụ) → không tự gửi lại, chờ người dùng bấm "Thử lại". */
  failed: boolean;
}

/**
 * Hàng đợi gửi tin offline bằng Dexie (IndexedDB), khoá = clientMsgId.
 * Không mở được IndexedDB (chế độ riêng tư, WebView cũ, môi trường test) → tự chuyển sang bộ nhớ.
 * Chỉ lưu tin text/payload đã upload xong; KHÔNG lưu token hay tệp gốc.
 */
@Injectable({ providedIn: 'root' })
export class OfflineQueue {
  private table: Table<OutboxItem, string> | null = null;
  private readonly memory = new Map<string, OutboxItem>();

  constructor() {
    try {
      if (typeof indexedDB !== 'undefined') {
        const db = new Dexie('pt-chat-outbox');
        db.version(1).stores({ outbox: 'clientMsgId, createdAt, conversationId' });
        this.table = db.table<OutboxItem, string>('outbox');
      }
    } catch (err: unknown) {
      console.warn('[chat] IndexedDB không dùng được, hàng đợi chỉ trong bộ nhớ.', err);
      this.table = null;
    }
  }

  async enqueue(req: SendMessageRequest, createdAt: string): Promise<void> {
    const item: OutboxItem = { ...req, createdAt, attempts: 0, failed: false };
    this.memory.set(item.clientMsgId, item);
    await this.safe(async (t) => {
      await t.put(item);
    });
  }

  async remove(clientMsgId: string): Promise<void> {
    this.memory.delete(clientMsgId);
    await this.safe(async (t) => {
      await t.delete(clientMsgId);
    });
  }

  async markAttempt(clientMsgId: string, failed: boolean): Promise<void> {
    const cur = this.memory.get(clientMsgId);
    if (cur) {
      this.memory.set(clientMsgId, { ...cur, attempts: cur.attempts + 1, failed });
    }
    await this.safe(async (t) => {
      const row = await t.get(clientMsgId);
      if (row) {
        await t.put({ ...row, attempts: row.attempts + 1, failed });
      }
    });
  }

  /** Tất cả tin chờ gửi, theo thứ tự tạo. */
  async all(): Promise<OutboxItem[]> {
    const rows = await this.query((t) => t.orderBy('createdAt').toArray());
    const list: OutboxItem[] = rows ?? [...this.memory.values()];
    for (const r of list) {
      this.memory.set(r.clientMsgId, r);
    }
    return [...list].sort((a, b) => a.createdAt.localeCompare(b.createdAt));
  }

  async get(clientMsgId: string): Promise<OutboxItem | undefined> {
    return this.memory.get(clientMsgId) ?? (await this.all()).find((x) => x.clientMsgId === clientMsgId);
  }

  private async query<T>(fn: (t: Table<OutboxItem, string>) => Promise<T>): Promise<T | null> {
    if (!this.table) {
      return null;
    }
    try {
      return await fn(this.table);
    } catch (err: unknown) {
      console.warn('[chat] IndexedDB lỗi, chuyển sang bộ nhớ.', err);
      this.table = null;
      return null;
    }
  }

  private async safe(fn: (t: Table<OutboxItem, string>) => Promise<void>): Promise<void> {
    if (!this.table) {
      return;
    }
    try {
      await fn(this.table);
    } catch (err: unknown) {
      console.warn('[chat] IndexedDB lỗi, chuyển sang bộ nhớ.', err);
      this.table = null;
    }
  }
}
