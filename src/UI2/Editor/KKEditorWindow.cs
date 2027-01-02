using KerbalKonstructs.Core;
using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

namespace KerbalKonstructs.UI2
{
    /// <summary>
    /// Base class for the KK editor windows. The window itself is a KKWindowFrame (spawning, the "-KK-  title  X"
    /// bar, the saved window position, dragging to the screen border, tooltips, switches and repeat buttons, reload,
    /// a safe per-frame update); this class adds the rows the editors share (number field with
    /// &lt;&lt; &lt; &gt; &gt;&gt;, on/off switch, choice buttons, increment buttons).
    /// Subclasses fill CreateContent() and react to OnUpdate() (called every frame while the window is open).
    /// </summary>
    public abstract class KKEditorWindow
    {
        private KKWindowFrame frame;

        /// <summary>The window's frame, made when it is first needed (it reads the subclass' name, title, ...)</summary>
        private KKWindowFrame Frame
        {
            get
            {
                if (frame == null)
                {
                    frame = new KKWindowFrame(new WindowSpec
                    {
                        Name = WindowName,
                        Brand = WindowBrand,
                        TitleText = delegate { return WindowTitle; },
                        Width = WindowWidth,
                        DefaultPosition = DefaultPosition,
                    }, delegate (List<DialogGUIBase> list) { content = list; shownItems.Clear(); shownConditions.Clear(); CreateContent(); });
                    frame.OnUpdate = OnUpdate;
                    frame.OnCloseButton = OnCloseButton;
                    frame.OnBuilt = delegate { RefreshVisibility(); OnBuilt(); };
                    // through Close(): subclasses clean up there
                    frame.OnUpdateFailed = Close;
                }
                return frame;
            }
        }

        /// <summary>The open dialog, null while the window is closed</summary>
        protected PopupDialog dialog => frame != null ? frame.Dialog : null;

        /// <summary>The rows of the window while CreateContent() adds them</summary>
        protected List<DialogGUIBase> content;

        // shared sizes, so all editors line up the same
        protected const float itemHeight = 23f;
        protected const float smallButton = 30f;
        protected const float numberWidth = 75f;
        protected const float labelWidth = 120f;

        /// <summary>Name for the saved window position</summary>
        protected abstract string WindowName { get; }

        /// <summary>Text in the title bar</summary>
        protected abstract string WindowTitle { get; }

        /// <summary>The mod's mark at the left of the title bar, "-KK-" for KK's windows (another mod's subclass sets its own)</summary>
        protected virtual string WindowBrand => "-KK-";

        protected virtual float WindowWidth => 340f;

        /// <summary>Normalized screen position used when no position was saved yet</summary>
        protected virtual Vector2 DefaultPosition => new Vector2(0.75f, 0.5f);

        /// <summary>Adds the rows of the window to content</summary>
        protected abstract void CreateContent();

        /// <summary>Called every frame while the window is open</summary>
        protected virtual void OnUpdate() { }

        /// <summary>Called after the window was built (opened or rebuilt), e.g. for UI added to KSP's controls</summary>
        protected virtual void OnBuilt() { }

        /// <summary>What the red X in the title bar does</summary>
        protected virtual void OnCloseButton()
        {
            Close();
        }

        /// <summary>Closes the window. Subclasses that clean up override this and call DismissDialog().</summary>
        public virtual void Close()
        {
            DismissDialog();
        }

        public bool IsOpen()
        {
            return frame != null && frame.IsOpen;
        }


        #region Window handling

        /// <summary>
        /// Opens the window, or builds it again if it is open (e.g. for another selection)
        /// </summary>
        protected void Build()
        {
            // the width can follow the content (e.g. the texture picker's columns)
            Frame.Spec.Width = WindowWidth;
            if (Frame.IsOpen)
            {
                Frame.Reload();
            }
            else
            {
                Frame.Open();
            }
        }


        /// <summary>
        /// Closes the window (saves its position); subclasses' Close() calls this after cleaning up
        /// </summary>
        protected void DismissDialog()
        {
            if (frame != null)
            {
                frame.Close();
            }
        }


        /// <summary>
        /// Rebuilds the window, e.g. when rows appear or disappear
        /// </summary>
        protected void Reload()
        {
            if (frame != null)
            {
                frame.Reload();
            }
        }

        #endregion


        #region Row helpers

        protected void Separator()
        {
            content.Add(new DialogGUISpace(4f));
        }


        protected static DialogGUILabel Label(string text)
        {
            return new DialogGUILabel(text, KKStyle.whiteLabel);
        }


        protected static DialogGUILabel Label(Func<string> text)
        {
            return new DialogGUILabel(text, KKStyle.whiteLabel);
        }


        protected static DialogGUILabel GoldLabel(Func<string> text)
        {
            return new DialogGUILabel(text, KKStyle.goldLabel);
        }


        /// <summary>
        /// A text field that shows getValue() and calls setValue() when you press Enter or leave the field
        /// (KSP's DialogGUITextInput reports the text on end of edit; while the field has no focus it shows getValue())
        /// </summary>
        protected static DialogGUIBase TextField(Func<string> getValue, Action<string> setValue, int maxLength, float width)
        {
            DialogGUITextInput input = new DialogGUITextInput(getValue(), false, maxLength, delegate (string s) { setValue(s); return s; }, getValue, TMPro.TMP_InputField.ContentType.Standard, itemHeight);
            return new DialogGUIHorizontalLayout(width, itemHeight, 0f, new RectOffset(), TextAnchor.MiddleLeft, input);
        }


        /// <summary>
        /// A text field for several lines of text
        /// </summary>
        protected static DialogGUIBase TextArea(Func<string> getValue, Action<string> setValue, float width, float height)
        {
            DialogGUITextInput input = new DialogGUITextInput(getValue(), true, 2000, delegate (string s) { setValue(s); return s; }, getValue, TMPro.TMP_InputField.ContentType.Standard, height);
            return new DialogGUIHorizontalLayout(width, height, 0f, new RectOffset(), TextAnchor.UpperLeft, input);
        }


        /// <summary>
        /// label ............ [text field]
        /// </summary>
        protected static DialogGUIBase TextRow(string label, Func<string> getValue, Action<string> setValue, int maxLength, float width, string unit = null)
        {
            List<DialogGUIBase> row = new List<DialogGUIBase>
            {
                Label(label),
                new DialogGUIFlexibleSpace(),
                TextField(getValue, setValue, maxLength, width)
            };
            if (unit != null)
            {
                row.Add(Label(unit));
            }
            return new DialogGUIHorizontalLayout(row.ToArray());
        }


        /// <summary>
        /// label ............ &lt;&lt; (hold)  &lt;  &gt;  &gt;&gt; (hold)
        /// </summary>
        protected static DialogGUIBase MoveRow(string label, Callback decrease, Callback increase)
        {
            return new DialogGUIHorizontalLayout(
                Label(label),
                new DialogGUIFlexibleSpace(),
                KKControls.RepeatButton("<<", decrease, smallButton, itemHeight),
                new DialogGUIButton("<", decrease, smallButton, itemHeight, false),
                new DialogGUIButton(">", increase, smallButton, itemHeight, false),
                KKControls.RepeatButton(">>", increase, smallButton, itemHeight)
                );
        }


        /// <summary>
        /// label ...... [number]  &lt;&lt; (hold)  &lt;  &gt;  &gt;&gt; (hold)
        /// tooltip: shown on the buttons (e.g. their keys); null for none
        /// </summary>
        protected static DialogGUIBase NumberRow(string label, Func<string> getValue, Action<string> setValue, Callback decrease, Callback increase,
            string tooltip = null)
        {
            DialogGUIButton fastDecrease = KKControls.RepeatButton("<<", decrease, smallButton, itemHeight);
            DialogGUIButton stepDecrease = new DialogGUIButton("<", decrease, smallButton, itemHeight, false);
            DialogGUIButton stepIncrease = new DialogGUIButton(">", increase, smallButton, itemHeight, false);
            DialogGUIButton fastIncrease = KKControls.RepeatButton(">>", increase, smallButton, itemHeight);
            if (tooltip != null)
            {
                fastDecrease.tooltipText = "Hold: " + tooltip;
                stepDecrease.tooltipText = tooltip;
                stepIncrease.tooltipText = tooltip;
                fastIncrease.tooltipText = "Hold: " + tooltip;
            }
            return new DialogGUIHorizontalLayout(
                Label(label),
                new DialogGUIFlexibleSpace(),
                TextField(getValue, setValue, 25, numberWidth),
                fastDecrease, stepDecrease, stepIncrease, fastIncrease
                );
        }


        // the step rows, the step multiplier and the section headers are in KKRows (shared with the terrain editor)
        protected const float stepButtonWidth = KKRows.stepButtonWidth;

        protected static DialogGUIBase StepRow(string label, Func<string> getValue, Action<string> setValue, Callback decrease, Callback increase,
            string tooltip = null)
        {
            return KKRows.StepRow(label, getValue, setValue, decrease, increase, tooltip);
        }

        protected static float StepMultiplier()
        {
            return KKRows.StepMultiplier();
        }

        protected static DialogGUIBase StepSizeRow(Func<float> getIncrement, Action<float> setIncrement, params float[] values)
        {
            return KKRows.StepSizeRow(getIncrement, setIncrement, values);
        }

        #region Rows shown in place

        // rows that are shown only while their condition holds (ShowWhen), and the conditions
        private readonly List<DialogGUIBase> shownItems = new List<DialogGUIBase>();
        private readonly List<Func<bool>> shownConditions = new List<Func<bool>>();


        /// <summary>
        /// The item is only shown while visible() is true, without rebuilding the window. It is KSP's own
        /// OptionEnabledCondition: KSP checks it every frame for every item (by default "() => true", which also means
        /// a row can't be hidden with SetActive alone: KSP switches it on again in the next frame). RefreshVisibility()
        /// applies the conditions at once (after the window was built, when a section opens or closes, e.g. on another
        /// selection), so nothing shows for a frame. KSP still updates hidden rows, so their getters must work while
        /// they are hidden.
        /// </summary>
        protected DialogGUIBase ShowWhen(Func<bool> visible, DialogGUIBase item)
        {
            item.OptionEnabledCondition = visible;
            shownItems.Add(item);
            shownConditions.Add(visible);
            return item;
        }


        /// <summary>
        /// Rows shown only while visible() is true (see ShowWhen)
        /// </summary>
        protected DialogGUIBase ShowWhen(Func<bool> visible, params DialogGUIBase[] rows)
        {
            return ShowWhen(visible, Rows(rows));
        }


        /// <summary>
        /// Rows stacked like the window's own rows, as one item
        /// </summary>
        protected static DialogGUIBase Rows(params DialogGUIBase[] rows)
        {
            return new DialogGUIVerticalLayout(true, false, 4f, new RectOffset(), TextAnchor.UpperLeft, rows);
        }


        /// <summary>
        /// A foldable section, opened and closed in place: its header (see KKRows.SectionHeader) and its rows
        /// </summary>
        protected void AddSection(string title, Func<bool> isOpen, Action<bool> setOpen, Func<string> summary, params DialogGUIBase[] rows)
        {
            AddSection(null, title, isOpen, setOpen, summary, rows);
        }


        /// <summary>
        /// A foldable section that is only there while available() is true (e.g. for some statics only)
        /// </summary>
        protected void AddSection(Func<bool> available, string title, Func<bool> isOpen, Action<bool> setOpen, Func<string> summary, params DialogGUIBase[] rows)
        {
            DialogGUIBase header = KKRows.SectionHeader(title, isOpen, delegate { setOpen(!isOpen()); RefreshVisibility(); }, summary);
            if (available != null)
            {
                content.Add(ShowWhen(available, header));
                content.Add(ShowWhen(delegate { return available() && isOpen(); }, rows));
            }
            else
            {
                content.Add(header);
                content.Add(ShowWhen(isOpen, rows));
            }
        }


        /// <summary>
        /// Shows and hides the rows added with ShowWhen / AddSection by their conditions now (KSP does it in its next
        /// update)
        /// </summary>
        protected void RefreshVisibility()
        {
            for (int i = 0; i < shownItems.Count; i++)
            {
                GameObject item = shownItems[i].uiItem;
                if (item == null)
                {
                    continue;
                }
                bool visible = shownConditions[i]();
                if (item.activeSelf != visible)
                {
                    item.SetActive(visible);
                }
            }
        }

        #endregion


        /// <summary>
        /// A foldable section's header (see KKRows.SectionHeader): opening or closing it rebuilds the window. AddSection
        /// opens and closes it in place.
        /// </summary>
        protected DialogGUIBase SectionHeader(string title, Func<bool> isOpen, Action<bool> setOpen, Func<string> summary)
        {
            return KKRows.SectionHeader(title, isOpen, delegate { setOpen(!isOpen()); Frame.ReloadLater(); }, summary);
        }


        /// <summary>
        /// label ............ [on/off switch]
        /// </summary>
        /// <summary>
        /// label ...... [switch], with a label that follows the value (e.g. the current choice)
        /// </summary>
        protected static DialogGUIBase SwitchRow(Func<string> label, Func<bool> getValue, Action<bool> setValue, string tooltip = null)
        {
            DialogGUIButton toggle = KKControls.Switch(getValue, setValue);
            if (tooltip != null)
            {
                toggle.tooltipText = tooltip;
            }
            return new DialogGUIHorizontalLayout(
                Label(label),
                new DialogGUIFlexibleSpace(),
                toggle
                );
        }


        protected static DialogGUIBase SwitchRow(string label, Func<bool> getValue, Action<bool> setValue, string tooltip = null)
        {
            DialogGUIButton toggle = KKControls.Switch(getValue, setValue);
            if (tooltip != null)
            {
                toggle.tooltipText = tooltip;
            }
            return new DialogGUIHorizontalLayout(
                Label(label),
                new DialogGUIFlexibleSpace(),
                toggle
                );
        }


        /// <summary>
        /// label ...... [A] [B] [C]: one button per choice; the current choice is greyed out
        /// (replaces the rows of radio-style buttons)
        /// </summary>
        protected static DialogGUIBase ChoiceRow<T>(string label, IEnumerable<KeyValuePair<string, T>> choices, Func<T> getValue, Action<T> setValue, float buttonWidth)
        {
            List<DialogGUIBase> row = new List<DialogGUIBase> { Label(label), new DialogGUIFlexibleSpace() };
            foreach (KeyValuePair<string, T> choice in choices)
            {
                T value = choice.Value;
                DialogGUIButton button = new DialogGUIButton(choice.Key, delegate { setValue(value); }, delegate { return !EqualityComparer<T>.Default.Equals(getValue(), value); }, buttonWidth, itemHeight, false);
                button.tooltipText = choice.Key;
                row.Add(button);
            }
            return new DialogGUIHorizontalLayout(row.ToArray());
        }


        // the category buttons: the map icons, white for the selected category, grey for the others (like the map icon toolbar)
        protected const float categoryButtonSize = 30f;
        protected static readonly Color categoryOffColor = new Color(0.45f, 0.45f, 0.45f, 0.6f);
        protected static readonly LaunchSiteCategory[] launchSiteCategories =
        {
            LaunchSiteCategory.RocketPad,
            LaunchSiteCategory.Runway,
            LaunchSiteCategory.Helipad,
            LaunchSiteCategory.Waterlaunch,
            LaunchSiteCategory.Other
        };

        /// <summary>
        /// "Category:", the name of the selected category, then one map icon button per category
        /// (launch site editor and career launch site editor)
        /// </summary>
        protected static DialogGUIBase CategoryRow(Func<LaunchSiteCategory> getValue, Action<LaunchSiteCategory> setValue)
        {
            List<DialogGUIBase> row = new List<DialogGUIBase> { Label("Category:"), new DialogGUIFlexibleSpace(), GoldLabel(delegate { return getValue().ToString(); }), new DialogGUISpace(6f) };
            foreach (LaunchSiteCategory thisCategory in launchSiteCategories)
            {
                LaunchSiteCategory value = thisCategory;
                DialogGUIButton button = KKControls.IconToggle(Modules.MapIconTextures.ForCategory(value) as Texture2D, delegate { return getValue() == value; }, delegate (bool on) { setValue(value); }, categoryButtonSize, Color.white, categoryOffColor);
                button.tooltipText = value.ToString();
                row.Add(button);
            }
            return new DialogGUIHorizontalLayout(false, false, 4f, new RectOffset(), TextAnchor.MiddleLeft, row.ToArray());
        }

        /// <summary>
        /// "Site type:" [VAB] [SPH] [Any] (launch site editor and career launch site editor)
        /// </summary>
        protected static DialogGUIBase SiteTypeRow(Func<SiteType> getValue, Action<SiteType> setValue)
        {
            return ChoiceRow("Site type:", new List<KeyValuePair<string, SiteType>>
                {
                    new KeyValuePair<string, SiteType>("VAB", SiteType.VAB),
                    new KeyValuePair<string, SiteType>("SPH", SiteType.SPH),
                    new KeyValuePair<string, SiteType>("Any", SiteType.Any)
                }, getValue, setValue, 50f);
        }


        /// <summary>
        /// The row of increment presets: the current one is greyed out
        /// </summary>
        protected static DialogGUIBase IncrementButtons(Func<float> getIncrement, Action<float> setIncrement, params float[] values)
        {
            List<DialogGUIBase> row = new List<DialogGUIBase>();
            foreach (float value in values)
            {
                float thisValue = value;
                DialogGUIButton button = new DialogGUIButton(thisValue.ToString(CultureInfo.InvariantCulture), delegate { setIncrement(thisValue); }, delegate { return getIncrement() != thisValue; }, 48f, 20f, false);
                button.tooltipText = "Set the increment to " + thisValue.ToString(CultureInfo.InvariantCulture);
                row.Add(button);
            }
            return new DialogGUIHorizontalLayout(row.ToArray());
        }


        /// <summary>
        /// "Increment: [field]" followed by the preset buttons
        /// </summary>
        protected void IncrementRows(Func<float> getIncrement, Action<float> setIncrement, params float[] values)
        {
            content.Add(TextRow("Increment:",
                delegate { return getIncrement().ToString(CultureInfo.InvariantCulture); },
                delegate (string s) { float value; if (MiscUtils.TryParseFloat(s, out value) && value > 0) { setIncrement(value); } },
                10, numberWidth));
            content.Add(IncrementButtons(getIncrement, setIncrement, values));
        }

        #endregion


        #region Parsing

        protected static bool TryParseDouble(string text, out double value)
        {
            value = 0;
            if (string.IsNullOrEmpty(text))
            {
                return false;
            }
            if (!double.TryParse(text.Trim().Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out value)
                || double.IsNaN(value) || double.IsInfinity(value))
            {
                value = 0;
                return false;
            }
            return true;
        }


        protected static bool TryParseFloat(string text, out float value)
        {
            return MiscUtils.TryParseFloat(text, out value);
        }


        protected static bool TryParseInt(string text, out int value)
        {
            value = 0;
            return !string.IsNullOrEmpty(text) && int.TryParse(text.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out value);
        }

        #endregion


        /// <summary>
        /// True while the player types into a text field, so the editor keys (WASD, Q/E, ...) don't move the object
        /// </summary>
        internal static bool IsTyping()
        {
            UnityEngine.EventSystems.EventSystem eventSystem = UnityEngine.EventSystems.EventSystem.current;
            if (eventSystem == null || eventSystem.currentSelectedGameObject == null)
            {
                return false;
            }
            TMPro.TMP_InputField input = eventSystem.currentSelectedGameObject.GetComponent<TMPro.TMP_InputField>();
            return (input != null && input.isFocused);
        }
    }
}
