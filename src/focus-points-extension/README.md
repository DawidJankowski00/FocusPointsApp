# FocusPoints – rozszerzenie Chrome

Blokuje rozpraszające strony i pozwala kupować dostęp za punkty z zadań. Stos: WXT (Manifest V3), React, TypeScript, Tailwind CSS.

**Stałe ID rozszerzenia:** `hdafoddcnggpnhlbdnldpdnbkigileck`

## Komendy

| Komenda | Działanie |
| :--- | :--- |
| `npm run dev` | osobny profil Chrome z automatycznym przeładowaniem |
| `npm run build` | build produkcyjny do `.output/chrome-mv3` |
| `npm run compile` | sprawdzenie typów |
| `npm run lint` | ESLint |
| `npm test` | testy jednostkowe (Vitest) |
| `npm run e2e` | testy E2E w Chromium (Playwright); wymagają `npm run build` |
| `E2E_CHANNEL=chrome npm run e2e` | te same testy w zainstalowanym Chrome, na tymczasowym profilu |

## Uprawnienia

| Uprawnienie | Po co |
| :--- | :--- |
| `declarativeNetRequest` | blokowanie domen |
| `alarms` | wygaszanie odblokowań |
| `tabs` | przekierowanie otwartych kart po wygaśnięciu odblokowania |
| `storage` | sesja i stan offline |
| `<all_urls>` | przekierowanie dowolnej zablokowanej domeny i wywołania API |

## Klucz rozszerzenia

`scripts/generate-extension-key.mjs` tworzy `extension-key.pem` (ignorowany przez Git, zachowaj kopię) i wypisuje klucz publiczny oraz ID. Klucz publiczny jest w `wxt.config.ts`.
