# v0.15 round 3 — the owner's answers to the `r2-*` decisions (2026-12-03)

Read from the review page's `answers` collection, all 26 saved. Eight change something and
eighteen keep what round 2 built. The owner's words are verbatim; the readings are the lead's and
went to the sessions in their round-3 briefs.

## Changes

| Id | The owner | The lead's reading | Session |
|----|-----------|--------------------|---------|
| `r2-pk-cd` | "Make it 10s" | The boss's Shift cooldown 8 → 10 s; the protagonist keeps 14 s. | pumpking |
| `r2-pk-volley` | "9 is too small. Make it 20, and we need to reduce the damage if hitted by multiple heads simultaneously (at a very short time frame if receive damage from multiple head, the consequent only deals 25% dmg)" | Heads 20° apart, not 9°. Per target, a head blast landing within a short window (about 0.5 s, the session's to tune and print) after another head blast has hurt that target deals 25 %. | pumpking |
| `r2-pixo-cc` | "She should immune a CC, so the bubble burst. If you think 3s immunity is too long, we can change to 2s." | The arrival bubble takes the crowd control instead of her and bursts (one crowd control only). **Kept at 3 s:** the switch cooldown is 12 s, so it is at most one blocked crowd control every 12 s, and one life keeps the soak, the shield and the burst together. | pixo-rewind |
| `r2-pixo-burst` | "After it enter its lifespan it also explode" | Left alone, the bubble bursts at the end of its 3 s (20 within 1.3 m) instead of fading. | pixo-rewind |
| `r2-pixo-figures` | (keep) "At the time the ult is formed, and all foes are knocked over, the trail and their attack paper figure shows up. When the foes rewind to the figure, it has a visual effect" | All trails and paper figures of the 3 s window appear at once when the bubble forms. A figure plays an effect in its paper colour when its body rewinds to it, then goes. | pixo-rewind |
| `r2-pixo-foesact` | "She shouldn't be invincible while rewinding. Let's grain her a 40% dmg reduction for now." | During Shift's rewind she takes hits at 60 %, and the tape never winds that damage away. Knockback and crowd control during the tape are the session's call, reported. | pixo-rewind |
| `r2-pk-towers` | (keep) "After all we'll rework on this map. Keep it current is good." | No change; the castle gets reworked later. | — |
| `r2-cleo-tesseract` | "No, the tesseract is incorrect. Let me put in this way: first, there is a camera tracing the main project position in the main realm. But its size in the blackhole is resized to 30% of the full screen. Its outliner is repeating the edge of the view with a delay of 0.1s, that has 21 (42 in total in both size) stripes, enlarging the view to 40%. So when the player is moving, the background view is updating too, but the edge also change. Then pave densely the whole screen." | See below. It replaces the flat windows, strands and porthole. | cleo |

**The tesseract, read.** A live view of the main realm, following the protagonist's position there
(inside the hole: the point the rider comes out at), drawn at 30 % of the screen. Around it are 21
stripes per side, 42 across. Stripe k shows the view's edge as it was k × 0.1 s ago, the edge pixels
drawn outward, as in the stills. The stripes grow the unit from 30 % to 40 % of the screen, and the
unit is tiled densely over the whole screen. Moving ripples the edges outward over 2.1 s. The
alternative reading (21 in all, split over the two sides) goes in the hand-off.

## Kept as built

`r2-cleo-feed`, `r2-cleo-graze`, `r2-cleo-laserline`, `r2-cleo-name`, `r2-cleo-sunshot`,
`r2-cleo-throw`; `r2-pixo-boss`, `r2-pixo-cast`, `r2-pixo-caught`, `r2-pixo-heal`,
`r2-pixo-helpless`, `r2-pixo-hp`, `r2-pixo-name`, `r2-pixo-side`, `r2-pixo-wash`; `r2-pk-home`,
`r2-pk-ladder`, `r2-pk-redraw`.

## Then: v0.16

The owner, the same message: "After this finish, turn to ver 0.16." The design is
`Docs/Tech/T60-DATA-FILES.md`.
