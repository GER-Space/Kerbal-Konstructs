using KerbalKonstructs.UI;
using KerbalKonstructs.UI2;
using KerbalKonstructs.Utilities;
using System;
using System.Collections.Generic;
using UnityEngine;

namespace KerbalKonstructs.Modules
{
    /// <summary>
    /// The map icon toolbar (UI2): switches which kinds of sites are shown on the map. The buttons use the map icons,
    /// white when the kind is shown and grey when it is hidden.
    /// Whether it is open is saved (KerbalKonstructs.mapShowToolbar), so it opens again when you come back to the map view.
    /// </summary>
    internal static class MapIconManager
    {
        internal static PopupDialog dialog;
        internal static MultiOptionDialog optionDialog;
        internal static List<DialogGUIBase> content;

        internal static string windowName = "MapIconManager";
        internal static string windowTitle = "Map Icons";

        private const float buttonSize = 32f;
        private const float buttonSpacing = 4f;
        private const float groupSpacing = 10f;
        private const float windowPadding = 28f;
        // open, closed | tracking | rocket pads, helipads, runways, water, other, recovery | occlude | close
        private const int buttonCount = 10;
        private const int groupCount = 4;
        private static readonly float windowWidth = buttonCount * buttonSize + 21f + (buttonCount + groupCount) * buttonSpacing + groupCount * groupSpacing + windowPadding;
        private const float windowHeight = 50f;

        // top left, where the old toolbar was
        private static readonly Vector2 defaultPosition = new Vector2(0.4f, 0.93f);

        private static readonly Color onColor = Color.white;
        private static readonly Color offColor = new Color(0.45f, 0.45f, 0.45f, 0.6f);

        private static Texture2D Icon(string name)
        {
            return GameDatabase.Instance.GetTexture("KerbalKonstructs/Assets/" + name, false);
        }


        private static DialogGUIButton Toggle(string iconName, string tooltip, Func<bool> getValue, Action<bool> setValue)
        {
            DialogGUIButton button = KKControls.IconToggle(Icon(iconName), getValue, setValue, buttonSize, onColor, offColor);
            button.tooltipText = tooltip;
            return button;
        }


        private static void CreateContent()
        {
            KerbalKonstructs kk = KerbalKonstructs.instance;
            List<DialogGUIBase> row = new List<DialogGUIBase>();

            // open and closed sites only matter in career games
            DialogGUIButton openButton = Toggle("mapIconOpenSites", "Open sites", () => kk.mapShowOpen, value => kk.mapShowOpen = value);
            openButton.OptionInteractableCondition = MiscUtils.isCareerGame;
            DialogGUIButton closedButton = Toggle("mapIconClosedSites", "Closed sites", () => kk.mapShowClosed, value => kk.mapShowClosed = value);
            closedButton.OptionInteractableCondition = MiscUtils.isCareerGame;
            row.Add(openButton);
            row.Add(closedButton);
            row.Add(new DialogGUISpace(groupSpacing));

            row.Add(Toggle("mapIconTrackingStation", "Tracking stations", () => kk.mapShowGroundStation, value => kk.mapShowGroundStation = value));
            row.Add(new DialogGUISpace(groupSpacing));

            row.Add(Toggle("mapIconRocketPad", "Rocket pads", () => kk.mapShowRocketbases, value => kk.mapShowRocketbases = value));
            row.Add(Toggle("mapIconHelipad", "Helipads", () => kk.mapShowHelipads, value => kk.mapShowHelipads = value));
            row.Add(Toggle("mapIconRunway", "Runways", () => kk.mapShowRunways, value => kk.mapShowRunways = value));
            row.Add(Toggle("mapIconWaterLaunch", "Water launch sites", () => kk.mapShowWaterLaunch, value => kk.mapShowWaterLaunch = value));
            row.Add(Toggle("mapIconOther", "Other launch sites", () => kk.mapShowOther, value => kk.mapShowOther = value));
            row.Add(Toggle("mapIconRecoveryBase", "Recovery bases", () => kk.mapShowRecovery, value => kk.mapShowRecovery = value));
            row.Add(new DialogGUISpace(groupSpacing));

            // icons behind the planet: hidden, half transparent or shown; each click switches to the next
            DialogGUIButton occludeButton = KKControls.IconStates(() => (int)MapIconDraw.occludedIcons, NextOccludedIcons, buttonSize,
                new Texture2D[] { Icon("mapIconOcclude"), Icon("mapIconOccludeFade"), Icon("mapIconOccludeShow") },
                new Color[] { onColor, onColor, onColor });
            occludeButton.tooltipText = "Icons behind the planet: hidden, half transparent or shown (click to switch)";
            row.Add(occludeButton);
            row.Add(new DialogGUISpace(groupSpacing));

            row.Add(new DialogGUIButton("X", Close, 21f, 21f, false, KKStyle.DeadButtonRed));

            content.Add(new DialogGUIHorizontalLayout(false, false, buttonSpacing, new RectOffset(), TextAnchor.MiddleCenter, row.ToArray()));
        }


        private static void NextOccludedIcons()
        {
            MapIconDraw.occludedIcons = (MapIconDraw.OccludedIcons)(((int)MapIconDraw.occludedIcons + 1) % 3);
        }


        private static void Spawn()
        {
            if (dialog != null)
            {
                return;
            }
            content = new List<DialogGUIBase>();
            CreateContent();

            Rect windowRect = new Rect(WindowManager2.GetPosition(windowName, defaultPosition), new Vector2(windowWidth, windowHeight));
            optionDialog = new MultiOptionDialog(windowName, null, windowTitle, null, windowRect, content.ToArray());
            dialog = PopupDialog.SpawnPopupDialog(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), optionDialog, false, null, false);
            KKWindowDrag.Attach(dialog);
            dialog.gameObject.GetChild("Title").SetActive(false);

            KKControls.ApplyControls(content);
            KKStyle.AttachTooltips(content);
        }


        /// <summary>
        /// Removes the toolbar from the screen without changing the saved open state
        /// </summary>
        internal static void Hide()
        {
            if (dialog == null)
            {
                return;
            }
            WindowManager2.SavePosition(dialog);
            WindowManager2.SavePresets();
            dialog.Dismiss();
            dialog = null;
        }


        /// <summary>
        /// Opened by the user (the KK toolbar button)
        /// </summary>
        internal static void Open()
        {
            KerbalKonstructs.instance.mapShowToolbar = true;
            Spawn();
        }


        /// <summary>
        /// Closed by the user (the KK toolbar button or X)
        /// </summary>
        internal static void Close()
        {
            KerbalKonstructs.instance.mapShowToolbar = false;
            Hide();
            ToolbarController.SetButtonState(false);
        }


        internal static bool IsOpen()
        {
            return (dialog != null);
        }


        internal static void Toggle()
        {
            if (IsOpen())
            {
                Close();
            }
            else
            {
                Open();
            }
        }


        /// <summary>
        /// Map view (or the tracking station) entered: open the toolbar again if it was open
        /// </summary>
        internal static void OnMapEntered()
        {
            if (KerbalKonstructs.instance != null && KerbalKonstructs.instance.mapShowToolbar)
            {
                Spawn();
                ToolbarController.SetButtonState(true);
            }
        }


        internal static void OnMapExited()
        {
            if (dialog != null)
            {
                Hide();
                ToolbarController.SetButtonState(false);
            }
        }
    }
}
