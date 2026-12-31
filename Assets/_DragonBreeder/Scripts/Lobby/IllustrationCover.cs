using UnityEngine;
using UnityEngine.Sprites;
using UnityEngine.UI;

namespace DragonBreeder.Lobby
{
    // Crop the texture, keeping the authored full-screen Image rectangle editable.
    [DisallowMultipleComponent, RequireComponent(typeof(Image))]
    public sealed class IllustrationCover : BaseMeshEffect
    {
        public override void ModifyMesh(VertexHelper vertices)
        {
            if (!IsActive() || vertices.currentVertCount == 0) return;
            var image = (Image)graphic;
            var sprite = image.overrideSprite;
            var rect = image.rectTransform.rect;
            if (sprite == null || rect.width <= 0 || rect.height <= 0) return;

            float artAspect = sprite.rect.width / sprite.rect.height;
            float screenAspect = rect.width / rect.height;
            Vector4 uv = DataUtility.GetOuterUV(sprite);
            var center = new Vector2((uv.x + uv.z) * .5f, (uv.y + uv.w) * .5f);
            var scale = screenAspect < artAspect
                ? new Vector2(screenAspect / artAspect, 1)
                : new Vector2(1, artAspect / screenAspect);
            var vertex = new UIVertex();
            for (int i = 0; i < vertices.currentVertCount; i++)
            {
                vertices.PopulateUIVertex(ref vertex, i);
                vertex.uv0.x = center.x + (vertex.uv0.x - center.x) * scale.x;
                vertex.uv0.y = center.y + (vertex.uv0.y - center.y) * scale.y;
                vertices.SetUIVertex(vertex, i);
            }
        }
    }
}
