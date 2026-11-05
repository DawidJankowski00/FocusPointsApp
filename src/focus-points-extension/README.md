# FocusPoints – rozszerzenie Chrome

Blokuje rozpraszające strony i pozwala kupować dostęp za punkty z zadań. Stos: WXT (Manifest V3), React, TypeScript, Tailwind CSS.

**Stałe ID rozszerzenia:** `hdafoddcnggpnhlbdnldpdnbkigileck`

## Instalacja

**Tryb deweloperski:** uruchom API (`cd src/FocusPoints.Api; func start`), a następnie:

```bash
npm install
npm run build:local
```

W `chrome://extensions` włącz „Tryb dewelopera”, wybierz „Załaduj rozpakowane” i wskaż `.output/chrome-mv3`. Domyślny adres API to `http://localhost:7071/api`; inny ustawisz w `.env.development` (wzór w `.env.example`) lub w Ustawieniach Panelu.

**Produkcja:** wymaga kroków Fazy E: wdrożonego API, logowania Entra ID i pliku `.env.production`.

## Komendy

| Komenda | Działanie |
| :--- | :--- |
| `npm run dev` | osobny profil Chrome z automatycznym przeładowaniem |
| `npm run build:local` | build z lokalnym API do `.output/chrome-mv3` |
| `npm run build` | build produkcyjny; wymaga `WXT_API_BASE_URL` |
| `npm run compile` | sprawdzenie typów |
| `npm run lint` | ESLint |
| `npm test` | testy jednostkowe (Vitest) |
| `npm run e2e` | testy E2E w Chromium (Playwright) |
| `E2E_CHANNEL=chrome npm run e2e` | te same testy w zainstalowanym Chrome, na tymczasowym profilu |

Testy E2E wymagają uruchomionego API z `Storage:Provider=InMemory` i wcześniejszego `npm run build:local`. Chromium instaluje `npx playwright install chromium`. Jeśli na Windowsie nie startuje (błąd konfiguracji side-by-side), użyj `E2E_CHANNEL=chrome`.

Lista kontrolna przed wydaniem: [`docs/testing/CHROME-CHECKLIST.md`](../../docs/testing/CHROME-CHECKLIST.md).

## Uprawnienia

| Uprawnienie | Po co |
| :--- | :--- |
| `declarativeNetRequest` | blokowanie domen |
| `alarms` | wygaszanie odblokowań i synchronizacja co minutę |
| `tabs` | przekierowanie otwartych kart po wygaśnięciu odblokowania |
| `storage` | sesja i stan offline |
| `<all_urls>` | przekierowanie dowolnej zablokowanej domeny i wywołania API |

## Klucz rozszerzenia

`scripts/generate-extension-key.mjs` tworzy `extension-key.pem` (ignorowany przez Git, zachowaj kopię) i wypisuje klucz publiczny oraz ID. Klucz publiczny jest w `wxt.config.ts`.

Ikony generuje `scripts/generate-icons.mjs`; wzór jest w `assets/icon.svg`.
