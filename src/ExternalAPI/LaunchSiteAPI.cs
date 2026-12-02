using KerbalKonstructs.Core;
using System;
using UnityEngine;

namespace KerbalKonstructs
{
    /// <summary>
    /// Launch sites on statics, for mods that build bases: add, copy, rename, remove, open and close.
    /// A static has at most one launch site. Statics are named by their UUID.
    /// Launch sites of save-game statics are saved with the game; for statics from config files the instance's
    /// config is saved right away.
    /// </summary>
    public static partial class API
    {
        /// <summary>Called after a launch site was added by this API (also by CopyLaunchSite).</summary>
        public static Action<KKLaunchSite> OnLaunchSiteAdded = delegate { };
        /// <summary>Called after a launch site was removed by this API, with the removed site.</summary>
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
            if (instance.hasLauchSites && instance.launchSite != null)
            {
                Log.UserWarning("API:AddLaunchSite: the static " + uuid + " already has the launch site " + instance.launchSite.LaunchSiteName);
                return null;
            }

            ConfigNode node = (settings != null) ? settings.CreateCopy() : new ConfigNode("LaunchSite");
            StaticModel model = instance.model;

            SetIfMissing(node, "LaunchPadTransform", model.DefaultLaunchPadTransform);
            SetIfMissing(node, "LaunchSiteLength", model.DefaultLaunchSiteLength.ToString());
            SetIfMissing(node, "LaunchSiteWidth", model.DefaultLaunchSiteWidth.ToString());
            SetIfMissing(node, "LaunchSiteHeight", model.DefaultLaunchSiteHeight.ToString());
            SetIfMissing(node, "MaxCraftMass", model.DefaultLaunchSiteMaxMass.ToString());
            SetIfMissing(node, "MaxCraftParts", model.DefaultLaunchSiteMaxParts.ToString());
            SetIfMissing(node, "LaunchSiteIsHidden", "False");
            SetIfMissing(node, "OpenCloseState", "Open");
            SetIfMissing(node, "OpenCost", "0");
            SetIfMissing(node, "CloseValue", "0");

            if (string.IsNullOrEmpty(node.GetValue("LaunchPadTransform")))
            {
                Log.UserError("API:AddLaunchSite: no launch pad transform for " + model.name + ": set LaunchPadTransform in settings or DefaultLaunchPadTransform in the model");
                return null;
            }

            string siteName = Core.LaunchSiteManager.GetUniqueLaunchSiteName(string.IsNullOrEmpty(name) ? model.title : name.Trim());
            node.SetValue("LaunchSiteName", siteName, true);

            Core.LaunchSiteManager.CreateLaunchSite(instance, node);

            // RegisterLaunchSite refuses a site whose transform is missing in the model: undo then
            if (!Core.LaunchSiteManager.checkLaunchSiteExists(siteName))
            {
                Log.UserError("API:AddLaunchSite: the launch site " + siteName + " could not be registered (is the launch pad transform \"" + node.GetValue("LaunchPadTransform") + "\" in the model?)");
                DetachLaunchSite(instance);
                return null;
            }

            KKLaunchSite site = instance.launchSite;
            if (site.ILSIsActive && ILSConfig.DetectNavUtils())
            {
                ILSConfig.GenerateFullILSConfig(instance);
            }

            SaveInstance(instance);
            OnLaunchSiteAdded.Invoke(site);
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
            node.SetValue("LaunchSiteIsHidden", "False", true);
            node.SetValue("OpenCloseState", "Open", true);
            node.SetValue("OpenCost", "0", true);
            node.SetValue("CloseValue", "0", true);

            return AddLaunchSite(toUuid, string.IsNullOrEmpty(newName) ? source.LaunchSiteName : newName, node);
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
            newName = newName?.Trim();
            string oldName = site.LaunchSiteName;
            if (string.IsNullOrEmpty(newName) || newName == oldName)
            {
                return !string.IsNullOrEmpty(newName);
            }
            if (Core.LaunchSiteManager.checkLaunchSiteExists(newName))
            {
                Log.UserWarning("API:RenameLaunchSite: a launch site named " + newName + " already exists");
                return false;
            }

            bool wasOpen = site.isOpen;

            // unregistering closes the site: opened again below
            Core.LaunchSiteManager.DeleteLaunchSite(site);
            site.LaunchSiteName = newName;
            Core.LaunchSiteManager.RegisterLaunchSite(site);
            if (wasOpen)
            {
                Core.LaunchSiteManager.OpenLaunchSite(site);
            }

            if (ILSConfig.DetectNavUtils())
            {
                ILSConfig.RenameSite(oldName, newName);
            }

            RenameReferences(oldName, newName);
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

            string name = site.LaunchSiteName;
            if (site.ILSIsActive && ILSConfig.DetectNavUtils())
            {
                ILSConfig.DropILSConfig(name, true);
            }

            Core.LaunchSiteManager.DeleteLaunchSite(site);
            StaticInstance instance = site.staticInstance;
            DetachLaunchSite(instance);

            string replacement = (site.LaunchSiteType == SiteType.SPH) ? "Runway" : "LaunchPad";
            RenameReferences(name, replacement, false);

            SaveInstance(instance);
            OnLaunchSiteRemoved.Invoke(site);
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


        #region helpers

        private static StaticInstance GetInstanceForLaunchSite(string uuid, string caller)
        {
            if (!string.IsNullOrEmpty(uuid) && StaticDatabase.instancedByUUID.TryGetValue(uuid, out StaticInstance instance))
            {
                return instance;
            }
            Log.UserWarning("API:" + caller + ": can't find a static with the UUID: " + uuid);
            return null;
        }

        private static void SetIfMissing(ConfigNode node, string key, string value)
        {
            if (!node.HasValue(key) && value != null)
            {
                node.AddValue(key, value);
            }
        }

        /// <summary>
        /// Takes the launch site off the static and its group (after Core.LaunchSiteManager.DeleteLaunchSite, or when it
        /// was never registered).
        /// </summary>
        private static void DetachLaunchSite(StaticInstance instance)
        {
            if (instance.groupCenter != null && instance.launchSite != null)
            {
                instance.groupCenter.launchsites.Remove(instance.launchSite);
            }
            instance.launchSite = null;
            instance.hasLauchSites = false;
        }

        /// <summary>
        /// Points what refers to a launch site by its name to the new name: the default launch sites of KK and of
        /// the game, the last used one and (when the site itself was renamed) the landedAt of vessels on it.
        /// </summary>
        private static void RenameReferences(string oldName, string newName, bool vessels = true)
        {
            KerbalKonstructs kk = KerbalKonstructs.instance;
            if (kk.defaultVABlaunchsite == oldName) kk.defaultVABlaunchsite = (vessels ? newName : "LaunchPad");
            if (kk.defaultSPHlaunchsite == oldName) kk.defaultSPHlaunchsite = (vessels ? newName : "Runway");
            if (kk.lastLaunchSiteUsed == oldName) kk.lastLaunchSiteUsed = newName;

            Game game = HighLogic.CurrentGame;
            if (game == null)
            {
                return;
            }
            if (game.defaultVABLaunchSite == oldName) game.defaultVABLaunchSite = (vessels ? newName : "LaunchPad");
            if (game.defaultSPHLaunchSite == oldName) game.defaultSPHLaunchSite = (vessels ? newName : "Runway");

            if (!vessels)
            {
                return;
            }
            if (game.flightState != null)
            {
                foreach (ProtoVessel protoVessel in game.flightState.protoVessels)
                {
                    if (protoVessel != null && protoVessel.landedAt == oldName)
                    {
                        protoVessel.landedAt = newName;
                    }
                }
            }
            if (FlightGlobals.fetch != null)
            {
                foreach (Vessel vessel in FlightGlobals.Vessels)
                {
                    if (vessel != null && vessel.landedAt == oldName)
                    {
                        vessel.landedAt = newName;
                    }
                }
            }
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

        #endregion
    }
}
