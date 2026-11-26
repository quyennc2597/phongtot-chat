-- Tạo login CHỈ ĐỌC schema [chat] cho MCP sql-dev (Data API builder). CHỈ chạy trên DB DEV.
-- Phòng thủ nhiều lớp: dab-config.dev.json đã chỉ cấp "read", login này còn chặn ghi ở mức SQL Server.
-- Thay <mật-khẩu-dev> trước khi chạy; KHÔNG commit mật khẩu thật.
--   sqlcmd -S localhost,1433 -U sa -C -i tools/mcp/create-mcp-reader.sql
USE [master];
IF NOT EXISTS (SELECT 1 FROM sys.server_principals WHERE name = N'chat_mcp_reader')
    CREATE LOGIN [chat_mcp_reader] WITH PASSWORD = N'<mật-khẩu-dev>', CHECK_POLICY = ON;
GO
USE [PhongTotChat];
IF NOT EXISTS (SELECT 1 FROM sys.database_principals WHERE name = N'chat_mcp_reader')
    CREATE USER [chat_mcp_reader] FOR LOGIN [chat_mcp_reader];
GRANT SELECT ON SCHEMA::[chat] TO [chat_mcp_reader];
GRANT VIEW DEFINITION ON SCHEMA::[chat] TO [chat_mcp_reader];
DENY INSERT, UPDATE, DELETE, EXECUTE, ALTER ON SCHEMA::[chat] TO [chat_mcp_reader];
GO
