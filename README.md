# 🎯 FocusPoints – Gamified App & Web Blocker

A productivity system that combines a task manager with a hard distraction blocker (in the style of *StayFocusd*) on the phone (Android) and in the browser (Google Chrome).

Complete your planned tasks, earn points and spend them in the **Time Shop** on minutes of access to blocked apps and websites (e.g. YouTube, X).

> [!NOTE]
> **Status:** the backend, the Chrome extension and the Android app run locally. Cloud deployment will follow [`docs/ROADMAP.md`](./docs/ROADMAP.md).

## ✨ Key concepts
* **Exchange rate:** `2 points = 1 minute` of unlocked access.
* **Three ways to value tasks:** manually, by working time or by AI. Projects with subtasks give a completion bonus.
* **Penalties and Point Debt:** a missed task with a penalty enabled can lower the balance down to `-100` points.
* **Two point expiry modes:**
  * **Daily Reset (default):** unused points reset at midnight.
  * **Weekend Half-Bank:** from Monday to Friday the daily points reset at midnight, but **50%** of the unused points go to a weekend bank to spend on Saturday and Sunday.
* **Real-time sync:** an unlock bought on the phone immediately unlocks the website in Chrome (and the other way round).
* **Anti-Cheat (Server-Authoritative):** unlock times and point balances are calculated on the server, so changing the system clock cannot be used to cheat.

## 🏗️ Architecture and Tech Stack (Monorepo)

| Module | Directory | Technology |
| :--- | :--- | :--- |
| **Shared Logic** | `src/FocusPoints.Shared` | .NET Class Library (shared DTOs, models and point rules) |
| **Backend API** | `src/FocusPoints.Api` | Azure Functions (Isolated), Azure Cosmos DB (Free Tier), SignalR |
| **Mobile App** | `src/FocusPoints.Mobile` | .NET MAUI (Android `AccessibilityService`, views) |
| **Mobile Core** | `src/FocusPoints.Mobile.Core` | .NET Class Library (MVVM ViewModels, services, SQLite cache – no MAUI types) |
| **Chrome Extension** | `src/focus-points-extension` | TypeScript, WXT Framework (Manifest V3), React, TailwindCSS |
| **Unit Tests** | `tests/FocusPoints.Tests` | xUnit |

## 🚀 Running locally (Local Emulator Mode)

During development the project runs 100% locally without an Azure account, and it is ready to deploy to the free Azure plan by changing environment variables.

1. **Backend API:**
   - Copy `src/FocusPoints.Api/local.settings.json.example` to `src/FocusPoints.Api/local.settings.json` (by default `Storage:Provider=InMemory`, no emulator).
   - Optional: with `Storage:Provider=Cosmos`, start the local **Azure Cosmos DB Emulator** (`https://localhost:8081`).
   - Run `cd src/FocusPoints.Api && func start`.
2. **Chrome Extension:**
   - `cd src/focus-points-extension && npm install && npm run dev` (details: [`src/focus-points-extension/README.md`](./src/focus-points-extension/README.md))
3. **Mobile (.NET MAUI):**
   - `dotnet build src/FocusPoints.Mobile -t:Run -f net10.0-android`

## 🧩 Running the backend

**Requirements:** .NET SDK `10.0.401`, Azure Functions Core Tools `4.x`. Azurite is not needed (the API uses HTTP triggers only).

1. Copy `src/FocusPoints.Api/local.settings.json.example` to `local.settings.json` and set `Auth:LocalJwtSigningKey` (at least 32 characters).
2. Choose the data store in `Storage:Provider`:
   - `InMemory` (default): no emulator, data is kept in the `Storage:InMemoryFilePath` file and survives a restart.
   - `Cosmos`: requires the emulator and `Cosmos:ConnectionString`. Run the contract tests with `FOCUSPOINTS_COSMOS_TESTS=1` and `FOCUSPOINTS_COSMOS_CONNECTION`.
3. Start the host: `cd src/FocusPoints.Api; func start` (port `7071`).
4. Check it in a second terminal: `powershell -ExecutionPolicy Bypass -File scripts/smoke-api.ps1`.

Ready-made requests: [`docs/api.http`](./docs/api.http). Contract: [`docs/API-CONTRACT.md`](./docs/API-CONTRACT.md).

| Symptom | Fix |
| :--- | :--- |
| `OptionsValidationException` on startup | Correct the reported value in `local.settings.json` (e.g. a key that is too short or an unknown `Storage:Provider`). |
| `/api/health` returns `storageStatus: unavailable` and `/api/state` returns `503` | Start the Cosmos DB emulator or set `Storage:Provider=InMemory`. |
| `CS2012` or a locked `.dll` file during `func start` | Stop the previous `func start` or run `dotnet build-server shutdown`. |
| `INVALID_JSON` with non-ASCII characters (e.g. Polish) | Send the request body in UTF-8. |

## 📄 Documentation
* Instructions for AI agents: [`CLAUDE.md`](./CLAUDE.md) / [`AGENTS.md`](./AGENTS.md)
* Product requirements (PRD): [`docs/PRD.md`](./docs/PRD.md)
* Architecture and database: [`docs/ARCHITECTURE.md`](./docs/ARCHITECTURE.md)
* Main roadmap: [`docs/ROADMAP.md`](./docs/ROADMAP.md)
* **Detailed implementation plans (3 parts):**
  1. [Plan 1 – Foundation, `FocusPoints.Shared`, `FocusPoints.Api` & Azure Cloud](./docs/plans/PLAN-1-BACKEND.md)
  2. [Plan 2 – Google Chrome Extension (WXT + Manifest V3)](./docs/plans/PLAN-2-CHROME-EXTENSION.md)
  3. [Plan 3 – Android Mobile App (.NET MAUI)](./docs/plans/PLAN-3-MOBILE-ANDROID.md)
* Agent skills: [`.agents/skills/`](./.agents/skills/)

## 📜 License

[MIT](./LICENSE)
