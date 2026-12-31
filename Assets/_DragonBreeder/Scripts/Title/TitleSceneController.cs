using System;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace DragonBreeder.Title
{
    public sealed class TitleSceneController : MonoBehaviour
    {
        [SerializeField] private GameObject titlePanel;
        [SerializeField] private GameObject characterPanel;
        [SerializeField] private Button startButton;
        [SerializeField] private Button settingsButton;
        [SerializeField] private Button confirmButton;
        [SerializeField] private Button[] characterButtons;
        [SerializeField] private Image[] characterCards;
        [SerializeField] private Image[] selectionFrames;
        [SerializeField] private Sprite[] normalCards;
        [SerializeField] private Sprite[] selectedCards;
        [SerializeField] private Sprite[] characters;
        [SerializeField] private Image selectedCharacter;
        [SerializeField] private TMP_Text classLabel;
        [SerializeField] private TMP_InputField nicknameInput;
        [SerializeField] private UnityEvent onSettingsRequested;
        [SerializeField] private UnityEvent onValidNickname;

        private static readonly string[] ClassNames = { "전사", "궁수", "마법사", "사제" };
        private int selectedIndex;
        public int SelectedIndex => selectedIndex;
        public string Nickname => nicknameInput != null ? nicknameInput.text.Trim() : string.Empty;
        public event Action StartRequested;

        private void Awake()
        {
            startButton.onClick.AddListener(() => StartRequested?.Invoke());
            settingsButton.onClick.AddListener(() => onSettingsRequested?.Invoke());
            confirmButton.onClick.AddListener(ConfirmNickname);
            for (int i = 0; i < characterButtons.Length; i++)
            {
                int index = i;
                characterButtons[i].onClick.AddListener(() => SelectCharacter(index));
            }
            nicknameInput.onValidateInput += ValidateCharacter;
            nicknameInput.onValueChanged.AddListener(EnforceNicknameLimit);
            SelectCharacter(0);
            titlePanel.SetActive(true);
            characterPanel.SetActive(false);
        }

        private void OnDestroy()
        {
            if (nicknameInput != null)
            {
                nicknameInput.onValidateInput -= ValidateCharacter;
                nicknameInput.onValueChanged.RemoveListener(EnforceNicknameLimit);
            }
        }

        public void ShowCharacterSelection()
        {
            titlePanel.SetActive(false);
            characterPanel.SetActive(true);
        }

        public void SelectCharacter(int index)
        {
            if (index < 0 || index >= ClassNames.Length) return;
            selectedIndex = index;
            selectedCharacter.sprite = characters[index];
            classLabel.text = ClassNames[index];
            for (int i = 0; i < characterCards.Length; i++)
            {
                characterCards[i].sprite = i == index ? selectedCards[i] : normalCards[i];
                selectionFrames[i].gameObject.SetActive(i==index);
            }
        }

        private static char ValidateCharacter(string text, int charIndex, char addedChar)
        {
            return IsAllowed(addedChar) ? addedChar : '\0';
        }

        private static bool IsAllowed(char c) =>
            (c >= '가' && c <= '힣') ||
            (c >= 'ㄱ' && c <= 'ㅎ') ||
            (c >= 'ㅏ' && c <= 'ㅣ') ||
            (c >= 'A' && c <= 'Z') ||
            (c >= 'a' && c <= 'z');

        // Korean counts as two units and English as one: up to six or twelve respectively.
        private void EnforceNicknameLimit(string value)
        {
            int units = 0;
            var result = new System.Text.StringBuilder();
            foreach (char c in value)
            {
                if (!IsAllowed(c)) continue;
                int cost = c <= 127 ? 1 : 2;
                if (units + cost > 12) break;
                result.Append(c);
                units += cost;
            }
            string filtered = result.ToString();
            if (nicknameInput.text != filtered)
                nicknameInput.SetTextWithoutNotify(filtered);
        }

        public void ConfirmNickname()
        {
            string value = Nickname;
            if (value.Length == 0 || value != nicknameInput.text)
            {
                Debug.LogWarning("닉네임을 입력해 주세요.", this);
                return;
            }
            onValidNickname?.Invoke();
            Debug.Log($"닉네임 로컬 검증 완료: {value}, 직업: {ClassNames[selectedIndex]}", this);
        }
    }
}
