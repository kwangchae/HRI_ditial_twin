// GripperAttach.cs
using UnityEngine;
using Unity.Robotics.ROSTCPConnector;
using RosMessageTypes.Std;
using System.Collections.Generic;

public class GripperAttach : MonoBehaviour
{
    [Header("ROS")]
    public string gripperCmdTopic = "/gripper_controller/command"; // Float64 (0=open, 1=close)

    [Header("Refs")]
    public Transform leftFinger;
    public Transform rightFinger;
    public Transform graspPivot;  // 집을 때 붙일 기준(툴 팁)

    [Header("Config")]
    public string grabbableTag = "Grabbable";
    public float maxGrabDistance = 0.03f; // 손가락 사이에 들어오면 집는 간격

    bool closed = false;
    Rigidbody heldBody;
    Transform originalParent;
    bool originalKinematic;
    readonly List<Collider> candidates = new();

    void Start()
    {
        ROSConnection.GetOrCreateInstance()
            .Subscribe<Float64Msg>(gripperCmdTopic, OnGrip);
    }

    void OnGrip(Float64Msg msg)
    {
        bool wantClose = msg.data >= 0.5;
        if (wantClose == closed) return;
        closed = wantClose;

        if (closed) TryGrab();
        else Release();
    }

    void TryGrab()
    {
        // 손가락 사이 박스 캐스트로 후보 검색
        Vector3 p1 = leftFinger.position;
        Vector3 p2 = rightFinger.position;
        Vector3 center = (p1 + p2) * 0.5f;
        Vector3 halfExt = new Vector3(maxGrabDistance, maxGrabDistance, maxGrabDistance);
        Collider[] hits = Physics.OverlapBox(center, halfExt);

        Collider best = null; float bestDist = float.MaxValue;
        foreach (var h in hits)
        {
            if (!h || !h.attachedRigidbody) continue;
            if (!h.CompareTag(grabbableTag)) continue;
            float d = Vector3.Distance(h.ClosestPoint(center), center);
            if (d < bestDist) { bestDist = d; best = h; }
        }

        if (!best) return;
        heldBody = best.attachedRigidbody;
        originalParent = heldBody.transform.parent;
        originalKinematic = heldBody.isKinematic;

        // 물리 폭발 방지: 잡는 동안은 키네마틱 + 부모를 그리퍼 쪽으로
        heldBody.isKinematic = true;
        heldBody.transform.SetParent(graspPivot ? graspPivot : transform, true);

        Debug.Log($"[GripperAttach] Grab {heldBody.name}");
    }

    void Release()
    {
        if (!heldBody) return;

        heldBody.transform.SetParent(originalParent, true);
        heldBody.isKinematic = originalKinematic;
        Debug.Log($"[GripperAttach] Release {heldBody.name}");
        heldBody = null;
    }

    void OnDrawGizmosSelected()
    {
        if (!leftFinger || !rightFinger) return;
        Vector3 center = (leftFinger.position + rightFinger.position) * 0.5f;
        Gizmos.color = Color.yellow;
        Gizmos.DrawWireCube(center, Vector3.one * (maxGrabDistance * 2f));
    }
}