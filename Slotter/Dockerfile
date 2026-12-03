FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS base
# libldap is required by System.DirectoryServices.Protocols for the optional LDAP sign-in
RUN apt-get update && apt-get install -y --no-install-recommends libldap2 && rm -rf /var/lib/apt/lists/*
# Default location of app.db (connection string DataSource=Data/app.db); mount a volume here to keep data.
RUN mkdir -p /app/Data && chown $APP_UID /app/Data
USER $APP_UID
WORKDIR /app
EXPOSE 8080
EXPOSE 8081

FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
ARG BUILD_CONFIGURATION=Release
WORKDIR /src
COPY ["Slotter/Slotter.csproj", "Slotter/"]
RUN dotnet restore "Slotter/Slotter.csproj"
COPY . .
WORKDIR "/src/Slotter"
RUN dotnet build "./Slotter.csproj" -c $BUILD_CONFIGURATION -o /app/build

FROM build AS publish
ARG BUILD_CONFIGURATION=Release
RUN dotnet publish "./Slotter.csproj" -c $BUILD_CONFIGURATION -o /app/publish /p:UseAppHost=false

FROM base AS final
WORKDIR /app
COPY --from=publish /app/publish .
ENTRYPOINT ["dotnet", "Slotter.dll"]
