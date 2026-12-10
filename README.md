# weissPlayer

An LLM-planned AI opponent for the Weiss Schwarz Simulator, built for the Weiss Sim Enhancement Project (Unity 2020.3.48f1). The version for the original 6.3 simulator is kept under the git tag `sim-6.3`.

This repository is a drop-in mod: it contains only the new AI code and its data, and doesn't change any of the simulator's files. It does not include the simulator itself. You need your own copy of the simulator's Unity project.


## Changes
#### Dec 10 2026 ####
Made a deck and guide structure for Assault lily, I played a couple games and it plays suprisingly well. It was very easy to change the behavior by tweaking some of the guides. One of the games it would side into a bomb to avoid its own character dying, so I put into the main phase prompt that a trade is usually worth it at level 0. It was able to do the correct move the next game. 

#### Dec 9 2026 ####
Added a log function so I can see how its thinking. Very good insights, I saw that some misplays weren't just because it decided wrong but because it didn't know the rules properly. For example in one game it didn't front a 3000 power character into another 3000 power character because it thought neither would be reversed (Both would be reversed.)

#### Dec 8 2026 ####
Compiled a version and did some playtesting, noticed that there is no timing for the LLM to decide whether to clock, so it reverts to AIversion7 guidance for that. I'm fine with that for now, but later will defintiely want to make changes so that it considers whether to clock intelligently. 

#### Dec 7 2026 ####
Made some changes to the folder structure. It looks at guides by set rather than a specific deck name for better generalization, added some guides in as a test. Played a couple games and it seems to be playing better? but still making a good amount of general gameplay mistakes. 

#### Dec 6 2026 ####
Refactored files to make it easier to drop in, adapted to work on the community enhanced simulator project


## What it does


The AI works in two tiers:

1. **Strategist (Opus 5.5 by default), once per turn.** At the start of the main phase (the first point in the turn where the simulator waits for the AI), it reads the board, the deck list and the opponent's position (damage, levels, climaxes left in their deck, board threats) and writes a gameplan: posture (aggro, setup, control, defensive), how much damage to push, whether to wipe or trade with the opponent's board, what to field in each slot, what to play, how much stock to spend, and whether to play a climax.
2. **Executor (Sonnet 5.5 or Haiku 4.5), during the main and attack phases.** It plays the main phase one action at a time. Each step it gets the plan, the board and a numbered list of every legal action from the engine (play a character to a slot, play an event, use an act ability, move a character, or end the phase) and picks one. Plays that would go over the plan's stock budget aren't offered. In the attack phase it picks each attack (frontal, side or direct, and the target) the same way, following the plan's attack plan.

The strategist sees both boards (including the text of the opponent's cards on stage and every opponent card seen so far), clocks, levels, waiting rooms, stock and deck sizes, and estimated cancel odds. Each turn it also gets a log of what happened since its last plan (plays, attacks, damage and cancels, triggers, counters and events used) and its own running notes from earlier turns, which it rewrites every turn. Its instructions include general Weiss Schwarz principles, such as not overextending going second at level 0, not playing a climax every turn without a reason, and managing the opponent's clock around their level 3 turn.

The plan also decides directly, until the AI's next turn:

- whether to clock at the start of the next turn, and which card (the plan is written after this turn's clock phase)
- which climax to play, if any
- which cards to hold and which to discard first
- salvage and search targets
- counter policy, and which characters not to encore

Effect choices that come up mid-action (targets, searches triggered by a card) still use the simulator's scripted AI, AIVersion7, which the LLM AI is built on. AIVersion7 also takes over the main or attack phase if the executor gives two unusable answers, and the whole turn if the strategist call fails.

### Knowledge folder

What the AI knows beyond the cards lives in plain Markdown files in `Assets/StreamingAssets/LLMAgent/Knowledge/`: a rules summary, glossary, general principles, cancel probabilities and phase guidance, plus knowledge organized by set (`sets/<code> <name>/`, e.g. `sets/ALL Assault Lily/`) with deck guides inside each set (`decks/<deck name>/`). Set knowledge loads whenever either player's deck uses that set. Edit the files or add your own; changes apply from the next game. See the folder's README for what is loaded when. Original guides and blog posts go in `_sources/` folders, which aren't loaded or committed.

During a game, a window shows the AI's thinking as it streams in, its plan, each decision and the cost per turn.

## Install

From the root of your simulator project (the folder containing `Assets/`), copy this repository's `Assets` folder over the project's `Assets` folder. It only adds new files and changes none of the simulator's:

| Folder | What it is |
|---|---|
| `Assets/WeissLLMAgent/` | All the code. Unity compiles it automatically the next time the project is opened or focused. |
| `Assets/StreamingAssets/LLMAgent/` | `LLMDecks.txt` (which AI decks use the LLM AI), fallback AI scripts in `AIFiles/`, and the `Knowledge/` folder. |
| `Assets/StreamingAssets/AIDecks/AI_*_LLM.txt` | The LLM AI decks. The simulator copies them into its `Decks` folder at the main menu. |

How it plugs in without editing the simulator: `LLMAgentBootstrap` runs automatically when the game starts. It adds the decks in `LLMDecks.txt` to the simulator's AI deck list as version 8, attaches the LLM AI to those decks when a duel starts (the simulator's AIManager only creates AIs for versions 5-7, and the player then sets up whatever AI is attached), and adds a **Claude AI Settings** button to the Options screen.

To remove the mod, delete those folders and files.

**Built games:** a prebuilt simulator (the `.exe` download) can't load new code, so the mod has to be built into the game: open the project with the mod in Unity and use File > Build. Data files (knowledge, AI scripts, `LLMDecks.txt`) can be edited in a built game's `StreamingAssets` without rebuilding.

## Run

1. Open the project in Unity Hub with Unity **2020.3.48f1**.
2. Open `Assets/Scenes/MainMenu.unity` and press Play.
3. Go to **Options** and press **Claude AI Settings** (under Language Tools). Paste your Anthropic API key and press **Save**, then **Test**. You can also pick the gameplan model (Opus 5.5 or Sonnet 5.5), its thinking effort, and the model for the main phase and attacks (Sonnet 5.5, Haiku 4.5, or Off to let AIVersion7 play them).
4. Back on the main menu choose **VS Computer** and pick an LLM deck as the AI deck:
   - **Hololive Shion Aqua (LLM)** (`AI_ShionAqua_LLM`), using the simulator's `Shion Aqua AI` script as its fallback.
   - **Assault Lily (LLM)** (`AI_ALL_LLM`): green / red / blue <Lily>, Shenlin + Breath After Breath at level 1, Pure White Shining Lily Yuyu + Count the Important Things burn at level 3. Its guide is `Knowledge/sets/ALL Assault Lily/decks/AI_ALL_LLM/guide.md`.

The thinking window can be dragged, resized from its bottom-right corner, and shown or hidden with **F9** (F8 is AIVersion7's AI Inspector, which also works for the LLM AI). It shows the AI's hand, so hide it if you want a fair game. Each game writes two files to `LLMAgentLogs/` in the project root (beside the executable in a built game, next to the simulator's `AITraces`): a readable report (`game_<date>_<time>_p2.md`) with the board, the plan and every decision with its reason for each of the AI's turns, and a technical log (`.log`) with the full prompts and raw responses. **Open game reports folder** in the settings opens it.

Rough cost per game: $0.40-$0.80 for the gameplan on Opus 5.5 at medium effort, plus $0.60-$1.20 for the main phase on Sonnet 5.5 or $0.10-$0.20 on Haiku 4.5. The thinking window shows the actual cost per turn.

### Adding a deck

1. Put the deck file in `Assets/StreamingAssets/AIDecks/` (the simulator's deck format; copy one of the `AI_*_LLM.txt` files as a template).
2. Add an entry to `Assets/StreamingAssets/LLMAgent/LLMDecks.txt` with `Version 8`. `File` is the fallback AI script: the name of one in `StreamingAssets/AIData/` (like `Shion Aqua AI`), or `LLMAgent:<name>` for one in `LLMAgent/AIFiles/`.
3. Optionally add a guide in `Knowledge/sets/<set>/decks/<deck name>/`.
