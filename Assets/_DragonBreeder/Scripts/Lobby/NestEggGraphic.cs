using UnityEngine;
using UnityEngine.UI;

namespace DragonBreeder.Lobby
{
    // Small UI-native egg icon; no texture import or shared atlas changes.
    public sealed class NestEggGraphic : MaskableGraphic
    {
        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            Rect rect = GetPixelAdjustedRect();
            Vector2 center = rect.center;
            float width = Mathf.Min(rect.width, rect.height * 0.72f);
            float height = Mathf.Min(rect.height, rect.width / 0.72f);
            const int segments = 24;
            mesh.AddVert(center, color, Vector2.zero);
            for (int i = 0; i < segments; i++)
            {
                float angle = Mathf.PI * 2 * i / segments;
                float y = Mathf.Sin(angle);
                Vector2 p = center + new Vector2(Mathf.Cos(angle) * width * 0.5f * (1 - 0.2f * y), y * height * 0.5f);
                Color shade = color * (0.65f + 0.35f * (1 - Mathf.Cos(angle)) * 0.5f);
                shade.a = color.a;
                mesh.AddVert(p, shade, Vector2.zero);
            }
            for (int i = 0; i < segments; i++) mesh.AddTriangle(0, i + 1, (i + 1) % segments + 1);
            Diamond(mesh, center + new Vector2(-width * 0.12f, height * 0.18f), width * 0.2f, height * 0.14f);
            Diamond(mesh, center + new Vector2(width * 0.2f, -height * 0.15f), width * 0.17f, height * 0.13f);
        }

        private void Diamond(VertexHelper mesh, Vector2 center, float x, float y)
        {
            int start = mesh.currentVertCount;
            Color highlight = Color.Lerp(color, Color.white, 0.82f);
            mesh.AddVert(center + new Vector2(0, y), highlight, Vector2.zero);
            mesh.AddVert(center + new Vector2(x, 0), highlight, Vector2.zero);
            mesh.AddVert(center + new Vector2(0, -y), highlight, Vector2.zero);
            mesh.AddVert(center + new Vector2(-x, 0), highlight, Vector2.zero);
            mesh.AddTriangle(start, start + 1, start + 2);
            mesh.AddTriangle(start, start + 2, start + 3);
        }
    }
}
