# Skill: .NET MAUI Android Blocker & Offline Cache

## Kiedy używać
Używaj podczas pracy w projektach `src/FocusPoints.Mobile` i `src/FocusPoints.Mobile.Core` (ViewModele i serwisy, bez typów MAUI).

## Mechanizm Blokowania na Androidzie
1. **Wykrywanie aktywnej aplikacji:**
   - W `Platforms/Android/Services/` utwórz `AppBlockerAccessibilityService : AccessibilityService`.
   - Nasłuchuj `EventTypes.WindowStateChanged` i odczytuj `e.PackageName?.ToString()`.
   - Ignoruj pakiety systemowe (`com.android.systemui`, ustawienia, instalator pakietów, bieżący launcher, domyślną klawiaturę IME) oraz własny pakiet aplikacji.
2. **Weryfikacja blokady (Lokalny Cache w Pamięci):**
   - `AccessibilityService` sprawdza listę zablokowanych pakietów i aktywnych sesji odblokowania w pamięci RAM (`InMemoryBlockState`), aktualizowanej przez SQLite i API.
   - Jeśli pakiet jest zablokowany i nie ma aktywnej sesji (`EstimatedServerUtcNow >= unlock.ExpiresAtUtc` – nigdy goły `DateTime.UtcNow`, bo użytkownik może przestawić zegar telefonu), przekieruj użytkownika na ekran blokady aplikacji, gdzie widzi swoje punkty i może kupić dostęp (2 pkt = 1 min).
