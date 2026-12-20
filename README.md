# household-tasks – ניהול משימות הבית

מערכת ווב שעונה על השאלה **"מה אני עושה היום ובאיזו שעה"**, בהתחשב בזמינות, בשבת ובחגים.

הפרויקט בשלב א׳, צעד 1 (שלד). עדיין אין בו תכונות.

## מה יש בפרויקט

- `src/HouseholdTasks.Web` – ה-API והאתר (ASP.NET Core). מגיש גם את ה-React שנבנה.
- `client` – אפליקציית React (Vite, TypeScript, עברית ו-RTL).
- `src/HouseholdTasks.Worker` – שירות רקע שישלח תזכורות.
- `src/HouseholdTasks.Core` – מושגי הליבה, הכללים והממשקים (עדיין ריק).
- `src/HouseholdTasks.Service` – הלוגיקה והתהליכים (עדיין ריק).
- `src/HouseholdTasks.Data` – גישה למסד הנתונים (עדיין ריק).
- `tests/HouseholdTasks.Tests` – טסטים.
- `Dockerfile` – image אחד ל-web ול-worker.
- `docker-compose.yml` – מריץ web, worker, PostgreSQL ו-Mailpit (תיבת מייל לבדיקות).

## דרישות

- Docker Desktop.
- לפיתוח בלי Docker: .NET 9 ו-Node 22.

## הרצה עם Docker

1. העתיקי את `.env.example` לקובץ `.env`, והחליפי את `change-me` בסיסמה משלך.
2. הריצי:

   ```
   docker compose up --build
   ```

3. פתחי בדפדפן:
   - האתר: http://localhost:8080
   - בדיקת בריאות: http://localhost:8080/health
   - תיבת המייל לבדיקות (Mailpit): http://localhost:8025

לעצירה: `docker compose down`.
למחיקה גם של נתוני המסד: `docker compose down -v`.

## טסטים

```
dotnet test
```

## פיתוח ה-React בנפרד

```
cd client
npm install
npm run dev
```

## CI

בכל דחיפה ל-`master` ובכל pull request, GitHub Actions בונה את ה-.NET ומריץ טסטים, בונה את ה-React, ובונה את ה-image של Docker (בלי לפרסם אותו).
