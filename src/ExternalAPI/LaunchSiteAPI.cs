using KerbalKonstructs.Core;
using System;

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
        /// lockLimits (default): the launch site editors show the limits but the player can't change them, so a mod
        /// can tie them to its own progress (e.g. a bigger warehouse allows bigger vessels). Saved with the site.
        /// Returns false when the static has no launch site.
        /// </summary>
        public static bool SetLaunchSiteLimits(string uuid, float? maxMass = null, int? maxParts = null, float? maxLength = null, float? maxWidth = null, float? maxHeight = null, bool lockLimits = true)
        {
            KKLaunchSite site = GetLaunchSite(uuid);
            if (site == null)
            {
                Log.UserWarning("API:SetLaunchSiteLimits: the static " + uuid + " has no launch site");
                return false;
            }
            Core.LaunchSiteManager.SetLaunchSiteLimits(site, maxMass, maxParts, maxLength, maxWidth, maxHeight, lockLimits);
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
