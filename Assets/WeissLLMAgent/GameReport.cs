using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

/// <summary>
/// A readable Markdown report of one game from the LLM AI's point of view: for each of its turns, the situation,
/// what happened since its last plan, the plan in plain language (with the model's thinking folded away), and every
/// decision with its reason. Written as the game goes, next to the technical log in LLMAgentLogs.
/// Open it in any text editor, or a Markdown viewer (VS Code preview, GitHub) for formatting.
/// </summary>
public class GameReport
{
	private readonly string path;
	private readonly Player me;
	private int headedTurn = -1;
	private bool ended = false;

	public GameReport(string path, Player me){
		this.path = path;
		this.me = me;
	}

	public void Header(string myDeck, string opponentDeck, string strategist, string effort, string executor, IEnumerable<string> knowledgeFiles){
		Write("# " + (myDeck ?? "LLM AI") + " vs " + (opponentDeck ?? "opponent") + "\n\n"
			+ "- Date: " + System.DateTime.Now.ToString("yyyy-MM-dd HH:mm") + "\n"
			+ "- Gameplan model: " + strategist + " (" + effort + " effort)\n"
			+ "- Main phase and attacks: " + (string.IsNullOrEmpty(executor) ? "scripted AI (AIVersion6)" : executor) + "\n"
			+ "- Knowledge files: " + (knowledgeFiles.Any() ? string.Join(", ", knowledgeFiles) : "none") + "\n");
	}

	/// <summary>Start of one of the AI's turns: the board, and what happened since its last plan.</summary>
	public void BeginTurn(int turn, string happened){
		headedTurn = turn;
		Write("\n---\n\n## Turn " + turn + " (AI's turn)\n\n" + Situation() + "\n");
		if(string.IsNullOrEmpty(happened) == false && happened != "nothing recorded"){
			Write("<details><summary>What happened since the last plan</summary>\n\n```\n" + happened.Trim() + "\n```\n</details>\n");
		}
	}

	public void Plan(TurnPlan plan, string thinking, string cost){
		StringBuilder sb = new StringBuilder("\n### Plan: " + plan.posture + ", board: " + plan.board_goal + "\n\n");
		sb.Append("> ").Append(Clean(plan.summary)).Append("\n\n");
		Bullet(sb, "Read of the opponent", plan.opponent_read);
		Bullet(sb, "Damage goal", plan.damage_goal);
		if(plan.removal_targets.Count > 0){
			Bullet(sb, "Remove", string.Join(", ", plan.removal_targets));
		}
		TurnPlan.FieldPlan f = plan.field_plan;
		Bullet(sb, "Field", "center " + f.left_center + " / " + f.middle_center + " / " + f.right_center + "; back " + f.left_back + " / " + f.right_back);
		Bullet(sb, "Play order", plan.play_order.Count > 0 ? string.Join(", ", plan.play_order) : "nothing");
		if(plan.acts_and_events.Count > 0){
			Bullet(sb, "Acts and events", string.Join("; ", plan.acts_and_events));
		}
		Bullet(sb, "Climax", (plan.climax_plan.play ? plan.climax_plan.climax : "none") + " (" + plan.climax_plan.reason + ")");
		Bullet(sb, "Attacks", plan.attack_plan);
		Bullet(sb, "Stock", "spend up to " + plan.stock_budget + ", keep " + plan.stock_to_reserve + " for the opponent's turn");
		Bullet(sb, "Clock next turn", plan.clock_next_turn ? (plan.clock_priority.Count > 0 ? "yes, " + string.Join(" > ", plan.clock_priority) : "yes") : "no");
		if(plan.hold_cards.Count > 0){
			Bullet(sb, "Keep in hand", string.Join(", ", plan.hold_cards));
		}
		Bullet(sb, "Counters", plan.counter_policy + (plan.protect_cards.Count > 0 ? " (protect " + string.Join(", ", plan.protect_cards) + ")" : ""));
		if(plan.considerations.Count > 0){
			sb.Append("- **Considerations:**\n");
			foreach(string c in plan.considerations){
				sb.Append("  - ").Append(Clean(c)).Append('\n');
			}
		}
		if(plan.game_notes.Length > 0){
			Bullet(sb, "Notes carried forward", plan.game_notes);
		}
		if(cost != null){
			sb.Append("\n_").Append(Clean(cost)).Append("_\n");
		}
		if(string.IsNullOrWhiteSpace(thinking) == false){
			sb.Append("\n<details><summary>Thinking</summary>\n\n").Append(thinking.Trim()).Append("\n</details>\n");
		}
		sb.Append("\n### Decisions\n\n");
		Write(sb.ToString());
	}

	public void PlanFailed(string error){
		Write("\n### No plan this turn\n\n" + Clean(error) + " The scripted AI (AIVersion6) plays this turn.\n\n### Decisions\n\n");
	}

	/// <summary>One decision. Decisions on the opponent's turn get their own heading.</summary>
	public void Decision(string what, string reason = null){
		if(me.game != null && me.game.turnPlayer != me && me.game.turnCounter != headedTurn){
			headedTurn = me.game.turnCounter;
			Write("\n## Turn " + headedTurn + " (opponent's turn)\n\n");
		}
		int colon = what.IndexOf(": ");
		string line = colon > 0 && colon < 20
			? "- **" + what.Substring(0, colon) + ":** " + Clean(what.Substring(colon + 2))
			: "- " + Clean(what);
		if(string.IsNullOrEmpty(reason) == false){
			line += "  \n  _Why:_ " + Clean(reason);
		}
		Write(line + "\n");
	}

	public void End(string result, float totalCost){
		if(ended){
			return;
		}
		ended = true;
		Write("\n---\n\n## Result: " + result + "\n\nFinal board:\n\n" + Situation() + "\nEstimated API cost for the game: $" + totalCost.ToString("0.00") + "\n");
	}

	// ---- Helpers ----

	private string Situation(){
		Player opp = me.opponent;
		StringBuilder sb = new StringBuilder();
		sb.Append("| | AI | Opponent |\n|---|---|---|\n");
		Row(sb, "Level - clock", me.level + "-" + me.clock.size, opp.level + "-" + opp.clock.size);
		Row(sb, "Stock / hand", me.stock.size + " / " + me.hand.size, opp.stock.size + " / " + opp.hand.size);
		Row(sb, "Deck (climaxes)", me.deck.size + " (" + me.deck.GetContents().Count(c => c.IsClimax()) + ")",
			opp.deck.size + " (~" + AI.OpponentsClimaxCountInDeck(me) + " unseen)");
		Row(sb, "Waiting room", me.waitingRoom.size.ToString(), opp.waitingRoom.size.ToString());
		Row(sb, "Center L / M / R", Slots(me.leftCenterStage, me.middleCenterStage, me.rightCenterStage),
			Slots(opp.leftCenterStage, opp.middleCenterStage, opp.rightCenterStage));
		Row(sb, "Back L / R", Slots(me.leftBackstage, me.rightBackstage), Slots(opp.leftBackstage, opp.rightBackstage));
		return sb.ToString();
	}

	private static void Row(StringBuilder sb, string label, string mine, string theirs){
		sb.Append("| ").Append(label).Append(" | ").Append(Cell(mine)).Append(" | ").Append(Cell(theirs)).Append(" |\n");
	}

	private static string Slots(params CardZone[] zones){
		return string.Join(" / ", zones.Select(z => {
			DeckCard c = z.topCard;
			if(c == null){
				return "-";
			}
			return c.name + " (" + c.GetPower() + (c.battlePosition == CardPosition.Stand ? "" : ", " + c.battlePosition) + ")";
		}));
	}

	private static void Bullet(StringBuilder sb, string label, string text){
		sb.Append("- **").Append(label).Append(":** ").Append(Clean(text)).Append('\n');
	}

	/// <summary>Keeps model text on its line and stops it from being read as Markdown structure.</summary>
	private static string Clean(string text){
		if(text == null){
			return "";
		}
		return text.Replace("\r", " ").Replace("\n", " ").Replace("<", "&lt;").Trim();
	}

	private static string Cell(string text){
		return Clean(text).Replace("|", "/");
	}

	private void Write(string text){
		try{
			File.AppendAllText(path, text);
		}catch(System.Exception){
			// The report must never break a game.
		}
	}
}
