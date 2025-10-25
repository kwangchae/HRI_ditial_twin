using UnityEngine;

namespace MyProject.RobotControl
{
    public static class MaterialExtensions
    {
        public static void SetMaterialColor(Material material, Color color)
        {
            if (material == null) return;

            if (material.HasProperty("_BaseColor"))
            {
                material.SetColor("_BaseColor", color);
            }
            else if (material.HasProperty("_Color"))
            {
                material.SetColor("_Color", color);
            }
            else if (material.HasProperty("_TintColor"))
            {
                material.SetColor("_TintColor", color);
            }
        }

        public static Color GetMaterialColor(Renderer renderer)
        {
            if (renderer == null) return Color.white;
            var material = renderer.material;
            if (material == null) return Color.white;

            if (material.HasProperty("_BaseColor"))
            {
                return material.GetColor("_BaseColor");
            }
            else if (material.HasProperty("_Color"))
            {
                return material.GetColor("_Color");
            }
            else if (material.HasProperty("_TintColor"))
            {
                return material.GetColor("_TintColor");
            }

            return Color.white;
        }
    }
}

