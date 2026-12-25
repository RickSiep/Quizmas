FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY Quizmas.Server/Quizmas.Server.csproj Quizmas.Server/
COPY Quizmas.Shared/Quizmas.Shared.csproj Quizmas.Shared/
RUN dotnet restore Quizmas.Server/Quizmas.Server.csproj
COPY Quizmas.Server/ Quizmas.Server/
COPY Quizmas.Shared/ Quizmas.Shared/
RUN dotnet publish Quizmas.Server/Quizmas.Server.csproj -c Release --no-restore -o /app

FROM mcr.microsoft.com/dotnet/aspnet:10.0
WORKDIR /app
COPY --from=build /app .
USER $APP_UID
ENTRYPOINT ["dotnet", "Quizmas.Server.dll"]
