# Cricket game foundation

## Ownership

- `Core` contains cricket rules, match phases, match configuration, and scorecards. It must not depend on scene objects or UI.
- `Gameplay` contains the Unity components that simulate bowling, batting, ball flight, fielding, and scoring events.
- `Presentation` contains cameras, HUD, replay presentation, and audio feedback. It reads match state and does not decide official scores.
- `Infrastructure` contains save data and later website/network adapters. Keep browser communication out of cricket rules.
- `Assets/CricketArena` contains the imported Phase 1 stadium builder and shared stadium measurements; it builds as a separate scene from the graybox prototype.
- `Art`, `Audio`, `Prefabs`, `Scenes`, and `Config` hold authored game assets and ScriptableObject settings.

## Data flow

1. `BowlingController` launches or reuses the ball; the ball Rigidbody simulates flight and collision in Unity.
2. Batting and fielding turn contacts into gameplay events.
3. A `DeliveryOutcome` represents the official result of one ball.
4. `MatchController` records the outcome in an innings scorecard and advances match phase.
5. Presentation reads the scorecard and phase to update the HUD.
6. A later web adapter sends completed match results to the website. The web layer must not control local ball physics.

## First implementation order

1. Keep the current graybox scene as the physics sandbox; the prototype now uses the shared scorecard and innings flow.
2. Move shot timing and contact into the batting gameplay component.
3. Replace prototype speed/lift values with reusable bowling profiles and add swing/spin forces.
4. Connect wicket, extras, keeper, and fielding events to `DeliveryOutcome`.
5. Add match modes, team lineups, player roles, and authored animations.
6. Replace placeholder presentation with authored player, pitch, and stadium assets.
7. Add save data, then website integration, then authoritative online matches.

The first pass deliberately keeps Unity as the simulation owner and leaves website, persistence, and multiplayer adapters as later milestones.
