using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using ngov3;
using TMPro;
using UniRx;
using UnityEngine;
using UnityEngine.UI;

namespace LlmJine
{
    /// <summary>The content of the settings window. Every part of it is a copy of something from the game's own windows.</summary>
    internal sealed class SettingsView : MonoBehaviour
    {
        private const float Width = 560f, BodyHeight = 540f, BoxHeight = 40f, DownloadWidth = 130f;
        private const float StatusHeight = 44f; // much more than the text needs, or "..." makes a line in a taller font disappear

        private const int MostModels = 100; // in the list

        private static readonly string[] KeepAliveTimes = { "", "0", "5m", "15m", "30m", "1h", "4h", "-1m" };

        private readonly Dictionary<TMP_Text, string> _labels = new Dictionary<TMP_Text, string>();
        private RectTransform _body;
        private TMP_InputField _url, _key, _model;
        private Slider _contextSlider;
        private TMP_Text _contextText, _keepAliveText, _thinkingText, _status, _downloadText;
        private Image _statusIcon;
        private TMP_SpriteAsset _emoji;
        private Button _keepAliveBox, _thinkingBox, _downloadBox;
        private Graphic _keepAliveArrow, _thinkingArrow;
        private Toggle _changeStats, _streamChat;
        private DropDownList _list;

        // What the player has chosen. It counts as soon as they press OK.
        private int _contextSize;
        private string _keepAlive, _thinking;

        private int[] _contextSizes;           // the steps of the slider
        private ModelLookup _lookup;           // the request that is running, if any
        private ModelLookup _known;            // the latest answer
        private float _nextLookup;

        // Which model goes with which address, so that a name doesn't stay in the box when the player chooses another server.
        private readonly Dictionary<string, string> _names = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        private string _home;                  // the address that the name in the box belongs to; null if the player has just typed it

        private HubLink _link;                 // what is in the box for the model, if it is a link to Hugging Face
        private string _linkText;              // the text that _link has been read from
        private HubListing _listing;           // the files there
        private float _nextListing;
        private string _paused;                // OK doesn't start a download from this link: the player has stopped it, or it isn't from them
        private string _progress;              // what the window shows of the download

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
            _key.text = ModSettings.ApiKey.Value;
            _model.text = ModSettings.Model.Value;
            _changeStats.isOn = ModSettings.ChangeStats.Value;
            _streamChat.isOn = ModSettings.StreamChat.Value;
            if (Model.Length > 0) _names[_home = Url] = Model;
            _url.onValueChanged.AddListener(delegate { StartAnew(); ChangeName(Model.Length == 0); });
            _key.onValueChanged.AddListener(delegate { StartAnew(); });
            _model.onValueChanged.AddListener(delegate { _home = null; LookUp(0.8f); _nextListing = Time.unscaledTime + 0.8f; ShowModel(); });
            // The player has closed the game in the middle of a download. With the link, they can continue it.
            string unfinished = BuiltInServer.IsMeantBy(Url) && HubLink.Read(Model) == null ? Download.LinkFor(BuiltInServer.NameOf(Model)) : null;
            if (unfinished != null) _model.text = _paused = unfinished;
            if (Download.Current != null && Download.Current.HasSucceeded) Download.Forget();
            SingletonMonoBehaviour<Settings>.Instance.CurrentLanguage.Subscribe(delegate { ShowTexts(); }).AddTo(gameObject);
            LookUp(0f);
        }

        private void Update()
        {
            if (_lookup != null && _lookup.Update())
            {
                _known = _lookup;
                _lookup = null;
                // The server may be started while the window is open, or a file be copied to the folder with the models.
                if (_known.Models == null || _known.Api is BuiltInApi && (Chosen == null || !Chosen.CanChat)) LookUp(5f);
                ChangeName(false);
                if (_known.Models != null && Model.Length == 0 && !_model.isFocused && _known.Models.Count(model => model.CanChat) == 1) _model.text = _known.Models.Find(model => model.CanChat).Name;
                ShowModel();
            }
            // While the player is still typing the address, it may be the one of somebody else, who must not get the key.
            bool wait = Key.Length > 0 && (_url.isFocused || _key.isFocused);
            if (_lookup == null && Time.unscaledTime >= _nextLookup && !wait)
            {
                _nextLookup = float.MaxValue;
                _lookup = new ModelLookup(Url, Key, ModSettings.ApiKind, Model);
            }
            WatchDownload();
            if (_list.IsOpen && !_url.IsInteractable()) _list.Close(); // another window is in front
        }

        private void OnDestroy() { StopLookUp(); }

        /// <summary>The player has made the window larger or smaller, so an open list would be in the wrong place.</summary>
        private void OnRectTransformDimensionsChange()
        {
            if (_list != null) _list.Close();
        }

        private string Url { get { return _url.text.Trim().Length > 0 ? _url.text.Trim() : ModSettings.DefaultUrl; } }
        private string Key { get { return _key.text.Trim(); } }
        private string Model { get { return _model.text.Trim(); } }

        /// <summary>Only Ollama and the built-in server let the mod decide how long the model stays in memory.</summary>
        private bool CanKeepAlive { get { return _known == null || _known.Models == null || _known.Api is OllamaApi || _known.Api is BuiltInApi; } }

        /// <summary>What the server says about the chosen model, or null.</summary>
        private ModelInfo Chosen { get { return _known == null || _known.Models == null ? null : ModelInfo.Find(_known.Models, _known.Api is BuiltInApi ? BuiltInServer.NameOf(Model) : Model); } }

        /// <summary>What the player's choice comes to with this model.</summary>
        private string Thinking
        {
            get
            {
                ModelInfo model = Chosen;
                if (model == null || _thinking == "off" || _thinking == "default" && model.CanThink != false) return _thinking;
                if (model.CanThink == false) return "off"; // the server would refuse to answer
                if (model.ThinkingLevels == null || model.ThinkingLevels.Contains(_thinking)) return _thinking;
                return model.ThinkingLevels.Contains("on") ? "on" : "default";
            }
        }

        /// <summary>The link that the player wants a model from, or null.</summary>
        private HubLink Link
        {
            get
            {
                if (!BuiltInServer.IsMeantBy(Url)) return null;
                if (_linkText != Model) _link = HubLink.Read(_linkText = Model);
                return _link;
            }
        }

        /// <summary>The files at the link, or null if they aren't known yet.</summary>
        private HubListing Listing { get { return Link != null && _listing != null && _listing.IsDone && _listing.Source == Link.Source ? _listing : null; } }

        /// <summary>The file that would be downloaded, or null.</summary>
        private HubFile Wanted { get { return Listing == null || Listing.Error != null ? null : Listing.Pick(Link); } }

        /// <summary>The model's name after the download. It can also be known without the list of files. Null if there still is a choice.</summary>
        private string WantedName
        {
            get
            {
                HubFile wanted = Wanted;
                if (wanted != null) return wanted.Name;
                return Link != null && Link.Path.EndsWith(".gguf", StringComparison.OrdinalIgnoreCase) ? BuiltInServer.NameOf(Link.Path) : null;
            }
        }

        /// <summary>Asks for the files at the link, and notices what becomes of the download.</summary>
        private void WatchDownload()
        {
            if (Link != null && Time.unscaledTime >= _nextListing && (_listing == null || _listing.IsDone && (_listing.Source != Link.Source || _listing.Error == "HubOffline")))
            {
                _listing = new HubListing(Link);
                _nextListing = Time.unscaledTime + 5f; // the connection may come back while the window is open
            }
            Download current = Download.Current;
            if (current != null && current.HasSucceeded)
            {
                Download.Forget();
                if (WantedName == current.File.Name) _model.text = current.File.Name;
                LookUp(0f);
            }
            string progress = (Listing != null) + (current == null ? "" : current.File.Name + current.IsOver + current.IsChecking + current.Percent);
            if (progress == _progress) return;
            _progress = progress;
            ShowStatus();
        }

        private void PressDownload()
        {
            HubFile wanted = Wanted;
            if (Download.IsRunning)
            {
                if (WantedName == Download.Current.File.Name) _paused = Model; // otherwise, the box already has the next one
                Download.Current.Stop();
            }
            else if (wanted != null)
            {
                _paused = null;
                // Somebody who has no model yet wants to use this one, even if they close the window without pressing OK.
                if (Download.Start(Link, wanted, Listing.Commit) && ModSettings.Model.Value.Trim().Length == 0) TrySave(wanted.Name);
            }
            ShowStatus();
        }

        private void LookUp(float seconds) { _nextLookup = Time.unscaledTime + seconds; }

        private void StartAnew()
        {
            StopLookUp();
            _known = null;
            LookUp(0.8f);
            ShowModel();
        }

        /// <summary>
        /// Replaces the name of a model from another server: with the one that was here before, or with nothing as soon as it is
        /// certain that this server doesn't have it. A name that the player has just typed stays.
        /// </summary>
        private void ChangeName(bool isEmpty)
        {
            bool isForeign = _home != null && !string.Equals(_home, Url, StringComparison.OrdinalIgnoreCase);
            string name;
            if ((isForeign || isEmpty) && _names.TryGetValue(Url, out name)) _model.text = name;
            else if (isForeign && _known != null && _known.Models != null && Chosen == null) _model.text = "";
        }

        private void StopLookUp()
        {
            if (_lookup != null) _lookup.Cancel();
            _lookup = null;
        }

        private void Submit()
        {
            string model = BuiltInServer.IsMeantBy(Url) ? BuiltInServer.NameOf(Model) : Model;
            if (Link != null)
            {
                HubFile wanted = Wanted;
                bool paused = Model == _paused;
                model = paused ? WantedName : wanted == null ? null : wanted.Name;
                if (model == null) { OpenModels(); return; } // there is nothing yet that could be saved
                if (!paused)
                {
                    if (Download.IsRunning && Download.Current.File.Name != model) return; // one after the other; the window shows the present one
                    if (!Download.Start(Link, wanted, Listing.Commit)) { ShowStatus(); return; }
                }
            }
            if (TrySave(model)) SettingsWindow.Close();
        }

        private bool TrySave(string model)
        {
            try
            {
                // The settings file can't keep a whole path: the backslashes in it get lost.
                ModSettings.Save(Url, Key, model, _contextSizes[(int)_contextSlider.value], _keepAlive, Thinking, _changeStats.isOn, _streamChat.isOn);
                return true;
            }
            catch (Exception e)
            {
                Plugin.Log.LogWarning("Can't save the settings: " + e.Message);
                ShowStatus(SettingsText.Of("NotSaved", Game.Language), "icon_emoji_44");
                return false;
            }
        }

        // ---- What the window shows ----

        private void ShowTexts()
        {
            foreach (var label in _labels) label.Key.text = SettingsText.Of(label.Value, Game.Language);
            _list.Close();
            ShowModel();
        }

        /// <summary>The line below the model, with the button for the download.</summary>
        private void ShowStatus()
        {
            Download current = Download.Current;
            HubFile wanted = Wanted;
            bool running = Download.IsRunning; // whatever address is in the box, so that it can always be stopped
            bool failed = !running && current != null && wanted != null && current.Error != null && current.File.Name == wanted.Name;
            string button = running ? "Stop" : wanted == null ? null : Download.LinkFor(wanted.Name) != null ? "Continue" : "Download";
            _downloadBox.gameObject.SetActive(button != null);
            _downloadText.gameObject.SetActive(button != null);
            if (button != null) _downloadText.text = SettingsText.Of(button, Game.Language);
            _status.rectTransform.sizeDelta = new Vector2(Width - 30f - (button != null ? DownloadWidth + 10f : 0f), StatusHeight);

            if (running)
            {
                ShowStatus(SettingsText.Of(current.IsChecking ? "HubResuming" : "HubLoading", Game.Language)
                    .Replace("{size}", HubFile.Gigabytes(current.File.Size)).Replace("{percent}", current.Percent.ToString(CultureInfo.InvariantCulture)), "icon_emoji_32");
                return;
            }
            if (Link != null)
            {
                if (failed) ShowStatus(SettingsText.Of(current.Error, Game.Language).Replace("{size}", HubFile.Gigabytes(wanted.Size)), "icon_emoji_44");
                else if (wanted != null) ShowStatus(HubFile.Gigabytes(wanted.Size) + "  " + wanted.Name, "icon_emoji_38");
                else if (Listing == null) ShowStatus(SettingsText.Of("Checking", Game.Language), "icon_emoji_32");
                else ShowStatus(SettingsText.Of(Listing.Error ?? "HubChoose", Game.Language), Listing.Error == null ? "icon_emoji_55" : Listing.Error == "HubOffline" ? "icon_emoji_44" : "icon_emoji_50");
                return;
            }

            ModelInfo model = Chosen;
            string status = "Checking", icon = "icon_emoji_32"; // eyes
            if (_known != null)
            {
                if (_known.NeedsKey) { status = "NeedsKey"; icon = "icon_emoji_50"; }
                else if (_known.Models == null) { status = "NotReachable"; icon = "icon_emoji_44"; }  // tears
                else if (!_known.Models.Any(any => any.CanChat)) { status = _known.Api is BuiltInApi ? "NoFiles" : "NoModels"; icon = "icon_emoji_50"; }
                else if (Model.Length == 0 || model != null && !model.CanChat) { status = "NoModel"; icon = "icon_emoji_55"; } // points up
                else if (model == null) { status = "NotInstalled"; icon = "icon_emoji_50"; }     // thinks
                else { status = Api.IsNear(_known.Api.Url) ? "Ready" : "ReadyOnline"; icon = "icon_emoji_38"; } // heart
            }
            ShowStatus(SettingsText.Of(status, Game.Language), icon);
        }

        /// <summary>The status line, and the controls that depend on what the model is able to do.</summary>
        private void ShowModel()
        {
            if (Chosen != null || Link != null && _home == null) _names[_home = Url] = Model; // names in Ollama can look like links
            ShowStatus();
            ((TMP_Text)_model.placeholder).text = BuiltInServer.IsMeantBy(Url) ? "https://huggingface.co/..." : "";

            ModelInfo model = Chosen;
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
            _keepAliveText.text = CanKeepAlive ? KeepAliveText(_keepAlive) : SettingsText.Of("Keep other", Game.Language);
            _keepAliveBox.interactable = CanKeepAlive;
            _keepAliveText.color = CanKeepAlive ? Widgets.Violet : Widgets.Faded;
            _keepAliveArrow.enabled = CanKeepAlive;
            _thinkingText.text = SettingsText.Of(canThink ? "Think " + Thinking : "Think never", Game.Language);
            _thinkingBox.interactable = canThink;
            _thinkingText.color = canThink ? Widgets.Violet : Widgets.Faded;
            _thinkingArrow.enabled = canThink;
        }

        private void ShowStatus(string text, string icon)
        {
            _status.text = text;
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

        private void OpenAddresses()
        {
            var names = new List<string>();
            var addresses = new List<string>();
            Action<string, string> add = (name, address) => { names.Add(name.Length > 0 ? name + "  " + address : address); addresses.Add(address); };
            if (BuiltInServer.IsInstalled) add("", BuiltInServer.Address);
            add("Ollama", ModSettings.DefaultUrl);
            add("LM Studio", "http://127.0.0.1:1234");
            add("KoboldCpp", "http://127.0.0.1:5001");
            _list.Open((RectTransform)_url.transform, names, addresses.FindIndex(address => string.Equals(address, Url, StringComparison.OrdinalIgnoreCase)), null,
                index => { _url.text = addresses[index]; LookUp(0f); });
        }

        private void OpenModels()
        {
            if (Link != null)
            {
                HubLink link = Link;
                List<HubFile> files = Listing == null || Listing.Error != null ? new List<HubFile>() : Listing.Choices(link);
                _list.Open((RectTransform)_model.transform, HubListing.Labels(files), files.IndexOf(Wanted),
                    files.Count == 0 ? _status.text : null, index => _model.text = link.To(files[index]));
                return;
            }
            var names = new List<string>();
            if (_known != null && _known.Models != null)
                names.AddRange(_known.Models.Where(model => model.CanChat).Select(model => model.Name).OrderBy(name => name, StringComparer.OrdinalIgnoreCase));
            ModelInfo current = Chosen;
            if (names.Count > MostModels) // an online service can have hundreds; what the player has typed narrows them down
            {
                string typed = current == null ? Model : "";
                names = names.Where(name => name.IndexOf(typed, StringComparison.OrdinalIgnoreCase) >= 0).Take(MostModels).ToList();
            }
            List<string> labels = names.ToList(), choices = names.ToList();
            if (BuiltInServer.IsMeantBy(Url))
                foreach (string name in Download.Unfinished())
                {
                    string link = Download.LinkFor(name);
                    if (link == null || names.Contains(name)) continue;
                    labels.Add(name + "   (" + SettingsText.Of("Continue", Game.Language) + ")");
                    choices.Add(link);
                }
            _list.Open((RectTransform)_model.transform, labels, current == null ? -1 : names.IndexOf(current.Name),
                labels.Count == 0 ? _status.text : null, index => _model.text = choices[index]);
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

            Label("Address", 0f, 0f, 370f);
            _url = TextBox("Url", 0f, 26f, 370f, 46f);
            Widgets.AddButton(Arrow(_url.transform).transform, OpenAddresses).transition = Selectable.Transition.None;
            ((TMP_Text)_url.placeholder).text = ModSettings.DefaultUrl;
            Label("Key", 390f, 0f, Width - 390f);
            _key = TextBox("Key", 390f, 26f, Width - 390f, 14f);
            _key.contentType = TMP_InputField.ContentType.Password;
            Label("Model", 0f, 82f, Width);
            _model = TextBox("Model", 0f, 108f, Width, 46f);
            Widgets.AddButton(Arrow(_model.transform).transform, OpenModels).transition = Selectable.Transition.None;
            RectTransform icon = Widgets.Empty("StatusIcon", _body);
            Widgets.Place(icon, 0f, 158f, 20f, 20f);
            _statusIcon = icon.gameObject.AddComponent<Image>();
            _statusIcon.raycastTarget = false;
            _status = Label(null, 30f, 158f, Width - 30f);
            _status.richText = false;
            Widgets.Place(_status.rectTransform, 30f, 167f - StatusHeight / 2f, Width - 30f, StatusHeight);
            _status.overflowMode = TextOverflowModes.Ellipsis;
            _downloadBox = ChoiceBox("Download", Width - DownloadWidth, 154f, DownloadWidth, PressDownload, out _downloadText);
            Destroy(_downloadBox.transform.Find("Arrow").gameObject);
            Widgets.Place((RectTransform)_downloadBox.transform, Width - DownloadWidth, 154f, DownloadWidth, 30f);
            Widgets.Place(_downloadText.rectTransform, Width - DownloadWidth, 160f, DownloadWidth, 18f);
            _downloadText.alignment = TextAlignmentOptions.Capline;
            _model.characterLimit = 1000;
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
            _keepAliveArrow = _keepAliveBox.transform.Find("Arrow").GetComponent<Graphic>();
            Label("Thinking", 290f, 292f, 270f);
            _thinkingBox = ChoiceBox("Thinking", 290f, 318f, 270f, OpenThinking, out _thinkingText);
            _thinkingArrow = _thinkingBox.transform.Find("Arrow").GetComponent<Graphic>();

            _changeStats = CheckBox("Stats", 382f);
            _streamChat = CheckBox("Stream", 422f);

            RectTransform buttons = Widgets.Copy(AppType.ControlPanel, Widgets.Rows + "ButtonRoot", _body);
            Widgets.Place(buttons, (Width - 440f) / 2f, 494f, 440f, 40f);
            Setup(buttons.Find("CloseButton"), "Cancel", SettingsWindow.Close);
            Setup(buttons.Find("ConfirmButton"), "OK", Submit);

            _list = new DropDownList(transform);
        }

        private Toggle CheckBox(string text, float y)
        {
            RectTransform box = Widgets.Copy(AppType.ControlPanel, Widgets.Rows + "WindowSize/ResRoot/max", _body);
            Widgets.Place(box, 15f, y, Width - 15f, 40f); // when it is on, the picture is larger than the box
            var control = box.GetComponent<Toggle>();
            control.group = null;
            control.navigation = Widgets.NoKeys;
            control.onValueChanged = new Toggle.ToggleEvent();
            _labels.Add(box.GetComponentInChildren<TMP_Text>(true), text);
            return control;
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

        private TMP_InputField TextBox(string name, float x, float y, float width, float right)
        {
            RectTransform box = Widgets.Copy(AppType.Login, "Image/InputField (TMP)", _body);
            box.name = name;
            Widgets.Place(box, x, y, width, BoxHeight);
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
