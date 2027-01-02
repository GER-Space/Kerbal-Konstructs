using KerbalKonstructs.Core;
using System;
using UnityEngine;

namespace KerbalKonstructs
{
    /// <summary>
    /// Launch sites on statics, for mods that build bases: add, copy, rename, remove, open and close.
    /// A static has at most one launch site. Statics are named by their UUID.
    /// The work is done by Core.LaunchSiteManager, which the launch site editor and CopyGroup use too.
    /// Launch sites of save-game statics are saved with the game; for statics from config files the instance's
    /// config is saved right away.
    /// </summary>
    public static partial class API
    {
        /// <summary>Called after a launch site was added to a static (by this API, the launch site editor or CopyGroup).</summary>
        public static Action<KKLaunchSite> OnLaunchSiteAdded = delegate { };
        /// <summary>Called after the launch site of a static was removed (the static stays), with the removed site.</summary>
        public static Action<KKLaunchSite> OnLaunchSiteRemoved = delegate { };


        /// <summary>
        /// The next Space Center scene shows this launch site, once: with the site's saved camera view (the launch site
        /// editors' "Save camera view"), else a view of the site and its group's statics. It applies whatever the
        /// player's "focus last launch site" settings say, and doesn't change the last launch site. A site on another
        /// body moves the Space Center scene there, as "Focus launch sites on other planets" does.
        /// False if there is no launch site of that name.
        /// </summary>
        public static bool SetNextSpaceCenterLaunchSite(string launchSiteName)
        {
            if (string.IsNullOrEmpty(launchSiteName) || LaunchSiteManager.GetLaunchSiteByName(launchSiteName) == null)
            {
                Log.UserWarning("API:SetNextSpaceCenterLaunchSite: no launch site named " + launchSiteName);
                return false;
            }
            SpaceCenterFocus.Request(launchSiteName);
            return true;
        }


        /// <summary>
        /// Takes back SetNextSpaceCenterLaunchSite (before the Space Center scene loaded)
        /// </summary>
        public static void ClearNextSpaceCenterLaunchSite()
        {
            SpaceCenterFocus.Clear();
        }


        /// <summary>
        /// Sets the Space Center camera view of a static's launch site: where the camera is and the direction it looks
        /// in, both relative to the static (in the static's axes, in meters, without its scale), as the launch site
        /// editors' "Save camera view" stores them (the site's CameraPosition and CameraDirection). The Space Center
        /// scene uses it whenever it shows the site (with "focus last launch site", or after
        /// SetNextSpaceCenterLaunchSite); when it shows the site right now, the camera moves there at once. The site's
        /// preview image (sites without a logo of their own) is rendered again from the new view.
        /// Statics from config files are saved right away; save-game statics are saved with the game.
        /// False if the static has no launch site or the direction is zero.
        /// </summary>
        public static bool SetLaunchSiteCameraView(string uuid, Vector3 position, Vector3 direction)
        {
            KKLaunchSite site = GetLaunchSiteForCamera(uuid, "SetLaunchSiteCameraView");
            if (site == null)
            {
                return false;
            }
            if (direction.sqrMagnitude < 0.0001f)
            {
                Log.UserWarning("API:SetLaunchSiteCameraView: the direction of the view of " + site.LaunchSiteName + " is zero");
                return false;
            }
            site.CameraPosition = position;
            site.CameraDirection = direction.normalized;
            SaveInstance(site.staticInstance);
            SiteCameraView.ViewChanged(site);
            return true;
        }


        /// <summary>
        /// Sets the Space Center camera view of a static's launch site: the camera at position, looking at target, both
        /// relative to the static (in the static's axes, in meters, without its scale). See SetLaunchSiteCameraView.
        /// False if the static has no launch site or both points are the same.
        /// </summary>
        public static bool SetLaunchSiteCameraLookAt(string uuid, Vector3 position, Vector3 target)
        {
            return SetLaunchSiteCameraView(uuid, position, target - position);
        }


        /// <summary>
        /// Sets the Space Center camera view of a static's launch site from the camera's current view: the flight
        /// camera in flight, the Space Center camera in the Space Center scene (e.g. after the player placed it). See
        /// SetLaunchSiteCameraView. False if the static has no launch site or there is no camera.
        /// </summary>
        public static bool CaptureLaunchSiteCameraView(string uuid)
        {
            KKLaunchSite site = GetLaunchSiteForCamera(uuid, "CaptureLaunchSiteCameraView");
            Camera camera = FlightCamera.fetch != null ? FlightCamera.fetch.mainCamera : null;
            if (site == null || camera == null || site.staticInstance.gameObject == null)
            {
                return false;
            }
            SiteCameraView.Capture(site.staticInstance.transform, camera.transform, out Vector3 position, out Vector3 direction);
            return SetLaunchSiteCameraView(uuid, position, direction);
        }


        /// <summary>
        /// Removes the camera view of a static's launch site: the Space Center scene chooses a view of the site and its
        /// group's statics (as for sites that never had one). See SetLaunchSiteCameraView.
        /// False if the static has no launch site.
        /// </summary>
        public static bool ClearLaunchSiteCameraView(string uuid)
        {
            KKLaunchSite site = GetLaunchSiteForCamera(uuid, "ClearLaunchSiteCameraView");
            if (site == null)
            {
                return false;
            }
            site.CameraPosition = Vector3.zero;
            site.CameraDirection = Vector3.zero;
            SaveInstance(site.staticInstance);
            SiteCameraView.ViewChanged(site);
            return true;
        }


        /// <summary>
        /// The camera view of a static's launch site (relative to the static, see SetLaunchSiteCameraView). False if the
        /// static has no launch site or the site has no view of its own (the Space Center scene chooses one).
        /// </summary>
        public static bool GetLaunchSiteCameraView(string uuid, out Vector3 position, out Vector3 direction)
        {
            position = Vector3.zero;
            direction = Vector3.zero;
            KKLaunchSite site = GetLaunchSiteForCamera(uuid, "GetLaunchSiteCameraView");
            if (site == null || !SiteCameraView.HasSavedView(site))
            {
                return false;
            }
            position = site.CameraPosition;
            direction = site.CameraDirection;
            return true;
        }


        private static KKLaunchSite GetLaunchSiteForCamera(string uuid, string caller)
        {
            StaticInstance instance = GetInstanceForLaunchSite(uuid, caller);
            if (instance == null)
            {
                return null;
            }
            if (!instance.hasLauchSites || instance.launchSite == null)
            {
                Log.UserWarning("API:" + caller + ": the static " + uuid + " has no launch site");
                return null;
            }
            return instance.launchSite;
        }


        /// <summary>
        /// The launch site of a static, or null.
        /// </summary>
        public static KKLaunchSite GetLaunchSite(string uuid)
        {
            StaticInstance instance = GetInstanceForLaunchSite(uuid, "GetLaunchSite");
            return (instance != null && instance.hasLauchSites) ? instance.launchSite : null;
        }


        /// <summary>
        /// Adds a launch site to a static and registers it. Returns the new site, or null.
        /// name: a number is added when it's taken (see the returned site's LaunchSiteName).
        /// settings: optional values of a LaunchSite node (LaunchPadTransform, LaunchSiteType, Category,
        /// LaunchSiteLength, MaxCraftMass, ...). What it leaves out comes from the model (DefaultLaunchPadTransform,
        /// DefaultLaunchSiteLength, ...) or KK's defaults. Unless settings say otherwise, the site is visible, open,
        /// free to open and worth nothing when closed.
        /// The launch pad transform (the spawn point in the model) is needed: from settings or from the model.
        /// </summary>
        public static KKLaunchSite AddLaunchSite(string uuid, string name, ConfigNode settings = null)
        {
            StaticInstance instance = GetInstanceForLaunchSite(uuid, "AddLaunchSite");
            if (instance == null)
            {
                return null;
            }
            KKLaunchSite site = Core.LaunchSiteManager.AddLaunchSiteToStatic(instance, name, settings);
            if (site != null)
            {
                SaveInstance(instance);
            }
            return site;
        }


        /// <summary>
        /// Gives a static a copy of another static's launch site: all its settings, including the launch pad
        /// transform, so both statics should show the same model. Returns the new site, or null.
        /// newName: the copy's name (default: the original's), a number is added when it's taken.
        /// The copy is visible, open, free to open and worth nothing when closed, whatever the original is.
        /// </summary>
        public static KKLaunchSite CopyLaunchSite(string fromUuid, string toUuid, string newName = null)
        {
            KKLaunchSite source = GetLaunchSite(fromUuid);
            if (source == null)
            {
                Log.UserWarning("API:CopyLaunchSite: the static " + fromUuid + " has no launch site");
                return null;
            }

            ConfigNode node = new ConfigNode("LaunchSite");
            LaunchSiteParser.WriteConfig(source, node);
            Core.LaunchSiteManager.PrepareCopiedSite(node, string.IsNullOrEmpty(newName) ? source.LaunchSiteName : newName);

            return AddLaunchSite(toUuid, node.GetValue("LaunchSiteName"), node);
        }


        /// <summary>
        /// Renames the launch site of a static. Returns false when the static has no launch site or the new name is
        /// taken (no number is added here). Carries over what is keyed by the name: KSP's facility list, the open
        /// state, NavUtils' ILS entry, the default and last used launch sites and the landedAt of vessels there.
        /// </summary>
        public static bool RenameLaunchSite(string uuid, string newName)
        {
            KKLaunchSite site = GetLaunchSite(uuid);
            if (site == null)
            {
                Log.UserWarning("API:RenameLaunchSite: the static " + uuid + " has no launch site");
                return false;
            }
            if (!Core.LaunchSiteManager.RenameLaunchSite(site, newName))
            {
                return false;
            }
            SaveInstance(site.staticInstance);
            return true;
        }


        /// <summary>
        /// Removes the launch site of a static; the static stays. Returns false when it has none.
        /// When it was the default or last used launch site, the KSC's launch pad or runway takes its place.
        /// </summary>
        public static bool RemoveLaunchSite(string uuid)
        {
            KKLaunchSite site = GetLaunchSite(uuid);
            if (site == null)
            {
                Log.UserWarning("API:RemoveLaunchSite: the static " + uuid + " has no launch site");
                return false;
            }
            StaticInstance instance = site.staticInstance;
            Core.LaunchSiteManager.RemoveLaunchSiteFromStatic(site);
            SaveInstance(instance);
            return true;
        }


        /// <summary>
        /// Opens or closes the launch site of a static (career). Returns false when it has none.
        /// </summary>
        public static bool SetLaunchSiteOpen(string uuid, bool open)
        {
            KKLaunchSite site = GetLaunchSite(uuid);
            if (site == null)
            {
                Log.UserWarning("API:SetLaunchSiteOpen: the static " + uuid + " has no launch site");
                return false;
            }
            if (open)
            {
                Core.LaunchSiteManager.OpenLaunchSite(site);
            }
            else
            {
                Core.LaunchSiteManager.CloseLaunchSite(site);
            }
            return true;
        }


        /// <summary>
        /// Sets the limits of vessels launched from a static's site: mass (t), part count and size (m).
        /// Leave a limit out (null) to keep it, set 0 for no limit. KK's pre-launch checks use them at the next launch.
        /// A mod can tie them to its own progress (e.g. a bigger warehouse allows bigger vessels); the career launch
        /// site editor doesn't show them, so players can't change them. Saved with the site.
        /// Returns false when the static has no launch site.
        /// </summary>
        public static bool SetLaunchSiteLimits(string uuid, float? maxMass = null, int? maxParts = null, float? maxLength = null, float? maxWidth = null, float? maxHeight = null)
        {
            KKLaunchSite site = GetLaunchSite(uuid);
            if (site == null)
            {
                Log.UserWarning("API:SetLaunchSiteLimits: the static " + uuid + " has no launch site");
                return false;
            }
            Core.LaunchSiteManager.SetLaunchSiteLimits(site, maxMass, maxParts, maxLength, maxWidth, maxHeight);
            SaveInstance(site.staticInstance);
            return true;
        }


        private static StaticInstance GetInstanceForLaunchSite(string uuid, string caller)
        {
            if (!string.IsNullOrEmpty(uuid) && StaticDatabase.instancedByUUID.TryGetValue(uuid, out StaticInstance instance))
            {
                return instance;
            }
            Log.UserWarning("API:" + caller + ": can't find a static with the UUID: " + uuid);
            return null;
        }

        /// <summary>
        /// Statics from config files are saved right away; save-game statics are saved with the game.
        /// </summary>
        private static void SaveInstance(StaticInstance instance)
        {
            if (instance != null && !instance.isInSavegame && !string.IsNullOrEmpty(instance.configPath))
            {
                instance.SaveConfig();
            }
        }
    }
}
