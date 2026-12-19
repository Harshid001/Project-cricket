#if UNITY_EDITOR
using CricketGame.Gameplay.Animation;
using UnityEditor;
using UnityEngine;

namespace CricketGame.Animation.Editor
{
    public class CricketAnimationTestWindow : EditorWindow
    {
        private GameObject testPlayer;
        private Animator testAnimator;
        private CricketAnimationAdapter testAdapter;
        private int testStance = 0;
        private int testShot = 0;
        private float testSpeed = 0f;
        private bool testReady = false;
        private bool testLeftHanded = false;
        private PlayerRole testRole = PlayerRole.Batter;

        [MenuItem("Tools/Cricket Animation/Animation Test Window")]
        public static void ShowWindow()
        {
            GetWindow<CricketAnimationTestWindow>("Cricket Animation Test");
        }

        private void OnGUI()
        {
            GUILayout.Label("Cricket Animation Test", EditorStyles.boldLabel);
            EditorGUILayout.Space();

            EditorGUILayout.LabelField("Player Setup", EditorStyles.boldLabel);
            testPlayer = (GameObject)EditorGUILayout.ObjectField("Test Player", testPlayer, typeof(GameObject), true);
            
            if (testPlayer != null)
            {
                if (testAnimator == null) testAnimator = testPlayer.GetComponent<Animator>();
                if (testAdapter == null) testAdapter = testPlayer.GetComponent<CricketGame.Gameplay.Animation.CricketAnimationAdapter>();

                testAnimator = (Animator)EditorGUILayout.ObjectField("Animator", testAnimator, typeof(Animator), true);
                testAdapter = (CricketGame.Gameplay.Animation.CricketAnimationAdapter)EditorGUILayout.ObjectField("Adapter", testAdapter, typeof(CricketGame.Gameplay.Animation.CricketAnimationAdapter), true);

                if (testAdapter != null)
                {
                    testRole = (PlayerRole)EditorGUILayout.EnumPopup("Role", testRole);
                    testAdapter.SetRole(testRole);

                    if (testRole == PlayerRole.Batter)
                    {
                        EditorGUILayout.Space();
                        EditorGUILayout.LabelField("Batting Controls", EditorStyles.boldLabel);
                        
                        testReady = EditorGUILayout.Toggle("Is Ready", testReady);
                        if (testAdapter != null) testAdapter.SetReady(testReady);

                        testLeftHanded = EditorGUILayout.Toggle("Left Handed", testLeftHanded);
                        if (testAdapter != null) testAdapter.SetHandedness(testLeftHanded);

                        testStance = EditorGUILayout.IntPopup("Stance", testStance, 
                            new[] { "Normal", "Aggressive", "Defensive", "Open", "Closed", "HighBacklift", "LowBacklift", "ReadyPos", "NervousIdle" },
                            new[] { 0, 1, 2, 3, 4, 5, 6, 7, 8 });
                        if (testAdapter != null) testAdapter.SetStance((BattingStance)testStance);

                        testShot = EditorGUILayout.IntPopup("Shot", testShot,
                            new[] { "Defence", "StraightDrive", "CoverDrive", "Pull", "Hook", "Cut", "LoftedDrive", "Sweep", "LateDefence" },
                            new[] { 0, 1, 2, 3, 4, 5, 6, 7, 8 });
                        
                        if (GUILayout.Button("Play Shot"))
                        {
                            if (testAdapter != null)
                                testAdapter.SetPendingShot((ShotType)testShot);
                        }

                        if (GUILayout.Button("Trigger Bat Tap"))
                        {
                            if (testAdapter != null)
                                testAdapter.TriggerBatTap();
                        }

                        if (GUILayout.Button("Trigger Guard"))
                        {
                            if (testAdapter != null)
                                testAdapter.TriggerGuard();
                        }

                        if (GUILayout.Button("Return to Stance"))
                        {
                            if (testAdapter != null)
                                testAdapter.TriggerReturnToStance();
                        }
                    }
                    else if (testRole == CricketGame.Gameplay.Animation.PlayerRole.Bowler)
                    {
                        EditorGUILayout.Space();
                        EditorGUILayout.LabelField("Bowling Controls", EditorStyles.boldLabel);

                        int bowlingStyle = EditorGUILayout.IntField("Bowling Style", 0);
                        float runUpDuration = EditorGUILayout.FloatField("Run-Up Duration", 1.4f);

                        if (GUILayout.Button("Start Run-Up"))
                        {
                            if (testAdapter != null)
                            {
                                testAdapter.SetBowlingStyle(bowlingStyle, runUpDuration);
                                testAdapter.TriggerBowl();
                            }
                        }

                        if (GUILayout.Button("Return to Mark"))
                        {
                            if (testAdapter != null)
                                testAdapter.TriggerReturnToMark();
                        }
                    }
                    else if (testRole == CricketGame.Gameplay.Animation.PlayerRole.Fielder)
                    {
                        EditorGUILayout.Space();
                        EditorGUILayout.LabelField("Fielding Controls", EditorStyles.boldLabel);

                        testSpeed = EditorGUILayout.Slider("Move Speed", testSpeed, 0f, 10f);
                        if (testAdapter != null) testAdapter.SetMovement(testSpeed, 0f, 1f, testSpeed > 5f);

                        if (GUILayout.Button("Trigger Catch"))
                        {
                            if (testAdapter != null)
                                testAdapter.TriggerCatch(1.5f);
                        }

                        if (GUILayout.Button("Trigger Throw"))
                        {
                            if (testAdapter != null)
                                testAdapter.TriggerThrow(24f);
                        }

                        if (GUILayout.Button("Trigger Dive"))
                        {
                            if (testAdapter != null)
                                testAdapter.TriggerDive(Vector2.right);
                        }
                    }
                    else if (testRole == CricketGame.Gameplay.Animation.PlayerRole.Wicketkeeper)
                    {
                        EditorGUILayout.Space();
                        EditorGUILayout.LabelField("Wicketkeeping Controls", EditorStyles.boldLabel);

                        bool deepCrouch = EditorGUILayout.Toggle("Deep Crouch", false);
                        float keeperDir = EditorGUILayout.Slider("Keeper Direction", 0f, -1f, 1f);

                        if (GUILayout.Button("Trigger Keeper Catch"))
                        {
                            if (testAdapter != null)
                                testAdapter.TriggerKeeperCatch();
                        }

                        if (GUILayout.Button("Trigger Keeper Dive Left"))
                        {
                            if (testAdapter != null)
                                testAdapter.TriggerKeeperDive(-1f);
                        }

                        if (GUILayout.Button("Trigger Keeper Dive Right"))
                        {
                            if (testAdapter != null)
                                testAdapter.TriggerKeeperDive(1f);
                        }

                        if (GUILayout.Button("Trigger Stump"))
                        {
                            if (testAdapter != null)
                                testAdapter.TriggerStump();
                        }
                    }

                    EditorGUILayout.Space();
                    EditorGUILayout.LabelField("Celebration", EditorStyles.boldLabel);
                    int celebType = EditorGUILayout.IntField("Celebration Type", 0);
                    int groupIndex = EditorGUILayout.IntField("Group Index", 0);
                    if (GUILayout.Button("Trigger Celebration"))
                    {
                        if (testAdapter != null)
                            testAdapter.TriggerCelebration(celebType, groupIndex);
                    }
                }

                if (testAnimator != null)
                {
                    EditorGUILayout.Space();
                    EditorGUILayout.LabelField("Animator Debug", EditorStyles.boldLabel);
                    EditorGUILayout.LabelField("Current State: " + testAnimator.GetCurrentAnimatorStateInfo(0).fullPathHash.ToString());
                    EditorGUILayout.LabelField("Normalized Time: " + testAnimator.GetCurrentAnimatorStateInfo(0).normalizedTime.ToString("F2"));
                    EditorGUILayout.LabelField("Speed: " + testAnimator.GetFloat("Speed").ToString("F2"));
                    EditorGUILayout.LabelField("IsReady: " + testAnimator.GetBool("IsReady").ToString());
                    EditorGUILayout.LabelField("Handedness: " + testAnimator.GetFloat("Handedness").ToString("F1"));
                }
            }
        }
    }
}
#endif