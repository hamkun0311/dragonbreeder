using UnityEngine;
using UnityEngine.UI;

namespace DragonBreeder.UI
{
    [CreateAssetMenu(menuName = "Dragon Breeder/Loading Screen Settings", fileName = "LoadingScreenSettings")]
    public sealed class LoadingScreenSettings : ScriptableObject
    {
        public const string ResourcePath = "UI/LoadingScreenSettings";

        [Header("Startup / Scene Loading")]
        [Tooltip("Full-screen background image. Set to None to use the background color.")]
        public Sprite startupBackgroundImage;
        public Color startupBackgroundColor = new Color(.035f, .045f, .085f, 1f);

        [Header("Character Loadout Save")]
        [Tooltip("Full-screen background image behind the walking dragon. Set to None to use the background color.")]
        public Sprite loadoutBackgroundImage;
        public Color loadoutBackgroundColor = new Color(.025f, .035f, .075f, .5f);

        public static void ApplyStartupBackground(Image background)
        {
            var settings = Resources.Load<LoadingScreenSettings>(ResourcePath);
            Apply(background, settings != null ? settings.startupBackgroundImage : null,
                settings != null ? settings.startupBackgroundColor : new Color(.035f, .045f, .085f, 1f));
        }

        public static void ApplyLoadoutBackground(Image background)
        {
            var settings = Resources.Load<LoadingScreenSettings>(ResourcePath);
            Apply(background, settings != null ? settings.loadoutBackgroundImage : null,
                settings != null ? settings.loadoutBackgroundColor : new Color(.025f, .035f, .075f, .5f));
        }

        private static void Apply(Image background, Sprite sprite, Color fallbackColor)
        {
            if (background == null) return;
            background.sprite = sprite;
            background.type = Image.Type.Simple;
            background.preserveAspect = false;
            background.color = sprite != null ? new Color(1f, 1f, 1f, fallbackColor.a) : fallbackColor;
            // Background changes must not allow input to pass through the loading cover.
            background.raycastTarget = true;
        }
    }
}
