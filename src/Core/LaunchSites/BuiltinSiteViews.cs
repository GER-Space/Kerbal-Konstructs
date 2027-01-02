using System;
using System.IO;
using UnityEngine;

namespace KerbalKonstructs.Core
{
    /// <summary>
    /// Camera views and preview images of the built-in launch sites (KSC2, KSP's own sites like Making History's), which
    /// have no config of their own. They ship with KK in GameData/KerbalKonstructs/BuiltinSites: KK_BuiltinSiteViews.cfg
    /// (the views, relative to the site's static like a site's CameraPosition and CameraDirection) and one
    /// &lt;body&gt;_&lt;site&gt;_preview.png each (the site's logo). They are set in the Space Center scene at the site, from the
    /// Space Center camera (the Base Manager's Space Center menu, in debug mode).
    /// </summary>
    internal static class BuiltinSiteViews
    {
        private const string folder = "GameData/KerbalKonstructs/BuiltinSites";
        private const string fileName = "KK_BuiltinSiteViews.cfg";
        private const string rootNodeName = "KK_BuiltinSiteViews";
        private const string siteNodeName = "SiteView";
        private const string previewSuffix = "_preview.png";
        private const string defaultLogo = "KerbalKonstructs/Assets/DefaultSiteLogo";

        private static string Folder => Path.Combine(KSPUtil.ApplicationRootPath, folder);
        private static string ConfigFile => Path.Combine(Folder, fileName);


        /// <summary>
        /// A built-in site whose view is kept here: KSC2 and KSP's own sites (the KSC's LaunchPad and Runway use the
        /// Space Center camera's own start)
        /// </summary>
        internal static bool IsBuiltin(KKLaunchSite site)
        {
            return site != null && site.isSquad && site != LaunchSiteManager.launchpad && site != LaunchSiteManager.runway &&
                site.body != null && site.staticInstance != null && site.staticInstance.gameObject != null;
        }


        /// <summary>
        /// The views and previews of the built-in sites (once they are added)
        /// </summary>
        internal static void LoadAll()
        {
            ConfigNode views = LoadViews();
            if (views == null)
            {
                return;
            }
            int count = 0;
            foreach (ConfigNode node in views.GetNodes(siteNodeName))
            {
                KKLaunchSite site = Find(node.GetValue("LaunchSiteName"), node.GetValue("Body"));
                string position = node.GetValue("CameraPosition");
                string direction = node.GetValue("CameraDirection");
                if (site == null || string.IsNullOrEmpty(position) || string.IsNullOrEmpty(direction))
                {
                    continue;
                }
                site.CameraPosition = ConfigNode.ParseVector3(position);
                site.CameraDirection = ConfigNode.ParseVector3(direction);
                LoadPreview(site);
                count++;
            }
            Log.Normal("Built-in site views loaded: " + count);
        }


        /// <summary>
        /// The Space Center camera's current view becomes the site's view, with a preview rendered from it
        /// </summary>
        internal static bool SaveView(KKLaunchSite site)
        {
            Camera camera = FlightCamera.fetch != null ? FlightCamera.fetch.mainCamera : null;
            if (!IsBuiltin(site) || camera == null)
            {
                return false;
            }
            SiteCameraView.Capture(site.staticInstance.transform, camera.transform, out Vector3 position, out Vector3 direction);
            site.CameraPosition = position;
            site.CameraDirection = direction;

            Texture2D preview = SitePreview.Render(camera.transform.position, camera.transform.rotation);
            if (preview != null)
            {
                try
                {
                    Directory.CreateDirectory(Folder);
                    File.WriteAllBytes(PreviewFile(site), preview.EncodeToPNG());
                    site.logo = preview;
                }
                catch (Exception e)
                {
                    Log.UserWarning("Could not save the preview of " + site.LaunchSiteName + ": " + e.Message);
                }
            }
            bool written = Write(site);
            Log.Normal("Built-in site view of " + site.LaunchSiteName + " saved: position " + position + ", direction " + direction);
            return written;
        }


        /// <summary>
        /// The site goes back to the automatic view and the default logo
        /// </summary>
        internal static bool ClearView(KKLaunchSite site)
        {
            if (!IsBuiltin(site))
            {
                return false;
            }
            site.CameraPosition = Vector3.zero;
            site.CameraDirection = Vector3.zero;
            try
            {
                string preview = PreviewFile(site);
                if (File.Exists(preview))
                {
                    File.Delete(preview);
                }
            }
            catch (Exception e)
            {
                Log.UserWarning("Could not delete the preview of " + site.LaunchSiteName + ": " + e.Message);
            }
            site.logo = GameDatabase.Instance.GetTexture(defaultLogo, false);
            Log.Normal("Built-in site view of " + site.LaunchSiteName + " cleared");
            return Write(site);
        }


        private static KKLaunchSite Find(string name, string bodyName)
        {
            if (LaunchSiteManager.allLaunchSites == null || string.IsNullOrEmpty(name))
            {
                return null;
            }
            foreach (KKLaunchSite site in LaunchSiteManager.allLaunchSites)
            {
                if (IsBuiltin(site) && site.LaunchSiteName == name && (string.IsNullOrEmpty(bodyName) || site.body.name == bodyName))
                {
                    return site;
                }
            }
            return null;
        }


        private static ConfigNode LoadViews()
        {
            if (!File.Exists(ConfigFile))
            {
                return null;
            }
            try
            {
                ConfigNode file = ConfigNode.Load(ConfigFile);
                return file != null ? file.GetNode(rootNodeName) : null;
            }
            catch (Exception e)
            {
                Log.UserWarning("Could not read " + ConfigFile + ": " + e.Message);
                return null;
            }
        }


        /// <summary>
        /// Writes the site's view into the file; the other sites' views stay as they are (also those of sites that are not
        /// loaded, e.g. without Making History)
        /// </summary>
        private static bool Write(KKLaunchSite site)
        {
            ConfigNode file = new ConfigNode();
            ConfigNode views = file.AddNode(rootNodeName);
            ConfigNode existing = LoadViews();
            if (existing != null)
            {
                foreach (ConfigNode node in existing.GetNodes(siteNodeName))
                {
                    if (node.GetValue("LaunchSiteName") == site.LaunchSiteName && node.GetValue("Body") == site.body.name)
                    {
                        continue;
                    }
                    views.AddNode(node);
                }
            }
            if (SiteCameraView.HasSavedView(site))
            {
                ConfigNode node = views.AddNode(siteNodeName);
                node.AddValue("LaunchSiteName", site.LaunchSiteName);
                node.AddValue("Body", site.body.name);
                node.AddValue("CameraPosition", ConfigNode.WriteVector(site.CameraPosition));
                node.AddValue("CameraDirection", ConfigNode.WriteVector(site.CameraDirection));
            }
            try
            {
                Directory.CreateDirectory(Folder);
                return file.Save(ConfigFile);
            }
            catch (Exception e)
            {
                Log.UserWarning("Could not write " + ConfigFile + ": " + e.Message);
                return false;
            }
        }


        private static string PreviewFile(KKLaunchSite site)
        {
            string name = site.body.name + "_" + site.LaunchSiteName;
            foreach (char invalid in Path.GetInvalidFileNameChars())
            {
                name = name.Replace(invalid, '_');
            }
            return Path.Combine(Folder, name.Replace(' ', '_') + previewSuffix);
        }


        private static void LoadPreview(KKLaunchSite site)
        {
            string file = PreviewFile(site);
            if (!File.Exists(file))
            {
                return;
            }
            try
            {
                Texture2D texture = new Texture2D(2, 2, TextureFormat.RGB24, false);
                if (texture.LoadImage(File.ReadAllBytes(file)))
                {
                    texture.wrapMode = TextureWrapMode.Clamp;
                    site.logo = texture;
                }
            }
            catch (Exception e)
            {
                Log.Normal("Could not load the preview of " + site.LaunchSiteName + ": " + e.Message);
            }
        }
    }
}
