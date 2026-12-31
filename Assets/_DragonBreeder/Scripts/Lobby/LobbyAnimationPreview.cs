using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace DragonBreeder.Lobby
{
    public sealed class LobbyAnimationPreview : MonoBehaviour, IPointerClickHandler
    {
        private static readonly string[] Classes = { "Warrior", "Archer", "Wizard", "Priest" };
        private static readonly string[] Dragons =
        {
            "dark", "earth", "fire", "fog", "gold", "ice", "silver", "thunder", "time", "water", "wind"
        };
        private static readonly string[] Stages = { "baby", "child", "adult" };
        private static readonly float[] DragonStageScales = { 1f, 1.25f, 1.75f };
        private static readonly string[] CharacterActions = { "idle", "move" };
        private static readonly string[] AmbientDragonActions = { "idle", "move", "sleep" };
        private const float DragonEatDuration = 3f;
        private const float DragonHappyDuration = 2f;
        private const float MenuAnimationPlaybackSpeed = 1.5f;

        [SerializeField] private Image characterImage;
        [SerializeField] private Image leftDragonImage;
        [SerializeField] private Image rightDragonImage;
        [SerializeField] private Image centerDragonImage;
        [SerializeField] private Animator characterAnimator;
        [SerializeField] private Animator leftDragonAnimator;
        [SerializeField] private Animator rightDragonAnimator;
        [SerializeField] private Animator centerDragonAnimator;
        [SerializeField] private LobbyPortraitController portraitController;
        [SerializeField] private RuntimeAnimatorController baseController;
        [SerializeField] private AnimationClip placeholderClip;
        [SerializeField] private bool enableLocalControls = true;
        [SerializeField] private float dragonActionInterval = 5f;
        [SerializeField] private float dragonMoveSpeed = 110f;
        // Canvas_Lobby uses a 1080x1920 reference resolution. Coordinates are relative to CharacterArea's center.
        [SerializeField] private Rect dragonRoamArea = new Rect(-470f, -430f, 940f, 275f);
        [SerializeField] private Vector2 dragonRoamInset = new Vector2(65f, 30f);

        private AnimatorOverrideController characterOverride;
        private int classIndex;
        private int selectedDragonSlot;
        private int actionIndex;
        private bool showControls;
        private Vector2 controlsScroll;
        private DragonActor[] equippedDragons;
        private int CurrentCharacterActionIndex => Mathf.Clamp(actionIndex, 0, CharacterActions.Length - 1);
        private string CurrentCharacterAction =>
            CharacterActions[CurrentCharacterActionIndex];

        private sealed class DragonActor
        {
            public Image Image;
            public Animator Animator;
            public AnimatorOverrideController Override;
            public int TypeIndex;
            public int StageIndex;
            public string Action = "idle";
            public float ActionTime;
            public Vector2 Destination;
            public TouchPhase TouchPhase;
            public float TouchTimeRemaining;
        }

        private enum TouchPhase { None, Eating, Happy }

        private void Start()
        {
            InitializePreview();
        }

        private void InitializePreview()
        {
            if (equippedDragons != null) return;
            classIndex = TitleSelectionObserver.TryGetSelectedIndex(out int selected) ? selected :
                PlayerPrefs.GetInt("LobbyPreview.Class", 0);
            classIndex = Mathf.Clamp(classIndex, 0, Classes.Length - 1);

            characterOverride = new AnimatorOverrideController(baseController);
            equippedDragons = new[]
            {
                CreateDragonActor(0, leftDragonImage, leftDragonAnimator),
                CreateDragonActor(1, rightDragonImage, rightDragonAnimator),
                CreateDragonActor(2, centerDragonImage, centerDragonAnimator)
            };
            ApplySelection();
        }

        private DragonActor CreateDragonActor(int slot, Image image, Animator animator)
        {
            int previousType = PlayerPrefs.GetInt("LobbyPreview.Dragon", 9);
            int previousStage = PlayerPrefs.GetInt("LobbyPreview.Stage", 0);
            return new DragonActor
            {
                Image = image,
                Animator = animator,
                Override = new AnimatorOverrideController(baseController),
                TypeIndex = Mathf.Clamp(PlayerPrefs.GetInt("LobbyPreview.Dragon." + slot, previousType), 0, Dragons.Length - 1),
                StageIndex = Mathf.Clamp(PlayerPrefs.GetInt("LobbyPreview.Stage." + slot, previousStage), 0, Stages.Length - 1)
            };
        }

        private void Update()
        {
            // Managed actors are lost on a Play Mode script reload; Start does not run again.
            if (equippedDragons == null) InitializePreview();
            foreach (DragonActor dragon in equippedDragons)
                UpdateDragon(dragon);
        }

        public void SetClass(int index)
        {
            if (index < 0 || index >= Classes.Length) return;
            classIndex = index;
            PlayerPrefs.SetInt("LobbyPreview.Class", index);
            PlayerPrefs.Save();
            portraitController.SetClassIndex(classIndex);
            PlayCharacterAction();
        }

        public void PlayCharacterIdle(Animator targetAnimator, int index)
        {
            if (targetAnimator == null || baseController == null || placeholderClip == null ||
                index < 0 || index >= Classes.Length) return;
            AnimationClip clip = Resources.Load<AnimationClip>(
                "LobbyAnimations/Characters/" + Classes[index] + "/idle");
            if (clip == null)
            {
                Debug.LogError("Lobby character idle animation missing: " + Classes[index], this);
                return;
            }
            var controller = new AnimatorOverrideController(baseController);
            controller[placeholderClip.name] = clip;
            targetAnimator.runtimeAnimatorController = controller;
            targetAnimator.Rebind();
            targetAnimator.speed = MenuAnimationPlaybackSpeed;
            targetAnimator.Play("Idle", 0, 0f);
        }

        public void SelectDragonSlot(int slot)
        {
            if (equippedDragons == null || slot < 0 || slot >= equippedDragons.Length) return;
            selectedDragonSlot = slot;
        }

        public void SetDragon(int index)
        {
            if (index < 0 || index >= Dragons.Length) return;
            DragonActor dragon = SelectedDragon;
            if (dragon == null) return;
            dragon.TypeIndex = index;
            PlayerPrefs.SetInt("LobbyPreview.Dragon." + selectedDragonSlot, index);
            PlayerPrefs.Save();
            RefreshDragonAction(dragon);
        }

        public void SetStage(int index)
        {
            if (index < 0 || index >= Stages.Length) return;
            DragonActor dragon = SelectedDragon;
            if (dragon == null) return;
            dragon.StageIndex = index;
            PlayerPrefs.SetInt("LobbyPreview.Stage." + selectedDragonSlot, index);
            PlayerPrefs.Save();
            ApplyDragonScale(dragon);
            RefreshDragonAction(dragon);
        }

        public void OnPointerClick(PointerEventData eventData)
        {
            if (equippedDragons == null) return;
            GameObject target = eventData.pointerPressRaycast.gameObject ?? eventData.pointerCurrentRaycast.gameObject;
            if (target == null) return;

            foreach (DragonActor dragon in equippedDragons)
            {
                if (target.transform != dragon.Image.transform && !target.transform.IsChildOf(dragon.Image.transform))
                    continue;
                if (dragon.TouchPhase != TouchPhase.None) return;
                StartTouchAction(dragon, TouchPhase.Eating);
                return;
            }
        }

        public void SetAction(int index)
        {
            if (index < 0 || index >= CharacterActions.Length) return;
            actionIndex = index;
            PlayCharacterAction();
        }

        private void ApplySelection()
        {
            if (characterOverride == null || placeholderClip == null) return;

            portraitController.SetClassIndex(classIndex);
            PlayCharacterAction();
            foreach (DragonActor dragon in equippedDragons)
            {
                ApplyDragonScale(dragon);
                SetDragonAction(dragon, dragon.Action);
            }
        }

        private DragonActor SelectedDragon => equippedDragons == null ? null :
            equippedDragons[Mathf.Clamp(selectedDragonSlot, 0, equippedDragons.Length - 1)];

        private void ApplyDragonScale(DragonActor dragon)
        {
            float scale = DragonStageScales[dragon.StageIndex];
            float facing = dragon.Image.rectTransform.localScale.x < 0f ? -1f : 1f;
            dragon.Image.rectTransform.localScale = new Vector3(facing * scale, scale, 1f);
        }

        private void PlayCharacterAction()
        {
            if (characterOverride == null || placeholderClip == null) return;
            Play(characterAnimator, characterImage, characterOverride,
                "LobbyAnimations/Characters/" + Classes[classIndex] + "/" + CurrentCharacterAction);
        }

        private void UpdateDragon(DragonActor dragon)
        {
            if (dragon.TouchPhase != TouchPhase.None)
            {
                dragon.TouchTimeRemaining -= Time.deltaTime;
                if (dragon.TouchTimeRemaining <= 0f)
                {
                    if (dragon.TouchPhase == TouchPhase.Eating)
                        StartTouchAction(dragon, TouchPhase.Happy);
                    else
                    {
                        dragon.TouchPhase = TouchPhase.None;
                        dragon.Image.raycastTarget = true;
                        SetDragonAction(dragon, "idle");
                    }
                }
                return;
            }

            dragon.ActionTime += Time.deltaTime;
            if (dragon.ActionTime >= Mathf.Max(0.1f, dragonActionInterval))
                SetDragonAction(dragon, AmbientDragonActions[Random.Range(0, AmbientDragonActions.Length)]);

            if (dragon.Action != "move") return;

            RectTransform transform = dragon.Image.rectTransform;
            Vector2 position = transform.anchoredPosition;
            transform.anchoredPosition = Vector2.MoveTowards(position, dragon.Destination,
                Mathf.Max(0f, dragonMoveSpeed) * Time.deltaTime);
            if (Vector2.Distance(transform.anchoredPosition, dragon.Destination) < 1f)
                PickDragonDestination(dragon);
        }

        private void RefreshDragonAction(DragonActor dragon)
        {
            SetDragonAction(dragon, dragon.Action);
        }

        private void StartTouchAction(DragonActor dragon, TouchPhase phase)
        {
            dragon.TouchPhase = phase;
            dragon.Image.raycastTarget = false;
            SetDragonAction(dragon, phase == TouchPhase.Eating ? "eat" : "happy");
            dragon.TouchTimeRemaining = phase == TouchPhase.Eating ? DragonEatDuration : DragonHappyDuration;
        }

        private AnimationClip SetDragonAction(DragonActor dragon, string action)
        {
            if (dragon == null) return null;
            string clipAction = action == "move" && dragon.StageIndex != 1 ? "walk" : action;
            string path = "LobbyAnimations/Dragons/" + Stages[dragon.StageIndex] + "/" +
                          Dragons[dragon.TypeIndex] + "/" + clipAction;
            AnimationClip clip = Play(dragon.Animator, dragon.Image, dragon.Override, path);
            if (clip == null) return null;
            dragon.Action = action;
            dragon.ActionTime = 0f;
            if (action == "move") PickDragonDestination(dragon);
            return clip;
        }

        private void PickDragonDestination(DragonActor dragon)
        {
            float minX = dragonRoamArea.xMin + dragonRoamInset.x;
            float maxX = dragonRoamArea.xMax - dragonRoamInset.x;
            float minY = dragonRoamArea.yMin + dragonRoamInset.y;
            float maxY = dragonRoamArea.yMax - dragonRoamInset.y;
            if (minX > maxX) minX = maxX = dragonRoamArea.center.x;
            if (minY > maxY) minY = maxY = dragonRoamArea.center.y;

            dragon.Destination = new Vector2(Random.Range(minX, maxX), Random.Range(minY, maxY));
            float direction = dragon.Destination.x - dragon.Image.rectTransform.anchoredPosition.x;
            if (Mathf.Abs(direction) > 1f)
            {
                float scale = DragonStageScales[dragon.StageIndex];
                dragon.Image.rectTransform.localScale = new Vector3(direction > 0f ? scale : -scale, scale, 1f);
            }
        }

        private AnimationClip Play(Animator animator, Image image, AnimatorOverrideController controller, string path)
        {
            AnimationClip clip = Resources.Load<AnimationClip>(path);
            if (clip == null)
            {
                Debug.LogError("Lobby animation missing: " + path, this);
                return null;
            }

            controller[placeholderClip.name] = clip;
            animator.runtimeAnimatorController = controller;
            animator.Rebind();
            animator.speed = MenuAnimationPlaybackSpeed;
            animator.Play("Idle", 0, 0f);
            return clip;
        }

        private void OnGUI()
        {
            if (!enableLocalControls) return;
            if (equippedDragons == null) InitializePreview();
            float scale = Mathf.Min(Screen.width / 1080f, Screen.height / 1920f);
            Matrix4x4 previousMatrix = GUI.matrix;
            GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1));
            var buttonStyle = new GUIStyle(GUI.skin.button) { fontSize = 28, fixedHeight = 58 };
            var labelStyle = new GUIStyle(GUI.skin.label) { fontSize = 28, fixedHeight = 40 };
            var button = new Rect(12, 970, 140, 62);
            if (GUI.Button(button, showControls ? "TEST ▲" : "TEST ▼", buttonStyle))
                showControls = !showControls;
            if (!showControls)
            {
                GUI.matrix = previousMatrix;
                return;
            }

            GUILayout.BeginArea(new Rect(12, 1038, 430, 870), GUI.skin.box);
            controlsScroll = GUILayout.BeginScrollView(controlsScroll);
            GUILayout.Label("Local Lobby Preview", labelStyle);
            GUILayout.Label("Class: " + Classes[classIndex], labelStyle);
            for (int i = 0; i < Classes.Length; i++)
                if (GUILayout.Button(Classes[i], buttonStyle)) SetClass(i);
            GUILayout.Label("Character action: " + CurrentCharacterAction, labelStyle);
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Idle", buttonStyle)) SetAction(0);
            if (GUILayout.Button("Move", buttonStyle)) SetAction(1);
            GUILayout.EndHorizontal();
            GUILayout.Label("Dragon slot: " + (selectedDragonSlot + 1) + "/3", labelStyle);
            GUILayout.BeginHorizontal();
            for (int i = 0; i < 3; i++)
                if (GUILayout.Button("Slot " + (i + 1), buttonStyle)) SelectDragonSlot(i);
            GUILayout.EndHorizontal();
            DragonActor selectedDragon = SelectedDragon;
            GUILayout.Label("Dragon: " + Dragons[selectedDragon.TypeIndex], labelStyle);
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("<", buttonStyle)) SetDragon((selectedDragon.TypeIndex + Dragons.Length - 1) % Dragons.Length);
            if (GUILayout.Button(">", buttonStyle)) SetDragon((selectedDragon.TypeIndex + 1) % Dragons.Length);
            GUILayout.EndHorizontal();
            GUILayout.Label("Stage: " + Stages[selectedDragon.StageIndex], labelStyle);
            for (int i = 0; i < Stages.Length; i++)
                if (GUILayout.Button(Stages[i], buttonStyle)) SetStage(i);
            GUILayout.Label("Dragon actions: " + equippedDragons[0].Action + " / " +
                equippedDragons[1].Action + " / " + equippedDragons[2].Action, labelStyle);
            GUILayout.EndScrollView();
            GUILayout.EndArea();
            GUI.matrix = previousMatrix;
        }
    }
}
