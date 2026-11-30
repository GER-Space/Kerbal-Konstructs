using HarmonyLib;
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
    /// stored the home world there, but SetSpaceCentre() uses whatever they hold. Right before it runs, KK points them
    /// at the site's body and at an anchor transform under that body's PQS, on the ground at the site, and puts them
    /// back when the next scene is requested. The Space Center camera finds its PQS and pivot by name: they are set
    /// before it starts. KSP's vessel markers and "warp to morning" are made for the site too (Harmony patches below).
    ///
    /// KSP's buildings stay at the KSC: their buttons in KSP's building picker open the facilities (BuildingPickerPatch),
    /// and a small window goes back to the KSC (OffworldSpaceCenterWindow).
    /// Based on the Offworld Space Centers mod by yayafino (MIT license).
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
        // the Space Center scene being loaded shows the KSC (StockOnce was set when it was requested)
        private static bool stockThisLoad;

        private static readonly FieldInfo cbField = AccessTools.Field(typeof(PSystemSetup), "cb");
        private static readonly FieldInfo pqsField = AccessTools.Field(typeof(PSystemSetup), "pqs");
        private static readonly FieldInfo scTransformField = AccessTools.Field(typeof(PSystemSetup), "scTransform");

        private static object savedCb, savedPqs, savedScTransform;
        private static PQSMod_CelestialBodyTransform targetCb;
        private static bool swapped;

        // the camera's pivot height above the ground, as KK uses at home
        private const float cameraHeight = 45f;

        private static bool ReflectionOk => cbField != null && pqsField != null && scTransformField != null;

        private static KKCustomParameters0 Settings => HighLogic.CurrentGame?.Parameters.CustomParams<KKCustomParameters0>();


        #region scene

        /// <summary>
        /// GameEvents.onGameSceneLoadRequested: every scene starts from the home world
        /// </summary>
        internal static void OnSceneLoadRequested(GameScenes scene)
        {
            Restore();
            stockThisLoad = scene == GameScenes.SPACECENTER && StockOnce;
            StockOnce = false;
        }


        /// <summary>
        /// PSystemSetup.SetSpaceCentre (prefix): the Space Center scene is moved to the last launch site if it is on
        /// another body
        /// </summary>
        internal static void OnSetSpaceCentre(PSystemSetup setup)
        {
            if (swapped || stockThisLoad)
            {
                return;
            }
            try
            {
                KKLaunchSite site = TargetSite();
                if (site != null)
                {
                    Prepare(setup, site);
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


        private static void Prepare(PSystemSetup setup, KKLaunchSite site)
        {
            CelestialBody body = site.body;
            PQS pqs = body.pqsController;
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
            cbField.SetValue(setup, cbMod);
            pqsField.SetValue(setup, pqs);
            scTransformField.SetValue(setup, Anchor);

            // the camera looks for an active PQS: KSP may have switched the body's off
            if (!pqs.gameObject.activeSelf)
            {
                Log.Normal("PQS " + pqs.name + " was switched off: switching it on");
                pqs.gameObject.SetActive(true);
            }

            targetCb = cbMod;
            swapped = true;
            Site = site;
            Body = body;
            Active = true;
            Log.Normal("Space Center scene moved to " + site.LaunchSiteName + " on " + body.name + " (PQS " + pqs.name + ", active " + pqs.gameObject.activeInHierarchy +
                ", started " + pqs.isStarted + ", body transform mod on " + (cbMod.sphere != null ? cbMod.sphere.name : "no sphere yet") + ")");
        }


        /// <summary>
        /// PSystemSetup.SetSpaceCentre (postfix): KSP force-activates the body's PQS, but a PQS that starts for the first
        /// time resets that flag while it sets up (PQSMod_CelestialBodyTransform.OnSetup), so the terrain never comes on.
        /// The flag is set again and the sphere activated, targeted at the camera.
        /// </summary>
        internal static void AfterSetSpaceCentre()
        {
            if (!Active || targetCb == null || Body == null)
            {
                return;
            }
            PQS pqs = Body.pqsController;
            try
            {
                pqs.isDisabled = false;
                if (!pqs.gameObject.activeInHierarchy)
                {
                    pqs.gameObject.SetActive(true);
                }
                if (FlightCamera.fetch != null)
                {
                    pqs.SetTarget(FlightCamera.fetch.transform);
                }
                if (!pqs.isActive)
                {
                    pqs.ActivateSphere();
                }
                // after the sphere started: its setup resets the flag
                targetCb.forceActivate = true;
            }
            catch (Exception e)
            {
                Log.UserWarning("Could not switch on the terrain of " + Body.name + ": " + e);
            }
            Log.Normal("After SetSpaceCentre: PQS " + pqs.name + " active " + pqs.gameObject.activeInHierarchy + ", sphere active " + pqs.isActive +
                ", started " + pqs.isStarted + ", force " + targetCb.forceActivate + ", anchor under " + (Anchor.parent != null ? Anchor.parent.name : "nothing"));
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

        private static readonly AccessTools.FieldRef<SpaceCenterCamera2, PQS> cameraPqs = AccessTools.FieldRefAccess<SpaceCenterCamera2, PQS>("pqs");
        private static readonly AccessTools.FieldRef<SpaceCenterCamera2, Transform> cameraPivot = AccessTools.FieldRefAccess<SpaceCenterCamera2, Transform>("initialPosition");
        private static readonly AccessTools.FieldRef<SpaceCenterCamera2, Transform> cameraTransform = AccessTools.FieldRefAccess<SpaceCenterCamera2, Transform>("t");


        /// <summary>
        /// SpaceCenterCamera2.Start (prefix): the camera's PQS and pivot (by name), heading and height (it adds the
        /// terrain height at the pivot to the altitude)
        /// </summary>
        internal static void OnCameraStart(SpaceCenterCamera2 camera)
        {
            if (!Active || Anchor == null)
            {
                return;
            }
            camera.pqsName = Body.pqsController.gameObject.name;
            camera.initialPositionTransformName = Anchor.name;
            camera.rotationInitial = Site.InitialCameraRotation;
            camera.altitudeInitial = cameraHeight - terrainAltitude;
            // the camera keeps this PQS when it finds no active PQS of that name (it then found the home world's)
            cameraPqs(camera) = Body.pqsController;
            Log.Normal("Space Center camera start: PQS " + Body.pqsController.name + " active " + Body.pqsController.gameObject.activeInHierarchy +
                ", anchor " + Anchor.name + " under " + (Anchor.parent != null ? Anchor.parent.name : "nothing") + ", active " + Anchor.gameObject.activeInHierarchy);
        }


        /// <summary>
        /// SpaceCenterCamera2.Start (postfix): the camera looks its PQS and pivot up by name, which can find another
        /// object (KSP then logs "Cannot find transform" and the camera stays in space): they are set directly
        /// </summary>
        internal static void AfterCameraStart(SpaceCenterCamera2 camera)
        {
            if (!Active || Anchor == null)
            {
                return;
            }
            if (cameraPqs(camera) == Body.pqsController && cameraPivot(camera) == Anchor)
            {
                Log.Normal("Space Center camera at " + Anchor.name + ", camera active " + camera.gameObject.activeInHierarchy +
                    ", main camera " + (FlightCamera.fetch != null && FlightCamera.fetch.gameObject.activeInHierarchy));
                return;
            }
            Log.Normal("Space Center camera: found " + (cameraPqs(camera) != null ? cameraPqs(camera).name : "no PQS") + " / " +
                (cameraPivot(camera) != null ? cameraPivot(camera).name : "no pivot") + ", setting " + Body.pqsController.name + " / " + Anchor.name);
            cameraPqs(camera) = Body.pqsController;
            cameraPivot(camera) = Anchor;
            Transform pivot = cameraTransform(camera) ?? camera.transform;
            pivot.SetParent(Anchor, false);
            pivot.localPosition = Vector3.zero;
            pivot.localRotation = Quaternion.identity;
            camera.ResetCamera();
        }

        #endregion
    }


    /// <summary>
    /// Space Center scene: the facility window at a site on another body
    /// </summary>
    [KSPAddon(KSPAddon.Startup.SpaceCentre, false)]
    internal class OffworldSpaceCenterScene : MonoBehaviour
    {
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
    /// At a Space Center on another body: the site and its body, and a button to go to the KSC for one visit. The
    /// facilities are in KSP's building picker (BuildingPickerPatch).
    /// </summary>
    internal static class OffworldSpaceCenterWindow
    {
        private static PopupDialog dialog;
        private const string windowName = "KKOffworldSpaceCenter";
        private static readonly Vector2 defaultPosition = new Vector2(0.86f, 0.85f);
        private const float buttonWidth = 160f;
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
