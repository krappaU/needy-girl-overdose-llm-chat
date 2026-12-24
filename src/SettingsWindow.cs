using System.Collections.Generic;
using System.Globalization;
using HarmonyLib;
using NGO;
using ngov3;
using TMPro;
using UniRx;
using UnityEngine;
using UnityEngine.UI;

namespace OllamaJine
{
    /// <summary>
    /// The window with the settings for Ollama. For the game it is one more of its apps, so its window manager takes care of the
    /// title bar, the button in the task bar, sorting, dragging and closing, on the title screen as well as on the desktop.
    /// </summary>
    internal static class SettingsWindow
    {
        /// <summary>The game numbers its apps and texts from 0 to 999. This number stands for the window and for its title.</summary>
        private const int Number = 43110;
        public const AppType App = (AppType)Number;

        private static readonly AccessTools.FieldRef<AppTypeToDataAsset, List<AppTypeToData>> Apps =
            AccessTools.FieldRefAccess<AppTypeToDataAsset, List<AppTypeToData>>("AppList");
        private static readonly AccessTools.FieldRef<StartMenuView, Button> ControlPanelEntry =
            AccessTools.FieldRefAccess<StartMenuView, Button>("_controllPanelButton");
        private static readonly AccessTools.FieldRef<Boot, RectTransform> TitleScreenGear =
            AccessTools.FieldRefAccess<Boot, RectTransform>("openControlPanel");

        private static readonly Color32 GearColor = new Color32(249, 221, 243, 255);

        /// <summary>Opens the window, or brings it to the front if it is open already.</summary>
        public static void Open()
        {
            AddToGame();
            SingletonMonoBehaviour<WindowManager>.Instance.NewWindow(App);
        }

        public static void Close()
        {
            SingletonMonoBehaviour<WindowManager>.Instance.CloseApp(App);
        }

        /// <summary>Whether it is the window the player is using right now.</summary>
        public static bool IsInFront
        {
            get
            {
                var windows = SingletonMonoBehaviour<WindowManager>.Instance;
                IWindow window = windows == null ? null : windows.GetWindowFromApp(App);
                return window != null && window.windowState != WindowState.minimized && window.activeState == ActiveState.Active;
            }
        }

        /// <summary>Adds the window to the game's list of apps and its title to the game's list of texts, unless they are there already.</summary>
        private static void AddToGame()
        {
            List<SystemTextMaster.Param> texts = NgoEx.getSystemTexts();
            string id = Number.ToString(CultureInfo.InvariantCulture); // the game looks for the name of the enum value, and this one has none
            string[] title = SettingsText.All("Title");
            if (!texts.Exists(text => text.Id == id))
                texts.Add(new SystemTextMaster.Param
                {
                    Id = id, BodyJp = title[0], BodyEn = title[1], BodyCn = title[2], BodyKo = title[3], BodyTw = title[4], BodyVn = title[5],
                    BodyFr = title[6], BodyIt = title[7], BodyGe = title[8], BodySp = title[9], BodyRu = title[10]
                });

            AppTypeToData known = LoadAppData.ReadAppContent(App);
            if (known != null && known.InnerContent != null) return;

            // The view must not wake up in this original, only in the copy that the game makes of it for the window.
            var content = new GameObject("OllamaSettings", typeof(RectTransform));
            content.transform.SetParent(Widgets.Workshop, false);
            content.AddComponent<Image>().color = Widgets.Background;
            content.AddComponent<SettingsView>();
            Widgets.Fill((RectTransform)content.transform, 0f);

            List<AppTypeToData> apps = Apps(AccessTools.StaticFieldRefAccess<AppTypeToDataAsset>(typeof(LoadAppData), "app2data"));
            apps.RemoveAll(app => app.appType == App);
            apps.Add(new AppTypeToData(true)
            {
                AppNameJP = "Ollama", AppName = (SystemTextType)Number, appType = App, InnerContent = content,
                FirstWidth = 680f, FirstHeight = 656f, FirstPosX = 378f, FirstPosY = 900f
            });
        }

        /// <summary>A new entry in the start menu, right below the game's own control panel.</summary>
        public static void AddToStartMenu(StartMenuView menu)
        {
            Button original = ControlPanelEntry(menu);
            Button entry = Object.Instantiate(original, original.transform.parent);
            entry.name = "OllamaSettings";
            entry.transform.SetSiblingIndex(original.transform.GetSiblingIndex() + 1);
            entry.onClick = new Button.ButtonClickedEvent();
            entry.onClick.AddListener(delegate
            {
                Open();
                menu.OnHide();
            });
            var label = entry.GetComponentInChildren<TMP_Text>(true);
            SingletonMonoBehaviour<Settings>.Instance.CurrentLanguage
                .Subscribe(language => label.text = SettingsText.Of("Title", language)).AddTo(entry.gameObject);
        }

        /// <summary>A second button next to the gear on the title screen. As a part of the gear, it moves and disappears together with it.</summary>
        public static void AddToTitleScreen(Boot title)
        {
            RectTransform gear = TitleScreenGear(title);
            RectTransform button = Object.Instantiate(gear, Widgets.Workshop);
            button.name = "OllamaSettings";
            Object.DestroyImmediate(button.GetComponent<Shortcut_boot>());
            button.SetParent(gear, false);
            button.anchorMin = button.anchorMax = button.pivot = new Vector2(0.5f, 0.5f);
            button.anchoredPosition = new Vector2(64f, 0f);
            button.sizeDelta = new Vector2(44f, 40f);
            button.GetComponent<Image>().sprite = Bubble();
            var clicked = new Button.ButtonClickedEvent();
            clicked.AddListener(Open);
            button.GetComponent<Button>().onClick = clicked;
        }

        /// <summary>A speech bubble, drawn like the icons on the title screen: ten large pixels high.</summary>
        private static Sprite Bubble()
        {
            string[] rows =
            {
                " ######### ",
                "###########",
                "###########",
                "###########",
                "## ## ## ##",
                "###########",
                "###########",
                " ######### ",
                "   ###     ",
                "   ##      "
            };
            var picture = new Texture2D(rows[0].Length, rows.Length, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point };
            for (int y = 0; y < rows.Length; y++)
                for (int x = 0; x < rows[y].Length; x++)
                    picture.SetPixel(x, rows.Length - 1 - y, rows[y][x] == '#' ? GearColor : Color.clear);
            picture.Apply();
            return Sprite.Create(picture, new Rect(0f, 0f, picture.width, picture.height), new Vector2(0.5f, 0.5f), 1f);
        }
    }
}
