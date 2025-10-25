using UnityEngine;

namespace MyProject.RobotControl
{
    /// <summary>
    /// 마우스로 그리퍼를 드래그하여 실시간 IK 테스트
    /// Interactive IK controller for testing with mouse dragging
    /// </summary>
    public class InteractiveIKController : MonoBehaviour
    {
        [Header("Components")]
        [Tooltip("FK Robot component")]
        public FKRobot fkRobot;

        [Tooltip("IK Robot component")]
        public IKRobot ikRobot;

        [Header("Interactive Settings")]
        [Tooltip("Enable mouse dragging")]
        public bool enableDragging = true;

        [Tooltip("Camera to use for raycasting (leave null for main camera)")]
        public Camera targetCamera;

        [Tooltip("Size of the draggable sphere at end effector")]
        public float dragHandleSize = 0.05f;

        [Tooltip("Distance from camera to drag target")]
        public float dragPlaneDistance = 0.5f;

        [Tooltip("Update IK every frame while dragging")]
        public bool continuousIK = true;

        [Tooltip("IK update frequency (updates per second) if not continuous")]
        public float ikUpdateRate = 10f;

        [Header("Visual Feedback")]
        [Tooltip("Show IK target sphere")]
        public bool showTarget = true;

        [Tooltip("Color of target sphere")]
        public Color targetColor = Color.green;

        [Tooltip("Color when dragging")]
        public Color draggingColor = Color.yellow;

        [Tooltip("Show reach lines")]
        public bool showReachLines = true;

        [Header("Control Settings")]
        [Tooltip("Maximum IK iterations per update")]
        public int maxIterations = 20;

        [Tooltip("Use simplified IK (faster but less accurate)")]
        public bool useSimplifiedIK = true;

        [Header("Debug")]
        [Tooltip("Show debug information")]
        public bool showDebug = true;

        // State
        private bool isDragging = false;
        private Vector3 ikTarget;
        private Vector3 dragOffset;
        private Plane dragPlane;
        private float lastIKUpdateTime;

        // Gizmo objects for visualization
        private GameObject targetGizmo;
        private Material targetMaterial;

        void Start()
        {
            ValidateComponents();
            InitializeTarget();
            CreateVisualGizmo();
        }

        void ValidateComponents()
        {
            if (fkRobot == null)
            {
                fkRobot = GetComponent<FKRobot>();
                if (fkRobot == null)
                {
                    Debug.LogError("[InteractiveIKController] FKRobot not found!");
                }
            }

            if (ikRobot == null)
            {
                ikRobot = GetComponent<IKRobot>();
                if (ikRobot == null)
                {
                    Debug.LogError("[InteractiveIKController] IKRobot not found!");
                }
            }

            if (targetCamera == null)
            {
                targetCamera = Camera.main;
                if (targetCamera == null)
                {
                    Debug.LogError("[InteractiveIKController] No camera found!");
                }
            }
        }

        void InitializeTarget()
        {
            // Set initial IK target to current end effector position
            if (ikRobot != null)
            {
                ikTarget = ikRobot.GetEndEffectorPosition();

                if (showDebug)
                {
                    Debug.Log($"[InteractiveIKController] Initial IK target: {ikTarget}");
                }
            }
        }

        void CreateVisualGizmo()
        {
            // Create a sphere for visual feedback
            targetGizmo = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            targetGizmo.name = "IK_Target_Gizmo";
            targetGizmo.transform.localScale = Vector3.one * dragHandleSize;
            targetGizmo.transform.position = ikTarget;

            // Remove collider so it doesn't interfere
            Collider col = targetGizmo.GetComponent<Collider>();
            if (col != null) Destroy(col);

            // Create material
            targetMaterial = new Material(Shader.Find("Standard"));
            targetMaterial.color = targetColor;
            targetGizmo.GetComponent<Renderer>().material = targetMaterial;

            targetGizmo.SetActive(showTarget);
        }

        void Update()
        {
            if (!enableDragging) return;

            HandleMouseInput();
            UpdateIK();
            UpdateVisuals();
        }

        void HandleMouseInput()
        {
            // Start dragging
            if (Input.GetMouseButtonDown(0))
            {
                Ray ray = targetCamera.ScreenPointToRay(Input.mousePosition);

                // Check if clicking on end effector or target gizmo
                float distanceToTarget = Vector3.Distance(ray.origin, ikTarget);
                Vector3 closestPoint = ray.GetPoint(distanceToTarget);

                if (Vector3.Distance(closestPoint, ikTarget) < dragHandleSize * 2f)
                {
                    isDragging = true;

                    // Create drag plane perpendicular to camera
                    Vector3 cameraForward = targetCamera.transform.forward;
                    dragPlane = new Plane(cameraForward, ikTarget);

                    // Calculate offset
                    float enter;
                    if (dragPlane.Raycast(ray, out enter))
                    {
                        Vector3 hitPoint = ray.GetPoint(enter);
                        dragOffset = ikTarget - hitPoint;
                    }

                    if (showDebug)
                    {
                        Debug.Log($"[InteractiveIKController] Started dragging at {ikTarget}");
                    }
                }
            }

            // Continue dragging
            if (Input.GetMouseButton(0) && isDragging)
            {
                Ray ray = targetCamera.ScreenPointToRay(Input.mousePosition);
                float enter;

                if (dragPlane.Raycast(ray, out enter))
                {
                    Vector3 hitPoint = ray.GetPoint(enter);
                    ikTarget = hitPoint + dragOffset;
                }
            }

            // Stop dragging
            if (Input.GetMouseButtonUp(0))
            {
                if (isDragging && showDebug)
                {
                    Debug.Log($"[InteractiveIKController] Stopped dragging at {ikTarget}");
                }
                isDragging = false;
            }

            // Keyboard shortcuts
            if (Input.GetKeyDown(KeyCode.R))
            {
                // Reset to current end effector position
                ikTarget = ikRobot.GetEndEffectorPosition();
                Debug.Log("[InteractiveIKController] Reset IK target to current position");
            }

            if (Input.GetKeyDown(KeyCode.Space))
            {
                // Toggle dragging
                enableDragging = !enableDragging;
                Debug.Log($"[InteractiveIKController] Dragging {(enableDragging ? "enabled" : "disabled")}");
            }
        }

        void UpdateIK()
        {
            if (ikRobot == null || fkRobot == null) return;

            // Check if we should update IK
            bool shouldUpdate = false;

            if (continuousIK)
            {
                shouldUpdate = isDragging;
            }
            else
            {
                float timeSinceLastUpdate = Time.time - lastIKUpdateTime;
                if (timeSinceLastUpdate >= 1f / ikUpdateRate)
                {
                    shouldUpdate = isDragging;
                }
            }

            if (shouldUpdate)
            {
                // Use simplified IK for interactive performance
                if (useSimplifiedIK)
                {
                    SimplifiedIK(ikTarget, maxIterations);
                }
                else
                {
                    ikRobot.MoveToPosition(ikTarget);
                }

                lastIKUpdateTime = Time.time;
            }
        }

        /// <summary>
        /// Simplified IK solver for real-time interaction
        /// More responsive but less accurate than full CCD
        /// </summary>
        void SimplifiedIK(Vector3 target, int iterations)
        {
            if (fkRobot.jointChain == null || fkRobot.jointChain.Count == 0)
                return;

            for (int iter = 0; iter < iterations; iter++)
            {
                Vector3 endEffectorPos = ikRobot.GetEndEffectorPosition();
                float distance = Vector3.Distance(endEffectorPos, target);

                // Stop if close enough
                if (distance < ikRobot.positionTolerance)
                    break;

                // Only adjust last 3 joints for speed
                int startJoint = Mathf.Max(0, fkRobot.jointChain.Count - 3);

                for (int i = fkRobot.jointChain.Count - 1; i >= startJoint; i--)
                {
                    ArticulationBody joint = fkRobot.jointChain[i];

                    if (joint.jointType == ArticulationJointType.FixedJoint)
                        continue;

                    Vector3 toEnd = endEffectorPos - joint.transform.position;
                    Vector3 toTarget = target - joint.transform.position;

                    // Calculate angle between vectors
                    float angle = Vector3.SignedAngle(toEnd, toTarget, Vector3.up);

                    // Apply small rotation (scaled by ikStepSize)
                    angle *= ikRobot.ikStepSize;
                    angle = Mathf.Clamp(angle, -10f, 10f); // Limit for stability

                    // Update joint
                    ArticulationDrive drive = joint.xDrive;
                    drive.target += angle;

                    // Clamp to limits
                    if (joint.twistLock == ArticulationDofLock.LimitedMotion)
                    {
                        drive.target = Mathf.Clamp(drive.target, drive.lowerLimit, drive.upperLimit);
                    }

                    joint.xDrive = drive;

                    // Update end effector position for next iteration
                    endEffectorPos = ikRobot.GetEndEffectorPosition();
                }
            }
        }

        void UpdateVisuals()
        {
            if (targetGizmo != null)
            {
                targetGizmo.transform.position = ikTarget;
                targetGizmo.SetActive(showTarget);

                if (targetMaterial != null)
                {
                    targetMaterial.color = isDragging ? draggingColor : targetColor;
                }
            }
        }

        void OnDrawGizmos()
        {
            if (!showTarget || ikRobot == null) return;

            // Draw target position
            Gizmos.color = isDragging ? draggingColor : targetColor;
            Gizmos.DrawWireSphere(ikTarget, dragHandleSize);

            // Draw line from end effector to target
            if (showReachLines)
            {
                Vector3 endEffectorPos = ikRobot.GetEndEffectorPosition();
                Gizmos.color = Color.cyan;
                Gizmos.DrawLine(endEffectorPos, ikTarget);

                // Draw distance text
                float distance = Vector3.Distance(endEffectorPos, ikTarget);
                if (distance > ikRobot.positionTolerance)
                {
                    Gizmos.color = Color.red;
                }
                else
                {
                    Gizmos.color = Color.green;
                }
                Gizmos.DrawWireSphere(endEffectorPos, 0.01f);
            }
        }

        void OnDestroy()
        {
            if (targetGizmo != null)
            {
                Destroy(targetGizmo);
            }
        }

        // Public API

        /// <summary>
        /// Set IK target position programmatically
        /// </summary>
        public void SetTarget(Vector3 position)
        {
            ikTarget = position;
        }

        /// <summary>
        /// Get current IK target position
        /// </summary>
        public Vector3 GetTarget()
        {
            return ikTarget;
        }

        /// <summary>
        /// Check if currently dragging
        /// </summary>
        public bool IsDragging()
        {
            return isDragging;
        }

        /// <summary>
        /// Reset target to current end effector position
        /// </summary>
        public void ResetTarget()
        {
            if (ikRobot != null)
            {
                ikTarget = ikRobot.GetEndEffectorPosition();
            }
        }

        // Editor help
        void OnGUI()
        {
            if (showDebug)
            {
                GUIStyle style = new GUIStyle();
                style.fontSize = 14;
                style.normal.textColor = Color.white;
                style.padding = new RectOffset(10, 10, 10, 10);

                string info = "=== Interactive IK Controller ===\n";
                info += $"Dragging: {(enableDragging ? "Enabled" : "Disabled")} (SPACE to toggle)\n";
                info += $"Currently dragging: {isDragging}\n";
                info += $"IK Target: {ikTarget.ToString("F3")}\n";
                info += $"End Effector: {(ikRobot != null ? ikRobot.GetEndEffectorPosition().ToString("F3") : "N/A")}\n";

                if (ikRobot != null)
                {
                    float distance = Vector3.Distance(ikRobot.GetEndEffectorPosition(), ikTarget);
                    info += $"Distance: {distance:F4}m\n";
                }

                info += "\nControls:\n";
                info += "- Click & Drag: Move IK target\n";
                info += "- R: Reset target to current position\n";
                info += "- SPACE: Toggle dragging on/off";

                GUI.Label(new Rect(10, 10, 400, 300), info, style);
            }
        }
    }
}
