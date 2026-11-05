# FocusPoints – Instrukcje Główne dla Agenta AI

## 1. Cel Projektu
Budujemy ekosystem "FocusPoints" łączący menedżer zadań i projektów z blokerem aplikacji/stron (w stylu StayFocusd) oparty na grywalizacji.
Za wykonywanie zadań i podzadań użytkownik zdobywa punkty (wyceniane ręcznie, czasowo lub przez AI), które wymienia w "Sklepie z czasem" na minuty odblokowania zablokowanych aplikacji (Android) i stron (Chrome). Niewykonanie zadań z włączoną karą powoduje naliczenie karnych punktów i powstanie Długu Punktowego.

## 2. Stos Technologiczny (Strict Stack)
- **Współdzielona logika (.NET):** `src/FocusPoints.Shared` (.NET 10 / .NET 9 / .NET 8 zależnie od zainstalowanego SDK) – modele DTO, kontrakty API, `PointsCalculator`, `PointsLedgerService`, kontrakty `ITaskPointsEstimator`.
- **Backend (Serverless):** `src/FocusPoints.Api` – Azure Functions (Isolated Worker), baza danych **Azure Cosmos DB for NoSQL (Free Tier / Local Emulator)**, synchronizacja czasu rzeczywistego **Azure SignalR Service**, wycena zadań AI (`HeuristicLocal` + `OpenAiCompatible`).
- **Autoryzacja:** **Microsoft Entra External ID** (Google, Microsoft, Email+Hasło) + tryb `LocalDev` do pracy na emulatorze bez konta Azure.
- **Mobile:** `src/FocusPoints.Mobile` – **.NET MAUI** (priorytet: Android), natywny `AccessibilityService` do blokowania aplikacji. `src/FocusPoints.Mobile.Core` (`net10.0`, bez typów MAUI) – architektura MVVM (`CommunityToolkit.Mvvm`), serwisy, lokalny cache `sqlite-net-pcl`.
- **Chrome Extension:** `src/focus-points-extension` – **WXT Framework** (Manifest V3), **TypeScript**, **React**, **TailwindCSS**. Blokowanie przez `chrome.declarativeNetRequest` oraz `chrome.alarms`.

## 3. Kluczowe Reguły Biznesowe (Zawsze przestrzegaj!)
1. **Przelicznik sklepu:** `2 punkty = 1 minuta` odblokowania (`PointsPerMinute = 2`).
2. **3 tryby alokacji punktów za zadania (`PointsAllocationMode`):**
   - `Manual`: Ręczna liczba punktów (`1 <= pointsReward <= 200`).
   - `TimeBased`: Na podstawie szacowanych minut (`5..480 min`) ze współczynnikiem `WorkToRewardRatio = 0.66` (`Math.Max(2, (int)Math.Round(estimatedMinutes * 0.66, MidpointRounding.AwayFromZero))`).
   - `AiEstimated`: Wycena przez `ITaskPointsEstimator` (`2..120` pkt w skali parzystej + `aiJustification` + `difficultyLevel` + opcjonalne rozbicie na 3–6 podzadań).
3. **Projekty, Podzadania i Premia Końcowa:**
   - Zadanie może posiadać checklistę `subtasks`. Odhaczenie każdego podzadania dodaje jego `pointsReward`, a odhaczenie ostatniego podzadania automatycznie kończy projekt i przyznaje `completionBonusPoints` (domyślnie `25%` sumy podzadań w górę do liczby parzystej).
4. **Tryby wygasania punktów (`RolloverMode`) oraz Kary (`Penalties & Point Debt`):**
   - `DailyReset` (Domyślny): Niewykorzystane dodatnie punkty zerują się o północy czasu lokalnego użytkownika.
   - `WeekendHalfBank`: Od poniedziałku do piątku o północy dodatnie saldo dzienne zeruje się, ale `floor(niewykorzystane_punkty * 0.5)` trafia do puli `WeekendBankPoints` (dostępnej w sobotę i niedzielę, zerowanej po niedzieli).
   - **Kary i Dług Punktowy:** Kary za niewykonane zadania (`isPenaltyEnabled`) są odejmowane **po** wyzerowaniu dnia / przeniesieniu połowy do banku weekendowego, mogąc obniżyć saldo poniżej zera aż do `MinPointsBalance = -100`.
5. **Server-Authoritative (Anti-Cheat):**
   - Klient (MAUI / Chrome) NIGDY nie przesyła nowego salda punktów ani czasu zakończenia blokady.
   - Klient wysyła zdarzenia (`CompleteTask`, `CompleteSubtask`, `PurchaseUnlock`), a Azure Function wylicza punkty i czas wygaśnięcia (`ExpiresAtUtc`) na podstawie zegara serwera (`DateTime.UtcNow`).

## 4. Komendy Budowania i Weryfikacji
- Budowanie całego rozwiązania .NET: `dotnet build FocusPoints.sln`
- Budowanie samego backendu (bez workloadu MAUI): `dotnet build FocusPoints.Backend.slnf`
- Testy jednostkowe .NET: `dotnet test`
- Uruchomienie lokalne Azure Functions: `cd src/FocusPoints.Api && func start`
- Rozszerzenie Chrome (tryb dev): `cd src/focus-points-extension && npm run dev`
- Budowanie rozszerzenia Chrome (sprawdzenie typów TS): `cd src/focus-points-extension && npm run compile`

## 5. Zasady Pracy Agenta (Twarde Ograniczenia)
- **Czytaj Skille przed kodowaniem:** Zanim dotkniesz kodu backendu, wyceny AI, MAUI, rozszerzenia Chrome lub Gita, przeczytaj odpowiedni plik w `.agents/skills/` (w tym obowiązkowo `.agents/skills/06-ai-points-estimator.md` dla standardów jakości i estymacji zadań).
- **Współdziel kod C#:** Każde nowe DTO między API a MAUI musi trafić do `FocusPoints.Shared`, nigdy nie duplikuj klas w obu projektach.
- **Zero sekretów w kodzie:** Klucze do Cosmos DB, SignalR, Entra ID oraz LLM API umieszczaj wyłącznie w `local.settings.json` (ignorowanym przez Git). W repozytorium trzymaj jedynie szablon `local.settings.json.example`.
- **Małe kroki i Git:** Realizuj dokładnie jeden podkrok z szczegółowych planów wykonawczych (`docs/plans/PLAN-1-BACKEND.md`, `docs/plans/PLAN-2-CHROME-EXTENSION.md`, `docs/plans/PLAN-3-MOBILE-ANDROID.md`) oraz `docs/ROADMAP.md` naraz (przedstawiając krótki plan techniczny przed rozpoczęciem nowego kroku). Po napisaniu kodu wykonaj weryfikację w czasie działania (runtime verification), uruchom kompilację i testy, odhacz krok w odpowiednim pliku planu oraz `docs/ROADMAP.md`, zrób atomowy commit i `git push`.
