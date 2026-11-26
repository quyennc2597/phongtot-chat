#!/usr/bin/env bash
# Sao lưu SQL Server cho Phòng Tốt Chat (Linux).
#   backup-sql.sh full   # hằng ngày (cron 02:00)
#   backup-sql.sh log    # mỗi 15 phút (DB phải ở RECOVERY FULL)
# Biến môi trường (không ghi secret vào repo):
#   SQL_SERVER (mặc định localhost,1433)  SQL_USER  SQL_PASSWORD  (bỏ trống -> dùng -E / Kerberos)
#   SQL_DATABASE (PhongTotChat)
#   BACKUP_DIR    thư mục MÀ SQL SERVER GHI ĐƯỢC (vd /var/opt/mssql/backup)
#   REMOTE_TARGET đích rsync ra máy khác, vd backup@10.0.0.20:/backup/phongtot-chat/sql  (tuỳ chọn)
#   RETENTION_DAYS (mặc định 14)
# Ví dụ crontab:
#   0 2 * * *    /opt/phongtot-chat/scripts/backup/backup-sql.sh full >> /var/log/phongtot-chat/backup.log 2>&1
#   */15 * * * * /opt/phongtot-chat/scripts/backup/backup-sql.sh log  >> /var/log/phongtot-chat/backup.log 2>&1
set -euo pipefail

kind="${1:-full}"
SQL_SERVER="${SQL_SERVER:-localhost,1433}"
SQL_DATABASE="${SQL_DATABASE:-PhongTotChat}"
BACKUP_DIR="${BACKUP_DIR:-/var/opt/mssql/backup}"
RETENTION_DAYS="${RETENTION_DAYS:-14}"
stamp="$(date -u +%Y%m%dT%H%M%SZ)"

SQLCMD="$(command -v sqlcmd || true)"
[ -z "$SQLCMD" ] && [ -x /opt/mssql-tools18/bin/sqlcmd ] && SQLCMD=/opt/mssql-tools18/bin/sqlcmd
[ -z "$SQLCMD" ] && { echo "Không tìm thấy sqlcmd" >&2; exit 2; }

auth=(-E)
if [ -n "${SQL_USER:-}" ]; then
  export SQLCMDPASSWORD="${SQL_PASSWORD:?Thiếu SQL_PASSWORD}"
  auth=(-U "$SQL_USER")
fi

case "$kind" in
  full)
    file="$BACKUP_DIR/${SQL_DATABASE}_FULL_${stamp}.bak"
    tsql="BACKUP DATABASE [$SQL_DATABASE] TO DISK = N'$file' WITH COMPRESSION, CHECKSUM, INIT, STATS = 10;"
    ;;
  log)
    file="$BACKUP_DIR/${SQL_DATABASE}_LOG_${stamp}.trn"
    tsql="BACKUP LOG [$SQL_DATABASE] TO DISK = N'$file' WITH COMPRESSION, CHECKSUM, INIT;"
    ;;
  *) echo "Dùng: $0 full|log" >&2; exit 2 ;;
esac

echo "[$(date -u +%FT%TZ)] $kind -> $file"
"$SQLCMD" -S "$SQL_SERVER" "${auth[@]}" -C -b -Q "$tsql"
"$SQLCMD" -S "$SQL_SERVER" "${auth[@]}" -C -b -Q "RESTORE VERIFYONLY FROM DISK = N'$file' WITH CHECKSUM;"

# Đẩy ra máy khác (không xoá phía đích).
if [ -n "${REMOTE_TARGET:-}" ]; then
  rsync -a --partial --chmod=F640 "$BACKUP_DIR/" "$REMOTE_TARGET/"
fi

# Dọn bản cũ tại chỗ.
find "$BACKUP_DIR" -maxdepth 1 -type f \( -name "${SQL_DATABASE}_FULL_*.bak" -o -name "${SQL_DATABASE}_LOG_*.trn" \) \
  -mtime +"$RETENTION_DAYS" -delete
echo "[$(date -u +%FT%TZ)] xong"
