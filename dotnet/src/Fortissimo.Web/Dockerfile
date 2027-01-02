# Die Ausgabe ist unabhängig von der Prozessorart, deshalb baut das SDK immer nativ.
FROM --platform=$BUILDPLATFORM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /quelle
COPY dotnet/global.json dotnet/Directory.Build.props dotnet/Directory.Packages.props ./
COPY dotnet/src/Fortissimo.Shared/ src/Fortissimo.Shared/
COPY dotnet/src/Fortissimo.Web/ src/Fortissimo.Web/
RUN dotnet publish src/Fortissimo.Web/Fortissimo.Web.csproj -c Release -o /veroeffentlicht
COPY tools/lizenzen-sammeln.sh /tmp/
RUN sh /tmp/lizenzen-sammeln.sh /lizenzen

FROM nginx:1.27-alpine
COPY --from=build /veroeffentlicht/wwwroot /usr/share/nginx/html
COPY dotnet/src/Fortissimo.Web/nginx.conf /etc/nginx/conf.d/default.conf
COPY LICENSE LICENSE-EXCEPTION.md /usr/share/licenses/fortissimo/
COPY licenses /usr/share/licenses/fortissimo/licenses
COPY --from=build /lizenzen /usr/share/licenses/fortissimo/licenses/pakete
# Dateirechte kommen aus dem Build-Kontext; der Webserver liest als eigener Benutzer.
RUN chmod -R a+rX /usr/share/nginx/html
EXPOSE 80
HEALTHCHECK --interval=30s --timeout=5s --retries=3 CMD wget -q -O /dev/null http://127.0.0.1/ || exit 1
