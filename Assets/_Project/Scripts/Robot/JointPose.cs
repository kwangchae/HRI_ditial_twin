using UnityEngine;
using System;
using System.Collections.Generic;

namespace MyProject.RobotControl
{
    /// <summary>
    /// 사전 정의된 관절 포즈 (Predefined joint configuration)
    /// IK 없이 직접 관절 각도를 지정하여 안정적인 동작 구현
    /// </summary>
    [System.Serializable]
    public class JointPose
    {
        [Tooltip("Name of this pose")]
        public string poseName = "Untitled Pose";

        [Tooltip("Joint angles in degrees (for revolute) or meters (for prismatic)")]
        public List<float> jointValues = new List<float>();

        public JointPose()
        {
            poseName = "New Pose";
            jointValues = new List<float>();
        }

        public JointPose(string name, List<float> values)
        {
            poseName = name;
            jointValues = new List<float>(values);
        }

        public JointPose(string name, params float[] values)
        {
            poseName = name;
            jointValues = new List<float>(values);
        }

        /// <summary>
        /// Create a copy of this pose
        /// </summary>
        public JointPose Clone()
        {
            return new JointPose(poseName, jointValues);
        }

        /// <summary>
        /// Check if this pose is valid (has joint values)
        /// </summary>
        public bool IsValid()
        {
            return jointValues != null && jointValues.Count > 0;
        }

        /// <summary>
        /// Get joint value at index
        /// </summary>
        public float GetJointValue(int index)
        {
            if (index < 0 || index >= jointValues.Count)
            {
                Debug.LogWarning($"[JointPose] Index {index} out of range for pose '{poseName}'");
                return 0f;
            }
            return jointValues[index];
        }

        /// <summary>
        /// Set joint value at index
        /// </summary>
        public void SetJointValue(int index, float value)
        {
            if (index < 0)
            {
                Debug.LogWarning($"[JointPose] Invalid index {index}");
                return;
            }

            // Expand list if needed
            while (jointValues.Count <= index)
            {
                jointValues.Add(0f);
            }

            jointValues[index] = value;
        }

        public override string ToString()
        {
            if (jointValues == null || jointValues.Count == 0)
                return $"{poseName}: (empty)";

            string values = string.Join(", ", jointValues.ConvertAll(v => v.ToString("F2")));
            return $"{poseName}: [{values}]";
        }
    }

    /// <summary>
    /// Collection of predefined poses for pick-and-place operations
    /// </summary>
    [System.Serializable]
    public class PickAndPlacePoses
    {
        [Header("Predefined Poses")]
        [Tooltip("Home/Rest position")]
        public JointPose homePose = new JointPose("Home");

        [Tooltip("Pre-grasp position (above object)")]
        public JointPose preGraspPose = new JointPose("PreGrasp");

        [Tooltip("Grasp position (at object)")]
        public JointPose graspPose = new JointPose("Grasp");

        [Tooltip("Lift position (after picking)")]
        public JointPose liftPose = new JointPose("Lift");

        [Tooltip("Pre-place position (above place location)")]
        public JointPose prePlacePose = new JointPose("PrePlace");

        [Tooltip("Place position (at place location)")]
        public JointPose placePose = new JointPose("Place");

        [Tooltip("Retreat position (after placing)")]
        public JointPose retreatPose = new JointPose("Retreat");

        /// <summary>
        /// Initialize with default values (all zeros)
        /// </summary>
        public void InitializeWithJointCount(int jointCount)
        {
            InitializePose(homePose, jointCount);
            InitializePose(preGraspPose, jointCount);
            InitializePose(graspPose, jointCount);
            InitializePose(liftPose, jointCount);
            InitializePose(prePlacePose, jointCount);
            InitializePose(placePose, jointCount);
            InitializePose(retreatPose, jointCount);
        }

        private void InitializePose(JointPose pose, int jointCount)
        {
            if (pose.jointValues == null)
                pose.jointValues = new List<float>();

            while (pose.jointValues.Count < jointCount)
            {
                pose.jointValues.Add(0f);
            }
        }

        /// <summary>
        /// Check if all poses are properly configured
        /// </summary>
        public bool AreAllPosesValid()
        {
            return homePose.IsValid() &&
                   preGraspPose.IsValid() &&
                   graspPose.IsValid() &&
                   liftPose.IsValid() &&
                   prePlacePose.IsValid() &&
                   placePose.IsValid() &&
                   retreatPose.IsValid();
        }

        /// <summary>
        /// Get a pose by name
        /// </summary>
        public JointPose GetPoseByName(string name)
        {
            switch (name.ToLower())
            {
                case "home": return homePose;
                case "pregrasp": return preGraspPose;
                case "grasp": return graspPose;
                case "lift": return liftPose;
                case "preplace": return prePlacePose;
                case "place": return placePose;
                case "retreat": return retreatPose;
                default:
                    Debug.LogWarning($"[PickAndPlacePoses] Unknown pose name: {name}");
                    return null;
            }
        }
    }
}
