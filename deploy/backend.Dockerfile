
FROM mcr.microsoft.com/dotnet/sdk:11.0 AS build

WORKDIR /src

COPY . .

RUN dotnet restore "Campus_Bazaar v1/Campus_Bazaar v1.csproj"

RUN dotnet publish "Campus_Bazaar v1/Campus_Bazaar v1.csproj" -c Release --no-restore -o /app/publish

FROM mcr.microsoft.com/dotnet/aspnet:11.0 AS runtime

WORKDIR /app

ENV ASPNETCORE_URLS=http://+:8080

EXPOSE 8080

COPY --from=build /app/publish .

ENTRYPOINT ["dotnet", "Campus_Bazaar v1.dll"]
