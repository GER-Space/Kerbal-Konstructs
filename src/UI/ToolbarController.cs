using KerbalKonstructs.Utilities;
using KSP.UI.Screens;

namespace KerbalKonstructs.UI
{
    class ToolbarController
    {
        static internal KerbalKonstructs KKmain = KerbalKonstructs.instance;
        private static ApplicationLauncherButton masterButton;
        public void OnGUIAppLauncherReady()
        {
            if (ApplicationLauncher.Ready)
            {
                bool vis;
                if (masterButton == null || !ApplicationLauncher.Instance.Contains(masterButton, out vis))
                    masterButton = ApplicationLauncher.Instance.AddModApplication(ToggleButtonOn, ToggleButtonOff,
                        OnHover, null, null, null,
                        ApplicationLauncher.AppScenes.SPACECENTER | ApplicationLauncher.AppScenes.TRACKSTATION | ApplicationLauncher.AppScenes.MAPVIEW | ApplicationLauncher.AppScenes.SPH | ApplicationLauncher.AppScenes.VAB | ApplicationLauncher.AppScenes.FLIGHT,
                        GameDatabase.Instance.GetTexture("KerbalKonstructs/Assets/SiteToolbarIcon", false));

            }
        }

        internal static void ToggleButtonOn()
        {

            if (HighLogic.LoadedScene == GameScenes.EDITOR)
            {
                LaunchSiteSelectorGUI.instance.Open();
                return;
            }
            if ((HighLogic.LoadedScene == GameScenes.FLIGHT) && (!MapView.MapIsEnabled))
            {
                BaseBossFlight.instance.Open();
                return;
            }

            if ((HighLogic.LoadedScene == GameScenes.TRACKSTATION) || (MapView.MapIsEnabled))
            {
                Modules.MapIconManager.Open();
                return;
            }

            if (HighLogic.LoadedScene == GameScenes.SPACECENTER)
            {
                //KSCManager.instance.Open();
                UI2.KSCManager.Open();
                return;
            }
        }

        internal static void ToggleButtonOff()
        {

            if (HighLogic.LoadedScene == GameScenes.EDITOR)
            {
                LaunchSiteSelectorGUI.instance.Close();
                UI2.BaseManager.Close();
                return;
            }
            if ((HighLogic.LoadedScene == GameScenes.FLIGHT) && (!MapView.MapIsEnabled))
            {
                BaseBossFlight.instance.Close();
                return;
            }

            if ((HighLogic.LoadedScene == GameScenes.TRACKSTATION) || (MapView.MapIsEnabled))
            {
                Modules.MapIconManager.Close();
                return;
            }

            if (HighLogic.LoadedScene == GameScenes.SPACECENTER)
            {
                UI2.KSCManager.Close();
                return;
            }
        }

        /// <summary>
        /// Shows the KK toolbar button as on or off without calling its actions
        /// (e.g. when the map icon toolbar opens by itself when entering the map view)
        /// </summary>
        internal static void SetButtonState(bool on)
        {
            if (masterButton == null)
            {
                return;
            }
            if (on)
            {
                masterButton.SetTrue(false);
            }
            else
            {
                masterButton.SetFalse(false);
            }
        }

        internal void OnHover()
        {

            if (HighLogic.LoadedScene == GameScenes.EDITOR)
            {
                string hovermessage = "Selected launchsite is " + LaunchSites.LaunchSiteManager.getCurrentLaunchSite();
                MiscUtils.HUDMessage(hovermessage, 10, 0);
            }
        }

    }
}
