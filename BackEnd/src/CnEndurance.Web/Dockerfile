# Imagem da aplicação (multi-stage). Build com BackEnd/ como contexto:
#   docker build -f src/CnEndurance.Web/Dockerfile -t cnendurance-web .   (a partir de BackEnd/)
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY src/CnEndurance.Web/CnEndurance.Web.csproj src/CnEndurance.Web/
RUN dotnet restore src/CnEndurance.Web/CnEndurance.Web.csproj
COPY src/CnEndurance.Web/ src/CnEndurance.Web/
RUN dotnet publish src/CnEndurance.Web/CnEndurance.Web.csproj -c Release -o /app/publish --no-restore /p:UseAppHost=false

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS final
WORKDIR /app
ENV ASPNETCORE_URLS=http://+:8080 \
    ASPNETCORE_ENVIRONMENT=Production \
    DOTNET_RUNNING_IN_CONTAINER=true \
    UseHttpsRedirection=false
# HTTPS fica no proxy (Traefik do Dokploy) em produção.
COPY --from=build /app/publish .
# Usuário não-root (já existe na imagem oficial do .NET 8+).
USER $APP_UID
EXPOSE 8080
# Saúde: GET /health (a imagem aspnet não traz curl; monitore pelo proxy/orquestrador).
ENTRYPOINT ["dotnet", "CnEndurance.Web.dll"]
