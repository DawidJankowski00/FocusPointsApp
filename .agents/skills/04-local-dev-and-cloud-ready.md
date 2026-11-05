# Skill: Local Emulator & Cloud-Ready Architecture

## Cel
Kod działa w 100% lokalnie (bez konta Azure) podczas developmentu, ale przełącza się na produkcyjny Azure Cosmos DB i Microsoft Entra External ID wyłącznie przez zmienne środowiskowe.

## Reguły
1. **Auto-Provisioning Cosmos DB:**
   - Jeśli `Cosmos:AutoCreateDatabase == true`, przy starcie API wywołaj `CreateDatabaseIfNotExistsAsync("FocusPointsDb")` oraz `CreateContainerIfNotExistsAsync("UsersData", "/userId")`.
   - Dla `AZURE_FUNCTIONS_ENVIRONMENT == "Development"` skonfiguruj `CosmosClientOptions` z `ConnectionMode.Gateway` i akceptacją lokalnego certyfikatu SSL emulatora (`https://localhost:8081`).
2. **Dual-Mode Auth (`Auth:Mode`):**
   - `LocalDev`: Akceptuje lokalny token JWT z endpointu `POST /api/dev/login` (symulującego logowanie Google/Microsoft/Email) lub nagłówek `X-Dev-UserId`.
   - `EntraId`: Waliduje tokeny JWT wystawione przez Microsoft Entra External ID (`Auth:EntraAuthority` = `https://<tenant>.ciamlogin.com/<tenant-id>/v2.0`, `Auth:EntraAudience` = client ID aplikacji API; `userId` = `entra_<oid>`).
   - W ustawieniach Azure na Linuksie separatorem sekcji jest `__` (`Auth__Mode`), nie `:`.
3. **Adresy API:**
   - Chrome Extension: `.env.development` -> `WXT_API_BASE_URL=http://localhost:7071/api`.
   - Android Emulator (.NET MAUI): w trybie Debug używa `http://10.0.2.2:7071/api`.
