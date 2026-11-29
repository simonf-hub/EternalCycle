# Eternal Cycle · Divine Sense

Open [Level_0](../Scenes/Level_0.unity) in Unity and press **Play** to start the campaign. The logo and controls screen lead into the opening dialogue. Press **Space** or **B** to advance Level 0's controls, dialogue, and tutorial pop-ups. The build includes these three scenes, in order.

| Scene | Trial |
| --- | --- |
| [Level_0](../Scenes/Level_0.unity) | Horizontal tutorial with four checkpoints. Practice both movement kits, break the temporary platforms, acquire each god's blessing, and approach Zeus together. |
| [Level_1](../Scenes/Level_1.unity) | Competitive Heaven/Hell Colosseum. Collect followers, stay on the scrolling platforms, and time your single-use blessings. |
| [Level_2](../Scenes/Level_2.unity) | Athena’s co-op trial. Make the stepping stones solid, make the walls fade, and split up to stand on paired pressure plates. Both mortals must reach the final exit. |

Use the **left stick** to move and place a respawn cross, **A** to jump, and **B** to cast. On keyboard, Ambro uses **A/D**, **W**, and **S**. Sia uses **←/→**, **↑**, and **↓**. After Level 0, **A**, **Space**, or **Enter** advances story and results screens.

Ambro uses **Touch** to glide by holding jump while falling and dash upward by releasing it once per airtime. Sia uses **Taste** to jump again in midair or dash by tapping the same direction twice quickly. In Level_2, Ambro also uses **Sight** to make faint sense platforms solid and hide the other mortal for 1.5 seconds. Sia uses **Sound** to make solid sense platforms faint and passable and to knock the other mortal away.

## Edit the levels and import art

- **Level_0.** `LevelZeroCourse` builds the horizontal course from shared prefabs when the scene starts. `LevelZeroController` handles the practice objectives and checkpoints. The tutorial images, logo, and backdrop are in [Level 0 art](../Arts/Level%200).
- **Level_2.** Move and resize the prefab instances under `Layout` in the Hierarchy. The `CooperativeLevelController` on `Trial` has Inspector references for spawns, camera limits, checkpoints, exit volume, required objects, and the hint text and zones. When adding a gate, assign its two pressure plates and add the gate to the level’s required list if it should block completion.
- **Level_1.** The `PlatformSpawner` on `Managers` builds a solid route that winds left and right in the starting platform’s muted light blue. Narrow orange platforms crumble 0.5 seconds after landing. Adjust **Row Spacing Override** on the spawner, **Crumble Delay Override** on `GameSession`, or the shared lane and scrolling values in [Game Settings](Settings/ArenaSettings.asset). For a hand-authored layout, turn off **Generate Platforms** and place arena platform prefab instances under `PlatformsRoot`.
- **Shared visuals.** Character, arena, and god gift prefabs are under [Arena](../Prefabs/EternalCycle/Arena). The bridge and wall shapes both use `SensePlatform` and are under [Environment](../Prefabs/EternalCycle/Environment). Set **Initially Exists** on the component to choose the starting state. Exit, checkpoint, pressure plate, and paired gate prefabs are under [Cooperative](../Prefabs/EternalCycle/Cooperative). Edit the Sprite Renderers or visual children in Prefab Mode to update their instances across the levels. Keep colliders, trigger references, and player visual references connected.
- **God powers.** In Level_0, press **B** near a god with an empty slot to acquire their blessing. Press **B** again to cast it and free the slot. In Level_1, players start with an empty cast slot. Every 20 seconds, two distinct gods are chosen from Athena, Zeus, Hera, and Ares, with one god blessing each player. Casting uses the blessing, and the next blessing replaces any unused one. Zeus’s Agility lasts 3 seconds and scales size to 1.5×, jump height to 1.5×, and movement speed to 65%. During that time it also shields the player from opposing god powers.
- **Narration and dialogue.** Edit the opening, Zeus transition, and Athena transition in the [Trial Story asset](Resources/TrialStory.asset). A dialogue line with an empty speaker is displayed as a stage direction.

**Divine-Sense > Build Level 2 Co-op Layout** regenerates the starter Level_2 scene file.
