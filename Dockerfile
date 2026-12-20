FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

ARG GITHUB_PACKAGES_USERNAME=viac5

# Копируем NuGet.config и csproj для слоёного кэша зависимостей
COPY identity/NuGet.config ./
COPY identity/identity/identity.csproj identity/identity/

RUN --mount=type=secret,id=github_packages_token \
    export NuGetPackageSourceCredentials_github="Username=${GITHUB_PACKAGES_USERNAME};Password=$(cat /run/secrets/github_packages_token);ValidAuthenticationTypes=Basic" && \
    dotnet restore identity/identity/identity.csproj --configfile NuGet.config

COPY identity/identity/ identity/identity/

RUN --mount=type=secret,id=github_packages_token \
    export NuGetPackageSourceCredentials_github="Username=${GITHUB_PACKAGES_USERNAME};Password=$(cat /run/secrets/github_packages_token);ValidAuthenticationTypes=Basic" && \
    dotnet publish identity/identity/identity.csproj --configuration Release --output /app/publish --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS runtime
WORKDIR /app

ENV ASPNETCORE_Kestrel__Endpoints__Http__Url=http://+:8080 \
    ASPNETCORE_Kestrel__Endpoints__Http__Protocols=Http1 \
    ASPNETCORE_Kestrel__Endpoints__Grpc__Url=http://+:8081 \
    ASPNETCORE_Kestrel__Endpoints__Grpc__Protocols=Http2

EXPOSE 8080 8081

COPY --from=build /app/publish ./
ENTRYPOINT ["dotnet", "identity.dll"]
