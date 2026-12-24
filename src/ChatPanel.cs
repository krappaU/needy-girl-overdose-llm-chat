using HarmonyLib;
using ngov3;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Rendering;
using UnityEngine.UI;

namespace OllamaJine
{
    /// <summary>
    /// The lower part of the JINE window. While the chat is open it shows the game's own text box in place of the stickers,
    /// and a small button to switch between the two. At all other times it leaves the window exactly as the game set it up.
    /// </summary>
    internal sealed class ChatPanel
    {
        private static readonly AccessTools.FieldRef<JineView2D, TMP_InputField> InputField = AccessTools.FieldRefAccess<JineView2D, TMP_InputField>("_inputField");
        private static readonly AccessTools.FieldRef<JineView2D, Button> SendButton = AccessTools.FieldRefAccess<JineView2D, Button>("_submit");
        private static readonly AccessTools.FieldRef<JineView2D, Canvas> TextPanel = AccessTools.FieldRefAccess<JineView2D, Canvas>("_piFreeform");
        private static readonly AccessTools.FieldRef<JineView2D, GameObject> StickerPanel = AccessTools.FieldRefAccess<JineView2D, GameObject>("_piStamp");
        private static readonly AccessTools.FieldRef<TMP_InputField, Event> CurrentKey = AccessTools.FieldRefAccess<TMP_InputField, Event>("m_ProcessingEvent");

        private const int MaxLength = 500; // characters per message
        private const float SwitchHeight = 72f, Gap = 4f;

        private readonly TMP_InputField _input;
        private readonly Canvas _textPanel;
        private readonly GameObject _stickers;
        private readonly SortingGroup _window;
        private readonly RectTransform _send;
        private readonly Canvas _switch;
        private readonly Text _switchToText;
        private readonly Image _switchToStickers;
        private readonly GraphicRaycaster _textClicks, _switchClicks;

        // The text box as the game set it up
        private readonly Vector2 _sendPosition, _sendSize;
        private readonly int _oldLimit;
        private readonly bool _oldSelectAll, _oldRestore;
        private readonly TMP_InputField.OnValidateInput _oldValidate;

        private bool _open;
        private bool _typing = true;   // text box or stickers, whichever the player used last
        private bool _hasKeyboard;
        private bool _sendRequested;
        private string _draft = "";

        public ChatPanel(JineView2D view)
        {
            _input = InputField(view);
            _textPanel = TextPanel(view);
            _textClicks = _textPanel.GetComponent<GraphicRaycaster>();
            _stickers = StickerPanel(view);
            _window = view.GetComponentInParent<SortingGroup>();
            _send = (RectTransform)SendButton(view).transform;

            _sendPosition = _send.anchoredPosition;
            _sendSize = _send.sizeDelta;
            _oldLimit = _input.characterLimit;
            _oldSelectAll = _input.onFocusSelectAll;
            _oldRestore = _input.restoreOriginalTextOnEscape;
            _oldValidate = _input.onValidateInput;

            // The switch is a copy of the send button on a canvas of its own, because it is needed next to the stickers as well.
            bool wasActive = _textPanel.gameObject.activeSelf;
            _textPanel.gameObject.SetActive(false); // copies of inactive objects don't start running
            _switch = Object.Instantiate(_textPanel, _textPanel.transform.parent, false);
            _textPanel.gameObject.SetActive(wasActive);
            _switch.name = "OllamaJine switch";
            _switchClicks = _switch.GetComponent<GraphicRaycaster>();
            Transform copy = null;
            foreach (Transform child in _switch.transform)
            {
                if (child.name == _send.name) copy = child;
                else Object.Destroy(child.gameObject);
            }

            var rect = (RectTransform)copy;
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(1f, 0f);
            rect.offsetMin = _send.offsetMin;
            rect.sizeDelta = new Vector2(_send.rect.width, SwitchHeight);
            var button = copy.GetComponent<Button>();
            button.navigation = new Navigation { mode = Navigation.Mode.None }; // or the space bar would press it again
            button.onClick = new Button.ButtonClickedEvent();
            button.onClick.AddListener(SwitchPanel);

            _switchToText = copy.GetComponentInChildren<Text>(true);
            _switchToText.text = "Aa";
            _switchToStickers = new GameObject("Icon", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image)).GetComponent<Image>();
            _switchToStickers.gameObject.layer = copy.gameObject.layer;
            _switchToStickers.transform.SetParent(copy, false);
            _switchToStickers.rectTransform.sizeDelta = new Vector2(36f, 36f);
            _switchToStickers.preserveAspect = true;
            _switchToStickers.raycastTarget = false;
        }

        /// <summary>Called every frame after the game has had its turn. Returns the message the player has just sent, or null.</summary>
        public string Refresh(bool open, bool jineIsInFront)
        {
            if (open != _open)
            {
                _open = open;
                if (open) Open(); else Close();
            }
            if (!open) return null;

            if (_textPanel.gameObject.activeSelf != _typing) _textPanel.gameObject.SetActive(_typing);
            if (_stickers.activeSelf == _typing) _stickers.SetActive(!_typing);

            // The panel has to follow its window: otherwise it would cover the windows in front, take their clicks
            // and keep the keyboard even after JINE is closed.
            _textPanel.sortingOrder = _switch.sortingOrder = _window.sortingOrder;
            _textClicks.enabled = _switchClicks.enabled = jineIsInFront;
            bool wantsKeyboard = _typing && jineIsInFront;
            // The box loses the keyboard whenever the player clicks on something else, even inside this window.
            if (wantsKeyboard && (!_hasKeyboard || Input.GetMouseButtonUp(0) && !_input.isFocused)) _input.ActivateInputField();
            if (!wantsKeyboard && _hasKeyboard) ReleaseKeyboard();
            _hasKeyboard = wantsKeyboard;

            if (!_sendRequested) return null;
            _sendRequested = false;
            string text = _input.text;
            if (text.Trim().Length > 0) _input.text = "";
            _input.ActivateInputField(); // stay ready for the next message
            return text;
        }

        public void RequestSend() { _sendRequested = true; }

        private void Open()
        {
            _input.characterLimit = MaxLength;
            _input.onFocusSelectAll = false;             // or the first key would replace an unfinished message
            _input.restoreOriginalTextOnEscape = false;  // Esc should not delete it either
            _input.onValidateInput = OnCharacter;
            _input.text = _draft;
            _input.stringPosition = _draft.Length;
            _send.offsetMin += new Vector2(0f, SwitchHeight + Gap); // make room for the switch below the send button
            _switch.gameObject.SetActive(true);
            ShowSwitchIcon();
        }

        /// <summary>A scripted event may want the text box now, so hand it back empty and in its original state.</summary>
        private void Close()
        {
            if (_hasKeyboard) ReleaseKeyboard();
            _hasKeyboard = _sendRequested = false;
            _draft = _input.text;
            _input.text = "";
            _input.characterLimit = _oldLimit;
            _input.onFocusSelectAll = _oldSelectAll;
            _input.restoreOriginalTextOnEscape = _oldRestore;
            _input.onValidateInput = _oldValidate;
            _send.sizeDelta = _sendSize;
            _send.anchoredPosition = _sendPosition;
            _textClicks.enabled = true;
            _switch.gameObject.SetActive(false);

            // In every other state the game itself has just decided what to show.
            if (SingletonMonoBehaviour<JineManager>.Instance.waitStatus.Value != JineManager.WaitStatusType.Stamp) return;
            _textPanel.gameObject.SetActive(false);
            _stickers.SetActive(true);
        }

        private void ReleaseKeyboard()
        {
            _input.DeactivateInputField();
            EventSystem events = EventSystem.current;
            if (events != null && events.currentSelectedGameObject == _input.gameObject) events.SetSelectedGameObject(null);
        }

        private void SwitchPanel()
        {
            _typing = !_typing;
            ShowSwitchIcon();
        }

        private void ShowSwitchIcon()
        {
            _switchToStickers.sprite = LoadStampData.ReadStampContent(StampType.Love, Game.Language);
            _switchToStickers.enabled = _typing;
            _switchToText.enabled = !_typing;
        }

        /// <summary>Enter sends the message. Shift+Enter, and line breaks in pasted text, start a new line.</summary>
        private char OnCharacter(string text, int position, char c)
        {
            if (c == '\v') return '\n'; // this is how the text box reports Shift+Enter
            if (c == '\r') return '\0'; // half of a line break in pasted text
            if (c != '\n') return c;
            Event key = CurrentKey(_input);
            if (key == null || key.character != '\n' && key.character != '\r' && key.character != '\u0003') return c;
            RequestSend();
            return '\0';
        }
    }
}
