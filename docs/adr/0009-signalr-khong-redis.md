# ADR-0009: SignalR một máy chủ, không Redis — sẵn sàng backplane

- Trạng thái: Chấp nhận · Ngày: 2026-11-19 · Ghi: solution-architect (theo PROMPT 1, 3)

## Quyết định
- Online/typing: `InMemoryPresenceTracker : IPresenceTracker` (`ConcurrentDictionary<long, HashSet<connId>>`, khóa theo participant). Cache: `IMemoryCache`.
- Application chỉ biết `IRealtimeNotifier`, `IPresenceTracker` — không biết SignalR/Redis.
- Group: `conv:{conversationId}`, `user:{participantId}`; mọi phát sự kiện đi qua group (không theo connectionId lưu trong DB) → chạy đúng với backplane.

## Khi mở rộng (> 1 máy chủ)
- `builder.Services.AddSignalR().AddStackExchangeRedis(conn)` **hoặc** `.AddAzureSignalR()`; thêm `RedisPresenceTracker`; Hangfire đã chạy trên SQL nên đa máy chủ sẵn.
- Không sửa Application/Domain. Ghi ADR mới khi thực hiện.

## Hệ quả
+ Không thêm hạ tầng ở giai đoạn 1. − Restart API làm mất trạng thái online (client tự reconnect + `/sync`, không mất tin).
