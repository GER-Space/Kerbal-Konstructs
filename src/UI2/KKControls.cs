using KerbalKonstructs.Core;
using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;

namespace KerbalKonstructs.UI2
{
    /// <summary>
    /// Extra controls for UI2 (PopupDialog) windows:
    /// - Switch: an on/off switch instead of a toggle / radio button, always showing the current value
    /// - RepeatButton: a button that acts every frame while it is held down (like GUILayout.RepeatButton)
    /// - StepButton: one step per click, and every frame after it was held down for a moment
    /// - DimWhen: dims a button's picture while a condition is true (e.g. an editor that can't be used right now)
    /// - IconToggle: a button with an icon that has one color when on and another when off
    /// - IconStates: a button that switches through several states, each with its own icon and color
    /// Create them while building the content, then call ApplyControls(content) after the dialog was spawned.
    /// </summary>
    internal static class KKControls
    {
        private class SwitchInfo
        {
            internal Func<bool> getValue;
            internal Action<bool> setValue;
        }

        private static Dictionary<DialogGUIBase, SwitchInfo> pendingSwitches = new Dictionary<DialogGUIBase, SwitchInfo>();
        private static Dictionary<DialogGUIBase, Callback> pendingRepeats = new Dictionary<DialogGUIBase, Callback>();
        private static Dictionary<DialogGUIBase, Callback> pendingSteps = new Dictionary<DialogGUIBase, Callback>();
        private static Dictionary<DialogGUIBase, Func<bool>> pendingDims = new Dictionary<DialogGUIBase, Func<bool>>();
        private static Dictionary<DialogGUIBase, IconToggleInfo> pendingIconToggles = new Dictionary<DialogGUIBase, IconToggleInfo>();
        private static Dictionary<Texture2D, Sprite> iconSprites = new Dictionary<Texture2D, Sprite>();

        private class IconToggleInfo
        {
            internal Texture2D[] icons;
            internal Color[] colors;
            internal Func<int> getState;
            internal float iconSize;
        }

        private static Sprite switchOnSprite = null;
        private static Sprite switchOffSprite = null;

        internal const float switchWidth = 48f;
        internal const float switchHeight = 24f;


        /// <summary>
        /// An on/off switch. It always shows getValue(), also when the value is changed elsewhere.
        /// Clicking it calls setValue(!getValue()).
        /// </summary>
        internal static DialogGUIButton Switch(Func<bool> getValue, Action<bool> setValue)
        {
            DialogGUIButton button = new DialogGUIButton("", delegate { setValue(!getValue()); }, switchWidth, switchHeight, false);
            pendingSwitches[button] = new SwitchInfo { getValue = getValue, setValue = setValue };
            return button;
        }


        /// <summary>
        /// A normal button with a (white) icon on it that shows getValue(): tinted onColor when on, offColor when off,
        /// also when the value is changed elsewhere. Clicking it calls setValue(!getValue()).
        /// </summary>
        internal static DialogGUIButton IconToggle(Texture2D icon, Func<bool> getValue, Action<bool> setValue, float size, Color onColor, Color offColor)
        {
            return IconStates(() => getValue() ? 1 : 0, delegate { setValue(!getValue()); }, size, new Texture2D[] { icon, icon }, new Color[] { offColor, onColor });
        }


        /// <summary>
        /// A normal button with an icon on it that shows the state getState() (an index into icons and colors), also
        /// when it is changed elsewhere. Clicking it calls onClick, which should switch to the next state.
        /// </summary>
        internal static DialogGUIButton IconStates(Func<int> getState, Callback onClick, float size, Texture2D[] icons, Color[] colors)
        {
            DialogGUIButton button = new DialogGUIButton("", onClick, size, size, false);
            if (icons != null && colors != null && icons.Length > 0 && icons.Length == colors.Length)
            {
                pendingIconToggles[button] = new IconToggleInfo { icons = icons, colors = colors, getState = getState, iconSize = size - 6f };
            }
            return button;
        }


        /// <summary>
        /// Dims the picture of a button (e.g. an icon button) while dimmed() is true, checked every frame.
        /// The button itself stays clickable; its action decides what happens.
        /// </summary>
        internal static void DimWhen(DialogGUIBase item, Func<bool> dimmed)
        {
            if (item != null && dimmed != null)
            {
                pendingDims[item] = dimmed;
            }
        }


        /// <summary>
        /// A button that calls onHold every frame while it is held down.
        /// </summary>
        internal static DialogGUIButton RepeatButton(string text, Callback onHold, float width, float height)
        {
            DialogGUIButton button = new DialogGUIButton(text, delegate { }, width, height, false);
            pendingRepeats[button] = onHold;
            return button;
        }


        /// <summary>
        /// A button that calls onStep once when it is pressed and, once it was held down for a moment
        /// (KKStepButton.repeatDelay), every frame until it is let go.
        /// </summary>
        internal static DialogGUIButton StepButton(string text, Callback onStep, float width, float height)
        {
            DialogGUIButton button = new DialogGUIButton(text, delegate { }, width, height, false);
            pendingSteps[button] = onStep;
            return button;
        }


        /// <summary>
        /// Call after the dialog was spawned: sets up the switches and repeat buttons in the content.
        /// </summary>
        internal static void ApplyControls(IEnumerable<DialogGUIBase> items)
        {
            if (items == null)
            {
                return;
            }
            foreach (DialogGUIBase item in items)
            {
                ApplyControl(item);
            }
        }


        private static void ApplyControl(DialogGUIBase item)
        {
            if (item == null)
            {
                return;
            }

            SwitchInfo switchInfo;
            if (pendingSwitches.TryGetValue(item, out switchInfo))
            {
                pendingSwitches.Remove(item);
                SetupSwitch(item, switchInfo);
            }

            IconToggleInfo toggleInfo;
            if (pendingIconToggles.TryGetValue(item, out toggleInfo))
            {
                pendingIconToggles.Remove(item);
                SetupIconToggle(item, toggleInfo);
            }

            Func<bool> dimmed;
            if (pendingDims.TryGetValue(item, out dimmed))
            {
                pendingDims.Remove(item);
                if (item.uiItem != null)
                {
                    UnityEngine.UI.Button button = item.uiItem.GetComponent<UnityEngine.UI.Button>();
                    UnityEngine.UI.Image image = (button != null && button.image != null) ? button.image : item.uiItem.GetComponent<UnityEngine.UI.Image>();
                    if (image != null)
                    {
                        KKDimView view = item.uiItem.AddComponent<KKDimView>();
                        view.image = image;
                        view.dimmed = dimmed;
                        view.Refresh();
                    }
                }
            }

            Callback holdAction;
            if (pendingRepeats.TryGetValue(item, out holdAction))
            {
                pendingRepeats.Remove(item);
                if (item.uiItem != null)
                {
                    KKRepeatButton repeat = item.uiItem.AddComponent<KKRepeatButton>();
                    repeat.onHold = holdAction;
                }
            }

            Callback stepAction;
            if (pendingSteps.TryGetValue(item, out stepAction))
            {
                pendingSteps.Remove(item);
                if (item.uiItem != null)
                {
                    KKStepButton step = item.uiItem.AddComponent<KKStepButton>();
                    step.onStep = stepAction;
                }
            }

            if (item.children != null)
            {
                foreach (DialogGUIBase child in item.children)
                {
                    ApplyControl(child);
                }
            }
        }


        private static void SetupSwitch(DialogGUIBase item, SwitchInfo switchInfo)
        {
            Sprite onSprite = GetSwitchSprite(true);
            Sprite offSprite = GetSwitchSprite(false);
            if (item.uiItem == null || onSprite == null || offSprite == null)
            {
                return;
            }
            UnityEngine.UI.Button button = item.uiItem.GetComponent<UnityEngine.UI.Button>();
            UnityEngine.UI.Image image = (button != null && button.image != null) ? button.image : item.uiItem.GetComponent<UnityEngine.UI.Image>();
            if (image != null)
            {
                image.type = UnityEngine.UI.Image.Type.Simple;
                image.preserveAspect = true;
                image.color = Color.white;
                KKSwitchView view = item.uiItem.AddComponent<KKSwitchView>();
                view.image = image;
                view.onSprite = onSprite;
                view.offSprite = offSprite;
                view.getValue = switchInfo.getValue;
                view.Refresh();
            }
            if (button != null)
            {
                // keep the switch picture, tint it on hover / press
                button.transition = UnityEngine.UI.Selectable.Transition.ColorTint;
                UnityEngine.UI.ColorBlock colors = button.colors;
                colors.normalColor = Color.white;
                colors.highlightedColor = new Color(0.85f, 1f, 0.75f, 1f);
                colors.pressedColor = new Color(0.7f, 0.7f, 0.7f, 1f);
                colors.selectedColor = Color.white;
                colors.colorMultiplier = 1f;
                button.colors = colors;
            }
            TMPro.TextMeshProUGUI text = item.uiItem.GetComponentInChildren<TMPro.TextMeshProUGUI>(true);
            if (text != null)
            {
                text.text = "";
            }
        }


        private static void SetupIconToggle(DialogGUIBase item, IconToggleInfo info)
        {
            if (item.uiItem == null)
            {
                return;
            }
            Sprite[] sprites = new Sprite[info.icons.Length];
            for (int i = 0; i < info.icons.Length; i++)
            {
                Texture2D icon = info.icons[i];
                if (icon == null)
                {
                    continue;
                }
                Sprite sprite;
                if (!iconSprites.TryGetValue(icon, out sprite) || sprite == null)
                {
                    sprite = Sprite.Create(icon, new Rect(0, 0, icon.width, icon.height), new Vector2(0.5f, 0.5f));
                    iconSprites[icon] = sprite;
                }
                sprites[i] = sprite;
            }

            // the icon sits on top of the normal button background
            GameObject iconObject = new GameObject("KKToggleIcon", typeof(RectTransform));
            RectTransform rect = (RectTransform)iconObject.transform;
            rect.SetParent(item.uiItem.transform, false);
            rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = Vector2.zero;
            rect.sizeDelta = new Vector2(info.iconSize, info.iconSize);
            UnityEngine.UI.LayoutElement layout = iconObject.AddComponent<UnityEngine.UI.LayoutElement>();
            layout.ignoreLayout = true;
            UnityEngine.UI.Image image = iconObject.AddComponent<UnityEngine.UI.Image>();
            image.preserveAspect = true;
            image.raycastTarget = false;

            KKIconStateView view = item.uiItem.AddComponent<KKIconStateView>();
            view.image = image;
            view.button = item.uiItem.GetComponent<UnityEngine.UI.Button>();
            view.getState = info.getState;
            view.sprites = sprites;
            view.colors = info.colors;
            view.Refresh();

            TMPro.TextMeshProUGUI text = item.uiItem.GetComponentInChildren<TMPro.TextMeshProUGUI>(true);
            if (text != null)
            {
                text.text = "";
            }
        }


        private static Sprite GetSwitchSprite(bool on)
        {
            if (on)
            {
                if (switchOnSprite == null)
                {
                    switchOnSprite = LoadSprite("KerbalKonstructs/Assets/switchOn");
                }
                return switchOnSprite;
            }
            if (switchOffSprite == null)
            {
                switchOffSprite = LoadSprite("KerbalKonstructs/Assets/switchOff");
            }
            return switchOffSprite;
        }


        private static Sprite LoadSprite(string textureName)
        {
            Texture2D texture = GameDatabase.Instance.GetTexture(textureName, false);
            if (texture == null)
            {
                Log.UserWarning("Icon not found: " + textureName);
                return null;
            }
            return Sprite.Create(texture, new Rect(0, 0, texture.width, texture.height), new Vector2(0.5f, 0.5f));
        }
    }


    /// <summary>
    /// Shows the on or off picture of a switch, following its value every frame.
    /// </summary>
    internal class KKSwitchView : MonoBehaviour
    {
        internal UnityEngine.UI.Image image;
        internal Sprite onSprite;
        internal Sprite offSprite;
        internal Func<bool> getValue;

        internal void Refresh()
        {
            if (image == null || getValue == null)
            {
                return;
            }
            Sprite wanted = getValue() ? onSprite : offSprite;
            if (image.sprite != wanted)
            {
                image.sprite = wanted;
            }
        }

        private void Update()
        {
            Refresh();
        }
    }


    /// <summary>
    /// Shows the state of an icon toggle / icon states button every frame: the icon and color of the current state,
    /// faded when the button is disabled.
    /// </summary>
    internal class KKIconStateView : MonoBehaviour
    {
        internal UnityEngine.UI.Image image;
        internal UnityEngine.UI.Button button;
        internal Func<int> getState;
        internal Sprite[] sprites;
        internal Color[] colors;

        internal void Refresh()
        {
            if (image == null || getState == null || sprites == null || colors == null || sprites.Length == 0)
            {
                return;
            }
            int state = Mathf.Clamp(getState(), 0, sprites.Length - 1);
            if (image.sprite != sprites[state])
            {
                image.sprite = sprites[state];
            }
            Color wanted = colors[state];
            if (button != null && !button.interactable)
            {
                wanted.a *= 0.4f;
            }
            if (image.color != wanted)
            {
                image.color = wanted;
            }
        }

        private void Update()
        {
            Refresh();
        }
    }


    /// <summary>
    /// Dims a picture while a condition is true, checked every frame.
    /// </summary>
    internal class KKDimView : MonoBehaviour
    {
        private static readonly Color dimColor = new Color(0.5f, 0.5f, 0.5f, 0.45f);

        internal UnityEngine.UI.Image image;
        internal Func<bool> dimmed;

        internal void Refresh()
        {
            if (image == null || dimmed == null)
            {
                return;
            }
            Color wanted = dimmed() ? dimColor : Color.white;
            if (image.color != wanted)
            {
                image.color = wanted;
            }
        }

        private void Update()
        {
            Refresh();
        }
    }


    /// <summary>
    /// Calls onHold every frame while the UI element is held down with the left mouse button.
    /// </summary>
    internal class KKRepeatButton : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerExitHandler
    {
        internal Callback onHold = null;
        private bool held = false;

        public void OnPointerDown(PointerEventData eventData)
        {
            held = (eventData.button == PointerEventData.InputButton.Left);
        }

        public void OnPointerUp(PointerEventData eventData)
        {
            held = false;
        }

        public void OnPointerExit(PointerEventData eventData)
        {
            held = false;
        }

        private void OnDisable()
        {
            held = false;
        }

        private void Update()
        {
            if (held && onHold != null)
            {
                onHold();
            }
        }
    }

    /// <summary>
    /// One step when pressed, then one step every frame after the button was held down for repeatDelay seconds
    /// </summary>
    internal class KKStepButton : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerExitHandler
    {
        internal const float repeatDelay = 0.35f;
        internal Callback onStep = null;
        private bool held = false;
        private float pressedAt = 0f;

        public void OnPointerDown(PointerEventData eventData)
        {
            if (eventData.button != PointerEventData.InputButton.Left)
            {
                return;
            }
            held = true;
            pressedAt = Time.unscaledTime;
            onStep?.Invoke();
        }

        public void OnPointerUp(PointerEventData eventData)
        {
            held = false;
        }

        public void OnPointerExit(PointerEventData eventData)
        {
            held = false;
        }

        private void OnDisable()
        {
            held = false;
        }

        private void Update()
        {
            if (held && onStep != null && Time.unscaledTime - pressedAt > repeatDelay)
            {
                onStep();
            }
        }
    }
}
