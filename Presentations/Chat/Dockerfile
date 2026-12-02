# syntax=docker/dockerfile:1
# Build context = GỐC REPO (cần Directory.Build.props, Directory.Packages.props, global.json, .editorconfig):
#   docker build -f Presentations/Chat/Dockerfile -t phongtot-chat .
# Cấu trúc kiểu cp-pt (D-039): Core/*, Business/Hdy.Service, Presentations/Chat (+ mã nguồn Vue ở wwwroot/apps).

# ---------- giao diện (ADR-0020: một app chứa cả chat-web + admin) ----------
FROM node:22-alpine AS web
WORKDIR /web
COPY Presentations/Chat/wwwroot/apps/package.json Presentations/Chat/wwwroot/apps/package-lock.json ./
RUN npm ci
COPY Presentations/Chat/wwwroot/apps/ ./
RUN npm run build:host

# ---------- build ----------
FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build
WORKDIR /src

# 1) Chỉ copy file cấu hình + csproj để cache bước restore.
COPY global.json Directory.Build.props Directory.Packages.props .editorconfig ./
COPY Core/Hdy.Core.Common/Hdy.Core.Common.csproj         Core/Hdy.Core.Common/
COPY Core/Hdy.Core.Domain/Hdy.Core.Domain.csproj         Core/Hdy.Core.Domain/
COPY Core/Hdy.Core.Dto/Hdy.Core.Dto.csproj               Core/Hdy.Core.Dto/
COPY Core/Hdy.Core.Repository/Hdy.Core.Repository.csproj Core/Hdy.Core.Repository/
COPY Business/Hdy.Service/Hdy.Service.csproj             Business/Hdy.Service/
COPY Presentations/Chat/Chat.csproj                      Presentations/Chat/
RUN dotnet restore Presentations/Chat/Chat.csproj

# 2) Copy mã nguồn (không gồm mã nguồn Vue — đã build ở stage web) và publish.
COPY Core/ Core/
COPY Business/ Business/
COPY Presentations/Chat/ Presentations/Chat/
RUN rm -rf Presentations/Chat/wwwroot/apps \
 && dotnet publish Presentations/Chat/Chat.csproj \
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

ENTRYPOINT ["dotnet", "Chat.dll"]
