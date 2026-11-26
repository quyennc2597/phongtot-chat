# SQL Server 2022 + Full-Text Search (mssql-server-fts) cho môi trường dev/CI.
# Image gốc mcr.microsoft.com/mssql/server:2022-latest KHÔNG có full-text, nên cài thêm gói mssql-server-fts.
# Image gốc chạy Ubuntu 22.04 (jammy).
FROM mcr.microsoft.com/mssql/server:2022-latest

USER root

# hadolint ignore=DL3008
RUN set -eux; \
    apt-get update; \
    apt-get install -y --no-install-recommends curl ca-certificates gnupg; \
    curl -fsSL https://packages.microsoft.com/keys/microsoft.asc | gpg --dearmor -o /usr/share/keyrings/microsoft-prod.gpg; \
    echo "deb [arch=amd64 signed-by=/usr/share/keyrings/microsoft-prod.gpg] https://packages.microsoft.com/ubuntu/22.04/mssql-server-2022 jammy main" \
      > /etc/apt/sources.list.d/mssql-server-2022.list; \
    apt-get update; \
    apt-get install -y --no-install-recommends mssql-server-fts; \
    rm -rf /var/lib/apt/lists/*

# Trở lại user không phải root của image gốc.
USER mssql

# Healthcheck: thử sqlcmd của mssql-tools18 (image mới), rơi về mssql-tools (image cũ).
HEALTHCHECK --interval=10s --timeout=5s --start-period=40s --retries=12 \
  CMD /opt/mssql-tools18/bin/sqlcmd -C -S localhost -U sa -P "$MSSQL_SA_PASSWORD" -Q "SELECT 1" -b -o /dev/null \
   || /opt/mssql-tools/bin/sqlcmd -S localhost -U sa -P "$MSSQL_SA_PASSWORD" -Q "SELECT 1" -b -o /dev/null \
   || exit 1
