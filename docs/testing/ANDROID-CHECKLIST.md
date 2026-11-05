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

## Odporność

- [ ] Wyłączona usługa: baner na Zadaniach, Sklepie i Blokadach; kliknięcie otwiera ustawienia; po włączeniu baner znika.
- [ ] Zatrzymane API: pasek offline, zadania widoczne, ukończenie zadania daje czytelny komunikat, blokada działa.
- [ ] Restart telefonu bez API: blokada działa bez otwierania aplikacji.

## Tylko na fizycznym telefonie

- [ ] Klawiatura i launcher producenta nie wywołują ekranu blokady.
- [ ] Oszczędzanie baterii producenta nie wyłącza usługi po kilku godzinach.
- [ ] Czas podpięcia usługi po restarcie telefonu.

## Znane ograniczenia

- **Po restarcie telefonu** blokady zaczynają działać dopiero po podpięciu usługi przez system. Na emulatorze bez GPU, w buildzie Debug, trwało to około 3 minut; na telefonie i w buildzie Release powinno być krócej, ale tego nie zmierzono.
- **Przestawienie zegara telefonu wstecz bez sieci** wydłuża odblokowanie do następnej synchronizacji, bo czas serwera jest szacowany z zegara telefonu. Przestawienie do przodu tylko skraca odblokowanie.
- **Bez sieci usługa nie odświeża stanu sama:** odświeża go otwarta aplikacja, więc zakup na drugim urządzeniu dociera po jej otwarciu (natychmiastowa synchronizacja to Faza F).
- **Google Play:** `AccessibilityService` i `QUERY_ALL_PACKAGES` wymagają deklaracji i uzasadnienia; instalacja własna z pliku `.apk` tego nie wymaga.
- **Automatyzacja:** `uiautomator dump` wstrzymuje usługi dostępności na czas zrzutu i czeka na bezczynne okno, którego nie ma podczas odliczania w Sklepie. Testy powinny odczekać po otwarciu aplikacji, zanim odczytają ekran.
