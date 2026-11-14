# EdgePals Edge Lab (dashboard)

A separate, offline dashboard that shows how EdgePals game tasks are offloaded in the
**simulated** edge environment. It does not change the game in any way.

## Open it

Double-click `index.html` (Chrome or Edge). No internet and no installs are needed.

## What it shows

| Tab | What you see |
|---|---|
| Live simulation | 4 mobiles (the 4 racers of a real recorded race) sending every game task to Local, Edge 1, Edge 2 or Cloud, chosen by the selected strategy. Live load, response times, missed deadlines, a decision log and, for Adaptive, the score of every node at each decision. |
| Compare strategies | Cloud-Only, Nearest-Edge, Load-Based and Adaptive replaying the same race side by side. |
| Results | Mean / p95 response, missed deadlines, where tasks ran, the Adaptive weight sweep and per-seed repeatability (5 seeds). |
| How it works | Real game -> task generator -> simulated edge -> strategies -> experiment data, with the node and task parameters. |

Dots move 12 times slower than the simulated network so they can be seen; all numbers are the
simulated times. Space bar = play / pause.

## Mobiles (scaling)

**Mobiles = "4 · recorded"** replays the Unity experiment output exactly. **Any other number**
re-simulates in the browser with `sim.js`, a port of the game's edge model
(`Assets/EdgePals/Scripts/Edge/Simulation/EdgeEnvironment.cs` and `Strategies.cs`, same node
parameters): every mobile replays a real racer's task stream; Edge 1, Edge 2 and the Cloud are
shared; by default the servers handle the multiplayer sync tasks ("phones may also process
tasks" lets each phone use its own CPU too). With 4 mobiles the port gives the same results as the
Unity runner for Cloud-Only, Nearest-Edge and Load-Based (92.4 / 26.3 / 30.0 ms vs 93.5 / 26.3 /
29.7 ms). Above 32 mobiles each drawn phone stands for a group.

The Results tab's **Scaling** card runs 4 to 256 mobiles for all strategies: edge-only strategies
collapse when their servers saturate, while Adaptive moves work to the Cloud.

## Gameplay on the phone screens

Put a recording of the game at `media/gameplay.mp4`; every phone frame then plays it (four
staggered copies). To record from the phone:
`adb shell screenrecord --size 800x360 --time-limit 45 /sdcard/edgepals.mp4`, then
`adb pull /sdcard/edgepals.mp4 media/gameplay.mp4`.

## Where the data comes from

1. In Unity: **Tools > EdgePals > Edge > Run Experiment** writes
   `_TempPlanning/ExperimentResults/<timestamp>_default/` (tasks.csv, summary.csv, config.json).
2. Here: `python build_data.py` turns the newest results folder into `data.js`
   (or `python build_data.py <folder>` for a specific one).

The live replay uses seed 1; the Results tab uses all seeds. Results are recomputed from
`tasks.csv`. Rows whose creation time was recorded as 0 (a recording bug in the experiment
output: a handful of jump/slide tasks per run) are excluded and listed on the Results tab.

## Honest scope

The tasks come from real recorded EdgePals races. The edge servers, their latency, bandwidth,
load and failures are **simulated**; nothing is sent to a real server.
