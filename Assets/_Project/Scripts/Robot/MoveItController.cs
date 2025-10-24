using UnityEngine;
using Unity.Robotics.ROSTCPConnector;
using RosMessageTypes.Trajectory;
using System.Collections;
using System.Collections.Generic;
using Unity.Robotics.UrdfImporter;

public class MoveItController : MonoBehaviour
{
    // MoveIt이 경로를 발행하는 토픽 이름
    public string jointTrajectoryTopic = "/joint_trajectory_controller/joint_trajectory";

    // 관절 이름과 Articulation Body를 매핑하기 위한 딕셔너리
    private Dictionary<string, ArticulationBody> jointArticulationBodies;

    void Start()
    {
        jointArticulationBodies = new Dictionary<string, ArticulationBody>();

        // 로봇의 모든 Articulation Body 자식 관절을 찾아서 딕셔너리에 저장
        foreach (var joint in GetComponentsInChildren<UrdfJoint>())
        {
            if (joint.JointType != UrdfJoint.JointTypes.Fixed)
            {
                var articulationBody = joint.GetComponent<ArticulationBody>();
                if (articulationBody != null)
                {
                    jointArticulationBodies.Add(joint.jointName, articulationBody);
                }
            }
        }
        
        // 지정된 토픽을 구독하여 경로 메시지를 받음
        ROSConnection.GetOrCreateInstance().Subscribe<JointTrajectoryMsg>(jointTrajectoryTopic, OnTrajectoryReceived);
    }

    // 경로 메시지를 받았을 때 호출되는 함수
    void OnTrajectoryReceived(JointTrajectoryMsg trajectory)
    {
        Debug.Log("MoveIt 경로 메시지 수신 성공!");
        StopAllCoroutines();
        StartCoroutine(ExecuteTrajectory(trajectory));
    }

    // 경로를 시간 순서에 맞춰 순차적으로 실행하는 코루틴
    private IEnumerator ExecuteTrajectory(JointTrajectoryMsg trajectory)
    {
        for (int i = 0; i < trajectory.points.Length; i++)
        {
            var point = trajectory.points[i];
            
            for (int j = 0; j < trajectory.joint_names.Length; j++)
            {
                string jointName = trajectory.joint_names[j];
                if (jointArticulationBodies.ContainsKey(jointName))
                {
                    var joint = jointArticulationBodies[jointName];
                    var drive = joint.xDrive;
                    drive.target = (float)(point.positions[j] * Mathf.Rad2Deg);
                    joint.xDrive = drive;
                }
            }

            float timeToWait;
            double currentPointTime = point.time_from_start.sec + point.time_from_start.nanosec / 1e9;

            if (i == 0)
            {
                timeToWait = (float)currentPointTime;
            }
            else
            {
                var prevPoint = trajectory.points[i - 1];
                double prevPointTime = prevPoint.time_from_start.sec + prevPoint.time_from_start.nanosec / 1e9;
                timeToWait = (float)(currentPointTime - prevPointTime);
            }

            yield return new WaitForSeconds(timeToWait);
        }
    }
}