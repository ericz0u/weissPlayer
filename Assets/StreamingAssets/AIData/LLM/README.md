# LLM AI knowledge folder

Plain-text knowledge the LLM AI (AIVersion8) reads every game. Edit these files freely: changes apply from the next game, no recompiling.

## What gets loaded, and by whom

| Files | Read by | Loaded when |
|---|---|---|
| `general/*.md` | Strategist (gameplan, once per turn) | Every game |
| `phases/planning.md` | Strategist | Every game |
| `decks/<AI deck name>/*.md` | Strategist | When the AI plays that deck |
| `examples/<AI deck name>/*.md` | Strategist | When the AI plays that deck |
| `opponents/<opponent deck name>/*.md` | Strategist | When a folder exists for the opponent's deck |
| `phases/main-phase.md`, `phases/attacks.md` | Executor (main phase and attacks) | Every game |

- `<AI deck name>` is the deck's name in the AI deck menu, e.g. `ALL`. `<opponent deck name>` is the name of the deck the opponent (you) picked.
- Files and folders whose name starts with `_` are skipped. Use `_template` folders as starting points, and keep original guides and blog posts in `_sources/` folders: they aren't loaded and aren't committed to git (they belong to their authors).
- Everything loaded for the strategist is cached by the API, so it's cheap per turn, but keep the total under roughly 20-30k tokens (about 80-120k characters) or the important advice gets diluted. The executor's files are sent on every step, so keep them to a page or less.
- Condensed notes work better than whole articles: summarize a guide into the deck's folder using the simulator's exact card names.
- If a deck has no folder, the strategy comments at the top of its AI file (`AIData/<File>.txt`) are used instead.

## Fair play

Opponent guides describing an archetype ("this deck usually runs 4 healers") are fair, since a player who knows the meta knows that. An exact decklist of your own deck would let the AI see what a real opponent couldn't, so don't put one in `opponents/` unless you want it to have that edge.
