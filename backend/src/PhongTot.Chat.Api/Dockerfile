# syntax=docker/dockerfile:1
# Build context = GỐC REPO (cần Directory.Build.props, Directory.Packages.props, global.json, .editorconfig):
#   docker build -f backend/src/PhongTot.Chat.Api/Dockerfile -t phongtot-chat-api .

# ---------- giao diện (ADR-0020: một app chứa cả chat-web + admin) ----------
FROM node:22-alpine AS web
WORKDIR /web
COPY frontend/package.json frontend/package-lock.json ./
RUN npm ci
COPY frontend/ ./
RUN npm run build:host

# ---------- build ----------
FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build
WORKDIR /src

# 1) Chỉ copy file cấu hình + csproj để cache bước restore.
COPY global.json Directory.Build.props Directory.Packages.props .editorconfig ./
COPY backend/src/PhongTot.Chat.Repository/PhongTot.Chat.Repository.csproj backend/src/PhongTot.Chat.Repository/
COPY backend/src/PhongTot.Chat.Service/PhongTot.Chat.Service.csproj       backend/src/PhongTot.Chat.Service/
COPY backend/src/PhongTot.Chat.Api/PhongTot.Chat.Api.csproj               backend/src/PhongTot.Chat.Api/
RUN dotnet restore backend/src/PhongTot.Chat.Api/PhongTot.Chat.Api.csproj

# 2) Copy mã nguồn và publish.
COPY backend/src/ backend/src/
RUN dotnet publish backend/src/PhongTot.Chat.Api/PhongTot.Chat.Api.csproj \
      -c Release --no-restore -o /app/publish /p:UseAppHost=false /p:BuildFrontend=false
COPY --from=web /web/dist/release/chat-web/browser /app/publish/wwwroot
COPY --from=web /web/dist/release/admin/browser    /app/publish/wwwroot/admin

# ---------- runtime ----------
FROM mcr.microsoft.com/dotnet/aspnet:8.0 AS final
WORKDIR /app

# Thư mục file đính kèm NGOÀI wwwroot (Storage:RootPath) + thư mục log; gán cho user non-root "app" (UID 1654) của image.
RUN mkdir -p /var/lib/phongtot-chat/storage /app/logs \
 && chown -R app:app /var/lib/phongtot-chat /app/logs

COPY --from=build --chown=app:app /app/publish .

ENV ASPNETCORE_HTTP_PORTS=8080 \
    DOTNET_RUNNING_IN_CONTAINER=true \
    Storage__RootPath=/var/lib/phongtot-chat/storage

VOLUME ["/var/lib/phongtot-chat/storage"]
EXPOSE 8080

# Chạy bằng user không phải root (biến APP_UID có sẵn trong image aspnet:8.0).
USER $APP_UID

ENTRYPOINT ["dotnet", "PhongTot.Chat.Api.dll"]
