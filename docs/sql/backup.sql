/*
  Sao lưu database Phòng Tốt Chat (SQL Server 2019+).
  Chiến lược: recovery FULL; FULL backup hằng ngày (02:00), DIFFERENTIAL 6 giờ/lần (tuỳ chọn),
  LOG backup 15 phút/lần → RPO ≤ 15 phút. Giữ 14 ngày trên đĩa + chép ra kho ngoài (MinIO/NAS).
  Đặt các khối dưới thành job SQL Agent (hoặc Ola Hallengren MaintenanceSolution nếu đã dùng).
  Thay @Db / @Dir cho đúng môi trường. Không lưu mật khẩu trong file này.
*/

DECLARE @Db  sysname       = N'PhongTotChat';
DECLARE @Dir nvarchar(260) = N'D:\Backup\PhongTotChat\';
DECLARE @Stamp nvarchar(20) = FORMAT(SYSUTCDATETIME(), 'yyyyMMdd_HHmmss');
DECLARE @File nvarchar(400);
DECLARE @Sql nvarchar(max);

-------------------------------------------------------------------------------
-- 0. Một lần: bật recovery FULL (bắt buộc để backup LOG).
-------------------------------------------------------------------------------
IF (SELECT recovery_model_desc FROM sys.databases WHERE name = @Db) <> N'FULL'
BEGIN
    SET @Sql = N'ALTER DATABASE ' + QUOTENAME(@Db) + N' SET RECOVERY FULL;';
    EXEC sys.sp_executesql @Sql;
END;

-------------------------------------------------------------------------------
-- 1. FULL backup (job hằng ngày 02:00). COMPRESSION + CHECKSUM, rồi VERIFYONLY.
-------------------------------------------------------------------------------
SET @File = @Dir + @Db + N'_FULL_' + @Stamp + N'.bak';
BACKUP DATABASE @Db
    TO DISK = @File
    WITH COMPRESSION, CHECKSUM, INIT, STATS = 10,
         NAME = N'PhongTotChat full backup';
RESTORE VERIFYONLY FROM DISK = @File WITH CHECKSUM;

-------------------------------------------------------------------------------
-- 2. (Tuỳ chọn) DIFFERENTIAL backup — 6 giờ/lần, rút ngắn thời gian restore.
-------------------------------------------------------------------------------
-- SET @File = @Dir + @Db + N'_DIFF_' + @Stamp + N'.bak';
-- BACKUP DATABASE @Db TO DISK = @File WITH DIFFERENTIAL, COMPRESSION, CHECKSUM, INIT;

-------------------------------------------------------------------------------
-- 3. LOG backup (job 15 phút/lần). Giữ chuỗi log liên tục — KHÔNG chạy BACKUP LOG ... WITH TRUNCATE_ONLY.
-------------------------------------------------------------------------------
SET @File = @Dir + @Db + N'_LOG_' + @Stamp + N'.trn';
BACKUP LOG @Db
    TO DISK = @File
    WITH COMPRESSION, CHECKSUM, INIT,
         NAME = N'PhongTotChat log backup';

-------------------------------------------------------------------------------
-- 4. Dọn file cũ hơn 14 ngày (xp_delete_file chỉ xoá .bak/.trn do SQL Server tạo).
-------------------------------------------------------------------------------
DECLARE @Cutoff datetime = DATEADD(DAY, -14, GETDATE());
EXEC master.sys.xp_delete_file 0, @Dir, N'bak', @Cutoff, 0;
EXEC master.sys.xp_delete_file 0, @Dir, N'trn', @Cutoff, 0;

/*
-------------------------------------------------------------------------------
-- 5. Khôi phục tới thời điểm (point-in-time) — chạy tay khi sự cố, trên server đích.
-------------------------------------------------------------------------------
RESTORE DATABASE PhongTotChat FROM DISK = N'D:\Backup\PhongTotChat\PhongTotChat_FULL_20261119_020000.bak'
    WITH NORECOVERY, REPLACE, CHECKSUM;
-- (nếu có) RESTORE DATABASE ... FROM DISK = N'..._DIFF_....bak' WITH NORECOVERY;
RESTORE LOG PhongTotChat FROM DISK = N'..._LOG_20261119_021500.trn' WITH NORECOVERY;
-- ... lần lượt các file .trn theo thứ tự thời gian ...
RESTORE LOG PhongTotChat FROM DISK = N'..._LOG_20261119_103000.trn'
    WITH STOPAT = '2026-11-19T10:25:00', RECOVERY;

-- Sau restore: kiểm tra
DBCC CHECKDB (PhongTotChat) WITH NO_INFOMSGS;
-- Full-Text Index (nếu có) tự repopulate nhờ CHANGE_TRACKING AUTO; kiểm tra:
SELECT FULLTEXTCATALOGPROPERTY('ChatFullTextCatalog', 'PopulateStatus');
*/

/*
  File đính kèm KHÔNG nằm trong DB (chỉ lưu StorageKey): sao lưu thư mục Storage:RootPath (hoặc bucket MinIO)
  cùng lịch với FULL backup để khớp dữ liệu.
*/
