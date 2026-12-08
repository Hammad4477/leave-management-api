FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY LeaveManagement.slnx ./
COPY src/LeaveManagement.Api/LeaveManagement.Api.csproj src/LeaveManagement.Api/
COPY tests/LeaveManagement.Tests/LeaveManagement.Tests.csproj tests/LeaveManagement.Tests/
RUN dotnet restore
COPY . .
RUN dotnet publish src/LeaveManagement.Api -c Release -o /app --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:10.0
WORKDIR /app
COPY --from=build /app .
USER app
ENV ASPNETCORE_HTTP_PORTS=8080
EXPOSE 8080
ENTRYPOINT ["dotnet", "LeaveManagement.Api.dll"]
