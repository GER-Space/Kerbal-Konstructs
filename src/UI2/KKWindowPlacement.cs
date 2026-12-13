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
    /// This component remembers the window's position as a fraction of the screen (the window's pivot, like the
    /// position given to SpawnPopupDialog and the one WindowManager2 saves) and puts the window there again after KSP
    /// moved it: when it opens, when its size changes, while it is dragged (KKWindowDrag), when the screen size or the
    /// game settings change. It runs after Unity's layout pass (Canvas.willRenderCanvases), so after KSP's placement
    /// and before the frame is drawn. All conversions go through the canvas camera, so they don't depend on the UI
    /// scale or on where the UI camera is.
    /// </summary>
    internal class KKWindowPlacement : MonoBehaviour
    {
        private RectTransform window;
        // the pivot's position as a fraction of the screen
        private Vector2 fraction;
        private bool pending = true;
        private int screenWidth;
        private int screenHeight;

        private static readonly Vector3[] corners = new Vector3[4];


        /// <summary>
        /// The window's position (pivot) as a fraction of the screen, as KK wants it: saved by WindowManager2
        /// </summary>
        internal Vector2 Fraction => fraction;


        /// <summary>
        /// Call right after PopupDialog.SpawnPopupDialog: the window is kept at the position it was spawned with
        /// (dialogRect.position)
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
            Vector2 position = dialog.dialogToDisplay != null ? dialog.dialogToDisplay.dialogRect.position : new Vector2(0.5f, 0.5f);
            placement.fraction = new Vector2(Mathf.Clamp01(position.x), Mathf.Clamp01(position.y));
            placement.pending = true;
            return placement;
        }


        /// <summary>
        /// Puts the window's pivot at this screen point (pixels), e.g. while it is dragged
        /// </summary>
        internal void MoveTo(Vector2 screenPoint)
        {
            fraction = new Vector2(screenPoint.x / Screen.width, screenPoint.y / Screen.height);
            pending = true;
        }


        private void OnEnable()
        {
            Canvas.willRenderCanvases += Apply;
            GameEvents.OnGameSettingsApplied.Add(OnGameSettingsApplied);
            pending = true;
        }


        private void OnDisable()
        {
            Canvas.willRenderCanvases -= Apply;
            GameEvents.OnGameSettingsApplied.Remove(OnGameSettingsApplied);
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
        /// Puts the window's pivot at fraction, moved just as far as needed to show the whole window (a window larger
        /// than the screen shows its top left corner: the title bar)
        /// </summary>
        private void Place()
        {
            Camera camera = CanvasCamera(window);
            Vector2 pivot = RectTransformUtility.WorldToScreenPoint(camera, window.position);
            window.GetWorldCorners(corners);
            Vector2 min = RectTransformUtility.WorldToScreenPoint(camera, corners[0]) - pivot;
            Vector2 max = RectTransformUtility.WorldToScreenPoint(camera, corners[2]) - pivot;

            Vector2 target = new Vector2(fraction.x * Screen.width, fraction.y * Screen.height);
            target.x = (max.x - min.x > Screen.width) ? -min.x : Mathf.Clamp(target.x, -min.x, Screen.width - max.x);
            target.y = (max.y - min.y > Screen.height) ? Screen.height - max.y : Mathf.Clamp(target.y, -min.y, Screen.height - max.y);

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
    }
}
