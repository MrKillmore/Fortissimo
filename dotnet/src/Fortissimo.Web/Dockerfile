FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /quelle
COPY dotnet/global.json dotnet/Directory.Build.props dotnet/Directory.Packages.props ./
COPY dotnet/src/Fortissimo.Shared/ src/Fortissimo.Shared/
COPY dotnet/src/Fortissimo.Web/ src/Fortissimo.Web/
RUN dotnet publish src/Fortissimo.Web/Fortissimo.Web.csproj -c Release -o /veroeffentlicht

FROM nginx:1.27-alpine
COPY --from=build /veroeffentlicht/wwwroot /usr/share/nginx/html
COPY dotnet/src/Fortissimo.Web/nginx.conf /etc/nginx/conf.d/default.conf
COPY LICENSE LICENSE-EXCEPTION.md /usr/share/licenses/fortissimo/
COPY licenses /usr/share/licenses/fortissimo/licenses
EXPOSE 80
