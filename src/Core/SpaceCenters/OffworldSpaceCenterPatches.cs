using HarmonyLib;
using KSP.Localization;
using KSP.UI;
using KSP.UI.Screens;
using KSP.UI.Screens.SpaceCenter;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using UnityEngine;
using UnityEngine.UI;

namespace KerbalKonstructs.Core
{
    /// <summary>
    /// Harmony patches of the Space Center scene at a launch site on another body (OffworldSpaceCenter).
    /// Based on the Offworld Space Centers mod by yayafino (MIT license).
    /// </summary>
    [HarmonyPatch(typeof(PSystemSetup), "SetSpaceCentre")]
    internal static class SetSpaceCentrePatch
    {
        private static void Prefix(PSystemSetup __instance)
        {
            OffworldSpaceCenter.OnSetSpaceCentre(__instance);
        }

        private static void Postfix()
        {
            OffworldSpaceCenter.AfterSetSpaceCentre();
        }
    }


    /// <summary>
    /// Runs before other mods' prefixes (Kopernicus replaces Start with one for the home world): returning false also
    /// skips their prefixes
    /// </summary>
    [HarmonyPatch(typeof(SpaceCenterCamera2), "Start")]
    internal static class SpaceCenterCameraStartPatch
    {
        [HarmonyPriority(Priority.First)]
        private static bool Prefix(SpaceCenterCamera2 __instance)
        {
            return OffworldSpaceCenter.StartCamera(__instance);
        }

        /// <summary>
        /// KK moves the camera to the launch site's view after the scene loaded (CameraController.SetSpaceCenterCam;
        /// at a site on another body again, when the site's statics are in place): until then the world is not drawn,
        /// so the camera's first view (on the home world the KSC's, facing sideways) does not show
        /// </summary>
        private static void Postfix(SpaceCenterCamera2 __instance)
        {
            if (OffworldSpaceCenter.Active || KerbalKonstructs.scCamWasAltered || KerbalKonstructs.focusLastLaunchSite || SpaceCenterFocus.HasRequest)
            {
                SiteCameraView.HideWorld(__instance);
            }
        }
    }


    /// <summary>
    /// KSP's building picker (the facility buttons on the left) lists the buildings it finds active in the scene. At a
    /// site on another body the KSC's buildings are switched off with the home world, so it lists them as they are:
    /// the current level of each facility, under the switched off planet or KSC.
    /// </summary>
    [HarmonyPatch(typeof(BuildingPicker), "ConstructBuildingList")]
    internal static class BuildingPickerPatch
    {
        private static readonly MethodInfo buildingsMethod = AccessTools.Method(typeof(BuildingPickerPatch), nameof(Buildings));

        private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions) => ReplaceBuildingSearch(instructions, "KSP's building picker");

        /// <summary>
        /// Every Object.FindObjectsOfType&lt;SpaceCenterBuilding&gt;() becomes BuildingPickerPatch.Buildings()
        /// </summary>
        internal static IEnumerable<CodeInstruction> ReplaceBuildingSearch(IEnumerable<CodeInstruction> instructions, string what)
        {
            List<CodeInstruction> code = new List<CodeInstruction>(instructions);
            int replaced = 0;
            for (int i = 0; i < code.Count; i++)
            {
                if (IsFindBuildings(code[i]))
                {
                    code[i] = new CodeInstruction(OpCodes.Call, buildingsMethod).WithLabels(code[i].labels).WithBlocks(code[i].blocks);
                    replaced++;
                }
            }
            if (replaced == 0)
            {
                Log.UserWarning(what + ": the building search was not found, the facility buttons may stay empty at sites on other planets");
            }
            return code;
        }

        private static readonly FieldInfo facilityInfosField = AccessTools.Field(typeof(BuildingPicker), "faciltyInfos");

        /// <summary>
        /// KSP only builds the buttons when every facility of its list has a building (otherwise it shows nothing, without
        /// a message). At a site on another body a facility it can't find (e.g. a mod's building that only exists while
        /// the home world is on) just gets no button: KSP's button setup skips facilities without a building.
        /// </summary>
        private static void Postfix(BuildingPicker __instance, ref bool __result)
        {
            if (!OffworldSpaceCenter.Active || __result)
            {
                return;
            }
            List<string> missing = new List<string>();
            if (facilityInfosField?.GetValue(__instance) is Array infos)
            {
                foreach (object info in infos)
                {
                    if (info == null)
                    {
                        continue;
                    }
                    Traverse entry = Traverse.Create(info);
                    if (entry.Field("scBuilding").GetValue<SpaceCenterBuilding>() == null)
                    {
                        missing.Add(entry.Field("name").GetValue<string>());
                    }
                }
            }
            Log.Normal("Building picker: no building for " + string.Join(", ", missing) + "; showing the others");
            __result = true;
        }


        /// <summary>
        /// Object.FindObjectsOfType&lt;SpaceCenterBuilding&gt;()
        /// </summary>
        private static bool IsFindBuildings(CodeInstruction instruction)
        {
            return (instruction.opcode == OpCodes.Call || instruction.opcode == OpCodes.Callvirt) && instruction.operand is MethodInfo method &&
                method.Name == nameof(UnityEngine.Object.FindObjectsOfType) && method.IsGenericMethod && method.GetParameters().Length == 0 &&
                method.GetGenericArguments()[0] == typeof(SpaceCenterBuilding);
        }


        internal static SpaceCenterBuilding[] Buildings()
        {
            if (!OffworldSpaceCenter.Active)
            {
                return UnityEngine.Object.FindObjectsOfType<SpaceCenterBuilding>();
            }
            // one per facility: the current level if it can be told, otherwise the first found
            Dictionary<string, SpaceCenterBuilding> current = new Dictionary<string, SpaceCenterBuilding>();
            Dictionary<string, SpaceCenterBuilding> other = new Dictionary<string, SpaceCenterBuilding>();
            foreach (SpaceCenterBuilding building in Resources.FindObjectsOfTypeAll<SpaceCenterBuilding>())
            {
                // not prefabs
                if (building == null || !building.gameObject.scene.IsValid() || string.IsNullOrEmpty(building.facilityName))
                {
                    continue;
                }
                Dictionary<string, SpaceCenterBuilding> list = IsCurrent(building.transform) ? current : other;
                if (!list.ContainsKey(building.facilityName))
                {
                    list.Add(building.facilityName, building);
                }
            }
            foreach (KeyValuePair<string, SpaceCenterBuilding> entry in other)
            {
                if (!current.ContainsKey(entry.Key))
                {
                    current.Add(entry.Key, entry.Value);
                }
            }
            Log.Normal("Building picker at " + OffworldSpaceCenter.Site.LaunchSiteName + ": " + string.Join(", ", current.Keys));
            return new List<SpaceCenterBuilding>(current.Values).ToArray();
        }

        /// <summary>
        /// Everything between the building and the KSC (its PQSCity) or the planet's terrain is switched on: a
        /// facility's other levels are switched off. The KSC switches its own children off with the planet, so the
        /// objects right under it don't count.
        /// </summary>
        internal static bool IsCurrent(Transform transform)
        {
            for (Transform child = transform; child != null; child = child.parent)
            {
                Transform parent = child.parent;
                if (parent == null)
                {
                    return false;
                }
                if (IsBoundary(child) || IsBoundary(parent))
                {
                    return true;
                }
                if (!child.gameObject.activeSelf)
                {
                    return false;
                }
            }
            return false;
        }

        private static bool IsBoundary(Transform transform)
        {
            return transform.GetComponent<PQS>() != null || transform.GetComponent<PQSCity>() != null || transform.GetComponent<PQSCity2>() != null;
        }
    }


    /// <summary>
    /// ResearchBodies adds its Observatory to KSP's building picker by rebuilding the picker's facility list from the
    /// buildings it finds active in the scene. At a site on another body that is none (the KSC is switched off with
    /// the home world), so the list ended up empty and the picker showed no buttons. Its search gets the same
    /// buildings as the picker's (only when ResearchBodies is installed).
    /// </summary>
    [HarmonyPatch]
    internal static class ResearchBodiesPickerPatch
    {
        internal const BindingFlags AnyMember = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;

        /// <summary>
        /// ResearchBodies' observatory addon. Plain reflection: never throws, also when ResearchBodies isn't installed
        /// (then null, and the ResearchBodies patches are skipped)
        /// </summary>
        internal static Type ObservatoryType()
        {
            foreach (Assembly assembly in AppDomain.CurrentDomain.GetAssemblies())
            {
                Type observatory = assembly.GetType("ResearchBodies.ResearchBodies_Observatory", false);
                if (observatory != null)
                {
                    return observatory;
                }
            }
            return null;
        }

        private static MethodBase TargetMethod() => ObservatoryType()?.GetMethod("setupBuildingPicker", AnyMember);

        private static bool Prepare() => TargetMethod() != null;

        private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions) => BuildingPickerPatch.ReplaceBuildingSearch(instructions, "ResearchBodies' building picker setup");
    }


    /// <summary>
    /// ResearchBodies builds its observatory as a Space Center building under the KSC on every Space Center load.
    /// KSP destroys such a building when the scene is left, but only once the building has started: at a site on
    /// another body the KSC is switched off, the observatory never starts and stays. On the next Space Center load
    /// (back at the KSC, or the site again) ResearchBodies then finds it still there and doesn't build it again
    /// ("Failed to Create the Observatory Transform"), and it is missing. The one left from such a visit is removed
    /// before ResearchBodies builds a new one. After a visit at the KSC it is already gone and nothing changes.
    /// </summary>
    [HarmonyPatch]
    internal static class ResearchBodiesObservatoryPatch
    {
        private static FieldInfo observatoryField;

        private static MethodBase TargetMethod() => ResearchBodiesPickerPatch.ObservatoryType()?.GetMethod("onLevelWasLoaded", ResearchBodiesPickerPatch.AnyMember);

        private static bool Prepare()
        {
            MethodBase method = TargetMethod();
            observatoryField = method?.DeclaringType.GetField("ObservatoryGo", ResearchBodiesPickerPatch.AnyMember);
            return method != null && observatoryField != null;
        }

        private static void Prefix(object __instance, GameScenes scene)
        {
            if (scene != GameScenes.SPACECENTER)
            {
                return;
            }
            GameObject observatory = observatoryField.GetValue(__instance) as GameObject;
            if (observatory == null)
            {
                return;
            }
            Log.Normal("ResearchBodies: removing the observatory left from the last Space Center, it is built again");
            // KSP's OnDestroy un-highlights the building's renderers, which only its Start sets
            foreach (SpaceCenterBuilding building in observatory.GetComponentsInChildren<SpaceCenterBuilding>(true))
            {
                BuildingLeftClickPatch.EnsureRenderers(building);
            }
            UnityEngine.Object.DestroyImmediate(observatory);
            observatoryField.SetValue(__instance, null);
        }
    }


    /// <summary>
    /// A switched off building (the KSC seen from another body) is entered directly: KSP's click first checks the
    /// building's damage and its menu, which need the building to have started. Right clicks (the building's menu with
    /// upgrades) and the pointer line to the building, which is on another planet, are left out.
    /// A switched off building never started, so its facility setup (OnStart) is run once before: the launch pad and
    /// runway only register there what unlocks the scene when their vessel dialog closes.
    /// </summary>
    [HarmonyPatch(typeof(SpaceCenterBuilding), nameof(SpaceCenterBuilding.OnLeftClick))]
    internal static class BuildingLeftClickPatch
    {
        private static readonly AccessTools.FieldRef<SpaceCenterBuilding, Renderer[]> buildingRenderers = AccessTools.FieldRefAccess<SpaceCenterBuilding, Renderer[]>("buildingRenderers");
        private static readonly MethodInfo onStartMethod = AccessTools.Method(typeof(SpaceCenterBuilding), "OnStart");
        private static readonly MethodInfo onDestroyMethod = AccessTools.Method(typeof(SpaceCenterBuilding), "OnOnDestroy");
        private static readonly List<SpaceCenterBuilding> started = new List<SpaceCenterBuilding>();

        private static bool Prefix(SpaceCenterBuilding __instance)
        {
            if (!OffworldSpaceCenter.Active || __instance.gameObject.activeInHierarchy)
            {
                return true;
            }
            StartOnce(__instance);
            __instance.EnterBuilding();
            return false;
        }

        /// <summary>
        /// Once per scene: the building is switched off, so KSP's Start didn't get to it while it was (if ever). Running the
        /// setup again is harmless (the launch pad's unlock is only done twice).
        /// </summary>
        private static void StartOnce(SpaceCenterBuilding building)
        {
            if (started.Contains(building))
            {
                return;
            }
            started.Add(building);
            Log.Normal("Setting up " + building.facilityName + " for the site on another body");
            onStartMethod.Invoke(building, null);
        }

        /// <summary>
        /// KSP's highlight (tooltip, and un-highlighting in OnDestroy) goes through the building's renderers, which only
        /// its Start sets: a building that never started gets an empty list
        /// </summary>
        internal static void EnsureRenderers(SpaceCenterBuilding building)
        {
            if (buildingRenderers(building) == null)
            {
                buildingRenderers(building) = new Renderer[0];
            }
        }


        /// <summary>
        /// Scene change: what OnStart registered is removed again (KSP's OnDestroy doesn't run for a building that was
        /// never switched on)
        /// </summary>
        internal static void Release()
        {
            foreach (SpaceCenterBuilding building in started)
            {
                if (building != null)
                {
                    onDestroyMethod.Invoke(building, null);
                }
            }
            started.Clear();
        }
    }


    [HarmonyPatch(typeof(SpaceCenterBuilding), nameof(SpaceCenterBuilding.OnRightClick))]
    internal static class BuildingRightClickPatch
    {
        private static bool Prefix(SpaceCenterBuilding __instance)
        {
            return !OffworldSpaceCenter.Active || __instance.gameObject.activeInHierarchy;
        }
    }


    /// <summary>
    /// Hovering a facility button shows the building's tooltip and a line from the button to the building, if the
    /// building is part of the Space Center on screen: KSP's building near the camera, otherwise a static with the
    /// building's role there (SpaceCenterRole), which is also highlighted. Without one there is no line (KSP's own
    /// building may be far away, behind the camera or on another planet).
    /// A switched off building (the KSC seen from another body) gets the tooltip without its own highlight: KSP's
    /// highlight needs its renderers (BuildingLeftClickPatch.EnsureRenderers).
    /// </summary>
    [HarmonyPatch(typeof(BuildingPickerItem), nameof(BuildingPickerItem.OnPointerEnter))]
    internal static class BuildingPickerHoverPatch
    {
        internal static readonly AccessTools.FieldRef<BuildingPickerItem, SpaceCenterBuilding> building = AccessTools.FieldRefAccess<BuildingPickerItem, SpaceCenterBuilding>("building");
        private static readonly AccessTools.FieldRef<BuildingPickerItem, bool> isHovering = AccessTools.FieldRefAccess<BuildingPickerItem, bool>("isHovering");
        internal static readonly AccessTools.FieldRef<BuildingPickerItem, UIWorldPointer> pointer = AccessTools.FieldRefAccess<BuildingPickerItem, UIWorldPointer>("pointer");
        private static readonly MethodInfo createPointer = AccessTools.Method(typeof(BuildingPickerItem), "CreatePointer");
        private static readonly AccessTools.FieldRef<UIWorldPointer, Transform> worldTransform = AccessTools.FieldRefAccess<UIWorldPointer, Transform>("worldTransform");

        // KSP's building counts as part of the Space Center on screen this close to the camera
        private const float shownRange = 4000f;

        // the static highlighted for the hovered button
        internal static SpaceCenterRoleBuilding highlighted;

        private static bool Prefix(BuildingPickerItem __instance)
        {
            SpaceCenterBuilding target = building(__instance);
            if (!OffworldSpaceCenter.Active || target == null || target.gameObject.activeInHierarchy)
            {
                return true;
            }
            BuildingLeftClickPatch.EnsureRenderers(target);
            isHovering(__instance) = true;
            target.HighLightBuilding(true);
            return false;
        }

        private static void Postfix(BuildingPickerItem __instance)
        {
            Target(building(__instance), out SpaceCenterRoleBuilding roleStatic);
            if (roleStatic == null)
            {
                return;
            }
            highlighted = roleStatic;
            roleStatic.PickerHighlight(true);
            if (pointer(__instance) == null)
            {
                // KSP only draws the line to its own building when that is in view
                createPointer.Invoke(__instance, null);
            }
        }

        /// <summary>
        /// The line goes to KSP's building or the static standing in for it, or isn't drawn
        /// </summary>
        internal static void AimPointer(BuildingPickerItem item)
        {
            UIWorldPointer line = pointer(item);
            if (line == null)
            {
                return;
            }
            Transform target = Target(building(item), out _);
            if (target == null)
            {
                UnityEngine.Object.Destroy(line.gameObject);
                pointer(item) = null;
                return;
            }
            worldTransform(line) = target;
        }

        /// <summary>
        /// What the button's line points to: KSP's building if it is near the camera and on screen, otherwise the
        /// nearest static on screen with the building's role
        /// </summary>
        internal static Transform Target(SpaceCenterBuilding stock, out SpaceCenterRoleBuilding roleStatic)
        {
            roleStatic = null;
            Camera camera = FlightCamera.fetch?.mainCamera;
            if (stock == null || camera == null)
            {
                return null;
            }
            Vector3 eye = camera.transform.position;
            Transform stockTransform = stock.BuildingTransform;
            if (stock.gameObject.activeInHierarchy && stockTransform != null && Vector3.Distance(stockTransform.position, eye) < shownRange && OnScreen(camera, stockTransform.position))
            {
                return stockTransform;
            }
            float nearest = float.MaxValue;
            foreach (SpaceCenterRoleBuilding candidate in SpaceCenterRoleBuilding.all)
            {
                if (candidate == null || !candidate.isActiveAndEnabled || candidate.role == null || !candidate.role.Matches(stock))
                {
                    continue;
                }
                Transform point = candidate.anchor != null ? candidate.anchor : candidate.transform;
                float distance = Vector3.Distance(point.position, eye);
                if (distance < shownRange && distance < nearest && OnScreen(camera, point.position))
                {
                    nearest = distance;
                    roleStatic = candidate;
                }
            }
            if (roleStatic == null)
            {
                return null;
            }
            return roleStatic.anchor != null ? roleStatic.anchor : roleStatic.transform;
        }

        private static bool OnScreen(Camera camera, Vector3 position)
        {
            Vector3 onScreen = camera.WorldToViewportPoint(position);
            return onScreen.z > 0f && onScreen.x >= 0f && onScreen.x <= 1f && onScreen.y >= 0f && onScreen.y <= 1f;
        }
    }


    /// <summary>
    /// KSP also makes the button's line when its building comes into view while the button is hovered
    /// </summary>
    [HarmonyPatch(typeof(BuildingPickerItem), "CreatePointer")]
    internal static class BuildingPickerPointerPatch
    {
        private static void Postfix(BuildingPickerItem __instance)
        {
            BuildingPickerHoverPatch.AimPointer(__instance);
        }
    }


    [HarmonyPatch(typeof(BuildingPickerItem), nameof(BuildingPickerItem.OnPointerExit))]
    internal static class BuildingPickerExitPatch
    {
        private static void Postfix()
        {
            if (BuildingPickerHoverPatch.highlighted != null)
            {
                BuildingPickerHoverPatch.highlighted.PickerHighlight(false);
            }
            BuildingPickerHoverPatch.highlighted = null;
        }
    }


    /// <summary>
    /// KSP puts a "Fly / Recover" marker over every vessel landed on the home world; at a site on another body the
    /// markers are made for the vessels landed at the site instead (KSP's markers, buttons and dismiss handler)
    /// </summary>
    [HarmonyPatch(typeof(KSCVesselMarkers), "SpawnVesselMarkers")]
    internal static class VesselMarkersPatch
    {
        private static readonly AccessTools.FieldRef<KSCVesselMarkers, List<KSCVesselMarker>> markersField = AccessTools.FieldRefAccess<KSCVesselMarkers, List<KSCVesselMarker>>("markers");
        // vessels this close to the site get a marker (at least the recovery radius)
        private const double minRange = 5000d;
        private const int maxWaitFrames = 900;

        private static bool Prefix(KSCVesselMarkers __instance)
        {
            if (!OffworldSpaceCenter.Active)
            {
                return true;
            }
            __instance.StartCoroutine(SpawnAtSite(__instance));
            return false;
        }

        private static readonly FieldInfo recoverButtonField = AccessTools.Field(typeof(KSCVesselMarker), "RecoverButton");

        /// <summary>
        /// The same rules as recovery in flight (RecoveryZones): the setting on, an open base within the recovery radius
        /// </summary>
        private static bool CanRecover(Vessel vessel, bool tellWhy)
        {
            if (RecoveryZones.OffworldZone(vessel, out double distance) != null)
            {
                return true;
            }
            if (tellWhy)
            {
                string why = !RecoveryZones.OffworldEnabled ? "recovery on other planets is switched off in the Kerbal Konstructs settings" :
                    double.IsInfinity(distance) ? "there is no open base on " + vessel.mainBody.bodyDisplayName.LocalizeRemoveGender() :
                    "it is " + RecoveryZones.FormatDistance(distance) + " from the nearest open base (recovery radius " + RecoveryZones.FormatDistance(RecoveryZones.Radius) + ")";
                ScreenMessages.PostScreenMessage(vessel.vesselName + " can't be recovered: " + why, 6f, ScreenMessageStyle.UPPER_CENTER);
            }
            return false;
        }

        private static IEnumerator SpawnAtSite(KSCVesselMarkers vesselMarkers)
        {
            // the markers keep the main camera when they start: wait for the scene's camera
            for (int i = 0; i < maxWaitFrames && Camera.main == null; i++)
            {
                yield return null;
            }
            if (vesselMarkers == null || Camera.main == null || !OffworldSpaceCenter.Active)
            {
                yield break;
            }
            List<KSCVesselMarker> markers = markersField(vesselMarkers);
            Callback<Vessel, KSCVesselMarker.DismissAction> stockDismiss = AccessTools.MethodDelegate<Callback<Vessel, KSCVesselMarker.DismissAction>>(
                AccessTools.Method(typeof(KSCVesselMarkers), "OnMarkerDismiss"), vesselMarkers);
            Callback refresh = AccessTools.MethodDelegate<Callback>(AccessTools.Method(typeof(KSCVesselMarkers), "RefreshMarkers"), vesselMarkers);
            // KSP recovers a marker's vessel right away: only in a recovery zone (Fly works for every marker)
            Callback<Vessel, KSCVesselMarker.DismissAction> onDismiss = (vessel, action) =>
            {
                if (action == KSCVesselMarker.DismissAction.Recover && !CanRecover(vessel, true))
                {
                    refresh();
                    return;
                }
                stockDismiss(vessel, action);
            };
            StaticInstance site = OffworldSpaceCenter.Site.staticInstance;
            CelestialBody body = OffworldSpaceCenter.Body;
            double range = Math.Max(RecoveryZones.Radius, minRange);
            foreach (Vessel vessel in FlightGlobals.Vessels)
            {
                if (vessel == null || vessel.mainBody != body || !vessel.LandedOrSplashed ||
                    vessel.vesselType == VesselType.DeployedSciencePart || vessel.vesselType == VesselType.DroppedPart)
                {
                    continue;
                }
                if (RecoveryZones.Distance(body, vessel.latitude, vessel.longitude, site.RefLatitude, site.RefLongitude) > range)
                {
                    continue;
                }
                try
                {
                    KSCVesselMarker marker = KSCVesselMarker.Create(vessel, onDismiss);
                    if (marker != null)
                    {
                        if (!CanRecover(vessel, false) && recoverButtonField?.GetValue(marker) is Selectable recoverButton)
                        {
                            recoverButton.interactable = false;
                        }
                        markers.Add(marker);
                    }
                }
                catch (Exception e)
                {
                    Log.Normal("No vessel marker for " + vessel.vesselName + ": " + e.Message);
                }
            }
        }
    }


    /// <summary>
    /// KSP's "warp to next morning" uses the local time at the KSC and the home world's day (both Setup overloads):
    /// at a site on another body it uses the site's local time and that body's solar day. KSP's dawn
    /// (UIWarpToNextMorning.timeOfDawn) is set for the site while the scene runs (OffworldSpaceCenterScene).
    /// </summary>
    [HarmonyPatch(typeof(UIWarpToNextMorning), "Setup", new[] { typeof(double) }, new[] { ArgumentType.Ref })]
    internal static class WarpToMorningPatch
    {
        // KSP's local time is 0 at midnight and 0.5 at noon: shortly after sunrise
        internal const double dawn = 0.27d;
        private const double margin = 60d;

        private static bool Prefix(ref double timeToDaylight)
        {
            if (!SiteTime(out double localTime, out double day))
            {
                return true;
            }
            timeToDaylight = UtilMath.WrapAround(UIWarpToNextMorning.timeOfDawn - localTime, 0d, 1d) * day + margin;
            return false;
        }

        /// <summary>
        /// The site's local time (0 to 1) and the body's solar day, at a site on another body
        /// </summary>
        internal static bool SiteTime(out double localTime, out double day)
        {
            localTime = day = 0d;
            if (!OffworldSpaceCenter.Active || HighLogic.LoadedScene != GameScenes.SPACECENTER || Sun.Instance == null)
            {
                return false;
            }
            CelestialBody body = OffworldSpaceCenter.Body;
            StaticInstance site = OffworldSpaceCenter.Site.staticInstance;
            localTime = Sun.Instance.GetLocalTimeAtPosition(site.RefLatitude, site.RefLongitude, body);
            day = SolarDay(body);
            return !double.IsNaN(localTime) && !double.IsNaN(day) && !double.IsInfinity(day) && day > 0d;
        }

        /// <summary>
        /// The solar day: the rotation combined with the planet's (for a moon its planet's) year, 1 / (1/rotation - 1/year)
        /// </summary>
        private static double SolarDay(CelestialBody body)
        {
            double rotation = body.rotationPeriod;
            if (rotation == 0d || double.IsNaN(rotation))
            {
                return double.NaN;
            }
            CelestialBody sun = Planetarium.fetch?.Sun;
            CelestialBody planet = body;
            for (int i = 0; i < 16 && planet.referenceBody != null && planet.referenceBody != planet && planet.referenceBody != sun; i++)
            {
                planet = planet.referenceBody;
            }
            double year = (planet.orbit != null && planet.referenceBody != planet) ? planet.orbit.period : 0d;
            double inverse = 1d / rotation - ((year > 0d) ? 1d / year : 0d);
            return (Math.Abs(inverse) < 1e-12) ? Math.Abs(rotation) : Math.Abs(1d / inverse);
        }
    }


    /// <summary>
    /// The other "warp to next morning" overload: local time and day length, from which KSP works out the warp
    /// </summary>
    [HarmonyPatch(typeof(UIWarpToNextMorning), "Setup", new[] { typeof(double), typeof(double) }, new[] { ArgumentType.Ref, ArgumentType.Ref })]
    internal static class WarpToMorningTimePatch
    {
        private static bool Prefix(ref double localTime, ref double rotPeriod)
        {
            if (!WarpToMorningPatch.SiteTime(out double siteTime, out double day))
            {
                return true;
            }
            localTime = siteTime;
            rotPeriod = day;
            return false;
        }
    }
}
