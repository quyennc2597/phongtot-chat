#!/usr/bin/env bash
# Sao lưu thư mục file đính kèm (Storage:RootPath) ra máy khác bằng rsync (Linux).
# Key file bất biến (chat/yyyy/MM/dd/...), nên rsync tăng dần rất rẻ.
# KHÔNG dùng --delete: file bị job dọn mồ côi xoá vẫn còn ở bản sao lưu (dọn tay theo chính sách lưu trữ).
#   STORAGE_ROOT  (mặc định /var/lib/phongtot-chat/storage)
#   REMOTE_TARGET vd backup@10.0.0.20:/backup/phongtot-chat/files   (bắt buộc)
#   RSYNC_SSH     vd "ssh -i /root/.ssh/backup_ed25519"             (tuỳ chọn)
# Cron: 30 2 * * * /opt/phongtot-chat/scripts/backup/backup-files.sh >> /var/log/phongtot-chat/backup.log 2>&1
set -euo pipefail

STORAGE_ROOT="${STORAGE_ROOT:-/var/lib/phongtot-chat/storage}"
REMOTE_TARGET="${REMOTE_TARGET:?Đặt REMOTE_TARGET}"
ssh_opt=()
[ -n "${RSYNC_SSH:-}" ] && ssh_opt=(-e "$RSYNC_SSH")

echo "[$(date -u +%FT%TZ)] rsync $STORAGE_ROOT -> $REMOTE_TARGET"
rsync -a --partial --numeric-ids --ignore-existing "${ssh_opt[@]}" "$STORAGE_ROOT/" "$REMOTE_TARGET/"
echo "[$(date -u +%FT%TZ)] xong"
