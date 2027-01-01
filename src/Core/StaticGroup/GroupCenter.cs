using KerbalKonstructs.Modules;
using KerbalKonstructs.UI;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
using KerbalKonstructs;

namespace KerbalKonstructs.Core
{
    public class GroupCenter
    {
        [CFGSetting]
        public string Group;
        //[CFGSetting]
        //public string Name;
        //[CFGSetting]
        //public string UUID;

        //Positioning
        [CFGSetting]
        public CelestialBody CelestialBody = null;
        [CFGSetting]
        public Vector3 RadialPosition = Vector3.zero;
        [CFGSetting]
        public Vector3 Orientation = Vector3.up;
        [CFGSetting]
        public float RadiusOffset = 0f;
        [CFGSetting]
        public float RotationAngle = 0f;
        [CFGSetting]
        public float Heading = 361f;
        [CFGSetting]
        public float ModelScale = 1f;
        [CFGSetting]
        public bool SeaLevelAsReference = false;
        [CFGSetting]
        public double RefLatitude = 361d;
        [CFGSetting]
        public double RefLongitude = 361d;


        public UrlDir.UrlConfig configUrl;
        public String configPath = null;

        public GameObject gameObject;
        internal PQSCity pqsCity;

        /// <summary>
        /// Carries the group's statics. Not a child of the PQS: positioned every frame from RefLatitude / RefLongitude
        /// in double (GetWorldSurfacePosition), so it is precise to the millimeter also on big planets. The PQSCity object
        /// (gameObject) sits at the body center's float localPosition: about 50 cm steps on a planet of Earth's size.
        /// Same rotation and scale as gameObject, so the statics' RelativePosition keeps its meaning.
        /// Out of range (isActive false) it is attached to gameObject: it moves with the planet like before (old precision),
        /// so spawn points and distances of inactive groups stay right without updating them.
        /// </summary>
        public GameObject anchor;
        /// <summary>
        /// The parent of the group's statics: the anchor, or gameObject before the group is spawned
        /// </summary>
        public Transform anchorTransform => (anchor != null) ? anchor.transform : gameObject.transform;
        /// <summary>Spawned groups, their anchors are updated by GroupAnchorUpdater</summary>
        internal static readonly List<GroupCenter> anchoredGroups = new List<GroupCenter>();
        /// <summary>
        /// From a scene change request until KK's OnLevelWasLoad: all anchors stay attached. A detached anchor keeps the
        /// old scene's world position until it is placed again, and KSP reads the spawn point (a static) early in the new
        /// scene (launching from the pad in the Space Center scene).
        /// </summary>
        internal static bool holdAnchors = false;
        // the groups by their anchor's transform (the terrain shader walks up from a static to the PQS)
        private static readonly Dictionary<Transform, GroupCenter> groupsByAnchor = new Dictionary<Transform, GroupCenter>();
        // above sea level, cached: PQS height queries are not free
        private double anchorAltitude;

        /// <summary>
        /// False on bodies without terrain (gas giants: no PQS). Their groups have no PQSCity: gameObject is a plain object
        /// under the body's transform, placed by ManualOrientate at sea level + RadiusOffset, and shown only while the body
        /// is the main body in the flight scene (UpdateGasGiantVisibility).
        /// </summary>
        internal bool HasPQS => CelestialBody != null && CelestialBody.pqsController != null;

        // the radius the group's height counts from: the PQS's, or the body's without one
        private double PlanetRadius => HasPQS ? CelestialBody.pqsController.radius : CelestialBody.Radius;
        // lat / lon and RadialPosition of the last sync, see SyncPosition
        private double syncedLatitude = double.NaN;
        private double syncedLongitude = double.NaN;
        private Vector3 syncedRadial;
        private Vector3 origScale = new Vector3(1, 1, 1);

        public List<StaticInstance> childInstances = new List<StaticInstance>();
        public bool isActive = true;

        public List<KKLaunchSite> launchsites = new List<KKLaunchSite>();

        public bool hidden = false;
        public bool isBuiltIn = false;
        public bool isInSavegame = false;

        /// <summary>
        /// Can statics and map decals of the save game go into this group? Groups from config files belong to other mods and
        /// can change or disappear without the save game knowing: only save-game groups can. A group that isn't stored
        /// anywhere yet (e.g. from API.CreateGroup) and holds nothing else can still become one (MoveToSavegame).
        /// </summary>
        internal bool CanHoldSavegameObjects => isInSavegame || (!isBuiltIn && string.IsNullOrEmpty(configPath) && childInstances.TrueForAll(instance => instance.isInSavegame));

        /// <summary>
        /// Can a static or map decal go into this group? One of the save game: see CanHoldSavegameObjects. One of a config
        /// file: only into the other groups, a save-game group isn't there when KK loads the config files.
        /// </summary>
        internal bool CanHold(bool savegameObject)
        {
            return savegameObject ? CanHoldSavegameObjects : !isInSavegame;
        }

        /// <summary>
        /// Makes sure the group is stored in the save game, before a static or map decal of the save game goes into it.
        /// False when it can't be.
        /// </summary>
        internal bool MoveToSavegame()
        {
            if (!CanHoldSavegameObjects)
            {
                return false;
            }
            isInSavegame = true;
            return true;
        }





        public bool isHidden
        {
            get
            {
                if (!hidden)
                {
                    return false;
                }

                bool active = false;
                foreach (KKLaunchSite site in launchsites)
                {
                    active = (active || ! site.LaunchSiteIsHidden);
                }
                return (!active);
            }
        }


        internal void Spawn()
        {

            var key = dbKey;
            if (string.IsNullOrEmpty(key))
                return;
            
            if (StaticDatabase.HasGroupCenter(key))
            {
                string oldName = Group;
                int index = 0;
                while (StaticDatabase.HasGroupCenter(key))
                {
                    Group = oldName + "_" + index.ToString();
                    index++;
                    key = dbKey;
                }
            }

            gameObject = new GameObject();
            GameObject.DontDestroyOnLoad(gameObject);

            CelestialBody.CBUpdate();


            gameObject.name = Group;
            //gameObject.name = "SpaceCenter";

            if (!HasPQS)
            {
                SpawnWithoutPQS();
                return;
            }

            pqsCity = gameObject.AddComponent<PQSCity>();

            PQSCity.LODRange range = new PQSCity.LODRange
            {
                renderers = new GameObject[0],
                objects = new GameObject[0],
                visibleRange = 25000
            };
            pqsCity.lod = new[] { range };
            pqsCity.frameDelta = 10000; //update interval for its own visiblility range checking. unused by KK, so set this to a high value

            if (RadialPosition == Vector3.zero)
            {
                if ((RefLatitude != 361d) && (RefLongitude != 361d))
                {
                    RadialPosition = KKMath.GetRadiadFromLatLng(CelestialBody, RefLatitude, RefLongitude);
                }
                else
                {
                    Log.UserError("No Valid Position found for Group: " + Group);
                }
            }
            else
            if ((RefLatitude == 361d) || (RefLongitude == 361d))
            {
                {
                    RefLatitude = KKMath.GetLatitudeInDeg(RadialPosition);
                    RefLongitude = KKMath.GetLongitudeInDeg(RadialPosition);
                }
            }

            pqsCity.reorientFinalAngle = 0;
            pqsCity.repositionRadial = RadialPosition; //position

            pqsCity.repositionRadiusOffset = RadiusOffset; //height
            pqsCity.reorientInitialUp = Orientation; //orientation
            pqsCity.reorientToSphere = true; //adjust rotations to match the direction of gravity
            pqsCity.sphere = CelestialBody.pqsController;
            pqsCity.order = 100;
            pqsCity.modEnabled = true;
            pqsCity.transform.parent = CelestialBody.pqsController.transform;

            pqsCity.repositionToSphereSurfaceAddHeight = false;
            pqsCity.repositionToSphereSurface = false;
            SetReference();

            pqsCity.OnSetup();
            pqsCity.Orientate();

            syncedLatitude = RefLatitude;
            syncedLongitude = RefLongitude;
            syncedRadial = RadialPosition;

            anchor = new GameObject(Group + "_Anchor");
            GameObject.DontDestroyOnLoad(anchor);
            groupsByAnchor[anchor.transform] = this;

            UpdateRotation2Heading();

            UpdateAnchorAltitude();
            UpdateAnchor();
            anchoredGroups.Add(this);

            StaticDatabase.AddGroupCenter(this);

        }

        /// <summary>
        /// Spawn on a body without a PQS (gas giant): the group's object hangs under the body's transform (it turns with the
        /// body), at sea level + RadiusOffset (there's no terrain to stand on).
        /// </summary>
        private void SpawnWithoutPQS()
        {
            if ((RefLatitude == 361d) || (RefLongitude == 361d))
            {
                if (RadialPosition == Vector3.zero)
                {
                    Log.UserError("No Valid Position found for Group: " + Group);
                }
                RefLatitude = KKMath.GetLatitudeInDeg(RadialPosition);
                RefLongitude = KKMath.GetLongitudeInDeg(RadialPosition);
            }
            SeaLevelAsReference = true;
            RadialPosition = KKMath.GetRadiadFromLatLng(CelestialBody, RefLatitude, RefLongitude);
            gameObject.transform.SetParent(CelestialBody.transform, false);
            ManualOrientate();

            syncedLatitude = RefLatitude;
            syncedLongitude = RefLongitude;
            syncedRadial = RadialPosition;

            anchor = new GameObject(Group + "_Anchor");
            GameObject.DontDestroyOnLoad(anchor);
            groupsByAnchor[anchor.transform] = this;

            UpdateRotation2Heading();

            UpdateAnchorAltitude();
            UpdateAnchor();
            anchoredGroups.Add(this);

            StaticDatabase.AddGroupCenter(this);
            Log.Normal("Group " + Group + " on " + CelestialBody.name + " (no terrain): placed at sea level + " + RadiusOffset + " m");
        }


        /// <summary>
        /// What PQSCity.Orientate does at sea level, for groups without a PQSCity: the position on the body (radius +
        /// RadiusOffset), turned from Orientation to the body's "up" there, then by RotationAngle around it
        /// </summary>
        private void ManualOrientate()
        {
            Vector3 up = ((Vector3)CelestialBody.GetRelSurfaceNVector(RefLatitude, RefLongitude)).normalized;
            gameObject.transform.localPosition = up * (float)(CelestialBody.Radius + RadiusOffset);
            gameObject.transform.localRotation = Quaternion.FromToRotation(Orientation, up) * Quaternion.AngleAxis(RotationAngle, Vector3.up);
        }


        // PQSCity.Orientate, or ManualOrientate without a PQSCity
        private void Orientate()
        {
            if (pqsCity != null)
            {
                pqsCity.Orientate();
            }
            else
            {
                ManualOrientate();
            }
        }


        /// <summary>
        /// Groups on a body without a PQS: shown only in the flight scene, while the body is the main body or the group is
        /// near the floating origin (a launch puts the origin at the spawn point and drops the vessel onto the platform's
        /// colliders before the main body changes). The PQS does this for the other groups (it switches its children off).
        /// </summary>
        private void UpdateGasGiantVisibility()
        {
            bool visible = HighLogic.LoadedSceneIsFlight && (FlightGlobals.currentMainBody == CelestialBody
                || gameObject.transform.position.sqrMagnitude < 100000f * 100000f);
            if (gameObject.activeSelf != visible)
            {
                gameObject.SetActive(visible);
            }
        }


        internal void UpdateRotation2Heading()
        {
            if (Heading >= 361f)
            {
                // legacy configs
                if (pqsCity != null)
                {
                    pqsCity.reorientFinalAngle = RotationAngle; //rotation x axis
                }
            }
            else
            {
                // we are alligned to the 0 rotation, now we rotate until we got the real heading, then we messure the angle and then we update the internal Roation value
                Vector3 oldForeward = gameObject.transform.forward;
                Vector3 oldRight = gameObject.transform.right;
                Quaternion oldRotation = gameObject.transform.rotation;

                Vector3 forward = CelestialBody.GetWorldSurfacePosition(RefLatitude, RefLongitude, RadiusOffset) - CelestialBody.position;

                // Use the body's polar axis as "up" so heading 0 points toward the pole,
                // matching the heading getter. Without this, tilted bodies would align
                // to celestial north instead of the body's own north.
                Quaternion rotForward = Quaternion.LookRotation(forward, CelestialBody.transform.up);
                Quaternion rotHeading = Quaternion.Euler(0f, 0f, Heading);
                Quaternion halveInvert = Quaternion.Euler(-90f, -90f, -90f);

                Quaternion newRotation = rotForward * rotHeading * halveInvert;

                gameObject.transform.rotation = newRotation;

                float newfinalAngle = Vector3.Angle(oldForeward, gameObject.transform.forward);

                if (Vector3.Dot(gameObject.transform.forward, oldRight) < 0)
                {
                    newfinalAngle = (360 - newfinalAngle) % 360;
                }
                RotationAngle = newfinalAngle;
                if (pqsCity != null)
                {
                    pqsCity.reorientFinalAngle = newfinalAngle;
                }
            }
            Orientate();
            UpdateAnchor();
        }


        /// <summary>
        /// Lat / lon are the group's position (saved in double), RadialPosition (the PQSCity's float position) follows
        /// them. Code that only changes RadialPosition (older code, other mods) still works: lat / lon follow it then.
        /// </summary>
        internal void SyncPosition()
        {
            bool latLonChanged = (RefLatitude != syncedLatitude) || (RefLongitude != syncedLongitude);
            if (!latLonChanged && RadialPosition != syncedRadial)
            {
                RefLatitude = KKMath.GetLatitudeInDeg(RadialPosition);
                RefLongitude = KKMath.GetLongitudeInDeg(RadialPosition);
            }
            RadialPosition = KKMath.GetRadiadFromLatLng(CelestialBody, RefLatitude, RefLongitude);

            syncedLatitude = RefLatitude;
            syncedLongitude = RefLongitude;
            syncedRadial = RadialPosition;
        }


        /// <summary>
        /// The anchor's height above sea level, as the PQSCity places the group: RadiusOffset above the sea level or the terrain
        /// </summary>
        internal void UpdateAnchorAltitude()
        {
            if (CelestialBody == null || RefLatitude >= 361d || RefLongitude >= 361d)
            {
                return;
            }
            anchorAltitude = (SeaLevelAsReference || !HasPQS) ? RadiusOffset : surfaceHeight + RadiusOffset;
        }


        /// <summary>
        /// Puts the anchor at the group's lat / lon (double), with the rotation and scale of the PQSCity object (gameObject).
        /// Only in range (isActive) with gameObject active: otherwise the anchor is attached to gameObject and moves with
        /// the planet (old precision), so spawn points and distances of inactive groups stay right. The PQS switches the
        /// attached anchor on and off with gameObject.
        /// </summary>
        internal void UpdateAnchor()
        {
            if (anchor == null || gameObject == null || CelestialBody == null)
            {
                return;
            }
            if (!HasPQS)
            {
                UpdateGasGiantVisibility();
            }
            if (holdAnchors || !isActive || !gameObject.activeInHierarchy || RefLatitude >= 361d || RefLongitude >= 361d)
            {
                AttachAnchor();
                return;
            }
            if (anchor.transform.parent != null)
            {
                anchor.transform.SetParent(null, true);
                GameObject.DontDestroyOnLoad(anchor);
                UpdateAnchorAltitude();
            }
            Vector3d world = CelestialBody.GetWorldSurfacePosition(RefLatitude, RefLongitude, anchorAltitude);
            anchor.transform.SetPositionAndRotation((Vector3)world, gameObject.transform.rotation);
            anchor.transform.localScale = gameObject.transform.lossyScale;
        }


        /// <summary>
        /// Scene change requested: every anchor is attached (moves with its planet) and held so until OnLevelWasLoad
        /// </summary>
        internal static void HoldAllAnchors()
        {
            holdAnchors = true;
            foreach (GroupCenter group in anchoredGroups)
            {
                if (group != null && group.anchor != null && group.gameObject != null)
                {
                    group.AttachAnchor();
                }
            }
        }


        /// <summary>
        /// The group whose detached anchor (a root object) this transform is
        /// </summary>
        internal static bool TryGetDetachedAnchorGroup(Transform transform, out GroupCenter group)
        {
            group = null;
            return transform != null && transform.parent == null && groupsByAnchor.TryGetValue(transform, out group) &&
                group != null && group.gameObject != null;
        }


        /// <summary>
        /// The anchor's position in the frame of the PQS transform, in double: where UpdateAnchor places it
        /// </summary>
        internal Vector3d AnchorPlanetPosition()
        {
            return CelestialBody.GetRelSurfaceNVector(RefLatitude, RefLongitude).normalized * (PlanetRadius + anchorAltitude);
        }


        /// <summary>
        /// The anchor becomes a child of gameObject, at its place: where the statics were before the anchor (old precision).
        /// Not keeping the anchor's world position: that may be from before a scene load or a floating origin shift.
        /// </summary>
        private void AttachAnchor()
        {
            if (anchor.transform.parent != gameObject.transform)
            {
                anchor.transform.SetParent(gameObject.transform, false);
                anchor.transform.localPosition = Vector3.zero;
                anchor.transform.localRotation = Quaternion.identity;
                anchor.transform.localScale = Vector3.one;
            }
            if (!anchor.activeSelf)
            {
                anchor.SetActive(true);
            }
        }


        /// <summary>
        /// Can the group get this name? Names are unique on a body.
        /// </summary>
        internal bool IsNameFree(string newName)
        {
            return newName == Group || !StaticDatabase.HasGroupCenter(CelestialBody.name + "_" + newName);
        }


        /// <summary>
        /// Renames the group, with its statics and map decals. Nothing changes when the body has another group with this name.
        /// </summary>
        public void RenameGroup(string newName)
        {
            if (string.IsNullOrEmpty(newName) || newName == Group)
            {
                return;
            }
            if (!IsNameFree(newName))
            {
                Log.UserWarning("Group " + Group + " not renamed: there is already a group " + newName + " on " + CelestialBody.name);
                return;
            }

            // its map decals move along
            foreach (MapDecalInstance decal in DecalsDatabase.allMapDecalInstances)
            {
                if (decal.CelestialBody == CelestialBody && decal.Group == Group)
                {
                    decal.Group = newName;
                }
            }

            StaticDatabase.RemoveGroupCenter(this);
            Group = newName;
            StaticDatabase.AddGroupCenter(this);
            if (anchor != null)
            {
                anchor.name = Group + "_Anchor";
            }

            StaticInstance[] staticInstances = childInstances.ToArray();

            foreach (StaticInstance instance in staticInstances)
            {
                StaticDatabase.ChangeGroup(instance, this);
            }

        }

        public void AddInstance(StaticInstance instance)
        {
            if (!childInstances.Contains(instance))
            {
                childInstances.Add(instance);
            }

        }


        public void RemoveInstance(StaticInstance instance)
        {
            if (childInstances.Contains(instance))
            {
                childInstances.Remove(instance);
            }
        }



        public void SetInstancesEnabled(bool isInRange)
        {
            if (isInRange == isActive)
            {
                return;
            }
            Log.Normal("Setting Group " + Group + ": active state form: " + isActive + " to: " + isInRange);
            isActive = isInRange;
            // in range: detached and placed from lat / lon; out of range: attached to gameObject
            UpdateAnchor();

            // (a copy: a static whose model can't be spawned is removed from the group)
            foreach (StaticInstance instance in childInstances.ToArray())
            {
                try
                {
                    if (isActive)
                    {
                        ActivateInstance(instance);
                        instance.Activate();
                    }
                    else
                    {
                        DeActivateInstance(instance);
                        instance.Deactivate();
                    }
                }
                catch (Exception e)
                {
                    // the others of the group still have to be switched
                    Log.UserError("Static " + instance.UUID + " (" + instance.model.name + ") in group " + Group + " could not be switched " + (isActive ? "on" : "off") + ": " + e);
                }
            }
        }


        /// <summary>
        /// Checks if the Group is in Range, or nearby so the bases are seen
        /// </summary>
        /// <param name="distance"></param>
        /// <param name="maxDistance"></param>
        public void CheckIfInRange(float distance, float maxDistance)
        {

            if (distance < 5000  && isHidden)
            {
                foreach (KKLaunchSite site in launchsites)
                {
                    site.WasSeen = true;
                    MiscUtils.HUDMessage("You discovered the bases at: " + Group);
                }
            }
            bool isInRange = (distance < maxDistance);
            SetInstancesEnabled(isInRange);
        }

        public static void ActivateInstance(StaticInstance instance)
        {
            switch (instance.FacilityType)
            {
                //case "Hangar":
                //    HangarGUI.CacheHangaredCraft(instance);
                //    break;
                case "LandingGuide":
                    LandingGuideUI.instance.drawLandingGuide(instance);
                    break;
                case "TouchdownGuideL":
                    LandingGuideUI.instance.drawTouchDownGuideL(instance);
                    break;
                case "TouchdownGuideR":
                    LandingGuideUI.instance.drawTouchDownGuideR(instance);
                    break;
            }
        }

        public static void DeActivateInstance(StaticInstance instance)
        {
            switch (instance.FacilityType)
            {
                //case "Hangar":
                //    HangarGUI.CacheHangaredCraft(instance);
                //    break;
                case "LandingGuide":
                    LandingGuideUI.instance.drawLandingGuide(null);
                    break;
                case "TouchdownGuideL":
                    LandingGuideUI.instance.drawTouchDownGuideL(null);
                    break;
                case "TouchdownGuideR":
                    LandingGuideUI.instance.drawTouchDownGuideR(null);
                    break;
            }
        }


        public void Update()
        {
            if (pqsCity != null)
            {
                pqsCity.repositionRadial = RadialPosition;
                pqsCity.repositionRadiusOffset = RadiusOffset;
                pqsCity.reorientInitialUp = Orientation;

                pqsCity.reorientFinalAngle = RotationAngle;


                pqsCity.transform.localScale = origScale * ModelScale;

                // lat / lon (double) are the position, RadialPosition follows them
                SyncPosition();
                pqsCity.repositionRadial = RadialPosition;

                SetReference();

                pqsCity.Orientate();
                UpdateAnchorAltitude();
                UpdateAnchor();
            }
            else if (gameObject != null && !HasPQS)
            {
                // gas giant: no PQSCity
                gameObject.transform.localScale = origScale * ModelScale;
                SyncPosition();
                ManualOrientate();
                UpdateAnchorAltitude();
                UpdateAnchor();
            }
            Heading = heading;
            // Notify modules about update: the statics are children of the anchor
            foreach (StaticModule module in anchorTransform.GetComponentsInChildren<StaticModule>((true)))
            {
                module.StaticObjectUpdate();
            }
        }

        /// <summary>
        /// Parser for MapDecalInstance Objects
        /// </summary>
        /// <param name="cfgNode"></param>
        internal void ParseCFGNode(ConfigNode cfgNode)
        {
            if (!ConfigUtil.initialized)
            {
                ConfigUtil.InitTypes();
            }

            foreach (var field in ConfigUtil.groupCenterFields.Values)
            {
                ConfigUtil.ReadCFGNode(this, field, cfgNode);
            }
        }

        /// <summary>
        /// Writer for MapDecalObjects
        /// </summary>
        /// <param name="mapDecalInstance"></param>
        /// <param name="cfgNode"></param>
        internal void WriteConfig(ConfigNode cfgNode)
        {
            foreach (var groupField in ConfigUtil.groupCenterFields.Values)
            {
                if ((groupField.GetValue(this) == null) || (groupField.Name == "RadialPosition") || (groupField.Name == "RotationAngle"))
                {
                    continue;
                }
                ConfigUtil.Write2CfgNode(this, groupField, cfgNode);
            }
        }

        /// <summary>
        /// Writes out the GroupCenter config
        /// </summary>
        /// <param name="instance"></param>
        public void Save()
        {
            if (isBuiltIn)
            {
                return;
            }
            if (isInSavegame)
            {
                return;
            }

            if (configPath == null)
            {
                string dir = ConfigUtil.NewInstanceDir(Group);
                configPath = dir + "/KK_GroupCenter_" + dbKey + ".cfg";
                if (System.IO.File.Exists(KSPUtil.ApplicationRootPath + "GameData/" + configPath))
                {
                    configPath = dir + "/KK_GroupCenter_" + dbKey + "_" + Guid.NewGuid().ToString() + ".cfg";
                }
            }

            ConfigParser.SaveGroupCenterFile(configPath);

            API.OnGroupSaved.Invoke(this);
        }


        /// <summary>
        /// The default name of a launch site copied by CopyGroup: the template site's name and the new group.
        /// </summary>
        public const string DefaultLaunchSiteNamePattern = "{site} ({group})";

        /// <summary>
        /// Copies the statics of sourceGroup into this group, with their facilities and launch sites.
        /// The copies are save-game statics when this group is a save-game group.
        /// A copied launch site gets a new, unique name from launchSiteNamePattern ({site}: the template site's
        /// name, {group}: this group, {body}: this group's body; a number is added when the name is taken),
        /// and starts visible and open, free to open and worth nothing when closed: the template may be hidden,
        /// and the mod that copies a group handles any cost itself.
        /// Grass settings are not copied: KKTerrain gives the copies the terrain color of their new place.
        /// </summary>
        internal void CopyGroup(GroupCenter sourceGroup, string launchSiteNamePattern = DefaultLaunchSiteNamePattern)
        {
            foreach (StaticInstance sourceInstance in sourceGroup.childInstances.ToArray())
            {
                StaticInstance instance = new StaticInstance();
                //instance.mesh = UnityEngine.Object.Instantiate(sourceInstance.model.prefab);
                instance.RelativePosition = sourceInstance.RelativePosition;
                instance.Orientation = sourceInstance.Orientation;
                instance.CelestialBody = CelestialBody;
                instance.ModelScale = sourceInstance.ModelScale;
                instance.VariantName = sourceInstance.VariantName;

                instance.Group = Group;
                instance.groupCenter = this;

                instance.model = sourceInstance.model;
                instance.isInSavegame = isInSavegame;
                // save-game statics are written to the save, not to a config file
                instance.configPath = isInSavegame ? null : ConfigUtil.NewInstanceDir(Group) + "/" + sourceInstance.model.name + "-instances.cfg";
                instance.configUrl = null;

                instance.Orientate();
                instance.Activate();
                // the copies are new statics: terrain shader with the terrain color of their new place
                KKTerrain.SetupNewStatic(instance);

                CopyFacilitiesAndLaunchSite(sourceInstance, instance, launchSiteNamePattern);
                API.OnStaticPlaced.Invoke(instance);
            }
        }


        /// <summary>
        /// Gives the copy of a static the facilities and the launch site of the original, written and read back the
        /// same way as a static of a save game (CareerObjects.LoadBuilding).
        /// </summary>
        private void CopyFacilitiesAndLaunchSite(StaticInstance source, StaticInstance copy, string launchSiteNamePattern)
        {
            if (!source.hasFacilities && !(source.hasLauchSites && source.launchSite != null))
            {
                return;
            }

            ConfigNode node = new ConfigNode("Instance");
            ConfigParser.WriteInstanceConfig(source, node);

            if (node.HasNode("LaunchSite"))
            {
                ConfigNode siteNode = node.GetNode("LaunchSite");
                string name = string.IsNullOrEmpty(launchSiteNamePattern) ? DefaultLaunchSiteNamePattern : launchSiteNamePattern;
                name = name.Replace("{site}", source.launchSite.LaunchSiteName)
                    .Replace("{group}", Group)
                    .Replace("{body}", CelestialBody.name)
                    .Trim();
                LaunchSiteManager.PrepareCopiedSite(siteNode, name);
            }

            LaunchSiteManager.AttachLaunchSite(copy, node);
            KerbalKonstructs.AttachFacilities(copy, node);

            foreach (KKFacility facility in copy.myFacilities)
            {
                facility.staticInstance = copy;
            }

            if (copy.hasLauchSites && copy.launchSite != null)
            {
                if (copy.launchSite.ILSIsActive && ILSConfig.DetectNavUtils())
                {
                    ILSConfig.GenerateFullILSConfig(copy);
                }
                API.OnLaunchSiteAdded.Invoke(copy.launchSite);
            }
        }


        public void DeleteGroupCenter()
        {
            DeleteGroupCenter(false);
        }

        /// <summary>
        /// Deletes the group with its statics. staticsRemoved: the player or a mod removes the group, so
        /// API.OnStaticRemoved is called for each static (not when groups are unloaded with a save game).
        /// </summary>
        public void DeleteGroupCenter(bool staticsRemoved)
        {
            foreach (StaticInstance child in childInstances.ToArray())
            {
                if (staticsRemoved)
                {
                    KerbalKonstructs.instance.RemoveInstance(child);
                }
                else
                {
                    KerbalKonstructs.instance.DeleteInstance(child);
                }
            }

            if (StaticsEditorGUI.GetActiveGroup() == this) StaticsEditorGUI.SetActiveGroup(null);

            StaticDatabase.RemoveGroupCenter(this);
            // check later when saving if this file is empty

            anchoredGroups.Remove(this);
            if (anchor != null)
            {
                groupsByAnchor.Remove(anchor.transform);
                GameObject.Destroy(anchor);
            }
            GameObject.Destroy(gameObject);

            KerbalKonstructs.deletedGroups.Add(this);

            Log.Normal("deleted GroupCenter: " + dbKey);
        }


        internal void SetReference()
        {
            if (pqsCity == null)
            {
                return;
            }
            pqsCity.repositionToSphere = SeaLevelAsReference;
            pqsCity.repositionToSphereSurface = !SeaLevelAsReference; //Snap to surface?
            pqsCity.repositionToSphereSurfaceAddHeight = !SeaLevelAsReference;
        }

        public double surfaceHeight
        {
            get
            {
                if (!HasPQS)
                {
                    // no terrain: sea level
                    return 0d;
                }
                return (CelestialBody.pqsController.GetSurfaceHeight(CelestialBody.GetRelSurfaceNVector(RefLatitude, RefLongitude).normalized * CelestialBody.Radius) - CelestialBody.pqsController.radius);
            }
        }

        public string dbKey
        {
            get
            {
                var cb = CelestialBody;
                if (cb == null)
                    return string.Empty;
                return (CelestialBody.name + "_" + Group);
            }
        }

        public float heading
        {
            get
            {
                Vector3 myForward = Vector3.ProjectOnPlane(gameObject.transform.forward, upVector);
                float myHeading;

                if (Vector3.Dot(myForward, eastVector) >= 0)
                {
                    myHeading = Vector3.Angle(myForward, northVector);
                }
                else
                {
                    myHeading = (360 - Vector3.Angle(myForward, northVector) % 360);
                }
                return myHeading % 360;
            }
        }


        /// <summary>
        /// gives a vector to the east
        /// </summary>
        private Vector3 eastVector
        {
            get
            {
                return Vector3.Cross(upVector, northVector).normalized;
            }
        }

        /// <summary>
        /// vector to north
        /// </summary>
        private Vector3 northVector
        {
            get
            {
                return Vector3.ProjectOnPlane(CelestialBody.transform.up, upVector).normalized;
            }
        }

        private Vector3 upVector
        {
            get
            {
                return CelestialBody.GetSurfaceNVector(RefLatitude, RefLongitude).normalized;
            }
        }


    }
}
