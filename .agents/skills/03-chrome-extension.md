# Skill: Chrome Extension (WXT + Manifest V3 + Blokowanie Stron)

## Kiedy używać
Używaj podczas pracy w katalogu `src/focus-points-extension`.

## Zasady Manifest V3
1. **Brak stałego procesu w tle:** Service Worker (`entrypoints/background.ts`) usypia się po bezczynności. NIE UŻYWAJ `setInterval` ani `setTimeout` do odliczania czasu odblokowania!
2. **Odliczanie czasu odblokowania:**
   - Po zakupie odblokowania zapisz `expiresAtUtc` w `chrome.storage.local`, zdejmij regułę blokującą dla domeny i ustaw alarm: `chrome.alarms.create("lock_" + targetId, { when: expiresAtTimestampMs })`.
   - W `chrome.alarms.onAlarm` przywróć regułę blokującą i przeładuj otwarte karty z tą domeną.
3. **Blokowanie domen:**
   - Używaj `chrome.declarativeNetRequest.updateDynamicRules` z akcją `type: "redirect"` na stronę rozszerzenia `/blocked.html?domain=<domena>`.
