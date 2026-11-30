using KerbalKonstructs.UI2;
using KSP.Localization;
using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;

namespace KerbalKonstructs.Core
{
    /// <summary>
    /// "Focus last LaunchSite" for launch sites on other planets and moons: the real Space Center scene runs on that
    /// body, at the site (KK setting "Focus launch sites on other planets").
    ///
    /// KSP sets the Space Center scene up from three fields of PSystemSetup: the PQS mod of the body to activate and to
    /// use as the rotating frame (cb), the PQS (pqs) and the transform the floating origin goes to (scTransform). KSP
    /// stored the home world there, but SetSpaceCentre() uses whatever they hold. When the Space Center scene is
    /// requested, KK points them at the site's body and at an anchor transform under that body's PQS, on the ground at
    /// the site, and puts them back when the next scene is requested. The Space Center camera finds its PQS and pivot
    /// by name, so those are set before it starts and corrected afterwards (CameraController.SetSpaceCenterCam).
    ///
    /// KSP's buildings only exist at the KSC, so a small window offers the facilities (OffworldSpaceCenterWindow).
    /// Based on the Offworld Space Centers mod by yayafino (MIT license), done here without Harmony.
    /// </summary>
    internal static class OffworldSpaceCenter
    {
        internal static bool Active { get; private set; }
        internal static KKLaunchSite Site { get; private set; }
        internal static CelestialBody Body { get; private set; }
        internal static Transform Anchor { get; private set; }

        /// <summary>
        /// Set before loading the Space Center scene that must show the KSC this once ("Go to the KSC")
        /// </summary>
        internal static bool StockOnce;

        private static readonly BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
        private static readonly FieldInfo cbField = typeof(PSystemSetup).GetField("cb", flags);
        private static readonly FieldInfo pqsField = typeof(PSystemSetup).GetField("pqs", flags);
        private static readonly FieldInfo scTransformField = typeof(PSystemSetup).GetField("scTransform", flags);
        private static readonly FieldInfo cameraPqsField = typeof(SpaceCenterCamera2).GetField("pqs", flags);
        private static readonly FieldInfo cameraPivotField = typeof(SpaceCenterCamera2).GetField("initialPosition", flags);

        private static object savedCb, savedPqs, savedScTransform;
        private static PQSMod_CelestialBodyTransform targetCb;
        private static bool swapped;

        // the camera's pivot height above the ground, as KK uses at home
        private const float cameraHeight = 45f;

        private static bool ReflectionOk => cbField != null && pqsField != null && scTransformField != null;

        private static KKCustomParameters0 Settings => HighLogic.CurrentGame?.Parameters.CustomParams<KKCustomParameters0>();


        #region scene

        /// <summary>
        /// GameEvents.onGameSceneLoadRequested: every scene starts from the home world; the Space Center scene is moved
        /// to the last launch site if it is on another body
        /// </summary>
        internal static void OnSceneLoadRequested(GameScenes scene)
        {
            Restore();
            bool stock = StockOnce;
            StockOnce = false;
            if (scene != GameScenes.SPACECENTER || stock)
            {
                return;
            }
            try
            {
                KKLaunchSite site = TargetSite();
                if (site != null)
                {
                    Prepare(site);
                }
            }
            catch (Exception e)
            {
                Log.UserWarning("Could not move the Space Center to the last launch site: " + e);
                Restore();
            }
        }


        /// <summary>
        /// The last launch site, if the Space Center scene should be shown there
        /// </summary>
        private static KKLaunchSite TargetSite()
        {
            KKCustomParameters0 settings = Settings;
            if (!ReflectionOk || settings == null || !settings.focusLastLaunchSite || !settings.focusOffworldLaunchSites)
            {
                return null;
            }
            KKLaunchSite site = LaunchSiteManager.GetLaunchSiteByName(LastLaunchSiteName());
            if (site == null || site.body == null || site.body.isHomeWorld || site.body.pqsController == null || site.staticInstance == null)
            {
                return null;
            }
            return site;
        }


        /// <summary>
        /// KK loads its settings from the save in the Space Center scene, after it was set up: right after the game was
        /// loaded (from the main menu) they are read from the save instead
        /// </summary>
        private static string LastLaunchSiteName()
        {
            if (KerbalKonstructs.gameTime == -1d && HighLogic.CurrentGame != null)
            {
                foreach (ProtoScenarioModule module in HighLogic.CurrentGame.scenarios)
                {
                    if (module == null || module.moduleName != "KerbalKonstructsSettings")
                    {
                        continue;
                    }
                    ConfigNode settings = module.GetData()?.GetNode("KKSettings");
                    string name = settings?.GetValue("lastLaunchSiteUsed");
                    if (!string.IsNullOrEmpty(name))
                    {
                        return name;
                    }
                }
            }
            return KerbalKonstructs.instance.lastLaunchSiteUsed;
        }


        private static void Prepare(KKLaunchSite site)
        {
            PSystemSetup setup = PSystemSetup.Instance;
            CelestialBody body = site.body;
            PQS pqs = body.pqsController;
            if (setup == null)
            {
                return;
            }
            PQSMod_CelestialBodyTransform cbMod = null;
            foreach (PQSMod_CelestialBodyTransform mod in pqs.GetComponentsInChildren<PQSMod_CelestialBodyTransform>(true))
            {
                if (cbMod == null || mod.sphere == pqs)
                {
                    cbMod = mod;
                }
            }
            if (cbMod == null)
            {
                Log.UserWarning("No PQSMod_CelestialBodyTransform on " + body.name + ": the Space Center stays at the KSC");
                return;
            }

            Anchor = CreateAnchor(site, pqs);
            savedCb = cbField.GetValue(setup);
            savedPqs = pqsField.GetValue(setup);
            savedScTransform = scTransformField.GetValue(setup);
            // KSP switches the PQS in its field off when the scene changes: make sure the home world's isn't left on
            if (savedCb is PQSMod_CelestialBodyTransform homeCb)
            {
                homeCb.forceActivate = false;
            }
            cbField.SetValue(setup, cbMod);
            pqsField.SetValue(setup, pqs);
            scTransformField.SetValue(setup, Anchor);

            targetCb = cbMod;
            swapped = true;
            Site = site;
            Body = body;
            Active = true;
            Log.Normal("Space Center scene moved to " + site.LaunchSiteName + " on " + body.name);
        }


        /// <summary>
        /// Puts PSystemSetup back on the home world
        /// </summary>
        private static void Restore()
        {
            if (swapped)
            {
                try
                {
                    PSystemSetup setup = PSystemSetup.Instance;
                    if (setup != null)
                    {
                        cbField.SetValue(setup, savedCb);
                        pqsField.SetValue(setup, savedPqs);
                        scTransformField.SetValue(setup, savedScTransform);
                    }
                    if (targetCb != null)
                    {
                        targetCb.forceActivate = false;
                    }
                    if (Body != null)
                    {
                        Body.inverseRotation = false;
                        if (Body.orbitDriver != null)
                        {
                            Body.orbitDriver.reverse = false;
                        }
                    }
                }
                catch (Exception e)
                {
                    Log.UserWarning("Could not move the Space Center back to the home world: " + e.Message);
                }
            }
            swapped = false;
            savedCb = savedPqs = savedScTransform = null;
            targetCb = null;
            Active = false;
            Site = null;
            Body = null;
            Anchor = null;
        }


        /// <summary>
        /// A plain transform under the body's PQS, on the ground at the site, +Y up and turned like the site's static.
        /// Not a PQSCity: PQSCity switches its children off whenever the sphere resets, which would switch off the
        /// camera nested under it.
        /// </summary>
        private static Transform CreateAnchor(KKLaunchSite site, PQS pqs)
        {
            string name = "KK_SpaceCenter_" + site.LaunchSiteName.Replace(' ', '_');
            Transform existing = pqs.transform.Find(name);
            GameObject anchor;
            if (existing != null)
            {
                anchor = existing.gameObject;
                // the previous scene's camera added one; the new camera adds its own
                foreach (SurfaceObject surfaceObject in anchor.GetComponents<SurfaceObject>())
                {
                    UnityEngine.Object.DestroyImmediate(surfaceObject);
                }
            }
            else
            {
                anchor = new GameObject(name);
                anchor.transform.SetParent(pqs.transform, false);
            }
            StaticInstance instance = site.staticInstance;
            Vector3d radial = site.body.GetRelSurfaceNVector(instance.RefLatitude, instance.RefLongitude).normalized;
            double height = pqs.radius;
            try
            {
                double surface = pqs.GetSurfaceHeight(radial);
                if (!double.IsNaN(surface) && !double.IsInfinity(surface) && surface > 0d)
                {
                    height = surface;
                }
            }
            catch (Exception e)
            {
                Log.Normal("No terrain height at " + site.LaunchSiteName + ", using the sea level: " + e.Message);
            }
            terrainAltitude = (float)(height - pqs.radius);
            anchor.transform.localPosition = (Vector3)(radial * height);
            anchor.transform.localRotation = Quaternion.FromToRotation(Vector3.up, anchor.transform.localPosition.normalized) * Quaternion.AngleAxis(instance.RotationAngle, Vector3.up);
            anchor.transform.localScale = Vector3.one;
            return anchor.transform;
        }

        private static float terrainAltitude;

        #endregion


        #region camera

        /// <summary>
        /// The camera's settings for the site: its PQS and pivot (by name), heading and height (it adds the terrain
        /// height at the pivot to the altitude)
        /// </summary>
        private static void ApplyCameraSettings(SpaceCenterCamera2 camera)
        {
            camera.pqsName = Body.pqsController.gameObject.name;
            camera.initialPositionTransformName = Anchor.name;
            camera.rotationInitial = Site.InitialCameraRotation;
            camera.altitudeInitial = cameraHeight - terrainAltitude;
        }


        private static IEnumerable<SpaceCenterCamera2> SceneCameras()
        {
            foreach (SpaceCenterCamera2 camera in Resources.FindObjectsOfTypeAll<SpaceCenterCamera2>())
            {
                // FindObjectsOfTypeAll also returns prefabs
                if (camera != null && camera.gameObject.scene.IsValid())
                {
                    yield return camera;
                }
            }
        }


        /// <summary>
        /// Before the camera starts (Space Center scene loaded)
        /// </summary>
        internal static void PrepareCamera()
        {
            if (!Active || Anchor == null)
            {
                return;
            }
            foreach (SpaceCenterCamera2 camera in SceneCameras())
            {
                ApplyCameraSettings(camera);
            }
        }


        /// <summary>
        /// After the camera started (KK's Space Center scene setup): its PQS and pivot fields, its parent, a reset
        /// </summary>
        internal static void FixCamera()
        {
            if (!Active || Anchor == null)
            {
                return;
            }
            foreach (SpaceCenterCamera2 camera in SceneCameras())
            {
                try
                {
                    ApplyCameraSettings(camera);
                    cameraPqsField?.SetValue(camera, Body.pqsController);
                    cameraPivotField?.SetValue(camera, Anchor);
                    camera.transform.parent = Anchor;
                    camera.transform.position = Anchor.position;
                    camera.ResetCamera();
                }
                catch (Exception e)
                {
                    Log.UserWarning("Could not move the Space Center camera to " + Site.LaunchSiteName + ": " + e.Message);
                }
            }
        }

        #endregion
    }


    /// <summary>
    /// Space Center scene: the camera's settings before it starts, and the facility window at a site on another body
    /// </summary>
    [KSPAddon(KSPAddon.Startup.SpaceCentre, false)]
    internal class OffworldSpaceCenterScene : MonoBehaviour
    {
        private void Awake()
        {
            OffworldSpaceCenter.PrepareCamera();
        }


        private void Start()
        {
            if (OffworldSpaceCenter.Active)
            {
                OffworldSpaceCenterWindow.Open();
                ScreenMessages.PostScreenMessage(OffworldSpaceCenter.Site.LaunchSiteName + " Space Center", 4f, ScreenMessageStyle.UPPER_CENTER);
            }
        }


        private void OnDestroy()
        {
            OffworldSpaceCenterWindow.Close();
        }
    }


    /// <summary>
    /// KSP's buildings only exist at the KSC: at a Space Center on another body this window opens the facilities
    /// (the stock screens of Astronaut Complex, R&amp;D, Mission Control and Administration open right there) and goes
    /// to the KSC for one visit.
    /// </summary>
    internal static class OffworldSpaceCenterWindow
    {
        private static PopupDialog dialog;
        private const string windowName = "KKOffworldSpaceCenter";
        private static readonly Vector2 defaultPosition = new Vector2(0.86f, 0.75f);
        private const float buttonWidth = 200f;
        private const float buttonHeight = 26f;


        internal static void Open()
        {
            if (dialog != null || !OffworldSpaceCenter.Active)
            {
                return;
            }
            KKLaunchSite site = OffworldSpaceCenter.Site;
            List<DialogGUIBase> content = new List<DialogGUIBase>
            {
                new DialogGUILabel(site.body.bodyDisplayName.LocalizeRemoveGender()),
                Button("Vehicle Assembly Building", () => EditorDriver.StartEditor(EditorFacility.VAB)),
                Button("Space Plane Hangar", () => EditorDriver.StartEditor(EditorFacility.SPH)),
                Button("Tracking Station", () => LoadScene(GameScenes.TRACKSTATION, false)),
                Button("Astronaut Complex", () => GameEvents.onGUIAstronautComplexSpawn.Fire()),
                Button("Research and Development", () => GameEvents.onGUIRnDComplexSpawn.Fire()),
                Button("Mission Control", () => GameEvents.onGUIMissionControlSpawn.Fire()),
                Button("Administration", () => GameEvents.onGUIAdministrationFacilitySpawn.Fire()),
                new DialogGUISpace(6f),
                Button("Go to the KSC", () => LoadScene(GameScenes.SPACECENTER, true))
            };
            Rect windowRect = new Rect(WindowManager2.GetPosition(windowName, defaultPosition), new Vector2(buttonWidth + 24f, 10f));
            MultiOptionDialog options = new MultiOptionDialog(windowName, null, site.LaunchSiteName, HighLogic.UISkin, windowRect,
                new DialogGUIVerticalLayout(false, false, 3f, new RectOffset(4, 4, 4, 4), TextAnchor.UpperCenter, content.ToArray()));
            dialog = PopupDialog.SpawnPopupDialog(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), options, false, HighLogic.UISkin, false);
            KKWindowDrag.Attach(dialog);
        }


        internal static void Close()
        {
            if (dialog == null)
            {
                return;
            }
            WindowManager2.SavePosition(dialog);
            dialog.Dismiss();
            dialog = null;
        }


        private static DialogGUIButton Button(string text, Callback onClick)
        {
            return new DialogGUIButton(text, onClick, buttonWidth, buttonHeight, false);
        }


        /// <summary>
        /// Saves the game and loads the scene; "Go to the KSC" shows the KSC this once
        /// </summary>
        private static void LoadScene(GameScenes scene, bool stockSpaceCenter)
        {
            GamePersistence.SaveGame("persistent", HighLogic.SaveFolder, SaveMode.OVERWRITE);
            OffworldSpaceCenter.StockOnce = stockSpaceCenter;
            HighLogic.LoadScene(scene);
        }
    }
}
