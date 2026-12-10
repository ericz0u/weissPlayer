using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEngine;

/// <summary>
/// LLM-planned AI in two tiers. Once per turn, at the start of the main phase, a strategist model writes a TurnPlan:
/// the overall gameplan plus the small decisions (discard, salvage/search, counter, encore, climax, and the clock at
/// the start of the next turn). A cheaper executor model then plays the main phase and the attacks one action at a
/// time, choosing from the engine's legal actions with the plan in mind. Anything the plan doesn't cover, and every
/// decision when no plan is available or the executor keeps failing, falls back to AIVersion7 using the deck's AI file.
/// Attached by LLMAgentBootstrap; no simulator files need changing.
/// </summary>
public class AIVersion8 : AIVersion7
{
	private TurnPlan plan = null;
	private string systemPrompt = null;
	private string deckNotes = "";
	private string logPath = null;
	/// <summary>Readable Markdown report of the game (same name as the log, .md).</summary>
	private GameReport report = null;
	private float gameCost = 0;
	private string executorSystemPrompt = null;
	private TurnLog turnLog = null;
	/// <summary>Log text not yet seen by a successful plan (kept if a planning call fails).</summary>
	private string unplannedLog = "";
	/// <summary>The strategist's running notes from its last successful plan.</summary>
	private string gameNotes = "";

	/// <summary>Most actions the executor may take in one main phase, so a confused model can't loop forever.</summary>
	private const int MaxMainPhaseActions = 15;
	/// <summary>After this many unusable answers in one phase, AIVersion7 finishes the phase.</summary>
	private const int MaxExecutorFailures = 2;

	private const string RulesPrimer =
@"You are the strategist for a Weiss Schwarz deck in a 1v1 game. Each of your turns, at the start of your main phase (after your draw and clock phases), you write the gameplan.

Start from a read of the game: both players' damage and levels, how close each side is to losing, the opponent's board and its threats, how many climaxes are left in their deck (how likely your damage is to be cancelled), and what the opponent is likely to do next turn. From that, decide this turn's posture, how much damage to push, whether to wipe or trade with their board, what to field in each slot, and whether to play a climax.

A cheaper model plays your main phase action by action from your plan, so make field_plan, play_order, acts_and_events, stock_budget and climax_plan concrete. Your plan also directly decides, until your next turn:
- Clocking at the start of your next turn (clock_next_turn, clock_priority). Your next plan is only written after that clock phase, so decide it now, knowing you'll draw 1 card first.
- Which cards to keep in hand (hold_cards) and which to discard first (discard_priority), for hand-size discards and discard costs.
- What to take with salvage and search effects (search_priority).
- Whether to play a climax and which (climax_plan).
- Countering during the opponent's attacks (counter_policy, protect_cards, stock_to_reserve).
- Which characters not to encore (skip_encore).
The same model also chooses attacks from your attack_plan, so say which attacks to make in what order, and which to avoid and why.

Keep game_notes as your memory between turns. You get them back next turn together with a log of what happened since this plan. Record what the opponent has shown and what it means for later turns, for example an anti-change or reverse-trigger counter, a healer, a finisher in their deck, or how many climaxes they've used, and rewrite the notes each turn.

Use exact card names from the deck list. Only name cards that are actually in the zone the decision draws from. Cards in hand marked ""can't play yet"" fail a level, color or stock requirement right now (the reason is given); don't plan to play them this turn. Everything else in hand is playable. This turn's clock phase has already happened.

The knowledge section below has a rules summary, a glossary, general principles, cancel probabilities, a planning checklist, and guides for your deck and sometimes the opponent's. Treat the guides as expert advice: when they disagree with the actual board or the game log, the board and log win.";

	private const string ExecutorPrimer =
@"You play the main phase and the attacks of a Weiss Schwarz game for one player, following a gameplan written by a stronger strategist model at the start of the turn.
Each step you get the plan, the current game state, what you've already done this phase, and a numbered list of every legal action right now. Pick exactly one option number.
In the attack phase, follow the plan's attack_plan and its notes: attack in the order it gives, and avoid attacks it warns against. Before a frontal attack, read the defender's text in the game state. A side attack loses soul equal to the defender's level; a direct attack (empty lane) gets +1 soul.
Follow the plan: field the characters it asks for in the slots it asks for, use the acts and events it names, stay within its stock budget, and end the main phase once the plan is carried out or nothing useful is left. Adapt if the board changed from what the plan expected, for example after an on-play effect drew or searched cards.
Placing a character on an occupied slot sends the current one to the waiting room. Center stage slots attack; back stage slots support.
Climaxes aren't played in the main phase: the climax phase plays the plan's climax by itself, so never wait for one here.";

	public override void AfterDeckCreated() {
		// AIVersion7 strips comments from AIFileLines, so keep the strategy comments at the top of the file first.
		// They are written for human readers, but they make useful deck notes for the LLM too.
		var notes = new List<string>();
		foreach(string line in AIFileLines){
			string trimmed = line.Trim();
			if(trimmed.StartsWith("Section")){
				break;
			}
			if(trimmed.StartsWith("//")){
				notes.Add(trimmed.Substring(2).Trim());
			}
		}
		deckNotes = string.Join("\n", notes);
		base.AfterDeckCreated();

		// Next to the AITraces folder AIVersion7 writes: the project root in the Editor, beside the executable in builds.
		string dir = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "LLMAgentLogs"));
		Directory.CreateDirectory(dir);
		logPath = Path.Combine(dir, "game_" + System.DateTime.Now.ToString("yyyyMMdd_HHmmss") + (player.isPlayer2 ? "_p2" : "_p1") + ".log");
		report = new GameReport(Path.ChangeExtension(logPath, ".md"), player);
	}

	/// <summary>
	/// Builds both system prompts from the primers, the deck list and the knowledge folder (StreamingAssets/LLMAgent/Knowledge).
	/// Done once per game: the result stays the same all game, so the API caches it.
	/// </summary>
	private void BuildPrompts(){
		// Player 2 is the normal AI seat and uses the AI deck; player 1 is only an AI when forced, and uses "my" deck.
		MainMenuSingleton menu = MainMenuSingleton.instance;
		string myDeck = KnowledgeBase.DeckFolder(menu == null ? null : player.isPlayer2 ? menu.aiDeckName : menu.myDeckName);
		string opponentDeck = KnowledgeBase.DeckFolder(menu == null ? null : player.isPlayer2 ? menu.myDeckName : menu.aiDeckName);
		KnowledgeBase.loadedFiles.Clear();

		string general = KnowledgeBase.Load("general") + KnowledgeBase.Load("phases/planning.md");
		string executorGuide = KnowledgeBase.Load("phases/main-phase.md") + KnowledgeBase.Load("phases/attacks.md");
		if(general.Length == 0){
			Log("Knowledge folder not found or empty at " + KnowledgeBase.Root + "; the AI plays without its rules and principles.");
		}

		// Set knowledge (sets/<set>/, without the deck guides inside it) for every set either deck uses,
		// then the guide for each deck from sets/<set>/decks/<deck name>/ if there is one.
		List<string> mySets = KnowledgeBase.SetCodes(player.myCards.Select(c => c.GetIdentity().id));
		List<string> opponentSets = player.opponent == null ? new List<string>()
			: KnowledgeBase.SetCodes(player.opponent.myCards.Select(c => c.GetIdentity().id));
		string mySetText = "";
		foreach(string code in mySets){
			string folder = KnowledgeBase.SetFolder(code);
			if(folder != null){
				mySetText += KnowledgeBase.Load(folder, "decks");
			}
		}
		string opponentSetText = "";
		foreach(string code in opponentSets.Where(c => mySets.Contains(c) == false)){
			string folder = KnowledgeBase.SetFolder(code);
			if(folder != null){
				opponentSetText += KnowledgeBase.Load(folder, "decks");
			}
		}
		string myDeckFolder = KnowledgeBase.DeckFolderIn(mySets, myDeck);
		string deckGuide = myDeckFolder == null ? "" : KnowledgeBase.Load(myDeckFolder);
		string opponentDeckFolder = KnowledgeBase.DeckFolderIn(opponentSets, opponentDeck);
		string opponentGuide = opponentDeckFolder == null || opponentDeckFolder == myDeckFolder ? "" : KnowledgeBase.Load(opponentDeckFolder);

		systemPrompt = RulesPrimer
			+ "\n\n# Knowledge\n" + general
			+ "\n# Your deck\n" + GameStateSerializer.DeckList(player)
			+ (mySetText.Length > 0 ? "\n# About your deck's set (" + string.Join(", ", mySets) + ")\n" + mySetText : "")
			// A deck guide in the knowledge folder replaces the comments at the top of the deck's AI file.
			+ (deckGuide.Length > 0 ? "\n# Guide for your deck\n" + deckGuide
				: deckNotes.Length > 0 ? "\n# Deck notes from the AI file author\n" + deckNotes : "")
			+ (opponentSetText.Length > 0 ? "\n# About the opponent's set (" + string.Join(", ", opponentSets) + ")\n" + opponentSetText : "")
			+ (opponentGuide.Length > 0 ? "\n# Guide for the opponent's deck (" + opponentDeck + ")\n" + opponentGuide : "");
		executorSystemPrompt = ExecutorPrimer
			+ (executorGuide.Length > 0 ? "\n\n# Guidance\n" + executorGuide : "")
			+ "\n\n# Your deck\n" + GameStateSerializer.DeckList(player);

		string summary = "Knowledge loaded (" + KnowledgeBase.loadedFiles.Count + " files, gameplan prompt ~" + KnowledgeBase.EstimateTokens(systemPrompt)
			+ " tokens, executor ~" + KnowledgeBase.EstimateTokens(executorSystemPrompt) + "): " + string.Join(", ", KnowledgeBase.loadedFiles);
		Log(summary);
		LLMThoughtsWindow.Instance.AddDecision(summary);
		report?.Header(myDeck, opponentDeck, ClaudePlanner.model, ClaudePlanner.effort, ClaudePlanner.executorModel, KnowledgeBase.loadedFiles);
	}

	/// <summary>
	/// Asks the strategist for this turn's plan. Runs at the start of the main phase: it's the first point in the turn
	/// where the simulator waits for the AI, so the plan can take as long as the model needs.
	/// </summary>
	private IEnumerator WritePlan() {
		if(systemPrompt == null){
			BuildPrompts();
		}
		string state = GameStateSerializer.CurrentState(player);
		if(plan != null){
			state += "\nYour plan from last turn was: " + plan.summary;
		}
		if(gameNotes.Length > 0){
			state += "\n\n# Your notes from earlier turns\n" + gameNotes;
		}
		if(turnLog != null){
			string log = turnLog.TakeLog();
			unplannedLog = unplannedLog.Length > 0 ? unplannedLog + "\n" + log : log;
			string seen = GameStateSerializer.OpponentCardsSeen(player, turnLog.opponentCardsSeen);
			if(seen.Length > 0){
				state += "\n\n# Other opponent cards seen this game\n" + seen;
			}
		}
		if(unplannedLog.Length > 0){
			state += "\n\n# What happened since your last plan\n" + unplannedLog;
		}

		LLMThoughtsWindow window = LLMThoughtsWindow.Instance;
		window.BeginTurn("Turn " + player.game.turnCounter + " - " + ClaudePlanner.model + ", " + ClaudePlanner.effort + " effort");
		report?.BeginTurn(player.game.turnCounter, unplannedLog);

		TurnPlan newPlan = null;
		string raw = null;
		StringBuilder thinking = new StringBuilder();
		float started = Time.realtimeSinceStartup;
		yield return StartCoroutine(ClaudePlanner.RequestPlan(systemPrompt, state, (p, r) => { newPlan = p; raw = r; },
			onThinking: delta => { window.AppendThinking(delta); thinking.Append(delta); },
			onText: delta => window.WritingPlan()));
		float seconds = Time.realtimeSinceStartup - started;

		Log("=== Turn " + player.game.turnCounter + " state ===\n" + state);
		Log("Plan (" + seconds.ToString("0.0") + "s): " + raw);
		string footer = seconds.ToString("0") + "s";
		ClaudePlanner.Usage usage = ClaudePlanner.lastUsage;
		if(usage != null){
			float cost = ClaudePlanner.EstimateCost(usage, ClaudePlanner.model);
			gameCost += cost;
			Log("Usage: input " + usage.input_tokens + ", cache write " + usage.cache_creation_input_tokens + ", cache read " + usage.cache_read_input_tokens
				+ ", output " + usage.output_tokens + " | about $" + cost.ToString("0.000") + " this turn, $" + gameCost.ToString("0.00") + " this game");
			footer += ", " + (usage.input_tokens + usage.cache_creation_input_tokens + usage.cache_read_input_tokens) + " in / " + usage.output_tokens
				+ " out tokens, ~$" + cost.ToString("0.000") + " (game ~$" + gameCost.ToString("0.00") + ")";
		}
		plan = newPlan;// null means every decision falls back to AIVersion7 this turn
		if(plan != null){
			unplannedLog = "";
			gameNotes = plan.game_notes ?? "";
			window.ShowPlan(plan, footer);
			report?.Plan(plan, thinking.ToString(), footer);
			Say("Plan: " + plan.summary);
		}else{
			window.ShowError(raw ?? "No plan returned.");
			report?.PlanFailed(raw ?? "No plan returned.");
		}
	}

	public override IEnumerator AIMainPhase() {
		yield return StartCoroutine(WritePlan());
		string executor = ClaudePlanner.executorModel;
		if(plan == null || string.IsNullOrEmpty(executor)){
			yield return StartCoroutine(base.AIMainPhase());
			yield break;
		}
		if(executorSystemPrompt == null){
			BuildPrompts();
		}

		ResetV7TurnState();
		LLMThoughtsWindow window = LLMThoughtsWindow.Instance;
		window.BeginSection("Main phase - " + executor);
		int startStock = player.stock.size;
		int failures = 0;
		List<string> history = new List<string>();
		for(int step = 0; step < MaxMainPhaseActions && player.game.phase == Phase.Main; step++){
			int stockLeft = plan.stock_budget - (startStock - player.stock.size);
			List<MainPhaseActions.Option> options = MainPhaseActions.Build(player, stockLeft, out int hidden);
			if(options.Count == 1){
				Decision("Main: nothing left to do");
				break;
			}

			string prompt = "# Gameplan\n" + plan.DescribeForMainPhase()
				+ "\n# Game state\n" + GameStateSerializer.CurrentState(player)
				+ "\n# Done so far this main phase\n" + (history.Count > 0 ? string.Join("\n", history) : "nothing yet")
				+ "\n\n# Stock budget left: " + stockLeft + (hidden > 0 ? " (" + hidden + " cards in hand cost more and aren't listed)" : "")
				+ "\n\n# Legal actions\n" + MainPhaseActions.Numbered(options);

			string json = null;
			string error = null;
			float started = Time.realtimeSinceStartup;
			yield return StartCoroutine(ClaudePlanner.Request(executor, "low", MainPhaseActions.ChoiceSchema, executorSystemPrompt, prompt, 4000,
				(j, e) => { json = j; error = e; }));
			string cost = AddCost(executor, Time.realtimeSinceStartup - started);

			MainPhaseActions.Choice choice = null;
			if(json != null){
				try{
					choice = JsonUtility.FromJson<MainPhaseActions.Choice>(json);
				}catch(System.Exception){
					choice = null;
				}
			}
			if(choice == null || choice.option < 0 || choice.option >= options.Count){
				failures++;
				Decision("Main: unusable answer (" + (error ?? json) + ")");
				if(failures >= MaxExecutorFailures){
					break;
				}
				continue;
			}

			MainPhaseActions.Option chosen = options[choice.option];
			Decision("Main: " + chosen.description, choice.reason + " [" + cost + "]");
			if(chosen.run == null){
				yield break;// ended the main phase
			}
			string before = GameStateSerializer.CurrentState(player);
			yield return StartCoroutine(chosen.run());
			if(GameStateSerializer.CurrentState(player) == before){
				failures++;
				history.Add("- Tried: " + chosen.description + " (it had no effect)");
				Decision("Main: that action had no effect");
				if(failures >= MaxExecutorFailures){
					break;
				}
			}else{
				history.Add("- " + chosen.description);
			}
		}

		if(failures >= MaxExecutorFailures && player.game.phase == Phase.Main){
			Decision("Main: handing the rest of the main phase to AIVersion7");
			yield return StartCoroutine(base.AIMainPhase());
		}
	}

	public override IEnumerator AIAttackPhase() {
		string executor = ClaudePlanner.executorModel;
		if(plan == null || string.IsNullOrEmpty(executor)){
			yield return StartCoroutine(base.AIAttackPhase());
			yield break;
		}
		if(executorSystemPrompt == null){
			BuildPrompts();
		}

		LLMThoughtsWindow window = LLMThoughtsWindow.Instance;
		window.BeginSection("Attacks - " + executor);
		int failures = 0;
		List<string> history = new List<string>();
		for(int step = 0; step < 6 && player.game.phase == Phase.Attack && player.game.gameEnded == false; step++){
			// The engine's own limit, e.g. a single attack on the first turn of the game.
			if(player.attacksThisTurn >= player.GetMaxAttacksThisTurn()){
				break;
			}
			List<MainPhaseActions.Option> options = MainPhaseActions.BuildAttacks(player);
			if(options.Count == 1){
				break;
			}

			string prompt = "# Gameplan\n" + plan.DescribeForMainPhase()
				+ "\n# Game state\n" + GameStateSerializer.CurrentState(player)
				+ "\n# Attacks so far this turn\n" + (history.Count > 0 ? string.Join("\n", history) : "none yet")
				+ "\n\nAttacks left this turn: " + (player.GetMaxAttacksThisTurn() - player.attacksThisTurn)
				+ "\n\n# Legal attacks\n" + MainPhaseActions.Numbered(options);

			string json = null;
			string error = null;
			float started = Time.realtimeSinceStartup;
			yield return StartCoroutine(ClaudePlanner.Request(executor, "low", MainPhaseActions.ChoiceSchema, executorSystemPrompt, prompt, 4000,
				(j, e) => { json = j; error = e; }));
			string cost = AddCost(executor, Time.realtimeSinceStartup - started);

			MainPhaseActions.Choice choice = ParseChoice(json);
			if(choice == null || choice.option < 0 || choice.option >= options.Count){
				failures++;
				Decision("Attack: unusable answer (" + (error ?? json) + ")");
				if(failures >= MaxExecutorFailures){
					Decision("Attack: handing the remaining attacks to AIVersion7");
					yield return StartCoroutine(base.AIAttackPhase());
					yield break;
				}
				continue;
			}
			MainPhaseActions.Option chosen = options[choice.option];
			Decision("Attack: " + chosen.description, choice.reason + " [" + cost + "]");
			if(chosen.run == null){
				yield break;
			}
			int attacksBefore = player.attacksThisTurn;
			yield return StartCoroutine(chosen.run());
			if(player.attacksThisTurn == attacksBefore){
				failures++;
				Decision("Attack: that attack didn't happen");
				if(failures >= MaxExecutorFailures){
					yield return StartCoroutine(base.AIAttackPhase());
					yield break;
				}
			}else{
				history.Add("- " + chosen.description);
			}
		}
	}

	private static MainPhaseActions.Choice ParseChoice(string json){
		if(json == null){
			return null;
		}
		try{
			return JsonUtility.FromJson<MainPhaseActions.Choice>(json);
		}catch(System.Exception){
			return null;
		}
	}

	/// <summary>Runs every frame (AI.Update); keeps the turn log up to date.</summary>
	protected override void DebugUpdate() {
		if(turnLog == null){
			if(player == null || player.opponent == null || player.myCards.Count == 0 || player.opponent.myCards.Count == 0){
				return;
			}
			turnLog = new TurnLog(player);
		}
		turnLog.Poll();
		if(report != null && player.game != null && player.game.gameEnded){
			// A player loses on reaching level 4; anything else (deck-out, concession) is reported as it is.
			string result = player.level >= 4 ? "AI lost" : player.opponent.level >= 4 ? "AI won" : "game ended";
			report.End(result, gameCost);
		}
	}

	public override IEnumerator AIClimaxPhase() {
		if(plan == null || player.game.firstTurn){
			yield return StartCoroutine(base.AIClimaxPhase());
			yield break;
		}
		if(plan.climax_plan.play == false){
			Decision("Climax: none, per plan (" + plan.climax_plan.reason + ")");
			yield break;
		}
		DeckCard climax = player.hand.GetContents().FirstOrDefault(c => c.IsClimax() && c.name == plan.climax_plan.climax && c.CanPlayFromHand());
		if(climax == null){
			Decision("Climax: planned " + plan.climax_plan.climax + " isn't playable, using the regular AI");
			yield return StartCoroutine(base.AIClimaxPhase());
			yield break;
		}
		Decision("Climax: " + climax.name + " per plan");
		yield return StartCoroutine(player.PlayClimax(climax));
	}

	/// <summary>Adds a request's cost to the game total and returns a short "time, cost" note.</summary>
	private string AddCost(string forModel, float seconds){
		ClaudePlanner.Usage usage = ClaudePlanner.lastUsage;
		if(usage == null){
			return seconds.ToString("0.0") + "s";
		}
		float cost = ClaudePlanner.EstimateCost(usage, forModel);
		gameCost += cost;
		Log("Usage (" + forModel + "): input " + usage.input_tokens + ", cache write " + usage.cache_creation_input_tokens + ", cache read "
			+ usage.cache_read_input_tokens + ", output " + usage.output_tokens + " | $" + cost.ToString("0.000") + ", game $" + gameCost.ToString("0.00"));
		return seconds.ToString("0.0") + "s, $" + cost.ToString("0.000");
	}

	public override DeckCard ChooseCardToClock(List<DeckCard> options, bool clockPhase) {
		// Clocking as a cost (clockPhase false) must return a card, so only the clock phase follows the plan.
		if(plan == null || clockPhase == false){
			return base.ChooseCardToClock(options, clockPhase);
		}
		// This is last turn's plan: the strategist decides next turn's clock when it plans, since its next plan
		// is only written after this clock phase.
		if(plan.clock_next_turn == false){
			Decision("Clock: skipped per last turn's plan");
			return null;
		}
		DeckCard named = options.Where(c => TurnPlan.RankIn(plan.clock_priority, c) != int.MaxValue)
			.OrderBy(c => TurnPlan.RankIn(plan.clock_priority, c)).FirstOrDefault();
		if(named != null){
			Decision("Clock: " + named.name + " per last turn's plan");
			return named;
		}
		// The plan wants to clock but none of its cards are in hand: let V7 pick, avoiding held cards.
		DeckCard v7Choice = base.ChooseCardToClock(options, clockPhase);
		if(v7Choice == null || plan.Holds(v7Choice) == false){
			return v7Choice;
		}
		return options.FirstOrDefault(c => plan.Holds(c) == false) ?? v7Choice;
	}

	public override List<DeckCard> ChooseCardsToDiscard(List<DeckCard> options, int amount) {
		if(plan == null){
			return base.ChooseCardsToDiscard(options, amount);
		}
		// Ask V7 to rank every option, then let the plan reorder: listed discards first, held cards last.
		List<DeckCard> v7Order = base.ChooseCardsToDiscard(options, options.Count);
		List<DeckCard> chosen = v7Order
			.OrderBy(c => TurnPlan.RankIn(plan.discard_priority, c))
			.ThenBy(c => plan.Holds(c) ? 1 : 0)
			.ThenBy(c => v7Order.IndexOf(c))
			.Take(amount)
			.ToList();
		Decision("Discard: " + string.Join(", ", chosen.Select(c => c.name)));
		return chosen;
	}

	public override DeckCard ChooseCardToAddToHand(List<DeckCard> choices) {
		DeckCard planned = PlannedSearchPick(choices);
		if(planned != null){
			Decision("Add to hand: " + planned.name + " per plan");
			return planned;
		}
		return base.ChooseCardToAddToHand(choices);
	}

	public override void ChooseEffectTargets(List<DeckCard> options, AIChoiceSettings settings, bool optional, int amount, DeckCard effectOwner) {
		base.ChooseEffectTargets(options, settings, optional, amount, effectOwner);
		if(plan == null || settings == null || settings.context != AIChoiceContext.AddToHand){
			return;
		}
		// Salvage / search: put the plan's priority cards first, keep V7's picks as filler.
		var planned = options
			.Where(c => TurnPlan.RankIn(plan.search_priority, c) != int.MaxValue)
			.OrderBy(c => TurnPlan.RankIn(plan.search_priority, c))
			.ToList();
		if(planned.Count == 0){
			return;
		}
		int count = optional ? Mathf.Max(player.selectedCards.Count, Mathf.Min(amount, planned.Count)) : Mathf.Min(amount, options.Count);
		var result = planned.Concat(player.selectedCards.Where(c => planned.Contains(c) == false))
			.Concat(options.Where(c => planned.Contains(c) == false && player.selectedCards.Contains(c) == false))
			.Take(count)
			.ToList();
		player.ClearSelectedCards();
		foreach(DeckCard card in result){
			player.selectedCards.Add(card);
		}
		Decision("Add to hand (effect): " + string.Join(", ", result.Select(c => c.name)));
	}

	public override IEnumerator AICounterStep(DeckCard attacker, DeckCard defender) {
		if(plan != null){
			if(plan.counter_policy == "never"){
				Decision("Counter: skipped, policy never");
				yield break;
			}
			if(plan.counter_policy == "protect_listed_only" && plan.protect_cards.Contains(defender.name) == false){
				Decision("Counter: skipped, " + defender.name + " not protected");
				yield break;
			}
		}
		int stockBefore = player.stock.size;
		yield return StartCoroutine(base.AICounterStep(attacker, defender));
		if(plan != null && player.stock.size < plan.stock_to_reserve && player.stock.size < stockBefore){
			// V7 picks the counter card itself, so the reserve can't be enforced yet; log it for prompt tuning.
			Decision("Counter: spent below stock reserve (" + player.stock.size + " < " + plan.stock_to_reserve + ")");
		}
	}

	public override bool ShouldUseEncore(DeckCard card, CardEffect effect) {
		if(plan != null && plan.skip_encore.Contains(card.name)){
			Decision("Encore: skipped " + card.name + " per plan");
			return false;
		}
		return base.ShouldUseEncore(card, effect);
	}

	/// <summary>
	/// Clears the per-turn plans AIVersion7 makes at the start of its own main phase. When the executor plays the main
	/// phase instead, these would otherwise be left over from an earlier turn and could steer V7's climax and attack
	/// fallbacks. The fields are private to AIVersion7, so they're reset by name; a field that doesn't exist in a newer
	/// simulator version is skipped.
	/// </summary>
	private void ResetV7TurnState(){
		var resets = new Dictionary<string, object>{
			{ "plannedClimax", null }, { "plannedSearchTarget", null }, { "powerGainTargetZone", null },
			{ "searchTargetIf", null }, { "costTargetIf", null }, { "effectTargetIf", null }, { "reservedHandExpression", null },
			{ "savedStock", 0 }, { "keepOpenBackstage", false }, { "willUseNextAuto", false }, { "endMainPhaseNow", false },
			{ "scriptedBackstagePlacement", false }, { "mainPhaseCenterStageLimit", 3 }, { "turnAttackLimit", int.MaxValue },
		};
		string[] lists = { "plannedAttacks", "plannedAttackOrder", "committedBackstage", "effectTargetCommitments", "plannedAutoActivations" };
		const System.Reflection.BindingFlags flags = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public;
		foreach(var reset in resets){
			System.Reflection.FieldInfo field = typeof(AIVersion7).GetField(reset.Key, flags);
			if(field != null && (reset.Value == null ? field.FieldType.IsValueType == false : field.FieldType == reset.Value.GetType())){
				field.SetValue(this, reset.Value);
			}
		}
		foreach(string name in lists){
			System.Collections.IList list = typeof(AIVersion7).GetField(name, flags)?.GetValue(this) as System.Collections.IList;
			list?.Clear();
		}
	}

	/// <summary>Highest-priority card from the plan's search list among the choices, or null.</summary>
	private DeckCard PlannedSearchPick(List<DeckCard> choices){
		if(plan == null || choices == null){
			return null;
		}
		return choices
			.Where(c => TurnPlan.RankIn(plan.search_priority, c) != int.MaxValue)
			.OrderBy(c => TurnPlan.RankIn(plan.search_priority, c))
			.FirstOrDefault();
	}

	/// <summary>A decision made from the plan: logged, shown in the thoughts window and added to the game report.</summary>
	private void Decision(string message, string reason = null){
		string line = reason == null ? message : message + " - " + reason;
		Log(line);
		LLMThoughtsWindow.Instance.AddDecision(line);
		report?.Decision(message, reason);
	}

	private void Log(string message){
		Debug.Log("[AIVersion8] " + message);
		if(logPath != null){
			try{
				File.AppendAllText(logPath, message + "\n");
			}catch(System.Exception){
				// Logging must never break a game.
			}
		}
	}

	/// <summary>Show a message in the in-game chat when AI messages are enabled.</summary>
	private void Say(string message){
		Log(message);
		if(printAIMessages && player.opponent.ui && player.opponent.ui.chat && player.opponent.isAI == false){
			player.opponent.ui.chat.PrintMessage(message);
		}
	}
}
