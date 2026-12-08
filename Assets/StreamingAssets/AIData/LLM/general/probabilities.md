# Damage cancel probabilities

Chance that one damage instance is cancelled: at least one climax among the top N cards, where N is the damage's soul.
The game state gives you the opponent's deck size and an estimate of their unseen climaxes; climaxes in their hand or stock also count as unseen, so the real number in the deck can be lower.

| Cards left in deck | Climaxes in them | 1 soul | 2 soul | 3 soul | 4 soul |
|---|---|---|---|---|---|
| 10 | 1 | 10% | 20% | 30% | 40% |
| 10 | 2 | 20% | 38% | 53% | 67% |
| 10 | 4 | 40% | 67% | 83% | 93% |
| 10 | 6 | 60% | 87% | 97% | 100% |
| 15 | 1 | 7% | 13% | 20% | 27% |
| 15 | 2 | 13% | 26% | 37% | 48% |
| 15 | 4 | 27% | 48% | 64% | 76% |
| 15 | 6 | 40% | 66% | 82% | 91% |
| 20 | 2 | 10% | 19% | 28% | 37% |
| 20 | 4 | 20% | 37% | 51% | 62% |
| 20 | 6 | 30% | 52% | 68% | 79% |
| 20 | 8 | 40% | 65% | 81% | 90% |
| 30 | 2 | 7% | 13% | 19% | 25% |
| 30 | 4 | 13% | 25% | 36% | 45% |
| 30 | 6 | 20% | 37% | 50% | 61% |
| 30 | 8 | 27% | 47% | 62% | 73% |
| 40 | 4 | 10% | 19% | 28% | 36% |
| 40 | 6 | 15% | 28% | 39% | 49% |
| 40 | 8 | 20% | 36% | 50% | 61% |

Rules of thumb:
- The bigger the hit, the more likely it is cancelled: three 1-soul hits land more reliably in total than one 3-soul hit.
- Every cancelled instance sends its revealed cards (including the climax) to the waiting room, which makes the opponent's next refresh better for them.
- After a cancel, the climax is gone from their deck, so the next attack is slightly more likely to land.
