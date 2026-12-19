# Integration Guide — Importing into an Existing Unity 6 Cricket Game

## 1. Required Unity Package Manager Dependencies
Install via **Window → Package Manager**:
- `com.unity.animation.rigging` (1.3.0+) — Humanoid IK & multi-aim constraints
- `com.unity.cloud.gltfast` (6.10.1+) — Native glTF 2.0 (`.glb`) rigged model & skinning import
- `com.unity.render-pipelines.universal` (17.0.3+) — URP Lit materials

## 2. Importing the Modular Package
1. Copy `UnityProject/Assets/CricketAnimation/` into your existing Unity 6 project's `Assets/` folder.
2. Wait for Unity to import `.glb` models, `.anim` clips, `.controller` assets, and compile C# scripts.
3. Run **Tools → Cricket Animation → Validate Asset Pack** from the Unity top menu to verify all clips, controllers, and prefabs.
4. Open `Assets/CricketAnimation/Scenes/Cricket_Animation_Demo.unity` and enter **Play Mode** to test all animations with the on-screen **Animation Test Panel** and **Cricket Animation Debugger**.

## 3. Modular API Usage
- **Batting**: `strikerBatsman.SetHandedness(BattingHandedness.LeftHanded); strikerBatsman.PlayShot(BattingShotType.CoverDrive, aimDir, 1.1f);`
- **Bowling**: `bowler.StartDelivery(BowlingDeliveryType.Yorker);` (ball releases automatically on `OnBallRelease` AnimationEvent)
- **Running**: `runningController.StartSynchronizedRun(2, diveAtFinish: true);`
- **Fielding**: `fielder.InterceptBall(ballTracking.PredictedInterceptionPoint); fielder.PlayCatch(CatchType.DivingForward, ballTransform);`
- **Wicketkeeper**: `wicketkeeper.PerformAction(WicketkeeperActionType.StumpingAction, ballTransform);`
- **Umpire**: `umpire.TriggerSignal(UmpireSignalType.SixRuns);`
