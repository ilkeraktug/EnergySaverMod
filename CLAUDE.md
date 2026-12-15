# CLAUDE.md

## Commits and pull requests

- Never add Claude (or any AI) as an author or co-author: no `Co-Authored-By: Claude …` trailer,
  no "Generated with Claude Code" line, no other AI attribution in commit messages or PR descriptions.
- Commits are authored by the repository owner only.

## Code and branches

- One branch (`main`), one source folder (`Source/EnergySaver/`) for every RimWorld version. Version differences
  go behind `#if RW_1_5` / `#if RW_1_6` / `#if RW_1_7`, never into per-version branches or copies.
- A fix gets a test in `Tests/` that describes the correct behaviour (see `Tests/README.md`).

## Things the game does that bit this mod

- `Thing.Equals` compares id numbers, which repeat in every save: never key a static dictionary by `Thing`
  (per-building state lives in a `ConditionalWeakTable` keyed by the comp).
- A despawned building's switch is reset to on (`CompPowerTrader.ResetPowerVars`, applied once per frame).
- Research needs facilities to be "active" (powered), also for picking a project in the research tab.
- A mech gestator works long after the colonist's job ended.

## Intended behaviour (decided 2026-11-29)

- Tables that also work without power (electric tailoring bench) are left alone unless the player turns
  "Allow Switch Power" on for them.
- Among facility buildings only the multi-analyzer is managed. Vitals monitor, gene bank, gene processor,
  sleep accelerator, gravship shield generator etc. stay vanilla.
- Power marks (decided 2026-12-01, Steam report "always the energy missing logo"): the mark answers "can my
  colonists use this right now?". A bench the mod switched off because nobody needs it is on standby and has no
  mark; it gets "needs power" only when the grid could not power it (empty, not connected, broken down, solar
  flare). Forbidden keeps the forbidden mark; switched off by the player (not managed) keeps the game's mark.
