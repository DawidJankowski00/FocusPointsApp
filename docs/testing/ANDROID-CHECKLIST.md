# Lista kontrolna aplikacji Android

Do przejścia przed każdym wydaniem, najlepiej na fizycznym telefonie. Przygotowanie: uruchom API (`cd src/FocusPoints.Api; func start`) i wykonaj `powershell -ExecutionPolicy Bypass -File scripts/test-android-adb.ps1`.

Na fizycznym telefonie usługę ułatwień dostępu włączasz ręcznie: Ustawienia, Ułatwienia dostępu, FocusPoints. Android 13+ może wymagać najpierw „Zezwól na ograniczone ustawienia” w informacjach o aplikacji.

## Przepływ podstawowy

- [ ] Ustawienia: „Sprawdź połączenie” pokazuje status `ok`, logowanie działa, strefa czasowa jest wykryta.
- [ ] Zadanie w każdym trybie: Ręcznie, Według czasu (30 min to 20 pkt), Wyceń z AI.
- [ ] Wycena AI z rozbiciem na podzadania, ukończenie projektu, premia dolicza się do salda.
- [ ] Blokady: preset YouTube oraz aplikacja wybrana z listy zainstalowanych.
- [ ] Otwarcie zablokowanej aplikacji pokazuje ekran blokady.
- [ ] Przycisk Wstecz na ekranie blokady nie wraca do zablokowanej aplikacji.
- [ ] Zakup 5 min na ekranie blokady automatycznie uruchamia aplikację.
- [ ] Po wygaśnięciu czasu ponowne wejście do aplikacji znów ją blokuje.
- [ ] Sklep: pakiety, własna liczba minut, odliczanie, „Uruchom aplikację”.
- [ ] Historia pokazuje wszystkie powyższe operacje.

## Tryb „Blokuj wszystkie aplikacje”

- [ ] Włączenie trybu wymaga potwierdzenia, a lista aplikacji pokazuje się z zaznaczonymi polami.
- [ ] Odznaczona aplikacja działa bez punktów, zaznaczona pokazuje ekran blokady z jej nazwą.
- [ ] Launcher, klawiatura, telefon, SMS, ustawienia i FocusPoints nigdy nie są blokowane; przejście na ekran główny nie otwiera FocusPoints.
- [ ] Zakup na ekranie blokady odblokowuje na ten czas wszystkie aplikacje.
- [ ] Budzik: sprawdź, czy dzwoniący alarm nie jest zasłaniany, jeśli aplikacja zegara nie jest odznaczona.

## Szare ikony (prototyp)

- [ ] Na ekranie głównym, w doku i w otwartym folderze zablokowane aplikacje są szare, a wyjątki kolorowe.
- [ ] Stuknięcie szarej ikony otwiera aplikację i ekran blokady; po przesunięciu strony szare ikony wracają na właściwe miejsca.
- [ ] Po zakupie czasu ikony wracają do koloru po powrocie na ekran główny.

## Odporność

- [ ] Wyłączona usługa: baner na Zadaniach, Sklepie i Blokadach; kliknięcie otwiera ustawienia; po włączeniu baner znika.
- [ ] Usługa włączona, ale niepodpięta po zabiciu procesu: baner i Ustawienia mówią, że blokowanie nie działa.
- [ ] Wyjście z aplikacji i powrót przy zamkniętej aktywności (proces żyje): brak crasha, blokada działa.
- [ ] Zatrzymane API: pasek offline, zadania widoczne, ukończenie zadania daje czytelny komunikat, blokada działa.
- [ ] Restart telefonu bez API: blokada działa bez otwierania aplikacji.

## Tylko na fizycznym telefonie

- [ ] Testy blokady wykonuj przy włączonym ekranie: przy wygaszonym Xiaomi działa inaczej i wynik bywa mylący.
- [ ] Baner o baterii otwiera okno zgody, a po jej udzieleniu znika.
- [ ] Tryb „Blokuj wszystkie aplikacje” nie blokuje panelu uprawnień producenta (`com.miui.securitycenter`).
- [ ] Po co najmniej 5 minutach w tle otwarcie zablokowanej aplikacji od razu przenosi na ekran blokady (bez ręcznego przełączania).
- [ ] Klawiatura i launcher producenta nie wywołują ekranu blokady.
- [ ] Oszczędzanie baterii producenta nie wyłącza usługi po kilku godzinach.
- [ ] Xiaomi/HyperOS: Autostart włączony, oszczędzanie baterii „Bez ograniczeń”, karta FocusPoints zablokowana w ostatnich aplikacjach. Decyzje usługi widać w `adb logcat -s FocusPointsBlocker`.
- [ ] Czas podpięcia usługi po restarcie telefonu.

## Znane ograniczenia

- **Szare ikony to nakładka:** pozycje są zmierzone na launcherze Xiaomi, inny launcher lub układ siatki może je przesunąć. Podczas przesuwania strony szare ikony mogą chwilę nie nadążać za oryginałami, miniatury w zamkniętych folderach zostają kolorowe, a aplikacje o tej samej nazwie są pomijane. Po wygaśnięciu czasu na otwartym ekranie głównym ikona szarzeje dopiero przy następnym zdarzeniu launchera.
- **Xiaomi (`GreezeManager`, tryb `LM FZ`) zamraża procesy w tle w chwili otwierania innej aplikacji**, także te z usługą na pierwszym planie, a `isFrozen` Androida tego nie pokazuje. Zdarzenia docierają wtedy dopiero po wyjściu z zablokowanej aplikacji. Pomaga wyłączenie optymalizacji baterii, o które prosi baner. Publikacja w Google Play wymaga uzasadnienia tej zgody i usługi `specialUse`. Stan sprawdzisz przez `adb shell dumpsys greezer`.
- **Xiaomi/HyperOS:** przesunięcie karty w ostatnich aplikacjach zabija proces (`SwipeUpClean`), przycisk czyszczenia także (`OneKeyClean`), a usługa zostaje na liście włączonych, lecz niepodpięta. Aplikacja pokazuje wtedy baner; usługę trzeba wyłączyć i włączyć ręcznie.
- **`am force-stop` usuwa aplikację z listy włączonych usług dostępności.** Na fizycznym telefonie usługę trzeba potem włączyć ręcznie, dlatego skrypt testowy tego nie robi.
- **Instalacja przez `dotnet build -t:Install` bez `EmbedAssembliesIntoApk=true`** (Fast Deployment): system podnosi usługę w trakcie podmiany plików, proces pada z `Bus error`, a usługa potrafi utknąć w stanie `Binding services` na wiele minut. Skrypt testowy osadza assembly w APK.
- **Po restarcie telefonu** blokady zaczynają działać dopiero po podpięciu usługi przez system. Na emulatorze bez GPU, w buildzie Debug, trwało to około 3 minut; na telefonie i w buildzie Release powinno być krócej, ale tego nie zmierzono.
- **Przestawienie zegara telefonu wstecz bez sieci** wydłuża odblokowanie do następnej synchronizacji, bo czas serwera jest szacowany z zegara telefonu. Przestawienie do przodu tylko skraca odblokowanie.
- **Bez sieci usługa nie odświeża stanu sama:** odświeża go otwarta aplikacja, więc zakup na drugim urządzeniu dociera po jej otwarciu (natychmiastowa synchronizacja to Faza F).
- **Google Play:** `AccessibilityService` i `QUERY_ALL_PACKAGES` wymagają deklaracji i uzasadnienia; instalacja własna z pliku `.apk` tego nie wymaga.
- **Automatyzacja:** `uiautomator dump` wstrzymuje usługi dostępności na czas zrzutu i czeka na bezczynne okno, którego nie ma podczas odliczania w Sklepie. Testy powinny odczekać po otwarciu aplikacji, zanim odczytają ekran.
