# Roadmapa Implementacji FocusPoints

- [ ] **Etap 1: Fundament i Wspólna Logika (`FocusPoints.Shared` + `FocusPoints.Tests`)**
  - Utworzenie rozwiązania `FocusPoints.sln`, projektu `src/FocusPoints.Shared` oraz `tests/FocusPoints.Tests`.
  - Implementacja modeli (`UserProfile`, `TaskItem`, `SubTaskItem`, `BlockedTarget`, `UnlockSession`, `RolloverMode`, `PointsAllocationMode`, `TaskDifficulty`) oraz kontraktu `ITaskPointsEstimator`.
  - Implementacja `PointsCalculator` dla 3 trybów alokacji punktów (`Manual` `1..200`, `TimeBased` z `WorkToRewardRatio = 0.66`, `AiEstimated` w skali parzystej `2..120`) oraz wyliczania premii projektowej (`CompletionBonusPoints`) i domyślnych kar.
  - Implementacja serwisu domenowego `PointsLedgerService`: przelicznik `2 pkt = 1 min`, zakup odblokowania, odhaczanie podzadań z automatyczną premią końcową, rozliczanie `DailyReset` oraz `WeekendHalfBank` wraz z naliczaniem kar za niewykonane zadania i obsługą Długu Punktowego (`MinPointsBalance = -100`).
  - Napisanie kompletu testów jednostkowych xUnit w `FocusPoints.Tests` weryfikujących wszystkie 3 tryby alokacji, odhaczanie podzadań z premią końcową, naliczanie kar i wejście salda na minus (Point Debt), blokadę zakupów przy długu/braku punktów oraz przejścia dni i weekendów.

- [ ] **Etap 2: Backend Serverless (`FocusPoints.Api`) – Local Emulator, AI Estimator & Cloud Ready**
  - Inicjalizacja projektu Azure Functions (Isolated Worker) i podpięcie do `FocusPoints.sln`.
  - Implementacja automatycznej inicjalizacji bazy w lokalnym Cosmos DB Emulatorze (`FocusPointsDb` -> `UsersData`) oraz Dual-Mode Auth (`LocalDev` + gotowość pod `EntraExternalId`).
  - Implementacja serwisu `ITaskPointsEstimator` (`HeuristicLocal` działający offline + `OpenAiCompatible` z timeoutem 5s i automatycznym fallbackiem) wraz z rozbijaniem projektów na 3–6 podzadań.
  - Utworzenie pliku `local.settings.json.example` oraz lokalnego `local.settings.json`.
  - Endpointy HTTP: `GET /api/state`, `POST /api/tasks`, `POST /api/tasks/estimate`, `POST /api/tasks/{id}/complete`, `POST /api/tasks/{taskId}/subtasks/{subtaskId}/complete`, `DELETE /api/tasks/{id}`, `POST /api/targets`, `PATCH /api/targets/{id}`, `DELETE /api/targets/{id}`, `POST /api/unlocks/purchase`, `PUT /api/settings/rollover`, `POST /api/dev/login` oraz `POST /api/negotiate` (opcjonalny Azure SignalR real-time sync).

- [ ] **Etap 3: Rozszerzenie Google Chrome (`src/focus-points-extension`)**
  - Inicjalizacja projektu WXT (Manifest V3 + React + TypeScript + TailwindCSS).
  - Implementacja klienta API oraz logowania (obsługa LocalDev i tokenów JWT w `chrome.storage.local`).
  - Stworzenie widoku Popup:
    - Formularz dodawania zadania/projektu z wyborem trybu punktacji: **Ręcznie** / **Według czasu** (suwak minut) / przycisk **„✨ Wyceń z AI”** (wraz z opcją rozbicia na podzadania) oraz przełącznikiem **„Kara za niewykonanie 💀 (-X pkt)”**.
    - Rozwijana checklista podzadań z paskiem postępu projektu (np. `2/4 ukończone (+10 pkt premii na końcu)`).
    - Saldo punktów + bank weekendowy + wizualny wskaźnik Długu Punktowego (czerwone saldo, gdy punkty < 0), sklep z minutami, zarządzanie blokowanymi domenami, przełącznik `RolloverMode`.
  - Implementacja `background.ts`: blokowanie domen przez `chrome.declarativeNetRequest` oraz odliczanie czasu wygaśnięcia przez `chrome.alarms`.
  - Stworzenie strony `blocked.html` z możliwością natychmiastowego wykupienia dostępu za punkty.

- [ ] **Etap 4: Aplikacja Mobilna (`src/FocusPoints.Mobile` – .NET MAUI Android)**
  - Inicjalizacja projektu `.NET MAUI` i dodanie do `FocusPoints.sln`.
  - Implementacja warstwy MVVM, lokalnego cache SQLite oraz synchronizacji z API.
  - Widoki:
    - Zadania i Projekty: wybór trybu punktacji (Ręcznie / Suwak czasu / „✨ Wyceń z AI”), rozwijana checklista podzadań z paskiem postępu i premią, przełącznik „Kara za niewykonanie 💀 (-X pkt)” oraz czerwony wskaźnik Długu Punktowego.
    - Sklep z czasem, Blokowane aplikacje, Ustawienia (wybór trybu wygasania punktów i logowanie).
  - Implementacja natywnego `AppBlockerAccessibilityService` dla Androida wykrywającego uruchomienie zablokowanej aplikacji i wyświetlającego ekran blokady z opcją zakupu minut.
