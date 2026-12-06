FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /source
COPY src/ src/
RUN dotnet restore src/GlobalTrade.Worker/GlobalTrade.Worker.csproj
RUN dotnet publish src/GlobalTrade.Worker/GlobalTrade.Worker.csproj --configuration Release --no-restore --output /publish

FROM mcr.microsoft.com/dotnet/runtime:10.0 AS runtime
WORKDIR /app
COPY --from=build /publish .
USER $APP_UID
ENTRYPOINT ["dotnet", "GlobalTrade.Worker.dll"]
