FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build
WORKDIR /src
COPY ["MoneyFlow.Api.csproj", "./"]
RUN dotnet restore ./MoneyFlow.Api.csproj
COPY . ./
RUN dotnet publish MoneyFlow.Api.csproj -c Release -o /app/publish --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:8.0 AS runtime
WORKDIR /app
COPY --from=build /app/publish ./
EXPOSE 10000
ENTRYPOINT ["dotnet", "MoneyFlow.Api.dll"]
