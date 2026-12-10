# LLM AI knowledge folder

Plain-text knowledge the LLM AI (AIVersion8) reads every game. Edit these files freely: changes apply from the next game, no recompiling.

## Layout

```
general/                       rules summary, glossary, principles, cancel probabilities, play style
phases/                        planning checklist (strategist), main-phase and attack guidance (executor)
sets/<code> <name>/            knowledge about a set, e.g. sets/ALL Assault Lily/set.md
sets/<code> <name>/decks/<deck name>/   guide and example turns for one deck, e.g. sets/ALL Assault Lily/decks/AI_ALL_LLM/
```

- `<code>` is the part of the card IDs before the "/": ALL/S127-028 is set ALL, HOL/W91-TE094 is set HOL. The folder can be just the code (`sets/ALL`) or the code, a space and any name (`sets/ALL Assault Lily`).
- `<deck name>` is the deck's file name, e.g. `AI_ALL_LLM` for the AI deck, or the name of a deck you play against the AI.

## What gets loaded, and by whom

| Files | Read by | Loaded when |
|---|---|---|
| `general/*.md`, `phases/planning.md` | Strategist (gameplan, once per turn) | Every game |
| `sets/<set>/` (not its `decks/` folder) | Strategist | The AI's deck or the opponent's deck uses that set |
| `sets/<set>/decks/<AI deck name>/` | Strategist | The AI plays that deck |
| `sets/<set>/decks/<opponent deck name>/` | Strategist | The opponent plays a deck with that name |
| `phases/main-phase.md`, `phases/attacks.md` | Executor (main phase and attacks) | Every game |

- A deck's set is taken from its card IDs; sets with only a few cards in the deck (a splash or promo) are ignored.
- Files and folders whose name starts with `_` are skipped. Use the `_template` folders as starting points, and keep original guides and blog posts in `_sources/` folders: they aren't loaded and aren't committed to git (they belong to their authors).
- Everything loaded for the strategist is cached by the API, so it's cheap per turn, but keep the total under roughly 20-30k tokens (about 80-120k characters) or the important advice gets diluted. The executor's files are sent on every step, so keep them to a page or less.
- Condensed notes work better than whole articles: summarize a guide into the deck's folder using the simulator's exact card names.
- If the AI's deck has no folder, the strategy comments at the top of its fallback AI script (the `File` in `LLMAgent/LLMDecks.txt`) are used instead.
- At the start of each game the thinking window lists which files were loaded.

## Fair play

Set and archetype knowledge ("this deck usually runs 4 healers") is fair, since a player who knows the meta knows that. An exact decklist for the deck you play against the AI would let it see what a real opponent couldn't, so don't put one in its deck folder unless you want it to have that edge.
