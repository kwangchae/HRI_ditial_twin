// SceneObjectPosePublisher.cs
using UnityEngine;
using Unity.Robotics.ROSTCPConnector;
using Unity.Robotics.ROSTCPConnector.ROSGeometry;
using RosMessageTypes.Geometry;

public class SceneObjectPosePublisher : MonoBehaviour
{
    [Header("Refs")]
    public Transform robotBase;      // base_link에 해당하는 유니티 Transform
    public Transform targetObject;   // 집고 싶은 유니티 객체(콜라이더/리짓바디 포함 권장)

    [Header("ROS")]
    public string topic = "/unity/target_pose"; // PoseStamped
    public float publishHz = 10f;

    ROSConnection ros;
    float timer;

    void Start()
    {
        ros = ROSConnection.GetOrCreateInstance();
        ros.RegisterPublisher<PoseStampedMsg>(topic);
    }

    void Update()
    {
        timer += Time.deltaTime;
        if (timer < 1f / Mathf.Max(1f, publishHz)) return;
        timer = 0f;

        if (!robotBase || !targetObject) return;

        // base_link 기준 상대 포즈 계산
        Vector3 relPos = robotBase.InverseTransformPoint(targetObject.position);
        Quaternion relRot = Quaternion.Inverse(robotBase.rotation) * targetObject.rotation;

        // Unity(좌수) → ROS(우수, FLU) 변환
        var posRos = relPos.To<FLU>();
        var rotRos = relRot.To<FLU>();

        var pose = new PoseMsg(
            new PointMsg(posRos.x, posRos.y, posRos.z),
            new QuaternionMsg(rotRos.x, rotRos.y, rotRos.z, rotRos.w)
        );
        var ps = new PoseStampedMsg
        {
            header = new RosMessageTypes.Std.HeaderMsg { frame_id = "base_link" },
            pose = pose
        };

        ros.Publish(topic, ps);
    }
}