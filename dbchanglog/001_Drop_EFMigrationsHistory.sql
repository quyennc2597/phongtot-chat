-- =====================================================================================================================
-- 001: DB đã tạo bằng EF migrations trước 02/12/2026 (dev, test) — schema đã đúng bằng 000_baseline, chỉ còn bảng lịch sử
-- migration không dùng nữa (D-039). DB tạo mới bằng 000_baseline thì BỎ QUA file này. Chạy lại nhiều lần không sao.
-- =====================================================================================================================
IF OBJECT_ID(N'[dbo].[__EFMigrationsHistory]', N'U') IS NOT NULL
    DROP TABLE [dbo].[__EFMigrationsHistory];
IF OBJECT_ID(N'[chat].[__EFMigrationsHistory]', N'U') IS NOT NULL
    DROP TABLE [chat].[__EFMigrationsHistory];
IF SCHEMA_ID(N'chat') IS NOT NULL AND NOT EXISTS (SELECT 1 FROM sys.objects WHERE schema_id = SCHEMA_ID(N'chat'))
    EXEC (N'DROP SCHEMA [chat]');
GO
