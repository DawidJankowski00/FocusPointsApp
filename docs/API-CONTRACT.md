# Kontrakt API FocusPoints

Jedyne źródło prawdy dla klientów (Plan 2 – Chrome, Plan 3 – Android). Typy klientów piszemy wyłącznie na podstawie tego pliku.

## 1. Zasady ogólne

- **Adres bazowy:** lokalnie `http://localhost:7071/api`, na emulatorze Androida `http://10.0.2.2:7071/api`.
- **Format:** JSON w `camelCase`, enumy jako stringi (`"WeekendHalfBank"`), `null` wysyłany jawnie.
- **Daty:** `DateOnly` jako `"2026-11-04"`, `DateTime` zawsze w UTC jako ISO 8601 z `Z` (`"2026-11-04T18:00:00Z"`).
- **Autoryzacja:** nagłówek `Authorization: Bearer <token>`. W trybie `LocalDev` token wydaje `POST /dev/login` (można też użyć nagłówka `X-Dev-UserId`). W trybie `EntraId` token wydaje Microsoft Entra External ID: klient prosi o zakres `api://<api-client-id>/access_as_user`, API sprawdza wystawcę, odbiorcę i podpis, a `userId` to `entra_<oid>`. Nagłówek `X-Dev-UserId` i `POST /dev/login` nie działają wtedy (`404` dla logowania).
- **Server-Authoritative:** klient nigdy nie wysyła salda ani czasu wygaśnięcia. Punkty i `expiresAtUtc` liczy serwer.
- **Każda mutacja** zwraca `ActionResponse` z pełnym, świeżym stanem, więc klient nie musi wywoływać dodatkowo `GET /state`.

## 2. Błędy

Każdy błąd ma kształt:

```json
{ "errorCode": "INSUFFICIENT_POINTS", "message": "Za mało punktów.", "correlationId": "4b1f0c1e" }
```

| `errorCode` | HTTP | Kiedy |
| :--- | :--- | :--- |
| `VALIDATION_FAILED` | 400 | niepoprawne pola (szczegóły w `message`) |
| `INVALID_JSON` | 400 | nieparsowalne body |
| `INVALID_TIMEZONE` | 400 | nieznana strefa czasowa |
| `UNAUTHENTICATED` | 401 | brak lub niepoprawny token |
| `TASK_NOT_FOUND` / `SUBTASK_NOT_FOUND` / `TARGET_NOT_FOUND` | 404 | brak zasobu |
| `TASK_ALREADY_COMPLETED` / `SUBTASK_ALREADY_COMPLETED` | 409 | ponowne ukończenie |
| `PROJECT_HAS_SUBTASKS` | 409 | próba ukończenia projektu z pominięciem podzadań |
| `INSUFFICIENT_POINTS` | 409 | za mało punktów na zakup |
| `POINT_DEBT_ACTIVE` | 409 | saldo < 0, zakupy zablokowane |
| `TARGET_DISABLED` | 409 | zakup dla wyłączonej blokady |
| `LIMIT_EXCEEDED` | 409 | np. > 50 blokad, > 20 podzadań, > 60 aktywnych zadań |
| `CONCURRENCY_CONFLICT` | 409 | konflikt ETag po 3 próbach |
| `STORAGE_UNAVAILABLE` | 503 | baza nieosiągalna |
| `INTERNAL_ERROR` | 500 | nieobsłużony wyjątek (bez stack trace) |

## 3. Modele

### `UserStateResponse`
```json
{
  "profile": {
    "id": "profile_dev_0a1b",
    "userId": "dev_0a1b",
    "docType": "profile",
    "email": "test@focuspoints.local",
    "displayName": null,
    "timeZoneId": "Europe/Warsaw",
    "rolloverMode": "DailyReset",
    "currentPoints": 40,
    "weekendBankPoints": 0,
    "allowNegativeBalance": true,
    "blockAllApps": false,
    "allowedAndroidPackages": [],
    "lastDailyResetDate": "2026-11-04",
    "createdAtUtc": "2026-11-01T10:00:00Z"
  },
  "tasks": [],
  "blockedTargets": [],
  "activeUnlocks": [],
  "serverUtcNow": "2026-11-04T18:00:00Z",
  "localDate": "2026-11-04",
  "hasPointDebt": false
}
```

Pola elementów `tasks`, `blockedTargets` i `activeUnlocks` opisuje [`ARCHITECTURE.md`](./ARCHITECTURE.md) (dokumenty `task`, `blockedTarget`, `unlockSession`). `activeUnlocks` zawiera tylko sesje z `expiresAtUtc > serverUtcNow`. Odblokowanie wszystkich celów ma `targetId = "global"`.

### `ActionResponse`
```json
{ "state": { "...": "UserStateResponse" }, "pointsDelta": 20, "message": "Ukończono: Trening" }
```

`pointsDelta` to zmiana salda spowodowana samą akcją użytkownika.

## 4. Endpointy

### `GET /health` (bez autoryzacji)
```json
{
  "status": "ok",
  "storage": "InMemory",
  "storageStatus": "ok",
  "authMode": "LocalDev",
  "aiProvider": "HeuristicLocal",
  "realtimeEnabled": false,
  "serverUtcNow": "2026-11-04T18:00:00Z",
  "version": "1.0.0"
}
```

### `POST /dev/login` (bez autoryzacji, tylko `Auth:Mode = LocalDev`, inaczej `404`)
Żądanie: `{ "email": "test@focuspoints.local", "displayName": null }`

Odpowiedź:
```json
{ "token": "eyJ...", "userId": "dev_0a1b2c3d4e5f6a7b", "email": "test@focuspoints.local", "expiresAtUtc": "2026-12-04T18:00:00Z" }
```

Ten sam e-mail (bez względu na wielkość liter) daje ten sam `userId`. Błędy: `VALIDATION_FAILED`.

### `GET /state`
Odpowiedź: `UserStateResponse`. Wywołuje leniwe rozliczenie dnia.

### `GET /history?days=7`
`days` w zakresie `1..30`, domyślnie 7.
```json
{ "entries": [ { "id": "ledger_1", "userId": "dev_0a1b", "docType": "ledgerEntry", "type": "TaskCompleted", "pointsDelta": 20, "balanceAfter": 20, "weekendBankAfter": 0, "description": "Ukończono: Trening", "relatedId": "task_1", "createdAtUtc": "2026-11-04T18:00:00Z", "localDate": "2026-11-04", "ttl": 2592000 } ] }
```

Typy wpisów: `TaskCompleted`, `SubtaskCompleted`, `ProjectBonus`, `UnlockPurchased`, `DailyPointsExpired`, `WeekendBankDeposit`, `WeekendBankRelease`, `Penalty`. Błędy: `VALIDATION_FAILED`.

### `PUT /settings`
Pola opcjonalne; `null` oznacza brak zmiany.
```json
{ "rolloverMode": "WeekendHalfBank", "timeZoneId": "Europe/Warsaw", "allowNegativeBalance": true, "blockAllApps": true, "allowedAndroidPackages": ["com.android.chrome"] }
```

`blockAllApps` działa tylko na Androidzie: blokuje każdą aplikację z ikoną poza `allowedAndroidPackages` (do 300 pakietów), a dostęp kupuje się dla `targetId = "global"`.

Odpowiedź: `ActionResponse`. Błędy: `INVALID_TIMEZONE`, `VALIDATION_FAILED`, `LIMIT_EXCEEDED`.

### `POST /tasks` → `201`
```json
{
  "title": "Przygotować prezentację",
  "description": null,
  "allocationMode": "TimeBased",
  "pointsReward": null,
  "estimatedMinutes": 30,
  "isRecurringDaily": false,
  "dueDateLocal": "2026-11-05",
  "isPenaltyEnabled": true,
  "penaltyPoints": null,
  "subtasks": null
}
```

| Tryb (bez podzadań) | Wymagane pola | Punkty |
| :--- | :--- | :--- |
| `Manual` | `pointsReward` `1..200` | podane |
| `TimeBased` | `estimatedMinutes` `5..480` | `max(2, round(minuty * 0.66))` |
| `AiEstimated` | – | wycena serwera; wartość od klienta jest ignorowana |

- **Podzadania** (`1..20`, zamieniają zadanie w projekt): `{ "title": "Krok", "pointsReward": 10, "estimatedMinutes": null }`. Dokładnie jedno z pól: `pointsReward` `1..120` albo `estimatedMinutes` `5..182`. Punkty projektu to suma podzadań, a premia `completionBonusPoints` to 25% sumy w górę do liczby parzystej.
- **Tytuł** `1..120` znaków, **opis** do 1000 znaków. `dueDateLocal` tylko dla zadań jednorazowych.
- **Kara:** `penaltyPoints` `1..200`, domyślnie 50% nagrody.

Odpowiedź: `ActionResponse`. Błędy: `VALIDATION_FAILED`, `LIMIT_EXCEEDED`.

### `PATCH /tasks/{id}`
```json
{ "title": "Nowy tytuł", "description": null, "dueDateLocal": null, "clearDueDate": true, "isPenaltyEnabled": false, "penaltyPoints": null }
```

Pola opcjonalne; `null` oznacza brak zmiany. Termin usuwa `clearDueDate: true`. Punktów nie można zmieniać. Odpowiedź: `ActionResponse`. Błędy: `TASK_NOT_FOUND`, `VALIDATION_FAILED`.

### `DELETE /tasks/{id}`
Bez zwrotu punktów i bez kary. Odpowiedź: `ActionResponse`. Błędy: `TASK_NOT_FOUND`.

### `POST /tasks/{id}/complete`
Bez body. Odpowiedź: `ActionResponse` z `pointsDelta > 0`. Błędy: `TASK_NOT_FOUND`, `TASK_ALREADY_COMPLETED`, `PROJECT_HAS_SUBTASKS`.

### `POST /tasks/{taskId}/subtasks/{subtaskId}/complete`
Bez body. Ostatnie podzadanie kończy projekt i dolicza premię. Odpowiedź: `ActionResponse`. Błędy: `TASK_NOT_FOUND`, `SUBTASK_NOT_FOUND`, `SUBTASK_ALREADY_COMPLETED`, `TASK_ALREADY_COMPLETED`.

### `POST /tasks/estimate`
Żądanie: `{ "title": "Przygotować raport kwartalny", "description": null, "splitIntoSubtasks": true }`

Odpowiedź:
```json
{
  "suggestedPoints": 40,
  "estimatedMinutes": 60,
  "difficulty": "Medium",
  "justification": "Zadanie analityczne (~60 min) – wykryto słowa: raport.",
  "suggestedSubtasks": [ { "title": "Przygotowanie", "estimatedMinutes": 15, "pointsReward": 10 } ],
  "provider": "HeuristicLocal"
}
```

`suggestedPoints` jest parzyste, w zakresie `2..120`. `suggestedSubtasks` ma 3–6 pozycji po `5..182` min lub `null`. Podzadania z AI klient wysyła w `POST /tasks` z polem `estimatedMinutes`. Błędy: `VALIDATION_FAILED`.

### `POST /targets` → `201`
```json
{ "name": "YouTube", "androidPackageName": "com.google.android.youtube", "domains": ["youtube.com", "youtu.be"] }
```

Nazwa `1..60` znaków, wymagany pakiet Android lub co najmniej jedna domena, do 20 domen. Domeny są normalizowane (`https://www.YouTube.com/watch?v=1` → `youtube.com`). Odpowiedź: `ActionResponse`. Błędy: `VALIDATION_FAILED`, `LIMIT_EXCEEDED`.

### `PATCH /targets/{id}`
```json
{ "name": null, "androidPackageName": null, "domains": null, "isEnabled": false }
```

Pola opcjonalne; `null` oznacza brak zmiany. Odpowiedź: `ActionResponse`. Błędy: `TARGET_NOT_FOUND`, `VALIDATION_FAILED`.

### `DELETE /targets/{id}`
Usuwa też aktywne sesje odblokowania tego celu. Odpowiedź: `ActionResponse`. Błędy: `TARGET_NOT_FOUND`.

### `POST /unlocks/purchase`
```json
{ "targetId": "global", "minutes": 15 }
```

Koszt to `minutes * 2`, `minutes` w zakresie `1..120`. Zakup dla celu z aktywną sesją przedłuża ją (to samo `id`, `expiresAtUtc` + minuty). Odpowiedź: `ActionResponse` z ujemnym `pointsDelta`. Błędy: `VALIDATION_FAILED`, `TARGET_NOT_FOUND`, `TARGET_DISABLED`, `POINT_DEBT_ACTIVE`, `INSUFFICIENT_POINTS`.

### `POST /negotiate`
Bez body. Lokalnie: `{ "enabled": false, "url": null, "accessToken": null }`. W chmurze: `{ "enabled": true, "url": "https://...", "accessToken": "..." }`. Po połączeniu klient nasłuchuje zdarzenia `stateChanged` i wtedy pobiera `GET /state`.
