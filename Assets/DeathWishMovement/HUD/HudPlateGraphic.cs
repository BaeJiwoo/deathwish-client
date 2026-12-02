using UnityEngine;
using UnityEngine.UI;

namespace DeathWish.Client
{
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class HudPlateGraphic : MaskableGraphic
    {
        [SerializeField] private Color _accent = new Color32(255, 174, 70, 255);

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            Rect rect = GetPixelAdjustedRect();
            float bevel = Mathf.Min(12f, rect.width * 0.1f, rect.height * 0.25f);
            Vector2 left = rect.min;
            Vector2 right = rect.max;

            mesh.AddVert(left, color, Vector2.zero);
            mesh.AddVert(new Vector2(left.x, right.y), color, Vector2.zero);
            mesh.AddVert(right, color, Vector2.zero);
            mesh.AddVert(new Vector2(right.x, left.y + bevel), color, Vector2.zero);
            mesh.AddVert(new Vector2(right.x - bevel, left.y), color, Vector2.zero);
            mesh.AddTriangle(0, 1, 2);
            mesh.AddTriangle(0, 2, 3);
            mesh.AddTriangle(0, 3, 4);

            float accentWidth = Mathf.Min(4f, rect.width);
            mesh.AddVert(left, _accent, Vector2.zero);
            mesh.AddVert(new Vector2(left.x, right.y), _accent, Vector2.zero);
            mesh.AddVert(new Vector2(left.x + accentWidth, right.y), _accent, Vector2.zero);
            mesh.AddVert(new Vector2(left.x + accentWidth, left.y + accentWidth), _accent, Vector2.zero);
            mesh.AddTriangle(5, 6, 7);
            mesh.AddTriangle(5, 7, 8);
        }
    }
}
