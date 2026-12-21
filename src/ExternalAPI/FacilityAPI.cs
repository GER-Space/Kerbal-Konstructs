using KerbalKonstructs.Core;

namespace KerbalKonstructs
{
    /// <summary>
    /// KK facilities of statics (Hangar, Storage, Merchant, ...): for mods that place statics with SpawnObject or
    /// PlaceStatic and want them to work like the facilities of KK's editor.
    /// </summary>
    public static partial class API
    {
        /// <summary>
        /// Gives a static a facility. facilityType: a KK facility type (Hangar, Storage, Merchant, Barracks, Research,
        /// Business, GroundStation, FuelTanks, LandingGuide, RecoveryBase, ...). settings: optional values of the
        /// facility's config (FacilityName, FacilityMassCapacity, FacilityCraftCapacity, OpenCost, ...); unless they
        /// say otherwise (OpenCloseState), the facility is open. Saved with the static (in the save game, or in its
        /// config file right away). Returns false when the static has a facility already or the type is unknown.
        /// </summary>
        public static bool AddFacility(string uuid, string facilityType, ConfigNode settings = null)
        {
            StaticInstance instance = GetInstanceForLaunchSite(uuid, "AddFacility");
            if (instance == null)
            {
                return false;
            }
            if (instance.hasFacilities)
            {
                Log.UserWarning("API:AddFacility: the static " + uuid + " has a facility already");
                return false;
            }
            ConfigNode node = settings != null ? settings.CreateCopy() : new ConfigNode("Facility");
            node.SetValue("FacilityType", facilityType, true);
            if (!node.HasValue("OpenCloseState"))
            {
                node.SetValue("OpenCloseState", "Open", true);
            }
            KerbalKonstructs.AttachFacilities(instance, node);
            if (!instance.hasFacilities)
            {
                Log.UserWarning("API:AddFacility: unknown facility type " + facilityType);
                return false;
            }
            SaveInstance(instance);
            return true;
        }

        /// <summary>The type of a static's facility (the first one), or null when it has none</summary>
        public static string GetFacilityType(string uuid)
        {
            if (string.IsNullOrEmpty(uuid) || !StaticDatabase.instancedByUUID.TryGetValue(uuid, out StaticInstance instance) || !instance.hasFacilities)
            {
                return null;
            }
            return instance.FacilityType;
        }
    }
}
