using System;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace KerbalKonstructs.UIKit
{
    /// <summary>The live values of a window or a list row: called when the window refreshes</summary>
    public class Bindings
    {
        private readonly List<Action> updates = new List<Action>();

        public void Add(Action update) => updates.Add(update);

        public void Clear() => updates.Clear();

        public void Update()
        {
            foreach (Action update in updates.ToArray())
            {
                update();
            }
        }
    }


    /// <summary>
    /// A window: KSP's window sprite, a title bar to drag it by (kept on screen), a close button, a content column.
    /// Subclasses build their content in Build and may refresh more than the bindings in OnRefresh. The position is
    /// kept per window name for the session. While the mouse is over the window the camera doesn't zoom or turn.
    /// Its colors are its Theme (Kit.Colors while it is built and refreshed), its bindings are called every
    /// RefreshInterval seconds; a Rebuild keeps where its scroll areas were scrolled to.
    /// </summary>
    public abstract class Window
    {
        private static readonly Dictionary<string, Vector2> positions = new Dictionary<string, Vector2>();

        protected readonly Bindings bindings = new Bindings();
        protected RectTransform root;
        protected RectTransform content;
        private TextMeshProUGUI titleLabel;
        private WindowBehaviour behaviour;

        protected abstract string Name { get; }
        protected virtual float Width => 640f;
        protected virtual Vector2 DefaultPosition => new Vector2(0f, 60f);
        protected virtual string Title => Name;
        /// <summary>The window's colors: Foothold's green by default, Theme.Gold for KSP's look</summary>
        protected virtual Theme Theme => Theme.Green;
        /// <summary>Seconds between two refreshes of the bindings (0.5 s; less for values that change while dragging)</summary>
        protected virtual float RefreshInterval => 0.5f;

        public bool IsOpen => root != null;

        public void Toggle()
        {
            if (IsOpen) Close(); else Open();
        }

        public void Open()
        {
            if (IsOpen || Kit.CanvasRoot == null)
            {
                return;
            }
            Theme previous = Kit.Current;
            Kit.Current = Theme;
            try
            {
                BuildWindow();
            }
            finally
            {
                Kit.Current = previous;
            }
            Refresh();
            OnOpened();
        }

        /// <summary>The frame (background, title bar, close button), the content and the refreshes</summary>
        private void BuildWindow()
        {
            root = Kit.NewRect("Window " + Name, Kit.CanvasRoot);
            root.anchorMin = root.anchorMax = new Vector2(0.5f, 0.5f);
            root.pivot = new Vector2(0.5f, 1f);
            root.sizeDelta = new Vector2(Width, 100f);
            root.anchoredPosition = positions.TryGetValue(Name, out Vector2 saved) ? saved : DefaultPosition;
            Kit.Background(root, Kit.Skin?.window?.normal?.background, Color.white);
            VerticalLayoutGroup layout = root.gameObject.AddComponent<VerticalLayoutGroup>();
            layout.padding = new RectOffset(10, 10, 6, 10);
            layout.spacing = 6f;
            layout.childControlWidth = true;
            layout.childControlHeight = true;
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = false;
            ContentSizeFitter fitter = root.gameObject.AddComponent<ContentSizeFitter>();
            fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            RectTransform titleBar = Kit.Row(root, 8f, 0, 2, "TitleBar");
            Kit.Size(titleBar, height: 30f);
            titleLabel = Kit.Label(titleBar, Title, 15f, Kit.Colors.Accent, true, flex: true);
            titleLabel.enableWordWrapping = false;
            BuildTitleButtons(titleBar);
            Kit.Button(titleBar, "X", Close, width: 28f, height: 26f);
            DragHandle drag = titleBar.gameObject.AddComponent<DragHandle>();
            drag.window = root;
            Kit.Background(titleBar, null, new Color(0f, 0f, 0f, 0.001f));

            content = Kit.Column(root, 6f, 0, "Content");
            Build(content);

            behaviour = root.gameObject.AddComponent<WindowBehaviour>();
            behaviour.window = this;
        }

        public void Close()
        {
            if (!IsOpen)
            {
                return;
            }
            positions[Name] = root.anchoredPosition;
            behaviour?.ReleaseLock();
            OnClosing();
            UnityEngine.Object.Destroy(root.gameObject);
            root = null;
            content = null;
            bindings.Clear();
        }

        /// <summary>The window's content (called when it opens)</summary>
        protected abstract void Build(RectTransform content);

        /// <summary>Buttons in the title bar before the close button</summary>
        protected virtual void BuildTitleButtons(RectTransform titleBar) { }

        /// <summary>Called on every refresh before the bindings</summary>
        protected virtual void OnRefresh() { }

        protected virtual void OnOpened() { }
        protected virtual void OnClosing() { }

        /// <summary>Builds the content anew (the set of things shown changed)</summary>
        public void Rebuild()
        {
            if (!IsOpen)
            {
                return;
            }
            // where the scroll areas were scrolled to (in their order): kept when they come back
            List<float> scrolled = new List<float>();
            foreach (ScrollRect scroll in content.GetComponentsInChildren<ScrollRect>(false))
            {
                scrolled.Add(scroll.verticalNormalizedPosition);
            }
            bindings.Clear();
            Kit.Clear(content);
            Theme previous = Kit.Current;
            Kit.Current = Theme;
            try
            {
                Build(content);
            }
            finally
            {
                Kit.Current = previous;
            }
            Refresh();
            if (scrolled.Count > 0)
            {
                // the old content is only hidden until the end of the frame: the active scroll areas are the new ones
                Canvas.ForceUpdateCanvases();
                ScrollRect[] scrolls = content.GetComponentsInChildren<ScrollRect>(false);
                for (int i = 0; i < scrolls.Length && i < scrolled.Count; i++)
                {
                    scrolls[i].verticalNormalizedPosition = scrolled[i];
                }
            }
        }

        public void Refresh()
        {
            if (!IsOpen)
            {
                return;
            }
            Theme previous = Kit.Current;
            Kit.Current = Theme;
            try
            {
                OnRefresh();
                if (!IsOpen)
                {
                    return;
                }
                titleLabel.text = Title;
                bindings.Update();
            }
            catch (Exception e)
            {
                Core.Log.UserError("UIKit window " + Name + ": " + e);
            }
            finally
            {
                Kit.Current = previous;
            }
        }


        /// <summary>
        /// Refreshes the window every RefreshInterval seconds; while the mouse is over it, locks the camera and the Space
        /// Center's buildings
        /// </summary>
        private class WindowBehaviour : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
        {
            internal Window window;
            private float next;
            private bool locked;
            private string LockId => "UIKit_" + window.Name;

            private void Update()
            {
                if (Time.unscaledTime >= next)
                {
                    next = Time.unscaledTime + window.RefreshInterval;
                    window.Refresh();
                }
            }

            public void OnPointerEnter(PointerEventData eventData)
            {
                if (!locked)
                {
                    // the camera, and at the Space Center its buildings (their tooltips and clicks)
                    InputLockManager.SetControlLock(ControlTypes.CAMERACONTROLS | ControlTypes.KSC_FACILITIES, LockId);
                    locked = true;
                }
            }

            public void OnPointerExit(PointerEventData eventData) => ReleaseLock();

            internal void ReleaseLock()
            {
                if (locked)
                {
                    InputLockManager.RemoveControlLock(LockId);
                    locked = false;
                }
            }

            private void OnDestroy() => ReleaseLock();
        }

        /// <summary>Drags the window by its title bar, keeping the title bar on screen</summary>
        private class DragHandle : MonoBehaviour, IDragHandler
        {
            internal RectTransform window;

            public void OnDrag(PointerEventData eventData)
            {
                window.anchoredPosition += eventData.delta / Kit.CanvasScale;
                RectTransform canvas = (RectTransform)window.parent;
                Vector2 half = canvas.rect.size / 2f;
                Vector2 p = window.anchoredPosition;
                p.x = Mathf.Clamp(p.x, -half.x + 40f, half.x - 40f);
                p.y = Mathf.Clamp(p.y, -half.y + 40f, half.y);
                window.anchoredPosition = p;
            }
        }
    }


    /// <summary>Tabs: a row of buttons and one page shown at a time (pages are built when first shown)</summary>
    public class Tabs
    {
        private readonly List<string> names = new List<string>();
        private readonly List<Action<RectTransform, Bindings>> builders = new List<Action<RectTransform, Bindings>>();
        private readonly List<Button> buttons = new List<Button>();
        private RectTransform bar;
        private RectTransform page;
        private Bindings pageBindings = new Bindings();
        // the theme of the window the tabs are in (a page is built on a click, outside of the window's build)
        private Theme theme = Theme.Green;
        public string Current { get; private set; }

        public Tabs Add(string name, Action<RectTransform, Bindings> build)
        {
            names.Add(name);
            builders.Add(build);
            return this;
        }

        /// <summary>The tab bar and the page area (a scroll of the given height) into a window's content</summary>
        public void Build(Transform parent, Bindings windowBindings, float height, string selected = null)
        {
            theme = Kit.Current;
            bar = Kit.Row(parent, 4f, 0, 0, "Tabs");
            buttons.Clear();
            foreach (string name in names)
            {
                string tab = name;
                buttons.Add(Kit.Button(bar, name, () => Show(tab), width: -1f, height: 30f));
            }
            // the page's bindings first: the list rows they build change the height the scroll fits to
            Bindings fit = new Bindings();
            page = Kit.Scroll(parent, height, 6f, fit, 120f);
            windowBindings.Add(() => { pageBindings.Update(); fit.Update(); });
            Show(selected != null && names.Contains(selected) ? selected : names.FirstOrDefault());
        }

        public void Show(string name)
        {
            int index = names.IndexOf(name);
            if (index < 0 || page == null)
            {
                return;
            }
            Current = name;
            pageBindings = new Bindings();
            Kit.Clear(page);
            Theme previous = Kit.Current;
            Kit.Current = theme;
            try
            {
                builders[index](page, pageBindings);
                pageBindings.Update();
                Canvas.ForceUpdateCanvases();
                for (int i = 0; i < buttons.Count; i++)
                {
                    TextMeshProUGUI label = buttons[i].GetComponentInChildren<TextMeshProUGUI>();
                    label.color = i == index ? Kit.Colors.Accent : Kit.Colors.Text;
                    label.fontStyle = i == index ? FontStyles.Bold : FontStyles.Normal;
                }
            }
            finally
            {
                Kit.Current = previous;
            }
        }
    }


    /// <summary>
    /// A list of rows for a changing set of items: the rows are built again when the items (by key) change, each
    /// row's bindings refresh with the window
    /// </summary>
    public class ListView<T>
    {
        private readonly Func<IEnumerable<T>> items;
        private readonly Func<T, string> key;
        private readonly Action<RectTransform, T, Bindings> buildRow;
        private readonly string empty;
        private readonly RectTransform container;
        private string shownKeys = null;
        private readonly Bindings rowBindings = new Bindings();

        public ListView(Transform parent, Bindings bindings, Func<IEnumerable<T>> items, Func<T, string> key, Action<RectTransform, T, Bindings> buildRow, string empty = null)
        {
            this.items = items;
            this.key = key;
            this.buildRow = buildRow;
            this.empty = empty;
            container = Kit.Column(parent, 6f, 0, "List");
            bindings.Add(Update);
        }

        public void Update()
        {
            List<T> now = items().ToList();
            string keys = string.Join("\n", now.Select(key));
            if (keys != shownKeys)
            {
                shownKeys = keys;
                rowBindings.Clear();
                Kit.Clear(container);
                foreach (T item in now)
                {
                    buildRow(container, item, rowBindings);
                }
                if (now.Count == 0 && empty != null)
                {
                    Kit.Label(container, empty, 12f, Kit.Colors.Muted);
                }
            }
            rowBindings.Update();
        }
    }
}
