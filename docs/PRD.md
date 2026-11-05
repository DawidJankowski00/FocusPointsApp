# Product Requirements Document (PRD) – FocusPoints

## 1. Wizja Produktu
Aplikacja pomaga ograniczyć czas spędzany w rozpraszających aplikacjach (X, YouTube, gry, portale społecznościowe) na telefonie i komputerze, uzależniając dostęp do nich od wcześniejszego wykonania zaplanowanych zadań dnia codziennego lub etapów projektu.

## 2. Główne Funkcjonalności
1. **Zarządzanie Zadaniami, Projektami i Alokacją Punktów:**
   - Tworzenie zadań jednorazowych (z opcjonalnym terminem `dueDateLocal`), zadań cyklicznych (codziennych nawyków) oraz **projektów wieloetapowych z podzadaniami (checklistami)**.
   - **3 tryby alokacji punktów (`PointsAllocationMode`):**
     - `Manual`: Ręczne przypisanie nagrody (`1 <= pointsReward <= 200`).
     - `TimeBased`: Wycena na podstawie szacowanego czasu pracy (`5 <= estimatedMinutes <= 480`) ze stałym przelicznikiem `WorkToRewardRatio = 0.66` (np. 30 min pracy = 20 pkt = 10 min odblokowania).
     - `AiEstimated`: Automatyczna wycena przez AI (`POST /api/tasks/estimate`) na podstawie tytułu i opisu – zwraca punkty parzyste (`2..120`), szacowany czas, poziom trudności (`Trivial`, `Easy`, `Medium`, `Hard`, `Epic`), krótkie uzasadnienie (`aiJustification`) oraz opcjonalnie rozbija projekt na 3–6 podzadań.
   - **Projekty i Podzadania (`SubTaskItem`):**
     - Pojedyncze podzadanie jest warte `1..120` pkt lub trwa `5..182` min (182 min = 120 pkt). Dłuższą pracę dzielimy na kilka podzadań.
     - Odhaczenie pojedynczego podzadania natychmiast zasila konto jego punktami (`pointsReward`).
     - Odhaczenie **ostatniego** nieukończonego podzadania automatycznie kończy cały projekt i przyznaje premię `completionBonusPoints` (domyślnie `25%` sumy punktów podzadań zaokrąglone w górę do liczby parzystej).
2. **System Kar i Długu Punktowego (Penalties & Point Debt):**
   - Opcjonalna kara za niewykonanie zadania na czas (`isPenaltyEnabled`, domyślnie `50%` wartości `pointsReward`).
   - Rozliczanie kar przy zmianie doby **po** wyzerowaniu dnia / przeniesieniu połowy punktów do banku weekendowego (ochrona przed ucieczką od kary przez `DailyReset`).
   - Obsługa ujemnego salda (**Point Debt**, domyślnie `allowNegativeBalance = true`) z limitem maksymalnego długu `MinPointsBalance = -100`. Dopóki saldo jest ujemne lub zbyt niskie, użytkownik musi najpierw odpracować dług zadaniami, zanim kupi czas w sklepie.
3. **Sklep z Czasem (Time Shop):**
   - Stały przelicznik: **2 punkty = 1 minuta dostępu**.
   - Możliwość wykupienia pakietów czasu (np. 5 min = 10 pkt, 15 min = 30 pkt, 30 min = 60 pkt) dla wybranej zablokowanej aplikacji/domeny lub globalnie.
4. **Zasady Wygasania Punktów (konfigurowalne w menu):**
   - **Opcja 1: Daily Reset (Domyślna)** – o północy wszystkie niewykorzystane dodatnie punkty przepadają (`currentPoints = 0`), natomiast istniejący dług punktowy oraz nowe kary przechodzą na kolejny dzień.
   - **Opcja 2: Weekend Half-Bank** – od poniedziałku do piątku o północy połowa niewykorzystanych dodatnich punktów (`Math.Floor(currentPoints * 0.5)`) jest odkładana do sejfu weekendowego (`weekendBankPoints`), a reszta się zeruje. W sobotę i niedzielę punkty z sejfu weekendowego są automatycznie dodawane do puli dostępnej do wydania. W niedzielę o północy dodatnie punkty zerują się na nowy tydzień.
5. **Blokowanie i Synchronizacja:**
   - Tryb „Blokuj wszystkie aplikacje” (Android): zablokowana jest każda aplikacja z ikoną poza odznaczonymi przez użytkownika. Telefon, SMS, ustawienia, launcher, klawiatura i FocusPoints działają zawsze. Dostęp kupuje się wtedy dla wszystkich blokad naraz.
   - Ikony zablokowanych aplikacji na ekranie głównym Androida są szare (prototyp: nakładka na launcher producenta, sprawdzona na Xiaomi). Ikony w miniaturze zamkniętego folderu zostają kolorowe.
   - Zablokowana aplikacja na Androidzie lub strona w Chrome wyświetla ekran blokady z aktualnym stanem punktów i przyciskiem szybkiego zakupu minut.
   - Zakup minut na telefonie odblokowuje równocześnie daną usługę w przeglądarce Chrome (np. YouTube).
6. **Logowanie:**
   - Logowanie kontem Google, kontem Microsoft lub standardowym e-mailem i hasłem (poprzez Microsoft Entra External ID, a w trybie deweloperskim przez lokalny emulator autoryzacji).
