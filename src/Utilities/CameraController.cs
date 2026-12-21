using System.Linq;
using UnityEngine;


namespace KerbalKonstructs.Core
{
    public class CameraController
    {
        private static Camera nearCam = null;

        public FlightCamera cam;
        public bool active = false;

        private Transform oldTarget;

        // the camera looks at a pivot that follows the selection's position but not its rotation: turning a static
        // (rotate gizmo, pitch / roll / yaw) would turn the camera with it, and the gizmo away from the mouse
        private GameObject pivot = null;
        private Transform followed = null;

        private float x = 0;
        private float y = 0;
        private float zoom = 10;

        public void enable(GameObject target)
        {

            cam = FlightCamera.fetch;
            if (cam)
            {
                active = true;
                Transform pivotTransform = CreatePivot(target.transform);
                if (KerbalKonstructs.useLegacyCamera)
                {

                    InputLockManager.SetControlLock(ControlTypes.CAMERACONTROLS, "KKCamControls");

                    cam.DeactivateUpdate();
                    oldTarget = cam.transform.parent;
                    //cam.updateActive = false;
                    cam.transform.parent = pivotTransform;
                    cam.transform.position = pivotTransform.position;
                }
                else
                {
                    // new camera code
                    cam.SetTargetTransform(pivotTransform);
                }
            }
            else
            {
                Log.UserError("FlightCamera doesn't exist!");
            }
        }

        /// <summary>
        /// The pivot at the target, upright (up from the planet) and facing the target's heading. A child of the
        /// target's parent, so it moves with the floating origin and the group center like the target.
        /// </summary>
        private Transform CreatePivot(Transform target)
        {
            DestroyPivot();
            followed = target;
            pivot = new GameObject("KKCameraPivot");
            if (target.parent != null)
            {
                pivot.transform.SetParent(target.parent, false);
            }
            pivot.transform.position = target.position;
            Vector3 up = FlightGlobals.getUpAxis(target.position);
            Vector3 forward = Vector3.ProjectOnPlane(target.forward, up);
            if (forward.sqrMagnitude < 0.0001f)
            {
                forward = Vector3.ProjectOnPlane(target.up, up);
            }
            pivot.transform.rotation = (forward.sqrMagnitude < 0.0001f) ? Quaternion.FromToRotation(Vector3.up, up) : Quaternion.LookRotation(forward, up);
            return pivot.transform;
        }


        private void DestroyPivot()
        {
            if (pivot != null)
            {
                Object.Destroy(pivot);
            }
            pivot = null;
            followed = null;
        }


        /// <summary>
        /// Every frame: the pivot follows the selection's position (it is moved by the editors and the gizmo)
        /// </summary>
        public void Follow()
        {
            if (!active || pivot == null || followed == null)
            {
                return;
            }
            pivot.transform.position = followed.position;
        }


        public void disable()
        {
            if (KerbalKonstructs.useLegacyCamera)
            {
                if (oldTarget != null)
                    cam.transform.parent = oldTarget;
                cam.ActivateUpdate();

                //for legacy control
                InputLockManager.RemoveControlLock("KKCamControls");
            }
            else
            {
                cam.SetTargetVessel(FlightGlobals.ActiveVessel);
            }
            DestroyPivot();
            active = false;
        }


        public void updateCamera()
        {
            bool needUpdate = false;
            if (Input.GetMouseButton(1))
            {
                x += Input.GetAxis("Mouse X") * cam.orbitSensitivity * 50.0f;
                y -= Input.GetAxis("Mouse Y") * cam.orbitSensitivity * 50.0f;
                needUpdate = true;
            }

            if (Input.GetAxis("Mouse ScrollWheel") != 0)
            {
                zoom = Mathf.Clamp(zoom - Input.GetAxis("Mouse ScrollWheel") * 100.0f, cam.minDistance, cam.maxDistance);
                needUpdate = true;
            }
            if (needUpdate)
            {
                cam.transform.localRotation = Quaternion.Euler(y, x, 0);

                cam.transform.localPosition = Vector3.Slerp(cam.transform.localPosition, Quaternion.Euler(y, x, 0) * new Vector3(0.0f, 0.0f, -zoom), Time.deltaTime * cam.sharpness);
                //cam.transform.localPosition = cam.transform.localPosition + Quaternion.Euler(y, x, 0) * new Vector3(0, 0, -zoom) * Time.deltaTime * cam.sharpness;
            }
        }

        /// <summary>
        /// Set the SpaceCenterCam to the location os the current LaunchSite
        /// </summary>
        /// <param name="currentSite"></param>
        // true once the stock camera start position has been saved to the KSC launch sites
        private static bool stockCamSaved = false;

        /// <summary>
        /// Saves the space center camera's own start position and heading (as KSP, or a planet pack, set it up)
        /// to the KSC launch sites LaunchPad and Runway. Must run in the space center scene before KK changes the camera;
        /// it only saves once per game session.
        /// </summary>
        internal static void SaveStockSpaceCenterCam()
        {
            // at a site on another body the camera was already moved there (OffworldSpaceCenter.StartCamera)
            if (stockCamSaved || OffworldSpaceCenter.Active)
            {
                return;
            }

            SpaceCenterCamera2 scCam = GetSceneSpaceCenterCam();
            if (scCam == null || string.IsNullOrEmpty(scCam.initialPositionTransformName))
            {
                Log.Normal("No space center camera found to save the KSC camera position from");
                return;
            }

            foreach (KKLaunchSite site in new KKLaunchSite[] { LaunchSiteManager.launchpad, LaunchSiteManager.runway })
            {
                site.cameraPQSName = scCam.pqsName;
                site.cameraTransformName = scCam.initialPositionTransformName;
                site.InitialCameraRotation = scCam.rotationInitial;
                site.cameraAltitude = scCam.altitudeInitial;
                site.cameraElevation = scCam.elevationInitial;
                site.cameraZoom = scCam.zoomInitial;
                site.hasStockCamera = true;
            }
            stockCamSaved = true;

            Log.Normal("Saved KSC camera: transform: " + scCam.initialPositionTransformName + ", heading: " + scCam.rotationInitial +
                ", altitude: " + scCam.altitudeInitial + ", elevation: " + scCam.elevationInitial + ", zoom: " + scCam.zoomInitial);
        }

        /// <summary>
        /// The camera of the loaded space center scene (FindObjectsOfTypeAll also returns prefabs and inactive copies)
        /// </summary>
        internal static SpaceCenterCamera2 GetSceneSpaceCenterCam()
        {
            SpaceCenterCamera2[] cams = Resources.FindObjectsOfTypeAll<SpaceCenterCamera2>();
            SpaceCenterCamera2 sceneCam = cams.FirstOrDefault(cam => cam.gameObject.scene.IsValid());
            return sceneCam ?? cams.FirstOrDefault();
        }

        /// <summary>
        /// Puts the space center camera back to the start position and heading saved for a KSC launch site
        /// </summary>
        private static void ApplyStockSpaceCenterCam(SpaceCenterCamera2 scCam, KKLaunchSite site)
        {
            scCam.pqsName = site.cameraPQSName;
            scCam.initialPositionTransformName = site.cameraTransformName;
            scCam.rotationInitial = site.InitialCameraRotation;
            scCam.altitudeInitial = site.cameraAltitude;
            scCam.elevationInitial = site.cameraElevation;
            scCam.zoomInitial = site.cameraZoom;

            // The camera nests itself under this transform in its Start(). If Start() has already run, do it here.
            Transform stockParent = site.body.pqsController.transform.Find(site.cameraTransformName);
            if (stockParent != null)
            {
                scCam.transform.parent = stockParent;
                scCam.transform.position = stockParent.position;
            }
            else
            {
                Log.UserWarning("Cannot find the KSC camera transform: " + site.cameraTransformName);
            }
            scCam.ResetCamera();
        }

        /// <summary>
        /// The Space Center camera at the site (with "focus last launch site", or always with focus: a site a mod asked
        /// for, see SpaceCenterFocus), else at the KSC
        /// </summary>
        public static void SetSpaceCenterCam(KKLaunchSite currentSite, bool focus = false)
        {
            focus = focus || KerbalKonstructs.focusLastLaunchSite;
            KKLaunchSite kscSite = LaunchSiteManager.launchpad;
            bool explicitOverride = OffworldSpaceCenter.HasSceneTargetOverride || OffworldSpaceCenter.HasPendingTargetOverride;

            // the Space Center scene runs at a site on another body: the camera started there (OffworldSpaceCenter). Its
            // view is chosen again now that the site's statics are in place (the automatic view looks at them)
            if (OffworldSpaceCenter.Active)
            {
                SpaceCenterCamera2 offworldCam = GetSceneSpaceCenterCam();
                bool cameraApplied = false;
                if (offworldCam != null && OffworldSpaceCenter.Anchor != null)
                {
                    try
                    {
                        SiteCameraView.Apply(offworldCam, OffworldSpaceCenter.FocusStatic, OffworldSpaceCenter.Site,
                            OffworldSpaceCenter.Anchor, OffworldSpaceCenter.Body.pqsController);
                        cameraApplied = true;
                    }
                    catch (System.Exception e)
                    {
                        Log.UserWarning("Could not set the camera view at " + OffworldSpaceCenter.TargetName + ": " + e.Message);
                    }
                }
                SiteCameraView.ShowWorld();
                KerbalKonstructs.scCamWasAltered = true;
                if (cameraApplied)
                {
                    OffworldSpaceCenter.ConsumeTargetOverride();
                }
                return;
            }
            if (explicitOverride && OffworldSpaceCenter.SceneTargetSite != null)
            {
                currentSite = OffworldSpaceCenter.SceneTargetSite;
            }
            SiteCameraView.placedSite = null;

            StaticInstance target = explicitOverride
                ? OffworldSpaceCenter.SceneTargetStatic
                : KerbalKonstructs.focusLastLaunchSite
                    ? OffworldSpaceCenter.GetTargetStatic(KerbalKonstructs.instance.lastLaunchSiteUsed) : null;
            bool cameraPlaced = false;
            bool cameraAppliedToTarget = false;
            if (target?.CelestialBody?.isHomeWorld == true &&
                GetSceneSpaceCenterCam() is SpaceCenterCamera2 camera && SiteCameraView.PlaceAtStatic(camera, target, null))
            {
                KerbalKonstructs.scCamWasAltered = true;
                cameraPlaced = true;
                cameraAppliedToTarget = explicitOverride;
            }
            if (!cameraPlaced && (focus || explicitOverride) &&
                currentSite.hasStockCamera && (currentSite.body.name == ConfigUtil.GetCelestialBody("HomeWorld").name))
            {
                // KSC launch sites: use the camera's own start position and heading
                foreach (SpaceCenterCamera2 scCam in Resources.FindObjectsOfTypeAll<SpaceCenterCamera2>())
                {
                    Log.Normal("Resetting to: " + currentSite.LaunchSiteName + " (KSC camera)");
                    ApplyStockSpaceCenterCam(scCam, currentSite);
                    cameraPlaced = true;
                    cameraAppliedToTarget = explicitOverride && OffworldSpaceCenter.SceneTargetSite != null;
                }
                KerbalKonstructs.scCamWasAltered = false;
            }
            else if (!cameraPlaced && (focus || explicitOverride) &&
                currentSite.body.name == ConfigUtil.GetCelestialBody("HomeWorld").name)
            {
                // the site's saved view, or one chosen to show the site and its group's buildings
                SpaceCenterCamera2 scCam = GetSceneSpaceCenterCam();
                if (scCam != null)
                {
                    Log.Normal("Resetting to: " + currentSite.LaunchSiteName);
                    if (!SiteCameraView.PlaceAtStatic(scCam, currentSite.staticInstance, currentSite))
                    {
                        // no static to look at: above the site, with its heading
                        scCam.rotationInitial = currentSite.InitialCameraRotation;
                        scCam.ResetCamera();
                    }
                    KerbalKonstructs.scCamWasAltered = true;
                    cameraPlaced = true;
                    cameraAppliedToTarget = explicitOverride && OffworldSpaceCenter.SceneTargetSite != null;
                }
            }

            if (!cameraPlaced && kscSite.hasStockCamera)
            {
                foreach (SpaceCenterCamera2 scCam in Resources.FindObjectsOfTypeAll<SpaceCenterCamera2>())
                {
                    Log.Normal("Resetting to KSC (KSC camera)");
                    ApplyStockSpaceCenterCam(scCam, kscSite);
                    cameraPlaced = true;
                }
                KerbalKonstructs.scCamWasAltered = false;
            }
            else if (!cameraPlaced)
            {
                foreach (SpaceCenterCamera2 scCam in Resources.FindObjectsOfTypeAll<SpaceCenterCamera2>())
                {

                    Log.Normal("Resetting to KSC");
                    Upgradeables.UpgradeableObject kscRnD = Resources.FindObjectsOfTypeAll<Upgradeables.UpgradeableObject>().Where(x => x.name == "FlagPole").First();
                    float nomHeight = 45f - (float)ConfigUtil.GetCelestialBody("HomeWorld").GetAltitude(kscRnD.gameObject.transform.position);
                    scCam.transform.parent = kscRnD.gameObject.transform;
                    scCam.transform.position = kscRnD.gameObject.transform.transform.position;
                    scCam.initialPositionTransformName = kscRnD.gameObject.transform.name;
                    scCam.pqsName = ConfigUtil.GetCelestialBody("HomeWorld").name;
                    scCam.altitudeInitial = nomHeight;
                    scCam.rotationInitial = -60;
                    scCam.ResetCamera();
                    KerbalKonstructs.scCamWasAltered = false;
                    cameraPlaced = true;
                }
            }

            SetNextMorningPoint(currentSite);

            TuneSCCam();

            // the camera is at the site: the world is drawn again (SpaceCenterCameraStartPatch hid it)
            SiteCameraView.ShowWorld();
            if (cameraAppliedToTarget)
            {
                OffworldSpaceCenter.ConsumeTargetOverride();
            }

        }

        internal static void TuneSCCam()
        {
            if (nearCam != null)
            {
                nearCam.nearClipPlane = 4f;
            }
            else
            {
                foreach (Camera cam in Resources.FindObjectsOfTypeAll<Camera>())
                {
                    if (cam.enabled)
                    {

                        if (cam.nearClipPlane < 1 && cam.farClipPlane > 200 && cam.nearClipPlane > 0.15 && cam.farClipPlane < 900)
                        {
                            nearCam = cam;
                            cam.nearClipPlane = 15f;
                        }
                    }
                }
            }
        }

        internal static void ResetNearCam()
        {
            if (nearCam != null)
            {
                nearCam.nearClipPlane = 0.21f;
            }
        }



        static void SetNextMorningPoint(KKLaunchSite launchSite)
        {
            double timeOfDawn = ((0.95 * (0.25 - launchSite.body.initialRotation / 360) - ((launchSite.refLon) / 360) + 1) % 1);

            KSP.UI.UIWarpToNextMorning.timeOfDawn = (timeOfDawn + 0.05);

            Log.Normal("Fixed the \"warp to next morning\" button: " + KSP.UI.UIWarpToNextMorning.timeOfDawn.ToString());
        }


    }
}
