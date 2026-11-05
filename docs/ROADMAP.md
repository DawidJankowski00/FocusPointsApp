# Główna Mapa Drogowa Projektu FocusPoints (`ROADMAP.md`)

Projekt **FocusPoints** został podzielony na **3 osobne, bardzo szczegółowe plany wykonawcze**. Każdy plan składa się z małych, atomowych kroków posiadających własne kryteria weryfikacji w czasie działania (runtime verification) oraz testy automatyczne.

---

## 📚 Spis Szczegółowych Planów Wykonawczych

1. **[Plan 1 – Fundament, Wspólna Logika i Backend Serverless (`docs/plans/PLAN-1-BACKEND.md`)](./plans/PLAN-1-BACKEND.md)**
   - **Zakres:** `src/FocusPoints.Shared`, `tests/FocusPoints.Tests`, `src/FocusPoints.Api` (Azure Functions Isolated + Cosmos DB / InMemory + AI Task Estimator) oraz docelowe wdrożenie w chmurze Azure (`infra/`, Entra External ID, SignalR, CI/CD).
2. **[Plan 2 – Rozszerzenie Google Chrome (`docs/plans/PLAN-2-CHROME-EXTENSION.md`)](./plans/PLAN-2-CHROME-EXTENSION.md)**
   - **Zakres:** `src/focus-points-extension` (WXT + Manifest V3 + React + TypeScript + TailwindCSS), silnik blokowania `declarativeNetRequest` + `chrome.alarms`, Popup, pełny Panel (`dashboard.html`), strona blokady `blocked.html` oraz testy jednostkowe (Vitest) i E2E (Playwright).
3. **[Plan 3 – Aplikacja Mobilna Android (`docs/plans/PLAN-3-MOBILE-ANDROID.md`)](./plans/PLAN-3-MOBILE-ANDROID.md)**
   - **Zakres:** `src/FocusPoints.Mobile` (`.NET MAUI` `net10.0-android`), `src/FocusPoints.Mobile.Core` (`net10.0`), lokalny cache `SQLite`, migawka `InMemoryBlockState` (< 1 ms), natywny `AppBlockerAccessibilityService`, ekran przechwytujący `LockOverlayPage`, widoki MVVM oraz automatyczne testy `adb`.

---

## 🔗 Graf Zależności i Kolejność Realizacji

```mermaid
flowchart TD
    P1_0["Plan 1 • Faza 0: Środowisko i szkielet .NET"] --> P1_A["Plan 1 • Faza A: FocusPoints.Shared + Testy xUnit + API-CONTRACT.md"]
    P1_A --> P1_B["Plan 1 • Faza B: FocusPoints.Api (Lokalny Backend + AI Estimator + Smoke Test E2E)"]
    P1_B --> P2_AD["Plan 2 • Fazy 0–D: Rozszerzenie Chrome (MV3 + UI + Playwright E2E)"]
    P1_B --> P3_AE["Plan 3 • Fazy 0–E: Aplikacja Android MAUI (AccessibilityService + MVVM + ADB Test)"]
    P2_AD --> P1_C["Plan 1 • Faza C: Chmura Azure (Bicep + Cosmos Free Tier + Entra ID + SignalR + CI/CD)"]
    P3_AE --> P1_C
    P1_C --> P2_E["Plan 2 • Faza E: Chrome Cloud Sync (SignalR + Entra PKCE + Web Store)"]
    P1_C --> P3_F["Plan 3 • Faza F: Android Cloud Sync (SignalR + MSAL + Release APK/AAB)"]
```

> [!IMPORTANT]
> **Zasada żelaznej kolejności:**
> 1. Zawsze zaczynamy od **Planu 1 (Faza 0 → Faza A → Faza B)**. Dopóki skrypt `scripts/smoke-api.ps1` z kroku `B.12` nie przechodzi w 100% na żywym procesie `func start`, nie rozpoczynamy kodowania klientów.
> 2. Po ukończeniu **Planu 1 – Fazy B**, **Plan 2 (Chrome)** oraz **Plan 3 (Android)** korzystają z zamrożonego kontraktu [`docs/API-CONTRACT.md`](./API-CONTRACT.md) (plik powstaje w kroku `A.3` Planu 1) i mogą być realizowane kolejno lub równolegle.
> 3. Wdrożenie chmurowe (**Plan 1 – Faza C**, **Plan 2 – Faza E**, **Plan 3 – Faza F**) realizujemy po pełnym przetestowaniu całego ekosystemu lokalnie.

---

## ✅ Zbiorczy Status Realizacji Projektu

### 🟦 PLAN 1: Fundament i Backend ([`docs/plans/PLAN-1-BACKEND.md`](./plans/PLAN-1-BACKEND.md))
- [x] **P1-0: Środowisko i szkielet rozwiązania (`0.1` – `0.3`)**
  - Weryfikacja SDK (.NET 10, Azure Functions Core Tools, Node.js), wybór trybu bazy lokalnej (`Cosmos Emulator` vs `InMemory` z zapisem JSON), utworzenie `FocusPoints.sln`, `FocusPoints.Backend.slnf`, `Directory.Build.props`, `Directory.Packages.props`.
- [x] **P1-A: Wspólna logika domenowa `FocusPoints.Shared` (`A.1` – `A.9`)**
  - Stałe biznesowe (`FocusConstants`), modele dokumentów, `FocusJson.Options`, kontrakty i kody błędów, specyfikacja `docs/API-CONTRACT.md`.
  - `PointsCalculator` (3 tryby: `Manual`, `TimeBased` `0.66`, `AiEstimated` parzyste `2..120`, premia projektowa `+25%`, domyślna kara `50%`).
  - `PointsLedgerService`: ukończenie zadań i podzadań, rozliczanie północy (`DailyReset`, `WeekendHalfBank`), kary i Dług Punktowy (`MinPointsBalance = -100`), zakup odblokowania i `BlockEvaluator`. Pokrycie testami xUnit ≥ 90%.
- [x] **P1-B: Lokalny Backend `FocusPoints.Api` (`B.1` – `B.12`)**
  - Host Azure Functions v4 Isolated + `GET /api/health`, scentralizowana obsługa błędów (`ApiError`), autoryzacja Dual-Mode (`LocalDev` + `EntraId`).
  - Repozytoria `InMemoryUserDataRepository` (z trwałym plikiem JSON) oraz `CosmosUserDataRepository` (`PartitionKey(userId)`, `TransactionalBatch`, odporna inicjalizacja bez wywracania hosta).
  - Wszystkie endpointy REST, serwis wyceny AI (`HeuristicLocal` + `OpenAiCompatible` z timeoutem 5 s i fallbackiem) oraz automatyczny test `scripts/smoke-api.ps1`.
- [ ] **P1-C: Infrastruktura Chmurowa Azure (`C.1` – `C.5`)**
  - Szablony Bicep (Cosmos DB Free Tier, Function App, SignalR Free Tier), konfiguracja Microsoft Entra External ID, powiadomienia Azure SignalR i pipeline CI/CD w GitHub Actions.

---

### 🟨 PLAN 2: Rozszerzenie Google Chrome ([`docs/plans/PLAN-2-CHROME-EXTENSION.md`](./plans/PLAN-2-CHROME-EXTENSION.md))
- [ ] **P2-0: Szkielet WXT + Manifest V3 (`0.1` – `0.3`)**
  - Inicjalizacja WXT + React 18 + TypeScript (`strict`), TailwindCSS, ESLint, Vitest (`fakeBrowser`), konfiguracja uprawnień Manifest V3 i stałego klucza `manifest.key`.
- [ ] **P2-A: Warstwa danych i komunikacji (`A.1` – `A.5`)**
  - Typy 1:1 z `docs/API-CONTRACT.md`, klient HTTP z obsługą błędów, sesja `LocalDev`, magazyn stanu z `clockOffsetMs`, podgląd punktów i normalizacja domen.
- [ ] **P2-B: Silnik blokowania w Service Workerze (`B.1` – `B.5`)**
  - Czyste funkcje budowy reguł `declarativeNetRequest`, synchronizacja reguł z `chrome.storage.local`, alarmy wygaśnięcia `chrome.alarms`, przekierowanie otwartych kart i odznaka salda na ikonie rozszerzenia.
- [ ] **P2-C: Interfejs użytkownika – Popup i Panel (`C.1` – `C.7`)**
  - Szybki Popup (saldo, zadania na dziś, szybki zakup minut) oraz pełny Panel w karcie (`dashboard.html`: lista zadań/projektów, formularz tworzenia zadania z 3 trybami i AI, sklep, blokowane strony z presetami, ustawienia i historia).
- [ ] **P2-D: Strona blokady `blocked.html` i testy E2E Playwright (`D.1` – `D.3`)**
  - Strona blokady z natychmiastowym wykupieniem dostępu i przekierowaniem na odblokowaną domenę oraz automatyczne testy E2E w przeglądarce Chromium.
- [ ] **P2-E: Chmura i publikacja (`E.1` – `E.3`)**
  - Synchronizacja realtime przez SignalR (offscreen document), logowanie Entra External ID (PKCE) oraz paczka produkcyjna do Chrome Web Store.

---

### 🟩 PLAN 3: Aplikacja Mobilna Android ([`docs/plans/PLAN-3-MOBILE-ANDROID.md`](./plans/PLAN-3-MOBILE-ANDROID.md))
- [ ] **P3-0: Środowisko Android i szkielet `.NET MAUI` (`0.1` – `0.3`)**
  - Weryfikacja Android SDK / `adb` / AVD, projekty `FocusPoints.Mobile` (`net10.0-android`) i `FocusPoints.Mobile.Core` (`net10.0`, ViewModele i serwisy), uprawnienia w `AndroidManifest.xml` i konfiguracja sieci dev (`10.0.2.2`).
- [ ] **P3-A: Cache SQLite, migawka RAM i klient API (`A.1` – `A.4`)**
  - `InMemoryBlockState` (< 1 ms, `ServerClockOffset`, debounce), `LocalCacheDatabase` (SQLite), `FocusMobileApiClient` oraz `SyncCoordinator`.
- [ ] **P3-B: Natywny bloker `AccessibilityService` i Ekran Blokady (`B.1` – `B.4`)**
  - `AndroidPlatformBlockerService` (biała lista pakietów systemowych, launchera i klawiatury), `AppBlockerAccessibilityService`, przechwytywanie w `MainActivity` (`SingleTop`) oraz modalny `LockOverlayPage` z blokadą przycisku Wstecz i automatycznym uruchomieniem odblokowanej aplikacji.
- [ ] **P3-C: Warstwa MVVM i Widoki główne (`C.1` – `C.7`)**
  - Nawigacja `AppShell`, zakładki: **Ustawienia** (z testem połączenia `/api/health` i statusem blokera), **Zadania i Projekty**, modal **Dodawania Zadania** (3 tryby + AI + podzadania + kara), **Sklep z Czasem**, **Blokady** (wybór zainstalowanych aplikacji + presety) oraz **Historia Punktów**.
- [ ] **P3-D: Odporność offline i restarty systemu (`D.1` – `D.3`)**
  - Samodzielna hydratacja `AccessibilityService` z SQLite po restarcie telefonu, baner ostrzegawczy przy wyłączonych ułatwieniach dostępu, obsługa trybu offline.
- [ ] **P3-E: Testy jednostkowe ViewModeli i automatyzacja `adb` (`E.1` – `E.2`)**
  - Testy xUnit dla ViewModeli i `InMemoryBlockState` oraz skrypt `scripts/test-android-adb.ps1` z listą kontrolną `docs/testing/ANDROID-CHECKLIST.md`.
- [ ] **P3-F: Chmura, MSAL, SignalR i wydanie `.apk`/`.aab` (`F.1` – `F.3`)**
  - Synchronizacja SignalR, logowanie MSAL (Entra External ID) oraz podpisany build produkcyjny Release.
