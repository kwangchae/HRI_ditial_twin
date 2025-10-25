using UnityEngine;
using System.Collections;

namespace MyProject.RobotControl
{
    /// <summary>
    /// Unity ArticulationBody 기반 간단한 그리퍼 제어
    /// ROS 의존성 없이 Unity 단독으로 동작
    /// </summary>
    public class SimpleGripper : MonoBehaviour
    {
        [Header("Gripper Settings")]
        [Tooltip("Gripper jaw1 ArticulationBody")]
        public ArticulationBody gripperJaw1;

        [Tooltip("Gripper jaw2 ArticulationBody")]
        public ArticulationBody gripperJaw2;

        [Tooltip("Open position value (degrees for revolute, meters for prismatic)")]
        public float openPosition = 0.02f;

        [Tooltip("Closed position value")]
        public float closedPosition = 0.0f;

        [Tooltip("Speed of gripper movement")]
        public float gripperSpeed = 0.5f;

        [Tooltip("Force limit for gripper")]
        public float forceLimit = 100f;

        [Header("Grip Detection")]
        [Tooltip("Trigger collider for detecting grippable objects")]
        public Collider gripTrigger;

        [Tooltip("Layer mask for grippable objects")]
        public LayerMask grippableLayer = ~0;

        [Header("Debug")]
        public bool showDebugInfo = true;

        // Current state
        public enum GripperState
        {
            Open,
            Opening,
            Closed,
            Closing,
            Gripping
        }

        private GripperState currentState = GripperState.Open;
        private GameObject grippedObject = null;
        private Rigidbody grippedRigidbody = null;

        // Objects in grip range
        private GameObject objectInRange = null;

        void Start()
        {
            ValidateSetup();
            InitializeGripper();
        }

        void ValidateSetup()
        {
            if (gripperJaw1 == null)
            {
                Debug.LogError($"[SimpleGripper] gripperJaw1 is not assigned!");
            }

            if (gripperJaw2 == null)
            {
                Debug.LogError($"[SimpleGripper] gripperJaw2 is not assigned!");
            }

            if (gripTrigger == null)
            {
                Debug.LogWarning($"[SimpleGripper] gripTrigger is not assigned. Auto-detecting grippable objects will not work.");
            }
        }

        void InitializeGripper()
        {
            // Set initial position to open
            SetGripperPosition(openPosition);
            currentState = GripperState.Open;

            if (showDebugInfo)
            {
                Debug.Log($"[SimpleGripper] Initialized. Open={openPosition}, Closed={closedPosition}");
            }
        }

        /// <summary>
        /// Open the gripper
        /// </summary>
        public void OpenGripper()
        {
            if (currentState == GripperState.Opening || currentState == GripperState.Open)
                return;

            // Release any gripped object first
            if (IsGripping())
            {
                ReleaseObject();
            }

            SetGripperPosition(openPosition);
            currentState = GripperState.Opening;

            if (showDebugInfo)
            {
                Debug.Log($"[SimpleGripper] Opening gripper to {openPosition}");
            }

            StartCoroutine(WaitForGripperState(GripperState.Open, 1.0f));
        }

        /// <summary>
        /// Close the gripper
        /// </summary>
        public void CloseGripper()
        {
            if (currentState == GripperState.Closing || currentState == GripperState.Closed)
                return;

            SetGripperPosition(closedPosition);
            currentState = GripperState.Closing;

            if (showDebugInfo)
            {
                Debug.Log($"[SimpleGripper] Closing gripper to {closedPosition}");
            }

            StartCoroutine(WaitForGripperState(GripperState.Closed, 1.0f));

            // If object in range, try to grip it
            if (objectInRange != null)
            {
                StartCoroutine(AttachObjectAfterClose(0.5f));
            }
        }

        /// <summary>
        /// Check if gripper is currently gripping an object
        /// </summary>
        public bool IsGripping()
        {
            return currentState == GripperState.Gripping && grippedObject != null;
        }

        /// <summary>
        /// Check if gripper is open
        /// </summary>
        public bool IsOpen()
        {
            return currentState == GripperState.Open;
        }

        /// <summary>
        /// Check if gripper is closed
        /// </summary>
        public bool IsClosed()
        {
            return currentState == GripperState.Closed || currentState == GripperState.Gripping;
        }

        /// <summary>
        /// Get current gripper state
        /// </summary>
        public GripperState GetState()
        {
            return currentState;
        }

        /// <summary>
        /// Manually attach an object to the gripper
        /// </summary>
        public void AttachObject(GameObject obj)
        {
            if (obj == null)
            {
                Debug.LogWarning("[SimpleGripper] Cannot attach null object");
                return;
            }

            if (IsGripping())
            {
                Debug.LogWarning("[SimpleGripper] Already gripping an object. Release first.");
                return;
            }

            grippedObject = obj;
            grippedRigidbody = obj.GetComponent<Rigidbody>();

            if (grippedRigidbody == null)
            {
                Debug.LogWarning($"[SimpleGripper] Object {obj.name} has no Rigidbody. Adding one.");
                grippedRigidbody = obj.AddComponent<Rigidbody>();
            }

            // Make Rigidbody kinematic to disable physics simulation
            // This prevents physics conflicts with ArticulationBody
            if (grippedRigidbody != null)
            {
                grippedRigidbody.isKinematic = true;
            }

            // Set object as child of gripper jaw (Parent-Child transform relationship)
            // This is compatible with ArticulationBody, unlike FixedJoint
            if (gripperJaw1 != null)
            {
                obj.transform.SetParent(gripperJaw1.transform, true);
            }

            currentState = GripperState.Gripping;

            if (showDebugInfo)
            {
                Debug.Log($"[SimpleGripper] Attached object: {obj.name}");
            }
        }

        /// <summary>
        /// Release the gripped object
        /// </summary>
        public void ReleaseObject()
        {
            if (!IsGripping())
                return;

            if (grippedObject != null)
            {
                // Unparent object from gripper
                grippedObject.transform.SetParent(null);

                // Re-enable physics simulation
                if (grippedRigidbody != null)
                {
                    grippedRigidbody.isKinematic = false;
                }

                if (showDebugInfo)
                {
                    Debug.Log($"[SimpleGripper] Released object: {grippedObject.name}");
                }
            }

            grippedObject = null;
            grippedRigidbody = null;
            currentState = GripperState.Open;
        }

        /// <summary>
        /// Get the currently gripped object
        /// </summary>
        public GameObject GetGrippedObject()
        {
            return grippedObject;
        }

        // Private helper methods

        private void SetGripperPosition(float targetPosition)
        {
            if (gripperJaw1 != null)
            {
                SetArticulationDrive(gripperJaw1, targetPosition);
            }

            if (gripperJaw2 != null)
            {
                SetArticulationDrive(gripperJaw2, targetPosition);
            }
        }

        private void SetArticulationDrive(ArticulationBody joint, float target)
        {
            if (joint == null) return;

            ArticulationDrive drive;

            if (joint.jointType == ArticulationJointType.PrismaticJoint)
            {
                drive = joint.xDrive;
                drive.target = target;
                drive.stiffness = forceLimit * 10;
                drive.damping = forceLimit;
                drive.forceLimit = forceLimit;
                joint.xDrive = drive;
            }
            else if (joint.jointType == ArticulationJointType.RevoluteJoint)
            {
                drive = joint.xDrive;
                drive.target = target * Mathf.Rad2Deg; // Convert to degrees
                drive.stiffness = forceLimit * 10;
                drive.damping = forceLimit;
                drive.forceLimit = forceLimit;
                joint.xDrive = drive;
            }
        }

        private IEnumerator WaitForGripperState(GripperState targetState, float timeout)
        {
            float elapsed = 0f;

            while (elapsed < timeout)
            {
                // Check if gripper reached target (simple position check)
                if (CheckGripperAtPosition(targetState == GripperState.Open ? openPosition : closedPosition))
                {
                    currentState = targetState;
                    yield break;
                }

                elapsed += Time.deltaTime;
                yield return null;
            }

            // Timeout - assume reached
            currentState = targetState;
        }

        private bool CheckGripperAtPosition(float targetPosition)
        {
            float tolerance = 0.005f; // 5mm tolerance

            bool jaw1AtTarget = true;
            bool jaw2AtTarget = true;

            if (gripperJaw1 != null)
            {
                float currentPos = GetJointPosition(gripperJaw1);
                jaw1AtTarget = Mathf.Abs(currentPos - targetPosition) < tolerance;
            }

            if (gripperJaw2 != null)
            {
                float currentPos = GetJointPosition(gripperJaw2);
                jaw2AtTarget = Mathf.Abs(currentPos - targetPosition) < tolerance;
            }

            return jaw1AtTarget && jaw2AtTarget;
        }

        private float GetJointPosition(ArticulationBody joint)
        {
            if (joint == null) return 0f;

            if (joint.jointType == ArticulationJointType.PrismaticJoint)
            {
                return joint.jointPosition[0];
            }
            else if (joint.jointType == ArticulationJointType.RevoluteJoint)
            {
                return joint.jointPosition[0] * Mathf.Deg2Rad;
            }

            return 0f;
        }

        private IEnumerator AttachObjectAfterClose(float delay)
        {
            yield return new WaitForSeconds(delay);

            if (objectInRange != null && currentState == GripperState.Closed)
            {
                AttachObject(objectInRange);
            }
        }

        // Trigger detection
        void OnTriggerEnter(Collider other)
        {
            if (other.gameObject == gameObject) return;
            if (IsGripping()) return;

            // Check if object is on grippable layer
            if (((1 << other.gameObject.layer) & grippableLayer) == 0)
                return;

            objectInRange = other.gameObject;

            if (showDebugInfo)
            {
                Debug.Log($"[SimpleGripper] Object in range: {other.gameObject.name}");
            }
        }

        void OnTriggerExit(Collider other)
        {
            if (other.gameObject == objectInRange)
            {
                objectInRange = null;

                if (showDebugInfo)
                {
                    Debug.Log($"[SimpleGripper] Object left range: {other.gameObject.name}");
                }
            }
        }

        void OnDrawGizmos()
        {
            if (!showDebugInfo) return;

            // Draw gripper state
            if (gripTrigger != null)
            {
                Gizmos.color = IsGripping() ? Color.green : (IsClosed() ? Color.red : Color.yellow);
                Gizmos.DrawWireSphere(gripTrigger.transform.position, 0.02f);
            }

            // Draw line to gripped object
            if (grippedObject != null && gripperJaw1 != null)
            {
                Gizmos.color = Color.green;
                Gizmos.DrawLine(gripperJaw1.transform.position, grippedObject.transform.position);
            }
        }
    }
}
