# One image: the C# API, which also serves the built React app from wwwroot.

FROM node:22-alpine AS web
WORKDIR /web
COPY web/package.json web/package-lock.json ./
RUN npm ci
COPY web/ .
RUN npm run build

FROM mcr.microsoft.com/dotnet/sdk:10.0 AS api
WORKDIR /src
COPY api/Terrace.Api/Terrace.Api.csproj Terrace.Api/
RUN dotnet restore Terrace.Api/Terrace.Api.csproj
COPY api/Terrace.Api/ Terrace.Api/
RUN dotnet publish Terrace.Api/Terrace.Api.csproj -c Release -o /app --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:10.0
WORKDIR /app
COPY --from=api /app .
COPY --from=web /web/dist ./wwwroot
EXPOSE 8080
# Pass the key at run time, never bake it into the image:
#   docker run -p 5090:8080 -e FootballData__ApiKey=<key> terrace
ENTRYPOINT ["dotnet", "Terrace.Api.dll"]
