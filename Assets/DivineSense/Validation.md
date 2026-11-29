# Campaign validation

Run the editor methods below in Unity 6000.6.7f1. Each runner enters Play Mode and exits the editor with its result. Use a project copy or close the project in the interactive editor before running batch validation.

```sh
Unity -batchmode -nographics -projectPath /path/to/EternalCycle \
  -executeMethod DivineSenseEditor.FinalCampaignValidation.Run -logFile /tmp/eternalcycle-validation.log
```

| Method | Coverage |
| --- | --- |
| `DivineSenseEditor.FinalCampaignValidation.Run` | Build order, B and Space prompts, Level 0 movement and platform lessons, checkpoint recovery, blessing acquisition and casts, Zeus and Athena transitions, arena blessings and results, co-op gates and exits, and replay |
| `DivineSenseEditor.PlatformGenerationValidation.RunLevelOne` | Seeded arena layouts, scrolling reversals, solid routes, and timed platforms |
| `DivineSenseEditor.TimedCrumbleValidation.Run` | Arena platform crumble timing |
| `DivineSenseEditor.DoubleJumpValidation.Run` | Taste jumps and landing reset |
| `DivineSenseEditor.GlideDashValidation.Run` | Touch glide charge, dash release, collision, and landing reset |
| `DivineSenseEditor.MedusaStareValidation.Run` | Stare movement lock, falling, landing, and expiry |
| `RespawnRegression.Run` | Repeated offscreen deaths and timed respawns at the marker |

The automated campaign runner places players at some practice stations, then uses virtual controller input to test the movement challenges and acquire blessings. Traversal feel and difficulty require a two-player playtest.
