using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace KerbalKonstructs.Core
{
    /// <summary>
    /// Preview images of launch sites (the launch site's logo in the base manager), rendered from the site's camera view
    /// with the world cameras only (sky, planets, terrain and statics; no UI and no editor markers).
    /// - "Save camera view" in the launch site editor renders one; Save writes it next to the site's config and makes it
    ///   the site's logo (LaunchSiteLogo), if the site has no logo of its own
    /// - sites without a logo get one when they are seen: in the Space Center scene at the site, or in flight within
    ///   2.5 km of it. Those are kept in KerbalKonstructs/Cache/SitePreviews (not loaded by KSP's database).
    /// - sites of a save game's statics (career buildings, statics spawned through the API) keep theirs in a folder of
    ///   that save game, Cache/SitePreviews/&lt;save game&gt;: two save games can have sites of the same name. Nothing of a
    ///   save game's site is written next to the configs in GameData.
    /// </summary>
    internal static class SitePreview
    {
        internal const int size = 270;
        private const string fileExtension = ".preview";
        internal const string fileSuffix = "_preview";
        private static string CacheFolder => Path.Combine(KSPUtil.ApplicationRootPath, "GameData/KerbalKonstructs/Cache/SitePreviews");
        // the cameras that draw the world, back to front
        private static readonly string[] cameraNames = { "GalaxyCamera", "Camera ScaledSpace", "Camera 01", "Camera 00" };


        /// <summary>
        /// The site shows the default logo: it gets a preview
        /// </summary>
        internal static bool NeedsPreview(KKLaunchSite site)
        {
            return site != null && !site.isSquad && site.staticInstance != null && (site.hasDefaultLogo || site.hasCachedPreview);
        }


        private static string CacheFile(KKLaunchSite site)
        {
            return Path.Combine(CacheFolderOf(site), FileName(site.body.name + "_" + site.LaunchSiteName) + fileExtension);
        }


        /// <summary>
        /// The cache folder, for a save game's site the save game's folder in it
        /// </summary>
        private static string CacheFolderOf(KKLaunchSite site)
        {
            if (IsInSavegame(site) && !string.IsNullOrEmpty(HighLogic.SaveFolder))
            {
                return Path.Combine(CacheFolder, FileName(HighLogic.SaveFolder));
            }
            return CacheFolder;
        }


        private static bool IsInSavegame(KKLaunchSite site)
        {
            return site.staticInstance != null && site.staticInstance.isInSavegame;
        }


        private static string FileName(string name)
        {
            foreach (char invalid in Path.GetInvalidFileNameChars())
            {
                name = name.Replace(invalid, '_');
            }
            return name;
        }


        /// <summary>
        /// A preview from the cache for a site without a logo (when the site is loaded)
        /// </summary>
        internal static void LoadCached(KKLaunchSite site)
        {
            if (site.body == null || string.IsNullOrEmpty(site.LaunchSiteName))
            {
                return;
            }
            string file = CacheFile(site);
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
                    site.hasCachedPreview = true;
                }
            }
            catch (Exception e)
            {
                Log.Normal("Could not load the preview of " + site.LaunchSiteName + ": " + e.Message);
            }
        }


        /// <summary>
        /// Keeps a rendered preview of a site without a logo in the cache and shows it
        /// </summary>
        internal static void StoreCached(KKLaunchSite site, Texture2D texture)
        {
            try
            {
                string file = CacheFile(site);
                Directory.CreateDirectory(Path.GetDirectoryName(file));
                File.WriteAllBytes(file, texture.EncodeToPNG());
                site.logo = texture;
                site.hasCachedPreview = true;
                Log.Normal("Preview of " + site.LaunchSiteName + " rendered");
            }
            catch (Exception e)
            {
                Log.UserWarning("Could not save the preview of " + site.LaunchSiteName + ": " + e.Message);
            }
        }


        /// <summary>
        /// The site's view was changed (API): a site without a logo of its own gets a new preview, at once when the site
        /// is in view (renderNow), else when it is seen next (in the Space Center scene at the site, or in flight near it)
        /// </summary>
        internal static void ViewChanged(KKLaunchSite site, bool renderNow)
        {
            if (!NeedsPreview(site))
            {
                return;
            }
            if (renderNow && site.staticInstance.gameObject != null && site.staticInstance.gameObject.activeInHierarchy)
            {
                View(site, out Vector3 position, out Quaternion rotation);
                Texture2D texture = Render(position, rotation);
                if (texture != null)
                {
                    StoreCached(site, texture);
                    SitePreviewGenerator.MarkRendered(site, true);
                    return;
                }
            }
            try
            {
                string file = CacheFile(site);
                if (File.Exists(file))
                {
                    File.Delete(file);
                }
            }
            catch (Exception e)
            {
                Log.Normal("Could not delete the preview of " + site.LaunchSiteName + ": " + e.Message);
            }
            site.hasCachedPreview = false;
            site.logo = GameDatabase.Instance.GetTexture("KerbalKonstructs/Assets/DefaultSiteLogo", false);
            SitePreviewGenerator.MarkRendered(site, false);
        }


        /// <summary>
        /// Writes a preview next to the site's config and makes it the site's logo, unless the site has a logo of its own
        /// (that isn't one of these previews)
        /// </summary>
        internal static void SaveWithSite(KKLaunchSite site, Texture2D texture)
        {
            bool ownLogo = !site.hasDefaultLogo && !site.hasCachedPreview && !string.IsNullOrEmpty(site.LaunchSiteLogo) && !site.LaunchSiteLogo.EndsWith(fileSuffix);
            if (ownLogo)
            {
                Log.Normal("The site " + site.LaunchSiteName + " has its own logo: the preview is not used");
                return;
            }
            if (IsInSavegame(site))
            {
                // a save game's site: in the save game's cache folder, not next to the configs
                StoreCached(site, texture);
                return;
            }
            try
            {
                string configPath = site.staticInstance.configPath;
                string folder = !string.IsNullOrEmpty(configPath) && configPath.Contains("/") ? configPath.Substring(0, configPath.LastIndexOf('/')) : ConfigUtil.NewInstanceDir(site.staticInstance.Group);
                string name = site.LaunchSiteName;
                foreach (char invalid in Path.GetInvalidFileNameChars())
                {
                    name = name.Replace(invalid, '_');
                }
                name = name.Replace(' ', '_') + fileSuffix;
                string directory = KSPUtil.ApplicationRootPath + "GameData/" + folder;
                Directory.CreateDirectory(directory);
                File.WriteAllBytes(Path.Combine(directory, name + ".png"), texture.EncodeToPNG());
                site.LaunchSiteLogo = folder + "/" + name;
                site.logo = texture;
                site.hasDefaultLogo = false;
                site.hasCachedPreview = false;
                // the cached one is replaced
                string cached = CacheFile(site);
                if (File.Exists(cached))
                {
                    File.Delete(cached);
                }
                Log.Normal("Preview of " + site.LaunchSiteName + " saved: " + site.LaunchSiteLogo);
            }
            catch (Exception e)
            {
                Log.UserWarning("Could not save the preview of " + site.LaunchSiteName + ": " + e.Message);
            }
        }


        /// <summary>
        /// Renders the world from a position and direction in local space (the flight camera's space) with copies of
        /// the world cameras: the UI and KK's markers are not in it
        /// </summary>
        internal static Texture2D Render(Vector3 position, Quaternion rotation)
        {
            Camera local = null;
            List<Camera> sources = new List<Camera>();
            foreach (string name in cameraNames)
            {
                foreach (Camera camera in Camera.allCameras)
                {
                    if (camera.name == name && camera.targetTexture == null)
                    {
                        sources.Add(camera);
                        if (name == "Camera 00")
                        {
                            local = camera;
                        }
                        break;
                    }
                }
            }
            if (local == null)
            {
                return null;
            }

            RenderTexture target = RenderTexture.GetTemporary(size, size, 24, RenderTextureFormat.ARGB32);
            RenderTexture active = RenderTexture.active;
            GameObject holder = new GameObject("KK_PreviewCamera");
            Camera preview = holder.AddComponent<Camera>();
            preview.enabled = false;
            GroupCenterMarkers.SetHidden(true);
            try
            {
                foreach (Camera source in sources)
                {
                    preview.CopyFrom(source);
                    preview.targetTexture = target;
                    preview.aspect = 1f;
                    preview.enabled = false;
                    Vector3 cameraPosition = position;
                    if (source.name == "Camera ScaledSpace")
                    {
                        cameraPosition = source.transform.position + (position - local.transform.position) * ScaledSpace.InverseScaleFactor;
                    }
                    else if (source.name == "GalaxyCamera")
                    {
                        cameraPosition = source.transform.position;
                    }
                    holder.transform.SetPositionAndRotation(cameraPosition, rotation);
                    preview.Render();
                }
                RenderTexture.active = target;
                Texture2D texture = new Texture2D(size, size, TextureFormat.RGB24, false);
                texture.ReadPixels(new Rect(0, 0, size, size), 0, 0);
                texture.Apply(false);
                texture.wrapMode = TextureWrapMode.Clamp;
                return texture;
            }
            catch (Exception e)
            {
                Log.UserWarning("Could not render a preview: " + e.Message);
                return null;
            }
            finally
            {
                GroupCenterMarkers.SetHidden(false);
                RenderTexture.active = active;
                RenderTexture.ReleaseTemporary(target);
                UnityEngine.Object.Destroy(holder);
            }
        }


        /// <summary>
        /// The site's view (saved, or the automatic one) in local space
        /// </summary>
        internal static void View(KKLaunchSite site, out Vector3 position, out Quaternion rotation)
        {
            Transform siteTransform = site.staticInstance.transform;
            Vector3 direction;
            if (SiteCameraView.HasSavedView(site))
            {
                position = siteTransform.position + siteTransform.rotation * site.CameraPosition;
                direction = siteTransform.rotation * site.CameraDirection.normalized;
            }
            else
            {
                SiteCameraView.AutomaticView(site, out position, out direction);
            }
            Vector3 up = (position - site.body.transform.position).normalized;
            rotation = Quaternion.LookRotation(direction, up);
        }
    }


    /// <summary>
    /// Renders previews of the sites without a logo when they are seen: in the Space Center scene at the site (its
    /// camera's first view) and in flight near the site
    /// </summary>
    [KSPAddon(KSPAddon.Startup.AllGameScenes, false)]
    internal class SitePreviewGenerator : MonoBehaviour
    {
        private const float flightRange = 2500f;
        private const float checkInterval = 5f;
        // a site is rendered once per game session
        private static readonly HashSet<KKLaunchSite> rendered = new HashSet<KKLaunchSite>();


        /// <summary>
        /// The site's preview is (or is no longer) rendered in this game session
        /// </summary>
        internal static void MarkRendered(KKLaunchSite site, bool isRendered)
        {
            if (isRendered)
            {
                rendered.Add(site);
            }
            else
            {
                rendered.Remove(site);
            }
        }


        private IEnumerator Start()
        {
            if (HighLogic.LoadedScene == GameScenes.SPACECENTER)
            {
                // the terrain and the statics load first
                yield return new WaitForSeconds(8f);
                KKLaunchSite site = SiteCameraView.placedSite;
                Camera camera = FlightCamera.fetch != null ? FlightCamera.fetch.mainCamera : null;
                if (site != null && camera != null && SitePreview.NeedsPreview(site) && !site.hasCachedPreview && !rendered.Contains(site))
                {
                    rendered.Add(site);
                    Texture2D texture = SitePreview.Render(camera.transform.position, camera.transform.rotation);
                    if (texture != null)
                    {
                        SitePreview.StoreCached(site, texture);
                    }
                }
            }
            else if (HighLogic.LoadedScene == GameScenes.FLIGHT)
            {
                yield return new WaitForSeconds(10f);
                while (true)
                {
                    CheckFlight();
                    yield return new WaitForSeconds(checkInterval);
                }
            }
        }


        private static void CheckFlight()
        {
            Vessel vessel = FlightGlobals.ActiveVessel;
            if (vessel == null || MapView.MapIsEnabled || !FlightGlobals.ready)
            {
                return;
            }
            foreach (KKLaunchSite site in LaunchSiteManager.allLaunchSites)
            {
                if (site.body != vessel.mainBody || rendered.Contains(site) || site.hasCachedPreview || !SitePreview.NeedsPreview(site) ||
                    site.staticInstance.gameObject == null || !site.staticInstance.gameObject.activeInHierarchy)
                {
                    continue;
                }
                if (Vector3.Distance(site.staticInstance.transform.position, vessel.transform.position) > flightRange)
                {
                    continue;
                }
                rendered.Add(site);
                SitePreview.View(site, out Vector3 position, out Quaternion rotation);
                Texture2D texture = SitePreview.Render(position, rotation);
                if (texture != null)
                {
                    SitePreview.StoreCached(site, texture);
                }
                // one per check
                return;
            }
        }
    }
}
