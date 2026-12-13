using UnityEngine;

namespace KerbalKonstructs.UI2
{
    /// <summary>
    /// Keeps a PopupDialog window where KK wants it, completely on screen.
    /// KSP places a dialog itself (PopupDialog.OnRectTransformDimensionsChange): every time its size changes it puts it
    /// back at the position it was spawned with, and it corrects for the UI scale with (2 - scale) instead of 1 / scale,
    /// so at a UI scale other than 100 % every rebuild moves the window towards the screen center. It never keeps a
    /// window on screen when it opens or grows (its drag handler only keeps it 60 units away from the border while
    /// dragging).
    /// This component remembers where the window is relative to the screen edge it is nearest to (ScreenAnchor: a
    /// window at the right edge stays there, one at the top grows downwards) and puts the window there again after KSP
    /// moved it: when it opens, when its size changes, while it is dragged (KKWindowDrag), when the screen size or the
    /// game settings change. It runs after Unity's layout pass (Canvas.willRenderCanvases), so after KSP's placement
    /// and before the frame is drawn. All conversions go through the canvas camera, so they don't depend on the UI
    /// scale or on where the UI camera is.
    /// The window's saved anchor (WindowManager2) is used when it opens; without one, the position it was spawned with
    /// (dialogRect.position: its pivot as a fraction of the screen).
    /// </summary>
    internal class KKWindowPlacement : MonoBehaviour
    {
        private RectTransform window;
        // the saved name of the window (MultiOptionDialog.name)
        internal string WindowName { get; private set; }

        // where the window is, once its size is known
        private ScreenAnchor anchor;
        private bool hasAnchor = false;
        // until then: its pivot as a fraction of the screen
        private Vector2 spawnFraction = new Vector2(0.5f, 0.5f);
        // a pivot position on screen (pixels) asked for by a drag
        private Vector2 movePivot;
        private bool hasMove = false;

        // the window's size on screen when it was last placed (pixels)
        private Vector2 size = Vector2.zero;

        private bool pending = true;
        private int screenWidth;
        private int screenHeight;

        private static readonly Vector3[] corners = new Vector3[4];


        /// <summary>
        /// Call right after PopupDialog.SpawnPopupDialog: the window opens at its saved anchor, else at the position it
        /// was spawned with (dialogRect.position)
        /// </summary>
        internal static KKWindowPlacement Attach(PopupDialog dialog)
        {
            if (dialog == null)
            {
                return null;
            }
            KKWindowPlacement placement = dialog.gameObject.GetComponent<KKWindowPlacement>();
            if (placement == null)
            {
                placement = dialog.gameObject.AddComponent<KKWindowPlacement>();
            }
            placement.window = dialog.RTrf != null ? dialog.RTrf : dialog.transform as RectTransform;
            placement.WindowName = dialog.dialogToDisplay != null ? dialog.dialogToDisplay.name : dialog.name;

            Vector2 position = dialog.dialogToDisplay != null ? dialog.dialogToDisplay.dialogRect.position : new Vector2(0.5f, 0.5f);
            placement.spawnFraction = new Vector2(Mathf.Clamp01(position.x), Mathf.Clamp01(position.y));
            placement.hasAnchor = WindowManager2.TryGetAnchor(placement.WindowName, out placement.anchor);
            placement.hasMove = false;
            placement.pending = true;
            return placement;
        }


        /// <summary>
        /// Where the window is relative to the nearest screen edges, and its size on screen in pixels (false: it was
        /// not placed yet)
        /// </summary>
        internal bool TryGetAnchor(out ScreenAnchor windowAnchor, out Vector2 windowSize)
        {
            windowAnchor = anchor;
            windowSize = size;
            return hasAnchor && size.x >= 1f && size.y >= 1f;
        }


        /// <summary>
        /// Puts the window's pivot at this screen point (pixels), e.g. while it is dragged
        /// </summary>
        internal void MoveTo(Vector2 screenPoint)
        {
            movePivot = screenPoint;
            hasMove = true;
            pending = true;
        }


        /// <summary>
        /// Puts the window at this position (its pivot as a fraction of the screen), forgetting where it was
        /// </summary>
        internal void MoveToFraction(Vector2 fraction)
        {
            spawnFraction = new Vector2(Mathf.Clamp01(fraction.x), Mathf.Clamp01(fraction.y));
            hasAnchor = false;
            hasMove = false;
            pending = true;
        }


        private void OnEnable()
        {
            Canvas.willRenderCanvases += Apply;
            GameEvents.OnGameSettingsApplied.Add(OnGameSettingsApplied);
            WindowManager2.Register(this);
            pending = true;
        }


        private void OnDisable()
        {
            Canvas.willRenderCanvases -= Apply;
            GameEvents.OnGameSettingsApplied.Remove(OnGameSettingsApplied);
            WindowManager2.Unregister(this);
        }


        // also called by Unity when KSP's layout gives the window its size: KSP moves it then
        private void OnRectTransformDimensionsChange()
        {
            pending = true;
        }


        // KSP's drag handler pulls a window 60 units away from the border when the settings change
        private void OnGameSettingsApplied()
        {
            pending = true;
        }


        private void Apply()
        {
            if (!pending && Screen.width == screenWidth && Screen.height == screenHeight)
            {
                return;
            }
            pending = false;
            screenWidth = Screen.width;
            screenHeight = Screen.height;
            if (window == null)
            {
                return;
            }
            Place();
        }


        /// <summary>
        /// Puts the window at its anchor (or the asked for / spawn position), moved just as far as needed to show the
        /// whole window (a window larger than the screen shows its top left corner: the title bar)
        /// </summary>
        private void Place()
        {
            Camera camera = CanvasCamera(window);
            Vector2 pivot = RectTransformUtility.WorldToScreenPoint(camera, window.position);
            window.GetWorldCorners(corners);
            // the window's corners relative to its pivot
            Vector2 min = RectTransformUtility.WorldToScreenPoint(camera, corners[0]) - pivot;
            Vector2 max = RectTransformUtility.WorldToScreenPoint(camera, corners[2]) - pivot;
            size = max - min;
            // not laid out yet: the anchor needs the size (OnRectTransformDimensionsChange comes when it has one)
            bool hasSize = size.x >= 1f && size.y >= 1f;

            Vector2 target;
            bool newAnchor = true;
            if (hasMove)
            {
                target = movePivot;
                if (hasSize)
                {
                    hasMove = false;
                }
            }
            else if (hasAnchor && hasSize)
            {
                anchor.ToRect(size.x, size.y, Screen.width, Screen.height, out float x, out float y);
                target = new Vector2(x, y) - min;
                newAnchor = false;
            }
            else
            {
                target = new Vector2(spawnFraction.x * Screen.width, spawnFraction.y * Screen.height);
            }

            target.x = (size.x > Screen.width) ? -min.x : Mathf.Clamp(target.x, -min.x, Screen.width - max.x);
            target.y = (size.y > Screen.height) ? Screen.height - max.y : Mathf.Clamp(target.y, -min.y, Screen.height - max.y);

            // the window was placed by position: from now on it keeps its distance to the nearest edges (the anchor
            // stays when the window is only pulled on screen, so it goes back when it gets smaller again)
            if (newAnchor && hasSize)
            {
                anchor = ScreenAnchor.FromRect(target.x + min.x, target.y + min.y, size.x, size.y, Screen.width, Screen.height);
                hasAnchor = true;
            }

            if ((target - pivot).sqrMagnitude < 0.01f)
            {
                return;
            }
            RectTransform reference = window.parent as RectTransform ?? window;
            if (RectTransformUtility.ScreenPointToWorldPointInRectangle(reference, target, camera, out Vector3 world))
            {
                window.position = new Vector3(world.x, world.y, window.position.z);
            }
        }


        /// <summary>
        /// The camera that draws the canvas of this UI element (null for an overlay canvas: screen pixels)
        /// </summary>
        internal static Camera CanvasCamera(RectTransform element)
        {
            Canvas canvas = element != null ? element.GetComponentInParent<Canvas>() : null;
            if (canvas == null)
            {
                return null;
            }
            canvas = canvas.rootCanvas;
            return canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera;
        }


        /// <summary>
        /// Where this UI element's pivot is, as a fraction of the screen
        /// </summary>
        internal static Vector2 ScreenFraction(RectTransform element)
        {
            Vector2 point = RectTransformUtility.WorldToScreenPoint(CanvasCamera(element), element.position);
            return new Vector2(point.x / Screen.width, point.y / Screen.height);
        }


        /// <summary>
        /// The window's pivot as a fraction of the screen (where KSP's SpawnPopupDialog puts it)
        /// </summary>
        internal Vector2 PivotFraction => window != null ? ScreenFraction(window) : spawnFraction;
    }
}
