# Skill: Git & GitHub Workflow

## Zasady
1. Przed każdym commitem uruchom `git status` i upewnij się, że nie dodajesz `local.settings.json`, `.env`, `extension-key.pem`, `bin/`, `obj/` ani `node_modules/`.
2. Stosuj Conventional Commits (`feat(shared): ...`, `feat(api): ...`, `feat(ext): ...`, `feat(mobile): ...`, `test(...): ...`, `chore(...): ...`, `ci: ...`, `docs: ...`).
3. Po zakończeniu każdego kroku z planu w `docs/plans/` i przejściu wszystkich testów/kompilacji:
   - Oznacz krok jako ukończony `[x]` w odpowiednim pliku planu, a po ukończeniu całej fazy także w `docs/ROADMAP.md`.
   - Wykonaj `git add`, `git commit` oraz `git push`.
