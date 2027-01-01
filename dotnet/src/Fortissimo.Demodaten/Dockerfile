# Erzeugt den Demobestand und beendet sich. Laeuft im Demo-Stack einmalig vor dem
# Backend (docker-compose.demo.yml); der Build folgt dem des Backends.
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY dotnet/global.json dotnet/Directory.Build.props dotnet/Directory.Packages.props ./
COPY dotnet/src/Fortissimo.Shared/Fortissimo.Shared.csproj src/Fortissimo.Shared/
COPY dotnet/src/Fortissimo.Data/Fortissimo.Data.csproj src/Fortissimo.Data/
COPY dotnet/src/Fortissimo.Demodaten/Fortissimo.Demodaten.csproj src/Fortissimo.Demodaten/
RUN dotnet restore src/Fortissimo.Demodaten/Fortissimo.Demodaten.csproj
COPY dotnet/src src
RUN dotnet publish src/Fortissimo.Demodaten/Fortissimo.Demodaten.csproj -c Release -o /app --no-restore

FROM mcr.microsoft.com/dotnet/runtime:10.0
WORKDIR /app
COPY --from=build /app .
ENTRYPOINT ["dotnet", "Fortissimo.Demodaten.dll"]
