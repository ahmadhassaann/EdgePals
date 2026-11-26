# EdgePals - Game Design Document

> **Read this first in every session.** It is the single source of truth for *what the
> game should become* and *how far it has got*. `CLAUDE.md` holds the working rules,
> `DEVELOPMENT.md` explains how the existing code works. When a module is finished,
> update section 2 (Status) and section 16 (Decision log) before stopping.

Last updated: 2026-10-05

---

## 1. Vision

A bright, cute, lightweight 3D pet racing game for children aged 7-12. Four pets race
across a toy-like world that **changes as they run**: a sunny meadow turns into a river with
waterfalls, then snowy peaks, a golden desert with toy pyramids, and a warm glowing volcano.
Pets dodge, jump, slide, grab Paw Coins and Stars, and use friendly power-ups.

Design pillars:

1. **Cute first.** Every screen should make a child smile. Rounded shapes, soft colours,
   happy pets, bouncy reactions.
2. **Fair and learnable.** Every track is validated to be completable. Same seed = same race.
   Winning comes from playing better, never from paying or luck.
3. **Light and smooth.** Stable 30 FPS on a Vivo Y20 (4 GB, Helio P35 / PowerVR GE8320), 60 on stronger
   phones. Small download. Looks come from art direction and cheap shaders, not polygons.
4. **Safe.** No violence, no scary imagery, no gambling, no loot boxes, no chat, no dark
   patterns, few or no ads (see `CLAUDE.md`).
5. **Edge-ready.** The game is also the workload for the Edge Computing semester project.
   Gameplay stays deterministic and is cleanly separated from the simulated edge layer.

---

## 2. Status - what is done and what remains

Legend: `[x]` done, `[~]` partly done, `[ ]` not started.

### Done (Modules 1-4)

- [x] **M1 Foundation**: bootstrap, service locator, game state, async scene loading,
  settings (PlayerPrefs), crash-safe JSON save, logging, pooling, project setup tool.
- [x] **M2 Pet controller**: auto-run, 3 lanes, swipe/keyboard/mouse input, jump (solved
  gravity), slide, input buffering, animation reactions.
- [x] **M3 Track and obstacles**: seeded track assembly, streaming + pooling, 4 obstacle
  kinds (fence, flower arch, crate, bouncy toy), Paw Coins and Stars, checkpoints, finish
  line, fairness validator (runs at race start, also on device).
- [x] **M4 Race and AI**: countdown, 3 AI rivals (Easy/Normal/Skilled), live standings,
  sub-frame photo finish, friendly catch-up (rivals only), results table, restart.
- [x] **Content generated** (2026-10-04): 5 scenes, configs, prefabs, Sunny Meadow track.
  `Tools > EdgePals > Build Everything (Modules 1-4)` regenerates everything.

### Current state of the look

P02 gave Race01 the Sunny Toybox look with generated art only: toon shading, curved world,
gradient sky, fog, hills, clouds, dressed meadow, rounded obstacles, paw coins, glowing stars.
P04 replaced the placeholder puppies with Biscuit, Luna, Clover and Pepper: custom Shiba-style
chibi pets with fur shells, expressive faces, springy ears and tails, and their own handling.
P05 added five power-ups in see-through bubbles and a signature move per pet, with their
effects (shield bubble, rainbow trail, speed lines, magnet arc, paw springs, coin tint).
Test keys until the HUD exists: 1-5 give a power-up, 6 charges the signature, E/Enter or a
double tap fires it.
P06 made races travel between worlds: Race01 now plays **Sunny Splash** (Meadow, a bridge into
the Splashy River with waterfalls and a run behind a waterfall curtain, a flower gate back to
the Meadow for the finish). Sky, fog, light, scenery and weather blend over ~3 s at each gateway.
P07 added Frosty Peaks, Golden Desert and Glow Volcano, and 17 tracks covering every cup round
plus the Grand Tour through all five worlds (Race01 can race any of them; P08 adds the menus).
P08 added the game structure: five Grand Prix cups of three rounds (points carry over,
podium, trophies), Single Race, and Endless Adventure (3 hearts, rotating worlds, rising
speed), plus scoring with combos. Until the menus exist: F5 starts a cup (Shift+F5 picks the
next cup), F6 an Endless run, F7 a single race; Enter, Space or a tap skips a results card.
P09 added the race HUD: a big 3-2-1-GO countdown with the pet's head, place badge (number +
medal shape + colour), progress bar with world icons, flags and every pet's head, rolling
score with "+40 Perfect!" popups, combo badge, paw speedometer, coins (flying to the counter),
stars, power-up ring timer + shield slot, the big signature-move button, round and cup points,
Endless hearts, pause menu (Play, Restart, Settings, Home), FINISH banner with confetti, and
"Luna passed you!" callouts.
P10 added the whole menu flow: a loading screen with the logo and a pet running across the bar;
the main menu (the chosen pet on a toy podium in the meadow; Grand Prix, Quick Race, Endless,
Friends/Stickers/Trophies (P11/P12 made these real), Wardrobe, Settings; coin and star
counters); pet select (3D turntable, Speed/Agility/Jump as paws, signature move, locked pets as
silhouettes with what unlocks them); cup and track select with Easy/Normal/Hard bots; the
wardrobe (28 items in six tabs, tried on the 3D pet, bought with Paw Coins); a Results scene with
the pets on a podium, the score breakdown and coins flying into the counter (Next Round / Race
Again / Menu, and a cup page with the trophy); settings; how to play; credits; and the parent
area behind an adult gate. The game plays from launch to race and back without the Console.
P11 turned Friends into online multiplayer (once a parent switches it on): make a room with a
word code, join by tapping the code, or Quick Race; a lobby with four places, pets, Ready and
emotes; races with up to 4 children where computer pets fill the rest; cups across rounds.
P12 added progression: a "Today" panel (3 daily missions, Paw Level, P-A-W-S letters, daily
gift), the sticker album, the 3D trophy shelf, golden paws on every track, pet levels, rewards
on the results screen, celebration pop-ups, and an Endless ghost of the personal best.
P13 added music for the menu, each world and the results, jingles, a full set of cute sound
effects and pet voices, live volume steps, and a buzz on stumbles and at the finish.

### Remaining - executed through master prompts

The build order is the master prompts in `_TempPlanning/MasterPrompts/` (start with
`00_README.md`; design reasoning in `00_MASTER_PLAN.md`; rules in `00_GLOBAL_RULES.md`).
Run one prompt per session, in order. Mark each one here when it is done.

- [x] P01 Housekeeping and foundations (cleanup, quality tiers, RaceEvents hub, racer ids, debug overlay) - done 2026-10-05
- [x] P02 Visual foundation (toon shaders, curved world, palette, sky, fog, blob shadows) - was M5 - done 2026-10-05
- [x] P03 Free asset download and import pipeline - was M6 - done 2026-10-06 (Kenney Nature Kit, Kenney Platformer Kit, KayKit Forest)
- [x] P04 Cute fluffy pets (fur shells, expressions, own stats) - was M7 - done 2026-10-06
- [x] P05 Power-ups and signature moves - was M8 - done 2026-10-06
- [x] P06 World system + smooth transitions + River world - was M9 - done 2026-10-07
- [x] P07 Snow, Desert and Volcano worlds - was M10 - done 2026-10-07
- [x] P08 Game modes: Grand Prix cups (3 rounds), Single Race, Endless; scoring - was M11 - done 2026-10-08
- [x] P09 Race HUD (score, speed, coins, power-up timer, position, combo, round) - done 2026-10-09
- [x] P10 Menus, pet select, wardrobe, settings, parent gate, localization - was M12 - done 2026-10-09
- [x] P11 Online multiplayer (room codes, quick race, bots fill) - done 2026-11-13 (local test mode verified; Relay needs the UGS dashboard steps in DEVELOPMENT.md section 21)
- [x] P12 Progression and hooks (missions, stickers, trophies, unlocks) - was M13 - done 2026-11-13
- [x] P13 Audio - was M14 - done 2026-11-13 (all CC0, 3.1 MB in the build)
- [x] P14 Edge Computing simulation layer (semester-critical, can move earlier) - was M15 - done 2026-11-23
- [x] P15 Juice, tutorial, onboarding - was M16 - done 2026-11-24 (Puppy School, juice, Calm / Big HUD / Tap buttons)
- [x] P16 Performance pass + Android build (Vivo Y20) - was M17 - done 2026-11-24: build pipeline (dev APK, release AAB, release size-check APK), adaptive quality, frame pacing, shader stripping and warm-up, physics layers, perf probe and auto-run. Measured on the Vivo Y20: 30 FPS cap held in every world and Endless, memory flat at ~255 MB, cold start 5.0-6.6 s, race load 0.3 s, release APK 50 MB (section 15, "Measured (P16)"; DEVELOPMENT.md section 26). Not measured on a stronger phone (none available)
- [~] P17 Release preparation (Google Play Families) - was M18 - **built 2026-11-25**; the release build (50.4 MB, owner's logo and icon) installs and runs on the Vivo Y20 with no Friends, no Language tile, no development label. Waiting for the owner's steps: upload key and signed AAB, hosted privacy policy, Play Console forms, internal test, QA checklist. Done: release-only features (no online play, finished languages only, no player data collection), version 1.0.0 (code 10000), Biscuit app icons, no Unity splash, complete credits, and the release pack in `_TempPlanning/Release/` (policy checklist with sources, privacy policy, store listing, QA checklist, signing and internal-testing steps). DEVELOPMENT.md section 27

Section 15's M-numbered table below is the original roadmap; the P-prompts supersede it
where they differ.

### Known issues / housekeeping

- Android Build Support module is **not installed** in Unity 6000.3.23f1. Editor play works;
  device builds need it (Unity Hub > Installs > Add Modules).
- In-editor GC measurements include ~390 B/frame of Editor/test-runner overhead (measured
  before GO with nothing moving); race code adds no measurable steady allocation. Confirm the
  true 0 B/frame on a development build in P16.
- Urdu is a placeholder table ("TODO(ur): ...") until translated; Fredoka has no Urdu glyphs, so the
  translation will also need an Urdu-script font (OFL, e.g. Noto Nastaliq Urdu) as a TMP fallback.
- Collectibles bob with absolute `Time.time` (see the P09 decision log entry); still open.
- A Windows development build allocates ~80 B/frame while racing even offline (development
  player overhead; online play adds ~3 B/frame of Netcode send hashing). Measure a release
  build on the Vivo Y20 in P16.
- Online play on real phones needs the Unity Gaming Services steps in DEVELOPMENT.md section 21
  (Authentication, Relay and Lobby enabled for the linked Unity Cloud project).
- Race01's worst frame is 97 draws without golden paws (budget 100); a session race can add up
  to 4 (two paws, the letter and its text) while they are on screen. Re-measure in P16.
- Two older PlayMode tests depend on editor frame timing and can fail late in a long full
  run on a busy PC, then pass when rerun: `Race01_RaisesIdentifiedEvents_AndReplaysIdentically`
  (AI decisions use frame time) and the P11 online smoothness check (now logs each jump's timing
  when it happens). Neither touches the edge layer. Make AI decisions frame-rate independent in P16.
- P16: Endless on the Vivo Y20 had 3 frames over 50 ms in 5 minutes when it ran after 11 minutes
  of races; a fresh 5-minute rerun had none (longest 33.7 ms). Not reproduced, so the cause is
  unknown (most likely phone background work). The probe now logs hitch times (`hitchList`) to
  catch it if it comes back.
- P16: every scene's first frame takes 150-630 ms on the Vivo (first GPU upload after loading). It is
  hidden by the loading overlay. Hiding it better (or prewarming the next scene's meshes) is polish.
- P16: the main menu makes 8.4 KB of garbage per frame in the development player (races 200-850 B).
  Harmless with incremental GC, but worth a look before release.
- P16: Android builds cannot be made from Claude's sandboxed shell (Gradle needs a loopback
  socket); build from the Editor menu. adb install and the perf runs work from the shell.
- P16: the PC stand-in Endless 5-minute capture is invalid (the window lost focus and the player
  paused). The phone capture replaces it.
- P16: the Windows development player reports 180-290 B of garbage per frame while racing,
  measured by its own profiler. The editor tests show the game code adds 0 B over the baseline,
  so this is the development player's own overhead. Confirm with a release build on the device.
- P16: the first PC perf run (before the fix below) used the normal save file, the same one the
  editor uses. It banked 5 races of coins into that profile and overwrote its `.bak`. Perf runs now
  use `edgepals_perfrun_save.json`.
- P15 acceptance "Low tier >= 30 FPS": confirmed on the Vivo Y20 in P16 (29.8-29.9 FPS in every
  world with all juice on). In the editor the juice adds 0 B/frame over the race's own baseline, its particles
  share one draw call (max 128 alive, halved on Low), and the prop wobble and butterflies are off
  on Low.
- P15 coin magnetic snap covers the last 1 m, not the brief's 0.3 m (0.3 m is a single frame at race
  speed, so it would be invisible). It only bends coins in the pet's own lane and height, so it
  never changes what is collected.
- `Art/Materials/Progression/M_HuntLetterRim.mat` is unused since the letter was simplified;
  delete it from the Unity Project window.

---

## 3. Audience and safety rules

- Primary: children 7-12. Also understandable for families and younger siblings.
- Minimal reading: icons plus 1-3 word labels. All text localizable from day one.
- Never rely on colour alone - every state also has an icon, shape or animation.
- Large touch targets (minimum ~12 mm), large rounded buttons.
- Fire/volcano and Egypt themes must stay **friendly**: warm glow, smiling sphinx, bouncing
  rocks. No danger, burning, mummies, curses, skulls or scary sounds.
- No attacking or hindering other racers. Power-ups only help your own pet.
- No randomized paid rewards. Power-up contents are visible before pickup (not a lottery).
- Google Play **Families** policy compliance is a release requirement (M18).

---

## 4. Core loop

```
Choose Pet -> Start Race -> Run through 2-3 worlds -> Dodge / Jump / Slide
-> Collect Paw Coins and Stars -> Use power-ups -> Finish
-> Earn rewards -> Customize pet -> Unlock pets / tracks / outfits -> Race again
```

---

## 5. Visual direction - "Sunny Toybox Adventure"

### Why most mobile games look good while staying light

They use **strong art direction + cheap rendering tricks**, not detail. EdgePals will do
the same:

| Technique | Effect | Cost |
|---|---|---|
| Custom toon shader (2-band soft light + rim light) | Instantly "cartoon" and cute, unifies assets from different packs | Very low |
| Gradient palette texture (one small atlas per world) | Every prop samples one 256-512 px texture; perfect batching | Very low |
| Curved-world vertex bend | Track bends away at the horizon; hides streaming edge, looks playful | Very low |
| Distance fog matched to sky colour | Depth and softness, hides pop-in | Very low |
| Gradient sky (shader, no skybox cubemap) | Pretty sky that can blend between worlds | Very low |
| Blob shadows under pets on the Low tier | Grounds characters without real-time shadow maps | Very low |
| Scrolling-UV water, waterfall, lava | Lively animated surfaces with no simulation | Low |
| Small camera-attached weather particles | Snow, sand, leaves, embers - under 150 particles | Low |
| Squash/stretch, dust puffs, sparkle pops | "Juice" that makes it feel alive | Low |

### Palette

Sky blue, mint, sunshine yellow, coral, lavender, warm caramel brown (from `CLAUDE.md`),
plus a per-world accent palette (section 6). Saturated but controlled; avoid pure black and
pure white in large areas.

### Rendering rules

- One shared toon shader family (opaque, foliage-sway, water, emissive-glow) written in
  HLSL for URP. No extra packages.
- World colours come from **global shader properties** (`Shader.SetGlobal*`), so changing
  world blends one set of values instead of swapping materials.
- SRP Batcher compatible materials; GPU instancing for repeated props.
- Low tier: no real-time shadows, no post-processing, blob shadows, half-res particles.
  High tier: one soft real-time shadow, optional light bloom.
- Camera: slightly elevated behind-the-pet view, gentle FOV kick on speed boosts.

---

## 6. Worlds (biomes)

Each world is a `WorldTheme` ScriptableObject: palette, sky gradient (top/horizon),
fog colour and distance, sun colour and angle, ambient colour, weather effect, music
stem, segment library (ground + props), and obstacle **skins**.

**Gameplay rules are identical in every world.** Worlds re-skin the four validated obstacle
kinds (Jump / Slide / ChangeLane / Timing) so the fairness validator keeps working unchanged.

| # | World | Look | Obstacle skins (Jump / Slide / Lane / Timing) | Weather and signature feature |
|---|---|---|---|---|
| 1 | **Sunny Meadow** | Green hills, flowers, picket fences | Toy fence / flower arch / wooden crate / bouncy ball | Drifting petals, butterflies |
| 2 | **Splashy River** | Riverside path, lily pads, waterfalls in background, wooden bridges | Log / hanging vines / mossy rock / rolling barrel | Spray mist near falls; run past/behind a waterfall |
| 3 | **Frosty Peaks** | Snowy hills, pine trees, ice crystals, cosy cabins | Snow ridge / icicle arch / ice block / rolling snowball | Gentle snowfall, sparkle on snow |
| 4 | **Golden Desert** (toy Ancient Egypt) | Sand dunes, toy pyramids, palm oasis, smiling sphinx statue | Sand pile / stone archway / sandstone block / tumbling pot | Light sand drift, heat shimmer (cheap) |
| 5 | **Glow Volcano** | Warm orange rock, glowing rivers below the path, crystal lights | Rock step / glowing archway / basalt block / bouncing ember-rock | Floating warm sparks; lava glows but never threatens |
| 6 | *(later)* Candy Clouds / Starry Night | Reward world | - | - |

### Smooth world transitions

```
... world A segments ... | GATEWAY segment | ... world B segments ...
                              (bridge / ice tunnel / sand gate / warm cave)
```

1. A **gateway segment** (no obstacles, a few coins) marks the border, e.g. a bridge into the
   river, an ice tunnel into the snow, a sand gate into the desert, a cave into the volcano.
2. While the leading camera crosses the gateway, a `WorldBlender` lerps the global
   palette, sky, fog, sun and ambient from world A to world B over ~3 seconds
   (smoothstep, distance-driven so it is frame-rate independent and deterministic).
3. Weather particles cross-fade (A fades out, B fades in). Music cross-fades by stem.
4. Segments already streamed keep their world; new segments spawn from world B's library.
   No scene load, no hitch.

As built (P06): distant scenery changes by the old world's backdrop sinking below the horizon
while the new one rises; `WorldChanged` fires once per gateway, at its middle. Splashy River:
riverside sand path with plank boardwalks, the river on the right with lily pads, ducks, frogs,
reeds, rocks, a canoe and jetties, waterfall cliffs behind it, and one run *behind* a waterfall
curtain under a rock overhang. Bridge gateway into the river (water-drop sign), flower gate back
to the meadow (flower sign).

---

## 7. Races and tracks

### Length and structure

- Target race length: **~90 seconds** (was 67 s). About 1000 m at ~11 m/s average.
- **3 worlds per race** (~30 s each) with 2 gateways. Long enough to enjoy each world,
  short enough that the change stays exciting.
- Difficulty ramps across the race: VeryEasy -> Easy -> Moderate -> Exciting, as today.

### Track list

As built (P07) - `Data/Tracks/TrackCatalog.asset`, one track per cup round (00_MASTER_PLAN.md
section 3.1). Single-world and two-world tracks are 860 m, about 80 s; all seeded and validated.

| Track asset | Name | Worlds | Used by |
|---|---|---|---|
| Track_Meadow_01 | Meadow Dash | Meadow | Sunny Cup R1 |
| Track_Meadow_River_01 | Splash Ahead | Meadow -> River | Sunny Cup R2 |
| Track_River_Meadow_01 | Home by the Meadow | River -> Meadow | Sunny Cup R3 |
| Track_River_01 | Riverside Run | River | Splash Cup R1 |
| Track_River_Snow_01 | Into the Frost | River -> Snow | Splash Cup R2 |
| Track_Snow_Meadow_01 | Spring Thaw | Snow -> Meadow | Splash Cup R3 |
| Track_Snow_01 | Frosty Trail | Snow | Frost Cup R1 |
| Track_Snow_Desert_01 | Snow to Sand | Snow -> Desert | Frost Cup R2 |
| Track_Desert_Snow_01 | Sand to Snow | Desert -> Snow | Frost Cup R3 |
| Track_Desert_01 | Pyramid Path | Desert | Sand Cup R1 |
| Track_Desert_Volcano_01 | Sunset Glow | Desert -> Volcano | Sand Cup R2 |
| Track_Volcano_Desert_01 | Warm Winds | Volcano -> Desert | Sand Cup R3 |
| Track_Volcano_01 | Glow Valley | Volcano | Fire and Ice Cup R1 |
| Track_Volcano_Snow_01 | Fire and Ice | Volcano -> Snow | Fire and Ice Cup R2 |
| Track_GrandTour_01 | Grand Tour | Meadow -> River -> Snow -> Desert -> Volcano (1640 m, ~152 s) | Fire and Ice Cup R3 |
| Track02_SunnySplash | Sunny Splash | Meadow -> River -> Meadow (950 m, ~88 s) | Race01 default, Single Race |
| Track01_SunnyMeadow | Sunny Meadow | Meadow (740 m) | Balance and test track |

Every track keeps a fixed seed (deterministic) - children can learn it and the Edge
experiments get a reproducible workload.

---

## 8. Pets

### Roster

The player picks one; the other three become the rivals (replacing today's recoloured
copies). AI difficulty stays a separate `AiProfile`, so any pet can be Easy/Normal/Skilled.

| Pet | Look | Style | Strength | Trade-off | Signature move |
|---|---|---|---|---|---|
| **Biscuit** (mascot) | Brown fluffy puppy, floppy ears | All-rounder | Balanced everything | None | **Happy Bark** - a bubble shield plus 5 bonus coins |
| **Luna** | Lavender-grey cat, curly tail | Agile | Faster lane change, shortest stumble | Slightly slower acceleration | **Cat Dash** - 0.08 s lane hop + 0.4 s immunity |
| **Clover** | Cream bunny, big ears | Jumper | Higher, floatier-looking jump, bigger jump input buffer | Slightly slower slide recovery | **Super Hop** - next jump clears crates |
| **Pepper** | Spotty coral-and-white puppy | Sprinter | Highest top speed | Longer stumble recovery | **Mini Zoomies** - 1 s of Zoomies (immune) |

Signature moves charge by collecting Paw Coins (20 coins; Mini Zoomies 40, see the decision
log) and are triggered by a big on-screen button (P09), a double tap, or E/Enter. They follow
the same fairness rules as power-ups.

### Stat model - fair by construction

Stats live in a `PetDefinition` ScriptableObject and modify `RunnerTuning`. The track
validator proved fairness using `TrackConfig` values, so **pet stats may only ever make a
pet faster to react than the validated numbers, never slower**:

| Stat | Allowed range | Why |
|---|---|---|
| Top speed | 0.98x - 1.02x of base, always <= `TrackConfig.MaxForwardSpeed` | Row spacing is validated at max speed; module 4 measured that big pace gaps decide races, so differences stay small |
| Acceleration / stumble recovery | +-20% | Changes feel, not validity |
| Lane change duration | <= validated `LaneChangeDuration` | Quicker is always safe |
| Jump airtime | exactly `JumpDuration` (gravity is solved); height may vary | Airtime is what the validator spaces rows with |
| Slide duration | <= validated `SlideDuration` | Same reason |
| Input buffers, coin pickup radius | free | Assistive only |

Each pet should win roughly equally often in simulated races. Re-run the module 4 balance
simulation after M7 and record results in the decision log.

### Customization (M13)

Cosmetic only - hats, collars, scarves, colour patterns, trails - bought with Paw Coins
earned in play. No stat changes, no real money.

---

## 9. Power-ups

Power-ups appear as floating **paw bubbles** placed as track data (seeded, deterministic).
The icon inside is always visible - no random contents. They only help the collecting pet.
AI rivals collect and use them too (per profile skill).

| Power-up | Effect | Duration | Fairness rule |
|---|---|---|---|
| **Zoomies** | +18% speed, wind lines, FOV kick, obstacles bounce harmlessly away | 3 s, +1 s shielded slow-down | Speed exceeds validated max, so the pet is obstacle-immune for the whole boost |
| **Bubble Shield** | Absorbs one stumble with a cute pop | Until used / 15 s | Only removes a penalty |
| **Paw Magnet** | Pulls coins from all lanes | 6 s | Coins only |
| **Spring Paws** | Next 3 jumps are higher and clear crates | 3 jumps or 10 s | Only adds escape routes |
| **Double Coins** | Coins count x2 | 8 s | Coins only |

Rules:
- Max one active timed power-up plus one shield. A new pickup replaces the timer (a Zoomies
  cut short still gets its shielded slow-down). Timers run on race time, so pause pauses them.
- Power-up bubbles sit in validated safe lanes, never forcing a risky move: the lane must be
  safe in the obstacle rows on both sides, at least half a reaction distance from either row.
  The validator checks this at race start, like the track.
- Every racer pops its own copy of a bubble or coin, so a rival never takes one away from the
  child. Rivals' pickups are invisible to the child; they only charge that rival.
- Rivals use their signature move as a rescue on a row they were about to fumble (Mini
  Zoomies: at the next row), past a per-profile skill roll (Easy 0.45, Normal 0.7, Skilled 0.95).
- Each pickup, start, end, shield pop, signature ready and signature use raises a **race
  event** (an Edge task source, section 13).

As built in P05 (Sunny Meadow, 740 m): 7 bubbles per race, none in the first two segments.
Signature balance (model, 10k races): Biscuit 26.4%, Luna 22.6%, Clover 24.6%, Pepper 26.5%.

---

## 9b. Game modes, cups and scoring (as built in P08)

**Grand Prix** - a cup is three rounds in different worlds. Points per round: 1st 10, 2nd 7,
3rd 5, 4th 3, and +1 for collecting every star on the track. Between rounds a results card
(podium + cumulative standings) shows for 5 s, or less if the child taps Continue. After round
3: the cup podium and trophies by overall place - Gold, Silver, Bronze, and a participation
ribbon for 4th (everyone gets something). Ties go to the better last-round finish. Rewards:
the Paw Coins collected in the races plus a trophy bonus (Gold 50, Silver 30, Bronze 20,
Ribbon 10) go into the save.

| Cup | Round 1 | Round 2 | Round 3 | Unlocked by |
|---|---|---|---|---|
| Sunny Cup | Meadow Dash | Splash Ahead (Meadow -> River) | Home by the Meadow (River -> Meadow) | start |
| Splash Cup | Riverside Run | Into the Frost (River -> Snow) | Spring Thaw (Snow -> Meadow) | Sunny Cup |
| Frost Cup | Frosty Trail | Snow to Sand | Sand to Snow | Splash Cup |
| Sand Cup | Pyramid Path | Sunset Glow (Desert -> Volcano) | Warm Winds (Volcano -> Desert) | Frost Cup |
| Fire and Ice Cup | Glow Valley | Fire and Ice (Volcano -> Snow) | Grand Tour (all five, ~152 s) | Sand Cup |

**Single Race** - one race on any track; points use the same table (for the results card).

**Endless Adventure** - solo, no finish line. Worlds rotate about every 45 s through their
gateways (Meadow -> River -> Snow -> Desert -> Volcano -> ...), the base speed rises 1% every
20 s up to the validated top speed, and the segments come from validated pairs (the seam check
of the track validator), seeded per run. 3 hearts: a stumble costs one, a Bubble Shield saves
it. At 0 hearts the pet sits down for a rest (a cute "tired" pose) and the results show
distance, score, coins and best combo. Ghost of personal best: done in P12 (own file).

**Score** (never affects placing): 1 point per metre, Paw Coin 10, Star 100, power-up bubble
25; style - clean obstacle pass 20, perfect jump/slide (started in the last 25% of its window,
still clean) 40, near miss (lane change out of a blocked lane within 0.3 s of it) 30. Combo:
every style event is a step - x2 at 3 steps, x3 at 7, x4 at 12, x5 at 20 - and a stumble
resets it to x1. The combo multiplies style and coin points. The "Paw Level" mission bonus
(P12) multiplies everything through `ScoreTracker.BonusMultiplier`.

## 11b. Online multiplayer (as built in P11)

One extra mode beside the offline ones (Grand Prix, Quick Race and Endless against computer
pets are unchanged and never start any networking). Home > **Friends** opens it, but only after
a parent has switched online play on in the parent area; otherwise a card asks the child to
fetch a grown-up.

**Ways in:** *Make a room* (shows a word code such as `SUNNY-CAT-42`), *Join a room* (tap the
code: a 4x4 grid of first words, a 4x4 grid of animals, then two digits - nothing is typed),
and *Quick Race* (any open public room of the same game version, or a new one; starts after
20 s or when 4 children are in, computer pets fill the rest).

**The room:** four places, each showing the pet, a generated nickname ("Brave Bunny 12"), a
Ready tick and the last emote. A child changes pet with arrows (each pet at most once per
room) and taps Ready. The host picks Cup or One Race, which cup or track, and the computer
pets' level, then Start. Emotes: wave, heart, thumbs-up, laugh - at most one every 2 s. There
is no chat, no voice, no free text and no names.

**In the race:** everyone starts together (the host sends the settings, the seed and a start
time; every phone runs the same countdown). Each phone runs its own pet, so swipes respond
instantly; other children's pets are shown from small updates 12 times a second, drawn 100 ms
behind so they move smoothly. Pickups are each child's own. The host runs the computer pets,
checks each finish is plausible, decides when the race is over and sends the one official
result, so every phone shows the same places and the same cup points.

**When someone leaves:** a child who drops out mid-race is taken over by a computer pet from
where their pet was (within a few seconds). If the host leaves, the race ends at once with
"Race ended - well done!" and everyone keeps the coins and stars they collected.

**After a race:** the host moves everyone on (Next round, or Back to room); the others see
"Waiting for the host". Menu leaves the room.

**Data and safety:** anonymous Unity Gaming Services sign-in (a random player id, no account,
no email, no personal data), Relay so phones never see each other's IP addresses, rooms
filtered by game version. Nothing a child types or says ever reaches another child.

**Service limits (free tier, to re-check before release):** Relay and Sessions are free up to
a monthly allowance of concurrent users and bandwidth. A room is 4 players at about 1 KB/s
each, well inside it. Without a linked Unity Cloud project the game uses a local test mode
(same computer or same Wi-Fi), which is what the automated tests use.

---

## 10. Progression and economy (as built in P12)

Lots of reasons to come back - collecting, unlocking, improving, playing with friends -
without pressure, randomness-for-reward or spending. All numbers live in ScriptableObjects
under `Data/Progression` (tunable without code).

**Per race (RewardTable):** coins = the coins picked up + a place bonus (25/18/12/8) + a
score bonus (1 per 250 points, at most 40). Up to **3 stars**: finishing, collecting every
star on the track, finishing in the top 2. Pet XP: 20 for finishing + 20/15/10/5 by place
(Endless: by distance), at most 80. A finished cup adds the trophy bonus (10/20/30/50) and a
trophy sticker. Results show it all in a reward panel.

**Unlocks (UnlockRuleSet):** Biscuit free; Luna after the Sunny Cup; Clover at 15 stars;
Pepper after the Splash Cup. Each cup opens when the one before it is finished. A pop-up
celebrates every new pet and cup; pet select and the trophies screen show how to unlock
(icon + short words + progress).

**Daily missions:** 3 a day from a pool of 17 (jump, slide, coins, power-ups, top 2,
perfect actions, stars, close dodges, races, a cup round in a given world), picked from the
date so everyone gets the same three and a restart never changes them. Rewards: coins (and a
world sticker for the cup-round missions). Finishing all three raises the **Paw Level**
(+0.1 score multiplier, up to x2 at level 10) - P08's score hook. **No streaks: missing days
loses nothing**; a new day just brings new missions.

**Daily gift:** one fixed gift per day from a 7-day cycle (coins, or coins + a sticker),
shown before it is opened - never random. Opened from the "Today" panel.

**Sticker album:** a page per world (2 golden paws per track starting in that world + a
mission sticker), a Trophies page (one per cup) and a Treasures page (the letter hunt and 4
gift stickers) - 7 pages, 49 stickers. Completing a page gives a wardrobe item. New stickers
are "stuck in" with a bounce the first time the page is opened. Empty spots show where the
sticker comes from.

**Golden paws:** 2 per track, planned from the track seed in fair spots (a long gap between
obstacle rows, a lane safe on both sides, away from power-up bubbles; checked by the track
validator). Only the child's pet picks them up; a paw already found is not shown again.

**Letter hunt (P-A-W-S):** at most one letter per race; letters found stay found (missing
ones simply carry over, across weeks) and the full set gives 150 coins + an exclusive
sticker, once per week.

**Pet levels 1-20:** XP from racing that pet; rewards are fur colours and victory dances
only. **Stats never change.**

**Trophy shelf:** a wooden shelf on the menu stage with each cup's best trophy (gold, silver,
bronze, or a ribbon), with a card per cup saying which (icon + word).

**Endless best:** personal best score and a ghost of that run (distance and lane 4x a
second, ~5 bytes a sample, in its own file - never the main save); the next Endless run shows
it as a soft lavender paw to race.

**Saving:** everything goes through `ProfileService` and is saved at safe points (end of a
race, menu actions, app pause/quit). Save version 3 with migration; a corrupt save gives a
fresh profile and keeps the broken file aside.

**Forbidden-list check (P12):** no loot boxes or gacha (every reward is fixed and shown);
no energy or timers (nothing counts down, nothing expires); no streak loss (missing days
loses nothing; letters carry over); no paid items (coins are only earned in play; nothing
in the game costs money); no push notifications; no limited-time pressure.

---

## 11. UI / UX

Screens: Main Menu, Pet Select, Track Select, Race HUD, Pause, Results, Shop/Wardrobe,
Settings, Parent area (behind a simple adult gate). Built in P10 - see DEVELOPMENT.md section 20.

Pet unlocks (by playing, never sold): Biscuit free; Luna after 1 race; Clover at 10 stars;
Pepper with a cup trophy (bronze or better). Wardrobe: hats, glasses, scarves/collars, fur
colours, trails and victory dances - 40 to 200 Paw Coins, a few also need stars. Cosmetic only.

HUD: position badge (number + medal icon), progress bar with world icons, coin counter,
power-up slot, signature-move button, pause. Big countdown "3-2-1-GO!".

Rules: icon + short word, large rounded buttons, high contrast, localization table from the
start (English first; Urdu and others later), safe-area aware for notches.

### Onboarding and accessibility (as built in P15)

- **Puppy School** (the tutorial): a ~30 s Meadow race with no rivals. The first time each move
  is needed, the game slows to 30% and a ghost hand shows the swipe; right at the obstacle it
  almost stops and waits for the child. Lessons: change lane, jump, slide, coins, Zoomies, the
  signature move, finish. It starts by itself on first launch, can be skipped, and can be
  replayed from Settings. It gives no rewards and has no results screen.
- **First real race:** Easy rivals and twice the friendly catch-up (rivals only). First-time
  power-up hints appear once per power-up, ever.
- **Settings:** Calm (reduce motion: no shakes, flashes, slow motion or camera swings), Big HUD
  (1.2x), Tap buttons (on-screen left / right / jump / slide, mirrored for Left hand), Left hand.
- **Juice:** see DEVELOPMENT.md section 25. Every effect is pooled and tier-scaled, and adds no
  per-frame garbage.

---

## 12. Audio (as built in P13)

Cheerful, light and memory-cheap: **3.1 MB of sound in the build** (target 15 MB). All
CC0, recorded in `Assets/ThirdParty/LICENSES.md` and the in-game credits.

**Music** (looping, streamed): menu - *Happy Clappy Loop* (piano); Sunny Meadow - *Joyfully*;
Splashy River - *Sunrise Over Water*; Frosty Peaks - *Happy synths* (bells); Golden Desert -
*Desert Loop*; Glow Volcano - *Tropical Loop* (warm island drums, never scary); results -
*Jump*. Each world's music cross-fades into the next over a gateway; Zoomies speeds the music
up by 3%. Jingles (Kenney Music Jingles) for the finish, a win, the cup podium, and unlocks /
level-ups / finished album pages; the music ducks under them.

**Sound effects** (Kenney Interface, Impact and Digital Audio packs): coin, star, jump,
landing, slide, lane swish, stumble (a soft bump plus the pet's little "oof"), one pickup sound
per power-up, power-up end, shield pop, one sound per signature move, countdown beeps, GO,
overtakes, golden paws/letters; menu tap, back, buy, equip, "not possible", sticker placed,
daily gift. **Pet voices**: short puppy yips (Biscuit, Pepper a bit higher), cat meows (Luna),
toy squeaks (Clover) - on choosing a pet, signature moves, stumbles and the finish.

Only the child's own pet makes sounds, so four pets never become noise; coin bursts are capped
(2 per 50 ms). **Settings**: Music and Sounds each step Loud / Medium / Quiet / Off (big
buttons instead of fiddly sliders), saved and applied live; the pause menu keeps its on/off.
Vibration (if allowed) buzzes on a stumble and at the finish.

---

## 13. Edge Computing integration (semester) - as built in P14

Strict separation into three layers (never present simulation as real remote processing):

1. **REAL GAME** - raises plain `RaceEvents` and knows nothing about the edge layer.
2. **SIMULATED EDGE ENVIRONMENT** (`Scripts/Edge/Simulation/`) - turns events into tasks and
   simulates processing at Local / Edge Server 1 / Edge Server 2 / Cloud with seeded latency,
   jitter, bandwidth, load patterns, queues and failures (ScriptableObject profiles).
3. **EXPERIMENT DATA** (`Scripts/Edge/Experiments/`) - recorded race event streams, experiment
   definitions, the runner, CSV/JSON output.

Tasks (from real events): position update (10 Hz per racer), action event, collision
validation, checkpoint sync, power-up event, race-state update, finish sync - each with a
payload, compute cost and deadline (assumptions, documented in DEVELOPMENT.md).

Strategies: Cloud-Only, Nearest-Edge, Load-Based, Adaptive:

```
Score(j) = alpha*NormLatency(j) + beta*NormLoad(j) + gamma*(1 - NormBandwidth(j))
min-max normalised over the available nodes per decision; lowest score among nodes
expected to meet the deadline wins (none valid -> lowest score, flagged as a risk)
```

Experiments replay the **identical recorded event stream** (3 Sunny Cup races, ~6,000 real
events each) for every strategy and seed, so comparisons are fair; the same seed reproduces
byte-identical CSVs. The live mode (development builds) runs the simulation during real play
and shows a "SIMULATED EDGE" panel in the debug overlay; it never changes the race.

**First results (default profile, 3 races x 5 seeds, all SIMULATED):** Cloud-Only mean
101 ms (12.3% deadline misses); Nearest-Edge 34 ms; Load-Based 37 ms; Adaptive
(0.5/0.3/0.2) 86 ms (0.02% misses). Adaptive beats Cloud-Only, as expected, but not the
edge-only strategies: the score has no processing-time term, so it often keeps tasks on the
phone (zero network latency, highest internal bandwidth) although the phone's slow CPU makes
the full response longer (p95 230 ms, still within deadlines). A load-heavy weighting
(0.1/0.8/0.1) gives 59 ms. Adding a response-time term is the obvious next experiment.

---

## 14. Assets - sourcing, licences, pipeline

### Policy

- **Free only, CC0 preferred.** Record every pack in `Assets/ThirdParty/LICENSES.md`
  (name, author, URL, licence, date).
- Claude downloads packs **after the user approves each download** (name, source, size).
- No assets copied from other games; no copyrighted characters.

### Candidate packs (verify licence on the page at download time)

| Pack | Use | Source |
|---|---|---|
| Kenney Cube Pets (16 animated pets) | Pet candidates | https://opengameart.org/node/100211 / kenney.nl |
| Kenney Nature Kit (330+ objects, waterfalls) | Meadow, River props | https://opengameart.org/content/nature-kit |
| Quaternius LowPoly Animated Animals | Pet candidates (run/jump/idle) | https://quaternius.itch.io/lowpoly-animated-animals |
| Quaternius Animated Animals (dog, cat...) | Pet candidates | https://opengameart.org/content/animated-animales-low-poly |
| KayKit Platformer Pack (370 models, gradient atlas) | Obstacles, track pieces | https://kaylousberg.itch.io/kaykit-platformer |
| KayKit Forest Nature Pack | Trees, rocks, colour variants | https://kaylousberg.itch.io/kaykit-forest |

Gaps that free packs may not cover (desert/Egypt, volcano, snow props): build them from
modular rounded primitives + the toon shader, or recolour nature-kit pieces per world.

### Import pipeline (M6)

1. Download into `Assets/ThirdParty/<Pack>/` (kept separate from our own art).
2. Normalize: scale, pivot at feet, forward +Z, read/write off, mesh compression on.
3. Remap materials to the EdgePals toon shader + world palette texture.
4. Pets: map run / jump / slide / stumble / idle / celebrate clips to
   `RunnerAnimationController`; missing clips filled by procedural squash/stretch.
5. Strip unused files from the pack to keep the build small.

---

## 15. Roadmap (next modules, with acceptance criteria)

| Module | Scope | Done when |
|---|---|---|
| **M5 Visual foundation** | Toon shader family, global palette system, gradient sky, fog, curved world, blob shadows, camera polish; redress Meadow with rounded procedural props | Race01 looks bright and cute with zero downloads; 60 FPS editor, no new GC allocs per frame |
| **M6 Asset pipeline** | Download approved CC0 packs, import, normalize, licences file | Real pet and props visible in Race01; licences recorded |
| **M7 Pet roster** | `PetDefinition` SO, 4 pets, stat model within validated limits, rivals use the other pets, re-run balance sim | Each pet feels different; validator still passes; balance results logged |
| **M8 Power-ups** | 5 power-ups + signature moves, deterministic placement, AI usage | All fairness rules in section 9 hold; no allocations on pickup |
| **M9 World system** | `WorldTheme`, `WorldBlender`, gateway segments, multi-world track plans, River world | Meadow -> River blends smoothly in ~3 s with no hitch |
| **M10 More worlds** | Frosty Peaks, Golden Desert, Glow Volcano | Each world has palette, props, skins, weather |
| **M11 Tracks** | 5 tracks, ~90 s races, unlock rules | All tracks validate; durations within target |
| **M12 UI** | All screens in section 11, localization | Full flow Menu -> Pet -> Track -> Race -> Results without Console |
| **M13 Progression** | Coins, stars, unlocks, wardrobe, save migration | Progress survives restart; corrupt save handled |
| **M14 Audio** | Music stems, SFX, cross-fade | Volume settings work; no audio hitches |
| **M15 Edge layer** | Section 13 | CSV logs for all four strategies on identical workloads |
| **M16 Polish** | Juice, celebrations, tutorials | First-time child understands controls in one race |
| **M17 Device pass** | Profile on Vivo Y20, tune tiers | Stable 30 FPS on Vivo Y20 |
| **M18 Release prep** | Families policy, privacy, store listing, icon | Ready for Play Console internal test |

**M15 is semester-critical** and has no art dependency; it can be pulled forward at any time
if the semester deadline requires it.

### Performance budget (per frame, Low tier / Vivo Y20)

| Item | Budget |
|---|---|
| Frame rate | >= 30 FPS stable (60 on stronger phones) |
| Triangles on screen | <= 80k |
| Draw calls (batches) | <= 100 |
| Texture memory | <= 64 MB; world atlases 256-512 px |
| Particles alive | <= 150 |
| Real-time lights / shadows | 1 directional; shadows off on Low |
| Post-processing | Off on Low |
| GC allocations during race | 0 per frame |
| Install size | target < 80 MB (measured P16: 50 MB release APK) |
| Player data sent from the device (release) | none (P17) |

### Measured (P16)

**Vivo Y20** (V2043_21, Android 11, MediaTek Helio P35 with a **PowerVR GE8320** GPU, not Adreno,
3.9 GB RAM). Development APK, tier auto-detected as **Low** (render scale 0.85, 30 FPS cap),
`-perfRace -perfEndless 300`, 4 pets, 2026-11-24. The worst second and the longest frame include
the first frames after loading, which the loading overlay still covers (see the notes).

| Scene | FPS avg / 1% low | Worst second | Longest frame (behind overlay) | Hitches > 50 ms in play | Batches / SetPass | Triangles | Load |
|---|---|---|---|---|---|---|---|
| Cold start to menu | - | - | - | - | - | - | **6.6 s** |
| Main menu | 27 / 50 ms | 17-19 | 400-450 ms | 0 | 11-16 / 10-13 | 10k | 0.43-0.49 s |
| Meadow Dash | 29.8 / 33.5 ms | 16.0 | 468 ms | 0 | 79 / 15 | 65k | 0.36 s |
| Riverside Run | 29.8 / 33.6 ms | 16.0 | 484 ms | 0 | 78 / 19 | 67k | 0.32 s |
| Frosty Trail | 29.8 / 33.5 ms | 16.7 | 451 ms | 0 | 76 / 17 | 62k | 0.31 s |
| Pyramid Path | 29.8 / 33.5 ms | 17.0 | 451 ms | 0 | 70 / 16 | 69k | 0.31 s |
| Glow Valley | 29.8 / 33.5 ms | 17.0 | 451 ms | 0 | 78 / 16 | 57k | 0.31 s |
| Grand Tour (167 s) | 29.9 / 33.5 ms | 15.7 | 484 ms | 0 | 80 / 18 | 68k | 0.31 s |
| Endless (300 s, after 11 min of races) | 29.9 / 33.6 ms | 11.8 | 635 ms | 3 | 74 / 16 | 55k | 0.28 s |
| Endless (300 s, fresh start, rerun) | 29.9 / 33.5 ms | 14.0 | 551 ms | **0** (longest 33.7 ms) | 75 / 17 | 55k | 0.31 s |
| Results | 28 / 150-217 ms | 24-26 | 150-217 ms | 0 | 14 / 11 | 23k | 0.17-0.22 s |

- **Every race holds the 30 FPS cap**: 1% low is 33.5 ms, so 99% of frames are on time. The
  frame-rate guard never had to lower the render scale (0 downgrades).
- **Memory does not grow**: total used stays at 252-257 MB and system used falls from 502 MB to
  455 MB over 7 races and 5 minutes of Endless (budget ~1 GB).
- GC: 690-850 B/frame in races and 320 B/frame in Endless (development player), 8.4 KB/frame in
  the menu.
- Thermal after 16 minutes of racing: CPU/GPU 42.8 C, skin 32 C, no throttling status.
- **The first frame of every scene is long** (150-630 ms, at 0.2-0.7 s into the visit). It is the
  first render after loading (uploading meshes and textures, creating GPU pipelines). The loading
  overlay is fully opaque until its bar reaches 100% and only then fades, so the player sees the
  bar pause, not the game stutter. The probe now reports it separately (`firstFramesMaxMs`) from
  the longest frame during play (`playMaxFrameMs`).
- Cold start was 6.6 s on the first run after install and 5.0 s on the rerun.
- **Install size: release APK 50.0 MB** (`Android Release APK (size check, debug key)`): code
  libraries 30 MB compressed (IL2CPP 20.6 MB, engine 9.9 MB), game data about 19 MB (meshes 30 MB,
  textures 10.6 MB, audio 3.1 MB before packing). Within the 80 MB budget. Google Play's per-device
  download from the AAB is about the same, since the build is ARM64 only.
- The development APK is 105-180 MB because `libil2cpp.so` keeps its full debug symbols
  (240 MB uncompressed, 70 MB compressed). It is for testing only.

**PC stand-in** (Windows development build, High tier, i7-13th gen / RTX 4050, 1280x720,
60 FPS target, `-perfRace`, 4 pets). It shows the content's own cost and the absence of hitches;
it says nothing about phone GPU speed.

| Scene | FPS avg / worst second | Longest frame | Batches | Triangles | System memory | Load |
|---|---|---|---|---|---|---|
| Cold start to menu | - | - | - | - | - | 3.3 s |
| Main menu | 59.9 / 59.8 | 18 ms | 13 | 17k | 680 MB | 0.04 s |
| Meadow Dash (1st race after start) | 59.7 / 41.8 | 230 ms (1 hitch) | 81 | 111k | 678 MB | 0.07 s |
| Riverside Run | 59.9 / 59.7 | 20 ms | 79 | 112k | 681 MB | 0.04 s |
| Frosty Trail | 59.9 / 59.8 | 18 ms | 71 | 85k | 685 MB | 0.04 s |
| Pyramid Path | 59.9 / 59.7 | 19 ms | 70 | 110k | 688 MB | 0.04 s |
| Glow Valley | 59.9 / 59.8 | 19 ms | 76 | 89k | 691 MB | 0.04 s |
| Grand Tour (4 gateways, fresh start) | 59.8 / 55.6 | 89 ms (1 hitch) | 79 | 93k | 664 MB | 0.07 s |
| Results | 59.9 / 59.9 | 18 ms | 15 | 52k | 690 MB | 0.04 s |

- Memory after five races back to back grew 13 MB, from 678 MB to 691 MB (process total, including the Windows player).
- Batches stay under the 100 budget everywhere.
- The only hitches are in the first race after start-up (one frame each). Later races peak under
  20 ms, so this is a first-use cost. The probe now records when the worst frame happens
  (`maxFrameAtS`) so it can be pinned down on the phone.
- Size of the Windows development build: 116 MB of player data. Of that, packed assets are about
  52 MB: meshes 30 MB, textures 17 MB, audio 3.1 MB, shaders 0.9 MB (73 variants stripped, 1,376
  compiled), fonts 0.4 MB. An Android build compresses textures to ASTC and is packed, so the
  APK/AAB size is measured on the Android build.

---

## 16. Decision log

| Date | Decision |
|---|---|
| 2026-09 | Modules 1-4 built: foundation, pet controller, validated track, race + AI. |
| 2026-10-04 | Added `Build Everything` editor command; fixed batch-mode dialogs and two editor bugs where `NewScene` unloaded already-loaded assets (Bootstrap GameConfig, Race01 track refs). |
| 2026-10-04 | **Free assets only** (CC0 preferred). Claude downloads packs with per-download approval. |
| 2026-10-04 | **3 worlds per race, ~90 s races**; a 150 s Grand Tour with all 5 worlds as a special unlock. |
| 2026-10-04 | Worlds: Meadow, River and Waterfalls, Frosty Peaks, Golden Desert (toy Egypt), Glow Volcano. Gameplay identical across worlds; only skins change. |
| 2026-10-04 | Each pet has its own stats and signature move, limited to the validated envelope (section 8). |
| 2026-10-04 | Power-ups only help your own pet; contents visible; Zoomies grants obstacle immunity because it exceeds validated speed. |
| 2026-10-04 | Next module: **M5 Visual foundation** (no downloads needed). |
| 2026-10-05 | Game becomes **online multiplayer for kids** (up to 4 per room, word room codes, quick race, bots fill empty slots, no chat, generated nicknames, emotes only, parent gate). Offline always works. See `00_MASTER_PLAN.md` §7. |
| 2026-10-05 | Modes: **Grand Prix cups of 3 rounds** (themes as rounds, points 10/7/5/3), Single Race, **Endless Adventure** (Subway-style hook, 3 hearts, worlds rotate). |
| 2026-10-05 | Scoring + combo system and full HUD (score, speed, coins, stars, power-up timer, signature meter, position, round, progress). Score never affects placement. |
| 2026-10-05 | Pets must be **fluffy**: fur shell shader (12/6/3 shells by tier) + tuft cards + big eyes, blink, spring ears/tails. Plan A CC0 base meshes; Plan B Blender-script or procedural pets. |
| 2026-10-05 | Ethical hooks: sticker album, daily missions (no streaks), daily gift (fixed), pet levels (cosmetic), trophies, letter hunt, wardrobe. No loot boxes, timers, or purchases. |
| 2026-10-05 | Work is now driven by master prompts P01-P17 in `_TempPlanning/MasterPrompts/`. |
| 2026-10-05 | **P01 done.** Template content removed (SampleSceneProfile kept: URP assets use it); stray root files archived in `_TempPlanning/Archive/`. Quality levels are now Low/Medium/High (own URP assets, all on the SSAO-free mobile renderer); `DeviceTierService` picks by RAM, player override in PlayerPrefs. |
| 2026-10-05 | `RaceEvents` hub: one stream of plain `RaceEventData` structs with `RacerId`, filled by `RaceEventRelay` from existing events (no gameplay rewrites). `ObstacleCleared` derived from validated rows; `PositionSample` at 10 Hz. Player is racer 0. |
| 2026-10-05 | **P02 done.** Seven HLSL shaders (Toon, ToonFoliage, ToonWater, ToonGlow, SkyGradient, BlobShadow, Particle), curved world and fog in every shader, `WorldPalette` + `PaletteApplier` (live editing, `SetBlend` for P06). Meadow dressing generated in code; pets merged to 2 draws each. Estimated worst case 90 draws / 78k triangles. |
| 2026-10-05 | Added a static start apron: the track streams from its first segment (20 m after the line), so the starting grid had no ground. |
| 2026-10-05 | Fixed `RaceEventRelay`: rows count as cleared only after RowGroupingTolerance + margin (late stumbles on a row's last obstacle could race the check). |
| 2026-10-06 | **P03.** Approved packs (all CC0): Kenney Nature Kit, Kenney Platformer Kit, KayKit Forest Nature Pack (free tier). Later-world packs (Holiday Kit, Pirate Kit, Cube Pets) deferred to P04/P07. Quaternius MegaKit rejected (99 MB, painted textures). |
| 2026-10-06 | **P04 pets: custom, generated in code (plan B2), Shiba-inspired chibi style**, chosen by the user after evaluating Kenney Cube Pets (cube-shaped) and a Sketchfab shortlist (mixed styles, mostly unrigged, no bunny; fan art excluded). No downloads, no credits. |
| 2026-10-06 | Pets are one rigidly skinned mesh each with fur shells baked in (2/3/6/12 by tier and role), so each pet is a single draw call. Stats are clamped to the validated envelope; all racers are capped at MaxForwardSpeed; short launch ramp from GO. |
| 2026-10-06 | Pet balance (model, 10k races on the real track): Biscuit 24.8%, Luna 25.0%, Clover 27.7%, Pepper 22.5%. Speed edges kept to +/-0.5%; personality comes from handling (lane change, buffer, recovery, launch). |
| 2026-10-06 | Fixed while building P04: RoundedBox X/Z swap on top/bottom faces (stray lines across the track from P02 fences), P02 material conversion turning pet materials black, Race01 rebuild skipped in fresh batch sessions, tail spring feedback loop when nothing animates it. |
| 2026-10-06 | KayKit Forest (free tier, $0 on itch.io) imported: 17 props. Baked prop density lowered to 11 per side to keep the worst case at ~78k triangles. |
| 2026-10-06 | Props are baked to vertex colours and recoloured onto the world palette, sharing two toon materials, instead of one material per pack atlas: one consistent style, no texture memory, fewest draws. Most props are merged into segment scenery at edit time; only hero props (flag, sign) spawn from the pool at runtime. |
| 2026-10-08 | **P08 session layer:** `RaceSession` (plain data) held by a `SessionService` registered by the bootstrap (and created on demand when Race01 runs alone, so the debug commands work there too). Race01 reads track, seed, AI difficulty and mode from the session through a `RaceSessionBinder`; without a session it runs its defaults. Swapping the scene's pets for the chosen ones comes with pet selection (P10). |
| 2026-10-08 | P08 Endless plans 20 minutes of track at load (about 460 segments, 24 gateways, validated end to end) instead of generating during the run: the run then streams like a race and allocates nothing. Every adjacent segment pair is checked with the track validator's own sequence check. |
| 2026-10-08 | P08 scoring rule details: a style event's points use the combo multiplier reached *with* that event (the 3rd clean pass in a row is already x2); a perfect action is one started within the last 25% of the jump or slide duration before the row and still clean. |
| 2026-10-07 | **P07 worlds generated in code, no downloads:** Frosty Peaks, Golden Desert and Glow Volcano are built like the pets and the river (one consistent style, no licence or approval steps). Kenney's Holiday Kit stays an option for later snow props. |
| 2026-10-07 | P07: Glow Volcano's path is a raised causeway (`GroundProfile.ChannelBothSides`) with the lava in channels 1.1 m below and beside it - never on or level with the path. The crystal cave's rim crystals were turned upright after review (pointing inward they read like teeth); its sign is a crystal cluster, not a volcano. |
| 2026-10-07 | P07: Race01 holds every world's backdrop, weather and start apron (`WorldCatalog`); `RaceDirector.SetTrack` picks the track before it is prepared, so one scene races any track (P08 menus use this). Idle weathers switch their renderers off once their last particles fade. |
| 2026-10-07 | P07 budget: generated props were too heavy at first (Desert 111k, Snow 89k triangles on Low). Baked props per side 9 -> 6 and lighter prop meshes brought every world to <= 74k triangles, <= 93 draws, <= 110 particles. |
| 2026-10-07 | **P06 world system.** `WorldTheme` per world (palette, props, segment library, obstacle/collectible skins, backdrop, weather, set piece, audio ids, entry gateways), `GatewayDefinition`, and world legs on `TrackDefinition` (an empty list keeps single-world tracks working - Track01 plans byte-identically). The blend is a pure function of the camera's track distance (smoothstep across the 30 m gateway), so it is deterministic and frame-rate independent. |
| 2026-10-07 | P06: worlds re-skin, never re-author. River segments are copies of the meadow segments with the authoring data copied verbatim on every build; river obstacle skins are copies of the meadow obstacle prefabs with only the visual replaced. The validator therefore keeps proving the same layouts. |
| 2026-10-07 | P06: backdrops change by sinking the old world's scenery below the horizon while the new one rises (opaque, no cross-fade cost); weather cross-fades by emission rate. Gateways carry only a 7-coin arc - both worlds' scenery is on screen there, and the first version (21 coins) broke the draw budget (109 draws). River rails are merged into the dressing mesh (4 draws per river segment instead of 5). |
| 2026-10-07 | P06: Race01 plays Track02 Sunny Splash (950 m, ~88 s, 2 gateways); Track01 Sunny Meadow stays as the balance and test track. River props come from the already-approved Kenney Nature Kit (lily pads, tall rocks, canoe, log) plus generated ducks, frogs, reeds and a jetty - no new download. |
| 2026-10-06 | **P05 signature costs tuned by the balance model:** Happy Bark, Cat Dash and Super Hop 20 coins; Mini Zoomies 40 coins and **1 s** instead of the brief's 1.5 s (at 1.5 s Pepper won 33-39% whatever the cost, because a speed gain is guaranteed and a rescue is not). Result: 26.4 / 22.6 / 24.6 / 26.5%. |
| 2026-10-06 | P05: rivals fire rescue moves (Bark, Dash, Hop) on a row they were about to fumble rather than "at a hard row" - the track has only 4 rows with one safe lane, so the hard-row rule wasted three of the four moves. Pickups are per racer (bitmask), so rivals never take a coin or bubble away from the child. |
| 2026-10-06 | P05 bubble placement: widest row gap per segment, >= 1.5 reaction distances, safe lane on both sides, >= 3 rows apart, one hashed seed per segment decision (consecutive xorshift draws were correlated and picked Double Coins 4 times out of 6). Bubble icons sway +/-35 degrees rather than spin, so flat icons are never seen edge-on. |
| 2026-10-09 | **P09 HUD: uGUI + TextMeshPro**, one overlay canvas in a safe-area root with Static / Dynamic / Overlay sub-canvases. Font **Fredoka** (Google Fonts, OFL 1.1, approved by the user) baked into a static SDF atlas with a dark outline material; icons **generated in code** (approved) into one 2048 sprite sheet (48 sprites, ASTC on Android), including a head per pet, an icon per world, power-up and signature move. |
| 2026-10-09 | P09: widgets only read gameplay state and events; the HUD's only ways in are the runner's normal input gate (`RunnerController.IssueCommand`, used by the signature button) and pause. Pause is `RacePause` (time scale 0 + audio + swipes blocked), so power-up timers stop with the race clock; the game pauses itself when the app loses focus. Touches that start on a HUD button never become swipes (`TouchBlockers`). |
| 2026-10-09 | P09: Restart in Endless reloads the race scene (hearts and the tired pose live in the scene); other modes use `RaceManager.RestartRace`. Settings in the pause menu: music, sounds and graphics tier (Auto/Low/Medium/High); the full settings screen is P10. |
| 2026-10-09 | Found in P09 (not fixed - outside the HUD): collectibles bob with absolute `Time.time` and move their trigger with them, so an edge-of-reach star can be caught or missed depending on how long the app has run. Proposed as its own task. |
| 2026-10-09 | **P10 menus.** All menu screens are panels in the MainMenu scene driven by a `ScreenRouter` (stack, Back / Android Back, quit confirm on the home screen); each screen is its own prefab. The PetSelection scene is no longer used (pet select is a panel over the same 3D stage). Results are their own scene. Everything is generated by Tools > EdgePals > UI > Build Menus (part of Build Everything). |
| 2026-10-09 | P10: UI never edits the save: `ProfileService` (coins, stars, races, trophies, unlocks, choices, parent setting) and `CosmeticsService` (owning, buying, equipping, "new" badges). Coins and stars are banked race by race, the cup trophy at the end of a cup. Save version 2 with migration (races finished inferred from v1 track records). |
| 2026-10-09 | P10 pets in races: Race01 holds every pet twice (player and rival), switched off; `PetBench` seats the chosen pet and the other three as rivals before anything wakes up. Menus and podiums use display prefabs (look and rig, no racing parts). |
| 2026-10-09 | P10 wardrobe generated in code (no downloads): 5 hats, 4 glasses, 4 scarves/collars, 5 fur colours, 4 trails, 6 victory dances (2 new: Happy Jump, Shimmy). "Fur colour patterns" are fur tints in this version (a `_FurTint` on the fur shader); patterned fur would need per-pet textures. Attach points AP_Head/Eyes/Neck/Back/Tail on every pet prefab. |
| 2026-10-09 | P10 localization: tables per language (`LocalizationSet`), runtime switch, English fallback, `LocalizedText` labels. Urdu table generated with "TODO(ur)" placeholders, marked right-to-left; RTL layout applies only to real translations. Track, cup, pet and item names come from their assets. |
| 2026-10-09 | P10 parent gate: hold 3 s, then a 6x6..9x9 times-table answer typed on a number pad (no multiple choice to guess). Behind it: online play (off by default; P11 honours it), privacy text, reset progress (confirmed). Settings add Vibration (a buzz on stumbles), Left-handed (mirrors the HUD's bottom corners), How to play and Credits (from LICENSES.md). Pause > Home now asks first. |
| 2026-11-13 | **P11 networking:** Netcode for GameObjects 2.13.3 + Unity Transport 2.7.4 + Multiplayer Services 2.4.1 (Relay + Sessions, anonymous sign-in). Everything travels as named messages - no NetworkObjects, no scene sync - so every phone runs the same race scene and the same race code as offline. The network service is created only when Friends is used. |
| 2026-11-13 | P11: **client-owned movement** (each phone simulates its own pet; the host also runs the computer pets) with 12 Hz unreliable-sequenced state, relayed by the host, and **snapshot interpolation** 100 ms behind the newest data (smoothed arrival lag) with a 0.25 s extrapolation cap. Chosen over server authority so swipes never wait for the network. |
| 2026-11-13 | P11 **light host authority:** clients report their own finish (reliable); the host checks it (at the line, not faster than 30 m/s), ends the race (all home / 6 s after the last child / 30 s after the first / 300 s), ranks (finish time, then distance, ties by slot) and sends one official result. `RaceManager` waits for it, so standings and cup points are identical on every phone. |
| 2026-11-13 | P11: racer id = slot on every phone; other children's pets and (on clients) computer pets are **puppets** (same rig, network-driven, ignore obstacles and pickups). A child who drops out is taken over by a computer pet in place (transport timeouts cut to 5 s); a host who leaves ends the race on each phone with its own view as the result, rewards kept. |
| 2026-11-13 | P11 safety: no text input anywhere (room codes picked from 16+16 words and two digits; nicknames generated from word lists); four preset emotes, one per 2 s; online play needs the parent switch; anonymous sign-in, no personal data, Relay hides IP addresses; rooms filtered by game version. |
| 2026-11-13 | P11: Unity Transport 2.7's built-in network simulator no longer works, so test latency/loss is **simulated in our own send layer** (editor and development builds only, logged as TEST CONDITIONS); REAL RTT is measured by the transport and logged separately. Tests run two copies (editor host + a Windows development build) in a local mode that needs no Unity Cloud. |
| 2026-11-13 | P11 garbage: Netcode's `SendNamedMessage` hashes the message name into a new byte[] on every send; measured cost of online play is ~3 B/frame on the client over the same build racing offline, ~5 B/frame on the host. The ~80 B/frame a development player makes when racing offline is its own overhead (P16 item). |
| 2026-11-13 | **P12 progression is data:** `ProgressionConfig` (reward table, unlock rules, mission pool, sticker album, daily gifts, pet levels) is linked from the `SessionCatalog`, so every scene and test that knows the catalog knows the rules. `ProfileService` stays the only writer of the save (split into partial files); save version 3 with migration. |
| 2026-11-13 | P12 **stars are now earned per race** (finish, all stars collected, top 2 - up to 3) instead of counting collected star pickups; unlock thresholds were set for this (Clover at 15). Existing saves keep their stars and pets. |
| 2026-11-13 | P12 unlocks changed to the brief: Luna after the Sunny Cup (was 1 race), Clover at 15 stars (was 10), Pepper after the Splash Cup (was any trophy). Pets without a rule fall back to their own setting, so older tests and data still work. |
| 2026-11-13 | P12 daily missions are picked from the date (3 different kinds), the gift is a fixed 7-day cycle, and the letter hunt keeps found letters across weeks: no streaks, no timers, nothing lost for missing days. A debug date offset (overlay F9/F10) tests day changes; it is never saved. |
| 2026-11-13 | P12 golden paws and letters are planned like power-up bubbles (seeded, widest safe gaps, validated) by `SpecialPickupPlanner`; a failed check only drops them, never cancels a race. Paws already found are not spawned; the plan stays the same so validation is stable. |
| 2026-11-13 | P12 rewards for pet levels and album pages are existing wardrobe items given free (fur colours and dances for levels; one item per page) - looks only. The Endless ghost is a separate binary file (distance + lane at 4 Hz), so a broken ghost can never harm progress. |
| 2026-11-13 | **P13 audio sources (approved by the user):** Kenney Interface Sounds, Impact Sounds, Digital Audio and Music Jingles (CC0); OpenGameArt CC0 music (Happy Clappy Loop, Joyfully, Sunrise Over Water, Happy synths, Desert Loop, Tropical Loop, Jump) and pet voices (dog barking mono, Cat Purr & Meow, LabChirp meow, squeak toy). Kenney's Casino Audio was left out to keep the game away from anything gambling-themed. Pet calls were cut from the recordings into single short clips. |
| 2026-11-13 | P13 **no AudioMixer asset:** Unity offers no supported API to generate one from code, so `AudioService` does the Music / SFX / UI groups and the ducking itself (volume multipliers) - same result, one less asset to keep in step. |
| 2026-11-13 | P13 sounds are data (`SoundDefinition`: clips taken in turn - round-robin, no randomness needed - volume, pitch range, priority, spam window). Nothing in gameplay plays a clip: `RaceAudio` listens to `RaceEvents` and the race manager, menus raise `SoundCues`, and every `HudButton` click is heard via `HudButton.AnyClicked`. Only the child's own pet makes sounds. |
| 2026-11-13 | P13 import: music Vorbis q0.4, mono, 32 kHz, streamed; effects ADPCM, mono, 22 kHz, decompressed on load. Measured in a build: 3.1 MB of sound. Volume settings are Loud/Medium/Quiet/Off steps rather than sliders (easier for children). |
| 2026-11-13 | P11 fix found during P13 testing: under load the host saw the other child's pet jump up to 1.3 m when a late update arrived. Remote pets now ease into late corrections (exponential catch-up, ~0.2 s); worst wobble 0.03 m. |
| 2026-11-23 | **P14 edge layer is listen-only:** `Scripts/Edge/Simulation` (SIMULATED environment, strategies) and `Scripts/Edge/Experiments` (recordings, runner, CSV) only subscribe to `RaceEvents`; the game has no reference to them (the debug overlay offers neutral text/key hooks). Live mode and recording are development-only and off by default. Verified: places, obstacle hits and all AI actions identical with the layer off/on. |
| 2026-11-23 | P14 experiments replay **recorded real race event streams** (3 Sunny Cup races raced by the pets, committed in `Data/Edge/Recordings`) so every strategy and seed sees the identical workload; outputs have no timestamps inside and use invariant formatting, so the same seed gives byte-identical CSVs (checked by SHA-256 in tests and on the full default experiment). |
| 2026-11-23 | P14 model choices: response = 2 x one-way latency + upload + queue wait + processing x (1 + penalty x background load) + download; a down node times out (miss, 2 x deadline). Node load = background load + queued backlog per slot in 100 ms units (first version used busy slots / capacity, which hid a backed-up single-slot phone). Normalisation: min-max over the available candidates per decision, equal values -> 0. |
| 2026-11-23 | P14 honest result: Adaptive (0.5/0.3/0.2) beats Cloud-Only (86 vs 101 ms mean, 0.02% vs 12.3% misses) but not Nearest-Edge (34 ms) or Load-Based (37 ms), because the specified score has no processing-time term and favours the phone. Reported as measured in summary.txt and here; the formula was not changed. |
| 2026-11-23 | P11 smoothing refined during P14 testing: after a ~0.5 s stall the eased catch-up could still move a remote pet 1.5-2.8 m in a frame. The catch-up is now speed-limited (pet pace +35% +1.5 m/s); three consecutive runs at 100 ms / 3% loss: worst wobble 0.13 m. The P05 power-up garbage test now compares the median bytes per frame, so a single one-off allocation cannot fail it by chance. |
| 2026-11-24 | **P15 Puppy School reads the real obstacle rows** instead of using a scripted track. Each lesson starts when a row needs that move from the child's lane. A jump or slide still to learn one lane over triggers a "Swipe this way!" lesson first. The track seed is searched so the first rows contain all three moves. The lesson slows the game to 30%, and at the move's real timing to 6% until the child acts. Only the move being taught gets through (`RunnerController.CommandFilter`), so a wrong swipe cannot cause a stumble mid-lesson. Verified by a PlayMode test where a simulated child only copies the ghost hand. |
| 2026-11-24 | P15 onboarding state lives in the save file (v4: `tutorialDone`, `firstRealRaceDone`, `seenHintIds`), not PlayerPrefs. Players who already raced are migrated as done. Hints are recorded in memory and written when the race is banked, so no disk work happens mid-race. The first-launch auto start is off in batch mode (tests); `MenuRoot.AutoStartTutorialOverride` controls it. |
| 2026-11-24 | P15 juice is event-driven (`RaceJuice` listens to `RaceEvents`), so gameplay never calls into effects. One shared world-space particle system is used for sparkles, oops stars, confetti and butterflies (one draw call). The photo finish slows game time (0.3 s at 35%), which leaves every recorded time and place unchanged; it never runs online or with Calm. Calm (reduce motion) is read once when the race starts. |
| 2026-11-24 | **P16 frame pacing:** Low tier is locked at 30 FPS everywhere, races included. A phone that can almost manage 60 judders between 35 and 50 FPS and runs hot; a steady 30 is smoother and cooler. Medium and High use 60 in races and the menu target in menus. The screen never sleeps in a race and follows the phone setting in menus. |
| 2026-11-24 | **P16 adaptive quality** never changes what is on screen mid-race. When 5 seconds average slower than the target, only the render scale drops (0.1 steps, down to 0.7). If that is not enough, the tier drops at the next scene change and is remembered for later launches. It never raises quality by itself (no see-sawing), and a tier picked by hand in Settings is never touched. |
| 2026-11-24 | P16 physics: pets on a Racer layer and every track trigger on TrackTrigger. Objects set their own layer in Awake, so no prefab was edited. Default still collides with everything as a safety net. There are no physics queries in the game, so nothing else needed layers. The fixed step stays at 0.02 s (inside the 0.02-0.033 brief); the max catch-up is 0.1 s. |
| 2026-11-24 | P16 build hygiene: the graphics default render pipeline was still the template's PC asset (its SSAO and other variants were compiled into every build). It is now the EdgePals Medium asset. Release signing comes only from environment variables, so no keystore or password is ever in the project. The performance probe and auto-run exist only in development builds. |
| 2026-11-25 | **v1.0 for Google Play (owner's decisions):** audience children only (6-8, 9-12); title "EdgePals: Pet Racers", phone name "EdgePals"; no ads, no purchases, no accounts. **Online play is off in release builds** (Friends and the parent switch hidden, Unity Gaming Services never started): Relay processes IP addresses and approximate location, which would bring COPPA/GDPR-K parental-consent duties. Development builds keep it for the semester. `GameConfig > Online In Release Builds` turns it back on later, after the privacy policy and data safety form change. |
| 2026-11-25 | P17: release builds send nothing. Unity Engine Diagnostics (on by default since 6.2), Cloud Diagnostics, Analytics, Performance Reporting, Ads and IAP are switched off by Prepare Release and by every release Android build, so the Play data safety answer is "no data collected". |
| 2026-11-25 | P17: release builds offer only finished languages (a table with `TODO(` lines is skipped), so the placeholder Urdu never reaches players; Settings hides Language when only English is left. Version code = major*10000 + minor*100 + patch, set on every Android build. App icon and logo: the owner's artwork (`Assets/EdgePals/Art/Logo/`: logo with Biscuit, and an icon with its black corners filled with its own sky blue so any launcher mask works); the logo is on the main menu, the loading screen and the Play feature graphic. Without those files the generator falls back to Biscuit's HUD sprite. The Unity splash is off; the game's loading screen is first. |
| 2026-11-25 | **Buttons were not reachable by a real finger or mouse (P09-P16).** The UI builders gave every button a fade CanvasGroup with `blocksRaycasts` off on the button itself, which hides its own touch area from the EventSystem. Tests pressed buttons in code, so nothing failed. `HudButton` now turns raycasts on for its group (at runtime and in the builders), and `PointerPlayModeTests` raycasts every main menu button at its centre like a real pointer. Found by playing the Windows build. |
| 2026-11-24 | **P16 device result:** the Vivo Y20 holds the Low tier's 30 FPS cap in every world (1% low 33.5 ms) with GPU headroom left (the guard never lowered the render scale), so the tiers stay as they are; no hotspot needed fixing. Its GPU is a PowerVR GE8320, not Adreno. Install size is measured on a release APK (50 MB), since a development APK carries the IL2CPP debug symbols. No stronger phone was available, so the second column of the report is the PC stand-in. |
| 2026-11-24 | P15 tests measure in game time, not frames: batch mode runs uncapped (about 0.3 ms per frame), so "600 frames" was only 0.2 s of race. |
| 2026-10-05 | AI seeds now derive from the track seed (`SeedUtility.Combine(trackSeed, aiSeed, slot)`). Verified by a PlayMode test: two runs give identical AI decisions and finishing order. |

---

## 17. Open questions

- Semester deadline for the Edge experiments - decides whether M15 moves earlier.
- Final pet art style: Kenney cube pets (very light, blocky) vs Quaternius animals (rounder).
  Decide after both are imported and seen under the toon shader.
- Localization languages beyond English.
- Whether to add any ads at all for release (default: none).
