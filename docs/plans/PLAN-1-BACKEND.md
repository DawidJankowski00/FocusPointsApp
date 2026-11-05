# Plan 1 – Fundament i Backend (`FocusPoints.Shared`, `FocusPoints.Api`, Chmura Azure)

> **Zależności:** brak (to jest pierwszy plan).
> **Blokuje:** Plan 2 (Chrome) i Plan 3 (Android) – oba mogą wystartować dopiero po ukończeniu **Fazy B**.
> **Faza C (chmura)** jest realizowana dopiero po ukończeniu lokalnych wersji klientów (Plan 2 Fazy A–D, Plan 3 Fazy A–E).

---

## 0. Wnioski z poprzedniej próby (dlaczego ten plan wygląda inaczej)

| Problem z poprzedniej implementacji | Skutek | Reguła obowiązująca w tym planie |
| :--- | :--- | :--- |
| Brak zainstalowanego Cosmos DB Emulatora | Proces workera Azure Functions crashował w pętli (`localhost:8081 refused`) | Krok 0.2 weryfikuje środowisko **przed** kodem. Jawny przełącznik `Storage:Provider` (`Cosmos` / `InMemory`). Endpoint `GET /api/health`. Błąd bazy = HTTP `503`, nigdy crash procesu. |
| Duże paczki kodu weryfikowane tylko kompilacją | „Kompiluje się, ale nie działa” | Każdy krok kończy się **weryfikacją w czasie działania** (wywołanie HTTP / test / skrypt), nie tylko `dotnet build`. |
| Niespójne kontrakty JSON między C# a TypeScript | Klienci źle parsowali odpowiedzi | Jeden `FocusJson.Options` + `docs/API-CONTRACT.md` jako jedyne źródło prawdy. Enumy zawsze jako stringi. |
| Niezgodne wersje pakietów (.NET 10 vs Functions SDK) | Błędy kompilacji, łatanie na ślepo | Tabela przypiętych wersji (sekcja 2) + Central Package Management. |
| Dziesiątki wyspecjalizowanych metod repozytorium | Trudne testy i niespójne zapisy | Jedna atomowa metoda `SaveChangesAsync(ChangeSet)` + testy kontraktowe wspólne dla InMemory i Cosmos. |

---

## 1. Definition of Done (obowiązuje dla KAŻDEGO kroku)

1. `dotnet build FocusPoints.Backend.slnf -warnaserror` → **0 ostrzeżeń, 0 błędów**.
2. `dotnet test FocusPoints.Backend.slnf` → wszystkie testy zielone.
3. Sekcja **„Weryfikacja”** danego kroku wykonana ręcznie lub skryptem z oczekiwanym wynikiem.
4. `git status` nie pokazuje `local.settings.json`, `bin/`, `obj/`, `.env*`.
5. Krok odhaczony w tabeli statusu poniżej → commit w formacie Conventional Commits podanym w kroku → `git push`.

> [!IMPORTANT]
> Agent realizuje **jeden krok naraz** i przed jego rozpoczęciem przedstawia krótki plan techniczny (pliki, klasy, przypadki brzegowe). Nie wolno przechodzić do kolejnego kroku, gdy weryfikacja bieżącego nie przechodzi.

---

## 2. Przypięte wersje narzędzi i pakietów

Wszystkie wersje NuGet trzymamy w `Directory.Packages.props` (Central Package Management). Dokładny numer wersji zapisujemy w pliku przy pierwszej instalacji i nie zmieniamy go bez osobnego commita `chore(deps): ...`.

| Element | Wersja | Uwagi |
| :--- | :--- | :--- |
| .NET SDK | `10.0.401` | `global.json` z `rollForward: latestFeature` |
| Azure Functions Core Tools | `4.15.2+` | zainstalowane w `%LOCALAPPDATA%\Programs\AzureFunctionsCoreTools` |
| `Microsoft.Azure.Functions.Worker` | `2.52.0` | sprawdzone: starsze wersje nie wspierają `net10.0` |
| `Microsoft.Azure.Functions.Worker.Sdk` | `2.1.0` | j.w. |
| `Microsoft.Azure.Functions.Worker.Extensions.Http.AspNetCore` | najnowsza stabilna `2.x` | integracja ASP.NET Core (`HttpRequest`, `IActionResult`) |
| `Microsoft.Azure.Cosmos` | najnowsza stabilna `3.x` | |
| `Microsoft.IdentityModel.JsonWebTokens` + `Microsoft.IdentityModel.Protocols.OpenIdConnect` | najnowsza stabilna `8.x` | JWT LocalDev + walidacja Entra ID |
| `Microsoft.Extensions.TimeProvider.Testing` | zgodna z .NET 10 | `FakeTimeProvider` w testach |
| `xunit` / `xunit.runner.visualstudio` / `Microsoft.NET.Test.Sdk` / `coverlet.collector` | najnowsze stabilne | |

---

## 3. Tabela statusu kroków

### Faza 0 – Środowisko i szkielet
- [x] **0.1** Weryfikacja narzędzi deweloperskich
- [x] **0.2** Lokalny magazyn danych (Cosmos DB Emulator lub tryb InMemory)
- [x] **0.3** Szkielet repozytorium i rozwiązania .NET

### Faza A – Wspólna logika domenowa (`FocusPoints.Shared`)
- [x] **A.1** Stałe i enumy
- [x] **A.2** Modele dokumentów i serializacja JSON
- [x] **A.3** Kontrakty API, kody błędów i `docs/API-CONTRACT.md`
- [x] **A.4** `PointsCalculator` i fabryka zadań z walidacją
- [x] **A.5** Obsługa stref czasowych i daty lokalnej
- [x] **A.6** Ukończenie zadań i podzadań (z premią projektową)
- [x] **A.7** Rozliczenie dnia: `DailyReset`, `WeekendHalfBank`, kary i Dług Punktowy
- [x] **A.8** Zakup odblokowania i `BlockEvaluator`
- [x] **A.9** Przegląd fazy A i pokrycie testami

### Faza B – Backend lokalny (`FocusPoints.Api`)
- [x] **B.1** Szkielet Azure Functions + `GET /api/health`
- [x] **B.2** Konfiguracja, walidacja opcji i obsługa błędów
- [x] **B.3** Autoryzacja Dual-Mode (`LocalDev` / `EntraId`)
- [x] **B.4** Repozytorium: interfejs, `InMemory` i testy kontraktowe
- [x] **B.5** Repozytorium Cosmos DB + inicjalizacja bazy
- [x] **B.6** `FocusWorkspaceService` (orkiestracja, rollover, współbieżność)
- [x] **B.7** Endpointy: stan, historia, ustawienia
- [x] **B.8** Endpointy zadań i podzadań
- [x] **B.9** Endpointy blokad i zakupu odblokowań
- [x] **B.10** Wycena AI (`HeuristicLocal` + `OpenAiCompatible`)
- [x] **B.11** Realtime: `IRealtimeNotifier` + `POST /api/negotiate`
- [x] **B.12** Skrypt smoke E2E, plik `api.http` i dokumentacja uruchomienia

### Faza C – Chmura Azure (po lokalnych wersjach klientów)
- [ ] **C.1** Infrastruktura jako kod (Bicep) i zasoby Azure *(szablon gotowy; `what-if` i wdrożenie czekają na konto Azure)*
- [ ] **C.2** Microsoft Entra External ID *(walidacja tokenów i dokumentacja gotowe; tenant czeka na użytkownika)*
- [x] **C.3** Azure SignalR Service (Serverless)
- [ ] **C.4** CI/CD w GitHub Actions *(workflow gotowe; wynik CI na GitHubie do sprawdzenia, wdrożenie czeka na konto Azure)*
- [ ] **C.5** Wdrożenie produkcyjne i smoke test w chmurze *(czeka na konto Azure)*

---

## Faza 0 – Środowisko i szkielet

### Krok 0.1 – Weryfikacja narzędzi deweloperskich
**Cel:** Mieć pewność, że wszystkie narzędzia istnieją i są w `PATH`, zanim powstanie jakikolwiek kod.

**Działania (PowerShell):**
```powershell
dotnet --list-sdks          # oczekiwane: 10.0.4xx
func --version              # oczekiwane: 4.x
node -v; npm -v             # potrzebne dla Azurite (opcjonalnie) i Planu 2
git --version
git remote -v               # origin -> github.com/DawidJankowski00/FocusPointsApp.git
```
- Jeśli `func` nie jest widoczne w nowej sesji: dopisz `%LOCALAPPDATA%\Programs\AzureFunctionsCoreTools` do `User PATH` i otwórz nowy terminal.

**Weryfikacja:** Wszystkie komendy zwracają wersje. Wynik zapisz w opisie commita kroku 0.3.

**Commit:** brak (krok bez zmian w repo).

---

### Krok 0.2 – Lokalny magazyn danych
**Cel:** Świadomy wybór, gdzie lokalnie trzymamy dane. Aplikacja musi działać w obu trybach.

**Opcja A (zalecana docelowo) – Azure Cosmos DB Emulator dla Windows**
> [!WARNING]
> Instalator MSI wymaga uprawnień administratora – **instaluje użytkownik**, nie agent (agent nie może zatwierdzić UAC).
1. Pobierz i zainstaluj: https://aka.ms/cosmosdb-emulator
2. Uruchom „Azure Cosmos DB Emulator” z menu Start (ikona w zasobniku).
3. Sprawdź: `Test-NetConnection localhost -Port 8081` → `TcpTestSucceeded : True`.
4. Otwórz `https://localhost:8081/_explorer/index.html` – widoczny Data Explorer.

**Opcja B – Emulator w Dockerze** (gdy jest Docker Desktop):
```powershell
docker run -d --name cosmos-emulator -p 8081:8081 -p 1234:1234 mcr.microsoft.com/cosmosdb/linux/azure-cosmos-emulator:vnext-preview
```
Uwaga: obraz `vnext-preview` domyślnie używa HTTP – wtedy connection string ma `AccountEndpoint=http://localhost:8081/`.

**Opcja C – Bez emulatora:** `Storage:Provider = InMemory` z zapisem do pliku JSON. Pełna funkcjonalność API, dane przetrwają restart `func start`. Testy kontraktowe Cosmos (krok B.5) są wtedy pomijane.

**Azurite (opcjonalnie):** API używa tylko wyzwalaczy HTTP, więc Azurite nie jest wymagany. Jeżeli host Functions zgłasza ostrzeżenie o `AzureWebJobsStorage`, uruchom `npx azurite --silent --location $env:LOCALAPPDATA\Azurite`.

**Weryfikacja:** Zanotuj wybraną opcję w `README.md` (sekcja „Uruchomienie lokalne”) w kroku B.12.

**Commit:** brak.

---

### Krok 0.3 – Szkielet repozytorium i rozwiązania .NET
**Cel:** Rozwiązanie z ustawieniami jakości obowiązującymi od pierwszej linii kodu.

**Pliki do utworzenia:**
- `global.json` – `{ "sdk": { "version": "10.0.401", "rollForward": "latestFeature" } }`
- `Directory.Build.props`:
  - `<TargetFramework>net10.0</TargetFramework>` (projekt MAUI nadpisuje je własnym `<TargetFramework>net10.0-android</TargetFramework>` – patrz Plan 3, krok 0.2),
  - `<Nullable>enable</Nullable>`, `<ImplicitUsings>enable</ImplicitUsings>`, `<LangVersion>latest</LangVersion>`,
  - `<TreatWarningsAsErrors>true</TreatWarningsAsErrors>`, `<AnalysisLevel>latest-recommended</AnalysisLevel>`,
  - `<ManagePackageVersionsCentrally>true</ManagePackageVersionsCentrally>`.
- `Directory.Packages.props` – wersje z sekcji 2.
- `.editorconfig` – 4 spacje w C#, 2 w JSON/TS, `file_scoped` namespaces, `var` gdy typ oczywisty.
- `FocusPoints.sln` + `FocusPoints.Backend.slnf` (filtr rozwiązania: Shared, Api, Tests, a od Planu 3 także `FocusPoints.Mobile.Core` – pozwala budować backend bez workloadu MAUI).
- `src/FocusPoints.Shared/FocusPoints.Shared.csproj` (`dotnet new classlib`).
- `tests/FocusPoints.Tests/FocusPoints.Tests.csproj` (`dotnet new xunit`, referencja do Shared).
- `tests/FocusPoints.Tests/SanityTests.cs` – jeden test `Assert.True(true)` (usuniemy w A.1).

**Weryfikacja:**
```powershell
dotnet build FocusPoints.Backend.slnf -warnaserror   # 0 warn / 0 err
dotnet test FocusPoints.Backend.slnf                 # 1 passed
```

**Commit:** `chore: scaffold solution, shared library and test project`

---

## Faza A – Wspólna logika domenowa (`FocusPoints.Shared`)

> Cała logika punktów to **czyste funkcje** bez I/O. Czas zawsze przychodzi z zewnątrz (`DateTime utcNow` lub `TimeProvider`). Dzięki temu każdą regułę da się przetestować deterministycznie.

### Krok A.1 – Stałe i enumy
**Pliki:**
- `src/FocusPoints.Shared/FocusConstants.cs`
- `src/FocusPoints.Shared/Models/Enums.cs`

**`FocusConstants` (wartości są regułami biznesowymi – nie wolno ich zmieniać bez aktualizacji PRD):**

| Stała | Wartość | Znaczenie |
| :--- | :--- | :--- |
| `PointsPerMinute` | `2` | 2 pkt = 1 min odblokowania |
| `WorkToRewardRatio` | `0.66` | przelicznik `TimeBased` |
| `MinPointsBalance` | `-100` | maksymalny Dług Punktowy |
| `ManualPointsMin` / `ManualPointsMax` | `1` / `200` | tryb `Manual` |
| `TimeBasedMinutesMin` / `TimeBasedMinutesMax` | `5` / `480` | tryb `TimeBased` |
| `TimeBasedPointsMin` | `2` | dolny limit punktów `TimeBased` |
| `AiPointsMin` / `AiPointsMax` | `2` / `120` | tryb `AiEstimated` (tylko liczby parzyste) |
| `SubtaskPointsMin` / `SubtaskPointsMax` | `1` / `120` | punkty pojedynczego podzadania |
| `SubtaskMinutesMin` / `SubtaskMinutesMax` | `5` / `182` | czas podzadania (182 min = 120 pkt wg `TimeBased`) |
| `MaxSubtasksPerProject` | `20` | |
| `MaxActiveTasks` | `60` | zadania cykliczne i nieukończone jednorazowe; rollover wraz z historią i mutacją musi zmieścić się w 100 operacjach `TransactionalBatch` |
| `AiSubtasksMin` / `AiSubtasksMax` | `3` / `6` | rozbicie projektu przez AI |
| `CompletionBonusRatio` | `0.25` | premia projektowa |
| `DefaultPenaltyRatio` | `0.5` | domyślna kara |
| `PenaltyPointsMin` / `PenaltyPointsMax` | `1` / `200` | |
| `WeekendBankRatio` | `0.5` | |
| `UnlockMinutesMin` / `UnlockMinutesMax` | `1` / `120` | jeden zakup |
| `ShopPackagesMinutes` | `[5, 15, 30]` | pakiety w sklepie |
| `GlobalTargetId` | `"global"` | odblokowanie wszystkiego |
| `MaxBlockedTargets` / `MaxDomainsPerTarget` | `50` / `20` | |
| `TargetNameMaxLength` | `60` | |
| `UnlockSessionTtlAfterExpiry` | `7 dni` | TTL dokumentu w Cosmos |
| `LedgerEntryTtl` | `30 dni` | TTL historii |
| `MaxRolloverDaysProcessed` | `366` | ochrona przed długą pętlą |
| `MaxDetailedRolloverDays` | `7` | dłuższa przerwa = zbiorcze wpisy historii |
| `TitleMaxLength` / `DescriptionMaxLength` | `120` / `1000` | |
| `CosmosDatabaseName` / `CosmosContainerName` / `CosmosPartitionKeyPath` | `FocusPointsDb` / `UsersData` / `/userId` | |

**Enumy:**
- `RolloverMode { DailyReset, WeekendHalfBank }`
- `PointsAllocationMode { Manual, TimeBased, AiEstimated }`
- `TaskDifficulty { Trivial, Easy, Medium, Hard, Epic }`
- `LedgerEntryType { TaskCompleted, SubtaskCompleted, ProjectBonus, UnlockPurchased, DailyPointsExpired, WeekendBankDeposit, WeekendBankRelease, Penalty }`
- `DocumentTypes` (stałe string): `profile`, `task`, `blockedTarget`, `unlockSession`, `ledgerEntry`.

**Testy:** `FocusConstantsTests` – test strażnik sprawdzający kluczowe wartości (`PointsPerMinute == 2`, `WorkToRewardRatio == 0.66`, `MinPointsBalance == -100`). Usuń `SanityTests.cs`.

**Weryfikacja:** `dotnet test` → zielone.
**Commit:** `feat(shared): add business constants and enums`

---

### Krok A.2 – Modele dokumentów i serializacja JSON
**Pliki:** `Models/UserProfile.cs`, `Models/TaskItem.cs`, `Models/SubTaskItem.cs`, `Models/BlockedTarget.cs`, `Models/UnlockSession.cs`, `Models/LedgerEntry.cs`, `Serialization/FocusJson.cs`, `Serialization/FocusJsonContext.cs`.

**`UserProfile`:** `Id` (`profile_{userId}`), `UserId`, `DocType`, `Email`, `DisplayName`, `TimeZoneId` (IANA, domyślnie `"UTC"`), `RolloverMode`, `CurrentPoints`, `WeekendBankPoints`, `AllowNegativeBalance` (domyślnie `true`), `LastDailyResetDate` (`DateOnly?`), `CreatedAtUtc`, `ETag` (`[JsonPropertyName("_etag")]`, pomijany przy zapisie gdy `null`).

**`TaskItem`:** `Id` (`task_{guid:N}`), `UserId`, `DocType`, `Title`, `Description?`, `IsProject`, `AllocationMode`, `DifficultyLevel?`, `EstimatedMinutes?`, `AiJustification?`, `PointsReward`, `CompletionBonusPoints`, `IsRecurringDaily`, **`IsCompleted` + `CompletedAtUtc`** (zadania jednorazowe), **`IsCompletedToday` + `LastCompletedAtUtc`** (zadania cykliczne), `IsPenaltyEnabled`, `PenaltyPoints`, `DueDateLocal?`, `LastPenaltyAppliedDate?`, `CreatedAtUtc`, `Subtasks: List<SubTaskItem>`.
- Metoda pomocnicza `bool IsDone => IsRecurringDaily ? IsCompletedToday : IsCompleted;` (z `[JsonIgnore]`).

> [!NOTE]
> Doprecyzowanie względem `ARCHITECTURE.md`: dokument opisywał tylko `isCompletedToday`. Zadania jednorazowe potrzebują trwałego `isCompleted`, inaczej po północy wróciłyby jako niewykonane. Zaktualizuj `ARCHITECTURE.md` w tym kroku.

**`SubTaskItem`:** `Id` (`sub_{guid:N}`), `Title`, `PointsReward`, `EstimatedMinutes?`, `IsCompleted`, `CompletedAtUtc?`.

**`BlockedTarget`:** `Id` (`target_{guid:N}`), `UserId`, `DocType`, `Name`, `AndroidPackageName?`, `Domains: List<string>`, `IsEnabled`, `CreatedAtUtc`.

**`UnlockSession`:** `Id` (`unlock_{guid:N}`), `UserId`, `DocType`, `TargetId`, `MinutesPurchased`, `PointsSpent`, `StartedAtUtc`, `ExpiresAtUtc`, `Ttl` (sekundy: od teraz do `ExpiresAtUtc + 7 dni`).

**`LedgerEntry`:** `Id` (`ledger_{guid:N}`), `UserId`, `DocType`, `Type`, `PointsDelta`, `BalanceAfter`, `WeekendBankAfter`, `Description` (po polsku, np. „Ukończono: Trening”), `RelatedId?`, `CreatedAtUtc`, `LocalDate`, `Ttl` (30 dni).

**`FocusJson.Options` (jedno źródło prawdy dla API, testów i aplikacji mobilnej):**
- `PropertyNamingPolicy = CamelCase`, `PropertyNameCaseInsensitive = true`,
- `JsonStringEnumConverter` (enumy jako stringi, np. `"WeekendHalfBank"`),
- `DateOnly` jako `"yyyy-MM-dd"`, `DateTime` zawsze UTC w formacie ISO 8601 z `Z`,
- `DefaultIgnoreCondition = Never` (klienci dostają `null` jawnie).

**`FocusJsonContext : JsonSerializerContext`** – source generator dla wszystkich modeli i kontraktów (wymagany przez aplikację Android w trybie Release z trimmingiem).

**Testy (`SerializationTests`):**
1. Round-trip każdego modelu (serializuj → deserializuj → porównaj).
2. „Golden JSON”: przykładowe dokumenty z `ARCHITECTURE.md` deserializują się bez utraty pól.
3. Enum serializuje się jako string, `DateOnly` jako `"2026-11-04"`, `DateTime` kończy się na `Z`.

**Commit:** `feat(shared): add document models and shared json options`

---

### Krok A.3 – Kontrakty API, kody błędów i `docs/API-CONTRACT.md`
**Pliki:** `Contracts/Requests.cs`, `Contracts/Responses.cs`, `Errors/ErrorCodes.cs`, `Errors/FocusDomainException.cs`, `docs/API-CONTRACT.md`.

**Żądania (rekordy):**
- `DevLoginRequest(string Email, string? DisplayName)`
- `CreateTaskRequest(string Title, string? Description, PointsAllocationMode AllocationMode, int? PointsReward, int? EstimatedMinutes, bool IsRecurringDaily, DateOnly? DueDateLocal, bool IsPenaltyEnabled, int? PenaltyPoints, List<CreateSubTaskRequest>? Subtasks)`
- `CreateSubTaskRequest(string Title, int? PointsReward, int? EstimatedMinutes)` – dokładnie jedno z pól punktów/minut.
- `UpdateTaskRequest(string? Title, string? Description, DateOnly? DueDateLocal, bool? ClearDueDate, bool? IsPenaltyEnabled, int? PenaltyPoints)` – **punktów nie można zmieniać po utworzeniu**.
- `TaskEstimationRequest(string Title, string? Description, bool SplitIntoSubtasks)`
- `CreateBlockedTargetRequest(string Name, string? AndroidPackageName, List<string>? Domains)`
- `UpdateBlockedTargetRequest(string? Name, string? AndroidPackageName, List<string>? Domains, bool? IsEnabled)`
- `PurchaseUnlockRequest(string TargetId, int Minutes)`
- `UpdateSettingsRequest(RolloverMode? RolloverMode, string? TimeZoneId, bool? AllowNegativeBalance)`

**Odpowiedzi:**
- `UserStateResponse(UserProfile Profile, List<TaskItem> Tasks, List<BlockedTarget> BlockedTargets, List<UnlockSession> ActiveUnlocks, DateTime ServerUtcNow, DateOnly LocalDate, bool HasPointDebt)`
- `ActionResponse(UserStateResponse State, int PointsDelta, string Message)` – **każda mutacja zwraca pełny, świeży stan**, więc klient ma jeden kształt danych do renderowania.
- `TaskEstimationResult(int SuggestedPoints, int EstimatedMinutes, TaskDifficulty Difficulty, string Justification, List<SuggestedSubTask>? SuggestedSubtasks, string Provider)`
- `SuggestedSubTask(string Title, int EstimatedMinutes, int PointsReward)`
- `DevLoginResponse(string Token, string UserId, string Email, DateTime ExpiresAtUtc)`
- `HistoryResponse(List<LedgerEntry> Entries)`
- `HealthResponse(string Status, string Storage, string StorageStatus, string AuthMode, string AiProvider, bool RealtimeEnabled, DateTime ServerUtcNow, string Version)`
- `NegotiateResponse(bool Enabled, string? Url, string? AccessToken)`
- `ApiError(string ErrorCode, string Message, string? CorrelationId)`

**Kody błędów i mapowanie HTTP (tabela trafia do `API-CONTRACT.md`):**

| `ErrorCode` | HTTP | Kiedy |
| :--- | :--- | :--- |
| `VALIDATION_FAILED` | 400 | niepoprawne pola (szczegóły w `Message`) |
| `INVALID_JSON` | 400 | nieparsowalne body |
| `INVALID_TIMEZONE` | 400 | nieznana strefa czasowa |
| `UNAUTHENTICATED` | 401 | brak/niepoprawny token |
| `TASK_NOT_FOUND` / `SUBTASK_NOT_FOUND` / `TARGET_NOT_FOUND` | 404 | |
| `TASK_ALREADY_COMPLETED` / `SUBTASK_ALREADY_COMPLETED` | 409 | ponowne ukończenie |
| `PROJECT_HAS_SUBTASKS` | 409 | próba ukończenia projektu z pominięciem podzadań |
| `INSUFFICIENT_POINTS` | 409 | za mało punktów na zakup |
| `POINT_DEBT_ACTIVE` | 409 | saldo < 0 – zakupy zablokowane |
| `TARGET_DISABLED` | 409 | zakup dla wyłączonej blokady |
| `LIMIT_EXCEEDED` | 409 | np. > 50 blokad, > 20 podzadań, > 60 aktywnych zadań |
| `CONCURRENCY_CONFLICT` | 409 | konflikt ETag po 3 próbach |
| `STORAGE_UNAVAILABLE` | 503 | baza nieosiągalna |
| `INTERNAL_ERROR` | 500 | nieobsłużony wyjątek (bez stack trace) |

**`docs/API-CONTRACT.md`** – dla każdego endpointu: metoda, ścieżka, autoryzacja, body (przykład JSON), odpowiedź (przykład JSON), możliwe błędy. Plan 2 i Plan 3 piszą typy klientów **wyłącznie** na podstawie tego pliku.

**Commit:** `feat(shared): add api contracts, error codes and api contract doc`

---

### Krok A.4 – `PointsCalculator` i fabryka zadań z walidacją
**Pliki:** `Services/PointsCalculator.cs`, `Services/TaskItemFactory.cs`, `Validation/TaskValidator.cs`.

**`PointsCalculator` (statyczne, czyste funkcje):**
- `int CalculateTimeBasedPoints(int minutes)` → `Math.Max(2, (int)Math.Round(minutes * 0.66, MidpointRounding.AwayFromZero))`; poza `5..480` → `FocusDomainException(VALIDATION_FAILED)`.
  > Jawne `AwayFromZero` zapobiega niespodziankom „zaokrąglania bankierskiego” – identyczną regułę implementuje TypeScript (`Math.round`) w Planie 2.
- `int NormalizeAiPoints(int raw)` → przytnij do `2..120`, nieparzyste zaokrąglij w górę do parzystej (max 120).
- `int CalculateCompletionBonus(int subtasksSum)` → `ceil(sum * 0.25)` zaokrąglone w górę do parzystej; `0` dla sumy `0`.
- `int CalculateDefaultPenalty(int reward)` → `ceil(reward * 0.5)`, zakres `1..200`.
- `int CalculateUnlockCost(int minutes)` → `minutes * 2`; poza `1..120` → błąd.

**`TaskItemFactory.Create(CreateTaskRequest req, TaskEstimationResult? serverEstimate, string userId, DateTime utcNow)`:**
1. Walidacja wspólna: tytuł po `Trim()` `1..120`, opis `≤ 1000`, `DueDateLocal` tylko dla zadań jednorazowych, `PenaltyPoints` `1..200` gdy podane.
2. Bez podzadań:
   - `Manual` → wymagane `PointsReward` `1..200`.
   - `TimeBased` → wymagane `EstimatedMinutes` `5..480`, punkty z kalkulatora.
   - `AiEstimated` → **punkty pochodzą z `serverEstimate`** (serwer sam wycenia przy tworzeniu; wartość od klienta jest ignorowana – zasada Server-Authoritative).
3. Z podzadaniami (projekt, `1..20` pozycji):
   - Każde podzadanie ma `PointsReward` (`1..120`) **albo** `EstimatedMinutes` (`5..182` → punkty z formuły `TimeBased`, maks. 120).
   - Podzadania zaproponowane przez AI klient wysyła jako podzadania z `EstimatedMinutes` – serwer liczy punkty sam.
   - `PointsReward` projektu = suma punktów podzadań; `CompletionBonusPoints` z kalkulatora; `IsProject = true`.
4. Kara: `IsPenaltyEnabled` → `PenaltyPoints ?? CalculateDefaultPenalty(PointsReward)`.

**Testy (`PointsCalculatorTests`, `TaskItemFactoryTests`) – minimalny zestaw przypadków:**

| Wejście | Oczekiwane |
| :--- | :--- |
| Manual 0 / 1 / 200 / 201 | błąd / 1 / 200 / błąd |
| TimeBased 4 / 5 / 25 / 30 / 480 / 481 | błąd / 3 / 17 / 20 / 317 / błąd |
| AI raw 1 / 7 / 120 / 121 / 0 | 2 / 8 / 120 / 120 / 2 |
| Bonus sum 0 / 10 / 30 / 40 | 0 / 4 / 8 / 10 |
| Kara reward 1 / 7 / 30 / 500 | 1 / 4 / 15 / 200 |
| Koszt 0 / 1 / 15 / 120 / 121 | błąd / 2 / 30 / 240 / błąd |
| Tytuł `"   "` | błąd |
| Projekt 21 podzadań | `LIMIT_EXCEEDED` |
| Podzadanie z punktami i minutami jednocześnie | błąd |
| Podzadanie 4 / 5 / 182 / 183 min | błąd / 3 pkt / 120 pkt / błąd |
| AiEstimated: klient wysyła `PointsReward = 200` | użyte punkty z `serverEstimate` |

**Commit:** `feat(shared): add points calculator and validated task factory`

---

### Krok A.5 – Obsługa stref czasowych i daty lokalnej
**Pliki:** `Time/TimeZoneResolver.cs`, `Time/UserClock.cs`.

- `TimeZoneResolver.TryResolve(string id, out TimeZoneInfo tz)` – akceptuje identyfikatory IANA (`Europe/Warsaw`, wysyłane przez Chrome i Androida) oraz Windows (`Central European Standard Time`); używa `TimeZoneInfo.TryFindSystemTimeZoneById` + `TryConvertIanaIdToWindowsId` jako fallback.
- `UserClock.GetLocalDate(DateTime utcNow, string timeZoneId)` → `DateOnly`; zapisany wcześniej niepoprawny identyfikator → fallback na UTC (bez wyjątku).
- Walidacja przy zmianie ustawień: nieznana strefa → `INVALID_TIMEZONE`.

**Testy:** `2026-11-04T23:30Z` w `Europe/Warsaw` → `2026-11-05`; zmiana czasu `2026-03-29` (CET→CEST) i `2026-10-25`; identyfikator Windows; śmieciowy identyfikator → UTC.

**Commit:** `feat(shared): add time zone resolution and user local date`

---

### Krok A.6 – Ukończenie zadań i podzadań
**Pliki:** `Domain/UserAggregate.cs`, `Domain/DomainResult.cs`, `Services/PointsLedgerService.cs`.

**`UserAggregate`:** `Profile`, `Tasks`, `BlockedTargets`, `UnlockSessions` (kopie robocze). **`DomainResult`:** zmienione dokumenty (`ChangedTasks`, `DeletedTaskIds`, `ChangedTargets`, `DeletedTargetIds`, `ChangedUnlocks`, `ProfileChanged`), `NewLedgerEntries`, `PointsDelta`, `Message`.

**`CompleteTask(aggregate, taskId, utcNow)`:**
1. Brak zadania → `TASK_NOT_FOUND`.
2. Projekt z podzadaniami → `PROJECT_HAS_SUBTASKS`.
3. `IsDone == true` → `TASK_ALREADY_COMPLETED` (idempotencja – punkty nigdy nie są przyznane dwa razy).
4. Cykliczne: `IsCompletedToday = true`, `LastCompletedAtUtc = utcNow`. Jednorazowe: `IsCompleted = true`, `CompletedAtUtc = utcNow`.
5. `CurrentPoints += PointsReward` (również przy długu: `-30 + 20 = -10`). Brak górnego limitu salda.
6. Wpis `LedgerEntry(TaskCompleted)`.

**`CompleteSubtask(aggregate, taskId, subtaskId, utcNow)`:**
1. Brak zadania / podzadania → `TASK_NOT_FOUND` / `SUBTASK_NOT_FOUND`; podzadanie ukończone → `SUBTASK_ALREADY_COMPLETED`; zadanie już `IsDone` → `TASK_ALREADY_COMPLETED`.
2. Oznacz podzadanie, dodaj jego punkty, wpis `SubtaskCompleted`.
3. Jeśli było ostatnie: oznacz projekt jako ukończony (wg zasad z pkt 4 powyżej), dodaj `CompletionBonusPoints`, wpis `ProjectBonus`. `Message` = „Projekt ukończony! +X pkt premii”.

**Testy:** każdy błąd z listy; dług + ukończenie; projekt z 3 podzadaniami po 10 pkt: saldo po kolejnych odhaczeniach `10`, `20`, `30 + bonus 8`; zadanie cykliczne nie może być ukończone dwa razy tego samego dnia.

**Commit:** `feat(shared): implement task and subtask completion with project bonus`

---

### Krok A.7 – Rozliczenie dnia, kary i Dług Punktowy
**Plik:** `Services/PointsLedgerService.Rollover.cs` – metoda `EvaluateDailyRollover(aggregate, utcNow) → DailyRolloverSummary`.

**Algorytm (doprecyzowana wersja `ARCHITECTURE.md` §3):**
1. `today = UserClock.GetLocalDate(utcNow, profile.TimeZoneId)`.
2. `LastDailyResetDate == null` (nowy profil) → ustaw `today`, koniec (bez kar i resetu).
3. `today <= LastDailyResetDate` → **nic nie rób** (również gdy zegar cofnięto – ochrona anti-cheat).
4. Jeśli różnica > 366 dni → przetwórz tylko ostatnie 366 dni (saldo i tak ograniczone limitem długu).
5. Dla każdego `endingDay` od `LastDailyResetDate` do `today - 1` (`startingDay = endingDay + 1`):
   1. **Kary za `endingDay`:** zadania z `IsPenaltyEnabled`, nieukończone, `LastPenaltyAppliedDate != endingDay` oraz: cykliczne → zawsze; jednorazowe → `DueDateLocal != null && DueDateLocal <= endingDay`. Ustaw `LastPenaltyAppliedDate = endingDay`. Zsumuj `dayPenalties`.
   2. **Rollover salda:**
      - `DailyReset`: `if (CurrentPoints > 0) CurrentPoints = 0; WeekendBankPoints = 0;` (wpis `DailyPointsExpired` gdy coś przepadło).
      - `WeekendHalfBank`:
        - `endingDay` = pon–pt: `if (CurrentPoints > 0) { WeekendBankPoints += floor(CurrentPoints * 0.5); CurrentPoints = 0; }` (wpisy `WeekendBankDeposit`, `DailyPointsExpired`).
        - `startingDay` = sobota: `CurrentPoints += WeekendBankPoints; WeekendBankPoints = 0;` (wpis `WeekendBankRelease`).
        - `endingDay` = sobota: bez cięcia.
        - `endingDay` = niedziela: `if (CurrentPoints > 0) CurrentPoints = 0; WeekendBankPoints = 0;`.
   3. **Naliczenie kar (po rolloverze):** najpierw z `WeekendBankPoints` (tylko pon–pt), resztę z `CurrentPoints` z dolnym limitem `-100` (`AllowNegativeBalance == true`) lub `0` (`false`). Wpis `Penalty` z listą tytułów zadań.
   4. **Reset zadań cyklicznych** na `startingDay`: `IsCompletedToday = false` oraz reset ich podzadań.
6. `LastDailyResetDate = today`.
7. **Wpisy historii po długiej przerwie:** gdy rozliczenie obejmuje więcej niż `MaxDetailedRolloverDays` dni, salda liczymy dzień po dniu bez zmian, ale zamiast wpisów dziennych powstaje maks. jeden wpis zbiorczy na typ (`DailyPointsExpired`, `WeekendBankDeposit`, `WeekendBankRelease`, `Penalty`): `PointsDelta` = suma, `BalanceAfter` i `WeekendBankAfter` = stan końcowy, `LocalDate = today`, `Description` z liczbą rozliczonych dni. Dzięki temu rollover mieści się w limicie 100 operacji `TransactionalBatch` (krok B.5).

> [!IMPORTANT]
> Kolejność (kara → rollover → potrącenie kary po rolloverze) jest celowa: kara nie może „przepaść” razem z resetem dodatnich punktów.

**Scenariusze testowe (każdy jako osobny test xUnit z `FakeTimeProvider`):**

| # | Scenariusz | Oczekiwany wynik |
| :--- | :--- | :--- |
| S1 | Nowy profil | tylko ustawienie daty |
| S2 | DailyReset, +40 pkt, północ | 0 pkt |
| S3 | DailyReset, -30 pkt (dług), północ | -30 pkt |
| S4 | DailyReset, +40, kara 15 | -15 pkt |
| S5 | DailyReset, 0, kary 150 | -100 (limit) |
| S6 | `AllowNegativeBalance = false`, kara 50 | 0 |
| S7 | WeekendHalfBank, czw→pt, +41 | bank +20, saldo 0 |
| S8 | WeekendHalfBank, pt→sob, bank 60 | saldo 60, bank 0 |
| S9 | WeekendHalfBank, sob→nd, +30 | saldo 30 |
| S10 | WeekendHalfBank, nd→pon, +30, bank 0 | saldo 0 |
| S11 | WeekendHalfBank, śr, bank 20, kara 30 | bank 0, saldo -10 |
| S12 | Przerwa 3 dni, zadanie cykliczne z karą 10 | 3 kary (−30), każda raz |
| S13 | Ponowne wywołanie tego samego dnia | brak zmian (idempotencja) |
| S14 | Zegar cofnięty o dzień | brak zmian |
| S15 | Jednorazowe z `DueDateLocal` w przyszłości | brak kary |
| S16 | Jednorazowe po terminie, nieukończone, 2 dni | kara za każdy dzień po terminie |
| S17 | Jednorazowe ukończone | brak kary |
| S18 | Projekt cykliczny – reset podzadań o północy | wszystkie podzadania `IsCompleted = false` |
| S19 | Zmiana czasu (DST) w nocy | dokładnie jeden rollover |
| S20 | Przerwa 400 dni | maks. 366 iteracji, saldo ≥ -100, maks. 4 wpisy historii |
| S21 | Przerwa 7 dni, zadanie cykliczne z karą 10 | 7 osobnych wpisów `Penalty` |
| S22 | Przerwa 8 dni, zadanie cykliczne z karą 10 | 1 wpis `Penalty` z `PointsDelta = -80` |

**Commit:** `feat(shared): implement daily rollover, weekend bank and penalties`

---

### Krok A.8 – Zakup odblokowania i `BlockEvaluator`
**Pliki:** `Services/PointsLedgerService.Unlocks.cs`, `Services/BlockEvaluator.cs`, `Validation/TargetValidator.cs`.

**`PurchaseUnlock(aggregate, targetId, minutes, utcNow)`:**
1. `minutes` poza `1..120` → `VALIDATION_FAILED`.
2. `targetId != "global"`: brak → `TARGET_NOT_FOUND`; wyłączony → `TARGET_DISABLED`.
3. `CurrentPoints < 0` → `POINT_DEBT_ACTIVE`; `CurrentPoints < koszt` → `INSUFFICIENT_POINTS`.
4. Istnieje aktywna sesja dla tego celu → przedłuż: `ExpiresAtUtc = max(utcNow, ExpiresAtUtc) + minutes` (to samo `Id`). W przeciwnym razie nowa sesja.
5. `CurrentPoints -= koszt`, aktualizacja `Ttl`, wpis `UnlockPurchased`.

**`TargetValidator`:** nazwa `1..60`; domeny normalizowane (małe litery, usunięcie `http(s)://`, ścieżki, portu i prefiksu `www.`), walidacja hosta regexem, bez duplikatów, `≤ 20`; pakiet Android regex `^[a-zA-Z][a-zA-Z0-9_]*(\.[a-zA-Z][a-zA-Z0-9_]*)+$`; wymagany pakiet **lub** co najmniej jedna domena.

**`BlockEvaluator` (używany przez API i aplikację Android):**
- `IsUnlocked(targetId, sessions, nowUtc)` – aktywna sesja celu lub sesja `global`.
- `GetBlockedTargets(state, nowUtc)` – włączone cele bez aktywnego odblokowania.
- `IsPackageBlocked(packageName, state, nowUtc)`; `GetNextExpiryUtc(state, nowUtc)`.

**Testy:** wszystkie błędy zakupu; przedłużenie aktywnej i wygasłej sesji; sesja globalna odblokowuje wszystko; normalizacja `https://www.YouTube.com/watch?v=1` → `youtube.com`.

**Commit:** `feat(shared): implement unlock purchase, target validation and block evaluator`

---

### Krok A.9 – Przegląd fazy A i pokrycie testami
- `dotnet test --collect:"XPlat Code Coverage"` → pokrycie linii w `Services/`, `Validation/`, `Time/` ≥ **90%**.
- Przegląd zgodności z `PRD.md` i `ARCHITECTURE.md`; każde doprecyzowanie reguły wpisz do dokumentów.
- Oznacz w `ROADMAP.md` fazę „P1-A” jako ukończoną.

**Commit:** `test(shared): reach coverage target and sync architecture docs`

---

## Faza B – Backend lokalny (`FocusPoints.Api`)

### Krok B.1 – Szkielet Azure Functions + `GET /api/health`
**Pliki:** `src/FocusPoints.Api/FocusPoints.Api.csproj`, `Program.cs`, `host.json`, `local.settings.json.example`, `Functions/HealthFunction.cs`.

- `csproj`: `OutputType=Exe`, `AzureFunctionsVersion=v4`, pakiety z sekcji 2, referencja do Shared. Dodaj do `FocusPoints.sln` i `FocusPoints.Backend.slnf`, a w `FocusPoints.Tests` dodaj referencję do `FocusPoints.Api` (potrzebna od kroku B.2).
- `Program.cs`: `FunctionsApplication.CreateBuilder(args)` + `ConfigureFunctionsWebApplication()` (integracja ASP.NET Core).
- `host.json`: `extensions.http.routePrefix = "api"`, poziomy logowania (`Default: Information`, `Microsoft: Warning`).
- `local.settings.json.example` (commitowany) – wszystkie klucze z wartościami przykładowymi:
  ```json
  {
    "IsEncrypted": false,
    "Values": {
      "AzureWebJobsStorage": "UseDevelopmentStorage=true",
      "FUNCTIONS_WORKER_RUNTIME": "dotnet-isolated",
      "AZURE_FUNCTIONS_ENVIRONMENT": "Development",
      "Storage:Provider": "InMemory",
      "Storage:InMemoryFilePath": "%LOCALAPPDATA%/FocusPoints/dev-data.json",
      "Cosmos:ConnectionString": "AccountEndpoint=https://localhost:8081/;AccountKey=<klucz-emulatora>",
      "Cosmos:AutoCreateDatabase": "true",
      "Auth:Mode": "LocalDev",
      "Auth:LocalJwtSigningKey": "<min-32-znaki>",
      "Auth:EntraAuthority": "",
      "Auth:EntraAudience": "",
      "AiEstimator:Provider": "HeuristicLocal",
      "AiEstimator:Endpoint": "",
      "AiEstimator:ApiKey": "",
      "AiEstimator:Model": "",
      "SignalR:ConnectionString": ""
    },
    "Host": { "LocalHttpPort": 7071, "CORS": "*", "CORSCredentials": false }
  }
  ```
- Skopiuj do `local.settings.json` i sprawdź `git check-ignore src/FocusPoints.Api/local.settings.json` → plik jest ignorowany.
- `HealthFunction`: anonimowy `GET /api/health` zwracający `HealthResponse` (na tym etapie `Storage = "none"`).

**Weryfikacja:**
```powershell
cd src/FocusPoints.Api; func start
# w drugim terminalu:
Invoke-RestMethod http://localhost:7071/api/health   # Status = "ok"
```
**Commit:** `feat(api): scaffold azure functions host with health endpoint`

---

### Krok B.2 – Konfiguracja, walidacja opcji i obsługa błędów
**Pliki:** `Configuration/*Options.cs`, `Middleware/ExceptionHandlingMiddleware.cs`, `Http/ErrorMapper.cs`, `Http/ApiResults.cs`.

- Klasy opcji z DataAnnotations i `ValidateOnStart()`: `StorageOptions` (`Provider` ∈ {`Cosmos`, `InMemory`}, `InMemoryFilePath`), `CosmosOptions`, `AuthOptions` (`Mode` ∈ {`LocalDev`, `EntraId`}, klucz ≥ 32 znaki w LocalDev), `AiEstimatorOptions`, `SignalROptions`. Zmienne `%LOCALAPPDATA%` w ścieżkach rozwijane przez `Environment.ExpandEnvironmentVariables`.
- Middleware workera łapie wyjątki i mapuje przez `ErrorMapper` na `ApiError` + kod HTTP z tabeli A.3. Każda odpowiedź błędu ma `CorrelationId` (= `FunctionContext.InvocationId`), logowany razem z wyjątkiem.
- `ApiResults`: `Ok(object)`, `Created(object)`, `NoContent()`, `Error(ApiError, status)` – zawsze `FocusJson.Options`.
- Helper `ReadBodyAsync<T>(HttpRequest)` → `INVALID_JSON` przy błędzie parsowania, `VALIDATION_FAILED` przy `null`.

**Testy:** `ErrorMapperTests` (każdy wyjątek → właściwy status i kod); test opcji: brak klucza JWT w `LocalDev` → błąd walidacji.

**Weryfikacja:** `func start` z celowo błędnym `Storage:Provider = "Foo"` → czytelny komunikat w konsoli, następnie przywróć wartość.
**Commit:** `feat(api): add validated options and centralized error handling`

---

### Krok B.3 – Autoryzacja Dual-Mode
**Pliki:** `Auth/IUserContextProvider.cs`, `Auth/LocalDevTokenService.cs`, `Auth/EntraIdTokenValidator.cs`, `Auth/UserContextProvider.cs`, `Functions/DevAuthFunctions.cs`.

- `IUserContextProvider.GetUserAsync(HttpRequest) → UserContext(UserId, Email, DisplayName)`; brak/zły token → `UNAUTHENTICATED`.
- **LocalDev:**
  - `POST /api/dev/login` (anonimowy, dostępny **tylko** gdy `Auth:Mode == LocalDev`, w innym przypadku 404) → `userId = "dev_" + pierwsze 16 znaków hex z SHA-256(email.ToLowerInvariant())` (deterministyczny: ten sam e-mail = ten sam użytkownik na telefonie i w Chrome), token HS256 ważny 30 dni (`sub`, `email`, `name`).
  - Akceptowany także nagłówek `X-Dev-UserId` (wygodne testy ręczne).
- **EntraId:** walidacja JWT (issuer, audience, podpis z OIDC metadata `{authority}/.well-known/openid-configuration`, cache kluczy), `userId = "entra_" + oid`.
- Każdy endpoint biznesowy pobiera `userId` wyłącznie przez `IUserContextProvider`.

**Testy:** wydany token przechodzi walidację; token podpisany innym kluczem → 401; wygasły → 401; ten sam e-mail w innej wielkości liter → ten sam `userId`.

**Weryfikacja:** `POST /api/dev/login` z `{ "email": "test@focuspoints.local" }` zwraca token.
**Commit:** `feat(api): add dual-mode authentication with local dev login`

---

### Krok B.4 – Repozytorium: interfejs, `InMemory` i testy kontraktowe
**Pliki:** `Data/IUserDataRepository.cs`, `Data/ChangeSet.cs`, `Data/InMemoryUserDataRepository.cs`, `tests/FocusPoints.Tests/Data/UserDataRepositoryContractTests.cs`.

**Interfejs (celowo mały):**
```csharp
Task<UserAggregate?> LoadAggregateAsync(string userId, CancellationToken ct);
Task SaveChangesAsync(string userId, ChangeSet changes, CancellationToken ct); // atomowo
Task<IReadOnlyList<LedgerEntry>> GetHistoryAsync(string userId, DateTime sinceUtc, CancellationToken ct);
Task<StorageHealth> CheckHealthAsync(CancellationToken ct);
```
- `ChangeSet`: `Profile` (+ oczekiwany `ETag`), `UpsertTasks`, `DeleteTaskIds`, `UpsertTargets`, `DeleteTargetIds`, `UpsertUnlocks`, `DeleteUnlockIds`, `NewLedgerEntries`. Budowany z `DomainResult`; przy każdej zmianie zawiera profil, bo jego ETag chroni wszystkie dokumenty użytkownika.
- Konflikt ETag → `ConcurrencyConflictException`.
- `InMemoryUserDataRepository`: wspólna blokada, głębokie kopie przez JSON, symulowany ETag (licznik), opcjonalny zapis do pliku (atomowo: plik `.tmp` + `File.Move(overwrite)`), wczytanie przy starcie, uszkodzony plik → log ostrzeżenia i czysty start.

**Testy kontraktowe (abstrakcyjna klasa bazowa, uruchamiana dla każdej implementacji):** zapis i odczyt agregatu; izolacja użytkowników; atomowość (wyjątek w połowie = brak zmian); konflikt ETag; usuwanie; historia filtrowana datą; trwałość pliku między instancjami (tylko InMemory).

**Commit:** `feat(api): add repository abstraction with in-memory implementation`

---

### Krok B.5 – Repozytorium Cosmos DB + inicjalizacja bazy
**Pliki:** `Data/CosmosUserDataRepository.cs`, `Data/CosmosSystemTextJsonSerializer.cs`, `Data/CosmosInitializer.cs`.

- Serializer oparty o `FocusJson.Options`.
- `LoadAggregateAsync`: jedno zapytanie `SELECT * FROM c WHERE c.docType != 'ledgerEntry'` z `PartitionKey(userId)` → rozdzielenie po `docType`.
- `SaveChangesAsync`: `TransactionalBatch` na `PartitionKey(userId)`; profil przez `ReplaceItem` z `IfMatchEtag` (lub `CreateItem` dla nowego profilu); > 100 operacji → `LIMIT_EXCEEDED`; status `412` → `ConcurrencyConflictException`.
- Środowisko `Development`: `ConnectionMode.Gateway`, `LimitToEndpoint = true`, akceptacja certyfikatu tylko dla `localhost`/`127.0.0.1`.
- `CosmosInitializer` (hosted service): `CreateDatabaseIfNotExistsAsync` + `CreateContainerIfNotExistsAsync("/userId", DefaultTimeToLive = -1)` z timeoutem 10 s. **Błąd nie zabija procesu**: ustawia stan `StorageStatus = "unavailable"`, loguje instrukcję („Uruchom emulator lub ustaw `Storage:Provider=InMemory`”), a żądania biznesowe zwracają `503 STORAGE_UNAVAILABLE`. Ponowna próba inicjalizacji przy kolejnym żądaniu (maks. raz na 30 s).
- `GET /api/health` raportuje `Storage` i `StorageStatus`.
- Testy kontraktowe Cosmos uruchamiane tylko, gdy `FOCUSPOINTS_COSMOS_TESTS=1` (w przeciwnym razie `Skip`).

**Weryfikacja:**
1. Emulator wyłączony + `Provider=Cosmos` → `func start` działa, `/api/health` → `StorageStatus = "unavailable"`, `/api/state` → `503`.
2. Emulator włączony → `StorageStatus = "ok"`, w Data Explorerze widoczne `FocusPointsDb/UsersData`.
3. `$env:FOCUSPOINTS_COSMOS_TESTS=1; dotnet test` → testy kontraktowe Cosmos zielone.

**Commit:** `feat(api): add cosmos db repository with resilient initialization`

---

### Krok B.6 – `FocusWorkspaceService`
**Plik:** `Services/FocusWorkspaceService.cs`.

Wzorzec dla każdej operacji:
```
ExecuteAsync(userId, mutation):
  1. aggregate = repo.LoadAggregateAsync(userId)
  2. brak profilu → utwórz domyślny (UTC, DailyReset, 0 pkt, LastDailyResetDate = dziś)
  3. rollover = ledger.EvaluateDailyRollover(aggregate, utcNow)
  4. result = mutation(aggregate)          // może rzucić FocusDomainException
  5. repo.SaveChangesAsync(ChangeSet(rollover + result))
  6. konflikt ETag → ponów od 1 (maks. 3 razy, potem CONCURRENCY_CONFLICT)
  7. realtime.NotifyStateChangedAsync(userId)  // błąd tylko logowany
  8. return ActionResponse(BuildState(aggregate), result.PointsDelta, result.Message)
```
- `GetStateAsync` = ten sam wzorzec z pustą mutacją (zapis tylko gdy rollover coś zmienił).
- `BuildState`: tylko aktywne sesje odblokowania (`ExpiresAtUtc > utcNow`), zadania posortowane (nieukończone najpierw), `ServerUtcNow`, `LocalDate`, `HasPointDebt`.
- Zegar: `TimeProvider` z DI (w testach `FakeTimeProvider`).

**Testy (InMemory + FakeTimeProvider):** przejście przez północ podczas `GetState` zapisuje rollover; dwa równoległe zakupy przy saldzie na jeden → dokładnie jeden sukces i jeden `INSUFFICIENT_POINTS`; błąd domenowy nie zapisuje żadnych zmian.

**Commit:** `feat(api): add workspace service with lazy rollover and optimistic concurrency`

---

### Krok B.7 – Endpointy: stan, historia, ustawienia
**Plik:** `Functions/StateFunctions.cs`.

| Endpoint | Opis |
| :--- | :--- |
| `GET /api/state` | `UserStateResponse` (z leniwym rolloverem) |
| `GET /api/history?days=7` | `HistoryResponse`, `days` w zakresie `1..30` |
| `PUT /api/settings` | `UpdateSettingsRequest` → `ActionResponse`; zmiana strefy czasowej nie wywołuje dodatkowego rolloveru za „przeskoczone” godziny |

**Weryfikacja (PowerShell):** login → `GET /api/state` (0 pkt) → `PUT /api/settings` z `{ "timeZoneId": "Europe/Warsaw", "rolloverMode": "WeekendHalfBank" }` → stan odzwierciedla zmiany.
**Commit:** `feat(api): add state, history and settings endpoints`

---

### Krok B.8 – Endpointy zadań i podzadań
**Plik:** `Functions/TaskFunctions.cs`.

| Endpoint | Sukces | Błędy |
| :--- | :--- | :--- |
| `POST /api/tasks` | `201` + `ActionResponse` | `VALIDATION_FAILED`, `LIMIT_EXCEEDED` (maks. `MaxActiveTasks` = 60 aktywnych zadań) |
| `PATCH /api/tasks/{id}` | `200` | `TASK_NOT_FOUND`, `VALIDATION_FAILED` |
| `DELETE /api/tasks/{id}` | `200` (bez zwrotu punktów i bez kary) | `TASK_NOT_FOUND` |
| `POST /api/tasks/{id}/complete` | `200`, `PointsDelta > 0` | `TASK_NOT_FOUND`, `TASK_ALREADY_COMPLETED`, `PROJECT_HAS_SUBTASKS` |
| `POST /api/tasks/{taskId}/subtasks/{subtaskId}/complete` | `200` (+ premia przy ostatnim) | `TASK_NOT_FOUND`, `SUBTASK_NOT_FOUND`, `SUBTASK_ALREADY_COMPLETED`, `TASK_ALREADY_COMPLETED` |

- Tworzenie z `AiEstimated` bez podzadań wywołuje `ITaskPointsEstimator` po stronie serwera (krok B.10; do tego czasu użyj `HeuristicLocal` przez interfejs).

**Weryfikacja:** utwórz zadanie Manual 20 pkt → ukończ → saldo 20; ponowne ukończenie → `409`; projekt z 2 podzadaniami (10 + 20) → odhacz oba → saldo `+30 + 8`; 61. aktywne zadanie → `409 LIMIT_EXCEEDED`, a po ukończeniu jednorazowego zadania można znów dodać nowe.
**Commit:** `feat(api): add task and subtask endpoints`

---

### Krok B.9 – Endpointy blokad i zakupu odblokowań
**Plik:** `Functions/TargetFunctions.cs`.

| Endpoint | Opis |
| :--- | :--- |
| `POST /api/targets` | walidacja `TargetValidator`, maks. 50 |
| `PATCH /api/targets/{id}` | zmiana nazwy/domen/pakietu/`IsEnabled` |
| `DELETE /api/targets/{id}` | usuwa także aktywne sesje odblokowania tego celu |
| `POST /api/unlocks/purchase` | `PurchaseUnlockRequest` → `ActionResponse`; `ExpiresAtUtc` liczone z zegara serwera |

**Weryfikacja:** cel YouTube → zakup 5 min przy 20 pkt → saldo 10, `ExpiresAtUtc ≈ teraz + 5 min`; ponowny zakup 5 min → ta sama sesja, `+10 min` od startu; zakup przy saldzie -10 → `409 POINT_DEBT_ACTIVE`.
**Commit:** `feat(api): add blocked targets and unlock purchase endpoints`

---

### Krok B.10 – Wycena AI
**Pliki:** `Services/Ai/HeuristicLocalTaskEstimator.cs`, `Services/Ai/OpenAiCompatibleTaskEstimator.cs`, `Services/Ai/ResilientTaskEstimator.cs`, `Functions/EstimateFunction.cs`. Przed rozpoczęciem przeczytaj `.agents/skills/06-ai-points-estimator.md`.

- **`HeuristicLocal` (deterministyczny, offline):**
  - Bazowe minuty z długości tytułu i opisu (`15 + liczba słów * 2`, przycięte do `5..240`).
  - Mnożniki słów kluczowych (bez rozróżniania wielkości liter i polskich znaków): `szybkie|krótkie|mail|telefon` ×0.5; `sprzątanie|zakupy|pranie` ×1.0; `trening|nauka|czytanie` ×1.5; `kodowanie|raport|prezentacja|projekt|egzamin` ×2.5.
  - Trudność z minut: `≤10` Trivial, `≤30` Easy, `≤60` Medium, `≤150` Hard, `>150` Epic.
  - Punkty: `NormalizeAiPoints(TimeBased(minutes))`.
  - `SplitIntoSubtasks`: 3–6 kroków wg szablonu (Przygotowanie → Realizacja 1..n → Weryfikacja), minuty rozdzielone proporcjonalnie (każdy krok `5..182` min).
  - Uzasadnienie po polsku, np. „Zadanie analityczne (~45 min) – wykryto słowa: raport.”
- **`OpenAiCompatible`:** `POST {Endpoint}` z `model`, `temperature: 0`, `response_format: { type: "json_object" }`, prompt systemowy z widełkami ze skilla 06; parsowanie i walidacja odpowiedzi (wartości poza zakresem przycinane, także minuty podzadań do `5..182`); timeout 5 s.
- **`ResilientTaskEstimator`:** wybiera dostawcę z konfiguracji; każdy błąd, timeout lub niepoprawny JSON → fallback do `HeuristicLocal` (`Provider` w wyniku = `"HeuristicLocal (fallback)"`). Cache wyników `IMemoryCache` po kluczu `(userId, SHA-256(tytuł+opis+split))` na 15 min, aby podgląd wyceny = wartość przy tworzeniu zadania.
- `POST /api/tasks/estimate` → `TaskEstimationResult`.

**Testy:** determinizm heurystyki; przypadki słów kluczowych; podział 3–6 kroków; `OpenAiCompatible` ze stubem `HttpMessageHandler` (poprawny JSON, `500`, timeout, śmieciowy JSON → fallback).
**Commit:** `feat(api): add ai task points estimator with heuristic fallback`

---

### Krok B.11 – Realtime: `IRealtimeNotifier` + `POST /api/negotiate`
- `IRealtimeNotifier.NotifyStateChangedAsync(userId)`; implementacja lokalna `NoOpRealtimeNotifier`.
- `POST /api/negotiate` → lokalnie `{ "enabled": false }`. Klienci w trybie lokalnym synchronizują się odpytywaniem (Chrome: alarm co 1 min, Android: przy wznowieniu i co 60 s).
- Implementacja Azure SignalR powstaje w kroku C.3.

**Commit:** `feat(api): add realtime notifier abstraction and negotiate endpoint`

---

### Krok B.12 – Skrypt smoke E2E, `api.http` i dokumentacja
**Pliki:** `scripts/smoke-api.ps1`, `docs/api.http`, aktualizacja `README.md`.

**`scripts/smoke-api.ps1 -BaseUrl http://localhost:7071/api`** wykonuje pełny scenariusz i kończy się kodem `1` przy pierwszym niepowodzeniu:
1. `GET /health` → `ok` i `StorageStatus = ok`.
2. `POST /dev/login` (losowy e-mail) → token.
3. `GET /state` → 0 pkt.
4. Zadanie Manual 20 pkt → ukończ → 20 pkt; ponowne ukończenie → 409.
5. Zadanie TimeBased 30 min → 20 pkt → ukończ → 40 pkt.
6. `POST /tasks/estimate` (`"Przygotować raport kwartalny"`, split) → 3–6 podzadań.
7. Projekt z 2 podzadaniami → odhacz oba → premia naliczona.
8. Cel `example.com` → zakup 5 min → saldo mniejsze o 10 pkt, sesja aktywna.
9. Zakup ponad saldo → 409 `INSUFFICIENT_POINTS`.
10. `GET /history` → wpisy dla wszystkich operacji.
11. Drugi użytkownik nie widzi danych pierwszego.

**`docs/api.http`** – gotowe żądania do VS Code REST Client / Visual Studio.

**`README.md`** – sekcja „Uruchomienie backendu”: wymagania, wybór `Storage:Provider`, `func start`, uruchomienie smoke testu, typowe błędy i ich rozwiązania.

**Weryfikacja:** smoke test przechodzi dla `Storage:Provider=InMemory` **oraz** (jeśli dostępny emulator) `Cosmos`.
**Commit:** `test(api): add end-to-end smoke script and http samples`

> [!IMPORTANT]
> Po kroku B.12 oznacz w `ROADMAP.md` fazę „P1-B” – od tego momentu można zaczynać Plan 2 i Plan 3.

---

## Faza C – Chmura Azure

> Zaczynamy dopiero, gdy Plan 2 (Fazy A–D) i Plan 3 (Fazy A–E) działają lokalnie. Operacje w Azure wymagają konta użytkownika – agent przygotowuje pliki i komendy, **użytkownik loguje się** (`az login`) i zatwierdza tworzenie zasobów.

### Krok C.1 – Infrastruktura jako kod (Bicep)
**Pliki:** `infra/main.bicep`, `infra/main.parameters.json`, `infra/README.md`.
- Grupa zasobów `rg-focuspoints-prod` (region np. `polandcentral` lub `westeurope`).
- Cosmos DB for NoSQL z `enableFreeTier: true` (tylko jedno konto Free Tier na subskrypcję), baza `FocusPointsDb`, kontener `UsersData` (`/userId`, `defaultTtl: -1`), przepustowość współdzielona 1000 RU/s.
- Storage Account (wymagany przez Functions), Function App (plan Flex Consumption, Linux, `dotnet-isolated`, .NET 10).
  > [!NOTE]
  > Sprawdzone 2026-11-05: Flex Consumption obsługuje .NET 10 w modelu isolated, a Linux Consumption nie dostanie tej wersji.
- Application Insights + Log Analytics.
- Managed Identity Function App z rolą `Cosmos DB Built-in Data Contributor` (połączenie bez klucza: `Cosmos__AccountEndpoint` + `DefaultAzureCredential`).
- App Settings: `Storage__Provider=Cosmos`, `Auth__Mode=EntraId`, `AiEstimator__*`, `SignalR__*` (na Linuksie nazwy ustawień nie mogą zawierać `:` – w Azure separatorem jest `__`). Sekrety (klucz LLM) w Key Vault z referencjami `@Microsoft.KeyVault(...)`.
- CORS Function App: `chrome-extension://<id-rozszerzenia>`.

**Weryfikacja:** `az deployment group what-if` bez błędów → `az deployment group create` → zasoby widoczne w portalu.
**Commit:** `feat(infra): add bicep templates for azure free tier deployment`

### Krok C.2 – Microsoft Entra External ID
- Utworzenie tenanta External ID (portal, użytkownik).
- Rejestracja aplikacji **FocusPoints API**: `Expose an API` → scope `api://<api-client-id>/access_as_user`.
- Rejestracja **FocusPoints Chrome** (public client, redirect `https://<extension-id>.chromiumapp.org/`) i **FocusPoints Android** (public client, redirect `msal<client-id>://auth`).
- User flow „Sign up and sign in”: e-mail + hasło, Google, Microsoft (konfiguracja dostawców tożsamości).
- App Settings API: `Auth__Mode=EntraId`, `Auth__EntraAuthority=https://<tenant>.ciamlogin.com/<tenant-id>/v2.0`, `Auth__EntraAudience=<api-client-id>`.
- Zaktualizuj `docs/API-CONTRACT.md` (sekcja autoryzacji) i `.agents/skills/04-local-dev-and-cloud-ready.md`.

**Weryfikacja:** token uzyskany przez przepływ testowy (np. `https://jwt.ms`) → `GET /api/state` w chmurze zwraca `200`; bez tokenu `401`; `POST /api/dev/login` → `404`.
**Commit:** `docs(auth): document entra external id configuration`

### Krok C.3 – Azure SignalR Service (Serverless)
- Zasób SignalR Free (20 połączeń, 20 tys. wiadomości/dzień) w trybie **Serverless** (dodaj do Bicep).
- `AzureSignalRRealtimeNotifier`: REST API SignalR (`POST /api/v1/hubs/focuspoints/users/{userId}`) z tokenem generowanym z connection string; wiadomość `stateChanged` z `ServerUtcNow`.
- `POST /api/negotiate` → `{ enabled: true, url, accessToken }` (token z `nameid = userId`, ważny 1 h).
- Błąd SignalR nigdy nie przerywa operacji biznesowej.

**Testy:** generator tokenu (claimy, audience, wygaśnięcie); notifier ze stubem HTTP.
**Commit:** `feat(api): add azure signalr realtime notifications`

### Krok C.4 – CI/CD w GitHub Actions
**Pliki:** `.github/workflows/ci.yml`, `.github/workflows/deploy-api.yml`.
- `ci.yml` (każdy push i PR): `dotnet build FocusPoints.Backend.slnf -warnaserror`, `dotnet test`, `npm ci && npm run compile && npm test && npm run build` w `src/focus-points-extension`, build Android (`windows-latest` lub `ubuntu-latest` z workloadem `maui-android`).
- `deploy-api.yml` (push na `main` po zielonym CI): logowanie do Azure przez **OIDC federated credentials** (bez sekretów w repo), `dotnet publish -c Release`, `Azure/functions-action`, a następnie smoke test `scripts/smoke-api.ps1` na środowisku produkcyjnym (konto testowe).

**Commit:** `ci: add build, test and api deployment workflows`

### Krok C.5 – Wdrożenie produkcyjne i smoke test w chmurze
- Pierwsze wdrożenie przez workflow; `GET https://<func>.azurewebsites.net/api/health` → `ok`, `Storage = Cosmos`, `AuthMode = EntraId`, `RealtimeEnabled = true`.
- `scripts/smoke-api.ps1 -BaseUrl https://<func>.azurewebsites.net/api -Token <token-testowy>` (tryb EntraId pomija `/dev/login`).
- Alerty Application Insights: wskaźnik błędów 5xx > 5% w 5 min, zużycie RU > 80%.
- Oznacz fazę „P1-C” w `ROADMAP.md`.

**Commit:** `chore(release): verify production deployment`
