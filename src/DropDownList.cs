using System;
using System.Collections.Generic;
using ngov3;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace OllamaJine
{
    /// <summary>A list to choose from. It lies on top of the window's other controls and closes as soon as the player clicks elsewhere.</summary>
    internal sealed class DropDownList
    {
        private const float MaxHeight = 298f, Bar = 20f, Padding = 12f;
        private readonly RectTransform _window;
        private RectTransform _list;

        public DropDownList(Transform window) { _window = (RectTransform)window; }

        public bool IsOpen { get { return _list != null; } }

        public void Close()
        {
            if (_list != null) Object.Destroy(_list.gameObject);
            _list = null;
        }

        /// <param name="note">If there is nothing to choose from: the reason.</param>
        public void Open(RectTransform box, IList<string> items, int chosen, string note, Action<int> pick)
        {
            Close();
            _list = Widgets.Empty("List", _window);
            Widgets.Fill(_list, 0f);
            // Catches the clicks next to the list. It must not be a parent of the list: clicks on the scroll bar would end up here.
            RectTransform elsewhere = Widgets.Empty("Elsewhere", _list);
            Widgets.Fill(elsewhere, 0f);
            elsewhere.gameObject.AddComponent<Image>().color = Color.clear;
            Widgets.AddButton(elsewhere, Close).transition = Selectable.Transition.None;

            RectTransform frame = Widgets.Empty("Frame", _list);
            frame.gameObject.AddComponent<Image>().color = Widgets.Violet;
            RectTransform paper = Widgets.Empty("Paper", frame);
            Widgets.Fill(paper, Widgets.Frame);
            paper.gameObject.AddComponent<Image>();
            RectTransform view = Widgets.Empty("View", paper);
            Widgets.Fill(view, 0f);
            view.gameObject.AddComponent<RectMask2D>();
            RectTransform rows = Widgets.Empty("Rows", view);

            var labels = new List<TMP_Text>();
            for (int i = 0; i < items.Count; i++)
            {
                int index = i;
                TMP_Text label = Row(rows, items[i], i == chosen ? Widgets.Pink : Widgets.Violet);
                Button row = Widgets.AddButton(label.transform.parent, delegate { Close(); pick(index); });
                ColorBlock colors = row.colors;
                colors.normalColor = colors.selectedColor = Color.white;
                colors.highlightedColor = Widgets.Hovered;
                colors.pressedColor = Widgets.Pressed;
                colors.fadeDuration = 0f;
                row.colors = colors;
                labels.Add(label);
            }
            if (note != null) labels.Add(Row(rows, note, Widgets.Faded));

            float width = box.rect.width, full = Arrange(rows, labels, width - 2f * Widgets.Frame);
            bool scrolls = full > MaxHeight;
            if (scrolls) full = Arrange(rows, labels, width - 2f * Widgets.Frame - Bar);

            // The list opens downwards if it fits into the window there, otherwise upwards.
            float height = Mathf.Min(full, MaxHeight) + 2f * Widgets.Frame;
            Vector2 corner = _list.InverseTransformPoint(box.TransformPoint(box.rect.min));
            corner -= new Vector2(_list.rect.xMin, _list.rect.yMax);
            float top = -corner.y - Widgets.Frame;
            if (top + height > _list.rect.height) top += 2f * Widgets.Frame - box.rect.height - height;
            Widgets.Place(frame, corner.x, top, width, height);
            if (!scrolls) return;

            view.offsetMax -= new Vector2(Bar, 0f);
            RectTransform bar = Widgets.Copy(AppType.ManualHaishin, "Body/AnimationInputScroll/Scrollbar Vertical", paper);
            bar.offsetMin = new Vector2(-Bar, 0f);
            bar.offsetMax = Vector2.zero;
            var scroll = view.gameObject.AddComponent<ScrollRect>();
            scroll.viewport = view;
            scroll.content = rows;
            scroll.horizontal = false;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.inertia = false;
            scroll.scrollSensitivity = 36f;
            scroll.verticalScrollbar = bar.GetComponent<Scrollbar>();
            scroll.verticalScrollbar.navigation = Widgets.NoKeys;
            if (chosen < 0) return;
            var current = (RectTransform)labels[chosen].transform.parent; // start where the current choice is
            float above = -current.anchoredPosition.y - (MaxHeight - current.rect.height) / 2f;
            rows.anchoredPosition = new Vector2(0f, Mathf.Clamp(above, 0f, full - MaxHeight));
        }

        /// <summary>Puts the rows below each other and returns how high they are together. Long names take more than one line.</summary>
        private static float Arrange(RectTransform rows, List<TMP_Text> labels, float width)
        {
            float y = 0f;
            foreach (TMP_Text label in labels)
            {
                bool oneLine = label.GetPreferredValues(label.text).x <= width - 2f * Padding;
                label.alignment = oneLine ? TextAlignmentOptions.CaplineLeft : TextAlignmentOptions.Left;
                float height = 16f + (oneLine ? 20f : Mathf.Round(label.GetPreferredValues(label.text, width - 2f * Padding, 1000f).y));
                Widgets.Place((RectTransform)label.transform.parent, 0f, y, width, height);
                y += height;
            }
            Widgets.Place(rows, 0f, 0f, width, y);
            return y;
        }

        private static TMP_Text Row(Transform rows, string text, Color32 color)
        {
            RectTransform row = Widgets.Empty("Row", rows);
            row.gameObject.AddComponent<Image>();
            RectTransform label = Widgets.Copy(AppType.ControlPanel, Widgets.Text, row);
            Widgets.Fill(label, 0f);
            var control = label.GetComponent<TMP_Text>();
            control.margin = new Vector4(Padding, 0f, Padding, 0f);
            control.raycastTarget = false;
            control.richText = false;
            control.color = color;
            control.text = text;
            return control;
        }
    }
}
