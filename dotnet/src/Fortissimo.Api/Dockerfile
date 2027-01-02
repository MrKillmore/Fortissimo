# Build-Kontext ist das Projektverzeichnis (docker-compose.sharp.yml), damit VERSION
# und CHANGELOG.md ins Image kommen - wie beim NestJS-Backend.
# Die Ausgabe ist unabhängig von der Prozessorart, deshalb baut das SDK immer nativ.
FROM --platform=$BUILDPLATFORM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY dotnet/global.json dotnet/Directory.Build.props dotnet/Directory.Packages.props dotnet/Fortissimo.sln ./
COPY dotnet/src/Fortissimo.Shared/Fortissimo.Shared.csproj src/Fortissimo.Shared/
COPY dotnet/src/Fortissimo.Data/Fortissimo.Data.csproj src/Fortissimo.Data/
COPY dotnet/src/Fortissimo.Api/Fortissimo.Api.csproj src/Fortissimo.Api/
RUN dotnet restore src/Fortissimo.Api/Fortissimo.Api.csproj
COPY dotnet/src src
RUN dotnet publish src/Fortissimo.Api/Fortissimo.Api.csproj -c Release -o /app --no-restore
COPY tools/lizenzen-sammeln.sh /tmp/
RUN sh /tmp/lizenzen-sammeln.sh /lizenzen

# Debian-basiert statt Alpine: ICU und tzdata fuer Europe/Berlin sind enthalten.
FROM mcr.microsoft.com/dotnet/aspnet:10.0
WORKDIR /app
# Ablage der Dateianhaenge; im Betrieb liegt hier ein Volume.
RUN mkdir -p /data/dateien && chown app:app /data/dateien
COPY --from=build /app .
COPY VERSION CHANGELOG.md LICENSE LICENSE-EXCEPTION.md ./
COPY licenses licenses
COPY --from=build /lizenzen licenses/pakete
# Dateirechte kommen aus dem Build-Kontext; der Benutzer "app" muss alles lesen können.
RUN chmod -R a+rX /app
EXPOSE 3001
USER app
# Das Basis-Image hat weder curl noch wget; die Prüfung spricht HTTP über bash.
HEALTHCHECK --interval=30s --timeout=5s --start-period=60s --retries=3 \
  CMD bash -c 'exec 3<>/dev/tcp/127.0.0.1/${PORT:-3001} && printf "GET /health HTTP/1.0\r\n\r\n" >&3 && head -n 1 <&3 | grep -q " 200 "'
ENTRYPOINT ["dotnet", "Fortissimo.Api.dll"]
