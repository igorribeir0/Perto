# Build do piloto Perto WhatsApp para hospedagem 24/7.
# Configure o Root Directory do serviço Railway como backend/Perto.WhatsAppPilot.
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY Perto.WhatsAppPilot.csproj ./
RUN dotnet restore ./Perto.WhatsAppPilot.csproj
COPY . ./
RUN dotnet publish ./Perto.WhatsAppPilot.csproj -c Release -o /app/publish --no-restore /p:UseAppHost=false

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS runtime
WORKDIR /app
COPY --from=build /app/publish ./
ENV ASPNETCORE_ENVIRONMENT=Production
USER $APP_UID
# Railway disponibiliza PORT automaticamente. Escutar em 0.0.0.0 é obrigatório na nuvem.
ENTRYPOINT ["sh", "-c", "exec dotnet Perto.WhatsAppPilot.dll --urls http://0.0.0.0:${PORT:-8080}"]
