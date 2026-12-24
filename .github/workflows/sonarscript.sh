#!/bin/bash

./.sonar/scanner/dotnet-sonarscanner begin /k:"DEFRA_trade-imports-data-api" /o:"defra" /d:sonar.token="${{ secrets.SONAR_TOKEN }}" /d:sonar.host.url="https://sonarcloud.io" /d:sonar.cs.vscoveragexml.reportsPaths=coverage*.xml
dotnet nuget remove source defra
dotnet nuget add source --username USERNAME --password ${{ env.GITHUB_TOKEN }} --store-password-in-clear-text --name defra "https://nuget.pkg.github.com/${{ github.repository_owner }}/index.json"
dotnet build --no-incremental
./.sonar/coverage/dotnet-coverage collect "dotnet test tests/Api.Client.Tests" -f xml -o "coverage.Api.Client.Tests.xml"
./.sonar/coverage/dotnet-coverage collect "dotnet test tests/Api.Tests" -f xml -o "coverage.Api.Tests.xml"
./.sonar/coverage/dotnet-coverage collect "dotnet test tests/Data.Tests" -f xml -o "coverage.Data.Tests.xml"
./.sonar/scanner/dotnet-sonarscanner end /d:sonar.token="${{ secrets.SONAR_TOKEN }}"