FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /source
COPY global.json Directory.*.props ./
COPY src/ src/
RUN dotnet publish src/MessageApp.Web -c Release -o /app

FROM mcr.microsoft.com/dotnet/aspnet:10.0
WORKDIR /app
COPY --from=build /app .
# Created here so that the named volume mounted on it belongs to the app's user.
RUN mkdir -p /keys && chown $APP_UID /keys
ENV HOME=/keys
USER $APP_UID
ENTRYPOINT ["dotnet", "MessageApp.Web.dll"]
