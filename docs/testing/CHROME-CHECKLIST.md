# Lista kontrolna rozszerzenia Chrome

Do przejścia ręcznie przed każdym wydaniem. Przygotowanie: uruchom API (`cd src/FocusPoints.Api; func start`), zbuduj rozszerzenie (`npm run build:local`) i załaduj `.output/chrome-mv3` w `chrome://extensions` przez „Załaduj rozpakowane”.

## Pokryte testami E2E (`npm run e2e`), ale warto zobaczyć na żywo

- [ ] Logowanie w popupie, saldo 0, zielona kropka przy adresie API.
- [ ] Zadanie w każdym trybie punktów (Ręcznie, Według czasu, Wyceń z AI).
- [ ] Projekt z podzadaniami: postęp, premia po ostatnim podzadaniu.
- [ ] Zablokowana domena i jej subdomena przekierowują na stronę blokady.
- [ ] Zakup na stronie blokady przenosi na stronę docelową.
- [ ] Sklep: pakiety, własna liczba minut, przedłużenie trwającej sesji.
- [ ] Karta otwarta w trakcie wygaśnięcia sama przechodzi na stronę blokady.
- [ ] Wylogowanie zdejmuje wszystkie blokady i czyści ikonkę.
- [ ] Ikonka pokazuje czas do najbliższej blokady, bez aktywnego czasu jest pusta (saldo w podpowiedzi), przy długu pokazuje ujemne saldo.
- [ ] Strona z service workerem (np. x.com otwierany wcześniej w tej przeglądarce) też trafia na stronę blokady.

## Tylko ręcznie

- [ ] Ikona rozszerzenia i prawdziwe okienko popupu (testy otwierają je jako kartę).
- [ ] „Opcje rozszerzenia” w `chrome://extensions` otwierają Panel w karcie.
- [ ] Restart przeglądarki: blokady działają od razu, bez otwierania popupu.
- [ ] Brak sieci: blokada działa dalej, po 5 minutach bez aktywnego czasu ikona pokazuje `!`, po powrocie sieci znika.
- [ ] Kara po północy: zadanie cykliczne z karą, zmiana strefy czasowej w Ustawieniach na taką, w której jest już następny dzień, kara naliczona.
- [ ] Incognito: Ustawienia pokazują ostrzeżenie; po włączeniu „Zezwalaj w trybie incognito” blokady działają też tam.
- [ ] Dwa okna przeglądarki: zakup w jednym zdejmuje blokadę w drugim.
- [ ] Zakup na drugim urządzeniu (np. przez `docs/api.http`) widać w rozszerzeniu najpóźniej po minucie.

## Znane ograniczenia

- Reguły DNR nie widzą nawigacji obsłużonych przez service worker strony: takie karty przekierowuje `tabs.onUpdated`, więc strona może mignąć przed blokadą.
- Ikonka pokazuje najbliższe wygaśnięcie spośród wszystkich odblokowań, nie czas strony z bieżącej karty. W opublikowanym rozszerzeniu Chrome budzi alarmy najczęściej co 30 s, więc odliczanie może się spóźnić o tyle.
- Blokowane są tylko nawigacje `main_frame`: zablokowana strona osadzona w ramce `iframe` innej witryny działa dalej.
- Po zakupie strona blokady przechodzi na `https://<pierwsza-domena>/`, a nie na pierwotny adres: jego zachowanie wymagałoby dodatkowego uprawnienia.
- Reguły blokują wybrane domeny także bez połączenia z API, ale nowe zakupy i zadania wymagają serwera.
- Lokalnie synchronizacja działa przez odpytywanie co minutę; natychmiastowa wymaga SignalR (Faza E).
