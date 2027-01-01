# Build-Kontext ist das Projektverzeichnis (docker-compose.sharp.yml), damit VERSION
# und CHANGELOG.md ins Image kommen - wie beim NestJS-Backend.
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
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
COPY --from=build /app .
COPY VERSION CHANGELOG.md LICENSE LICENSE-EXCEPTION.md ./
COPY licenses licenses
COPY --from=build /lizenzen licenses/pakete
EXPOSE 3001
ENTRYPOINT ["dotnet", "Fortissimo.Api.dll"]
