# Skill: Chrome Extension (WXT + Manifest V3 + Blokowanie Stron)

## Kiedy używać
Używaj podczas pracy w katalogu `src/focus-points-extension`.

## Zasady Manifest V3
1. **Brak stałego procesu w tle:** Service Worker (`entrypoints/background.ts`) usypia się po bezczynności. NIE UŻYWAJ `setInterval` ani `setTimeout` do odliczania czasu odblokowania!
2. **Odliczanie czasu odblokowania:**
   - Stan z serwera trafia do `chrome.storage.local` (`fp:state`), a background przebudowuje reguły w reakcji na `storage.onChanged` i ustawia alarm dla każdej aktywnej sesji: `chrome.alarms.create("fp:expire:" + sessionId, { when: expiresAtMs - clockOffsetMs })`.
   - W `chrome.alarms.onAlarm` przywróć regułę blokującą i przekieruj otwarte karty z tą domeną na stronę blokady.
3. **Blokowanie domen:**
   - Używaj `chrome.declarativeNetRequest.updateDynamicRules` z akcją `type: "redirect"` na stronę rozszerzenia `/blocked.html?target=<targetId>`.
