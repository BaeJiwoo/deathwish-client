using UnityEngine;
using UnityEngine.UI;

namespace DeathWish.Client
{
    [RequireComponent(typeof(CanvasRenderer))]
    internal sealed class MenuSurface : MaskableGraphic
    {
        internal Color LeftColor = Color.white;
        internal Color RightColor = Color.white;
        internal float Slant;

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            Rect rect = GetPixelAdjustedRect();
            float cut = Mathf.Min(Slant, rect.width * 0.25f);
            mesh.AddVert(new Vector3(rect.xMin, rect.yMin), LeftColor, Vector2.zero);
            mesh.AddVert(new Vector3(rect.xMin + cut, rect.yMax), LeftColor, Vector2.up);
            mesh.AddVert(new Vector3(rect.xMax, rect.yMax), RightColor, Vector2.one);
            mesh.AddVert(new Vector3(rect.xMax - cut, rect.yMin), RightColor, Vector2.right);
            mesh.AddTriangle(0, 1, 2);
            mesh.AddTriangle(2, 3, 0);
        }
    }
}
