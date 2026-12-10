FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build
WORKDIR /src

COPY ["Backend_RealEstate.csproj", "./"]
RUN dotnet restore "Backend_RealEstate.csproj"

COPY . .
RUN dotnet publish "Backend_RealEstate.csproj" -c Release -o /app/publish /p:UseAppHost=false

FROM mcr.microsoft.com/dotnet/aspnet:8.0 AS runtime
WORKDIR /app

ENV ASPNETCORE_ENVIRONMENT=Production
ENV ASPNETCORE_URLS=http://0.0.0.0:5180

COPY --from=build /app/publish .

EXPOSE 5180

ENTRYPOINT ["dotnet", "Backend_RealEstate.dll"]
