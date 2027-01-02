using UnityEngine;

namespace KerbalKonstructs.UI
{
    /// <summary>
    /// Buttons for what only a career game has: staff, business and research cost or earn funds there. In the other game
    /// modes they would be free, so they are shown as disabled, and the mouse over them says why.
    /// </summary>
    internal static class CareerOnly
    {
        private const string notSupported = "Not supported in current game mode.";
        private static readonly Color tooltipColor = new Color(0.1f, 0.11f, 0.12f, 1f);
        private static bool isMouseOver = false;

        internal static bool IsSupported => HighLogic.CurrentGame != null && HighLogic.CurrentGame.Mode == Game.Modes.CAREER;


        internal static bool Button(string text, GUIStyle style, params GUILayoutOption[] options)
        {
            return Button(text, IsSupported, style, options);
        }


        /// <summary>
        /// A button that can only be clicked when it is supported (and the GUI is enabled)
        /// </summary>
        internal static bool Button(string text, bool isSupported, GUIStyle style, params GUILayoutOption[] options)
        {
            bool wasEnabled = GUI.enabled;
            GUI.enabled = wasEnabled && isSupported;
            bool isClicked = GUILayout.Button(text, style, options);
            GUI.enabled = wasEnabled;
            if (!isSupported && Event.current.type == EventType.Repaint && GUILayoutUtility.GetLastRect().Contains(Event.current.mousePosition))
            {
                isMouseOver = true;
            }
            return isClicked;
        }


        /// <summary>
        /// The mouse-over text of the disabled buttons. Call at the end of the window, so it is over everything else.
        /// </summary>
        internal static void DrawTooltip(Rect window)
        {
            if (!isMouseOver || Event.current.type != EventType.Repaint)
            {
                return;
            }
            isMouseOver = false;
            Vector2 mouse = Event.current.mousePosition;
            float width = GUI.skin.box.CalcSize(new GUIContent(notSupported)).x + 8f;
            Rect rect = new Rect(Mathf.Clamp(mouse.x + 15f, 0f, Mathf.Max(0f, window.width - width)), Mathf.Max(mouse.y - 24f, 0f), width, 20f);
            Color color = GUI.color;
            GUI.color = tooltipColor;
            GUI.DrawTexture(rect, Texture2D.whiteTexture);
            GUI.color = color;
            GUI.Box(rect, notSupported);
        }
    }
}
