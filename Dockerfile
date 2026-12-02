FROM mcr.microsoft.com/dotnet/aspnet:10.0
WORKDIR /app
COPY --chown=$APP_UID:$APP_UID . .
USER $APP_UID
EXPOSE 8080
ENTRYPOINT ["dotnet", "InventraAI.API.dll"]
