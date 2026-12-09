# Meshy figures (owner decision 2026-12-09)

The owner's own Meshy AI figures are rigged as Unity Humanoid, animated and textured. They are private art: the sources live in
`Assets/PrivateArt/Characters/Meshy/<Name>/` and the built prefabs in `Assets/Resources/ARE/Visuals/Meshy*.prefab`; neither is committed.

| Figure | Prefab key | Role in the game |
|---|---|---|
| Ashen Sentinel | `MeshyAshenSentinel` | Grabenplünderer (Wildwood) |
| Abyssal Warden | `MeshyAbyssalWarden` | Moorhenker (Wildwood elite) |
| Rustbound Sentinel | `MeshyRustboundSentinel` | Hüter der Seitenkammer (mansion) |
| Geist geplagter Seelen | `MeshyGeist` | ghost for the mansion; place and rules still to be decided by the owner |

Rebuild, in this order:
1. Copy each figure's animated FBX and its albedo and normal maps into `Assets/PrivateArt/Characters/Meshy/<Name>/` as
   `<Name>.fbx`, `<Name>_Albedo.png` and `<Name>_Normal.png`. Then write `<Name>_MetallicSmoothness.png` with
   `combine_metallic_smoothness.py` from the Meshy metallic and roughness maps.
2. `unity command --project-path <editor> script eval --code "$(grep -v '^//' meshy_import.cs.txt)"` sets up the import: a Humanoid
   rig with its own avatar, short clip names, idle and walk takes that loop, no embedded materials, and textures capped at 1024 on Android.
3. `meshy_enemy_setup.cs.txt` the same way builds the prefabs:
   - a URP Lit material;
   - a copy of `EntryEnemy2.controller` with the figure's clips; missing ones are retargeted from another figure;
   - an attack state paced so that the blow (the fastest moment of the weapon hand) lands one second after the state starts;
   - weapons from the game's own visuals on the hand bones.

Tests: `MeshyEnemyArtTests` (EditMode), the Hüter check in `WildwoodFarmPlayTests`, and `WatchArtRoster` in `WildwoodFightTests` (Core).
