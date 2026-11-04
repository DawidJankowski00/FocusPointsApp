# Skill: Backend Azure Functions, Cosmos DB i Autoryzacja

## Kiedy używać
Używaj przy tworzeniu modeli w `FocusPoints.Shared` oraz endpointów w `FocusPoints.Api`.

## Reguły Implementacji
1. **Autoryzacja:**
   - Każdy endpoint biznesowy pobiera `userId` za pośrednictwem wstrzykiwanego serwisu `IUserContextProvider` (nigdy bezpośrednio z body lub query stringu).
2. **Optymalizacja Cosmos DB (Free Tier 1000 RU/s):**
   - Zawsze podawaj `new PartitionKey(userId)` w każdym zapytaniu `ReadItemAsync`, `UpsertItemAsync` oraz `GetItemQueryIterator`. Zapytania cross-partition są ZABRONIONE.
   - Przy zakupie odblokowania, ukończeniu zadania oraz ukończeniu podzadania używaj `TransactionalBatch` na partycji `userId`, aby atomowo zaktualizować profil użytkownika i zapisać sesję odblokowania/zadanie.
3. **Przeliczniki, Projekty i Kary:**
   - Zawsze używaj stałych z `FocusPoints.Shared.FocusConstants` (`PointsPerMinute = 2`, `WorkToRewardRatio = 0.66`, `MinPointsBalance = -100`).
   - Używaj `PointsLedgerService.EvaluateDailyRolloverAndPenalties(...)`, który przyjmuje listę zadań użytkownika, wylicza kary za niewykonane zadania po wyzerowaniu/rolloverze dnia i zwraca podsumowanie (`DailyRolloverSummary`: ile punktów przeniesiono do banku weekendowego, ile uwolniono na weekend i ile odjęto tytułem kar).
4. **Kluczowe Endpointy Zadań i Wyceny:**
   - `POST /api/tasks/estimate` – wycena zadania i opcjonalne rozbicie projektu na podzadania przez `ITaskPointsEstimator`.
   - `POST /api/tasks/{taskId}/subtasks/{subtaskId}/complete` – odhaczenie pojedynczego podzadania w projekcie (oraz automatyczne naliczenie `completionBonusPoints` przy ostatnim podzadaniu).
