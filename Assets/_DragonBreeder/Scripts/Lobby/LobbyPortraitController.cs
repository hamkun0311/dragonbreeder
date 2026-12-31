using System.Collections;
using UnityEngine;
using UnityEngine.UI;

namespace DragonBreeder.Lobby
{
    [RequireComponent(typeof(Image))]
    public sealed class LobbyPortraitController : MonoBehaviour
    {
        [SerializeField] private Sprite warriorPortrait;
        [SerializeField] private Sprite archerPortrait;
        [SerializeField] private Sprite magePortrait;
        [SerializeField] private Sprite priestPortrait;

        private void OnEnable()
        {
            if (!TitleSelectionObserver.TryGetSelectedIndex(out int selectedIndex))
                return;

            SetClassIndex(selectedIndex);
        }

        public void SetClassIndex(int selectedIndex)
        {
            Sprite portrait = selectedIndex switch
            {
                0 => warriorPortrait,
                1 => archerPortrait,
                2 => magePortrait,
                3 => priestPortrait,
                _ => null
            };

            if (portrait != null)
                GetComponent<Image>().sprite = portrait;
        }
    }

    // The owner lives on the lobby canvas, so closing a menu does not pause the reaction.
    internal sealed class NpcOutcomePortrait
    {
        private const float ReactionDuration = 5f;
        private Coroutine pendingReset;
        private Image portrait;
        private Sprite reactionSprite, defaultSprite;

        public void Show(MonoBehaviour owner, Image image, Sprite standard, Sprite outcome)
        {
            Clear(owner);
            if (image == null || outcome == null || !owner.isActiveAndEnabled) return;
            portrait = image;
            reactionSprite = outcome;
            defaultSprite = standard != null ? standard : image.sprite;
            image.sprite = outcome;
            pendingReset = owner.StartCoroutine(RestoreAfterDelay());
        }

        public void Clear(MonoBehaviour owner)
        {
            if (pendingReset != null) owner.StopCoroutine(pendingReset);
            Restore();
        }

        private IEnumerator RestoreAfterDelay()
        {
            yield return new WaitForSecondsRealtime(ReactionDuration);
            Restore();
        }

        private void Restore()
        {
            if (portrait != null && portrait.sprite == reactionSprite)
                portrait.sprite = defaultSprite;
            pendingReset = null;
            portrait = null;
            reactionSprite = defaultSprite = null;
        }
    }

}
