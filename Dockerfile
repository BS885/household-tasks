# syntax=docker/dockerfile:1

# ---------- שלב 1: בניית ה-React ----------
FROM node:22-alpine AS client-build
WORKDIR /client
COPY src/HouseholdTasks.Web/ClientApp/package*.json ./
RUN npm ci
COPY src/HouseholdTasks.Web/ClientApp/ ./
RUN npm run build

# ---------- שלב 2: קומפילציה ופרסום של ה-.NET ----------
FROM mcr.microsoft.com/dotnet/sdk:9.0 AS dotnet-build
WORKDIR /src
COPY HouseholdTasks.sln ./
COPY src/HouseholdTasks.Core/*.csproj src/HouseholdTasks.Core/
COPY src/HouseholdTasks.Service/*.csproj src/HouseholdTasks.Service/
COPY src/HouseholdTasks.Data/*.csproj src/HouseholdTasks.Data/
COPY src/HouseholdTasks.Web/*.csproj src/HouseholdTasks.Web/
COPY src/HouseholdTasks.Worker/*.csproj src/HouseholdTasks.Worker/
COPY tests/HouseholdTasks.Tests/*.csproj tests/HouseholdTasks.Tests/
RUN dotnet restore
COPY src/ src/
COPY tests/ tests/
RUN dotnet publish src/HouseholdTasks.Web/HouseholdTasks.Web.csproj -c Release -o /out/web --no-restore \
 && dotnet publish src/HouseholdTasks.Worker/HouseholdTasks.Worker.csproj -c Release -o /out/worker --no-restore

# ---------- שלב 3: ה-image הסופי (ריצה בלבד) ----------
FROM mcr.microsoft.com/dotnet/aspnet:9.0 AS final
WORKDIR /app
COPY --from=dotnet-build /out/web ./web
COPY --from=dotnet-build /out/worker ./worker
COPY --from=client-build /client/dist ./web/wwwroot
# הרצה כמשתמש רגיל ולא כ-root (המשתמש "app" קיים ב-image הרשמי)
USER $APP_UID
EXPOSE 8080
# תיקיית העבודה היא גם "שורש התוכן" של ASP.NET: משם נטענים appsettings ו-wwwroot
WORKDIR /app/web
# אותו image גם ל-web וגם ל-worker. ברירת המחדל: web.
# ה-worker מקבל ב-compose working_dir=/app/worker ו-command אחר
ENTRYPOINT ["dotnet"]
CMD ["HouseholdTasks.Web.dll"]
