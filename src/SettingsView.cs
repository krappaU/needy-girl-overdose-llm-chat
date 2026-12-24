using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using ngov3;
using TMPro;
using UniRx;
using UnityEngine;
using UnityEngine.UI;

namespace OllamaJine
{
    /// <summary>The content of the settings window. Every part of it is a copy of something from the game's own windows.</summary>
    internal sealed class SettingsView : MonoBehaviour
    {
        private const float Width = 560f, BodyHeight = 500f, BoxHeight = 40f;

        private static readonly string[] KeepAliveTimes = { "", "0", "5m", "15m", "30m", "1h", "4h", "-1m" };

        private readonly Dictionary<TMP_Text, string> _labels = new Dictionary<TMP_Text, string>();
        private RectTransform _body;
        private TMP_InputField _url, _model;
        private Slider _contextSlider;
        private TMP_Text _contextText, _keepAliveText, _thinkingText, _status;
        private Image _statusIcon;
        private TMP_SpriteAsset _emoji;
        private Button _keepAliveBox, _thinkingBox;
        private Graphic _thinkingArrow;
        private Toggle _changeStats;
        private DropDownList _list;

        // What the player has chosen. It counts as soon as they press OK.
        private int _contextSize;
        private string _keepAlive, _thinking;

        private int[] _contextSizes;           // the steps of the slider
        private ModelLookup _lookup;           // the request that is running, if any
        private ModelLookup _known;            // the latest answer
        private float _nextLookup;

        private void Awake()
        {
            ModSettings.Reload();
            _contextSize = ModSettings.ContextSize.Value;
            _keepAlive = ModSettings.KeepAlive.Value.Trim();
            if (_keepAlive.StartsWith("-", StringComparison.Ordinal)) _keepAlive = "-1m"; // any negative time means for ever
            int seconds;
            if (int.TryParse(_keepAlive, out seconds) && seconds > 0 && seconds % 60 == 0) _keepAlive = seconds / 60 + "m";
            _thinking = ModSettings.ThinkingLevel;
            Build();
            _url.text = ModSettings.Url.Value;
            _model.text = ModSettings.Model.Value;
            _changeStats.isOn = ModSettings.ChangeStats.Value;
            _url.onValueChanged.AddListener(delegate { StopLookUp(); _known = null; LookUp(0.8f); ShowModel(); });
            _model.onValueChanged.AddListener(delegate { LookUp(0.8f); ShowModel(); });
            SingletonMonoBehaviour<Settings>.Instance.CurrentLanguage.Subscribe(delegate { ShowTexts(); }).AddTo(gameObject);
            LookUp(0f);
        }

        private void Update()
        {
            if (_lookup != null && _lookup.Update())
            {
                _known = _lookup;
                _lookup = null;
                if (_known.Models == null) LookUp(5f); // Ollama may be started while the window is open
                ShowModel();
            }
            if (_lookup == null && Time.unscaledTime >= _nextLookup)
            {
                _nextLookup = float.MaxValue;
                _lookup = new ModelLookup(Url, Model);
            }
            if (_list.IsOpen && !_url.IsInteractable()) _list.Close(); // another window is in front
        }

        private void OnDestroy() { StopLookUp(); }

        /// <summary>The player has made the window larger or smaller, so an open list would be in the wrong place.</summary>
        private void OnRectTransformDimensionsChange()
        {
            if (_list != null) _list.Close();
        }

        private string Url { get { return _url.text.Trim().Length > 0 ? _url.text.Trim() : ModSettings.DefaultUrl; } }
        private string Model { get { return _model.text.Trim(); } }

        /// <summary>What Ollama says about the chosen model, or null.</summary>
        private ModelInfo Chosen { get { return _known == null || _known.Models == null ? null : ModelInfo.Find(_known.Models, Model); } }

        /// <summary>What the player's choice comes to with this model.</summary>
        private string Thinking
        {
            get
            {
                ModelInfo model = Chosen;
                if (model == null || _thinking == "off" || _thinking == "default" && model.CanThink != false) return _thinking;
                if (model.CanThink == false) return "off"; // Ollama would refuse to answer
                if (model.ThinkingLevels == null || model.ThinkingLevels.Contains(_thinking)) return _thinking;
                return model.ThinkingLevels.Contains("on") ? "on" : "default";
            }
        }

        private void LookUp(float seconds) { _nextLookup = Time.unscaledTime + seconds; }

        private void StopLookUp()
        {
            if (_lookup != null) _lookup.Cancel();
            _lookup = null;
        }

        private void Submit()
        {
            try
            {
                ModSettings.Save(Url, Model, _contextSizes[(int)_contextSlider.value], _keepAlive, Thinking, _changeStats.isOn);
                SettingsWindow.Close();
            }
            catch (Exception e)
            {
                Plugin.Log.LogWarning("Can't save the settings: " + e.Message);
                ShowStatus("NotSaved", "icon_emoji_44");
            }
        }

        // ---- What the window shows ----

        private void ShowTexts()
        {
            foreach (var label in _labels) label.Key.text = SettingsText.Of(label.Value, Game.Language);
            _list.Close();
            ShowModel();
        }

        /// <summary>The status line, and the controls that depend on what the model is able to do.</summary>
        private void ShowModel()
        {
            ModelInfo model = Chosen;
            string status = "Checking", icon = "icon_emoji_32"; // eyes
            if (_known != null)
            {
                if (_known.Models == null) { status = "NotReachable"; icon = "icon_emoji_44"; }  // tears
                else if (!_known.Models.Any(any => any.CanChat)) { status = "NoModels"; icon = "icon_emoji_50"; }
                else if (Model.Length == 0 || model != null && !model.CanChat) { status = "NoModel"; icon = "icon_emoji_55"; } // points up
                else if (model == null) { status = "NotInstalled"; icon = "icon_emoji_50"; }     // thinks
                else { status = "Ready"; icon = "icon_emoji_38"; }                               // heart
            }
            ShowStatus(status, icon);

            int limit = ModSettings.LargestContext;
            if (model != null && model.MaxContext > 0) limit = Math.Min(limit, model.MaxContext);
            var sizes = new SortedSet<int> { Math.Min(_contextSize, limit), limit };
            for (int size = ModSettings.SmallestContext; size < limit; size *= 2) sizes.Add(size);
            _contextSizes = sizes.ToArray();
            _contextSlider.onValueChanged.RemoveAllListeners();
            _contextSlider.minValue = 0;
            _contextSlider.maxValue = _contextSizes.Length - 1;
            _contextSlider.value = Array.IndexOf(_contextSizes, Math.Min(_contextSize, limit));
            _contextSlider.onValueChanged.AddListener(delegate { _contextSize = _contextSizes[(int)_contextSlider.value]; ShowContextSize(); });
            ShowContextSize();

            bool canThink = model == null || model.CanThink != false;
            _keepAliveText.text = KeepAliveText(_keepAlive);
            _thinkingText.text = SettingsText.Of(canThink ? "Think " + Thinking : "Think never", Game.Language);
            _thinkingBox.interactable = canThink;
            _thinkingText.color = canThink ? Widgets.Violet : Widgets.Faded;
            _thinkingArrow.enabled = canThink;
        }

        private void ShowStatus(string text, string icon)
        {
            _status.text = SettingsText.Of(text, Game.Language);
            _statusIcon.sprite = ((TMP_SpriteGlyph)_emoji.spriteCharacterTable.Find(emoji => emoji.name == icon).glyph).sprite;
        }

        private void ShowContextSize() { _contextText.text = _contextSizes[(int)_contextSlider.value].ToString(CultureInfo.InvariantCulture); }

        private static string KeepAliveText(string time)
        {
            if (time == "" || time == "0" || time == "-1m") return SettingsText.Of("Keep " + time, Game.Language);
            int number;
            bool minutes = time.EndsWith("m", StringComparison.Ordinal), hours = time.EndsWith("h", StringComparison.Ordinal);
            return (minutes || hours) && int.TryParse(time.Substring(0, time.Length - 1), out number)
                ? SettingsText.Of(minutes ? "Minutes" : "Hours", Game.Language).Replace("N", number.ToString(CultureInfo.InvariantCulture))
                : time;
        }

        // ---- The lists that open under the boxes ----

        private void OpenModels()
        {
            var names = new List<string>();
            if (_known != null && _known.Models != null)
                names.AddRange(_known.Models.Where(model => model.CanChat).Select(model => model.Name).OrderBy(name => name, StringComparer.OrdinalIgnoreCase));
            ModelInfo current = Chosen;
            _list.Open((RectTransform)_model.transform, names, current == null ? -1 : names.IndexOf(current.Name),
                names.Count == 0 ? _status.text : null, index => _model.text = names[index]);
        }

        private void OpenKeepAlive()
        {
            List<string> times = KeepAliveTimes.ToList();
            if (!times.Contains(_keepAlive)) times.Add(_keepAlive);
            _list.Open((RectTransform)_keepAliveBox.transform, times.Select(KeepAliveText).ToList(), times.IndexOf(_keepAlive), null,
                index => { _keepAlive = times[index]; ShowModel(); });
        }

        private void OpenThinking()
        {
            ModelInfo model = Chosen;
            List<string> levels = ModSettings.ThinkingLevels.Where(level => level == "default" || level == "off"
                || model == null || model.ThinkingLevels == null || model.ThinkingLevels.Contains(level)).ToList();
            _list.Open((RectTransform)_thinkingBox.transform, levels.Select(level => SettingsText.Of("Think " + level, Game.Language)).ToList(),
                levels.IndexOf(Thinking), null, index => { _thinking = levels[index]; ShowModel(); });
        }

        // ---- Building it from the game's own parts ----

        private void Build()
        {
            _body = Widgets.Empty("Body", transform);
            _body.anchorMin = _body.anchorMax = _body.pivot = new Vector2(0.5f, 0.5f);
            _body.sizeDelta = new Vector2(Width, BodyHeight);

            Label("Address", 0f, 0f, Width);
            _url = TextBox("Url", 26f, 14f);
            ((TMP_Text)_url.placeholder).text = ModSettings.DefaultUrl;
            Label("Model", 0f, 82f, Width);
            _model = TextBox("Model", 108f, 46f);
            Widgets.AddButton(Arrow(_model.transform).transform, OpenModels).transition = Selectable.Transition.None;
            RectTransform icon = Widgets.Empty("StatusIcon", _body);
            Widgets.Place(icon, 0f, 158f, 20f, 20f);
            _statusIcon = icon.gameObject.AddComponent<Image>();
            _statusIcon.raycastTarget = false;
            _status = Label(null, 30f, 158f, Width - 30f);
            _emoji = Widgets.Part(AppType.Broadcast, "Body/Scroll View/Viewport/CommentParent").GetComponentInChildren<TMP_Text>(true).spriteAsset;

            Label("Context", 0f, 206f, Width);
            RectTransform size = Widgets.Copy(AppType.ControlPanel, Widgets.Rows + "BGM/UIRoot/BGMValue", _body);
            Widgets.Place(size, 0f, 228f, 130f, 50f);
            _contextText = size.GetComponent<TMP_Text>();
            RectTransform slider = Widgets.Copy(AppType.ControlPanel, Widgets.Rows + "BGM/UIRoot/BGMSlider", _body);
            Widgets.Place(slider, 130f, 228f, Width - 130f, 50f);
            _contextSlider = slider.GetComponent<Slider>();
            _contextSlider.navigation = Widgets.NoKeys;
            _contextSlider.onValueChanged = new Slider.SliderEvent();
            _contextSlider.wholeNumbers = true;

            Label("KeepAlive", 0f, 292f, 270f);
            _keepAliveBox = ChoiceBox("KeepAlive", 0f, 318f, 270f, OpenKeepAlive, out _keepAliveText);
            Label("Thinking", 290f, 292f, 270f);
            _thinkingBox = ChoiceBox("Thinking", 290f, 318f, 270f, OpenThinking, out _thinkingText);
            _thinkingArrow = _thinkingBox.transform.Find("Arrow").GetComponent<Graphic>();

            RectTransform toggle = Widgets.Copy(AppType.ControlPanel, Widgets.Rows + "WindowSize/ResRoot/max", _body);
            Widgets.Place(toggle, 15f, 382f, Width - 15f, 40f); // when it is on, the picture is larger than the box
            _changeStats = toggle.GetComponent<Toggle>();
            _changeStats.group = null;
            _changeStats.navigation = Widgets.NoKeys;
            _changeStats.onValueChanged = new Toggle.ToggleEvent();
            _labels.Add(toggle.GetComponentInChildren<TMP_Text>(true), "Stats");

            RectTransform buttons = Widgets.Copy(AppType.ControlPanel, Widgets.Rows + "ButtonRoot", _body);
            Widgets.Place(buttons, (Width - 440f) / 2f, 454f, 440f, 40f);
            Setup(buttons.Find("CloseButton"), "Cancel", SettingsWindow.Close);
            Setup(buttons.Find("ConfirmButton"), "OK", Submit);

            _list = new DropDownList(transform);
        }

        private void Setup(Transform button, string text, Action pressed)
        {
            var control = button.GetComponent<Button>();
            control.navigation = Widgets.NoKeys;
            control.onClick = new Button.ButtonClickedEvent();
            control.onClick.AddListener(delegate { pressed(); });
            _labels.Add(button.GetComponentInChildren<TMP_Text>(true), text);
        }

        private TMP_Text Label(string text, float x, float y, float width)
        {
            RectTransform label = Widgets.Copy(AppType.ControlPanel, Widgets.Text, _body);
            Widgets.Place(label, x, y, width, 18f);
            var control = label.GetComponent<TMP_Text>();
            control.alignment = TextAlignmentOptions.CaplineLeft; // the fonts for other languages have taller lines, but equally tall letters
            control.enableWordWrapping = false;
            control.raycastTarget = false;
            if (text != null) _labels.Add(control, text);
            return control;
        }

        private TMP_InputField TextBox(string name, float y, float right)
        {
            RectTransform box = Widgets.Copy(AppType.Login, "Image/InputField (TMP)", _body);
            box.name = name;
            Widgets.Place(box, 0f, y, Width, BoxHeight);
            var control = box.GetComponent<TMP_InputField>();
            Widgets.Outline(box, control);
            control.textViewport.offsetMin = new Vector2(14f, 6f);
            control.textViewport.offsetMax = new Vector2(-right, -7f);
            control.navigation = Widgets.NoKeys;
            control.onValueChanged = new TMP_InputField.OnChangeEvent();
            control.onEndEdit = new TMP_InputField.SubmitEvent();
            control.onSubmit = new TMP_InputField.SubmitEvent();
            control.characterLimit = 300;
            control.fontAsset = Widgets.Part(AppType.ControlPanel, Widgets.Text).GetComponent<TMP_Text>().font;
            control.onEndEdit.AddListener(text => { if (text != text.Trim()) control.text = text.Trim(); });
            ((TMP_Text)control.placeholder).text = "";
            return control;
        }

        private Button ChoiceBox(string name, float x, float y, float width, Action open, out TMP_Text value)
        {
            RectTransform box = Widgets.Empty(name + "Box", _body);
            Widgets.Place(box, x, y, width, BoxHeight);
            box.gameObject.AddComponent<Image>();
            Button button = Widgets.AddButton(box, open);
            Widgets.Outline(box, button);
            value = Label(null, x + 14f, y + 10f, width - 54f);
            Arrow(box).raycastTarget = false;
            return button;
        }

        /// <summary>The sign at the right end of a box that says there is a list behind it.</summary>
        private static Graphic Arrow(Transform box)
        {
            RectTransform arrow = Widgets.Copy(AppType.ControlPanel, Widgets.Text, box);
            arrow.name = "Arrow";
            arrow.anchorMin = new Vector2(1f, 0f);
            arrow.anchorMax = arrow.pivot = new Vector2(1f, 1f);
            arrow.sizeDelta = new Vector2(40f, 0f);
            arrow.anchoredPosition = Vector2.zero;
            var sign = arrow.GetComponent<TMP_Text>();
            sign.text = "▼";
            sign.color = Widgets.Pink;
            sign.alignment = TextAlignmentOptions.Center;
            sign.raycastTarget = true;
            return sign;
        }
    }
}
