# Hand-off — `stun-clip` (a stunned fighter plays its stun clip)

Branch `claude/stun-clip-b4dec6`, cut from the art line at v0.12.27 (`1875bfc`). **Not
landed:** its commits are unversioned; the integrator applies the version trio and moves
the text below into `KNOWLEDGE.md`, `Migration.md` and `HANDOFF.md`. Nothing was pushed;
`main`, `LocalTimeScale`, the main checkout and the other worktrees were not written to.

The owner's pick of 2026-11-29: "A stunned fighter: keep the frozen frame, or play the stun
clip?" — **"Play the stun clip"**.

## The rule (written before the code)

A stunned fighter still cannot act and can still be shoved. Only its pose changes.

1. **A hit-stop holds the frame on show**, as before, alone or inside a stun.
2. **A stunned fighter whose library has a clip named `stun` plays it** for the rest of
   the stun, from the first frame no hit-stop holds the body, **if at least 0.3 s of the
   stun is left then** (`CharacterController.StunClipMinSeconds`, in the body's own
   seconds). Once started it plays to the end of the stun; a hit-stop inside it holds it
   like any frame. The test is made when the pose may first move, and again after the
   next hit.
3. **A shorter stun holds the frame on show for the whole stun**, as before. A fighter
   without a `stun` clip does that for every stun: PumpKing, Sifu Pangda and Cleopastar
   today, and BOSS PumpKing.
4. **The kit's animator is not asked for a clip while the stun lasts**, as before. When the
   stun ends it picks the clip, as after any stun. That is the recovery:
   - Pixolotl: `hurt` from its flinch. Her loop was drawn from that frame and starts and
     ends on it (`RikaAnimation.md` §5), so flinch, sway and recovery read as one motion.
     After a short stun the held flinch simply runs on, as before.
   - Pomegraknight: idle, walk, jump or tornado. He has no hurt clip.
5. **A stun clip is a loop**: it stands in for a window whose length it cannot know.
   Pomegraknight's was ported as a one-shot. It now loops (one line in his scene).
   Unity's `Pome_stun.anim` had the loop flag, but Unity flagged every clip of his, `dead`
   included, so that says little.

What a hit on Pixolotl shows: the flinch at once (as before), held by the hit-stop (50 to
150 ms for a player); then, if the stun lasts, the dazed sway; then the recovery.

**Why 0.3 s.**
- Her loop runs at 10 frames a second, and three frames are the fewest that read as a sway.
  One or two frames read as a twitch, and they flicker: the loop's frames are a little
  paler than the flinch they were drawn from (`RikaAnimation.md` §5).
- A player is held 50 to 150 ms by the hit-stop. So a 0.1 s stun (the default for a
  20-damage hit) is spent inside it, and no stun under about 0.35 s starts the loop. Those
  keep today's look, the flinch held, which reads as a jolt. The held part is at most
  0.3 s after the hit-stop: long enough to read as an impact, too short to look like a
  frozen game.
- Pomegraknight's clip steps every 0.1 to 0.12 s, so the same number gives him three
  frames too.

**Not changed:** foes (`BaseFoe`) still hold their frame through a stun (`FOES.gdd` §3).
Their bodies have no stun clip yet; if one is drawn, the same rule fits `BaseFoe`. That is
not done here.
