# Project constitution

Rules that apply to every work item. A plan that breaks one of these must say
so explicitly and get approval for the exception.

## Project
- Stack: C# on .NET 10 (NativeAOT bridge), Kotlin Multiplatform with Compose Multiplatform, Swift only for the iOS host.
- Tools: pinned in `mise.toml`; every build and test is a `mise run` task, used unchanged by CI.
- Test command: `mise run test`. Tests are written before the implementation they cover.
- Boundary: all game logic comes from the unmodified PKHeX.Core package. Kotlin and Swift only display what the bridge returns.
- Licence: GPL-3.0-or-later.

## Never without explicit approval
- Adding a dependency
- Changing a public API or a database schema

## Definition of done (all items)
- Tests, linter, and build pass.
- `verification.md` is fully checked with evidence.
- Docs touched by the change are updated.
