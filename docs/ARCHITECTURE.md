# Architektura Systemu FocusPoints (Azure Free Tier + Local Emulator)

## 1. Schemat Bazy Danych – Azure Cosmos DB for NoSQL
Używamy jednej bazy `FocusPointsDb` i jednego kontenera `UsersData` (oszczędność RU/s w darmowym tierze 1000 RU/s) z kluczem partycji `/userId`.

### Typy dokumentów w kontenerze `UsersData` (rozróżniane polem `docType`):

1. **Profil i Saldo Użytkownika (`docType: "profile"`)**
```json
{
  "id": "profile_{userId}",
  "userId": "{userId}",
  "docType": "profile",
  "timeZoneId": "Europe/Warsaw",
  "rolloverMode": "DailyReset",
  "currentPoints": 40,
  "weekendBankPoints": 15,
  "allowNegativeBalance": true,
  "blockAllApps": false,
  "allowedAndroidPackages": [],
  "lastDailyResetDate": "2026-11-04"
}
```

2. **Zadanie / Projekt (`docType: "task"`)**
Pola `isCompleted` / `completedAtUtc` dotyczą zadań jednorazowych, a `isCompletedToday` / `lastCompletedAtUtc` zadań cyklicznych. W Cosmos DB dokument `task` przechowuje zagnieżdżoną listę `subtasks` (cały projekt z checklistą pobiera się w 1 odczycie bez dodatkowych RU/s):
```json
{
  "id": "task_{guid}",
  "userId": "{userId}",
  "docType": "task",
  "title": "Przygotować prezentację dla klienta",
  "description": "Prezentacja podsumowująca wyniki Q3 dla zarządu",
  "isProject": true,
  "allocationMode": "AiEstimated",
  "difficultyLevel": "Hard",
  "estimatedMinutes": 45,
  "aiJustification": "Zadanie analityczno-twórcze wymagające zebrania danych i przygotowania slajdów.",
  "pointsReward": 30,
  "completionBonusPoints": 8,
  "isRecurringDaily": false,
  "isCompleted": false,
  "completedAtUtc": null,
  "isCompletedToday": false,
  "lastCompletedAtUtc": null,
  "isPenaltyEnabled": true,
  "penaltyPoints": 15,
  "dueDateLocal": "2026-11-05",
  "lastPenaltyAppliedDate": null,
  "createdAtUtc": "2026-11-04T17:00:00Z",
  "subtasks": [
    {
      "id": "sub_{guid1}",
      "title": "Zebrać dane sprzedażowe z Q3",
      "pointsReward": 10,
      "estimatedMinutes": 15,
      "isCompleted": true,
      "completedAtUtc": "2026-11-04T19:00:00Z"
    },
    {
      "id": "sub_{guid2}",
      "title": "Stworzyć slajdy w PowerPoint",
      "pointsReward": 20,
      "estimatedMinutes": 30,
      "isCompleted": false,
      "completedAtUtc": null
    }
  ]
}
```

3. **Zablokowany Cel (`docType: "blockedTarget"`)**
```json
{
  "id": "target_{guid}",
  "userId": "{userId}",
  "docType": "blockedTarget",
  "name": "YouTube",
  "androidPackageName": "com.google.android.youtube",
  "domains": ["youtube.com", "youtu.be"],
  "isEnabled": true
}
```

4. **Aktywne Odblokowanie (`docType: "unlockSession"`)**
```json
{
  "id": "unlock_{guid}",
  "userId": "{userId}",
  "docType": "unlockSession",
  "targetId": "target_{guid}",
  "minutesPurchased": 15,
  "pointsSpent": 30,
  "startedAtUtc": "2026-11-04T18:00:00Z",
  "expiresAtUtc": "2026-11-04T18:15:00Z",
  "ttl": 605700
}
```

5. **Wpis Historii Punktów (`docType: "ledgerEntry"`)**
```json
{
  "id": "ledger_{guid}",
  "userId": "{userId}",
  "docType": "ledgerEntry",
  "type": "UnlockPurchased",
  "pointsDelta": -30,
  "balanceAfter": 10,
  "weekendBankAfter": 15,
  "description": "Zakup odblokowania: YouTube (15 min)",
  "relatedId": "unlock_{guid}",
  "createdAtUtc": "2026-11-04T18:00:00Z",
  "localDate": "2026-11-04",
  "ttl": 2592000
}
```

## 2. Alokacja Punktów (`PointsCalculator` & `ITaskPointsEstimator`)
1. **`Manual`:** Ręczna liczba punktów z twardą walidacją `1 <= pointsReward <= 200`.
2. **`TimeBased`:** Czas pracy `5 <= estimatedMinutes <= 480`. Punkty wyliczane ze wzoru:
   `Math.Max(2, (int)Math.Round(estimatedMinutes * FocusConstants.WorkToRewardRatio, MidpointRounding.AwayFromZero))`, gdzie `WorkToRewardRatio = 0.66` (np. `30 min` pracy = `20 pkt` = `10 min` odblokowania).
3. **`AiEstimated`:** Serwis `ITaskPointsEstimator` (`POST /api/tasks/estimate`) ocenia `title` i `description`, zwraca parzystą liczbę punktów (`2..120`), `estimatedMinutes`, `difficultyLevel` (`Trivial`, `Easy`, `Medium`, `Hard`, `Epic`), `aiJustification` oraz przy `splitIntoSubtasks: true` rozbija projekt na 3–6 logicznych podzadań.
4. **Premia Projektowa (`completionBonusPoints`):** Domyślnie `25%` sumy punktów podzadań zaokrąglone w górę do liczby parzystej; przyznawana automatycznie po ukończeniu ostatniego podzadania.

## 3. Algorytm Rozliczania Punktów i Kar (Lazy Daily Evaluation)
Reset punktów oraz naliczanie kar działają leniwie (Lazy Evaluation) przy żądaniach użytkownika oraz przy zmianie daty lokalnej (`timeZoneId`):
1. Wyznacz datę lokalną użytkownika na podstawie `utcNow` oraz `timeZoneId`.
2. Jeśli `obecnaDataLokalna > lastDailyResetDate`:
   - Przeiteruj dzień po dniu (`endingDay` -> `startingDay`) od `lastDailyResetDate` do `obecnaDataLokalna`:
     1. **Wyliczenie kar za `endingDay` (`dayPenalties`):**
        - Zadania cykliczne (`isRecurringDaily == true`), gdzie `isPenaltyEnabled == true`, `isCompletedToday == false` oraz `lastPenaltyAppliedDate != endingDay`.
        - Zadania jednorazowe / projekty (`isRecurringDaily == false`), gdzie `isPenaltyEnabled == true`, zadanie jest nieukończone, `dueDateLocal <= endingDay` oraz `lastPenaltyAppliedDate != endingDay`.
        - Dla każdego ukaranego zadania ustaw `lastPenaltyAppliedDate = endingDay`.
     2. **Rozliczenie salda z `endingDay` (Rollover):**
        - W trybie `DailyReset`: dodatnie saldo zeruje się (`if (currentPoints > 0) currentPoints = 0`), `weekendBankPoints = 0` (istniejący dług `currentPoints < 0` przechodzi dalej).
        - W trybie `WeekendHalfBank`:
          - Koniec dnia roboczego (Poniedziałek–Piątek): jeśli `currentPoints > 0`, `weekendBankPoints += (int)Math.Floor(currentPoints * 0.5m)`, `currentPoints = 0`.
          - Początek Soboty: `currentPoints += weekendBankPoints`, `weekendBankPoints = 0`.
          - Koniec Soboty (przejście na Niedzielę): punkty z soboty przechodzą na niedzielę bez cięcia.
          - Koniec Niedzieli (przejście na Poniedziałek): dodatnie saldo zeruje się (`if (currentPoints > 0) currentPoints = 0`), `weekendBankPoints = 0`.
     3. **Naliczenie kar po rolloverze (Ochrona przed ucieczką od kary):**
        - Jeśli `dayPenalties > 0`:
          - Najpierw pomniejsz `weekendBankPoints` (jeśli użytkownik ma tam środki w dni robocze).
          - Pozostałą kwotę kary odejmij od `currentPoints` nowego dnia:
            - przy `allowNegativeBalance == true`: z dolnym limitem `FocusConstants.MinPointsBalance = -100` (Point Debt),
            - przy `allowNegativeBalance == false`: z dolnym limitem `0` (istniejący dług pozostaje bez zmian).
     4. **Reset zadań cyklicznych na `startingDay`:**
        - Dla zadań z `isRecurringDaily == true` ustaw `isCompletedToday = false` (oraz zresetuj ich ewentualne podzadania).
   - Zapisz `lastDailyResetDate = obecnaDataLokalna`.
   - Gdy rozliczenie obejmuje więcej niż 7 dni, salda liczone są dzień po dniu bez zmian, ale historia dostaje maks. jeden wpis zbiorczy `ledgerEntry` na typ (limit 100 operacji `TransactionalBatch`).
