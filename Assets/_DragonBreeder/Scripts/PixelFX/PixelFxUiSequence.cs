using UnityEngine;
using UnityEngine.UI;

namespace DragonBreeder.PixelFX
{
    [RequireComponent(typeof(Image))]
    public sealed class PixelFxUiSequence : MonoBehaviour
    {
        public Sprite[] frames;
        [Range(0, 1)] public float authoringPreviewProgress = .25f;
        public void Sample(float progress)
        {
            var image = GetComponent<Image>();
            if (frames == null || frames.Length == 0) { image.enabled = false; return; }
            image.enabled = progress < 1;
            image.sprite = frames[Mathf.Clamp(Mathf.FloorToInt(progress * (frames.Length - 1)), 0, frames.Length - 1)];
        }
        void OnValidate() { if (!Application.isPlaying) Sample(authoringPreviewProgress); }
    }
}
