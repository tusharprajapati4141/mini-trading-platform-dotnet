# Stage 1: Build React frontend
FROM node:22-alpine AS frontend-build
WORKDIR /app/frontend
COPY frontend/package*.json ./
RUN npm ci
COPY frontend/ ./
RUN npm run build

# Stage 2: Build .NET 8 API
FROM mcr.microsoft.com/dotnet/sdk:8.0 AS backend-build
WORKDIR /app
COPY MiniTradingPlatform.sln ./
COPY src/TradingPlatform.Api/TradingPlatform.Api.csproj src/TradingPlatform.Api/
COPY tests/TradingPlatform.Tests/TradingPlatform.Tests.csproj tests/TradingPlatform.Tests/
RUN dotnet restore

COPY src/ src/
COPY tests/ tests/
COPY --from=frontend-build /app/src/TradingPlatform.Api/wwwroot src/TradingPlatform.Api/wwwroot
RUN dotnet publish src/TradingPlatform.Api/TradingPlatform.Api.csproj -c Release -o /out --no-restore

# Stage 3: Runtime
FROM mcr.microsoft.com/dotnet/aspnet:8.0 AS runtime
WORKDIR /app
EXPOSE 8080
ENV ASPNETCORE_URLS=http://+:8080
ENV ConnectionStrings__DefaultConnection="Data Source=/app/data/trading.db"
RUN mkdir -p /app/data
COPY --from=backend-build /out ./
ENTRYPOINT ["dotnet", "TradingPlatform.Api.dll"]
