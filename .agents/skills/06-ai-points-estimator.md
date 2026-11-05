# Skill: AI Task Points Estimator & Engineering Rigor

## 1. Architektura Wyceny Zadań przez AI (`ITaskPointsEstimator`)
W projekcie `FocusPoints.Shared` zdefiniuj kontrakt `TaskEstimationRequest(string Title, string? Description = null, bool SplitIntoSubtasks = false)` oraz `TaskEstimationResult(int SuggestedPoints, int EstimatedMinutes, TaskDifficulty Difficulty, string Justification, List<SuggestedSubTask>? SuggestedSubtasks, string Provider)`.

W `FocusPoints.Api` zaimplementuj strategię wyboru silnika AI sterowaną przez `local.settings.json` (`AiEstimator:Provider`):
1. **`Provider == "HeuristicLocal"` (Domyślny na emulatorze / Fallback):**
   - Działa w 100% offline bez kluczy API. Analizuje długość tekstu, słowa kluczowe (np. "nauka", "projekt", "trening", "sprzątanie", "kodowanie", "szybkie") i deterministycznie zwraca punkty (parzyste `2..120`), czas oraz uzasadnienie.
   - Gdy `SplitIntoSubtasks == true`, dzieli zadanie na logiczne etapy (np. Przygotowanie -> Realizacja -> Weryfikacja) i wycenia każde podzadanie osobno.
2. **`Provider == "OpenAiCompatible"` (Gotowy na darmowe Gemini API / Groq / Ollama / Azure OpenAI):**
   - Używa standardowego `HttpClient` z `AiEstimator:Endpoint`, `AiEstimator:ApiKey` oraz `AiEstimator:Model`.
   - Wysyła System Prompt wymuszający odpowiedź wyłącznie jako czysty JSON (`response_format: json_object`) z twardymi widełkami: 2 pkt = 1 min nagrody, zadania proste (5-15 min) = 4-10 pkt, średnie (30-60 min) = 20-40 pkt, trudne/projekty (90-180 min) = 60-120 pkt; a przy `SplitIntoSubtasks == true` zwraca 3-6 dopasowanych kroków w tablicy `subtasks`.
   - Jeśli wywołanie zewnętrznego API zwróci błąd lub przekroczy timeout (5 sekund), automatycznie użyj `HeuristicLocal` jako fallbacku (aplikacja nigdy nie może przestać działać przez błąd AI).

## 2. Standard Jakości Kodu (Definition of Done dla każdego Etapu)
1. **Plan przed kodem:** Zanim rozpoczniesz nowy Etap z `docs/ROADMAP.md`, przedstaw krótki plan techniczny (jakie klasy/pliki utworzysz i jakie przypadki brzegowe obsłużysz).
2. **Walidacja danych:** Żaden model ani endpoint nie przyjmuje ujemnych punktów, pustych tytułów zadań ani czasów odblokowania <= 0.
3. **Testy jednostkowe:** Każda reguła biznesowa w `FocusPoints.Shared` (w tym wszystkie 3 tryby `PointsAllocationMode`: `Manual`, `TimeBased`, `AiEstimated`, projekty z podzadaniami, kary i dług punktowy oraz oba tryby `RolloverMode`) musi mieć pokrycie w testach xUnit w `tests/FocusPoints.Tests`.
