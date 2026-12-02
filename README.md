# Money Flow

A single-user personal money-flow tracker built with PostgreSQL, ASP.NET Core, Next.js, and Flutter.

## Workspace

- `apps/api` is the ASP.NET Core API and EF Core data model.
- `apps/web` is the Next.js web client.
- `apps/mobile` is the Flutter mobile client.
- `render.yaml` configures the API as a separate Render web service. Its Dockerfile is scoped to the API only.

## Cycle behavior

Saving a Salary starts a new cycle. Before it starts, the API closes the active cycle and records every positive Cash, UPI, and UPI Light balance as a Savings sweep. Cash Taken IDs belong to their cycle, so their remaining cash is included in the Cash wallet balance and swept with it. Loans, savings, and unresolved Spends Other debts remain cycle independent.

## Run

Local development does not require Docker. Set `ConnectionStrings__MoneyFlow` to a PostgreSQL connection string, then run the API and web app in separate terminals. For local PostgreSQL, install PostgreSQL directly. You can also point the API at a Neon development database.

Run the API with `dotnet run --project apps/api/MoneyFlow.Api`. It reads `ConnectionStrings__MoneyFlow`, listens on `http://localhost:5080` from the launch profile, and creates the initial schema on startup.

Run the web client with `npm install` and `npm run dev` from `apps/web`. Copy `.env.example` to `.env.local` for local settings. The web app reads `NEXT_PUBLIC_API_URL` and defaults to `http://localhost:5080`.

Run the mobile client with `flutter pub get` and `flutter run` from `apps/mobile`. The default API address is for the Android emulator. Set `--dart-define=MONEY_FLOW_API=http://HOST:5080` for a physical device or a different emulator.

## Deploy each part separately

1. Create a Neon PostgreSQL project and copy its pooled or direct connection string. Store it as `ConnectionStrings__MoneyFlow` in the Render API service environment. Do not put database credentials in the web app.
2. Import this repository into Render using `render.yaml`. Set `AllowedOrigins` to the exact Vercel web origin, such as `https://your-project.vercel.app`. Render builds only `apps/api/MoneyFlow.Api/Dockerfile`.
3. Import this repository as a Vercel project and set its Root Directory to `apps/web`. Set `NEXT_PUBLIC_API_URL` to the Render API URL, such as `https://money-flow-api.onrender.com`.
4. After changing either provider URL, redeploy the corresponding service. The browser calls the Render API directly, so its origin must be included in `AllowedOrigins`.

The Render Dockerfile packages the API for Render's service runtime. It does not combine the web app, API, and database into one deployment. Local development runs the web app and API directly and needs no Docker daemon.

The API has been built successfully with .NET 8, and the web app has returned HTTP 200 locally. The full dashboard needs an accessible PostgreSQL database to load live data. The Flutter app currently contains a connected dashboard, with mobile entry screens still to be added.
