FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build
WORKDIR /src
COPY myWebApi1/myWebApi1.csproj myWebApi1/
RUN dotnet restore myWebApi1/myWebApi1.csproj
COPY myWebApi1/ myWebApi1/
RUN dotnet publish myWebApi1/myWebApi1.csproj -c Release -o /app --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:8.0
WORKDIR /app
COPY --from=build /app .
USER $APP_UID
ENTRYPOINT ["dotnet", "myWebApi1.dll"]
