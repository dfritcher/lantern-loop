FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY shared/ shared/
COPY server/ server/
RUN dotnet publish server/LanternLoop.Server -c Release -o /app

FROM mcr.microsoft.com/dotnet/aspnet:10.0
WORKDIR /app
COPY --from=build /app .
ENV Database=/tmp/lantern-loop.db
# Hosts such as Render choose the port and pass it in PORT.
CMD ["sh", "-c", "exec dotnet LanternLoop.Server.dll --urls http://0.0.0.0:${PORT:-8080}"]
