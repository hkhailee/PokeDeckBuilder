# See https://aka.ms/customizecontainer to learn how to customize your debug container and how Visual Studio uses this Dockerfile to build your images for faster debugging.

# This stage is used when running from VS in fast mode (Default for Debug configuration)
FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS base
USER $APP_UID
WORKDIR /app


# This stage is used to build the service project
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
ARG BUILD_CONFIGURATION=Release
WORKDIR /src
COPY ["DeckBuilder.Worker/DeckBuilder.Worker.csproj", "DeckBuilder.Worker/"]
COPY ["DeckBuilder.Api/DeckBuilder.Api.csproj", "DeckBuilder.Api/"]
COPY ["DeckBuilder.Shared/DeckBuilder.Shared.csproj", "DeckBuilder.Shared/"]
RUN dotnet restore "./DeckBuilder.Worker/DeckBuilder.Worker.csproj"
COPY . .
WORKDIR "/src/DeckBuilder.Worker"
RUN dotnet build "./DeckBuilder.Worker.csproj" -c $BUILD_CONFIGURATION -o /app/build

# This stage is used to publish the service project to be copied to the final stage
FROM build AS publish
ARG BUILD_CONFIGURATION=Release
RUN dotnet publish "./DeckBuilder.Worker.csproj" -c $BUILD_CONFIGURATION -o /app/publish /p:UseAppHost=false

# This stage is used in production or when running from VS in regular mode (Default when not using the Debug configuration)
FROM base AS final
WORKDIR /app
COPY --from=publish /app/publish .
ENTRYPOINT ["dotnet", "DeckBuilder.Worker.dll"]