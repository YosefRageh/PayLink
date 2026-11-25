# Build stage
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

COPY ["PayLink/src/PayLink.API/PayLink.API.csproj", "PayLink/src/PayLink.API/"]
COPY ["PayLink/src/PayLink.Application/PayLink.Application.csproj", "PayLink/src/PayLink.Application/"]
COPY ["PayLink/src/PayLink.Domain/PayLink.Domain.csproj", "PayLink/src/PayLink.Domain/"]
COPY ["PayLink/src/PayLink.Infrastructure/PayLink.Infrastructure.csproj", "PayLink/src/PayLink.Infrastructure/"]

RUN dotnet restore "PayLink/src/PayLink.API/PayLink.API.csproj"

COPY . .

WORKDIR /src/PayLink/src/PayLink.API
RUN dotnet publish "PayLink.API.csproj" -c Release -o /app/publish /p:UseAppHost=false

# Runtime stage
FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS final
WORKDIR /app

COPY --from=build /app/publish .

ENV ASPNETCORE_HTTP_PORTS=8080
EXPOSE 8080

ENTRYPOINT ["dotnet", "PayLink.API.dll"]