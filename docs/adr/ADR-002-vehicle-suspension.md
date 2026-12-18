# ADR-002 — Raycast as the handling candidate

Proposed, 2026-12-17. Keep both mobile test scenes. Use the four-probe Raycast controller for new handling work while WheelCollider remains the comparison.

The round 5 spike recorded 0 m stationary creep for both and coasting stops at 5.1 s and 5.9 s respectively. Round 10 measured 2 m / 5 m rebound of 0.100 / 0.135 m and 0.111 / 0.131 m respectively (docs/status.md). These are older PlayMode measurements. Neither establishes an on-device performance advantage. Raycast gives independent rear slip control, tyre relaxation and measurable per-wheel forces, at the cost of maintaining contact and stability code.

Before acceptance compare both on the same physical phone at the same fixed step, quality and route. Capture CPU physics time, allocations, handling, slope hold, obstacles, collision and angled jump recovery. Remove the new dummy from the ramp approach by destroying it in play before each ramp run. Retain the alternative until comparison and owner playtest are recorded. Revisit if custom suspension misses the device budget or the alternative is more stable.
