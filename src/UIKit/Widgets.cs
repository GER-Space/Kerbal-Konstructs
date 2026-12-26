using System;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace KerbalKonstructs.UIKit
{
    /// <summary>
    /// A tooltip (Kit.Tooltip): after a moment with the mouse over its object a small panel with the text shows next to
    /// the mouse and follows it; it goes when the mouse leaves. One panel for all tooltips, on KSP's dialog canvas, on
    /// top of the windows; it never takes the mouse itself.
    /// </summary>
    internal class KitTooltip : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
    {
        internal Func<string> text;

        private const float delay = 0.4f;
        private const float maxWidth = 280f;
        private static RectTransform panel;
        private static TextMeshProUGUI label;
        private static LayoutElement labelSize;
        private static KitTooltip owner;
        private bool over;
        private float showAt;


        public void OnPointerEnter(PointerEventData eventData)
        {
            over = true;
            showAt = Time.unscaledTime + delay;
        }


        public void OnPointerExit(PointerEventData eventData)
        {
            over = false;
            Hide();
        }


        private void Update()
        {
            if (!over)
            {
                return;
            }
            if (owner != this && Time.unscaledTime >= showAt)
            {
                Show();
            }
            if (owner == this)
            {
                Follow();
            }
        }


        private void OnDisable()
        {
            over = false;
            Hide();
        }


        private void Show()
        {
            string content = null;
            try
            {
                content = text?.Invoke();
            }
            catch (Exception e)
            {
                Core.Log.UserError("UIKit tooltip: " + e);
            }
            if (string.IsNullOrEmpty(content))
            {
                // asked again when the mouse comes back
                over = false;
                return;
            }
            if (panel == null && !Create())
            {
                return;
            }
            label.text = content;
            labelSize.preferredWidth = Mathf.Min(label.GetPreferredValues(content).x + 2f, maxWidth);
            owner = this;
            panel.gameObject.SetActive(true);
            panel.SetAsLastSibling();
            LayoutRebuilder.ForceRebuildLayoutImmediate(panel);
            Follow();
        }


        private void Hide()
        {
            if (owner != this)
            {
                return;
            }
            owner = null;
            if (panel != null)
            {
                panel.gameObject.SetActive(false);
            }
        }


        private static bool Create()
        {
            Transform root = Kit.CanvasRoot;
            if (root == null)
            {
                return false;
            }
            panel = Kit.NewRect("KK_UIKitTooltip", root);
            panel.anchorMin = panel.anchorMax = new Vector2(0.5f, 0.5f);
            panel.pivot = new Vector2(0f, 1f);
            Kit.Background(panel, Kit.Skin?.box?.normal?.background, new Color(0.10f, 0.11f, 0.12f, 0.96f));
            CanvasGroup group = panel.gameObject.AddComponent<CanvasGroup>();
            group.blocksRaycasts = false;
            group.interactable = false;
            VerticalLayoutGroup layout = panel.gameObject.AddComponent<VerticalLayoutGroup>();
            layout.padding = new RectOffset(8, 8, 5, 6);
            layout.childControlWidth = true;
            layout.childControlHeight = true;
            layout.childForceExpandWidth = false;
            layout.childForceExpandHeight = false;
            ContentSizeFitter fitter = panel.gameObject.AddComponent<ContentSizeFitter>();
            fitter.horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
            fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            label = Kit.Label(panel, string.Empty, 12f, new Color(0.92f, 0.93f, 0.95f, 1f));
            labelSize = label.gameObject.AddComponent<LayoutElement>();
            panel.gameObject.SetActive(false);
            return true;
        }


        /// <summary>Right below the mouse, on the other side where the screen ends</summary>
        private static void Follow()
        {
            RectTransform canvas = panel.parent as RectTransform;
            if (canvas == null)
            {
                return;
            }
            Canvas owningCanvas = canvas.GetComponentInParent<Canvas>();
            Camera camera = (owningCanvas != null && owningCanvas.renderMode != RenderMode.ScreenSpaceOverlay) ? owningCanvas.worldCamera : null;
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(canvas, Input.mousePosition, camera, out Vector2 mouse))
            {
                return;
            }
            Vector2 size = panel.rect.size;
            Vector2 half = canvas.rect.size / 2f;
            Vector2 position = mouse + new Vector2(14f, -20f);
            if (position.x + size.x > half.x)
            {
                position.x = mouse.x - size.x - 8f;
            }
            if (position.y - size.y < -half.y)
            {
                position.y = mouse.y + size.y + 8f;
            }
            panel.anchoredPosition = position;
        }
    }


    /// <summary>
    /// While a text field of the kit has the focus, KSP's keys are locked (in the editors also the editor's: staging,
    /// the map, the gizmo keys), so the key presses only go to the field
    /// </summary>
    internal class KitInputLock : MonoBehaviour
    {
        private string lockName;
        private bool locked;


        private void Awake()
        {
            lockName = "KK_UIKitText_" + GetInstanceID();
            TMP_InputField field = GetComponent<TMP_InputField>();
            if (field != null)
            {
                field.onSelect.AddListener(delegate { Lock(); });
                field.onDeselect.AddListener(delegate { Release(); });
                field.onEndEdit.AddListener(delegate { Release(); });
            }
        }


        private void Lock()
        {
            ControlTypes types = ControlTypes.KEYBOARDINPUT;
            if (HighLogic.LoadedScene == GameScenes.EDITOR)
            {
                types |= ControlTypes.EDITOR_LOCK;
            }
            InputLockManager.SetControlLock(types, lockName);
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
            Release();
        }


        private void OnDestroy()
        {
            Release();
        }
    }
}
