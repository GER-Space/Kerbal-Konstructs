using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace KerbalKonstructs.UIKit
{
    /// <summary>
    /// A small UGUI kit for KSP mods: windows, rows and columns, labels, buttons, tabs, progress bars and scroll lists,
    /// built in code when they're opened (no Unity project, no asset bundle). They look like KSP's own windows: its
    /// UI skin's sprites, its TextMeshPro font, on its dialog canvas (so KSP's UI scale applies).
    ///
    /// Live values are bindings: a label takes a Func&lt;string&gt;, a button a Func&lt;bool&gt; for "enabled", a bar a
    /// Func&lt;float&gt;; the window calls them twice a second (Window.Refresh). Lists rebuild their rows when the set of
    /// items changes (List).
    ///
    /// Moved here from Foothold, for KK and other mods (Foothold uses it from here). Also: tooltips (Tooltip), text
    /// fields (TextField), on/off switches (Switch), two color themes (Theme: Foothold's green, KSP's gold).
    /// </summary>
    public static class Kit
    {
        /// <summary>
        /// The colors of the window being built or refreshed (its Theme, see Window.Theme); Foothold's green outside of
        /// a window
        /// </summary>
        public static Theme Current = Theme.Green;

        /// <summary>The colors of the current theme (Current)</summary>
        public static class Colors
        {
            public static Color Accent => Current.Accent;
            public static Color Text => Current.Text;
            public static Color Muted => Current.Muted;
            public static Color Warn => Current.Warn;
            public static Color Caution => Current.Caution;
            public static Color Good => Current.Good;
            public static Color Info => Current.Info;
            public static Color Panel => Current.Panel;
            public static Color Row => Current.Row;
            public static Color Track => Current.Track;
            public static Color Selected => Current.Selected;
        }

        public static Color Hex(string hex)
        {
            ColorUtility.TryParseHtmlString("#" + hex, out Color color);
            return color;
        }

        public static string RichHex(Color color) => "#" + ColorUtility.ToHtmlStringRGB(color);

        public static UISkinDef Skin => UISkinManager.defaultSkin;
        public static TMP_FontAsset Font => UISkinManager.TMPFont;

        /// <summary>KSP's dialog canvas: its windows follow KSP's UI scale</summary>
        public static Transform CanvasRoot => KSP.UI.UIMasterController.Instance != null ? KSP.UI.UIMasterController.Instance.dialogCanvas.transform : null;
        public static float CanvasScale => KSP.UI.UIMasterController.Instance != null ? KSP.UI.UIMasterController.Instance.dialogCanvas.scaleFactor : 1f;

        // ------------------------------------------------------------------------------------------- building blocks

        public static RectTransform NewRect(string name, Transform parent)
        {
            GameObject go = new GameObject(name, typeof(RectTransform)) { layer = 5 };
            RectTransform rect = (RectTransform)go.transform;
            rect.SetParent(parent, false);
            return rect;
        }

        /// <summary>A sliced sprite of KSP's skin (or a plain color without one)</summary>
        public static Image Background(RectTransform rect, Sprite sprite, Color color)
        {
            Image image = rect.gameObject.AddComponent<Image>();
            image.sprite = sprite;
            image.type = sprite != null ? Image.Type.Sliced : Image.Type.Simple;
            image.color = color;
            return image;
        }

        public static LayoutElement Size(Component component, float width = -1f, float height = -1f, float flexWidth = -1f, float flexHeight = -1f)
        {
            LayoutElement layout = component.gameObject.GetComponent<LayoutElement>() ?? component.gameObject.AddComponent<LayoutElement>();
            // a fixed size doesn't grow (a layout group would pass on its children's flexible size otherwise)
            if (width >= 0f) { layout.preferredWidth = width; layout.minWidth = width; if (flexWidth < 0f) layout.flexibleWidth = 0f; }
            if (height >= 0f) { layout.preferredHeight = height; layout.minHeight = height; if (flexHeight < 0f) layout.flexibleHeight = 0f; }
            if (flexWidth >= 0f) { layout.flexibleWidth = flexWidth; }
            if (flexHeight >= 0f) { layout.flexibleHeight = flexHeight; }
            return layout;
        }

        /// <summary>A column: children top to bottom, as wide as the column</summary>
        public static RectTransform Column(Transform parent, float spacing = 6f, int padding = 0, string name = "Column")
        {
            RectTransform rect = NewRect(name, parent);
            VerticalLayoutGroup layout = rect.gameObject.AddComponent<VerticalLayoutGroup>();
            layout.spacing = spacing;
            layout.padding = new RectOffset(padding, padding, padding, padding);
            layout.childControlWidth = true;
            layout.childControlHeight = true;
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = false;
            return rect;
        }

        /// <summary>A row: children left to right, vertically centered</summary>
        public static RectTransform Row(Transform parent, float spacing = 8f, int padX = 0, int padY = 0, string name = "Row")
        {
            RectTransform rect = NewRect(name, parent);
            HorizontalLayoutGroup layout = rect.gameObject.AddComponent<HorizontalLayoutGroup>();
            layout.spacing = spacing;
            layout.padding = new RectOffset(padX, padX, padY, padY);
            layout.childAlignment = TextAnchor.MiddleLeft;
            layout.childControlWidth = true;
            layout.childControlHeight = true;
            layout.childForceExpandWidth = false;
            layout.childForceExpandHeight = false;
            return rect;
        }

        /// <summary>A row on a dark rounded panel (a list row, a card)</summary>
        public static RectTransform PanelRow(Transform parent, float spacing = 10f)
        {
            RectTransform row = Row(parent, spacing, 10, 6, "PanelRow");
            Background(row, Skin?.box?.normal?.background, Colors.Row);
            LayoutElement layout = row.gameObject.AddComponent<LayoutElement>();
            layout.minHeight = 34f;        // grows with wrapped text
            return row;
        }

        /// <summary>Takes up the room left in a row</summary>
        public static RectTransform Spacer(Transform parent)
        {
            RectTransform rect = NewRect("Spacer", parent);
            Size(rect, flexWidth: 1f);
            return rect;
        }

        public static TextMeshProUGUI Label(Transform parent, string text, float size = 13f, Color? color = null, bool bold = false,
            float width = -1f, bool flex = false, TextAlignmentOptions align = TextAlignmentOptions.MidlineLeft)
        {
            RectTransform rect = NewRect("Label", parent);
            TextMeshProUGUI label = rect.gameObject.AddComponent<TextMeshProUGUI>();
            label.font = Font;
            label.fontSize = size;
            label.color = color ?? Colors.Text;
            label.fontStyle = bold ? FontStyles.Bold : FontStyles.Normal;
            label.richText = true;
            label.enableWordWrapping = true;
            label.alignment = align;
            label.raycastTarget = false;
            label.text = text;
            if (flex)
            {
                // takes what's left of the row and wraps there, instead of pushing the rest out
                Size(label, width: 0f, flexWidth: 1f);
            }
            else if (width >= 0f)
            {
                Size(label, width: width);
            }
            return label;
        }

        /// <summary>A label whose text comes from a binding</summary>
        public static TextMeshProUGUI Label(Transform parent, Bindings bindings, Func<string> text, float size = 13f, Color? color = null,
            bool bold = false, float width = -1f, bool flex = false)
        {
            TextMeshProUGUI label = Label(parent, text(), size, color, bold, width, flex);
            bindings.Add(() => label.text = text());
            return label;
        }

        public static TextMeshProUGUI Heading(Transform parent, string text) => Label(parent, text, 14f, Colors.Accent, true);

        /// <summary>A button in KSP's style; enabled (optional) is a binding</summary>
        public static Button Button(Transform parent, string text, Action onClick, Bindings bindings = null, Func<bool> enabled = null,
            float width = -1f, float height = 28f)
        {
            RectTransform rect = NewRect("Button", parent);
            UIStyle style = Skin?.button;
            Image image = Background(rect, style?.normal?.background, Color.white);
            Button button = rect.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            if (style?.highlight?.background != null)
            {
                button.transition = Selectable.Transition.SpriteSwap;
                button.spriteState = new SpriteState
                {
                    highlightedSprite = style.highlight.background,
                    pressedSprite = style.active?.background ?? style.highlight.background,
                    disabledSprite = style.disabled?.background ?? style.normal.background
                };
            }
            button.onClick.AddListener(() => onClick());
            TextMeshProUGUI label = Label(rect, text, 12f, align: TextAlignmentOptions.Center);
            label.enableWordWrapping = false;
            RectTransform labelRect = label.rectTransform;
            labelRect.anchorMin = Vector2.zero;
            labelRect.anchorMax = Vector2.one;
            labelRect.offsetMin = new Vector2(8f, 0f);
            labelRect.offsetMax = new Vector2(-8f, 0f);
            float preferred = width >= 0f ? width : Mathf.Max(60f, label.GetPreferredValues(text).x + 20f);
            Size(button, width: preferred, height: height);
            if (enabled != null && bindings != null)
            {
                bindings.Add(() =>
                {
                    bool on = enabled();
                    button.interactable = on;
                    label.color = on ? Colors.Text : Colors.Muted;
                });
            }
            return button;
        }

        /// <summary>A button whose text comes from a binding (keeps its size)</summary>
        public static Button Button(Transform parent, Bindings bindings, Func<string> text, Action onClick, Func<bool> enabled = null, float width = 80f)
        {
            Button button = Button(parent, text(), onClick, bindings, enabled, width);
            TextMeshProUGUI label = button.GetComponentInChildren<TextMeshProUGUI>();
            bindings.Add(() => label.text = text());
            return button;
        }

        /// <summary>A progress bar; value (0..1) is a binding</summary>
        public static RectTransform Bar(Transform parent, Bindings bindings, Func<float> value, Color color, float width = -1f)
        {
            RectTransform track = NewRect("Bar", parent);
            Background(track, null, Colors.Track);
            Size(track, width: width, height: 8f, flexWidth: width < 0f ? 1f : -1f);
            RectTransform fill = NewRect("Fill", track);
            Background(fill, null, color);
            fill.anchorMin = Vector2.zero;
            fill.pivot = new Vector2(0f, 0.5f);
            fill.offsetMin = Vector2.zero;
            fill.offsetMax = Vector2.zero;
            Action update = () => fill.anchorMax = new Vector2(Mathf.Clamp01(value()), 1f);
            update();
            bindings.Add(update);
            return track;
        }

        /// <summary>
        /// A scrolling area; returns its content column. With bindings it is as tall as its content up to height
        /// (shrinks with a short list), else always height.
        /// </summary>
        public static RectTransform Scroll(Transform parent, float height, float spacing = 6f, Bindings bindings = null, float minHeight = 60f)
        {
            RectTransform view = NewRect("Scroll", parent);
            LayoutElement viewSize = Size(view, height: height, flexWidth: 1f);
            ScrollRect scroll = view.gameObject.AddComponent<ScrollRect>();
            scroll.horizontal = false;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = 30f;

            RectTransform viewport = NewRect("Viewport", view);
            viewport.anchorMin = Vector2.zero;
            viewport.anchorMax = Vector2.one;
            viewport.offsetMin = Vector2.zero;
            viewport.offsetMax = new Vector2(-12f, 0f);
            viewport.gameObject.AddComponent<RectMask2D>();
            viewport.gameObject.AddComponent<ScrollCulling>();
            Background(viewport, null, new Color(0f, 0f, 0f, 0.001f));     // catches the wheel over gaps

            RectTransform content = Column(viewport, spacing, 0, "Content");
            content.anchorMin = new Vector2(0f, 1f);
            content.anchorMax = new Vector2(1f, 1f);
            content.pivot = new Vector2(0.5f, 1f);
            content.offsetMin = Vector2.zero;
            content.offsetMax = Vector2.zero;
            ContentSizeFitter fitter = content.gameObject.AddComponent<ContentSizeFitter>();
            fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            RectTransform bar = NewRect("Scrollbar", view);
            bar.anchorMin = new Vector2(1f, 0f);
            bar.anchorMax = Vector2.one;
            bar.pivot = new Vector2(1f, 0.5f);
            bar.sizeDelta = new Vector2(8f, 0f);
            Background(bar, null, Colors.Track);
            Scrollbar scrollbar = bar.gameObject.AddComponent<Scrollbar>();
            scrollbar.direction = Scrollbar.Direction.BottomToTop;
            RectTransform handle = NewRect("Handle", bar);
            handle.offsetMin = Vector2.zero;
            handle.offsetMax = Vector2.zero;
            scrollbar.handleRect = handle;
            scrollbar.targetGraphic = Background(handle, null, Colors.Muted);

            if (bindings != null)
            {
                bindings.Add(() =>
                {
                    float wanted = Mathf.Clamp(LayoutUtility.GetPreferredHeight(content), minHeight, height);
                    if (Mathf.Abs(viewSize.preferredHeight - wanted) > 1f)
                    {
                        viewSize.preferredHeight = viewSize.minHeight = wanted;
                    }
                });
            }
            scroll.viewport = viewport;
            scroll.content = content;
            scroll.verticalScrollbar = scrollbar;
            scroll.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.AutoHide;
            return content;
        }

        /// <summary>
        /// A picture (a texture, e.g. a model render), cropped to fill width × height from the middle; without a
        /// texture an empty dark box
        /// </summary>
        public static RawImage Picture(Transform parent, Texture texture, float width, float height)
        {
            RectTransform rect = NewRect("Picture", parent);
            RawImage image = rect.gameObject.AddComponent<RawImage>();
            image.texture = texture;
            image.color = texture != null ? Color.white : Colors.Track;
            image.raycastTarget = false;
            if (texture != null && texture.width > 0 && texture.height > 0)
            {
                float aspect = width / height, source = (float)texture.width / texture.height;
                image.uvRect = aspect >= source
                    ? new Rect(0f, (1f - source / aspect) / 2f, 1f, source / aspect)
                    : new Rect((1f - aspect / source) / 2f, 0f, aspect / source, 1f);
            }
            Size(image, width: width, height: height);
            return image;
        }

        // ------------------------------------------------------------------------------------- tooltips and input

        /// <summary>A tooltip on a button, label, picture or row: shown after a moment with the mouse over it, next to the mouse</summary>
        public static void Tooltip(Component target, string text)
        {
            Tooltip(target, () => text);
        }

        /// <summary>A tooltip whose text comes from a function, asked when it's shown (empty: no tooltip)</summary>
        public static void Tooltip(Component target, Func<string> text)
        {
            if (target == null || text == null)
            {
                return;
            }
            Graphic graphic = target.GetComponent<Graphic>();
            if (graphic != null)
            {
                // labels and pictures don't take the mouse by themselves
                graphic.raycastTarget = true;
            }
            else
            {
                // a row or column: a clear image takes the mouse
                Background((RectTransform)target.transform, null, new Color(0f, 0f, 0f, 0.001f));
            }
            KitTooltip tooltip = target.gameObject.GetComponent<KitTooltip>() ?? target.gameObject.AddComponent<KitTooltip>();
            tooltip.text = text;
        }

        /// <summary>
        /// A text field in KSP's style. get is shown while the field isn't being edited (a binding); set gets the text
        /// when the edit ends (Enter or a click elsewhere), with live on each key press. While it has the focus KSP's
        /// keys are locked (in the editors also the editor's), so typing doesn't stage, switch the map or pick parts.
        /// </summary>
        public static TMP_InputField TextField(Transform parent, Bindings bindings, Func<string> get, Action<string> set,
            float width = -1f, string placeholder = null, bool live = false, float height = 24f,
            TMP_InputField.ContentType contentType = TMP_InputField.ContentType.Standard)
        {
            RectTransform rect = NewRect("TextField", parent);
            // made inactive and switched on when it's set up (the input field needs its parts when it wakes up)
            rect.gameObject.SetActive(false);
            Image background = Background(rect, Skin?.textField?.normal?.background, Color.white);
            if (width >= 0f)
            {
                Size(rect, width: width, height: height);
            }
            else
            {
                Size(rect, height: height, flexWidth: 1f);
            }

            RectTransform area = NewRect("Text Area", rect);
            area.anchorMin = Vector2.zero;
            area.anchorMax = Vector2.one;
            area.offsetMin = new Vector2(6f, 2f);
            area.offsetMax = new Vector2(-6f, -2f);
            area.gameObject.AddComponent<RectMask2D>();
            TextMeshProUGUI hint = FieldText(area, placeholder ?? string.Empty, Colors.Muted, FontStyles.Italic);
            TextMeshProUGUI text = FieldText(area, string.Empty, Colors.Text, FontStyles.Normal);

            TMP_InputField field = rect.gameObject.AddComponent<TMP_InputField>();
            field.textViewport = area;
            field.textComponent = text;
            field.placeholder = hint;
            field.fontAsset = Font;
            field.pointSize = 12f;
            field.targetGraphic = background;
            field.lineType = TMP_InputField.LineType.SingleLine;
            field.contentType = contentType;
            field.caretColor = Colors.Text;
            field.text = get() ?? string.Empty;
            if (live)
            {
                field.onValueChanged.AddListener(value => set(value));
            }
            field.onEndEdit.AddListener(value => set(value));
            rect.gameObject.AddComponent<KitInputLock>();
            rect.gameObject.SetActive(true);
            if (bindings != null)
            {
                bindings.Add(() =>
                {
                    if (!field.isFocused)
                    {
                        string now = get() ?? string.Empty;
                        if (field.text != now)
                        {
                            field.text = now;
                        }
                    }
                });
            }
            return field;
        }

        /// <summary>The text and the placeholder of a text field: as large as its area, left and centered</summary>
        private static TextMeshProUGUI FieldText(RectTransform area, string text, Color color, FontStyles style)
        {
            TextMeshProUGUI label = Label(area, text, 12f, color);
            label.fontStyle = style;
            label.enableWordWrapping = false;
            label.overflowMode = TextOverflowModes.Overflow;
            RectTransform rect = label.rectTransform;
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
            // made while the field is hidden: TextMesh Pro puts the alignment back to top left when it wakes up
            label.gameObject.AddComponent<Modules.KKTextAlignment>().alignment = TextAlignmentOptions.MidlineLeft;
            return label;
        }

        /// <summary>
        /// An on/off switch with a label; a click anywhere on it switches. get is a binding, set gets the new state.
        /// </summary>
        public static RectTransform Switch(Transform parent, Bindings bindings, string label, Func<bool> get, Action<bool> set, float labelWidth = -1f)
        {
            Theme theme = Current;
            RectTransform row = Row(parent, 8f, 0, 0, "Switch");
            Image catcher = Background(row, null, new Color(0f, 0f, 0f, 0.001f));
            RectTransform track = NewRect("Track", row);
            Image trackImage = Background(track, Skin?.box?.normal?.background, theme.Track);
            Size(track, width: 34f, height: 18f);
            RectTransform knob = NewRect("Knob", track);
            Background(knob, Skin?.button?.normal?.background, Color.white);
            knob.sizeDelta = new Vector2(16f, 16f);
            Label(row, label, 12f, width: labelWidth, flex: labelWidth < 0f);
            Button button = row.gameObject.AddComponent<Button>();
            button.targetGraphic = catcher;
            button.transition = Selectable.Transition.None;
            Action update = () =>
            {
                bool on = get();
                knob.anchorMin = knob.anchorMax = knob.pivot = new Vector2(on ? 1f : 0f, 0.5f);
                knob.anchoredPosition = new Vector2(on ? -1f : 1f, 0f);
                trackImage.color = on ? new Color(theme.Accent.r * 0.75f, theme.Accent.g * 0.75f, theme.Accent.b * 0.75f, 1f) : theme.Track;
            };
            button.onClick.AddListener(() =>
            {
                set(!get());
                update();
            });
            update();
            if (bindings != null)
            {
                bindings.Add(update);
            }
            return row;
        }

        /// <summary>Removes all children of a container (a list being rebuilt)</summary>
        public static void Clear(Transform container)
        {
            for (int i = container.childCount - 1; i >= 0; i--)
            {
                GameObject child = container.GetChild(i).gameObject;
                child.SetActive(false);
                UnityEngine.Object.Destroy(child);
            }
        }


        /// <summary>
        /// Keeps the rows of a scroll area visible. Unity 2019.4's RectMask2D only looks again whether a graphic is
        /// inside the area when it notices that the graphic moved. It misses moves when the content is built, laid out
        /// and scrolled within one frame (Window.Rebuild): rows that were outside for a moment stayed invisible. Later
        /// Unity versions check every graphic every frame, as this does.
        /// </summary>
        private class ScrollCulling : MonoBehaviour
        {
            private static readonly List<MaskableGraphic> graphics = new List<MaskableGraphic>();
            private RectMask2D mask;

            private void Awake() => mask = GetComponent<RectMask2D>();

            private void LateUpdate()
            {
                Rect area = mask.canvasRect;
                if (area.width <= 0f || area.height <= 0f)
                {
                    return;
                }
                GetComponentsInChildren(false, graphics);
                foreach (MaskableGraphic graphic in graphics)
                {
                    if (graphic.gameObject != gameObject)
                    {
                        graphic.Cull(area, true);
                    }
                }
                graphics.Clear();
            }
        }
    }
}
