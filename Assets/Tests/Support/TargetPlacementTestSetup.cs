using System.Reflection;
using UnityEngine;
using UnityEngine.SceneManagement;
using Unity.Robotics.PickAndPlace;

namespace Tests.Support
{
    public static class TargetPlacementTestSetup
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void AfterSceneLoad()
        {
            var scene = SceneManager.GetActiveScene();
            if (scene.name != "TargetPlacementTest") return;

            // Ground
            var ground = GameObject.CreatePrimitive(PrimitiveType.Cube);
            ground.name = "Ground";
            ground.transform.position = new Vector3(0f, 0f, 0f);
            ground.transform.localScale = new Vector3(50f, 1f, 50f);
            var groundCollider = ground.GetComponent<BoxCollider>();
            groundCollider.isTrigger = false;

            // Helper to create a target cube with rigidbody
            GameObject CreateTarget(string name, Vector3 position, Vector3? initialVelocity = null, float drag = 0f)
            {
                var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
                go.name = name;
                go.transform.position = position;
                var rb = go.AddComponent<Rigidbody>();
                rb.useGravity = true;
                rb.linearDamping = drag;
                if (initialVelocity.HasValue)
                {
                    // Use linearVelocity if available in this Unity version; otherwise fallback to velocity
                    var rbType = typeof(Rigidbody);
                    var linVelProp = rbType.GetProperty("linearVelocity", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
                    if (linVelProp != null && linVelProp.CanWrite)
                    {
                        linVelProp.SetValue(rb, initialVelocity.Value, null);
                    }
                    else
                    {
                        rb.linearVelocity = initialVelocity.Value;
                    }
                }
                return go;
            }

            // Helper to create a TargetPlacement area (trigger cube) and assign target via reflection
            TargetPlacement CreateArea(string name, Vector3 center, Vector3 size, GameObject target)
            {
                var area = GameObject.CreatePrimitive(PrimitiveType.Cube);
                area.name = name;
                area.transform.position = center;
                var collider = area.GetComponent<BoxCollider>();
                collider.isTrigger = true;
                collider.size = size;
                var tp = area.AddComponent<TargetPlacement>();
                // Assign private serialized field m_Target via reflection
                var f = typeof(TargetPlacement).GetField("m_Target", BindingFlags.Instance | BindingFlags.NonPublic);
                if (f != null) f.SetValue(tp, target);
                return tp;
            }

            // Create targets
            var targetPlaced = CreateTarget("Target_Placed", new Vector3(0f, 0.5f, 0f));
            var targetOutside = CreateTarget("Target_Outside", new Vector3(0f, 0.5f, 0f));
            var targetFloating = CreateTarget("Target_Floating", new Vector3(-3f, 0.5f, 0f), new Vector3(0.3f, 0f, 0f), drag: 0f);
            var targetStateChange = CreateTarget("Target_StateChange", new Vector3(6f, 2f, 0f), null, drag: 5f);

            // Create areas
            // Placed: contains target at rest
            CreateArea("TargetPlacementPlaced", new Vector3(0f, 0.5f, 0f), new Vector3(1f, 1f, 1f), targetPlaced);

            // Outside: does not contain target
            CreateArea("TargetPlacementOutside", new Vector3(3f, 0.5f, 0f), new Vector3(1f, 1f, 1f), targetOutside);

            // Floating: contains target which is moving
            CreateArea("TargetPlacementFloating", new Vector3(-3f, 0.5f, 0f), new Vector3(1f, 1f, 1f), targetFloating);

            // StateChange: target starts above, falls into trigger, then settles
            CreateArea("TargetPlacementStateChange", new Vector3(6f, 0.5f, 0f), new Vector3(1f, 1f, 1f), targetStateChange);
        }
    }
}

