using UnityEngine;
using System.Collections;

namespace MyProject.RobotControl
{
    /// <summary>
    /// Pick-and-Place 전체 시퀀스를 관리하는 컨트롤러
    /// Unity 단독 실행 (ROS 의존성 없음)
    /// </summary>
    public class PickAndPlaceController : MonoBehaviour
    {
        [Header("Robot Components")]
        [Tooltip("FK Robot component")]
        public FKRobot fkRobot;

        [Tooltip("IK Robot component (optional, not used if using predefined poses)")]
        public IKRobot ikRobot;

        [Tooltip("Gripper component")]
        public SimpleGripper gripper;

        [Header("Control Mode")]
        [Tooltip("Use predefined poses (recommended) or IK (experimental)")]
        public bool usePredefinedPoses = false;

        [Header("Predefined Poses")]
        [Tooltip("Collection of predefined joint poses for pick-and-place")]
        public PickAndPlacePoses poses = new PickAndPlacePoses();

        [Header("Joint Control Settings")]
        [Tooltip("Stiffness for joint movements")]
        public float jointStiffness = 3000f;

        [Tooltip("Damping for joint movements")]
        public float jointDamping = 1000f;

        [Tooltip("Force limit for joint movements")]
        public float jointForceLimit = 1000f;

        [Header("Pick-and-Place Settings")]
        [Tooltip("Target object to pick")]
        public GameObject targetObject;

        [Tooltip("Place position in world space")]
        public Vector3 placePosition = new Vector3(0.5f, 0.2f, 0.3f);

        [Tooltip("Height offset above object for pre-grasp pose (meters) - only used in IK mode")]
        public float preGraspHeight = 0.1f;

        [Tooltip("Height offset for lifting object (meters) - only used in IK mode")]
        public float liftHeight = 0.15f;

        [Tooltip("Movement duration for each phase (seconds)")]
        public float movementDuration = 5.0f;

        [Tooltip("Wait time between phases (seconds)")]
        public float phaseWaitTime = 1.0f;

        [Tooltip("Grasp offset from object center (for positioning gripper) - only used in IK mode")]
        public Vector3 graspOffset = Vector3.zero;

        [Header("Auto-Start")]
        [Tooltip("Automatically start pick-and-place on Play")]
        public bool autoStart = false;

        [Tooltip("Delay before auto-start (seconds)")]
        public float autoStartDelay = 2.0f;

        [Header("Debug")]
        [Tooltip("Show debug information")]
        public bool showDebug = true;

        [Tooltip("Show gizmos for waypoints")]
        public bool showGizmos = true;

        // State machine
        public enum PickAndPlaceState
        {
            Idle,
            MovingToPreGrasp,
            MovingToGrasp,
            Grasping,
            Lifting,
            MovingToPrePlace,
            MovingToPlace,
            Releasing,
            Retreating,
            Completed,
            Failed
        }

        private PickAndPlaceState currentState = PickAndPlaceState.Idle;
        private Coroutine currentSequence = null;

        // Waypoints
        private Vector3 preGraspPosition;
        private Vector3 graspPosition;
        private Vector3 liftPosition;
        private Vector3 prePlacePosition;
        private Vector3 retreatPosition;

        void Start()
        {
            ValidateComponents();

            if (autoStart)
            {
                StartCoroutine(AutoStartSequence());
            }
        }

        void ValidateComponents()
        {
            if (fkRobot == null)
            {
                fkRobot = GetComponent<FKRobot>();
                if (fkRobot == null)
                {
                    Debug.LogError("[PickAndPlaceController] FKRobot component not found!");
                }
                else
                {
                    // Initialize poses with correct joint count
                    if (fkRobot.jointChain != null && fkRobot.jointChain.Count > 0)
                    {
                        poses.InitializeWithJointCount(fkRobot.jointChain.Count);

                        if (showDebug)
                        {
                            Debug.Log($"[PickAndPlaceController] Initialized poses for {fkRobot.jointChain.Count} joints");
                        }
                    }
                }
            }

            if (ikRobot == null && !usePredefinedPoses)
            {
                ikRobot = GetComponent<IKRobot>();
                if (ikRobot == null)
                {
                    Debug.LogWarning("[PickAndPlaceController] IKRobot component not found! Switching to predefined poses mode.");
                    usePredefinedPoses = true;
                }
            }

            if (gripper == null)
            {
                gripper = GetComponent<SimpleGripper>();
                if (gripper == null)
                {
                    Debug.LogError("[PickAndPlaceController] SimpleGripper component not found!");
                }
            }
        }

        /// <summary>
        /// Capture current robot pose (for setting up predefined poses in Unity Editor)
        /// </summary>
        [ContextMenu("Capture Current Pose")]
        public void CaptureCurrentPose()
        {
            if (fkRobot == null || fkRobot.jointChain == null || fkRobot.jointChain.Count == 0)
            {
                Debug.LogError("[PickAndPlaceController] Cannot capture pose: FKRobot not ready");
                return;
            }

            fkRobot.PrintCurrentJointPositions();
            Debug.Log("[PickAndPlaceController] Use these values to configure predefined poses in the Inspector");
        }

        IEnumerator AutoStartSequence()
        {
            yield return new WaitForSeconds(autoStartDelay);
            StartPickAndPlace();
        }

        /// <summary>
        /// Start pick-and-place sequence with current settings
        /// </summary>
        public void StartPickAndPlace()
        {
            if (targetObject == null)
            {
                Debug.LogError("[PickAndPlaceController] No target object assigned!");
                return;
            }

            StartPickAndPlace(targetObject, placePosition);
        }

        /// <summary>
        /// Start pick-and-place sequence with specified object and place position
        /// </summary>
        /// <param name="obj">Object to pick</param>
        /// <param name="place">Position to place object</param>
        public void StartPickAndPlace(GameObject obj, Vector3 place)
        {
            if (currentSequence != null)
            {
                Debug.LogWarning("[PickAndPlaceController] Sequence already running!");
                return;
            }

            if (obj == null)
            {
                Debug.LogError("[PickAndPlaceController] Target object is null!");
                currentState = PickAndPlaceState.Failed;
                return;
            }

            targetObject = obj;
            placePosition = place;

            CalculateWaypoints();

            currentSequence = StartCoroutine(PickAndPlaceSequence());
        }

        /// <summary>
        /// Stop current pick-and-place sequence
        /// </summary>
        public void StopSequence()
        {
            if (currentSequence != null)
            {
                StopCoroutine(currentSequence);
                currentSequence = null;
            }

            currentState = PickAndPlaceState.Idle;

            if (showDebug)
            {
                Debug.Log("[PickAndPlaceController] Sequence stopped");
            }
        }

        /// <summary>
        /// Get current state
        /// </summary>
        public PickAndPlaceState GetCurrentState()
        {
            return currentState;
        }

        /// <summary>
        /// Check if sequence is running
        /// </summary>
        public bool IsRunning()
        {
            return currentSequence != null && currentState != PickAndPlaceState.Idle
                && currentState != PickAndPlaceState.Completed && currentState != PickAndPlaceState.Failed;
        }

        // Main sequence coroutine
        private IEnumerator PickAndPlaceSequence()
        {
            if (showDebug)
            {
                Debug.Log("[PickAndPlaceController] === Starting Pick-and-Place Sequence ===");
                Debug.Log($"Target: {targetObject.name}, Place Position: {placePosition}");
            }

            // Ensure predefined poses are initialized if that mode is selected
            if (usePredefinedPoses)
            {
                if (!EnsurePosesInitializedIfNeeded())
                {
                    Debug.LogError("[PickAndPlaceController] Predefined poses not ready. Configure poses in Inspector or wait for FKRobot to initialize joint chain.");
                    currentState = PickAndPlaceState.Failed;
                    currentSequence = null;
                    yield break;
                }
            }

            // Ensure gripper is open
            gripper.OpenGripper();
            yield return new WaitForSeconds(phaseWaitTime);

            // Phase 1: Move to Pre-Grasp
            yield return MoveToPreGrasp();
            if (currentState == PickAndPlaceState.Failed) yield break;

            // Phase 2: Move to Grasp
            yield return MoveToGrasp();
            if (currentState == PickAndPlaceState.Failed) yield break;

            // Phase 3: Close Gripper
            yield return Grasp();
            if (currentState == PickAndPlaceState.Failed) yield break;

            // Phase 4: Lift Object
            yield return Lift();
            if (currentState == PickAndPlaceState.Failed) yield break;

            // Phase 5: Move to Pre-Place
            yield return MoveToPrePlace();
            if (currentState == PickAndPlaceState.Failed) yield break;

            // Phase 6: Move to Place
            yield return MoveToPlace();
            if (currentState == PickAndPlaceState.Failed) yield break;

            // Phase 7: Release Object
            yield return Release();
            if (currentState == PickAndPlaceState.Failed) yield break;

            // Phase 8: Retreat
            yield return Retreat();
            if (currentState == PickAndPlaceState.Failed) yield break;

            // Sequence completed
            currentState = PickAndPlaceState.Completed;
            currentSequence = null;

            if (showDebug)
            {
                Debug.Log("[PickAndPlaceController] === Sequence Completed Successfully! ===");
            }
        }

        // Individual phase coroutines

        private IEnumerator MoveToPreGrasp()
        {
            currentState = PickAndPlaceState.MovingToPreGrasp;

            if (showDebug)
            {
                Debug.Log("[PickAndPlaceController] Phase 1: Moving to Pre-Grasp");
            }

            if (usePredefinedPoses)
            {
                // Use predefined pose
                yield return MoveToPose(poses.preGraspPose);
            }
            else
            {
                // Use IK
                yield return StartCoroutine(ikRobot.MoveToPositionCoroutine(preGraspPosition, movementDuration));
            }

            yield return new WaitForSeconds(phaseWaitTime);
        }

        private IEnumerator MoveToGrasp()
        {
            currentState = PickAndPlaceState.MovingToGrasp;

            if (showDebug)
            {
                Debug.Log("[PickAndPlaceController] Phase 2: Moving to Grasp");
            }

            if (usePredefinedPoses)
            {
                // Use predefined pose
                yield return MoveToPose(poses.graspPose);
            }
            else
            {
                // Use IK
                yield return StartCoroutine(ikRobot.MoveToPositionCoroutine(graspPosition, movementDuration * 0.5f));
            }

            yield return new WaitForSeconds(phaseWaitTime);
        }

        private IEnumerator Grasp()
        {
            currentState = PickAndPlaceState.Grasping;

            if (showDebug)
            {
                Debug.Log("[PickAndPlaceController] Phase 3: Closing gripper");
            }

            gripper.CloseGripper();

            // Wait for gripper to close
            float elapsed = 0f;
            while (elapsed < 2.0f && !gripper.IsClosed())
            {
                elapsed += Time.deltaTime;
                yield return null;
            }

            yield return new WaitForSeconds(0.3f);

            // Attach object to gripper
            if (targetObject != null)
            {
                gripper.AttachObject(targetObject);

                if (showDebug)
                {
                    if (gripper.IsGripping())
                    {
                        Debug.Log("[PickAndPlaceController] Object grasped successfully!");
                    }
                    else
                    {
                        Debug.LogWarning("[PickAndPlaceController] Failed to grasp object!");
                        currentState = PickAndPlaceState.Failed;
                    }
                }
            }

            yield return new WaitForSeconds(phaseWaitTime);
        }

        private IEnumerator Lift()
        {
            currentState = PickAndPlaceState.Lifting;

            if (showDebug)
            {
                Debug.Log("[PickAndPlaceController] Phase 4: Lifting object");
            }

            if (usePredefinedPoses)
            {
                yield return MoveToPose(poses.liftPose);
            }
            else
            {
                yield return StartCoroutine(ikRobot.MoveToPositionCoroutine(liftPosition, movementDuration * 0.7f));
            }

            yield return new WaitForSeconds(phaseWaitTime);
        }

        private IEnumerator MoveToPrePlace()
        {
            currentState = PickAndPlaceState.MovingToPrePlace;

            if (showDebug)
            {
                Debug.Log("[PickAndPlaceController] Phase 5: Moving to Pre-Place");
            }

            if (usePredefinedPoses)
            {
                yield return MoveToPose(poses.prePlacePose);
            }
            else
            {
                yield return StartCoroutine(ikRobot.MoveToPositionCoroutine(prePlacePosition, movementDuration));
            }

            yield return new WaitForSeconds(phaseWaitTime);
        }

        private IEnumerator MoveToPlace()
        {
            currentState = PickAndPlaceState.MovingToPlace;

            if (showDebug)
            {
                Debug.Log("[PickAndPlaceController] Phase 6: Moving to Place");
            }

            if (usePredefinedPoses)
            {
                yield return MoveToPose(poses.placePose);
            }
            else
            {
                yield return StartCoroutine(ikRobot.MoveToPositionCoroutine(placePosition, movementDuration * 0.5f));
            }

            yield return new WaitForSeconds(phaseWaitTime);
        }

        private IEnumerator Release()
        {
            currentState = PickAndPlaceState.Releasing;

            if (showDebug)
            {
                Debug.Log("[PickAndPlaceController] Phase 7: Releasing object");
            }

            gripper.ReleaseObject();
            yield return new WaitForSeconds(0.2f);

            gripper.OpenGripper();

            // Wait for gripper to open
            float elapsed = 0f;
            while (elapsed < 2.0f && !gripper.IsOpen())
            {
                elapsed += Time.deltaTime;
                yield return null;
            }

            yield return new WaitForSeconds(phaseWaitTime);
        }

        private IEnumerator Retreat()
        {
            currentState = PickAndPlaceState.Retreating;

            if (showDebug)
            {
                Debug.Log("[PickAndPlaceController] Phase 8: Retreating");
            }

            if (usePredefinedPoses)
            {
                yield return MoveToPose(poses.retreatPose);
            }
            else
            {
                yield return StartCoroutine(ikRobot.MoveToPositionCoroutine(retreatPosition, movementDuration * 0.5f));
            }

            yield return new WaitForSeconds(phaseWaitTime);
        }

        /// <summary>
        /// Ensure poses are initialized when using predefined mode.
        /// Returns true if poses are valid.
        /// </summary>
        private bool EnsurePosesInitializedIfNeeded()
        {
            if (!usePredefinedPoses)
                return true;

            if (poses == null)
                poses = new PickAndPlacePoses();

            // If already valid, nothing to do
            if (poses.AreAllPosesValid())
                return true;

            // Try to initialize using current joint count
            if (fkRobot == null)
                fkRobot = GetComponent<FKRobot>();

            int jointCount = (fkRobot != null && fkRobot.jointChain != null) ? fkRobot.jointChain.Count : 0;
            if (jointCount <= 0)
                return false; // Not ready yet

            poses.InitializeWithJointCount(jointCount);

            if (showDebug)
            {
                Debug.Log($"[PickAndPlaceController] Initialized predefined poses with {jointCount} joints");
            }

            return poses.AreAllPosesValid();
        }

        /// <summary>
        /// Move robot to a predefined joint pose
        /// </summary>
        private IEnumerator MoveToPose(JointPose targetPose)
        {
            // Late-ensure in case initialization was delayed
            if (usePredefinedPoses && !EnsurePosesInitializedIfNeeded())
            {
                Debug.LogError("[PickAndPlaceController] Invalid pose (poses not initialized). Configure poses in Inspector or switch to IK mode.");
                currentState = PickAndPlaceState.Failed;
                yield break;
            }

            if (targetPose == null || !targetPose.IsValid())
            {
                Debug.LogError($"[PickAndPlaceController] Invalid pose!");
                currentState = PickAndPlaceState.Failed;
                yield break;
            }

            if (showDebug)
            {
                Debug.Log($"[PickAndPlaceController] Moving to pose: {targetPose.poseName}");
            }

            // Set joint targets
            fkRobot.SetJointTargets(targetPose, jointStiffness, jointDamping, jointForceLimit);

            // Wait for movement duration
            yield return new WaitForSeconds(movementDuration);

            if (showDebug)
            {
                Debug.Log($"[PickAndPlaceController] Reached pose: {targetPose.poseName}");
            }
        }

        // Calculate all waypoints for the sequence
        private void CalculateWaypoints()
        {
            if (targetObject == null) return;

            // Get object position
            Vector3 objectPosition = targetObject.transform.position;

            // Pre-Grasp: Above object
            preGraspPosition = objectPosition + graspOffset + Vector3.up * preGraspHeight;

            // Grasp: At object
            graspPosition = objectPosition + graspOffset;

            // Lift: Above grasp
            liftPosition = graspPosition + Vector3.up * liftHeight;

            // Pre-Place: Above place position
            prePlacePosition = placePosition + Vector3.up * preGraspHeight;

            // Retreat: Above place position (same as pre-place)
            retreatPosition = prePlacePosition + Vector3.up * 0.05f;

            if (showDebug)
            {
                Debug.Log("[PickAndPlaceController] Waypoints calculated:");
                Debug.Log($"  Pre-Grasp: {preGraspPosition}");
                Debug.Log($"  Grasp: {graspPosition}");
                Debug.Log($"  Lift: {liftPosition}");
                Debug.Log($"  Pre-Place: {prePlacePosition}");
                Debug.Log($"  Place: {placePosition}");
                Debug.Log($"  Retreat: {retreatPosition}");
            }
        }

        // Manual controls for testing
        [ContextMenu("Start Pick and Place")]
        void TestStartPickAndPlace()
        {
            StartPickAndPlace();
        }

        [ContextMenu("Stop Sequence")]
        void TestStopSequence()
        {
            StopSequence();
        }

        [ContextMenu("Open Gripper")]
        void TestOpenGripper()
        {
            if (gripper != null)
            {
                gripper.OpenGripper();
            }
        }

        [ContextMenu("Close Gripper")]
        void TestCloseGripper()
        {
            if (gripper != null)
            {
                gripper.CloseGripper();
            }
        }

        // Gizmos for visualization
        void OnDrawGizmos()
        {
            if (!showGizmos) return;

            // Draw waypoints if calculated
            if (targetObject != null && Application.isPlaying)
            {
                // Pre-Grasp
                Gizmos.color = Color.yellow;
                Gizmos.DrawWireSphere(preGraspPosition, 0.02f);
                Gizmos.DrawLine(preGraspPosition, graspPosition);

                // Grasp
                Gizmos.color = Color.red;
                Gizmos.DrawWireSphere(graspPosition, 0.025f);
                Gizmos.DrawLine(graspPosition, liftPosition);

                // Lift
                Gizmos.color = Color.green;
                Gizmos.DrawWireSphere(liftPosition, 0.02f);
                Gizmos.DrawLine(liftPosition, prePlacePosition);

                // Pre-Place
                Gizmos.color = Color.cyan;
                Gizmos.DrawWireSphere(prePlacePosition, 0.02f);
                Gizmos.DrawLine(prePlacePosition, placePosition);

                // Place
                Gizmos.color = Color.blue;
                Gizmos.DrawWireSphere(placePosition, 0.025f);
                Gizmos.DrawLine(placePosition, retreatPosition);

                // Retreat
                Gizmos.color = Color.magenta;
                Gizmos.DrawWireSphere(retreatPosition, 0.02f);

                // Draw current target
                if (ikRobot != null)
                {
                    Vector3 currentEE = ikRobot.GetEndEffectorPosition();
                    Gizmos.color = Color.white;
                    Gizmos.DrawWireSphere(currentEE, 0.03f);
                }
            }
            else if (!Application.isPlaying)
            {
                // In editor, show place position
                Gizmos.color = Color.blue;
                Gizmos.DrawWireSphere(placePosition, 0.03f);

                // Draw label
                UnityEditor.Handles.Label(placePosition + Vector3.up * 0.05f, "Place Position");
            }
        }
    }
}
