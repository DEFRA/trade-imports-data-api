# Base dotnet image
FROM mcr.microsoft.com/dotnet/aspnet:11.0.1 AS base
WORKDIR /app
EXPOSE 80
EXPOSE 443

# Add curl to template.
# CDP PLATFORM HEALTHCHECK REQUIREMENT
# Remove Pebble (unused service manager in the Ubuntu base image) whose embedded
# Go stdlib is flagged as vulnerable. Not managed by dpkg, so apt can't patch it.
RUN apt update && \
    apt upgrade -y && \
    apt install curl -y && \
    apt-get clean && \
    rm -rf /var/lib/apt/lists/* && \
    rm -f /usr/bin/pebble && \
    rm -rf /var/lib/pebble

FROM mcr.microsoft.com/dotnet/sdk:11.0 AS build

ARG VACUUM_VERSION=0.17.6
WORKDIR /tmp/vacuum
RUN wget --secure-protocol=TLSv1_2 "https://github.com/daveshanley/vacuum/releases/download/v${VACUUM_VERSION}/vacuum_${VACUUM_VERSION}_linux_x86_64.tar.gz" -q -O vacuum.tar.gz && \
    tar zxvf "vacuum.tar.gz" && \
    mv vacuum /usr/bin/vacuum

WORKDIR /src

COPY .config/dotnet-tools.json .config/dotnet-tools.json
COPY .csharpierrc .csharpierrc
COPY .vacuum.yml .vacuum.yml

RUN dotnet tool restore

COPY src/Api/Api.csproj src/Api/Api.csproj
COPY src/Api.Client/Api.Client.csproj src/Api.Client/Api.Client.csproj
COPY src/Domain/Domain.csproj src/Domain/Domain.csproj
COPY src/Data/Data.csproj src/Data/Data.csproj
COPY tests/Api.Client.Tests/Api.Client.Tests.csproj tests/Api.Client.Tests/Api.Client.Tests.csproj
COPY tests/Testing/Testing.csproj tests/Testing/Testing.csproj
COPY tests/Api.Tests/Api.Tests.csproj tests/Api.Tests/Api.Tests.csproj
COPY tests/Api.IntegrationTests/Api.IntegrationTests.csproj tests/Api.IntegrationTests/Api.IntegrationTests.csproj
COPY tests/Data.Tests/Data.Tests.csproj tests/Data.Tests/Data.Tests.csproj
COPY Defra.TradeImportsDataApi.sln Defra.TradeImportsDataApi.sln
COPY Directory.Build.props Directory.Build.props

COPY src/Api src/Api
COPY src/Api.Client src/Api.Client
COPY src/Domain src/Domain
COPY src/Data src/Data
COPY tests/Api.Client.Tests tests/Api.Client.Tests
COPY tests/Testing tests/Testing
COPY tests/Api.Tests tests/Api.Tests
COPY tests/Api.IntegrationTests tests/Api.IntegrationTests
COPY tests/Data.Tests tests/Data.Tests

RUN dotnet csharpier check .

COPY NuGet.config NuGet.config
ARG DEFRA_NUGET_PAT

RUN dotnet restore

RUN dotnet build src/Api/Api.csproj --no-restore -c Release

COPY src/Api/appsettings.json .
#This is commented out because there is a conflict of running this due to .net version.  This needs updating to move away from swagger
#RUN dotnet swagger tofile --output openapi.json ./src/Api/bin/Release/net10.0/Defra.TradeImportsDataApi.Api.dll v1
#RUN vacuum lint -e -r .vacuum.yml openapi.json

RUN dotnet test --no-restore --filter "Category!=IntegrationTest"

FROM build AS publish

RUN dotnet publish src/Api -c Release -o /app/publish /p:UseAppHost=false

ENV ASPNETCORE_FORWARDEDHEADERS_ENABLED=true

FROM base AS final

WORKDIR /app

COPY --from=publish /app/publish .

EXPOSE 8085
USER app
ENTRYPOINT ["dotnet", "Defra.TradeImportsDataApi.Api.dll"]
