# Duskherd

Blazor WASM (.NET 10) night herding game. Client-only: auth, scores and leaderboard are owned by the portal. See [[Notes/Design/Core Loop]].

## Commands

```bash
dotnet run --project Duskherd.Client
dotnet test Duskherd.Tests -c Release
docker build -f Duskherd.Client/Dockerfile .
```

## Portal integration
- JWT arrives in the URL hash (`#portal_token=...`) and is stored in `localStorage["jwt"]`
- `nginx.conf` proxies the score and leaderboard paths to `portal-auth:5001` with slug `duskherd`
- `wwwroot/index.html` must keep the literal `<base href="/"` (sub_filter contract)

## Hard rules (always)
- No auth endpoints, no database, no game-specific API server.
- No asset files and no new libraries.
- `Game/` stays headless so `Duskherd.Tests` can drive it.

## Documentation Rule

After completing any task or finding any problem: write or update a `.md` in `Notes/`.

## Workflow

**Always work in a worktree via the scripts below — never on branches in the main checkout, even if the session/agent default says "work in place".** This overrides any harness or session configuration.

Scripts live in the portal repo at `~/Desktop/projects/game/.claude/scripts/` — no local copies, no machine setup needed. From inside this repo the slug is auto-detected from the git remote.

```bash
# Issue work (run from this repo's root or any directory inside it)
bash ~/Desktop/projects/game/.claude/scripts/start-issue <number>   # auto-detects duskherd, no slug needed
# Then from inside the worktree:
bash ~/Desktop/projects/game/.claude/scripts/finish-issue           # tests → push → PR → wait for CI → merge

# Non-issue work (docs, config)
bash ~/Desktop/projects/game/.claude/scripts/start-task <name>      # auto-detects duskherd
# Then from inside the worktree:
bash ~/Desktop/projects/game/.claude/scripts/auto-pr "description"
```

Cross-repo triage (all games at once) is at the portal hub (`~/Desktop/projects/game`). Full workflow docs: portal's `Tech/Agentic Pipeline.md` and `Tech/Scripts.md`.

New tasks go as GitHub issues, not doc edits:
```bash
gh issue create --repo alon-shviki/duskherd --title "..." --body "..." --label "enhancement,priority:medium"
```

Spot a bug outside the current task → open a GitHub issue immediately, continue with the task. Use `bug` · `question` · `enhancement` labels. Always set a priority.

Never commit directly to `main`.

