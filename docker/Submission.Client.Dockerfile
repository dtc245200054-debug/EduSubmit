FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build

WORKDIR /src

COPY EduSubmit.slnx ./
COPY src ./src

RUN dotnet publish src/Submission.Client/Submission.Client.csproj \
    -c Release \
    -o /app/publish \
    /p:UseAppHost=false

FROM mcr.microsoft.com/dotnet/runtime:10.0

WORKDIR /app

COPY --from=build /app/publish .

ENTRYPOINT ["dotnet", "Submission.Client.dll"]