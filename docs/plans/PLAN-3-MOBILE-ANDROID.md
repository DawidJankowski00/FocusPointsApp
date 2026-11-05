# Plan 3 – Aplikacja Mobilna Android (`src/FocusPoints.Mobile` – .NET MAUI)

> **Zależności:** Plan 1 ukończony do kroku **B.12** (działające lokalne API + biblioteka `FocusPoints.Shared` + `docs/API-CONTRACT.md`).
> **Faza F (Chmura, MSAL Entra ID, SignalR, wydanie AAB)** wymaga dodatkowo ukończenia Planu 1 **Fazy C** (`C.2`, `C.3`).
> Plan 3 oraz Plan 2 (Chrome) są całkowicie niezależne w kodzie i mogą być realizowane równolegle.

---

## 0. Wnioski z poprzedniej próby (dlaczego ten plan wygląda inaczej)

| Problem z poprzedniej implementacji | Skutek | Reguła obowiązująca w tym planie |
| :--- | :--- | :--- |
| Deklaracje `[ObservableProperty] public partial` z inicjalizatorami w `CommunityToolkit.Mvvm` | 74 błędy kompilacji (`CS9248` / `CS8050`) dopiero na samym końcu budowy wszystkich widoków | Używamy klasycznych pól prywatnych `[ObservableProperty] private T _field = ...;` (100% kompatybilnych z generatorem i inicjalizatorami) oraz kompilujemy projekt po **każdym** kroku. |
| Cała logika ViewModeli w projekcie `net10.0-android` bez testów jednostkowych | Brak możliwości szybkiego przetestowania ViewModeli bez emulatora Androida | ViewModele i serwisy biznesowe trafiają do biblioteki `FocusPoints.Mobile.Core` (`net10.0`, bez typów MAUI) i korzystają z cienkich interfejsów (`IMainThreadDispatcher`, `IPlatformBlockerService`, `INavigationService`), dzięki czemu są testowane w `FocusPoints.Tests` w < 1 s. |
| `AccessibilityService` wywołujący operacje I/O w `OnAccessibilityEvent` | Ryzyko ANR (Application Not Responding) lub opóźnień przy przełączaniu aplikacji | `OnAccessibilityEvent` czyta **wyłącznie** strukturę w pamięci RAM (`InMemoryBlockState`) z czasem wykonania `< 1 ms`. Hydratacja z SQLite odbywa się asynchronicznie w `OnServiceConnected`. |
| Pętla przekierowań lub zablokowanie klawiatury / launchera systemowego | Zablokowanie możliwości korzystania z telefonu | Twarda biała lista pakietów systemowych (`SystemUi`, aktualny launcher, domyślna klawiatura IME, instalator pakietów, własny pakiet `com.focuspoints.mobile`) + debounce `800 ms`. |
| Możliwość cofnięcia ekranu blokady przyciskiem Wstecz (Back) | Obejście blokady bez zakupu minut | `OnBackButtonPressed()` na ekranie blokady nigdy nie wraca do zablokowanej aplikacji – przenosi użytkownika do listy Zadań lub na ekran główny Androida (`PerformGlobalAction(GlobalAction.Home)`). |

---

## 1. Definition of Done (obowiązuje dla KAŻDEGO kroku)

1. `dotnet build src/FocusPoints.Mobile/FocusPoints.Mobile.csproj -f net10.0-android -warnaserror` → **0 ostrzeżeń, 0 błędów**.
2. `dotnet test FocusPoints.sln` → wszystkie testy jednostkowe zielone.
3. Sekcja **„Weryfikacja”** danego kroku wykonana (test jednostkowy oraz – dla kroków UI/Android – uruchomienie na emulatorze lub urządzeniu fizycznym przez `adb`).
4. `git status` nie pokazuje `bin/`, `obj/`, `*.keystore`, `*.jks`, `*.apk`, `*.aab`.
5. Odhaczenie kroku w tabeli statusu → commit `feat(mobile): ...` → `git push`.

---

## 2. Stos technologiczny i przypięte wersje (`Directory.Packages.props`)

| Pakiet / Narzędzie | Wersja / konfiguracja | Uwagi |
| :--- | :--- | :--- |
| Target Framework | `net10.0-android` | `SupportedOSPlatformVersion = 26.0` (Android 8.0+), `TargetSdkVersion = 35` |
| `Microsoft.Maui.Controls` | wersja z workloadu .NET 10 MAUI | |
| `CommunityToolkit.Mvvm` | `8.4.0` | `[ObservableProperty]` na polach prywatnych `_field`, `[RelayCommand]` |
| `sqlite-net-pcl` | `1.11.285` | lokalna baza SQLite offline; sam dostarcza `SQLite 3.53` (`SQLitePCLRaw.bundle_green` 2.1.11 ma lukę CVE-2025-6965) |
| `Microsoft.Extensions.Http` | zgodna z .NET 10 | `IHttpClientFactory` dla klienta API |
| `Microsoft.AspNetCore.SignalR.Client` | `10.0.14` | synchronizacja realtime (Faza F) |
| `Microsoft.Identity.Client` (MSAL) | najnowsza stabilna `4.x` | logowanie Microsoft Entra External ID (Faza F) |
| Android SDK & ADB | `C:\Program Files (x86)\Android\android-sdk` | `adb`, `emulator`, `platform-tools` |

**Docelowa struktura projektów mobilnych:**

> Ścieżki `Services/*` i `ViewModels/*` w krokach tego planu odnoszą się do `src/FocusPoints.Mobile.Core`, a `Views/*`, `Platforms/*` i pliki aplikacji do `src/FocusPoints.Mobile`.

```
src/FocusPoints.Mobile.Core/         # net10.0, bez typów MAUI – testowane w FocusPoints.Tests
├─ FocusPoints.Mobile.Core.csproj
├─ Services/
│  ├─ InMemoryBlockState.cs          # thread-safe snapshot RAM (<1 ms dla AccessibilityService)
│  ├─ LocalCacheDatabase.cs          # SQLite: sesja, stan, kolejka informacji o synchronizacji
│  ├─ FocusMobileApiClient.cs        # klient HTTP wszystkich endpointów z API-CONTRACT.md
│  ├─ SyncCoordinator.cs             # synchronizacja na starcie, przy wznowieniu i co 60 s
│  ├─ IPlatformBlockerService.cs     # interfejs sprawdzania uprawnień, listy aplikacji i uruchamiania pakietów
│  ├─ IMainThreadDispatcher.cs       # abstrakcja MainThread dla testowalności ViewModeli
│  └─ LockOverlayCoordinator.cs      # przekazywanie przechwyconego pakietu do UI
└─ ViewModels/
   ├─ TasksViewModel.cs
   ├─ CreateTaskViewModel.cs
   ├─ ShopViewModel.cs
   ├─ TargetsViewModel.cs
   ├─ SettingsViewModel.cs
   ├─ HistoryViewModel.cs
   └─ LockOverlayViewModel.cs

src/FocusPoints.Mobile/              # net10.0-android
├─ FocusPoints.Mobile.csproj
├─ MauiProgram.cs
├─ App.xaml / App.xaml.cs
├─ AppShell.cs
├─ Views/
│  ├─ TasksPage.cs
│  ├─ CreateTaskModalPage.cs
│  ├─ ShopPage.cs
│  ├─ TargetsPage.cs
│  ├─ SettingsPage.cs
│  ├─ HistoryPage.cs
│  ├─ LockOverlayPage.cs
│  └─ Components/                    # karty zadań, pasek punktów, banery błędów i uprawnień
└─ Platforms/Android/
   ├─ AndroidManifest.xml
   ├─ MainApplication.cs
   ├─ MainActivity.cs
   ├─ Resources/xml/accessibility_service_config.xml
   ├─ Resources/values/{strings.xml,colors.xml,styles.xml}
   └─ Services/
      ├─ AppBlockerAccessibilityService.cs
      └─ AndroidPlatformBlockerService.cs
```

---

## 3. Tabela statusu kroków

### Faza 0 – Środowisko Android i szkielet projektu MAUI
- [x] **0.1** Weryfikacja Android SDK, `adb`, emulatora AVD i tunelu portów
- [x] **0.2** Utworzenie projektu `FocusPoints.Mobile` (`net10.0-android`) i podpięcie do `FocusPoints.sln`
- [x] **0.3** Konfiguracja `AndroidManifest.xml`, uprawnień oraz zasobów bazowych

### Faza A – Lokalny cache SQLite, stan w pamięci RAM i klient API
- [x] **A.1** `InMemoryBlockState` – thread-safe migawka w RAM + `ServerClockOffset` + `BlockEvaluator`
- [x] **A.2** `LocalCacheDatabase` – trwały cache SQLite (sesja, `UserStateResponse`, ustawienia połączenia)
- [x] **A.3** `FocusMobileApiClient` – pełny klient HTTP zgodny z `docs/API-CONTRACT.md`
- [x] **A.4** `SyncCoordinator` – hydratacja przy starcie, odświeżanie przy `OnResume` i timer 60 s

### Faza B – Natywny bloker Androida (`AccessibilityService`)
- [x] **B.1** `IPlatformBlockerService` i `AndroidPlatformBlockerService` (skanowanie aplikacji, biała lista systemowa, sprawdzanie uprawnień)
- [x] **B.2** `AppBlockerAccessibilityService` + `accessibility_service_config.xml` (wykrywanie pakietów, debounce, praca offline)
- [x] **B.3** Przechwytywanie zablokowanej aplikacji: `MainActivity` (`SingleTop`, `OnNewIntent`) + `LockOverlayCoordinator`
- [x] **B.4** Ekran blokady `LockOverlayPage` + `LockOverlayViewModel` (blokada przycisku Wstecz, zakup minut i automatyczny start odblokowanej aplikacji)

### Faza C – Warstwa MVVM i Widoki główne
- [x] **C.1** Nawigacja `AppShell` (4 zakładki + modal blokady), motyw ciemny i komponenty współdzielone
- [x] **C.2** Zakładka **Ustawienia** (`SettingsViewModel` + `SettingsPage`): logowanie LocalDev, status AccessibilityService, tryb rollover, strefa czasowa
- [x] **C.3** Zakładka **Zadania i Projekty – Lista** (`TasksViewModel` + `TasksPage`): saldo, dług punktowy, filtry, odhaczanie zadań i podzadań z paskiem postępu
- [x] **C.4** Modal **Dodawanie Zadania/Projektu** (`CreateTaskViewModel` + `CreateTaskModalPage`): 3 tryby punktacji, „✨ Wyceń z AI”, podzadania i kary
- [x] **C.5** Zakładka **Sklep z Czasem** (`ShopViewModel` + `ShopPage`): pakiety 5/15/30 min, suwak własny, odliczanie na żywo
- [x] **C.6** Zakładka **Blokady** (`TargetsViewModel` + `TargetsPage`): wybór zainstalowanych aplikacji z telefonu, presety, przełączniki
- [x] **C.7** Widok **Historii Punktów** (`HistoryViewModel` + `HistoryPage`)

### Faza D – Odporność, praca offline i przypadki brzegowe Androida
- [x] **D.1** Zachowanie po restarcie telefonu i zabiciu procesu UI przez system
- [x] **D.2** Wykrywanie wyłączenia `AccessibilityService` i baner ostrzegawczy w aplikacji
- [x] **D.3** Obsługa braku sieci, timeoutów i błędów API (czytelne komunikaty po polsku)

### Faza E – Testy jednostkowe ViewModeli i testy na emulatorze (`adb`)
- [x] **E.1** Testy jednostkowe ViewModeli i `InMemoryBlockState` w `FocusPoints.Tests`
- [x] **E.2** Skrypt testowy `scripts/test-android-adb.ps1` i ręczna lista kontrolna `docs/testing/ANDROID-CHECKLIST.md`

### Faza F – Chmura Azure, MSAL Entra ID, SignalR i wydanie produkcyjne
- [ ] **F.1** Synchronizacja czasu rzeczywistego (`SignalR.Client`) *(czeka na Plan 1, C.3 w chmurze)*
- [ ] **F.2** Logowanie Microsoft Entra External ID (`MSAL.NET`) *(czeka na Plan 1, C.2)*
- [ ] **F.3** Konfiguracja Release, podpisywanie pakietu `.apk` / `.aab` i optymalizacja AOT/Trimming *(czeka na adres produkcyjny API)*

---

## Faza 0 – Środowisko Android i szkielet projektu MAUI

### Krok 0.1 – Weryfikacja Android SDK, `adb`, emulatora AVD i tunelu portów
**Cel:** Upewnić się, że zestaw SDK Androida, narzędzie `adb` oraz komunikacja emulatora z lokalnym backendem (`localhost:7071`) działają przed napisaniem kodu MAUI.

**Działania (PowerShell):**
```powershell
dotnet workload list                                               # oczekiwane: maui-android / android
& "C:\Program Files (x86)\Android\android-sdk\platform-tools\adb.exe" version
& "C:\Program Files (x86)\Android\android-sdk\emulator\emulator.exe" -list-avds
```
- **Komunikacja z lokalnym API (`localhost:7071`):**
  1. Na emulatorze Androida adres `10.0.2.2` wskazuje bezpośrednio na `127.0.0.1` hosta Windows (`http://10.0.2.2:7071/api`).
  2. Na fizycznym telefonie podłączonym przez USB (lub dodatkowo na emulatorze) wykonujemy:
     ```powershell
     adb reverse tcp:7071 tcp:7071
     ```
     Dzięki temu zarówno `http://10.0.2.2:7071/api`, jak i `http://localhost:7071/api` działają niezawodnie.

**Weryfikacja:** `adb version` zwraca wersję narzędzia, a `dotnet workload list` potwierdza obecność workloadu `android`.
**Commit:** brak (krok weryfikacyjny).

---

### Krok 0.2 – Utworzenie projektu `FocusPoints.Mobile` (`net10.0-android`) i podpięcie do `FocusPoints.sln`
**Cel:** Czysty projekt `.NET MAUI` skonfigurowany wyłącznie dla platformy Android (`net10.0-android`), korzystający z Central Package Management (`Directory.Packages.props`) i referencjonujący `FocusPoints.Shared`.

**Pliki do utworzenia / modyfikacji:**
- `src/FocusPoints.Mobile/FocusPoints.Mobile.csproj`:
  - `<TargetFramework>net10.0-android</TargetFramework>` – **liczba pojedyncza**. `Directory.Build.props` ustawia `TargetFramework=net10.0`, które ma pierwszeństwo przed `<TargetFrameworks>`, więc wersja w liczbie mnogiej bez `-f` budowałaby projekt jako `net10.0` (np. w `dotnet test FocusPoints.sln`).
  - `<OutputType>Exe</OutputType>`, `<UseMaui>true</UseMaui>`, `<SingleProject>true</SingleProject>`
  - `<ApplicationId>com.focuspoints.mobile</ApplicationId>`
  - `<SupportedOSPlatformVersion>26.0</SupportedOSPlatformVersion>`
  - Referencje do pakietów: `Microsoft.Maui.Controls`, `Microsoft.Extensions.Logging.Debug`.
  - Referencja projektu: `..\FocusPoints.Mobile.Core\FocusPoints.Mobile.Core.csproj`.
- `src/FocusPoints.Mobile.Core/FocusPoints.Mobile.Core.csproj` (`dotnet new classlib`, `net10.0` z `Directory.Build.props`):
  - Referencje do pakietów: `Microsoft.Extensions.Http`, `CommunityToolkit.Mvvm`, `sqlite-net-pcl`.
  - Referencja projektu: `..\FocusPoints.Shared\FocusPoints.Shared.csproj`. **Bez** `UseMaui` i bez typów `Microsoft.Maui.*`.
- W `FocusPoints.Tests` dodaj referencję do `FocusPoints.Mobile.Core`.
- Usunięcie nieużywanych szablonowych katalogów platform `iOS`, `MacCatalyst`, `Windows`, `Tizen` (utrzymujemy wyłącznie `Platforms/Android`).
- Dodanie obu projektów do `FocusPoints.sln` oraz `FocusPoints.Mobile.Core` do `FocusPoints.Backend.slnf`, bo referencjonują go testy (Uwaga: filtr **nie** zawiera `FocusPoints.Mobile`, aby szybkie testy backendu nie kompilowały zasobów Androida; pełne `FocusPoints.sln` buduje wszystko).

**Weryfikacja:**
```powershell
dotnet build src/FocusPoints.Mobile/FocusPoints.Mobile.csproj -f net10.0-android -warnaserror
dotnet test FocusPoints.Backend.slnf   # działa bez workloadu MAUI
```
Kompilacja kończy się wynikiem `0 ostrzeżeń, 0 błędów` i generuje plik `.apk` w `bin/Debug/net10.0-android/`.
**Commit:** `feat(mobile): initialize net10.0-android maui project`

---

### Krok 0.3 – Konfiguracja `AndroidManifest.xml`, uprawnień oraz zasobów bazowych
**Pliki:**
- `Platforms/Android/AndroidManifest.xml`
- `Platforms/Android/Resources/values/strings.xml`
- `Platforms/Android/Resources/values/colors.xml`
- `Platforms/Android/Resources/xml/network_security_config.xml`

**Szczegóły implementacji:**
1. **Uprawnienia w `AndroidManifest.xml`:**
   - `android.permission.INTERNET` oraz `android.permission.ACCESS_NETWORK_STATE`
   - `android.permission.QUERY_ALL_PACKAGES` – wymagane na Androidzie 11+ (API 30+), aby pobrać listę zainstalowanych aplikacji użytkownika w zakładce „Blokady” oraz rozpoznać aktualny pakiet launchera i klawiatury.
   - `android.permission.FOREGROUND_SERVICE` (opcjonalnie pod powiadomienie przypominające o aktywnej sesji odblokowania).
2. **`network_security_config.xml` (tylko dla domen lokalnych w dev):**
   - Jawne zezwolenie na ruch HTTP (`cleartextTrafficPermitted="true"`) **wyłącznie** dla `10.0.2.2`, `localhost` oraz `127.0.0.1` (wymagane do połączenia z lokalnym `func start` na porcie `7071`), przy zachowaniu wymogu HTTPS dla wszystkich domen produkcyjnych.
3. **`strings.xml`:**
   - Nazwa aplikacji `FocusPoints` oraz polski opis usługi ułatwień dostępu (`accessibility_service_description`):
     *„FocusPoints używa usługi ułatwień dostępu wyłącznie do wykrywania otwarcia aplikacji wybranych przez Ciebie do zablokowania (np. YouTube, gry). Aplikacja nie odczytuje zawartości ekranu ani wpisywanych haseł.”*

**Weryfikacja:** `dotnet build src/FocusPoints.Mobile/FocusPoints.Mobile.csproj -f net10.0-android -warnaserror` → 0 błędów.
**Commit:** `feat(mobile): configure android manifest, permissions and network security`

---

## Faza A – Lokalny cache SQLite, stan w pamięci RAM i klient API

### Krok A.1 – `InMemoryBlockState` – thread-safe migawka w RAM + `ServerClockOffset`
**Pliki:** `Services/InMemoryBlockState.cs`, `Services/IMainThreadDispatcher.cs`.

**Szczegóły implementacji:**
- Singleton `InMemoryBlockState` przechowuje niemutowalną referencję (`volatile`) do bieżącej migawki:
  - `UserStateResponse? LatestState`
  - `TimeSpan ServerClockOffset` (`state.ServerUtcNow - DateTime.UtcNow` obliczone w momencie odebrania odpowiedzi z serwera)
  - `DateTime EstimatedServerUtcNow => DateTime.UtcNow + ServerClockOffset`
- Metoda `UpdateFromState(UserStateResponse? state)` – **tylko dla świeżej odpowiedzi serwera**:
  - Atomowo podmienia migawkę, przelicza `ServerClockOffset` i wywołuje zdarzenie `StateChanged`.
- Metoda `RestoreFromCache(UserStateResponse state, TimeSpan serverClockOffset)` – hydratacja z SQLite:
  - Używa **zapisanego** offsetu. Przeliczenie go ze starego `ServerUtcNow` cofnęłoby szacowany zegar o wiek cache, przez co wygasłe odblokowania znów wyglądałyby na aktywne (obejście blokady restartem telefonu).
- Metoda `TryMatchBlockedPackage(string packageName, out BlockedTarget? blockedTarget)`:
  - Działa w oparciu o `BlockEvaluator` z `FocusPoints.Shared` oraz `EstimatedServerUtcNow`.
  - Czas wykonania: **< 1 ms**, zero alokacji I/O, zero blokujących locków – bezpieczna do wywołania w `AppBlockerAccessibilityService.OnAccessibilityEvent`.
- Metoda `ShouldIntercept(string packageName)` – sprawdza i zapisuje czas przechwycenia (debounce `800 ms`), aby nie uruchamiać `Intent` ekranu blokady wielokrotnie podczas jednej animacji otwierania okna.

**Testy (`InMemoryBlockStateTests` w `FocusPoints.Tests`):**
- Pakiet zablokowany bez sesji → `TryMatchBlockedPackage == true`.
- Pakiet z aktywną sesją celową lub globalną (`global`) → `false`.
- Przestawienie zegara lokalnego o +2 godziny do przodu nie oszukuje blokady dzięki `ServerClockOffset`.
- `RestoreFromCache` ze stanem sprzed 5 godzin i zapisanym offsetem: sesja wygasła od 4 godzin pozostaje wygasła → `TryMatchBlockedPackage == true`.
- Debounce `800 ms` blokuje duplikaty dla tego samego pakietu, ale przepuszcza inny pakiet natychmiast.

**Commit:** `feat(mobile): add thread-safe InMemoryBlockState with server clock offset`

---

### Krok A.2 – `LocalCacheDatabase` – trwały cache SQLite
**Plik:** `Services/LocalCacheDatabase.cs`.

**Szczegóły implementacji:**
- Plik bazy: ścieżka przekazywana w konstruktorze (`MauiProgram` podaje `Path.Combine(FileSystem.AppDataDirectory, "focuspoints_cache.db3")`, bo `FileSystem` to typ MAUI niedostępny w `Mobile.Core`), z flagami `ReadWrite | Create | SharedCache`.
- Tabela `CacheEntryEntity(string Key [PrimaryKey], string JsonValue, DateTime UpdatedAtUtc)` przechowująca serializowane przez `FocusJson.Options` obiekty:
  - `auth_session` → `MobileAuthSession(string Token, string UserId, string Email, DateTime ExpiresAtUtc, string AuthMode)`
  - `user_state` → `CachedUserState(UserStateResponse State, TimeSpan ServerClockOffset)`
  - `api_settings` → `MobileApiSettings(string ApiBaseUrl)` (domyślnie `http://10.0.2.2:7071/api` w `DEBUG`, adres produkcyjny w `Release`).
- Metoda `EnsureHydratedAsync()`:
  - Przy starcie aplikacji lub przebudzeniu `AccessibilityService` odczytuje `user_state` z SQLite i zasila `InMemoryBlockState.Current.RestoreFromCache(cached.State, cached.ServerClockOffset)`.
  - Uszkodzony JSON w bazie jest bezpiecznie ignorowany (usuwany wpis) bez rzucania wyjątku na starcie.

**Weryfikacja:** kompilacja bez ostrzeżeń + test zapisu/odczytu serializacji `MobileAuthSession` i `CachedUserState`.
**Commit:** `feat(mobile): add sqlite local cache database for offline state and session`

---

### Krok A.3 – `FocusMobileApiClient` – pełny klient HTTP zgodny z `docs/API-CONTRACT.md`
**Pliki:** `Services/FocusMobileApiClient.cs`, `Services/MobileApiException.cs`.

**Szczegóły implementacji:**
- Korzysta z `HttpClient` (`Timeout = 12 s`) oraz `FocusJson.Options` z `FocusPoints.Shared`.
- Automatycznie dołącza nagłówek `Authorization: Bearer <token>` z `LocalCacheDatabase`.
- Obsługiwane metody (1:1 z `docs/API-CONTRACT.md`):
  - `CheckHealthAsync()` (`GET /api/health`)
  - `LoginLocalDevAsync(email, displayName)` (`POST /api/dev/login`) → zapisuje sesję, pobiera stan i wysyła aktualną strefę czasową urządzenia (`TimeZoneInfo.Local.Id`)
  - `GetStateAsync()` (`GET /api/state`) → zapisuje stan w SQLite i `InMemoryBlockState`
  - `GetHistoryAsync(days)` (`GET /api/history?days=7`)
  - `UpdateSettingsAsync(UpdateSettingsRequest)` (`PUT /api/settings`) → `ApplyActionResponseAsync`
  - `CreateTaskAsync(CreateTaskRequest)`, `UpdateTaskAsync(id, req)`, `DeleteTaskAsync(id)`
  - `CompleteTaskAsync(id)`, `CompleteSubtaskAsync(taskId, subtaskId)`
  - `EstimateTaskAsync(TaskEstimationRequest)` (`POST /api/tasks/estimate`)
  - `CreateTargetAsync(req)`, `UpdateTargetAsync(id, req)`, `DeleteTargetAsync(id)`
  - `PurchaseUnlockAsync(targetId, minutes)` (`POST /api/unlocks/purchase`)
  - `NegotiateRealtimeAsync()` (`POST /api/negotiate`)
- Każda metoda mutująca odbiera `ActionResponse`, natychmiast zapisuje `res.State` do `LocalCacheDatabase` + `InMemoryBlockState` (bez dodatkowego `GET /state`!) i zwraca `ActionResponse`.
- Mapowanie błędów:
  - `HttpRequestException` / `TaskCanceledException` → `MobileApiException("NETWORK_ERROR", "Brak połączenia z serwerem FocusPoints. Sprawdź czy API działa.")`
  - `HTTP 401` → wyczyszczenie sesji i komunikat o konieczności ponownego zalogowania
  - `ApiError` z serwera → `MobileApiException(err.ErrorCode, err.Message)`.

**Testy (`FocusMobileApiClientTests` ze stubem `HttpMessageHandler`):**
- Poprawne przesłanie tokenu Bearer i zapis stanu po `CompleteTaskAsync`.
- Parsowanie `ApiError` przy statusie `409 INSUFFICIENT_POINTS`.
- Obsługa braku sieci (`HttpRequestException` → czytelny komunikat po polsku).

**Commit:** `feat(mobile): implement FocusMobileApiClient for all api contract endpoints`

---

### Krok A.4 – `SyncCoordinator` – hydratacja przy starcie, odświeżanie przy `OnResume` i timer 60 s
**Plik:** `Services/SyncCoordinator.cs`.

**Szczegóły implementacji:**
- Odpowiada za utrzymanie świeżości stanu między serwerem, SQLite a `InMemoryBlockState`:
  1. `InitializeOnStartupAsync()`: wywołuje `cache.EnsureHydratedAsync()` (natychmiast ładuje ostatni stan z SQLite do RAM), a jeśli istnieje ważna sesja – w tle wywołuje `apiClient.GetStateAsync()`.
  2. `OnAppResumedAsync()`: odświeża stan z API po każdym powrocie użytkownika do aplikacji FocusPoints.
  3. Okresowy timer w tle (co 60 sekund, gdy aplikacja jest aktywna) oraz lokalny timer wygaśnięcia sesji (ustawiany na najbliższe `GetNextExpiryUtc` z `BlockEvaluator`), który po minięciu czasu odblokowania natychmiast powiadamia UI o wygaśnięciu sesji.
- Chroni przed nakładaniem się wywołań (`SemaphoreSlim(1, 1)`).

**Weryfikacja:** kompilacja + test jednostkowy potwierdzający, że awaria sieci podczas `InitializeOnStartupAsync` zachowuje stan wczytany z SQLite.
**Commit:** `feat(mobile): add SyncCoordinator for startup hydration and periodic refresh`

---

## Faza B – Natywny bloker Androida (`AccessibilityService`)

> Przed rozpoczęciem tej fazy przeczytaj `.agents/skills/02-maui-blocker.md`.

### Krok B.1 – `IPlatformBlockerService` i `AndroidPlatformBlockerService`
**Pliki:** `Services/IPlatformBlockerService.cs`, `Platforms/Android/Services/AndroidPlatformBlockerService.cs`.

**Szczegóły implementacji:**
- Interfejs `IPlatformBlockerService`:
  - `bool IsAccessibilityServiceEnabled()`
  - `void OpenAccessibilitySettings()`
  - `IReadOnlyList<InstalledAppOption> GetLaunchableApps()`
  - `bool IsSystemOrExemptPackage(string packageName)`
  - `bool TryLaunchPackage(string packageName)`
  - `void NavigateToHomeScreen()`
- Implementacja `AndroidPlatformBlockerService`:
  1. `IsAccessibilityServiceEnabled()`: odczytuje `Settings.Secure.EnabledAccessibilityServices` i sprawdza obecność `com.focuspoints.mobile/com.focuspoints.mobile.AppBlockerAccessibilityService`.
  2. `OpenAccessibilitySettings()`: otwiera `new Intent(Settings.ActionAccessibilitySettings)` z flagą `ActivityFlags.NewTask`.
  3. `GetLaunchableApps()`: pobiera aplikacje z `Intent.ActionMain` + `Intent.CategoryLauncher`, wyklucza własny pakiet i sortuje alfabetycznie po etykiecie (`LoadLabel`).
  4. **Biała lista pakietów systemowych (`IsSystemOrExemptPackage`):**
     - własny pakiet `com.focuspoints.mobile`,
     - `com.android.systemui`, `com.android.settings`, `com.google.android.packageinstaller`, `com.android.permissioncontroller`,
     - **aktualny domyślny launcher** (`ResolveActivity` dla `ActionMain` + `CategoryHome`),
     - **aktualna domyślna klawiatura IME** (`Settings.Secure.DefaultInputMethod`).
     > [!IMPORTANT]
     > Wykluczenie aktualnego launchera i klawiatury IME jest kluczowe: otwarcie klawiatury na ekranie blokady wysyła zdarzenie `WindowStateChanged` z pakietem klawiatury – bez białej listy klawiatura wywoływałaby rekurencyjne zdarzenia.

**Weryfikacja:** `dotnet build src/FocusPoints.Mobile/FocusPoints.Mobile.csproj -f net10.0-android -warnaserror` → 0 błędów.
**Commit:** `feat(mobile): add AndroidPlatformBlockerService with system package whitelist`

---

### Krok B.2 – `AppBlockerAccessibilityService` + `accessibility_service_config.xml`
**Pliki:**
- `Platforms/Android/Resources/xml/accessibility_service_config.xml`
- `Platforms/Android/Services/AppBlockerAccessibilityService.cs`

**Szczegóły implementacji:**
1. **`accessibility_service_config.xml`:**
   ```xml
   <?xml version="1.0" encoding="utf-8"?>
   <accessibility-service xmlns:android="http://schemas.android.com/apk/res/android"
       android:accessibilityEventTypes="typeWindowStateChanged"
       android:accessibilityFeedbackType="feedbackGeneric"
       android:accessibilityFlags="flagDefault"
       android:canRetrieveWindowContent="false"
       android:description="@string/accessibility_service_description"
       android:notificationTimeout="100" />
   ```
   - Późniejsza zmiana: prototyp szarych ikon wymaga `canRetrieveWindowContent="true"`; treść okien czytamy wyłącznie z launchera (`LauncherIconOverlay`). Pierwotne założenie:
   - `canRetrieveWindowContent="false"` – minimalne uprawnienia (nie czytamy zawartości ekranu innych aplikacji, tylko nazwę pakietu aktywnego okna).
2. **`AppBlockerAccessibilityService`:**
   - Atrybut `[Service(Name = "com.focuspoints.mobile.AppBlockerAccessibilityService", Permission = Manifest.Permission.BindAccessibilityService, Exported = true)]` + `[IntentFilter(["android.accessibilityservice.AccessibilityService"])]` + `[MetaData("android.accessibilityservice", Resource = "@xml/accessibility_service_config")]`.
   - `OnServiceConnected()`: jeśli `InMemoryBlockState.Current.LatestState is null` (np. system uruchomił samą usługę w tle po restarcie telefonu), w tle wywołuje `LocalCacheDatabase.EnsureHydratedAsync()`.
   - `OnAccessibilityEvent(AccessibilityEvent? e)`:
     1. Sprawdza `e?.EventType == EventTypes.WindowStateChanged` i odczytuje `pkg = e.PackageName?.ToString()`.
     2. Sprawdza białą listę (`IsSystemOrExemptPackage(pkg)` → `return`).
     3. Sprawdza `InMemoryBlockState.Current.TryMatchBlockedPackage(pkg, out var target)` (czas < 1 ms).
     4. Sprawdza debounce `InMemoryBlockState.Current.ShouldIntercept(pkg)`.
     5. Tworzy `Intent(this, typeof(MainActivity))` z flagami `ActivityFlags.NewTask | ActivityFlags.SingleTop | ActivityFlags.ClearTop` oraz parametrami `blocked_package`, `blocked_target_id`, `blocked_target_name` i wywołuje `StartActivity(intent)`.

**Weryfikacja:** kompilacja pakietu `.apk` i inspekcja wygenerowanego `AndroidManifest.xml` w `obj/Debug/net10.0-android/android/AndroidManifest.xml` (usługa `com.focuspoints.mobile.AppBlockerAccessibilityService` jest poprawnie zarejestrowana).
**Commit:** `feat(mobile): implement AppBlockerAccessibilityService for window state monitoring`

---

### Krok B.3 – Przechwytywanie zablokowanej aplikacji: `MainActivity` + `LockOverlayCoordinator`
**Pliki:** `Platforms/Android/MainActivity.cs`, `Services/LockOverlayCoordinator.cs`.

**Szczegóły implementacji:**
- `MainActivity`:
  - `LaunchMode = LaunchMode.SingleTop` (dzięki czemu uruchomienie z `AccessibilityService`, gdy aplikacja jest już w pamięci, trafia do `OnNewIntent` bez tworzenia drugiej instancji aktywności).
  - W `OnCreate` oraz `OnNewIntent`: odczytuje `blocked_package`, `blocked_target_id`, `blocked_target_name`, czyści te extras z `Intent` (aby obrót ekranu nie wyzwolił ich ponownie) i wywołuje `LockOverlayCoordinator.TriggerIntercept(...)`.
- `LockOverlayCoordinator`:
  - Przechowuje `PendingIntercept` (na wypadek zimnego startu, zanim `AppShell` zostanie załadowany) oraz wywołuje zdarzenie `InterceptTriggered`.

**Weryfikacja:** kompilacja `0 ostrzeżeń, 0 błędów`.
**Commit:** `feat(mobile): wire MainActivity SingleTop intent handling with LockOverlayCoordinator`

---

### Krok B.4 – Ekran blokady `LockOverlayPage` + `LockOverlayViewModel`
**Pliki:** `ViewModels/LockOverlayViewModel.cs`, `Views/LockOverlayPage.cs`.

**Szczegóły implementacji:**
- `LockOverlayViewModel`:
  - Właściwości: `BlockedAppName`, `BlockedPackageName`, `TargetId`, `CurrentPoints`, `HasPointDebt`, `IsBusy`, `ErrorMessage`.
  - Komendy szybkiego zakupu: `Buy5MinutesCommand` (-10 pkt), `Buy15MinutesCommand` (-30 pkt), `Buy30MinutesCommand` (-60 pkt).
  - Po udanym `PurchaseUnlockAsync(TargetId, minutes)`:
    1. Stan w `InMemoryBlockState` jest już zaktualizowany (pakiet jest odblokowany).
    2. Wywołuje zdarzenie `UnlockSucceeded(BlockedPackageName)` → `AppShell` zamyka modal i automatycznie uruchamia odblokowaną aplikację przez `IPlatformBlockerService.TryLaunchPackage(BlockedPackageName)`.
  - Komenda `GoToTasksCommand`: zamyka modal i przełącza `AppShell` na zakładkę **Zadania**.
  - Komenda `GoToHomeScreenCommand`: przenosi użytkownika na pulpit systemu Android.
- `LockOverlayPage`:
  - Pełnoekranowy modal bez paska nawigacji (`Shell.SetNavBarIsVisible(this, false)`).
  - Wyraźny komunikat `🔒 <Nazwa aplikacji> jest zablokowana`, aktualne saldo punktów, ostrzeżenie o Długu Punktowym (gdy `CurrentPoints < 0`), przyciski zakupu (aktywne tylko, gdy `CurrentPoints >= koszt` i `!HasPointDebt`) oraz przycisk „Wróć do Zadań i zdobądź punkty”.
  - `protected override bool OnBackButtonPressed()` → wywołuje `GoToTasksCommand` i zwraca `true` (uniemożliwia powrót przyciskiem Wstecz do zablokowanej aplikacji).

**Testy (`LockOverlayViewModelTests`):**
- Konfiguracja przechwycenia ustawia nazwę i cel oraz odświeża punkty.
- Zakup 5 min przy wystarczającym saldzie wywołuje `UnlockSucceeded(packageName)`.
- Przy długu punktowym lub błędzie API wyświetlany jest komunikat w `ErrorMessage`.

**Commit:** `feat(mobile): add LockOverlayPage and ViewModel with instant app relaunch`

---

## Faza C – Warstwa MVVM i Widoki główne

### Krok C.1 – Nawigacja `AppShell` (4 zakładki + modal blokady), motyw ciemny i komponenty współdzielone
**Pliki:** `AppShell.cs`, `App.xaml.cs`, `Views/Components/UiTheme.cs`.

**Szczegóły implementacji:**
- `UiTheme.cs`: spójna paleta kolorów ciemnego motywu (identyczna z rozszerzeniem Chrome: tło `#0F172A`, karty `#1E293B`, obramowania `#334155`, akcent `#4F46E5`, sukces `#059669`, dług/kara `#E11D48`) oraz fabryki powtarzalnych kontrolek (karty, odznaki punktów, baner błędu, nagłówek salda).
- `AppShell.cs`: `TabBar` z 4 zakładkami:
  1. **Zadania** (`Route="tasks"`)
  2. **Sklep** (`Route="shop"`)
  3. **Blokady** (`Route="targets"`)
  4. **Ustawienia** (`Route="settings"`)
- `AppShell.cs`: nasłuchuje `LockOverlayCoordinator.InterceptTriggered` oraz sprawdza `PendingIntercept` w `Loaded`, prezentując `LockOverlayPage` modalnie (z zabezpieczeniem przed podwójnym `PushModalAsync`).
- `App.xaml.cs`: w `OnStart` uruchamia `SyncCoordinator.InitializeOnStartupAsync()`, a w `OnResume` wywołuje `SyncCoordinator.OnAppResumedAsync()`.

**Weryfikacja:** uruchomienie aplikacji na emulatorze – widoczne 4 zakładki i płynne przełączanie między nimi.
**Commit:** `feat(mobile): configure AppShell tabs, dark theme and modal intercept routing`

---

### Krok C.2 – Zakładka **Ustawienia** (`SettingsViewModel` + `SettingsPage`)
**Pliki:** `ViewModels/SettingsViewModel.cs`, `Views/SettingsPage.cs`.

**Szczegóły implementacji:**
1. **Status blokera Androida (`AccessibilityService`):**
   - Zielona karta „✅ Bloker aplikacji jest AKTYWNY” lub czerwona karta „⚠️ Bloker aplikacji jest WYŁĄCZONY” z przyciskiem **„Otwórz Ustawienia Ułatwień Dostępu”**. Status odświeża się automatycznie przy każdym `OnAppearing()`.
2. **Konto i logowanie (`LocalDev` + podgląd połączenia z API):**
   - Pole adresu API (domyślnie `http://10.0.2.2:7071/api`) z przyciskiem **„Sprawdź połączenie”** (`GET /api/health` → wyświetla zielony status serwera i typ magazynu `InMemory` / `Cosmos`).
   - Pole e-mail + przyciski logowania (`Zaloguj (LocalDev)`), a po zalogowaniu: adres e-mail, `UserId` oraz przycisk **„Wyloguj”**.
3. **Reguły wygasania punktów i Długu Punktowego:**
   - Wybór `RolloverMode`: **Daily Reset** vs **Weekend Half-Bank** (z opisem działania).
   - Przełącznik **„Pozwól na Dług Punktowy (do -100 pkt)”** (`AllowNegativeBalance`).
   - Informacja o wykrytej strefie czasowej telefonu (`TimeZoneInfo.Local.Id`).
4. Przycisk przejścia do **Historii Punktów** (`HistoryPage`).

**Weryfikacja (na emulatorze z uruchomionym `func start`):** kliknięcie „Sprawdź połączenie” pokazuje `Status: ok`, a kliknięcie „Zaloguj” loguje użytkownika i pobiera stan.
**Commit:** `feat(mobile): implement SettingsPage with api health check, login and blocker status`

---

### Krok C.3 – Zakładka **Zadania i Projekty – Lista** (`TasksViewModel` + `TasksPage`)
**Pliki:** `ViewModels/TasksViewModel.cs`, `Views/TasksPage.cs`.

**Szczegóły implementacji:**
- **Nagłówek salda:**
  - Duży licznik punktów (`CurrentPoints pkt`), wskaźnik sejfu weekendowego (`🏦 Bank weekendowy: X pkt` gdy aktywny `WeekendHalfBank`) oraz czerwony baner ostrzegawczy **„💀 Aktywny Dług Punktowy! Odpracuj ujemne punkty zadaniami, aby odblokować sklep.”** gdy `HasPointDebt == true`.
- **Filtry:** `Do zrobienia` / `Ukończone` / `Wszystkie` oraz `RefreshView` (pociągnij, aby odświeżyć).
- **Karty zadań i projektów:**
  - Oznaczenie trybu (`✍️ Ręcznie`, `⏱️ Czasowe`, `✨ AI` + poziom trudności), liczba punktów nagrody, oznaczenie zadania codziennego (`🔁 Codzienne`), termin wykonania oraz odznaka kary (`💀 Kara -X pkt`).
  - Dla **projektu (`IsProject == true`)**: pasek postępu (`2/4 ukończone • +8 pkt premii na końcu`), rozwijana lista podzadań (`SubTaskItem`) z przyciskami odhaczania każdego kroku (`CompleteSubtaskCommand`).
  - Dla zwykłego zadania: przycisk `✓ Ukończ (+X pkt)` (`CompleteTaskCommand`) oraz usunięcie zadania z potwierdzeniem (`DisplayAlert`).
- Przycisk pływający / nagłówkowy **„+ Dodaj zadanie / projekt”** otwierający `CreateTaskModalPage`.

**Weryfikacja:** lista wyświetla zadania z API, odhaczenie zadania lub podzadania natychmiast zwiększa saldo w nagłówku i pokazuje komunikat z przyznanymi punktami.
**Commit:** `feat(mobile): implement TasksPage with project checklists and debt banner`

---

### Krok C.4 – Modal **Dodawanie Zadania/Projektu** (`CreateTaskViewModel` + `CreateTaskModalPage`)
**Pliki:** `ViewModels/CreateTaskViewModel.cs`, `Views/CreateTaskModalPage.cs`.

**Szczegóły implementacji:**
- Wydzielony modalny ekran (zamiast ciasnego formularza wciskanego nad listę zadań) zapewniający wygodną obsługę klawiatury ekranowej na telefonie (`ScrollView`).
- Pola formularza:
  1. **Tytuł** (wymagany, `1..120` znaków) oraz **Opis** (opcjonalny, `≤ 1000` znaków).
  2. **Wybór trybu alokacji punktów (`PointsAllocationMode`):**
     - `Ręcznie`: pole liczbowe `1..200 pkt`.
     - `Według czasu`: suwak `5..240 min` (lub pole do `480 min`) z przelicznikiem na żywo: `30 min pracy → 20 pkt (10 min w sklepie)`.
     - `✨ Wyceń z AI`: przełącznik „Rozbij projekt na podzadania (3–6 kroków)” + przycisk **„✨ Wyceń z AI”** (`POST /api/tasks/estimate`). Wyświetla kartę wyniku AI (trudność, szacowany czas, punkty, uzasadnienie `Justification`) i wypełnia edytowalną checklistę podzadań.
  3. **Edytowalna lista podzadań (opcjonalna):** możliwość ręcznego dodania/usunięcia podzadań (`1..120` pkt lub `5..182` min) oraz podgląd sumy punktów i premii końcowej (`+25%` z `PointsCalculator.CalculateCompletionBonus`).
  4. **Cykliczność i Termin:** przełącznik `🔁 Zadanie codzienne (nawyki)` lub wybór daty `DueDateLocal` (`DatePicker`) dla zadań jednorazowych.
  5. **System kar:** przełącznik `💀 Kara za niewykonanie na czas` z podglądem domyślnej kary (`-50%` punktów nagrody) i możliwością ręcznej korekty (`1..200 pkt`).

**Testy (`CreateTaskViewModelTests`):**
- Przeliczanie podglądu punktów dla `TimeBased` (30 min → 20 pkt) i premii projektowej.
- Wycena AI z opcją `SplitIntoSubtasks = true` zasila listę `DraftSubtasks`.
- Walidacja pustego tytułu i próby zapisu `AiEstimated` bez wcześniejszej wyceny.

**Commit:** `feat(mobile): add CreateTaskModalPage with three allocation modes and AI estimation`

---

### Krok C.5 – Zakładka **Sklep z Czasem** (`ShopViewModel` + `ShopPage`)
**Pliki:** `ViewModels/ShopViewModel.cs`, `Views/ShopPage.cs`.

**Szczegóły implementacji:**
- Nagłówek z aktualnym saldem punktów i przelicznikiem `2 punkty = 1 minuta dostępu`.
- `Picker` wyboru celu odblokowania:
  - `🌐 Wszystkie zablokowane aplikacje i strony` (`targetId = "global"`)
  - wszystkie włączone cele z listy użytkownika (`🔒 YouTube`, `🔒 X (Twitter)` itd.).
- Przyciski szybkich pakietów: **5 min (-10 pkt)**, **15 min (-30 pkt)**, **30 min (-60 pkt)** oraz sekcja własnej liczby minut (`Stepper` / `Entry` `1..120 min` z wyliczonym kosztem).
- Przyciski są automatycznie blokowane, gdy `HasPointDebt` lub `CurrentPoints < koszt`.
- Sekcja **„Aktywne odblokowania”**: lista trwających sesji z odliczaniem czasu do wygaśnięcia (`ExpiresAtUtc - EstimatedServerUtcNow`) odświeżanym co sekundę, gdy zakładka jest widoczna, oraz przyciskiem **„Uruchom aplikację”** obok odblokowanego pakietu Android.

**Weryfikacja:** zakup 5 min w sklepie odejmuje 10 pkt i wyświetla aktywne odliczanie.
**Commit:** `feat(mobile): implement ShopPage with unlock packages and live countdown`

---

### Krok C.6 – Zakładka **Blokady** (`TargetsViewModel` + `TargetsPage`)
**Pliki:** `ViewModels/TargetsViewModel.cs`, `Views/TargetsPage.cs`.

**Szczegóły implementacji:**
- **Szybkie presety jednym kliknięciem:** YouTube (`com.google.android.youtube` + `youtube.com`, `youtu.be`), X / Twitter (`com.twitter.android` + `x.com`, `twitter.com`), Instagram, TikTok, Facebook, Reddit.
  > Dzięki współdzielonemu modelowi `BlockedTarget` dodanie presetu na telefonie od razu blokuje też powiązane domeny w przeglądarce Chrome!
- **Wybór zainstalowanej aplikacji z telefonu:**
  - Lista (`Picker` + wyszukiwarka tekstowa) zasilana przez `IPlatformBlockerService.GetLaunchableApps()`. Wybór aplikacji automatycznie uzupełnia nazwę i `AndroidPackageName`.
  - Opcjonalne pole domen WWW (po przecinku), zwalidowane przez `TargetValidator`.
- **Lista skonfigurowanych blokad:** nazwa, pakiet Android, domeny WWW, przełącznik włącz/wyłącz (`PATCH /api/targets/{id}`) oraz przycisk usunięcia (`DELETE /api/targets/{id}`).

**Weryfikacja:** wybór zainstalowanej aplikacji z listy na emulatorze (np. przeglądarki lub YouTube) i zapisanie jej dodaje cel do listy i natychmiast aktualizuje `InMemoryBlockState`.
**Commit:** `feat(mobile): implement TargetsPage with installed app picker and shared presets`

---

### Krok C.7 – Widok **Historii Punktów** (`HistoryViewModel` + `HistoryPage`)
**Pliki:** `ViewModels/HistoryViewModel.cs`, `Views/HistoryPage.cs`.

**Szczegóły implementacji:**
- Pobiera ostatnie operacje z `GET /api/history?days=7` (`LedgerEntry`).
- Wyświetla chronologiczną listę zdarzeń z czytelnymi ikonami:
  - `✅ Ukończenie zadania / podzadania` (`+X pkt`, zielony)
  - `🏆 Premia za ukończenie projektu` (`+X pkt`, złoty/zielony)
  - `🔓 Zakup odblokowania w sklepie` (`-X pkt`, indygo)
  - `🏦 Przekazanie / uwolnienie z banku weekendowego`
  - `💀 Kara za niewykonane zadanie` (`-X pkt`, czerwony)
  - `🌙 Wygaśnięcie punktów o północy`
- Przy każdym wpisie pokazuje datę lokalną, zmianę punktów oraz saldo po operacji (`BalanceAfter`).

**Weryfikacja:** po wykonaniu zadania i zakupie odblokowania oba wpisy są widoczne na ekranie Historii.
**Commit:** `feat(mobile): add HistoryPage displaying ledger entries`

---

## Faza D – Odporność, praca offline i przypadki brzegowe Androida

### Krok D.1 – Zachowanie po restarcie telefonu i zabiciu procesu UI przez system
**Pliki:** `AppBlockerAccessibilityService.cs` oraz `LocalCacheDatabase.cs`.

**Szczegóły implementacji:**
- Gdy system Android ubije proces UI (`MainActivity`) w celu zwolnienia pamięci lub po restarcie urządzenia, sama usługa `AppBlockerAccessibilityService` zostaje wznowiona przez system.
- W `AppBlockerAccessibilityService.OnServiceConnected()` oraz leniwie przy pierwszym zdarzeniu (jeśli `InMemoryBlockState.Current.LatestState is null`) usługa wywołuje asynchroniczną hydratację z `LocalCacheDatabase` (bez blokowania wątku głównego).
- Dzięki temu blokowanie aplikacji działa natychmiast po restarcie telefonu nawet w trybie samolotowym (offline), używając ostatniego zapisanego w SQLite stanu i `ServerClockOffset`.

**Weryfikacja:** włącz blokadę aplikacji → wymuś zamknięcie aktywności lub zrestartuj emulator → otwórz zablokowaną aplikację bez połączenia z API → ekran blokady nadal się pojawia.
**Commit:** `feat(mobile): ensure accessibility service self-hydrates from sqlite after process restart`

---

### Krok D.2 – Wykrywanie wyłączenia `AccessibilityService` i baner ostrzegawczy w aplikacji
**Pliki:** komponent `StatusBanners.cs` wpinany na górze `TasksPage`, `ShopPage` i `TargetsPage`.

**Szczegóły implementacji:**
- Jeśli użytkownik ma skonfigurowane aktywne blokady z pakietem Android, a `IPlatformBlockerService.IsAccessibilityServiceEnabled() == false`, na górze ekranu wyświetla się wyraźny pomarańczowo-czerwony baner:
  *„⚠️ Usługa blokowania aplikacji na Androidzie jest wyłączona. Kliknij tutaj, aby włączyć FocusPoints w Ułatwieniach dostępu.”*
- Kliknięcie banera bezpośrednio otwiera ustawienia systemowe (`OpenAccessibilitySettings()`).

**Weryfikacja:** wyłącz usługę w ustawieniach Androida → wróć do FocusPoints → baner natychmiast pojawia się na górze ekranu; włącz usługę → baner znika.
**Commit:** `feat(mobile): add persistent warning banner when accessibility service is disabled`

---

### Krok D.3 – Obsługa braku sieci, timeoutów i błędów API
**Szczegóły implementacji:**
- Gdy serwer API jest nieosiągalny, aplikacja wyświetla nienachalny pasek stanu `📡 Tryb offline – wyświetlam ostatni zapisany stan` zamiast wywracać widok.
- Próba wykonania mutacji (ukończenie zadania, zakup odblokowania) w trybie offline wyświetla czytelny komunikat błędu, a przycisk akcji zostaje na ekranie i ponawia operację (zgodnie z regułą Server-Authoritative klient nie nalicza punktów ani odblokowań lokalnie bez potwierdzenia serwera).

**Weryfikacja:** zatrzymaj `func start` → otwórz aplikację → zapisane wcześniej zadania i saldo są widoczne, a blokada na telefonie nadal działa.
**Commit:** `feat(mobile): improve offline state banner and graceful api error recovery`

---

## Faza E – Testy jednostkowe ViewModeli i testy na emulatorze (`adb`)

### Krok E.1 – Testy jednostkowe ViewModeli i `InMemoryBlockState` w `FocusPoints.Tests`
**Pliki w `tests/FocusPoints.Tests/Mobile/`:**
- Testy xUnit w `FocusPoints.Tests` korzystają z referencji do `FocusPoints.Mobile.Core`:
  1. `InMemoryBlockStateTests` – blokowanie pakietu, sesja celowa, sesja globalna, wygaśnięcie wg `ServerClockOffset`, debounce.
  2. `TasksViewModelTests` – ładowanie zadań, ukończenie zadania, ukończenie ostatniego podzadania z premią, wskaźnik długu punktowego.
  3. `CreateTaskViewModelTests` – 3 tryby alokacji, wycena AI, walidacja limitów.
  4. `ShopViewModelTests` – blokada przycisków przy długu i niewystarczającym saldzie, zakup i aktualizacja stanu.
  5. `LockOverlayViewModelTests` – zakup na ekranie blokady i emisja zdarzenia `UnlockSucceeded`.

**Weryfikacja:** `dotnet test FocusPoints.sln` → wszystkie testy przechodzą.
**Commit:** `test(mobile): add unit tests for mobile viewmodels and in-memory block state`

---

### Krok E.2 – Skrypt testowy `scripts/test-android-adb.ps1` i ręczna lista kontrolna `docs/testing/ANDROID-CHECKLIST.md`
**Pliki:** `scripts/test-android-adb.ps1`, `docs/testing/ANDROID-CHECKLIST.md`.

**Co robi `scripts/test-android-adb.ps1`:**
1. Sprawdza połączenie `adb devices`.
2. Konfiguruje `adb reverse tcp:7071 tcp:7071`.
3. Buduje i instaluje `FocusPoints.Mobile` (`dotnet build -t:Install -f net10.0-android`).
4. Włącza usługę `AppBlockerAccessibilityService` przez `adb shell settings put secure enabled_accessibility_services com.focuspoints.mobile/com.focuspoints.mobile.AppBlockerAccessibilityService` + `adb shell settings put secure accessibility_enabled 1` (automatyczne włączenie na emulatorze bez ręcznego klikania w ustawieniach!).
5. Uruchamia aplikację (`adb shell monkey -p com.focuspoints.mobile 1`) i sprawdza w `adb logcat -d`, że nie wystąpił żaden wyjątek (`AndroidRuntime: FATAL EXCEPTION`).

**`docs/testing/ANDROID-CHECKLIST.md`:**
- Kompletny scenariusz weryfikacji krok po kroku na emulatorze / telefonie: logowanie, dodanie zadania w każdym z 3 trybów, wycena AI z rozbiciem na podzadania, ukończenie projektu z premią, dodanie blokady aplikacji (np. YouTube / Chrome), próba otwarcia zablokowanej aplikacji → pojawienie się `LockOverlayPage`, próba cofnięcia przyciskiem Wstecz (nie pozwala wejść do aplikacji), zakup 5 min na ekranie blokady → automatyczne otwarcie odblokowanej aplikacji, wygaśnięcie czasu → ponowna blokada.

**Weryfikacja:** wykonanie `scripts/test-android-adb.ps1` na uruchomionym emulatorze oraz przejście listy kontrolnej. Oznacz w `ROADMAP.md` fazę „P3-E” jako ukończoną.
**Commit:** `test(mobile): add adb automation script and android manual test checklist`

---

## Faza F – Chmura Azure, MSAL Entra ID, SignalR i wydanie produkcyjne

> Realizowana po ukończeniu Planu 1 Fazy C (`C.2` Entra External ID, `C.3` Azure SignalR).

### Krok F.1 – Synchronizacja czasu rzeczywistego (`SignalR.Client`)
**Plik:** `Services/RealtimeSyncService.cs`.
- Po zalogowaniu i przy `OnResume` wywołuje `POST /api/negotiate`.
- Gdy `Enabled == true`, nawiązuje połączenie `HubConnectionBuilder().WithUrl(url, ...).WithAutomaticReconnect().Build()`.
- Po odebraniu zdarzenia `stateChanged` natychmiast wywołuje `SyncCoordinator.RefreshNowAsync()`.
- Dzięki temu zakup odblokowania w rozszerzeniu Chrome w ciągu ~1–2 sekund odblokowuje aplikację na telefonie (i odwrotnie).

**Weryfikacja:** kup odblokowanie w Chrome → na telefonie w zakładce Sklep sesja pojawia się automatycznie bez ręcznego odświeżania.
**Commit:** `feat(mobile): add SignalR realtime state synchronization`

---

### Krok F.2 – Logowanie Microsoft Entra External ID (`MSAL.NET`)
**Pliki:** `Services/EntraAuthService.cs`, `Platforms/Android/MsalActivity.cs`.
- Integracja `Microsoft.Identity.Client` (`PublicClientApplicationBuilder`) z konfiguracją tenanta External ID z Planu 1 (`C.2`).
- `MsalActivity` z `BrowserTabActivity` i filtrem `IntentFilter` dla `msal<client-id>://auth`.
- Obsługa `AcquireTokenInteractive` (logowanie przez Google, Microsoft lub E-mail+Hasło) oraz `AcquireTokenSilent` (automatyczne odświeżanie tokenu z cache MSAL przed wygaśnięciem).
- Przełącznik w konfiguracji budowania: `LocalDev` w `DEBUG` (szybka praca na emulatorze bez konta chmurowego) oraz `EntraId` w `Release`.

**Weryfikacja:** logowanie tym samym kontem w Chrome i na Androidzie daje identyczny `UserId` i wspólne saldo punktów w chmurze Azure.
**Commit:** `feat(mobile): integrate MSAL for Microsoft Entra External ID login`

---

### Krok F.3 – Konfiguracja Release, podpisywanie pakietu `.apk` / `.aab` i optymalizacja AOT/Trimming
**Pliki:** aktualizacja `FocusPoints.Mobile.csproj` dla konfiguracji `Release`, `docs/ANDROID-RELEASE.md`.
- Weryfikacja działania `FocusJsonContext` (source generator JSON z Planu 1 A.2) przy włączonym linkerze (`AndroidLinkMode=SdkOnly`).
- Instrukcja generowania klucza podpisu (`keytool -genkeypair`, plik `.keystore` poza repozytorium, przekazywany przez zmienne środowiskowe w CI/CD).
- Budowanie podpisanego pakietu `dotnet publish -f net10.0-android -c Release -p:AndroidPackageFormat=apk` (do bezpośredniej instalacji na telefonie) oraz `aab` (do Google Play).
- Oznacz w `ROADMAP.md` fazę „P3-F” jako ukończoną.

**Commit:** `chore(mobile): configure release build, trimming safety and signing docs`
