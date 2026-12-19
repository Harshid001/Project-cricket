# Cricket Arena

## Phase 1: install and test

1. Back up your project (or commit it to Git).
2. Extract the zip into the project root, the folder that contains `Assets`.
3. Open Unity and let it compile. The Console should show no red errors.
4. Choose **Tools > Cricket Arena > Build Stadium Scene**.
5. Press **Play**.

Use a **Universal 3D (URP)** or **3D (Built-in)** project. HDRP is not supported.

### Check before moving to Phase 2
- [ ] Pitch, creases, stumps, rope, stands, crowd and sightscreen show in the Game view.
- [ ] Select **Stadium** and tick **Night Match**: the sky darkens and the floodlights come on.
      Adjust **Floodlight Intensity** if the pitch is too bright or too dim.
- [ ] No flickering on the crease lines.

### What gets created
| Script | Location | Attached to |
|---|---|---|
| CricketDimensions | Scripts/Core | nothing (shared constants) |
| PitchAnchors | Scripts/Stadium | Stadium object, filled in by the builder |
| StadiumLighting | Scripts/Stadium | Stadium object, filled in by the builder |
| StadiumBuilder, StadiumMeshes, StadiumMaterials | Editor | nothing (editor tools) |

You do not need to set any Inspector fields by hand. The builder creates the scene at
`Scenes/Stadium.unity` and its materials and meshes in `Generated/`.
Rebuilding replaces that scene, so put your own additions in a separate scene or prefab.

## Stadium graphics upgrade

The merged playable scene is `Scenes/CricketPrototypeStadium.unity`. To reapply its
visual pass in the Unity editor, choose **Tools > Cricket Arena > Apply Realistic
Graphics**. The pass also upgrades `Stadium.unity`, so either scene can be used on its
own. Future stadium builds run the same pass automatically.

The pass adds worn procedural turf and pitch textures with surface normals, more natural
PBR material settings, a procedural daytime sky and distance fog, soft sun shadows,
seated low-poly spectators, covered stands with structural trusses and concrete aisles,
cricket whites/pads/helmet and a willow bat for the placeholder players, and a stitched
red seam on the ball prefab. It remains a lightweight procedural prototype rather than
a photogrammetry or motion-captured production asset set.

## Implementation plan

| Phase | Builds | Main scripts | Done when |
|---|---|---|---|
| 1 | Folders and stadium (this delivery) | above | checklist passes |
| 2 | Placeholder players, fielders, simple animations, cameras | PlayerController, CameraController | bowler runs up, camera follows |
| 3 | Ball flight and bounce, mouse aim, delivery types, Space to release | BallController, BowlingController | ball lands on the aimed spot at the chosen speed |
| 4 | Shot selection, timing, contact, running | BattingController | each shot sends the ball to the expected area |
| 5 | Runs, wickets, overs, wides, no-balls, innings, target | MatchManager, ScoreManager | rule tests pass |
| 6 | AI batting and bowling, three difficulty levels | AIController | a full innings plays against the AI |
| 7 | Menus, team and match setup, toss, scoreboard, results | GameManager, TeamManager, UIManager | full flow from loading screen to rematch |
| 8 | Audio, polish, optimisation, Windows build | AudioManager | the .exe plays a whole match |

Each new feature goes in its own folder under `Scripts/` (Match, Gameplay, AI, UI, Audio).
Match rules will be plain C# classes with no physics or UI code, so they can be tested alone.

## Decisions assumed where the brief was silent or clashed
- **Batting camera** sits behind the bowler's arm, so A (cover) and D (leg side) match the
  screen direction for a right-hander.
- **Pull shot** has no key in the brief: D on a short ball plays it.
- **Lofted shots:** hold Space with W, A or D.
- **Format and overs:** T10, T20 and ODI set 10, 20 and 50 overs; 2 and 5 are quick-match options.
- **Tournament Mode** is greyed out and labelled "Coming soon" until it works.
- **Input** will use Unity's Input System package.
