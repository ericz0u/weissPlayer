# Planning checklist (strategist)

Work through this each turn before writing the plan.

## Read the game
- Damage race: how much more damage can each side take (the state gives it)? Who is ahead, and can either side be finished next turn?
- Opponent: what's on their board and what its text does, what they showed earlier (your notes and the log), how much stock they have for counters and level 3 plays, how many climaxes are likely left in their deck.
- You: playable cards in hand (unmarked ones), stock, what you'll need next turn, deck size and refresh timing.

## Clock decision
- Clock when you need cards (low hand, missing combo pieces), when leveling up enables something important, or when you need a color in your clock.
- Don't clock when it would put you in range of the opponent's finisher next turn, or when your hand is already full of playables.
- At level 3, clocking is a real cost: only do it when the cards are worth it.

## By level
- Level 0: set up. Get searchers and brainstormers going, trade efficiently, keep enough level 0s and level 1s for the next turns. Going second, don't overextend (see principles.md).
- Level 1: your level 1 attackers and their climax combo are the main engine. Start saving stock if your level 3 plan needs it.
- Level 2: stabilize the board, use early plays if the deck has them, and set up stock and hand for level 3. Watch the opponent's clock: decide whether to leave them below level 3 range.
- Level 3: count exactly. Stock and hand for each finisher swing, healers if you're in danger, and the damage needed to win. Plan the order of attacks around the finisher.

## The plan
- Make field_plan, play_order and stock_budget concrete enough that a weaker model can carry them out step by step.
- Say in attack_plan which attacks to make in which order, and which to avoid and why.
- Update game_notes with what you learned this turn.
