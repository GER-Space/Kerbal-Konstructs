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
    /// The last button opens a slider for the opacity of map icons behind a planet (KSP's own setting, MapIconDraw);
    /// in flight a further button closes or opens the launch site list (SiteListPanel), which opens and closes with the
    /// toolbar.
    /// In the tracking station the buttons sit in KSP's filter bar instead (TrackingStationMapIconBar), so the window
    /// isn't shown there.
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
        // open, closed | tracking | rocket pads, helipads, runways, water, other, recovery | occlude | close,
        // in flight also | launch site list
        private static bool InFlight => HighLogic.LoadedScene == GameScenes.FLIGHT;
        private static int ButtonCount => InFlight ? 11 : 10;
        private static int GroupCount => InFlight ? 5 : 4;
        private static float WindowWidth => ButtonCount * buttonSize + 21f + (ButtonCount + GroupCount) * buttonSpacing + GroupCount * groupSpacing + windowPadding;
        private const float windowHeight = 50f;

        // top left, where the old toolbar was
        private static readonly Vector2 defaultPosition = new Vector2(0.4f, 0.93f);

        private static readonly Color onColor = Color.white;
        private static readonly Color offColor = new Color(0.45f, 0.45f, 0.45f, 0.6f);

        private static Texture2D Icon(string name)
        {
            return GameDatabase.Instance.GetTexture("KerbalKonstructs/Assets/" + name, false);
        }


        /// <summary>
        /// A map filter (KerbalKonstructs.mapShow...) was switched: the lists and buttons that show them update
        /// </summary>
        internal static event Action OnFiltersChanged;

        internal static void FiltersChanged()
        {
            try
            {
                OnFiltersChanged?.Invoke();
            }
            catch (Exception e)
            {
                global::KerbalKonstructs.Core.Log.UserWarning("Map filters changed handler failed: " + e);
            }
        }


        private static DialogGUIButton Toggle(string iconName, string tooltip, Func<bool> getValue, Action<bool> setValue)
        {
            DialogGUIButton button = KKControls.IconToggle(Icon(iconName), getValue, value => { setValue(value); FiltersChanged(); }, buttonSize, onColor, offColor);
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
            row.Add(Toggle("mapIconRunway", "Runways", () => kk.mapShowRunways, value => kk.mapShowRunways = value));
            row.Add(Toggle("mapIconHelipad", "Helipads", () => kk.mapShowHelipads, value => kk.mapShowHelipads = value));
            row.Add(Toggle("mapIconWaterLaunch", "Water launch sites", () => kk.mapShowWaterLaunch, value => kk.mapShowWaterLaunch = value));
            row.Add(Toggle("mapIconOther", "Other launch sites", () => kk.mapShowOther, value => kk.mapShowOther = value));
            row.Add(Toggle("mapIconRecoveryBase", "Recovery bases", () => kk.mapShowRecovery, value => kk.mapShowRecovery = value));
            row.Add(new DialogGUISpace(groupSpacing));

            // icons behind a planet: opens the opacity slider (white while it is open)
            row.Add(Toggle("mapIconOccludeFade", "Opacity of map icons behind a planet", () => opacityDialog != null, value => ToggleOpacitySlider()));
            row.Add(new DialogGUISpace(groupSpacing));

            // flight: the launch site list panel (in the tracking station it is a tab of the side bar)
            if (InFlight)
            {
                row.Add(Toggle("mapIconSiteList", "Launch site list", () => SiteListPanel.IsOpen, value => SiteListPanel.SetOpen(value)));
                row.Add(new DialogGUISpace(groupSpacing));
            }

            row.Add(new DialogGUIButton("X", Close, 21f, 21f, false, KKStyle.DeadButtonRed));

            content.Add(new DialogGUIHorizontalLayout(false, false, buttonSpacing, new RectOffset(), TextAnchor.MiddleCenter, row.ToArray()));
        }


        #region opacity slider

        private static PopupDialog opacityDialog;
        private const string opacityWindowName = "MapIconOpacity";
        private static readonly Vector2 opacityDefaultPosition = new Vector2(0.55f, 0.84f);
        private static bool opacityChanged = false;


        internal static bool IsOpacitySliderOpen => opacityDialog != null;


        internal static void ToggleOpacitySlider()
        {
            if (opacityDialog != null)
            {
                CloseOpacitySlider();
            }
            else
            {
                OpenOpacitySlider();
            }
        }


        /// <summary>
        /// A small window with a slider (0 to 100 %) for KSP's opacity of map icons behind a planet; it applies right away
        /// to KK's and KSP's icons and is saved to settings.cfg when the window closes
        /// </summary>
        private static void OpenOpacitySlider()
        {
            if (opacityDialog != null)
            {
                return;
            }
            List<DialogGUIBase> items = new List<DialogGUIBase>
            {
                new DialogGUIHorizontalLayout(false, false, 4f, new RectOffset(), TextAnchor.MiddleLeft,
                    new DialogGUILabel("Icons behind a planet:", KKStyle.whiteLabel),
                    new DialogGUIFlexibleSpace(),
                    new DialogGUILabel(delegate { return Mathf.RoundToInt(MapIconDraw.BehindBodyOpacity * 100f) + " %"; }, KKStyle.whiteLabel),
                    new DialogGUISpace(6f),
                    new DialogGUIButton("X", CloseOpacitySlider, 21f, 21f, false, KKStyle.DeadButtonRed)),
                new DialogGUISlider(delegate { return MapIconDraw.BehindBodyOpacity * 100f; }, 0f, 100f, true, 230f, 20f, SetOpacity),
                new DialogGUILabel("0 %: hidden   100 %: shown", KKStyle.whiteLabel)
            };

            Rect windowRect = new Rect(WindowManager2.GetPosition(opacityWindowName, opacityDefaultPosition), new Vector2(260f, 90f));
            MultiOptionDialog options = new MultiOptionDialog(opacityWindowName, null, "Map icon opacity", null, windowRect, items.ToArray());
            opacityDialog = PopupDialog.SpawnPopupDialog(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), options, false, null, false);
            KKWindowDrag.Attach(opacityDialog);
            opacityDialog.gameObject.GetChild("Title").SetActive(false);
        }


        private static void SetOpacity(float percent)
        {
            float opacity = percent / 100f;
            if (!Mathf.Approximately(opacity, MapIconDraw.BehindBodyOpacity))
            {
                MapIconDraw.BehindBodyOpacity = opacity;
                opacityChanged = true;
            }
        }


        private static void CloseOpacitySlider()
        {
            if (opacityDialog == null)
            {
                return;
            }
            WindowManager2.SavePosition(opacityDialog);
            opacityDialog.Dismiss();
            opacityDialog = null;
            if (opacityChanged)
            {
                MapIconDraw.SaveBehindBodyOpacity();
                opacityChanged = false;
            }
        }

        #endregion


        private static void Spawn()
        {
            if (dialog != null || TrackingStationMapIconBar.IsActive)
            {
                return;
            }
            content = new List<DialogGUIBase>();
            CreateContent();

            Rect windowRect = new Rect(WindowManager2.GetPosition(windowName, defaultPosition), new Vector2(WindowWidth, windowHeight));
            optionDialog = new MultiOptionDialog(windowName, null, windowTitle, null, windowRect, content.ToArray());
            dialog = PopupDialog.SpawnPopupDialog(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), optionDialog, false, null, false);
            KKWindowDrag.Attach(dialog);
            dialog.gameObject.GetChild("Title").SetActive(false);

            KKControls.ApplyControls(content);
            KKStyle.AttachTooltips(content);

            // flight: the launch site list opens with the toolbar
            if (InFlight)
            {
                SiteListPanel.OnToolbarOpened();
            }
        }


        /// <summary>
        /// Removes the toolbar from the screen without changing the saved open state
        /// </summary>
        internal static void Hide()
        {
            CloseOpacitySlider();
            SiteListPanel.Hide();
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
                if (dialog != null)
                {
                    ToolbarController.SetButtonState(true);
                }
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
