# Core Loop

Gather strays with your light → lead the flock to the moonflower → harvest → the flower moves. Endless; the run ends when oil hits 0.

## World
800 x 800 units, origin top-left, y down. Walls clamp everything inside.

## Lantern
- Starts at (400,400). Max speed 220/s. Light radius 140.
- Moves by direction keys, or toward the held pointer (stops on it).
- **Flare** (press): light radius 300 for 0.6 s. Costs 4 oil, cooldown 2 s. Bats within 300 flee for 2 s. Webbed moths within 300 are freed. Ignored if on cooldown, shuttered, or oil <= 4.
- **Shutter** (hold): light radius 0. Oil drains at half rate. Moths stop following; bats cannot find them.

## Oil
Start 100, max 100. Drains 1.6/s (+0.15/s per night after the first). +3 per delivered moth.

## Moths
- Wild: drift at 40/s, random direction changes.
- Lit (within light radius, not webbed): steer to the lantern at up to 130/s and circle it at about 30. The lantern is faster, so rushing loses the tail.
- Shuttered: unlit moths slow to 15/s.
- Webbed: cannot move. Freed only by a flare; then immune to webs for 1.5 s.
- 25 at start. A new one enters from an edge every 1.0 s while fewer than 40.

## Moonflower
- Radius 50. Lit moths that touch it are delivered.
- Harvest streak: the k-th moth of a harvest scores 10 x k. So 10 moths at once = 550, one at a time = 10 each.
- The first delivery opens a 2 s window, refreshed by each delivery. When it closes the flower moves to a new spot at least 300 from the lantern, and the streak resets.

## Night (difficulty)
Every 3 harvests = next night (starts at 1).

| | Night 1 | Each night after | Cap |
|---|---|---|---|
| Bats | 1 | +1 | 5 |
| Bat speed | 90/s | +8 | 150 |
| Webs (radius 35) | 3 | +1 | 8 |

Webs are re-placed at each new night, away from the lantern and flower (at least 120).

## Bats
Chase the nearest lit or webbed moth; wander if none. Touching one (distance < 14) eats it, then the bat rests (drifts) 1.5 s. Fleeing bats move away from the lantern at 1.5 x speed. Bats enter from edges.

## Score
Sum of harvest points. See [[Tech/Architecture]] for what is sent to the portal.

Tuning: all numbers above are constants at the top of `Engine.cs`.
