# Tasks

See [[Tech/Architecture]] for who owns what.

- [x] Engine: `Duskherd.Client/Game/`
- [x] Frontend: project setup, Blazor UI, canvas JS, input, portal scores
- [x] Tests: `Duskherd.Tests/` (31 passing)
- [x] Dockerfile, nginx.conf, CI workflow, CLAUDE.md
- [x] Portal wiring (branch `feat/duskherd` on game-portal, not merged)
- [ ] GitHub repo, labels, branch protection, first image push
- [ ] Merge the portal branch once `ghcr.io/alon-shviki/duskherd-client` exists
- [ ] Human playtest: tuning, real phone, multi-touch

## Open questions

- Tuning (flare 4 oil, +3 oil per moth, moth every 1.0 s) comes from a scripted bot, not from people.
- While shuttered, bats can still eat webbed moths. Should the shutter hide them too?
- The moonflower can move onto a web and be partly blocked.
