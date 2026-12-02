using System;
using System.Collections.Generic;
using UnityEngine;

namespace KerbalKonstructs.Core
{
    /// <summary>
    /// The KSC building a static stands in for in the Space Center scene (its KSCRole): hovering highlights it like
    /// KSP's own buildings, clicking it enters that building. The click is handed to KSP's building of that role (the
    /// same building the facility buttons on the left use), so KSP's own checks (game mode, closed facility, vessels
    /// in the way) apply.
    /// </summary>
    internal static class SpaceCenterRole
    {
        internal const string None = "None";

        internal class Role
        {
            internal string name;
            internal string title;
            internal Type buildingType;
        }

        internal static readonly List<Role> roles = new List<Role>
        {
            new Role { name = "Administration", title = "Administration", buildingType = typeof(AdministrationFacility) },
            new Role { name = "AstronautComplex", title = "Astronaut Complex", buildingType = typeof(AstronautComplexFacility) },
            new Role { name = "MissionControl", title = "Mission Control", buildingType = typeof(MissionControlBuilding) },
            new Role { name = "ResearchAndDevelopment", title = "Research & Development", buildingType = typeof(RnDBuilding) },
            new Role { name = "TrackingStation", title = "Tracking Station", buildingType = typeof(TrackingStationBuilding) },
            new Role { name = "SpaceplaneHangar", title = "Spaceplane Hangar", buildingType = typeof(SpacePlaneHangarBuilding) },
            new Role { name = "VehicleAssemblyBuilding", title = "Vehicle Assembly Building", buildingType = typeof(VehicleAssemblyBuilding) },
            new Role { name = "FlagPole", title = "Flag Pole", buildingType = typeof(FlagPoleFacility) },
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
        /// The static's role: the one set in the instance editor, otherwise the one of its facility (statics made a
        /// barracks, business, research facility or ground station before roles existed entered those buildings)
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
            return Get(LegacyRole(instance));
        }


        /// <summary>
        /// The role a static's facility gives it, when no role is set
        /// </summary>
        internal static string LegacyRole(StaticInstance instance)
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
                if (building == null || !building.gameObject.scene.IsValid() || !role.buildingType.IsInstanceOfType(building))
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
