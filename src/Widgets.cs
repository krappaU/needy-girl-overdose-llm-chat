using System;
using ngov3;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace OllamaJine
{
    /// <summary>Copies of the controls in the game's own windows, and what is needed to arrange them.</summary>
    internal static class Widgets
    {
        public static readonly Color32 Background = new Color32(253, 241, 255, 255), Violet = new Color32(77, 35, 207, 255),
            Pink = new Color32(226, 74, 194, 255), Hovered = new Color32(247, 219, 251, 255), Pressed = new Color32(205, 236, 253, 255),
            Faded = new Color32(77, 35, 207, 110);
        private static readonly Color32 Line = new Color32(190, 170, 240, 255), LineHovered = new Color32(150, 120, 230, 255),
            LineDisabled = new Color32(222, 212, 245, 255);

        public const float Frame = 2f;
        public const string Rows = "Body/Stuff/"; // where the game's control panel has its controls
        public const string Text = Rows + "BGM/BGMText";

        /// <summary>Without this, the arrow keys and WASD would jump from one control to the next.</summary>
        public static readonly Navigation NoKeys = new Navigation { mode = Navigation.Mode.None };

        private static Transform _workshop;

        /// <summary>An inactive place that survives scene changes. Copies made in here don't wake up before they are ready.</summary>
        public static Transform Workshop
        {
            get
            {
                if (_workshop != null) return _workshop;
                var place = new GameObject("OllamaJine workshop");
                place.SetActive(false);
                Object.DontDestroyOnLoad(place);
                return _workshop = place.transform;
            }
        }

        /// <summary>A part of one of the game's windows. This is the original: don't change it.</summary>
        public static Transform Part(AppType app, string path)
        {
            Transform part = LoadAppData.ReadAppContent(app).InnerContent.transform.Find(path);
            if (part == null) throw new MissingMemberException("The game's window " + app + " has no part " + path);
            return part;
        }

        /// <summary>Copies such a part, without the scripts that would put the game's own text back into it.</summary>
        public static RectTransform Copy(AppType app, string path, Transform parent)
        {
            Transform copy = Object.Instantiate(Part(app, path), Workshop);
            foreach (LabelLangChanger script in copy.GetComponentsInChildren<LabelLangChanger>(true)) Object.DestroyImmediate(script);
            foreach (TMPStencilSetter script in copy.GetComponentsInChildren<TMPStencilSetter>(true)) Object.DestroyImmediate(script);
            copy.gameObject.SetActive(true);
            copy.SetParent(parent, false);
            return (RectTransform)copy;
        }

        public static RectTransform Empty(string name, Transform parent)
        {
            var rect = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
            rect.gameObject.layer = parent.gameObject.layer;
            rect.SetParent(parent, false);
            return rect;
        }

        public static Button AddButton(Transform area, Action pressed)
        {
            var button = area.gameObject.AddComponent<Button>();
            button.navigation = NoKeys;
            button.onClick.AddListener(delegate { pressed(); });
            return button;
        }

        /// <summary>White paper with a thin line around it that gets darker when the control is in use.</summary>
        public static void Outline(RectTransform box, Selectable control)
        {
            var line = box.GetComponent<Image>();
            line.enabled = true;
            line.sprite = null;
            line.color = Color.white;
            RectTransform paper = Empty("Paper", box);
            paper.SetAsFirstSibling();
            Fill(paper, Frame);
            var white = paper.gameObject.AddComponent<Image>();
            white.raycastTarget = false;
            control.targetGraphic = line;
            control.transition = Selectable.Transition.ColorTint;
            ColorBlock colors = control.colors;
            colors.normalColor = Line;
            colors.highlightedColor = LineHovered;
            colors.pressedColor = Violet;
            colors.selectedColor = control is TMP_InputField ? Violet : Line;
            colors.disabledColor = LineDisabled;
            colors.colorMultiplier = 1f;
            colors.fadeDuration = 0f;
            control.colors = colors;
        }

        /// <summary>Makes something as large as its parent, less an edge.</summary>
        public static void Fill(RectTransform rect, float edge)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = new Vector2(edge, edge);
            rect.offsetMax = new Vector2(-edge, -edge);
        }

        /// <summary>Puts something at a place that is measured from the upper left corner, like in a drawing program.</summary>
        public static void Place(RectTransform rect, float x, float y, float width, float height)
        {
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0f, 1f);
            rect.anchoredPosition = new Vector2(x, -y);
            rect.sizeDelta = new Vector2(width, height);
        }
    }
}
