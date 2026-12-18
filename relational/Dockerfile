# syntax=docker/dockerfile:1
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY Directory.Build.props Football.Relational.slnx ./
COPY src/Football.Relational.Domain/Football.Relational.Domain.csproj src/Football.Relational.Domain/
COPY src/Football.Relational.Infrastructure/Football.Relational.Infrastructure.csproj src/Football.Relational.Infrastructure/
COPY src/Football.Relational.Api/Football.Relational.Api.csproj src/Football.Relational.Api/
RUN dotnet restore src/Football.Relational.Api/Football.Relational.Api.csproj
COPY src/ src/
RUN dotnet publish src/Football.Relational.Api/Football.Relational.Api.csproj -c Release -o /app --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:10.0
WORKDIR /app
COPY --from=build /app .
USER $APP_UID
EXPOSE 8080
ENTRYPOINT ["dotnet", "Football.Relational.Api.dll"]
