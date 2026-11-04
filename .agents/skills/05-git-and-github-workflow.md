# Skill: Git & GitHub Workflow

## Zasady
1. Przed każdym commitem uruchom `git status` i upewnij się, że nie dodajesz `local.settings.json`, `.env`, `bin/`, `obj/` ani `node_modules/`.
2. Stosuj Conventional Commits (`feat(shared): ...`, `feat(api): ...`, `feat(ext): ...`, `feat(mobile): ...`, `docs: ...`).
3. Po zakończeniu każdego etapu z `docs/ROADMAP.md` i przejściu wszystkich testów/kompilacji:
   - Oznacz etap jako ukończony `[x]` w `docs/ROADMAP.md`.
   - Wykonaj `git add`, `git commit` oraz `git push`.
