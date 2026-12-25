FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY ERP/InventoryProcurement.csproj ERP/
COPY Tests/Tests.csproj Tests/
RUN dotnet restore Tests/Tests.csproj
COPY ERP/ ERP/
RUN dotnet publish ERP/InventoryProcurement.csproj -c Release --no-restore -o /app

# Used by "docker compose run tests". Not part of the application image.
FROM build AS tests
COPY Tests/ Tests/
RUN dotnet build Tests/Tests.csproj --no-restore
ENTRYPOINT ["dotnet", "run", "--no-build", "--project", "Tests/Tests.csproj"]

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS app
WORKDIR /app
COPY --from=build /app .
# The sign-in keys are kept in a volume, so restarts do not log everyone out.
RUN mkdir keys && chown $APP_UID keys
USER $APP_UID
ENTRYPOINT ["dotnet", "InventoryProcurement.dll"]
