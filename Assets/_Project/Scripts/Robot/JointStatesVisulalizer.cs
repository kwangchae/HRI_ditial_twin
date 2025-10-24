using UnityEngine;
using Unity.Robotics.ROSTCPConnector;
using RosMessageTypes.Sensor;
using Unity.Robotics.UrdfImporter;
using System.Collections.Generic;
using RosMessageTypes.Std;
using System.Diagnostics;
using System;

using Debug = UnityEngine.Debug;
using Stopwatch = System.Diagnostics.Stopwatch;

/// <summary>
/// /joint_states 구독 전용 시각화 스크립트 (모드 A)
/// - Unity는 퍼블리시 하지 않음
/// - ROS(Gazebo/ros2_control 등)가 발행하는 /joint_states를 받아 각 관절 xDrive.target에 반영
/// - 관절 이름(URDF jointName)과 JointState.names가 일치해야 함
/// </summary>
public class JointStatesVisualizer : MonoBehaviour
{
    [Header("ROS Topic")]
    public string jointStatesTopic = "/joint_states";

    [Header("Smoothing (optional)")]
    [Tooltip("부드럽게 따라가도록 각속도 제한 적용 (도/초)")]
    public bool smoothFollow = true;
    public float maxDegPerSec = 360f; // 360 = 1초에 한 바퀴

    // name -> articulation body
    Dictionary<string, ArticulationBody> bodyByName = new Dictionary<string, ArticulationBody>();
    // articulation body -> latest target (deg)
    Dictionary<ArticulationBody, float> latestTargetDeg = new Dictionary<ArticulationBody, float>();
    HashSet<string> warnedMissingNames = new HashSet<string>();

    void Awake()
    {
        bodyByName.Clear();
        foreach (var urdfJoint in GetComponentsInChildren<UrdfJoint>(true))
        {
            if (urdfJoint.JointType == UrdfJoint.JointTypes.Fixed) continue;
            var ab = urdfJoint.GetComponent<ArticulationBody>();
            if (ab == null) continue;

            // 중복 이름 방지
            if (!bodyByName.ContainsKey(urdfJoint.jointName))
                bodyByName.Add(urdfJoint.jointName, ab);
            else
                Debug.LogWarning($"[JointStatesVisualizer] Duplicate joint name in Unity: {urdfJoint.jointName}. Using the first one.");
        }

        Debug.Log($"[JointStatesVisualizer] Discovered {bodyByName.Count} movable joints in scene.");
    }

    void Start()
    {
        ROSConnection.GetOrCreateInstance()
            .Subscribe<JointStateMsg>(jointStatesTopic, OnJointStates);
    }

    void OnJointStates(JointStateMsg msg)
    {
        if (msg.name == null || msg.position == null) return;
        int n = Mathf.Min(msg.name.Length, msg.position.Length);

        for (int i = 0; i < n; i++)
        {
            string jn = msg.name[i];
            if (!bodyByName.TryGetValue(jn, out var ab))
            {
                if (!warnedMissingNames.Contains(jn))
                {
                    Debug.LogWarning($"[JointStatesVisualizer] Joint '{jn}' not found in Unity hierarchy.");
                    warnedMissingNames.Add(jn);
                }
                continue;
            }

            // ROS는 라디안, Unity xDrive.target은 도(deg)
            float deg = (float)(msg.position[i] * Mathf.Rad2Deg);
            latestTargetDeg[ab] = deg;
        }
    }

    void FixedUpdate()
    {
        if (latestTargetDeg.Count == 0) return;

        foreach (var kv in latestTargetDeg)
        {
            var ab = kv.Key;
            //float desired = kv.Value;

            var drive = ab.xDrive;
            float current = drive.target;
            float lo = ab.xDrive.lowerLimit;
            float hi = ab.xDrive.upperLimit;
            float desired = Mathf.Clamp(latestTargetDeg[ab], lo, hi);
            if (smoothFollow)
                drive.target = Mathf.MoveTowards(current, desired, maxDegPerSec * Time.fixedDeltaTime);
            else
                drive.target = desired;

            ab.xDrive = drive;
        }
    }
}

public class GripperSubscriber : MonoBehaviour
{
    public string topic = "/gripper_controller/command";
    public ArticulationBody gripperJoint;  // 그리퍼 관절(힌지)
    public float closedDeg = 0f;           // 닫힘 각도
    public float openDeg = 30f;            // 열림 각도

    void Start()
    {
        ROSConnection.GetOrCreateInstance()
            .Subscribe<Float64Msg>(topic, OnCmd);
    }

    void OnCmd(Float64Msg msg)
    {
        float t = Mathf.Clamp01((float)msg.data);          // 0~1
        float target = Mathf.Lerp(closedDeg, openDeg, t);  // 도(deg)
        var d = gripperJoint.xDrive;
        d.target = target;
        gripperJoint.xDrive = d;
    }
}

public class JointStatesHud : MonoBehaviour
{
    public string topic = "/joint_states";
    float avgHz;
    int count; double lastTime; Stopwatch sw = new Stopwatch();
    double lastMsgStamp; double avgDelayMs;

    void Start()
    {
        sw.Start();
        ROSConnection.GetOrCreateInstance()
          .Subscribe<JointStateMsg>(topic, OnMsg);
    }

    void OnMsg(JointStateMsg msg)
    {
        double now = sw.Elapsed.TotalSeconds;
        if (lastTime > 0)
        {
            double dt = now - lastTime;
            avgHz = Mathf.Lerp(avgHz, (float)(1.0 / dt), 0.1f);
        }
        lastTime = now;

        if (msg.header != null)
        {
            double stamp = msg.header.stamp.sec + msg.header.stamp.nanosec / 1e9;
            double delay = now - stamp; // (동일 머신 기준 상대치)
            avgDelayMs = 0.9 * avgDelayMs + 0.1 * (delay * 1000.0);
        }
        count++;
    }

    void OnGUI()
    {
        GUI.Label(new Rect(10, 10, 400, 25), $"joint_states ~ {avgHz:F1} Hz, ~{avgDelayMs:F1} ms");
    }
}

public class CameraPublisher : MonoBehaviour
{
    public string topic = "/camera/image/compressed";
    public Camera cam; public int width = 640, height = 480;
    public int jpegQuality = 70;

    Texture2D tex;
    ROSConnection ros;

    void Start()
    {
        ros = ROSConnection.GetOrCreateInstance();
        tex = new Texture2D(width, height, TextureFormat.RGB24, false);
        ros.RegisterPublisher<CompressedImageMsg>(topic);
    }

    void LateUpdate()
    {
        if (!cam) return;
        var rt = new RenderTexture(width, height, 16);
        cam.targetTexture = rt;
        cam.Render();
        RenderTexture.active = rt;
        tex.ReadPixels(new Rect(0,0,width,height), 0,0);
        tex.Apply();

        byte[] jpg = ImageConversion.EncodeToJPG(tex, jpegQuality);
        var msg = new CompressedImageMsg
        {
            header = new RosMessageTypes.Std.HeaderMsg(),
            format = "jpeg",
            data = jpg
        };
        ros.Publish(topic, msg);

        cam.targetTexture = null;
        RenderTexture.active = null;
        rt.Release();
    }
}