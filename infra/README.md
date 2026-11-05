# Infrastruktura Azure

`main.bicep` tworzy zasoby produkcyjne FocusPoints. Szablon nie został jeszcze wdrożony ani skompilowany przez `az bicep`: sprawdzi go pierwsze `what-if` poniżej.

| Zasób | Plan | Uwagi |
| :--- | :--- | :--- |
| Cosmos DB for NoSQL | Free Tier, 1000 RU/s | tylko jedno takie konto na subskrypcję; logowanie wyłącznie przez Managed Identity |
| Function App | Flex Consumption (Linux, .NET 10 isolated) | Linux Consumption nie obsługuje .NET 10 |
| Azure SignalR | Free, Serverless | 20 połączeń, 20 tys. wiadomości dziennie |
| Storage, Key Vault, Application Insights | standardowe | Key Vault przechowuje klucz LLM |

## Wdrożenie

Najpierw wykonaj rejestrację Entra External ID (krok C.2) i wpisz `entraAuthority` oraz `entraAudience` do `main.parameters.json`. Bez nich API nie wystartuje w trybie `EntraId`.

```powershell
az login
az group create --name rg-focuspoints-prod --location westeurope
az deployment group what-if --resource-group rg-focuspoints-prod --template-file infra/main.bicep --parameters infra/main.parameters.json
az deployment group create --resource-group rg-focuspoints-prod --template-file infra/main.bicep --parameters infra/main.parameters.json
```

Jeśli subskrypcja ma już konto Cosmos DB Free Tier, ustaw `enableCosmosFreeTier` na `false`: konto będzie wtedy płatne.

## Klucz LLM (opcjonalnie)

Przy `aiEstimatorProvider = OpenAiCompatible` zapisz klucz w Key Vault. Nazwy podają wyniki wdrożenia (`keyVaultName`, `aiApiKeySecretName`). Twoje konto potrzebuje roli `Key Vault Secrets Officer`.

```powershell
az keyvault secret set --vault-name <keyVaultName> --name ai-estimator-api-key --value <klucz>
```

## CI/CD

`setup-github-oidc.ps1` tworzy tożsamość GitHub Actions bez przechowywania haseł i wypisuje wartości do ustawień repozytorium. Dopóki ich nie dodasz, `deploy-api.yml` pomija wdrożenie.

```powershell
powershell -ExecutionPolicy Bypass -File infra/setup-github-oidc.ps1
```

Opcjonalny sekret `SMOKE_TEST_TOKEN` (token konta testowego) włącza po wdrożeniu pełny `scripts/smoke-api.ps1`. Bez niego workflow sprawdza tylko `/api/health`.

## Alerty (krok C.5)

Po pierwszym wdrożeniu dodaj w Application Insights alerty: wskaźnik błędów 5xx powyżej 5% w 5 min oraz zużycie RU powyżej 80%.
