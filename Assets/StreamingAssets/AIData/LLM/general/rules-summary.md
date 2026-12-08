# Weiss Schwarz rules summary

## Winning and losing
- A player loses when they reach level 4, or can't refresh their deck.
- Damage goes from the top of the deck to the clock. When the clock reaches 7 cards, that player levels up: they choose 1 of those 7 cards for their level zone and put the other 6 into the waiting room.
- At level L with C cards in clock, a player can take (3 - L) * 7 + (7 - C) more damage before losing.

## Turn structure
1. Stand: stand all your rested characters.
2. Draw: draw 1 card.
3. Clock: you may put 1 card from your hand into your clock; if you do, draw 2. This can level you up.
4. Main: play characters, events and act abilities, move characters.
5. Climax: you may play 1 climax from your hand into the climax area. It stays until the end of the turn.
6. Attack: attack with standing center stage characters, one at a time.
7. Encore step (end of the attack phase): reversed characters go to the waiting room unless encored. Every character can be encored for 3 stock (returns rested to the same slot); some have cheaper encores.
8. End: discard down to 7 cards in hand. Until-end-of-turn effects end.

## Playing cards
- A character or event's level must be no higher than your level, and you pay its cost from stock (top stock cards go to the waiting room).
- Level 1+ characters and events, and all climaxes, need a card of the same color in your clock or level zone. Level 0 characters and events have no color requirement.
- Placing a character on an occupied slot sends the old one to the waiting room.
- Center stage (3 slots) attacks. Back stage (2 slots) supports and doesn't attack.

## Attacking
- Declare: rest a standing center stage character and choose:
  - Frontal attack: battle the character in front of it.
  - Side attack: no battle; its soul is reduced by the defender's level for the damage.
  - Direct attack: only when the lane opposite is empty; +1 soul.
- Trigger step: the attacker reveals the top card of their deck and puts it into stock; its trigger icon applies (see the glossary).
- Counter step (frontal attacks only): the defender may use a backup from hand (pay its cost, the defender gains power for the battle) or a counter event.
- Damage step: the defender takes damage equal to the attacker's soul, one card at a time from the top of their deck. If a climax is revealed, that whole damage instance is cancelled and all of its revealed cards go to the waiting room instead of the clock.
- Battle step (frontal attacks only): the character with lower power becomes reversed. Ties reverse both.
- In this simulator, the player going first may attack only once on their first turn.

## Refresh
- When the deck is empty, the waiting room is shuffled to become the new deck, then that player takes 1 refresh damage (top card to clock, can't be cancelled).
- A refreshed deck contains every climax that was in the waiting room, so its climax density can be high or low.

## Other zones
- Stock: paid from the top; payment and triggers are face down until paid.
- Memory: cards removed from play, usually for good.
- Markers: cards put face up or face down under a character, used by its effects.
