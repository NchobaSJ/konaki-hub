FROM mcr.microsoft.com/dotnet/sdk:10.0

RUN install -d -m 0700 /root/.aspnet/DataProtection-Keys

WORKDIR /app

EXPOSE 8080

ENV ASPNETCORE_URLS=http://+:8080

CMD ["dotnet", "watch", "--project", \
     "src/Konaki.Api/Konaki.Api.csproj", \
     "run", "--no-launch-profile"]
