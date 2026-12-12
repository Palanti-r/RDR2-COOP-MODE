FROM mcr.microsoft.com/dotnet/sdk:9.0 AS build
WORKDIR /src
COPY src/Net/ src/Net/
COPY voice/Room.cs voice/Room.cs
COPY server-csharp/ server-csharp/
RUN dotnet publish server-csharp/RDR2Coop.Server.csproj -c Release -o /out --no-self-contained

FROM mcr.microsoft.com/dotnet/runtime:9.0
WORKDIR /app
COPY --from=build /out/ ./
USER $APP_UID
EXPOSE 27460/udp 64738/tcp
ENTRYPOINT ["dotnet", "RDR2Coop.Server.dll"]
