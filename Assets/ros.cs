using UnityEngine;
using Unity.Robotics.ROSTCPConnector;
using RosMessageTypes.Sensor; // JointStateMsg
using Unity.Robotics.UrdfImporter.Control;  // ← 이 줄 추가!

public class ros : MonoBehaviour
{
    public string topic = "/joint_states";
    float lastPrint;
    public Controller ctrl;
    // 배열로 보관할 수 있도록 필드 추가
    public float[] jointPositions;

    void Start()
    {
        var conn = ROSConnection.instance;
        if (!conn.HasConnectionThread)
            conn.Connect(conn.RosIPAddress, conn.RosPort);

        conn.Subscribe<JointStateMsg>(topic, OnJS);
        Debug.Log($"[Unity] Subscribed: {topic}");

        ctrl = FindObjectOfType<Controller>();
    }

    void OnJS(JointStateMsg msg)
    {
        // 값 갱신
        int n = Mathf.Min(msg.name.Length, msg.position.Length);
        jointPositions = new float[n];
        for (int i = 0; i < n; i++)
            jointPositions[i] = (float)msg.position[i];

        ctrl.MoveToTargets(jointPositions);

        // 너무 자주 찍히면 부담되니 0.2s마다 출력
        if (Time.realtimeSinceStartup - lastPrint < 0.2f) return;
        lastPrint = Time.realtimeSinceStartup;

        // 디버그 출력
        System.Text.StringBuilder sb = new();
        for (int i = 0; i < n; i++)
        {
            sb.Append(msg.name[i]).Append(":").Append(jointPositions[i].ToString("F3"));
            if (i < n - 1) sb.Append("  ");
        }
        Debug.Log($"[Unity] /joint_states  {sb}");
    }
}
