# Plan 2 – Rozszerzenie Google Chrome (`src/focus-points-extension`)

> **Zależności:** Plan 1 ukończony do kroku **B.12** (działające lokalne API + `docs/API-CONTRACT.md`).
> **Faza E** wymaga dodatkowo kroków Planu 1: **C.2** (Entra ID) i **C.3** (SignalR).
> Plan 2 i Plan 3 mogą być realizowane równolegle (niezależne katalogi).

---

## 0. Wnioski z poprzedniej próby

| Problem | Reguła w tym planie |
| :--- | :--- |
| Rozszerzenie sprawdzano tylko kompilacją TS, nigdy nie zostało załadowane w Chrome | Każda faza kończy się **ręcznym testem w Chrome** (lista kontrolna) + od Fazy D automatycznymi testami E2E (Playwright). |
| Cała logika blokowania w jednym `background.ts` | Logika reguł to **czyste funkcje** w `lib/blocking/` z testami jednostkowymi; `background.ts` tylko podpina zdarzenia. |
| Typy TS pisane „z pamięci” | Typy wyłącznie na podstawie `docs/API-CONTRACT.md`, plus test kontraktowy na prawdziwym API. |
| Formularz tworzenia zadań w małym popupie (zamyka się po kliknięciu poza nim) | Popup = szybki podgląd i zakupy. Pełne zarządzanie w **Panelu** (`dashboard.html`, otwierany w karcie). |
| Losowe ID rozszerzenia przy każdej instalacji | Stały klucz `manifest.key` → stałe ID (potrzebne do CORS i Entra ID). |

---

## 1. Definition of Done (każdy krok)

1. `npm run compile` (`tsc --noEmit`) → 0 błędów.
2. `npm run lint` → 0 błędów.
3. `npm test` (Vitest) → wszystkie testy zielone.
4. `npm run build` → katalog `.output/chrome-mv3` bez ostrzeżeń.
5. Sekcja **„Weryfikacja”** kroku wykonana (zwykle: załaduj `.output/chrome-mv3` jako rozszerzenie rozpakowane i sprawdź opisane zachowanie).
6. Odhaczenie kroku w tabeli statusu → commit `feat(ext): ...` → `git push`.

> [!TIP]
> Przeładowanie podczas pracy: `npm run dev` uruchamia osobny profil Chrome z automatycznym przeładowaniem. Do testów „jak u użytkownika” używaj `npm run build` + `chrome://extensions` → „Załaduj rozpakowane”.

---

## 2. Stos i przypięte wersje

| Element | Wersja / wybór | Uwagi |
| :--- | :--- | :--- |
| Node.js | LTS (`v22+`) | zainstalowany w `%LOCALAPPDATA%\Programs\nodejs` |
| WXT | `0.19.x` – dokładna wersja przypięta w `package.json` (bez `^`) | Manifest V3 |
| React + React DOM | `18.3.x` | `@wxt-dev/module-react` |
| TypeScript | `5.x`, `strict: true`, `noUncheckedIndexedAccess: true` | |
| Tailwind CSS | `3.4.x` + PostCSS + Autoprefixer | sprawdzona integracja z Vite/WXT |
| Testy jednostkowe | Vitest + `wxt/testing` (`WxtVitest`, `fakeBrowser`) | API `chrome.*` symulowane w pamięci |
| Testy E2E | `@playwright/test` (Chromium z załadowanym rozszerzeniem) | |
| Lint/format | ESLint (flat config, `typescript-eslint`, `eslint-plugin-react-hooks`) + Prettier | |
| Realtime | `@microsoft/signalr` (tylko Faza E) | |

**Struktura katalogu docelowego:**
```
src/focus-points-extension/
├─ wxt.config.ts            # manifest, uprawnienia, klucz
├─ .env.example             # WXT_API_BASE_URL=..., WXT_AUTH_MODE=LocalDev
├─ assets/tailwind.css
├─ public/icon/{16,32,48,128}.png
├─ entrypoints/
│  ├─ background.ts         # tylko podpięcie zdarzeń
│  ├─ popup/                # szybki podgląd
│  ├─ dashboard/            # pełny panel (karta przeglądarki)
│  └─ blocked/              # strona blokady
├─ lib/
│  ├─ api/                  # klient HTTP, typy, błędy
│  ├─ auth/                 # sesja, logowanie
│  ├─ state/                # magazyn stanu, zegar serwera, synchronizacja
│  ├─ blocking/             # budowa reguł DNR, alarmy, egzekwowanie w kartach
│  ├─ points/               # podgląd punktów (lustro PointsCalculator)
│  └─ domain/               # normalizacja domen
├─ components/              # wspólne komponenty UI
├─ tests/unit/ , tests/e2e/
└─ scripts/                 # generowanie klucza, pakowanie
```

---

## 3. Tabela statusu kroków

### Faza 0 – Szkielet
- [x] **0.1** Inicjalizacja projektu WXT + React + TypeScript
- [x] **0.2** Tailwind, ESLint, Prettier, Vitest
- [x] **0.3** Manifest, uprawnienia, stałe ID rozszerzenia, ikony

### Faza A – Warstwa danych (`lib/`)
- [x] **A.1** Konfiguracja środowisk i typy kontraktu API
- [x] **A.2** Klient HTTP z obsługą błędów
- [x] **A.3** Sesja i logowanie LocalDev
- [x] **A.4** Magazyn stanu, zegar serwera i synchronizacja
- [x] **A.5** Podgląd punktów i normalizacja domen

### Faza B – Silnik blokowania (`background`)
- [x] **B.1** Budowa reguł `declarativeNetRequest` (czyste funkcje)
- [x] **B.2** Synchronizacja reguł z przeglądarką
- [x] **B.3** Alarmy wygaśnięcia i okresowa synchronizacja
- [x] **B.4** Egzekwowanie blokady w otwartych kartach
- [x] **B.5** Cykl życia Service Workera i odporność

### Faza C – Interfejs
- [x] **C.1** System UI: komponenty bazowe i układ
- [x] **C.2** Popup: logowanie, saldo, zadania na dziś, szybki zakup
- [x] **C.3** Panel: lista zadań i projektów
- [x] **C.4** Panel: formularz tworzenia zadania (3 tryby, AI, podzadania, kara)
- [x] **C.5** Panel: sklep z czasem
- [x] **C.6** Panel: blokowane strony
- [x] **C.7** Panel: ustawienia i historia punktów

### Faza D – Strona blokady i testy E2E
- [x] **D.1** Strona `blocked.html`
- [x] **D.2** Testy E2E (Playwright)
- [x] **D.3** Ręczna lista kontrolna i dokumentacja

### Faza E – Chmura i publikacja
- [ ] **E.1** Synchronizacja czasu rzeczywistego (SignalR) *(czeka na Plan 1, C.3 w chmurze)*
- [ ] **E.2** Logowanie Microsoft Entra External ID *(czeka na Plan 1, C.2)*
- [ ] **E.3** Build produkcyjny i pakiet do Chrome Web Store *(czeka na E.1 i E.2)*

---

## Faza 0 – Szkielet

### Krok 0.1 – Inicjalizacja projektu
```powershell
cd src
npx wxt@0.19 init focus-points-extension --template react --pm npm
cd focus-points-extension
npm install
```
- Przypnij dokładne wersje w `package.json` (usuń `^`), zatwierdź `package-lock.json`.
- Skrypty `package.json`: `dev`, `build`, `zip`, `compile` (`tsc --noEmit`), `lint`, `format`, `test` (`vitest run`), `test:watch`, `e2e` (`playwright test`), `postinstall` (`wxt prepare`).
- `tsconfig.json`: rozszerza `.wxt/tsconfig.json`, `strict`, `noUncheckedIndexedAccess`, alias `@/` → katalog główny rozszerzenia.
- Usuń przykładowe pliki z szablonu (licznik, logo).

**Weryfikacja:** `npm run build` → załaduj `.output/chrome-mv3` w `chrome://extensions` → ikona widoczna, popup otwiera się z napisem „FocusPoints”.
**Commit:** `feat(ext): scaffold wxt react typescript extension`

### Krok 0.2 – Tailwind, ESLint, Prettier, Vitest
- Tailwind 3.4: `tailwind.config.js` (`content: ['./entrypoints/**/*.{html,tsx}', './components/**/*.tsx']`), paleta motywu ciemnego (tło `slate-900`, akcent `indigo-500`, sukces `emerald-500`, dług `rose-500`), `assets/tailwind.css` importowany w każdym entrypoincie.
- ESLint flat config + Prettier (`printWidth: 100`, `singleQuote: true`).
- `vitest.config.ts` z `WxtVitest()`; przykładowy test `tests/unit/sanity.test.ts` używający `fakeBrowser.storage.local`.

**Weryfikacja:** `npm run lint && npm test && npm run build` → zielone; popup ma ciemne tło Tailwind.
**Commit:** `chore(ext): add tailwind, linting and vitest setup`

### Krok 0.3 – Manifest, uprawnienia, stałe ID, ikony
**`wxt.config.ts` → `manifest`:**
```ts
{
  name: 'FocusPoints',
  description: 'Zdobywaj punkty za zadania i wymieniaj je na czas w rozpraszających stronach.',
  permissions: ['storage', 'alarms', 'declarativeNetRequest', 'tabs'],
  host_permissions: ['<all_urls>'],          // wymagane do przekierowań DNR i API
  web_accessible_resources: [{ resources: ['blocked.html'], matches: ['<all_urls>'] }],
  options_ui: { page: 'dashboard.html', open_in_tab: true },
  key: '<publiczny-klucz-base64>',           // stałe ID rozszerzenia
  minimum_chrome_version: '116'
}
```
- **Uzasadnienie uprawnień** (zapisz w `README.md` rozszerzenia – potrzebne do Chrome Web Store): `declarativeNetRequest` – blokowanie domen; `alarms` – wygaszanie odblokowań; `tabs` – przekierowanie otwartych kart po wygaśnięciu; `storage` – sesja i stan offline; `<all_urls>` – przekierowanie dowolnej zablokowanej domeny.
- **Stałe ID:** `scripts/generate-extension-key.mjs` generuje parę RSA 2048 (Node `crypto.generateKeyPairSync`), zapisuje klucz prywatny do `extension-key.pem` (**dopisz do `.gitignore`**), wypisuje publiczny klucz (base64 DER) do wstawienia w `manifest.key` oraz wyliczone ID rozszerzenia (SHA-256 klucza, pierwsze 32 znaki hex zmapowane na `a–p`). Zapisz ID w `README.md`.
- Ikony 16/32/48/128 px w `public/icon/` (prosty znak tarczy z punktem; wersja SVG źródłowa w `assets/`).

**Weryfikacja:** po usunięciu i ponownym załadowaniu rozszerzenia ID w `chrome://extensions` jest identyczne jak zapisane w README; Chrome nie pokazuje ostrzeżeń manifestu.
**Commit:** `feat(ext): configure manifest permissions, stable id and icons`

---

## Faza A – Warstwa danych

### Krok A.1 – Konfiguracja środowisk i typy kontraktu API
**Pliki:** `lib/config.ts`, `lib/api/types.ts`, `.env.example`.

- `.env.example` (commitowany): `WXT_API_BASE_URL=http://localhost:7071/api`, `WXT_AUTH_MODE=LocalDev`. Lokalny `.env.development` – ignorowany przez Git.
- `config.ts`: odczyt `import.meta.env.WXT_API_BASE_URL` z walidacją (brak → czytelny błąd w konsoli), możliwość nadpisania adresu API w Ustawieniach (zapis w `storage.local`, przydatne do testów z innym portem).
- `types.ts`: interfejsy 1:1 z `docs/API-CONTRACT.md` (`UserProfile`, `TaskItem`, `SubTaskItem`, `BlockedTarget`, `UnlockSession`, `LedgerEntry`, `UserStateResponse`, `ActionResponse`, `TaskEstimationResult`, `SuggestedSubTask`, żądania, `ApiError`, `HealthResponse`). Enumy jako unie stringów (`type RolloverMode = 'DailyReset' | 'WeekendHalfBank'`). Daty jako `string` (ISO) – konwersja tylko w warstwie prezentacji.
- Stałe biznesowe w `lib/constants.ts` (lustro `FocusConstants`: `POINTS_PER_MINUTE = 2`, `WORK_TO_REWARD_RATIO = 0.66`, `MIN_POINTS_BALANCE = -100`, pakiety `[5, 15, 30]`, `GLOBAL_TARGET_ID = 'global'`, limity walidacji).

**Testy:** test „strażnik” wartości stałych; test parsowania przykładowych JSON-ów skopiowanych z `API-CONTRACT.md` (`tests/fixtures/*.json`).
**Commit:** `feat(ext): add environment config and api contract types`

### Krok A.2 – Klient HTTP z obsługą błędów
**Pliki:** `lib/api/client.ts`, `lib/api/errors.ts`, `lib/api/endpoints.ts`.

- `request<T>(method, path, body?)`: `fetch` z nagłówkami `Content-Type: application/json` i `Authorization: Bearer <token>`, timeout 10 s (`AbortController`).
- Błędy jako klasa `ApiClientError { kind: 'network' | 'timeout' | 'http'; status?; errorCode?; message }`:
  - brak sieci / odrzucone połączenie → `network` („Brak połączenia z serwerem FocusPoints”),
  - `401` → wyczyszczenie sesji (strony obserwują klucz `fp:session`),
  - pozostałe kody → `errorCode` i `message` z `ApiError`.
- Mapa polskich komunikatów dla kodów (`INSUFFICIENT_POINTS` → „Za mało punktów. Wykonaj zadanie, aby zdobyć więcej.”, `POINT_DEBT_ACTIVE` → „Masz dług punktowy – najpierw odpracuj go zadaniami.” itd.).
- `endpoints.ts`: funkcje dla każdego endpointu (`getState`, `getHistory`, `updateSettings`, `createTask`, `updateTask`, `deleteTask`, `completeTask`, `completeSubtask`, `estimateTask`, `createTarget`, `updateTarget`, `deleteTarget`, `purchaseUnlock`, `devLogin`, `getHealth`, `negotiate`).

**Testy:** `fetch` zastąpiony stubem – sukces, `409` z `ApiError`, `401` (czyści sesję), timeout, błąd sieci.
**Test kontraktowy (opcjonalny, `npm run test:contract`):** przy uruchomionym `func start` wykonuje login → `getState` → `createTask` → `completeTask` na prawdziwym API i sprawdza kształt odpowiedzi.
**Commit:** `feat(ext): add typed api client with error mapping`

### Krok A.3 – Sesja i logowanie LocalDev
**Pliki:** `lib/auth/session.ts`, `lib/auth/localDevLogin.ts`.
- Sesja `{ token, userId, email, expiresAtUtc, mode }` w `storage.local` pod kluczem `fp:session` (przez `storage.defineItem` z WXT).
- `loginLocalDev(email)` → `POST /dev/login` → zapis sesji → natychmiastowe `syncState()`.
- `logout()` → czyści sesję i stan, usuwa wszystkie dynamiczne reguły DNR i alarmy (brak sesji = brak blokowania).
- Wygasły token (`expiresAtUtc < teraz`) traktowany jak brak sesji.

**Testy:** zapis/odczyt sesji w `fakeBrowser`; wylogowanie czyści klucze.
**Commit:** `feat(ext): add session storage and local dev login`

### Krok A.4 – Magazyn stanu, zegar serwera i synchronizacja
**Pliki:** `lib/state/store.ts`, `lib/state/serverClock.ts`, `lib/state/sync.ts`, `lib/state/useFocusState.ts`.

- Klucz `fp:state` w `storage.local`: `{ state: UserStateResponse, fetchedAtMs: number, clockOffsetMs: number }`.
- `serverClock`: `clockOffsetMs = Date.parse(state.serverUtcNow) - Date.now()` w chwili pobrania; `serverNow() = Date.now() + clockOffsetMs`. Wszystkie decyzje o wygaśnięciu używają `serverNow()`.
- `syncState()`: `GET /state` → zapis → zwrot stanu. Błąd sieci → pozostaw poprzedni stan i zapisz `lastSyncError`.
- `applyActionResponse(res)`: zapis `res.state` (każda mutacja zwraca pełny stan – brak osobnego `GET`).
- **Jeden kierunek przepływu:** UI i background nigdy nie przekazują sobie stanu wiadomościami. Każdy zapis do `fp:state` wywołuje `storage.onChanged`, na które reaguje background (przebudowa reguł) i otwarte strony UI.
- `useFocusState()` (hook React): `useSyncExternalStore` na `storage.watch('local:fp:state')`, zwraca `{ state, isStale, lastSyncError, refresh }`; `isStale` = dane starsze niż 2 min.

**Testy:** obliczanie offsetu; `syncState` przy błędzie sieci zachowuje stary stan; `applyActionResponse` nadpisuje stan.
**Commit:** `feat(ext): add state store with server clock offset and sync`

### Krok A.5 – Podgląd punktów i normalizacja domen
**Pliki:** `lib/points/preview.ts`, `lib/domain/normalize.ts`.
- `preview.ts` – lustro `PointsCalculator` **tylko do podglądu w UI** (serwer i tak liczy sam): `timeBasedPoints(min)` = `max(2, Math.round(min * 0.66))`, `completionBonus(sum)`, `defaultPenalty(reward)`, `unlockCost(min)`.
- `normalize.ts`: `normalizeDomain(input)` – trim, małe litery, usunięcie protokołu, ścieżki, portu, `www.`; walidacja hosta; zwraca `null` dla niepoprawnych. `domainMatches(hostname, domain)` – dokładne dopasowanie lub subdomena (`m.youtube.com` pasuje do `youtube.com`, `notyoutube.com` nie).

**Testy:** **ten sam zestaw przypadków co w `PointsCalculatorTests` (Plan 1, A.4)** – gwarancja identycznego podglądu w C# i TS; normalizacja `https://www.YouTube.com/watch?v=1` → `youtube.com`; `domainMatches` dla subdomen i fałszywych dopasowań.
**Commit:** `feat(ext): add points preview and domain normalization helpers`

---

## Faza B – Silnik blokowania

### Krok B.1 – Budowa reguł `declarativeNetRequest` (czyste funkcje)
**Plik:** `lib/blocking/rules.ts`.

- `computeBlockedTargets(state, nowMs)` → włączone cele z co najmniej jedną domeną, bez aktywnej sesji (sesja celu lub `global` z `expiresAtUtc > now`).
- `buildRules(blockedTargets)` → `chrome.declarativeNetRequest.Rule[]`:
  - Stałe ID reguł: mapa `targetId → ruleId` przechowywana w `storage.local` (`fp:ruleIds`), nowe ID przydzielane rosnąco od 1 (ID reguł muszą być liczbami całkowitymi).
  - Jedna reguła na cel:
    ```ts
    {
      id, priority: 1,
      condition: { requestDomains: target.domains, resourceTypes: ['main_frame'] },
      action: { type: 'redirect', redirect: { extensionPath: `/blocked.html?target=${encodeURIComponent(target.id)}` } }
    }
    ```
  - `requestDomains` obejmuje automatycznie subdomeny.
  - Oryginalnego adresu **nie przekazujemy** (wymagałoby to dodatkowego uprawnienia `webNavigation`): strona blokady pokazuje domenę celu i po odblokowaniu przekierowuje na `https://<pierwsza-domena>/` (prosto i niezawodnie).
- `diffRules(current, desired)` → `{ removeRuleIds, addRules }` (minimalna liczba zmian).

**Testy:** brak sesji → reguła istnieje; sesja celu aktywna → brak reguły; sesja `global` → brak reguł; wygasła sesja → reguła wraca; wyłączony cel → brak reguły; cel tylko z pakietem Android (bez domen) → pomijany; stabilność ID między wywołaniami; `diffRules` dla dodania, usunięcia i bez zmian.
**Commit:** `feat(ext): add pure declarativeNetRequest rule builder`

### Krok B.2 – Synchronizacja reguł z przeglądarką
**Pliki:** `lib/blocking/applyRules.ts`, `entrypoints/background.ts` (pierwsza wersja).
- `applyBlockingFromStorage()`: odczyt sesji i stanu → brak sesji: usuń wszystkie reguły; w przeciwnym razie `getDynamicRules()` → `diffRules` → `updateDynamicRules({ removeRuleIds, addRules })`.
- Serializacja wywołań (kolejka obietnic) – dwa szybkie zdarzenia nie mogą równolegle modyfikować reguł.
- `background.ts` – **wszystkie nasłuchy rejestrowane synchronicznie na najwyższym poziomie `defineBackground`** (wymóg MV3):
  - `storage.onChanged` (klucze `fp:state`, `fp:session`) → `applyBlockingFromStorage()`,
  - `runtime.onInstalled`, `runtime.onStartup` → `syncState()` + `applyBlockingFromStorage()`.

**Weryfikacja (ręczna):** zaloguj się (tymczasowo przez konsolę Service Workera: `await loginLocalDev('test@focuspoints.local')`), dodaj przez API cel `example.com` → wejście na `https://example.com` przekierowuje na `blocked.html`; `chrome://extensions` → „Service Worker” → konsola bez błędów.
**Commit:** `feat(ext): sync dynamic blocking rules from stored state`

### Krok B.3 – Alarmy wygaśnięcia i okresowa synchronizacja
**Plik:** `lib/blocking/alarms.ts`.
- Po każdym `applyBlockingFromStorage()`: usuń alarmy `fp:expire:*`, dla każdej aktywnej sesji utwórz `chrome.alarms.create('fp:expire:' + sessionId, { when: expiresAtMs - clockOffsetMs })`.
- Alarm okresowy `fp:sync` co 1 minutę (`periodInMinutes: 1`) → `syncState()` (lokalnie zastępuje realtime; łapie zakupy z telefonu i rollover o północy).
- `alarms.onAlarm` (rejestrowane na najwyższym poziomie):
  - `fp:expire:*` → `applyBlockingFromStorage()` + egzekwowanie w kartach (B.4),
  - `fp:sync` → `syncState()`.
- **Zakaz** `setTimeout`/`setInterval` w Service Workerze (reguła lintera `no-restricted-globals` dla `entrypoints/background.ts` i `lib/blocking/`).

**Testy (`fakeBrowser`):** po zastosowaniu stanu z 2 sesjami istnieją 2 alarmy z poprawnym `when`; po wygaśnięciu alarm zostaje usunięty.
**Weryfikacja:** kup 1 minutę odblokowania `example.com` przez API → strona działa → po ~60 s odświeżenie karty przekierowuje na blokadę.
**Commit:** `feat(ext): schedule unlock expiry alarms and periodic sync`

### Krok B.4 – Egzekwowanie blokady w otwartych kartach
**Plik:** `lib/blocking/enforceTabs.ts`.
- Reguły DNR działają tylko dla nowych nawigacji. Po każdej zmianie, która **dodaje** blokadę (wygaśnięcie sesji, nowy cel, wylogowanie innego urządzenia itp.):
  - `tabs.query({})` → dla kart, których `hostname` pasuje (`domainMatches`) do zablokowanego celu → `tabs.update(tabId, { url: chrome.runtime.getURL('/blocked.html?target=' + id) })`.
- Pomijaj karty `chrome://`, `chrome-extension://` i karty bez URL.

**Testy:** lista kart w `fakeBrowser` → przekierowane tylko pasujące.
**Weryfikacja:** otwórz `example.com` w czasie odblokowania → poczekaj na wygaśnięcie → karta sama przechodzi na stronę blokady.
**Commit:** `feat(ext): redirect already open tabs when a block becomes active`

### Krok B.5 – Cykl życia Service Workera i odporność
- Uśpienie i wybudzenie SW: brak stanu w zmiennych globalnych – wszystko odczytywane ze `storage`.
- Brak sieci: blokowanie działa na ostatnim znanym stanie; wygaśnięcia liczone z offsetem zegara; po powrocie sieci `fp:sync` aktualizuje stan.
- Przesunięcie zegara systemowego: okresowa synchronizacja co 1 min usuwa sesje, które serwer uznał za wygasłe (serwer zwraca tylko aktywne sesje wg własnego zegara).
- Późniejsza zmiana: ikona pokazuje czas do najbliższej blokady, saldo jest w podpowiedzi, a ujemne saldo i `!` zostają jako ostrzeżenia. Pierwotne założenie:
- Ikona akcji: `action.setBadgeText` z saldem (np. `40`, czerwone tło przy długu, `!` gdy brak połączenia > 5 min, puste gdy wylogowano).
- Ochrona przed obejściem przez tryb incognito: domyślnie rozszerzenia nie działają w incognito – Ustawienia (C.7) pokazują instrukcję „Zezwól w trybie incognito” i wykrywają stan przez `extension.isAllowedIncognitoAccess()`.

**Weryfikacja:** `chrome://serviceworker-internals` → „Stop” dla SW rozszerzenia → wejście na zablokowaną domenę nadal przekierowuje; odłącz sieć → blokada działa, badge pokazuje `!`.
**Commit:** `feat(ext): harden service worker lifecycle, offline mode and badge`

---

## Faza C – Interfejs

> Język interfejsu: polski. Wszystkie akcje pokazują stan ładowania (przycisk zablokowany + spinner) i komunikat sukcesu/błędu (toast). Po każdej mutacji UI używa `applyActionResponse` – brak ręcznego „odśwież”.

### Krok C.1 – System UI: komponenty bazowe i układ
**Pliki:** `components/` – `Button`, `Input`, `NumberInput`, `Slider`, `Toggle`, `SegmentedControl`, `Card`, `Badge`, `ProgressBar`, `Toast` (+ `useToast`), `Spinner`, `EmptyState`, `ConfirmDialog`, `PointsBalance` (kolor: indigo dla salda ≥ 0, rose z ikoną 💀 dla długu), `ErrorBanner` (np. brak połączenia z przyciskiem „Spróbuj ponownie”).
- Dostępność: etykiety `aria-label`, obsługa klawiatury, widoczny focus.
- `entrypoints/dashboard/` – układ z bocznym menu: **Zadania**, **Sklep**, **Blokady**, **Ustawienia**, **Historia** (routing przez `location.hash`, bez dodatkowej biblioteki).

**Weryfikacja:** Panel otwiera się z popupu („Otwórz panel”) i z `chrome://extensions` → „Opcje rozszerzenia”; nawigacja między sekcjami działa.
**Commit:** `feat(ext): add ui component kit and dashboard layout`

### Krok C.2 – Popup
**Plik:** `entrypoints/popup/App.tsx` (szerokość 380 px).
- **Niezalogowany:** pole e-mail (LocalDev) + przycisk „Zaloguj”, informacja o adresie API i jego stanie (`GET /health`: zielona/czerwona kropka).
- **Zalogowany:**
  - Saldo (`PointsBalance`), bank weekendowy (gdy tryb `WeekendHalfBank`), komunikat długu („Odpracuj 30 pkt, aby odblokować sklep”).
  - Lista „Na dziś” (maks. 5): zadania cykliczne i jednorazowe z terminem ≤ dziś, przycisk ✓ (ukończ). Dla projektu – pasek postępu i przycisk „Otwórz” (Panel).
  - Szybki zakup: wybór celu (domyślnie „🌐 Wszystkie”) + przyciski 5/15/30 min z kosztem; nieaktywne, gdy brak punktów lub dług.
  - Aktywne odblokowania z odliczaniem (aktualizacja co 1 s **w popupie** – tu `setInterval` jest dozwolony, bo to strona UI, nie SW).
  - Stopka: „Otwórz panel”, ikona stanu synchronizacji, „Wyloguj”.

**Weryfikacja:** pełny przepływ w popupie: logowanie → ukończenie zadania (saldo rośnie) → zakup 5 min (saldo maleje, odliczanie widoczne) → blokada `example.com` zdjęta.
**Commit:** `feat(ext): implement popup with balance, today tasks and quick shop`

### Krok C.3 – Panel: lista zadań i projektów
**Plik:** `entrypoints/dashboard/pages/TasksPage.tsx`.
- Filtry: „Do zrobienia” / „Ukończone” / „Wszystkie”; grupy: Cykliczne, Jednorazowe, Projekty.
- Karta zadania: tytuł, opis (skrócony), punkty, ikona trybu (✍️ Manual / ⏱️ TimeBased / ✨ AI), poziom trudności, termin (czerwony gdy po terminie), oznaczenie kary „💀 -15 pkt”.
- Projekt: rozwijana checklista podzadań, każde z checkboxem i punktami; pasek „2/4 ukończone (+10 pkt premii na końcu)”; po ukończeniu ostatniego – toast z premią.
- Szczegóły AI: rozwijane uzasadnienie `aiJustification`.
- Akcje: ukończ, edytuj (tytuł/opis/termin/kara – bez zmiany punktów), usuń (z `ConfirmDialog`).

**Weryfikacja:** projekt utworzony przez `docs/api.http` wyświetla się, odhaczanie podzadań zmienia saldo i pasek postępu.
**Commit:** `feat(ext): add tasks and projects list to dashboard`

### Krok C.4 – Panel: formularz tworzenia zadania
**Plik:** `entrypoints/dashboard/pages/CreateTaskForm.tsx` (+ `useCreateTaskForm.ts` z logiką i testami).
1. Tytuł (wymagany, licznik 0/120), opis (opcjonalny, 0/1000).
2. Typ: „Jednorazowe” (z opcjonalnym terminem – kalendarz) / „Codzienne”.
3. Tryb punktów (`SegmentedControl`):
   - **Ręcznie:** pole liczbowe `1..200`.
   - **Według czasu:** suwak `5..480` min (krok 5) + podgląd „30 min → 20 pkt → 10 min odblokowania”.
   - **✨ Wyceń z AI:** przycisk wywołuje `POST /tasks/estimate`; wynik: punkty, minuty, trudność, uzasadnienie, dostawca (np. „HeuristicLocal”). Przełącznik „Rozbij na podzadania” – zaproponowane podzadania trafiają do edytowalnej listy (można zmienić tytuły, usunąć, dodać).
4. Podzadania (opcjonalne – zamieniają zadanie w projekt): lista z tytułem i punktami (`1..120`) **lub** minutami (`5..182`), przyciski dodaj/usuń/przesuń; podgląd sumy i premii (`completionBonus`).
5. Kara: przełącznik „Kara za niewykonanie 💀”, domyślna wartość z `defaultPenalty` (edytowalna `1..200`); dla zadania jednorazowego bez terminu – ostrzeżenie „Kara wymaga terminu”.
6. Walidacja po stronie klienta (te same limity co serwer) + wyświetlanie błędów serwera przy polach.
7. „Utwórz” → `POST /tasks` → `applyActionResponse` → reset formularza + toast.

**Testy (`useCreateTaskForm`):** budowanie poprawnego `CreateTaskRequest` dla każdego trybu; podzadania z AI wysyłane z `estimatedMinutes`; walidacja tytułu i limitów; kara domyślna.
**Weryfikacja:** utwórz po jednym zadaniu w każdym trybie + projekt z AI → wszystkie widoczne na liście z poprawnymi punktami (zgodnymi z API).
**Commit:** `feat(ext): add task creation form with three point modes and subtasks`

### Krok C.5 – Panel: sklep z czasem
- Saldo i stan długu; wybór celu (lista włączonych blokad + „🌐 Wszystkie blokady”).
- Pakiety 5/15/30 min + własna liczba minut `1..120` z kosztem `min × 2`.
- Przycisk nieaktywny z wyjaśnieniem (brak punktów / dług / brak celów).
- Lista aktywnych odblokowań z odliczaniem i informacją, że kolejny zakup przedłuża sesję.

**Weryfikacja:** zakup → odblokowanie widoczne w popupie, sklepie i działające w przeglądarce.
**Commit:** `feat(ext): add time shop page`

### Krok C.6 – Panel: blokowane strony
- Lista celów: nazwa, domeny (chipy), pakiet Android (informacyjnie), przełącznik włącz/wyłącz, edycja, usunięcie.
- Szybkie presety: YouTube (`youtube.com`, `youtu.be`), X (`x.com`, `twitter.com`), Facebook, Instagram, TikTok, Reddit – z odpowiadającymi pakietami Android (cel współdzielony z telefonem).
- Formularz: nazwa, domeny (pole z dodawaniem chipów, normalizacja na żywo z `normalizeDomain`, informacja o odrzuconych wpisach), opcjonalny pakiet Android.
- Ostrzeżenie przy wyłączaniu celu: „Wyłączenie blokady nie kosztuje punktów, ale osłabia Twoje postanowienie” (decyzja produktowa – bez dodatkowych barier w MVP).

**Weryfikacja:** dodanie presetu YouTube → `youtube.com` i `m.youtube.com` przekierowują na blokadę w ciągu 1 s.
**Commit:** `feat(ext): add blocked targets management page`

### Krok C.7 – Panel: ustawienia i historia
- **Ustawienia:** tryb wygasania punktów (`DailyReset` / `WeekendHalfBank`) z opisem działania; strefa czasowa (domyślnie `Intl.DateTimeFormat().resolvedOptions().timeZone`, wysyłana automatycznie przy pierwszym logowaniu); „Pozwól na dług punktowy”; adres API (zaawansowane); konto i wylogowanie; status trybu incognito z instrukcją.
- **Historia:** `GET /history?days=7` – lista wpisów (ikona typu, opis, `+20`/`−30`, saldo po operacji, data), filtr typu.

**Weryfikacja:** zmiana trybu na `WeekendHalfBank` widoczna w popupie (bank weekendowy); historia pokazuje wszystkie wykonane wcześniej operacje.
**Commit:** `feat(ext): add settings and points history pages`

---

## Faza D – Strona blokady i testy E2E

### Krok D.1 – Strona `blocked.html`
**Plik:** `entrypoints/blocked/App.tsx`.
- Odczyt `?target=<id>` → nazwa i domeny celu z `fp:state`.
- Duży komunikat „🔒 YouTube jest zablokowany”, saldo, stan długu.
- Przyciski zakupu 5/15/30 min (koszt, nieaktywne gdy brak punktów/dług) → po sukcesie przekierowanie na `https://<pierwsza-domena>/` (reguła zostaje zdjęta przez background przed nawigacją – czekaj na zmianę `getDynamicRules`, maks. 2 s).
- Przycisk „Zdobądź punkty” → otwiera Panel na sekcji Zadania; lista 3 najbliższych zadań z szybkim ukończeniem.
- Niezalogowany / brak celu w stanie → komunikat z przyciskiem logowania.

**Weryfikacja:** pełny przepływ: wejście na zablokowaną stronę → ukończenie zadania na stronie blokady → zakup 5 min → automatyczne przejście na stronę docelową.
**Commit:** `feat(ext): add blocked page with in-place unlock purchase`

### Krok D.2 – Testy E2E (Playwright)
**Pliki:** `playwright.config.ts`, `tests/e2e/fixtures.ts`, `tests/e2e/*.spec.ts`.
- Fixture uruchamia Chromium przez `chromium.launchPersistentContext` z `--disable-extensions-except=<.output/chrome-mv3>` i `--load-extension=...`, odczytuje ID rozszerzenia z Service Workera. `E2E_CHANNEL=chrome` używa zainstalowanego Chrome na tymczasowym profilu i ładuje rozszerzenie przez CDP (markowy Chrome ignoruje `--load-extension`).
- Wymaga uruchomionego API (`func start` z `Storage:Provider=InMemory`); `globalSetup` sprawdza `GET /health` i kończy test czytelnym błędem, jeśli API nie działa.
- Strona docelowa blokady: lokalny serwer testowy (`http://blocked.localtest.me:4321`, `--host-resolver-rules` kieruje `localtest.me` na 127.0.0.1) – testy nie zależą od Internetu.
- Scenariusze:
  1. Logowanie w popupie → saldo 0.
  2. Dodanie celu → wejście na domenę → strona blokady.
  3. Utworzenie i ukończenie zadania w Panelu → saldo rośnie.
  4. Zakup 1 min na stronie blokady → dostęp → po wygaśnięciu (z przyspieszeniem: alarm wywołany ręcznie przez `chrome.alarms` w kontekście SW) ponowna blokada otwartej karty.
  5. Dług punktowy (API nie ma endpointu testowego, więc ujemne saldo wstrzykujemy do `fp:state` w `chrome.storage.local` z kontekstu SW) → przyciski zakupu nieaktywne.
  6. Wylogowanie → brak blokad.

**Weryfikacja:** `npm run build:local && npm run e2e` → wszystkie scenariusze zielone.
**Commit:** `test(ext): add playwright end-to-end tests`

### Krok D.3 – Ręczna lista kontrolna i dokumentacja
**Plik:** `src/focus-points-extension/README.md` + `docs/testing/CHROME-CHECKLIST.md`.
- Instalacja dev (z `.env.development`) i produkcyjna.
- Lista kontrolna (do przejścia przed każdym wydaniem): logowanie, każdy tryb punktów, projekt z premią, kara po północy (symulacja: zmiana strefy czasowej w Ustawieniach), sklep, przedłużenie sesji, blokada subdomen, karty otwarte w trakcie wygaśnięcia, restart przeglądarki, brak sieci, incognito, dwa okna, wylogowanie.
- Znane ograniczenia (np. blokowane są tylko nawigacje `main_frame`, strony w iframe innych witryn nie są blokowane).
- Oznacz fazę „P2-D” w `ROADMAP.md`.

**Commit:** `docs(ext): add extension readme and manual test checklist`

---

## Faza E – Chmura i publikacja

### Krok E.1 – Synchronizacja czasu rzeczywistego (SignalR)
> Wymaga Planu 1, kroku C.3.
- `lib/realtime/signalr.ts`: `POST /negotiate` → gdy `enabled`, `HubConnectionBuilder().withUrl(url, { accessTokenFactory })`, `.withAutomaticReconnect()`, obsługa `stateChanged` → `syncState()`.
- Połączenie utrzymywane w **dokumencie offscreen** (`chrome.offscreen`, powód `WORKERS`) lub otwierane przy wybudzeniu SW – Service Worker MV3 nie utrzymuje WebSocketów długoterminowo. Wybór: offscreen document (uprawnienie `offscreen`), który przekazuje zdarzenie przez `runtime.sendMessage`.
- Alarm `fp:sync` pozostaje jako zabezpieczenie (co 1 min).

**Weryfikacja:** zakup odblokowania na telefonie (Plan 3) zdejmuje blokadę w Chrome w < 5 s.
**Commit:** `feat(ext): add signalr realtime sync via offscreen document`

### Krok E.2 – Logowanie Microsoft Entra External ID
> Wymaga Planu 1, kroku C.2 (rejestracja aplikacji Chrome z redirectem `https://<extension-id>.chromiumapp.org/`).
- Uprawnienie `identity`. Przepływ Authorization Code + **PKCE** przez `chrome.identity.launchWebAuthFlow` (własna implementacja ~100 linii: `code_verifier`, `code_challenge` S256, wymiana kodu na token w endpointcie `/oauth2/v2.0/token`).
- Zakres: `openid profile offline_access api://<api-client-id>/access_as_user`.
- Odświeżanie tokenu `refresh_token` przed wygaśnięciem (alarm `fp:token-refresh`).
- Konfiguracja `WXT_AUTH_MODE=EntraId`, `WXT_ENTRA_AUTHORITY`, `WXT_ENTRA_CLIENT_ID`, `WXT_ENTRA_SCOPE`.
- Popup: przyciski „Zaloguj przez Google / Microsoft / E-mail” (parametr `domain_hint` lub wybór na stronie user flow).

**Weryfikacja:** logowanie w wersji produkcyjnej → ten sam `userId` co na telefonie zalogowanym tym samym kontem → wspólne saldo.
**Commit:** `feat(ext): add entra external id login with pkce`

### Krok E.3 – Build produkcyjny i Chrome Web Store
- `.env.production`: adres API w Azure, tryb `EntraId`.
- `npm run zip` → paczka `.output/focus-points-extension-<wersja>-chrome.zip`.
- Materiały: polityka prywatności (`docs/PRIVACY.md` – jakie dane są przesyłane: e-mail, zadania, nazwy domen; brak historii przeglądania), zrzuty ekranu 1280×800, opis PL/EN, uzasadnienia uprawnień z kroku 0.3.
- Wersjonowanie: `version` w `package.json` = wersja w manifeście; tag Git `ext-v1.0.0`.
- Oznacz fazę „P2-E” w `ROADMAP.md`.

**Commit:** `chore(ext): prepare production build and store listing`
