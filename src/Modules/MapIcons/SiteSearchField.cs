using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace KerbalKonstructs.Modules
{
    /// <summary>
    /// The search field of the launch site lists (SiteListPanel in the editors and the flight map, TrackingStationSiteList
    /// in the tracking station): a row with a text field and a button that clears it, in KSP's skin. The search is kept
    /// for the session and shared by the lists. While the field has the focus, the given controls are locked (KSP's
    /// keys, in the editors also the editor's), so typing doesn't stage, switch the gizmo or undo.
    /// </summary>
    internal class SiteSearchField : MonoBehaviour
    {
        /// <summary>The search, kept for the session</summary>
        internal static string searchText = string.Empty;

        internal const string noMatchText = "No launch site matches the search";
        private const string placeholderText = "Search: name, group, planet, kind";
        private static readonly Color placeholderColor = new Color(0.70f, 0.72f, 0.75f, 1f);

        private TMP_InputField field;
        private Action<string> changed;
        private ControlTypes lockTypes;
        private string lockName;
        private bool locked;


        /// <summary>
        /// The row (text field and clear button) in parent, as tall as height (a LayoutElement for parents with a layout
        /// group; without one, place its RectTransform). changed is called with the new search on each key press.
        /// </summary>
        internal static SiteSearchField Create(Transform parent, float height, ControlTypes lockTypes, string lockName, Action<string> changed)
        {
            UISkinDef skin = UISkinManager.defaultSkin;

            // made inactive and switched on when it's set up (the input field needs its parts when it's enabled)
            GameObject row = new GameObject("KK_SiteSearch", typeof(RectTransform));
            row.SetActive(false);
            row.transform.SetParent(parent, false);
            HorizontalLayoutGroup layout = row.AddComponent<HorizontalLayoutGroup>();
            layout.spacing = 4f;
            layout.childControlWidth = true;
            layout.childControlHeight = true;
            layout.childForceExpandWidth = false;
            layout.childForceExpandHeight = true;
            LayoutElement rowElement = row.AddComponent<LayoutElement>();
            rowElement.minHeight = height;
            rowElement.preferredHeight = height;

            SiteSearchField search = row.AddComponent<SiteSearchField>();
            search.lockTypes = lockTypes;
            search.lockName = lockName;

            // the text field
            GameObject fieldObject = new GameObject("Field", typeof(RectTransform));
            fieldObject.transform.SetParent(row.transform, false);
            fieldObject.AddComponent<LayoutElement>().flexibleWidth = 1f;
            Image fieldBackground = fieldObject.AddComponent<Image>();
            SetSprite(fieldBackground, skin.textField.normal.background, Color.white);

            GameObject area = new GameObject("Text Area", typeof(RectTransform));
            area.transform.SetParent(fieldObject.transform, false);
            RectTransform areaRect = (RectTransform)area.transform;
            areaRect.anchorMin = Vector2.zero;
            areaRect.anchorMax = Vector2.one;
            areaRect.offsetMin = new Vector2(6f, 2f);
            areaRect.offsetMax = new Vector2(-6f, -2f);
            area.AddComponent<RectMask2D>();

            TextMeshProUGUI placeholder = NewText(area.transform, "Placeholder", placeholderText, 12, placeholderColor, FontStyles.Italic);
            placeholder.overflowMode = TextOverflowModes.Ellipsis;
            TextMeshProUGUI text = NewText(area.transform, "Text", string.Empty, 12, Color.white, FontStyles.Normal);

            TMP_InputField field = fieldObject.AddComponent<TMP_InputField>();
            field.textViewport = areaRect;
            field.textComponent = text;
            field.placeholder = placeholder;
            field.fontAsset = UISkinManager.TMPFont;
            field.pointSize = 12;
            field.targetGraphic = fieldBackground;
            field.lineType = TMP_InputField.LineType.SingleLine;
            field.caretColor = Color.white;
            field.text = searchText;
            field.onValueChanged.AddListener(search.OnChanged);
            field.onSelect.AddListener(delegate { search.Lock(); });
            field.onDeselect.AddListener(delegate { search.Release(); });
            field.onEndEdit.AddListener(delegate { search.Release(); });
            search.field = field;

            // the button that clears it
            GameObject clear = new GameObject("Clear", typeof(RectTransform));
            clear.transform.SetParent(row.transform, false);
            LayoutElement clearElement = clear.AddComponent<LayoutElement>();
            clearElement.minWidth = height - 2f;
            clearElement.preferredWidth = height - 2f;
            Image clearImage = clear.AddComponent<Image>();
            SetSprite(clearImage, skin.button.normal.background, Color.white);
            Button clearButton = clear.AddComponent<Button>();
            clearButton.targetGraphic = clearImage;
            clearButton.onClick.AddListener(delegate { field.text = string.Empty; });
            NewText(clear.transform, "X", "X", 11, Color.white, FontStyles.Bold, TextAlignmentOptions.Center);

            // set last: the field reports its starting text to nobody
            search.changed = changed;
            row.SetActive(true);
            return search;
        }


        /// <summary>
        /// The text shown when nothing matches the search (switch it on and off), height tall for parents with a layout
        /// group
        /// </summary>
        internal static TextMeshProUGUI NoMatchLabel(Transform parent, float height)
        {
            TextMeshProUGUI label = NewText(parent, "KK_NoMatch", noMatchText, 12, placeholderColor, FontStyles.Italic);
            label.overflowMode = TextOverflowModes.Ellipsis;
            LayoutElement element = label.gameObject.AddComponent<LayoutElement>();
            element.minHeight = height;
            element.preferredHeight = height;
            label.gameObject.SetActive(false);
            return label;
        }


        private void OnChanged(string value)
        {
            searchText = value ?? string.Empty;
            changed?.Invoke(searchText);
        }


        private void Lock()
        {
            InputLockManager.SetControlLock(lockTypes, lockName);
            locked = true;
        }


        private void Release()
        {
            if (locked)
            {
                InputLockManager.RemoveControlLock(lockName);
                locked = false;
            }
        }


        private void OnDisable()
        {
            // the list was hidden (e.g. another tab of the tracking station) while typing
            Release();
        }


        private void OnDestroy()
        {
            Release();
        }


        private static TextMeshProUGUI NewText(Transform parent, string objectName, string text, float size, Color color, FontStyles style,
            TextAlignmentOptions alignment = TextAlignmentOptions.MidlineLeft)
        {
            GameObject textObject = new GameObject(objectName, typeof(RectTransform));
            textObject.transform.SetParent(parent, false);
            RectTransform rect = (RectTransform)textObject.transform;
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
            TextMeshProUGUI tmp = textObject.AddComponent<TextMeshProUGUI>();
            tmp.font = UISkinManager.TMPFont;
            tmp.text = text;
            tmp.fontSize = size;
            tmp.color = color;
            tmp.fontStyle = style;
            tmp.enableWordWrapping = false;
            tmp.overflowMode = TextOverflowModes.Overflow;
            tmp.alignment = alignment;
            tmp.raycastTarget = false;
            // a text made in a hidden parent is woken up later, and waking up puts its alignment back to top left (seen
            // in the game): set again once it starts
            textObject.AddComponent<KKTextAlignment>().alignment = alignment;
            return tmp;
        }


        private static void SetSprite(Image image, Sprite sprite, Color color)
        {
            image.sprite = sprite;
            image.type = (sprite != null && sprite.border != Vector4.zero) ? Image.Type.Sliced : Image.Type.Simple;
            image.color = color;
        }
    }


    /// <summary>
    /// Sets a text's alignment when it starts: TextMesh Pro puts the alignment of a text made while its parent was hidden
    /// back to top left when it wakes up
    /// </summary>
    internal class KKTextAlignment : MonoBehaviour
    {
        internal TextAlignmentOptions alignment = TextAlignmentOptions.MidlineLeft;

        private void Start()
        {
            TMP_Text text = GetComponent<TMP_Text>();
            if (text != null)
            {
                text.alignment = alignment;
            }
        }
    }
}
