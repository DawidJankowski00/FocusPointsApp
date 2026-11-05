# 🎯 FocusPoints – Gamified App & Web Blocker

System produktywności łączący menedżer zadań z twardym blokerem rozpraszaczy (w stylu *StayFocusd*) na telefonie (Android) oraz w przeglądarce (Google Chrome).

Wykonuj zaplanowane zadania, zdobywaj punkty i wymieniaj je w **Sklepie z Czasem** na minuty dostępu do zablokowanych aplikacji i stron (np. YouTube, X).

## ✨ Główne założenia
* **Przelicznik czasu:** `2 punkty = 1 minuta` odblokowania.
* **Dwa tryby wygasania punktów:**
  * **Daily Reset (Domyślny):** Niewykorzystane punkty zerują się o północy.
  * **Weekend Half-Bank:** Od poniedziałku do piątku o północy punkty dzienne zerują się, ale **50%** niewykorzystanych punktów trafia do banku weekendowego do wykorzystania w sobotę i niedzielę.
* **Synchronizacja czasu rzeczywistego:** Odblokowanie kupione na telefonie natychmiast odblokowuje stronę w przeglądarce Chrome (i odwrotnie).
* **Anti-Cheat (Server-Authoritative):** Czas odblokowania i saldo punktów są wyliczane po stronie serwera/funkcji, co uniemożliwia oszukiwanie przez zmianę zegara systemowego.

## 🏗️ Architektura i Stos Technologiczny (Monorepo)

| Moduł | Katalog | Technologia |
| :--- | :--- | :--- |
| **Shared Logic** | `src/FocusPoints.Shared` | .NET Class Library (Wspólne DTO, modele i reguły punktów) |
| **Backend API** | `src/FocusPoints.Api` | Azure Functions (Isolated), Azure Cosmos DB (Free Tier), SignalR |
| **Mobile App** | `src/FocusPoints.Mobile` | .NET MAUI (Android `AccessibilityService`, MVVM, SQLite cache) |
| **Chrome Extension** | `src/focus-points-extension` | TypeScript, WXT Framework (Manifest V3), React, TailwindCSS |
| **Unit Tests** | `tests/FocusPoints.Tests` | xUnit |

## 🚀 Uruchomienie lokalne (Local Emulator Mode)

Projekt działa w 100% lokalnie bez konta w chmurze Azure podczas programowania, z gotowością do wdrożenia na darmowy plan Azure poprzez zmianę zmiennych środowiskowych.

1. **Backend API:**
   - Uruchom lokalny **Azure Cosmos DB Emulator** (`https://localhost:8081`).
   - Skopiuj `src/FocusPoints.Api/local.settings.json.example` do `src/FocusPoints.Api/local.settings.json`.
   - Uruchom `cd src/FocusPoints.Api && func start`.
2. **Chrome Extension:**
   - `cd src/focus-points-extension && npm install && npm run dev`
3. **Mobile (.NET MAUI):**
   - `dotnet build src/FocusPoints.Mobile -t:Run -f net10.0-android`

## 📄 Dokumentacja
* Instrukcje dla agentów AI: [`CLAUDE.md`](./CLAUDE.md) / [`AGENTS.md`](./AGENTS.md)
* Wymagania produktowe (PRD): [`docs/PRD.md`](./docs/PRD.md)
* Architektura i baza danych: [`docs/ARCHITECTURE.md`](./docs/ARCHITECTURE.md)
* Główna mapa drogowa (Roadmapa): [`docs/ROADMAP.md`](./docs/ROADMAP.md)
* **Szczegółowe plany wykonawcze (3 części):**
  1. [Plan 1 – Fundament, `FocusPoints.Shared`, `FocusPoints.Api` & Chmura Azure](./docs/plans/PLAN-1-BACKEND.md)
  2. [Plan 2 – Rozszerzenie Google Chrome (WXT + Manifest V3)](./docs/plans/PLAN-2-CHROME-EXTENSION.md)
  3. [Plan 3 – Aplikacja Mobilna Android (.NET MAUI)](./docs/plans/PLAN-3-MOBILE-ANDROID.md)
* Skille agentów: [`.agents/skills/`](./.agents/skills/)
