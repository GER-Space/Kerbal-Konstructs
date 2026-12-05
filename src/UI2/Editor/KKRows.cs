using KerbalKonstructs.Core;
using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

namespace KerbalKonstructs.UI2
{
    /// <summary>
    /// Rows the editors share (KKEditorWindow and the terrain editor): number rows with step buttons, the step size
    /// row, the step multiplier of Shift / Ctrl and the headers of foldable sections.
    /// </summary>
    internal static class KKRows
    {
        internal const float itemHeight = 23f;
        internal const float numberWidth = 75f;
        internal const float stepButtonWidth = 34f;

        private static Texture2D[] sectionIcons = null;


        internal static DialogGUIBase TextField(Func<string> getValue, Action<string> setValue, int maxLength, float width)
        {
            DialogGUITextInput input = new DialogGUITextInput(getValue(), false, maxLength, delegate (string s) { setValue(s); return s; }, getValue, TMPro.TMP_InputField.ContentType.Standard, itemHeight);
            return new DialogGUIHorizontalLayout(width, itemHeight, 0f, new RectOffset(), TextAnchor.MiddleLeft, input);
        }


        /// <summary>
        /// The step multiplier of the modifier keys: Shift ×10, Ctrl ×0.1 (for the step buttons and the editor keys)
        /// </summary>
        internal static float StepMultiplier()
        {
            if (Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift))
            {
                return 10f;
            }
            if (Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.RightControl))
            {
                return 0.1f;
            }
            return 1f;
        }


        private static DialogGUIButton[] StepButtons(Callback decrease, Callback increase, string tooltip)
        {
            DialogGUIButton minus = KKControls.StepButton("-", decrease, stepButtonWidth, itemHeight);
            DialogGUIButton plus = KKControls.StepButton("+", increase, stepButtonWidth, itemHeight);
            string hint = "Hold to repeat. Shift: ×10, Ctrl: ×0.1";
            minus.tooltipText = (tooltip != null) ? tooltip + ". " + hint : hint;
            plus.tooltipText = minus.tooltipText;
            return new DialogGUIButton[] { minus, plus };
        }


        /// <summary>
        /// label ...... [number]  [-] [+]: one step per click, repeating while held (KKControls.StepButton)
        /// tooltip: shown on the buttons (e.g. their keys); null for none
        /// </summary>
        internal static DialogGUIBase StepRow(string label, Func<string> getValue, Action<string> setValue, Callback decrease, Callback increase,
            string tooltip = null)
        {
            DialogGUIButton[] buttons = StepButtons(decrease, increase, tooltip);
            return new DialogGUIHorizontalLayout(false, false, 4f, new RectOffset(), TextAnchor.MiddleLeft,
                new DialogGUILabel(label, KKStyle.whiteLabel),
                new DialogGUIFlexibleSpace(),
                TextField(getValue, setValue, 25, numberWidth),
                buttons[0], buttons[1]
                );
        }


        /// <summary>
        /// label ...... [-] [+]: a move without a number (e.g. north / south)
        /// </summary>
        internal static DialogGUIBase StepMoveRow(string label, Callback decrease, Callback increase, string tooltip = null)
        {
            DialogGUIButton[] buttons = StepButtons(decrease, increase, tooltip);
            return new DialogGUIHorizontalLayout(false, false, 4f, new RectOffset(), TextAnchor.MiddleLeft,
                new DialogGUILabel(label, KKStyle.whiteLabel),
                new DialogGUIFlexibleSpace(),
                buttons[0], buttons[1]
                );
        }


        /// <summary>
        /// "Step: [field] [preset] [preset] ...": the label shows the modifier while Shift or Ctrl is held
        /// </summary>
        internal static DialogGUIBase StepSizeRow(Func<float> getIncrement, Action<float> setIncrement, params float[] values)
        {
            List<DialogGUIBase> row = new List<DialogGUIBase>
            {
                new DialogGUILabel(delegate
                {
                    float multiplier = StepMultiplier();
                    return (multiplier == 1f) ? "Step:" : "Step ×" + multiplier.ToString(CultureInfo.InvariantCulture) + ":";
                }, KKStyle.whiteLabel),
                new DialogGUIFlexibleSpace(),
                TextField(delegate { return getIncrement().ToString(CultureInfo.InvariantCulture); },
                    delegate (string s) { float value; if (MiscUtils.TryParseFloat(s, out value) && value > 0) { setIncrement(value); } },
                    10, 55f)
            };
            foreach (float value in values)
            {
                float thisValue = value;
                DialogGUIButton button = new DialogGUIButton(thisValue.ToString(CultureInfo.InvariantCulture), delegate { setIncrement(thisValue); }, delegate { return getIncrement() != thisValue; }, 36f, itemHeight, false);
                button.tooltipText = "Step " + thisValue.ToString(CultureInfo.InvariantCulture) + ". Shift: ×10, Ctrl: ×0.1";
                row.Add(button);
            }
            return new DialogGUIHorizontalLayout(false, false, 3f, new RectOffset(), TextAnchor.MiddleLeft, row.ToArray());
        }


        /// <summary>
        /// A section header: the fold button (chevron), the title and, while folded, a summary of what is inside.
        /// toggle: opens or closes it (the window is rebuilt with or without the section's rows).
        /// </summary>
        internal static DialogGUIBase SectionHeader(string title, Func<bool> isOpen, Callback toggle, Func<string> summary)
        {
            if (sectionIcons == null)
            {
                sectionIcons = new Texture2D[]
                {
                    GameDatabase.Instance.GetTexture("KerbalKonstructs/Assets/editorSectionClosed", false),
                    GameDatabase.Instance.GetTexture("KerbalKonstructs/Assets/editorSectionOpen", false)
                };
            }
            DialogGUIButton fold = KKControls.IconStates(delegate { return isOpen() ? 1 : 0; }, toggle, 22f, sectionIcons, new Color[] { Color.white, Color.white });
            fold.tooltipText = "Show or hide: " + title;
            return new DialogGUIHorizontalLayout(false, false, 4f, new RectOffset(), TextAnchor.MiddleLeft,
                fold,
                new DialogGUILabel(title, KKStyle.whiteLabel),
                new DialogGUIFlexibleSpace(),
                new DialogGUILabel(delegate { return isOpen() ? "" : summary(); }, KKStyle.goldLabel)
                );
        }
    }
}
