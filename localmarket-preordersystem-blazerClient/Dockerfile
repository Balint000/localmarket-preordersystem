FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS base
USER $APP_UID
WORKDIR /app
EXPOSE 8080
EXPOSE 8081


FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
ARG BUILD_CONFIGURATION=Release
WORKDIR /src
COPY ["localmarket-preordersystem-blazerClient/localmarket-preordersystem-blazerClient.csproj", "localmarket-preordersystem-blazerClient/"]
RUN dotnet restore "./localmarket-preordersystem-blazerClient/localmarket-preordersystem-blazerClient.csproj"
COPY . .
WORKDIR "/src/localmarket-preordersystem-blazerClient"
RUN dotnet build "./localmarket-preordersystem-blazerClient.csproj" -c $BUILD_CONFIGURATION -o /app/build

FROM build AS publish
ARG BUILD_CONFIGURATION=Release
RUN dotnet publish "./localmarket-preordersystem-blazerClient.csproj" -c $BUILD_CONFIGURATION -o /app/publish /p:UseAppHost=false

FROM base AS final
WORKDIR /app
COPY --from=publish /app/publish .
ENTRYPOINT ["dotnet", "localmarket-preordersystem-blazerClient.dll"]