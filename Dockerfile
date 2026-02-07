FROM mcr.microsoft.com/dotnet/aspnet:8.0 AS base
WORKDIR /app
EXPOSE 5000

FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build
WORKDIR /src

COPY ["src/PaymentService.API/PaymentService.API.csproj", "src/PaymentService.API/"]
COPY ["src/PaymentService.Application/PaymentService.Application.csproj", "src/PaymentService.Application/"]
COPY ["src/PaymentService.Infrastructure/PaymentService.Infrastructure.csproj", "src/PaymentService.Infrastructure/"]
COPY ["src/PaymentService.Core/PaymentService.Core.csproj", "src/PaymentService.Core/"]

RUN dotnet restore "src/PaymentService.API/PaymentService.API.csproj"

COPY . .
WORKDIR "/src/src/PaymentService.API"
RUN dotnet build "PaymentService.API.csproj" -c Release -o /app/build

FROM build AS publish
RUN dotnet publish "PaymentService.API.csproj" -c Release -o /app/publish /p:UseAppHost=false

FROM base AS final
WORKDIR /app
COPY --from=publish /app/publish .
ENTRYPOINT ["dotnet", "PaymentService.API.dll"]
