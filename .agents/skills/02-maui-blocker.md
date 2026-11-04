# Skill: .NET MAUI Android Blocker & Offline Cache

## Kiedy używać
Używaj podczas pracy w projekcie `src/FocusPoints.Mobile`.

## Mechanizm Blokowania na Androidzie
1. **Wykrywanie aktywnej aplikacji:**
   - W `Platforms/Android/Services/` utwórz `AppBlockerAccessibilityService : AccessibilityService`.
   - Nasłuchuj `EventTypes.WindowStateChanged` i odczytuj `e.PackageName?.ToString()`.
   - Ignoruj pakiety systemowe (`com.android.systemui`, bieżący launcher) oraz własny pakiet aplikacji.
2. **Weryfikacja blokady (Lokalny Cache w Pamięci):**
   - `AccessibilityService` sprawdza listę zablokowanych pakietów i aktywnych sesji odblokowania w pamięci RAM (`InMemoryBlockState`), aktualizowanej przez SQLite i API.
   - Jeśli pakiet jest zablokowany i nie ma aktywnej sesji (`DateTime.UtcNow >= unlock.ExpiresAtUtc`), przekieruj użytkownika na ekran blokady aplikacji, gdzie widzi swoje punkty i może kupić dostęp (2 pkt = 1 min).
