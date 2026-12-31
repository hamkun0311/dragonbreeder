using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace DragonBreeder.Lobby
{
    // Saved under CharacterScreen; temporarily presented on the root Canvas
    // while that screen is closed, then returned to its authored hierarchy.
    public sealed class CharacterLoadoutLoadingOverlay : MonoBehaviour
    {
        private static readonly string[] DragonTypes =
            { "dark", "earth", "fire", "fog", "gold", "ice", "silver", "thunder", "time", "water", "wind" };

        [SerializeField] private Animator dragonAnimator;
        private AnimatorOverrideController animationOverride;
        private bool showing;
        private Transform authoredParent;
        private int authoredSibling;
        private Vector2 authoredAnchorMin, authoredAnchorMax, authoredPivot, authoredSize;
        private Vector3 authoredPosition, authoredScale;
        private Quaternion authoredRotation;
        private bool presentedAtRoot;
        private Canvas presentationCanvas;
        private bool authoredOverrideSorting, sortingOverridden;

        public static CharacterLoadoutLoadingOverlay Create(Canvas rootCanvas)
        {
            if (Application.isPlaying) return MenuUiRegistry.For(rootCanvas, MenuUiKey.Character)?.loading;
#if UNITY_EDITOR
            if (rootCanvas == null) return null;
            var root = new GameObject("CharacterLoadoutLoading", typeof(RectTransform), typeof(Canvas),
                typeof(GraphicRaycaster), typeof(Image));
            root.SetActive(false);
            root.transform.SetParent(rootCanvas.transform, false);
            var rect = (RectTransform)root.transform;
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;

            var canvas = root.GetComponent<Canvas>();
            canvas.overrideSorting = true;
            canvas.sortingOrder = short.MaxValue;
            var background = root.GetComponent<Image>();
            DragonBreeder.UI.LoadingScreenSettings.ApplyLoadoutBackground(background);

            var dragon = new GameObject("ChildDragon", typeof(RectTransform), typeof(Image), typeof(Animator));
            dragon.transform.SetParent(root.transform, false);
            var dragonRect = (RectTransform)dragon.transform;
            dragonRect.anchorMin = dragonRect.anchorMax = new Vector2(0.5f, 0.5f);
            dragonRect.sizeDelta = new Vector2(320f, 320f);
            dragonRect.anchoredPosition = new Vector2(0f, 90f);
            var dragonImage = dragon.GetComponent<Image>();
            dragonImage.preserveAspect = true;
            dragonImage.raycastTarget = false;

            var textObject = new GameObject("LoadingText", typeof(RectTransform), typeof(TextMeshProUGUI));
            textObject.transform.SetParent(root.transform, false);
            var textRect = (RectTransform)textObject.transform;
            textRect.anchorMin = textRect.anchorMax = new Vector2(0.5f, 0.5f);
            textRect.sizeDelta = new Vector2(500f, 75f);
            textRect.anchoredPosition = new Vector2(0f, -140f);
            var label = textObject.GetComponent<TextMeshProUGUI>();
            label.text = "Loading...";
            label.font = TMP_Settings.defaultFontAsset;
            label.alignment = TextAlignmentOptions.Center;
            label.fontSize = 46f;
            label.color = Color.white;
            label.raycastTarget = false;

            var overlay = root.AddComponent<CharacterLoadoutLoadingOverlay>();
            overlay.dragonAnimator = dragon.GetComponent<Animator>();
            return overlay;
#else
            return null;
#endif
        }

        public void Show()
        {
            // One presentation survives failed attempts until its owner completes.
            if (gameObject.activeInHierarchy && showing) return;
            PresentAtRoot();
            presentationCanvas = GetComponent<Canvas>();
            if (presentationCanvas != null && !sortingOverridden) {
                authoredOverrideSorting = presentationCanvas.overrideSorting;
                sortingOverridden = true;
                presentationCanvas.overrideSorting = true;
            }
            gameObject.SetActive(true);
            showing = true;
            transform.SetAsLastSibling();
            PlayRandomChildWalk();
        }

        private void PresentAtRoot()
        {
            if (!presentedAtRoot) {
                var canvas = transform.parent != null ? transform.parent.GetComponentInParent<Canvas>(true)?.rootCanvas : null;
                if (canvas != null && transform.parent != canvas.transform) {
                    var rect = (RectTransform)transform;
                    authoredParent = transform.parent; authoredSibling = transform.GetSiblingIndex();
                    authoredAnchorMin = rect.anchorMin; authoredAnchorMax = rect.anchorMax;
                    authoredPivot = rect.pivot; authoredSize = rect.sizeDelta;
                    authoredPosition = rect.anchoredPosition3D;
                    authoredScale = rect.localScale; authoredRotation = rect.localRotation;
                    presentedAtRoot = true;
                    transform.SetParent(canvas.transform, true);
                }
            }
        }

        public void Hide()
        {
            showing = false;
            gameObject.SetActive(false);
            RestoreAuthoredParent();
            RestoreSorting();
        }

        private void OnDisable()
        {
            showing = false;
            // SetParent is forbidden while Unity is propagating activation changes.
            // Hide restores synchronously after SetActive returns; external disables
            // are restored on the persistent service's next frame instead.
            var service = DragonBreeder.Backend.DragonBreederPlayerDataService.Instance;
            if (Application.isPlaying && presentedAtRoot && service != null && service.isActiveAndEnabled)
                service.StartCoroutine(RestoreAfterDisable());
        }

        private IEnumerator RestoreAfterDisable()
        {
            yield return null;
            if (this != null && !gameObject.activeInHierarchy) { RestoreAuthoredParent(); RestoreSorting(); }
        }

        private void RestoreSorting()
        {
            if (!sortingOverridden) return;
            if (presentationCanvas != null) presentationCanvas.overrideSorting = authoredOverrideSorting;
            sortingOverridden = false;
        }

        private void RestoreAuthoredParent()
        {
            if (!presentedAtRoot) return;
            presentedAtRoot = false;
            if (authoredParent == null) return;
            var rect = (RectTransform)transform;
            rect.SetParent(authoredParent, false);
            rect.anchorMin = authoredAnchorMin; rect.anchorMax = authoredAnchorMax;
            rect.pivot = authoredPivot; rect.sizeDelta = authoredSize;
            rect.anchoredPosition3D = authoredPosition;
            rect.localScale = authoredScale; rect.localRotation = authoredRotation;
            rect.SetSiblingIndex(authoredSibling);
        }

        private void PlayRandomChildWalk()
        {
            if (dragonAnimator == null) return;
            var clips = new List<AnimationClip>();
            foreach (string type in DragonTypes)
            {
                AnimationClip clip = Resources.Load<AnimationClip>(
                    "LobbyAnimations/Dragons/child/" + type + "/move");
                if (clip != null) clips.Add(clip);
            }
            RuntimeAnimatorController baseController = Resources.Load<RuntimeAnimatorController>(
                "LobbyAnimations/LobbyIdle");
            AnimationClip placeholder = Resources.Load<AnimationClip>("LobbyAnimations/Placeholder");
            if (clips.Count == 0 || baseController == null || placeholder == null)
            {
                Debug.LogError("Child dragon walking animation is missing.", this);
                return;
            }
            if (animationOverride == null) animationOverride = new AnimatorOverrideController(baseController);
            animationOverride[placeholder.name] = clips[Random.Range(0, clips.Count)];
            dragonAnimator.runtimeAnimatorController = animationOverride;
            dragonAnimator.Rebind();
            dragonAnimator.Play("Idle", 0, 0f);
            dragonAnimator.Update(0f);
        }

        private void OnDestroy()
        {
            if (animationOverride != null) Destroy(animationOverride);
        }
    }
}
