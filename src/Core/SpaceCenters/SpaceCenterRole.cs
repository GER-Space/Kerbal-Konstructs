using HarmonyLib;
using System;
using System.Collections.Generic;
using UnityEngine;

namespace KerbalKonstructs.Core
{
    /// <summary>
    /// The KSC building a static stands in for in the Space Center scene: hovering highlights it like KSP's own
    /// buildings, clicking it enters that building. The click is handed to KSP's building of that role (the same
    /// building the facility buttons on the left use), so KSP's own checks (game mode, closed facility, vessels in the
    /// way) apply. A launch pad or runway launches from the static's own launch site.
    /// The role is the one set in the instance editor (KSCRole), otherwise an automatic one: a launch site's pad or
    /// runway, a facility's building (barracks, business, research, ground station) or the building a copy of a KSC
    /// model (KSC_...) shows.
    /// </summary>
    internal static class SpaceCenterRole
    {
        internal const string None = "None";

        internal class Role
        {
            internal string name;
            internal string title;
            internal Type buildingType;
            // a launch site: KSP's launch pad (VAB) or runway (SPH)
            internal EditorFacility launchFacility = EditorFacility.None;
            // parts of KSC model names showing the building
            internal string[] modelNames = new string[0];

            internal bool IsLaunchSite => launchFacility != EditorFacility.None;

            internal bool Matches(SpaceCenterBuilding building)
            {
                if (building == null || !buildingType.IsInstanceOfType(building))
                {
                    return false;
                }
                return !IsLaunchSite || launchSiteFacilityType((LaunchSiteFacility)building) == launchFacility;
            }
        }

        private static readonly AccessTools.FieldRef<LaunchSiteFacility, EditorFacility> launchSiteFacilityType = AccessTools.FieldRefAccess<LaunchSiteFacility, EditorFacility>("facilityType");

        internal static readonly List<Role> roles = new List<Role>
        {
            new Role { name = "Administration", title = "Administration", buildingType = typeof(AdministrationFacility), modelNames = new[] { "administration" } },
            new Role { name = "AstronautComplex", title = "Astronaut Complex", buildingType = typeof(AstronautComplexFacility), modelNames = new[] { "astronautcomplex", "_ac_", "_ac" } },
            new Role { name = "MissionControl", title = "Mission Control", buildingType = typeof(MissionControlBuilding), modelNames = new[] { "missioncontrol" } },
            new Role { name = "ResearchAndDevelopment", title = "Research & Development", buildingType = typeof(RnDBuilding), modelNames = new[] { "researchanddevelopment", "_rnd" } },
            new Role { name = "TrackingStation", title = "Tracking Station", buildingType = typeof(TrackingStationBuilding), modelNames = new[] { "trackingstation" } },
            new Role { name = "SpaceplaneHangar", title = "Spaceplane Hangar", buildingType = typeof(SpacePlaneHangarBuilding), modelNames = new[] { "spaceplanehangar", "_sph" } },
            new Role { name = "VehicleAssemblyBuilding", title = "Vehicle Assembly Building", buildingType = typeof(VehicleAssemblyBuilding), modelNames = new[] { "vehicleassembly", "_vab" } },
            new Role { name = "FlagPole", title = "Flag Pole", buildingType = typeof(FlagPoleFacility), modelNames = new[] { "flagpole" } },
            new Role { name = "LaunchPad", title = "Launch Pad", buildingType = typeof(LaunchSiteFacility), launchFacility = EditorFacility.VAB },
            new Role { name = "Runway", title = "Runway", buildingType = typeof(LaunchSiteFacility), launchFacility = EditorFacility.SPH },
        };


        internal static Role Get(string name)
        {
            if (string.IsNullOrEmpty(name))
            {
                return null;
            }
            return roles.Find(role => role.name == name);
        }


        /// <summary>
        /// The static's role: the one set in the instance editor, otherwise its automatic one
        /// </summary>
        internal static Role Of(StaticInstance instance)
        {
            if (instance == null)
            {
                return null;
            }
            if (!string.IsNullOrEmpty(instance.KSCRole))
            {
                return Get(instance.KSCRole);
            }
            return Get(AutomaticRole(instance, out _));
        }


        /// <summary>
        /// The role a static has without one set: a launch site's pad or runway, its facility's building (statics made a
        /// barracks, business, research facility or ground station before roles existed entered those buildings), or the
        /// building its KSC model shows
        /// </summary>
        internal static string AutomaticRole(StaticInstance instance, out string source)
        {
            source = "";
            if (instance.hasLauchSites && instance.launchSite != null)
            {
                source = "launch site";
                return IsRunway(instance) ? "Runway" : "LaunchPad";
            }
            string facilityRole = FacilityRole(instance);
            if (facilityRole != null)
            {
                source = "facility";
                return facilityRole;
            }
            string modelRole = ModelRole(instance);
            if (modelRole != null)
            {
                source = "model";
            }
            return modelRole;
        }


        private static bool IsRunway(StaticInstance instance)
        {
            switch (instance.launchSite.LaunchSiteType)
            {
                case SiteType.SPH:
                    return true;
                case SiteType.VAB:
                    return false;
                default:
                    return instance.model != null && instance.model.name.IndexOf("runway", StringComparison.OrdinalIgnoreCase) >= 0;
            }
        }


        /// <summary>
        /// The building a copy of a KSC model shows (KSC_VehicleAssemblyBuilding_level_2, KSC_AC_SPH_level_2, ...): the
        /// one named first
        /// </summary>
        private static string ModelRole(StaticInstance instance)
        {
            string name = instance.model?.name;
            if (string.IsNullOrEmpty(name) || !name.StartsWith("KSC", StringComparison.OrdinalIgnoreCase))
            {
                return null;
            }
            name = name.ToLowerInvariant();
            string found = null;
            int first = int.MaxValue;
            foreach (Role role in roles)
            {
                foreach (string part in role.modelNames)
                {
                    int at = name.IndexOf(part, StringComparison.Ordinal);
                    // "_ac" only at the end of the name
                    if (at < 0 || (part == "_ac" && at + part.Length != name.Length))
                    {
                        continue;
                    }
                    if (at < first)
                    {
                        first = at;
                        found = role.name;
                    }
                }
            }
            return found;
        }


        /// <summary>
        /// The launch site a launch pad or runway static launches from: its own, otherwise the nearest one of the same
        /// kind in its group
        /// </summary>
        internal static KKLaunchSite LaunchSiteOf(StaticInstance instance, Role role)
        {
            if (instance.hasLauchSites && instance.launchSite != null)
            {
                return instance.launchSite;
            }
            KKLaunchSite nearest = null;
            float nearestDistance = float.MaxValue;
            if (instance.groupCenter == null)
            {
                return null;
            }
            foreach (StaticInstance other in instance.groupCenter.childInstances)
            {
                if (other == null || !other.hasLauchSites || other.launchSite == null || other.gameObject == null)
                {
                    continue;
                }
                SiteType type = other.launchSite.LaunchSiteType;
                if ((role.launchFacility == EditorFacility.SPH && type == SiteType.VAB) || (role.launchFacility == EditorFacility.VAB && type == SiteType.SPH))
                {
                    continue;
                }
                float distance = Vector3.Distance(other.gameObject.transform.position, instance.gameObject.transform.position);
                if (distance < nearestDistance)
                {
                    nearestDistance = distance;
                    nearest = other.launchSite;
                }
            }
            return nearest;
        }


        /// <summary>
        /// The role a static's facility gives it
        /// </summary>
        internal static string FacilityRole(StaticInstance instance)
        {
            switch (instance.facilityType)
            {
                case Modules.KKFacilityType.Barracks:
                    return "AstronautComplex";
                case Modules.KKFacilityType.Business:
                    return "Administration";
                case Modules.KKFacilityType.Research:
                    return "ResearchAndDevelopment";
                case Modules.KKFacilityType.GroundStation:
                    return "TrackingStation";
                default:
                    return null;
            }
        }


        /// <summary>
        /// KSP's building of the role: its current level (at a site on another planet the KSC is switched off with
        /// its planet, the building still works)
        /// </summary>
        internal static SpaceCenterBuilding StockBuilding(Role role)
        {
            if (role == null)
            {
                return null;
            }
            SpaceCenterBuilding fallback = null;
            foreach (SpaceCenterBuilding building in Resources.FindObjectsOfTypeAll<SpaceCenterBuilding>())
            {
                // not prefabs
                if (building == null || !building.gameObject.scene.IsValid() || !role.Matches(building))
                {
                    continue;
                }
                if (building.gameObject.activeInHierarchy || BuildingPickerPatch.IsCurrent(building.transform))
                {
                    return building;
                }
                if (fallback == null)
                {
                    fallback = building;
                }
            }
            return fallback;
        }


        /// <summary>
        /// Adds or removes the Space Center behaviour of a static, after its role changed or it was activated
        /// </summary>
        internal static void Apply(StaticInstance instance)
        {
            if (instance == null || instance.gameObject == null)
            {
                return;
            }
            SpaceCenterRoleBuilding building = instance.gameObject.GetComponent<SpaceCenterRoleBuilding>();
            Role role = Of(instance);
            if (role == null || HighLogic.LoadedScene != GameScenes.SPACECENTER)
            {
                if (building != null)
                {
                    building.Remove();
                }
                return;
            }
            if (building == null)
            {
                building = instance.gameObject.AddComponent<SpaceCenterRoleBuilding>();
            }
            building.Setup(instance, role);
        }
    }
}
