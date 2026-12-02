using System.Collections.Generic;
using UnityEngine;

namespace KerbalKonstructs.Core
{
    /// <summary>
    /// A KK model: a STATIC config. Its config values ([CFGSetting]) are public for mods that read them (name, title, Default...).
    /// </summary>
    public class StaticModel
    {
        internal GameObject prefab;
        // internal Dictionary<string, object> settings = new Dictionary<string, object>();
        internal List<StaticModule> modules = new List<StaticModule>();

        internal string config;
        internal string configPath;
        internal string path;

        [CFGSetting]
        public string name;
        [CFGSetting]
        public string mesh;
        [CFGSetting]
        public string author = "Unknown";
        [CFGSetting]
        public string title = "No Titel Set";
        [CFGSetting]
        public string category = "Unknown";
        [CFGSetting]
        public string manufacturer;
        [CFGSetting]
        public string description;

        [CFGSetting]
        public float impactThreshold = 1000f;


        [CFGSetting]
        public string DefaultLaunchPadTransform;
        [CFGSetting]
        public float DefaultLaunchSiteLength;
        [CFGSetting]
        public float DefaultLaunchSiteWidth;
        [CFGSetting]
        public float DefaultLaunchSiteHeight;
        [CFGSetting]
        public float DefaultLaunchSiteMaxMass;
        [CFGSetting]
        public int DefaultLaunchSiteMaxParts;

        [CFGSetting]
        public bool keepConvex;
        [CFGSetting]
        public bool isSquad = false;

        [CFGSetting]
        public bool isHidden = false;

        // need checking
        [CFGSetting]
        public float cost;

        // facility settings below
        [CFGSetting]
        public string DefaultFacilityType = "None";


        [CFGSetting]
        public float DefaultFacilityMassCapacity;
        [CFGSetting]
        public int DefaultFacilityCraftCapacity;

        [CFGSetting]
        public int DefaultStaffMax;
        [CFGSetting]
        public float DefaultProductionRateMax;
        [CFGSetting]
        public float DefaultScienceOMax;
        [CFGSetting]
        public float DefaultFundsOMax;


        internal bool hasVariants = false;
        internal Dictionary<string, ModelVariant> variants = new Dictionary<string, ModelVariant>();

    }
}
