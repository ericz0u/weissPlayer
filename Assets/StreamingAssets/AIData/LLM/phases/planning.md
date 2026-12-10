# Planning checklist (strategist)

Work through this each turn before writing the plan.

## Read the game
- Damage race: how much more damage can each side take (the state gives it)? Who is ahead, and can either side be finished next turn?
- Opponent: what's on their board and what its text does, what they showed earlier (your notes and the log), how much stock they have for counters and level 3 plays, how many climaxes are likely left in their deck.
- You: playable cards in hand (unmarked ones), stock, what you'll need next turn, deck size and refresh timing.
- Look at compression(ratio of climaxes to cards in deck)

## Clock decision
- Clock when you need cards (low hand, missing combo pieces), when leveling up enables something important, or when you need a color in your clock.
- Don't clock when it would put you in range of the opponent's finisher next turn, or when your hand is already full of playables.
- Consider whether clocking will hurt your compression, for example if you are 1-6 and clock, the clock goes into waiting room next refresh. 
- At level 2, clocking is a real cost: only do it when the cards are worth it.

## Level 0
- Level 0: set up. keep enough level 0s and level 1s for the next turns. Going second, don't overextend (see principles.md). If you have cards that can do self damage for more resources, play those. Consider things like: 1) If your opponent does not level you, will you have level 0 playables in hand. 2) If your opponent has only 1 card in clock, maybe only field two attackers to level lock them at level 0. 3) set up for your level 1 combo if you have the bandwidth

## Level 1
- Level 1: your level 1 attackers and their climax combo are the main engine. Build resources and compress your deck. When adding cards, consider what you need for the next turn and try to loop the level 1 combo next turn if possible. 

## Level 2
- Level 2: stabilize the board, try to loop your combos and set up stock and hand for level 3. Watch the opponent's clock: If they have a finisher with high reach then consider leaving them below level 3 (2-5 or so). If the opponent has a strong board and they will benefit from keeping it, then consider trying to answer it. 

## Level 3
- Level 3: count exactly. Stock and hand for each finisher swing, healers if you're in danger, and the damage needed to win. Plan the order of attacks around the finisher. Consider the attack order, keep in mind that if the opponent has various levels on the board you can side into them (e.g. leaving the level 1 opponent last so you have the option to decide whether to front or side it). If you saw the opponent add a counter that can disrupt your finisher, consider playing around it. If the opponent is very compressed, consider whether it is worth it to decompress them with tools like a stock swap, stock shuffle, or Fumio(shuffling waiting room back to deck). 

## The plan
- Make field_plan, play_order and stock_budget concrete enough that a weaker model can carry them out step by step.
- Say in attack_plan which attacks to make in which order, and which to avoid and why.
- Update game_notes with what you learned this turn.
