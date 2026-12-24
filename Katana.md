# Katana controls and timing

Play SampleScene. Move with A/D or arrows, jump with Space, press J or left click for each light cut, K or right click for heavy, Left Shift for dodge, L for parry and Tab to change fighter.

Frames are zero-based and ranges include both endpoints. The strike or defense window is active only in the listed frames. Attack frames before it anticipate, and frames after it recover.

| Move | Frames | ms/frame | Active | Transition |
|---|---:|---:|---|---|
| Idle | 36 | 41.67 | — | Loop, interrupt immediately |
| Run | 24 | 20.83 at full speed | — | Loop by speed, interrupt immediately |
| Jump | 16 | 20.83 | — | Fall at apex, horizontal control |
| Fall | 16 | 20.83 | — | Land or run on contact, cloth continues on long drops |
| Land | 6 | 20.83 | — | Immediately interruptible |
| Light 1 | 20 | 16.67 | 6–10 | Chain 12–19, dodge/parry 11–19 |
| Light 2 | 22 | 16.67 | 6–11 | Chain 13–21, dodge/parry 12–21 |
| Light 3 | 29 | 16.67 | 9–15 | Dodge/parry 16–28 |
| Heavy | 42 | 16.67 | 16–23 | Dodge/parry 24–41 |
| Dodge | 22 | 16.67 | Invulnerable 3–14 | Exit at 22 |
| Parry | 18 | 16.67 | Deflect 2–9 | Exit at 18 |

Ground actions buffer for 150 ms. Held movement goes directly into run on exit. A damaging hit pauses the attacker for 66 ms once per swing. Add an ISoulHitReceiver to an opponent with a 2D collider. SoulBreakerCombat exposes Damaged and Parried events.

Tune Assets/Scripts/KatanaMoves.cs. Edit joint keys in KatanaPose.cs. Use Tools → Soul Breaker → Rebuild Katana Sheets after changing frames or poses. Both sheets contain 251 frames in the listed order, 16 columns from top left, 160 × 112 pixels per cell, pivot (64, 16) from bottom left at 32 pixels/unit. KatanaView renders the transitions. The previous Animator assets remain unused.

For regression tests, copy Tools/VerifyFlow.cs into Assets/Editor of a test copy. Run Unity in batch mode with -executeMethod VerifyFlow.Run -flowFPS 60 and no -quit. The runner exits after testing.
