using KerbalKonstructs.Core;
using KerbalKonstructs.Modules;
using KerbalKonstructs.UI;
using KerbalKonstructs.UI2;
using System;
using System.Collections.Generic;
using UnityEngine;

namespace KerbalKonstructs
{
    public static partial class API
    {

        public static Action<GameObject> OnBuildingSpawned = delegate { };
        public static Action<StaticInstance> OnStaticClicked = delegate { };
        public static Action<StaticInstance> OnStaticMouseEnter = delegate { };
        public static Action<StaticInstance> OnStaticMouseExit = delegate { };
        public static Action<GroupCenter> OnGroupSaved = delegate { };

        /// <summary>
        /// A static was placed: created by PlaceStatic or CopyGroup, spawned in the instance editor, or its placement
        /// confirmed in the career placement editor ("Save & Close"; statics from SpawnObject). Not called when
        /// statics are loaded from configs or a save game.
        /// </summary>
        public static Action<StaticInstance> OnStaticPlaced = delegate { };
        /// <summary>
        /// A static is about to be removed by the player (editors, also with its group) or a mod (RemoveStatic,
        /// RemoveGroup); called while it still exists. Not called when statics are unloaded with a save game or scene.
        /// </summary>
        public static Action<StaticInstance> OnStaticRemoved = delegate { };

        public static string SpawnObject(string modelName)
        {
            return SpawnObject(modelName, null);
        }

        /// <summary>
        /// Spawns a static of the model at the active vessel and opens the career placement editor for it, with the
        /// options a mod wants (group, heading and move steps, snapping; see PlacementOptions).
        /// </summary>
        public static string SpawnObject(string modelName, PlacementOptions options)
        {
            StaticModel model = StaticDatabase.GetModelByName(modelName);
            if (model != null)
            {
                return CareerEditor.instance.SpawnInstance(model, 3f, KerbalKonstructs.instance.GetCurrentBody().transform.InverseTransformPoint(FlightGlobals.ActiveVessel.transform.position), options);
            }
            else
            {
                Log.UserError("API:SpawnObject: Could not find selected KK-Model named: " + modelName);
                return null;
            }
        }

        /// <summary>
        /// Opens the career placement editor for a save-game static that was placed before (SpawnObject), to move or
        /// turn it, with the same options. "Place here" fires OnStaticPlaced again; closing without it puts the
        /// static back. Returns false for statics that aren't in the save game.
        /// </summary>
        public static bool EditStatic(string uuid, PlacementOptions options = null)
        {
            StaticInstance instance = getStaticInstanceByUUID(uuid);
            if (instance == null)
            {
                Log.UserWarning("API:EditStatic: Can´t find a static with the UUID: " + uuid);
                return false;
            }
            return CareerEditor.instance.EditInstance(instance, options);
        }

        /// <summary>
        /// Moves the static that is being placed now (SpawnObject, EditStatic) to a position in its group's local
        /// frame, like the editor's own buttons do: snapped (PlacementOptions.snapPosition), the gizmo follows, and
        /// it can be undone. For mods with their own way to pick the spot, e.g. a click on their grid.
        /// Returns false when this static isn't being placed.
        /// </summary>
        public static bool MovePlacedStatic(string uuid, Vector3 localPosition)
        {
            if (!CareerEditor.instance.IsPlacing(getStaticInstanceByUUID(uuid)))
            {
                return false;
            }
            CareerEditor.instance.MoveTo(localPosition);
            return true;
        }

        /// <summary>
        /// Places the static that is being placed now where it is, like the editor's "Place here" button: the editor
        /// closes (PlacementOptions.onClosed), then OnStaticPlaced. Returns false when this static isn't being
        /// placed, is too far from where it was spawned (SetEditorRange) or can't go there (PlacementOptions.placementProblem).
        /// </summary>
        public static bool ConfirmPlacement(string uuid)
        {
            return CareerEditor.instance.IsPlacing(getStaticInstanceByUUID(uuid)) && CareerEditor.instance.PlaceHere();
        }

        /// <summary>
        /// Whether the static that is being placed now could be placed at a position in its group's local frame
        /// (it can only go so far from where it was spawned, SetEditorRange). False when it isn't being placed.
        /// </summary>
        public static bool IsPlacementInRange(string uuid, Vector3 localPosition)
        {
            return CareerEditor.instance.IsPlacing(getStaticInstanceByUUID(uuid)) && CareerEditor.instance.InRangeAt(localPosition);
        }

        /// <summary>
        /// Sets the scale of a static object to 0, making it invisible and effectively deactivating it.
        /// </summary>
        public static bool DeactivateStatic(string uuid)
        {
            if (StaticDatabase.instancedByUUID.ContainsKey(uuid))
            {
                StaticDatabase.instancedByUUID[uuid].ModelScaleSave = StaticDatabase.instancedByUUID[uuid].ModelScale;
                StaticDatabase.instancedByUUID[uuid].ModelScale = 0;
                StaticDatabase.instancedByUUID[uuid].Update();
                return true;
            }
            else
            {
                Log.UserWarning("API:DeactivateStatic: Can´t find a static with the UUID: " + uuid);
                return false;
            }
        }

        /// <summary>
        /// Resets the scale of a static object to the value it had before it was deactivated, or setting it to 1 if no previous value was saved.
        /// </summary>
        public static bool ActivateStatic(string uuid)
        {
            if (StaticDatabase.instancedByUUID.ContainsKey(uuid))
            {
                if (StaticDatabase.instancedByUUID[uuid].ModelScaleSave != -1)
                {
                    StaticDatabase.instancedByUUID[uuid].ModelScale = StaticDatabase.instancedByUUID[uuid].ModelScaleSave;
                }

                if (StaticDatabase.instancedByUUID[uuid].ModelScale == 0)
                {
                    StaticDatabase.instancedByUUID[uuid].ModelScale = 1;
                }
                StaticDatabase.instancedByUUID[uuid].ModelScaleSave = -1;

                StaticDatabase.instancedByUUID[uuid].Update();
                return true;
            }
            else
            {
                Log.UserWarning("API:ActivateStatic: Can´t find a static with the UUID: " + uuid);
                return false;
            }
        }

        public static void RemoveStatic(string uuid)
        {
            if (StaticDatabase.instancedByUUID.ContainsKey(uuid))
            {
                // like the editors: OnStaticRemoved, and a static from a config file leaves its file at the next save
                KerbalKonstructs.instance.RemoveInstance(StaticDatabase.instancedByUUID[uuid]);
            }
            else
            {
                Log.UserWarning("API:RemoveObject: Can´t find a static with the UUID: " + uuid);
            }
        }

        public static void HighLightStatic(string uuid, Color color)
        {
            if (StaticDatabase.instancedByUUID.ContainsKey(uuid))
            {
                StaticDatabase.instancedByUUID[uuid].HighlightObject(color);
            }
            else
            {
                Log.UserWarning("API:Highlight: Can´t find a static with the UUID: " + uuid);
            }
        }

        /// <summary>
        /// The name of a static's model (the "name" of its STATIC config), or null when there's no such static.
        /// </summary>
        public static string GetModelName(string uuid)
        {
            if (StaticDatabase.instancedByUUID.TryGetValue(uuid ?? "", out StaticInstance instance))
            {
                return instance.model?.name;
            }
            Log.UserWarning("API:GetModelName: Can´t find a static with the UUID: " + uuid);
            return null;
        }

        public static string GetModelTitel(string uuid)
        {
            if (StaticDatabase.instancedByUUID.ContainsKey(uuid))
            {
                return StaticDatabase.instancedByUUID[uuid].model.title;
            }
            else
            {
                Log.UserWarning("API:GetModelTitel: Can´t find a static with the UUID: " + uuid);
                return null;
            }
        }

        public static void SetEditorRange(float newRange)
        {
            CareerEditor.maxEditorRange = newRange;
        }


        public static GameObject GetGameObject(string uuid)
        {
            if (StaticDatabase.instancedByUUID.ContainsKey(uuid))
            {
                return (StaticDatabase.instancedByUUID[uuid]).gameObject;
            }
            else
            {
                Log.UserWarning("API:GetGameObject: Can´t find a static with the UUID: " + uuid);
                return null;
            }
        }

        /// <summary>
        /// Places a static at a position, alt meters above the terrain. inSavegame: the static belongs to the save
        /// game (saved and loaded with it, like the statics of the career editor); false: it is written to an instance
        /// config file in GameData right away, like the statics of the instance editor.
        /// groupname: the group on this body it goes into. When there is none with this name, it is created at the static.
        /// When the group is more than 25 km away, or stored somewhere else (a save-game static only goes into a save-game
        /// group), it goes into another one of the same name with a number ("SaveGame_0"), created if needed: see the
        /// static's Group. Returns its UUID, or null.
        /// </summary>
        public static string PlaceStatic(string modelName, string bodyName, double lat, double lng, float alt, float rotation, bool isScanable = false, string groupname = "SaveGame", string variant = default, bool inSavegame = true)
        {
            StaticModel model = StaticDatabase.GetModelByName(modelName);
            if (model != null)
            {
                StaticInstance instance = new StaticInstance();

                instance.heighReference = HeightReference.Terrain;

                //instance.mesh = UnityEngine.Object.Instantiate(model.prefab);
                instance.RadiusOffset = alt;
                instance.CelestialBody = ConfigUtil.GetCelestialBody(bodyName);
                // (a missing group is created in Orientate, see InstanceUtil.CreateGroupCenterIfMissing)
                instance.Group = string.IsNullOrEmpty(groupname) ? "SaveGame" : groupname;

                instance.RadialPosition = KKMath.GetRadiadFromLatLng(instance.CelestialBody, lat, lng);
                instance.RotationAngle = rotation;
                instance.Orientation = Vector3.up;
                instance.VisibilityRange = (PhysicsGlobals.Instance.VesselRangesDefault.flying.unload + 3000);
                instance.RefLatitude = lat;
                instance.RefLongitude = lng;

                instance.model = model;
                instance.configUrl = null;
                instance.isInSavegame = inSavegame;

                instance.isScanable = isScanable;

                // annoying to understand it and get it working.
                // After adding this my test instances were spawned too high
                if (variant == default || !instance.model.hasVariants)
                {
                    instance.VariantName = string.Empty;
                }
                else
                {
                    instance.VariantName = variant;
                }

                instance.Orientate();
                instance.Activate();
                // new statics: terrain shader with the terrain color
                KKTerrain.SetupNewStatic(instance);
                if (!inSavegame)
                {
                    // its group too: without it, the static can't be loaded
                    if (instance.groupCenter.configPath == null)
                    {
                        instance.groupCenter.Save();
                    }
                    instance.configPath = ConfigUtil.NewInstanceDir(instance.Group) + "/" + model.name + "-instances.cfg";
                    instance.SaveConfig();
                }

                OnStaticPlaced.Invoke(instance);
                return instance.UUID;
            }

            Log.UserError("API:PlaceStatic: StaticModel not found in Database: " + modelName);
            return null;
        }

        public static StaticInstance getStaticInstanceByUUID(string uuid)
        {
            if (StaticDatabase.instancedByUUID.ContainsKey(uuid))
            {
                return StaticDatabase.instancedByUUID[uuid];
            }
            return null;
        }

        /// <summary>
        /// Is a static in the savegame that KK couldn't load (its model, body or group is missing)? KK keeps it in the
        /// save, and it comes back once the model loads again. A static that is neither this nor known to
        /// getStaticInstanceByUUID is gone. Savegame statics are loaded with the game's scenarios: ask from a
        /// scenario's Start or later, not from OnLoad.
        /// </summary>
        public static bool IsStaticUnloadable(string uuid)
        {
            return Modules.CareerObjects.IsUnloadable(uuid);
        }

        #region groups

        public static bool OpenGroupEditor(string groupName, string bodyName = null)
        {
            if (bodyName == null)
            {
                bodyName = StaticDatabase.lastActiveBody.name;
            }

            string groupNameB = $"{bodyName}_{groupName}";
            if (StaticDatabase.HasGroupCenter(groupNameB))
            {
                InstanceEditor.CloseEditors();
                TerrainEditor.Instance.Close();
                GroupEditor.instance.Close();
                GroupEditor.selectedGroup = StaticDatabase.GetGroupCenter(groupNameB);
                GroupEditor.instance.Open();
                return true;
            }
            return false;
        }

        /// <summary>
        /// Creates a group on the current main body, at the active vessel or at RadialPosition. Returns its name, or an
        /// empty string when the body already has a group with this name (use GetGroupCenter for that one).
        /// </summary>
        public static string CreateGroup(string groupName, Vector3 RadialPosition = default(Vector3), float heading = 0f)
        {
            if (!StaticDatabase.HasGroupCenter(FlightGlobals.currentMainBody.name + "_" + groupName))
            {
                GroupCenter groupCenter = new GroupCenter
                {
                    Group = groupName,
                    CelestialBody = FlightGlobals.currentMainBody,
                    Heading = heading
                };
                if (RadialPosition == default(Vector3))
                {
                    // the vessel's lat / lon (double), not its float position relative to the body center
                    Vessel vessel = FlightGlobals.ActiveVessel;
                    groupCenter.RefLatitude = vessel.latitude;
                    groupCenter.RefLongitude = vessel.longitude;
                    groupCenter.RadialPosition = KKMath.GetRadiadFromLatLng(groupCenter.CelestialBody, vessel.latitude, vessel.longitude);
                    if (groupCenter.CelestialBody.pqsController == null)
                    {
                        // no terrain (gas giant): at the vessel's height above sea level
                        groupCenter.SeaLevelAsReference = true;
                        groupCenter.RadiusOffset = (float)vessel.altitude;
                    }
                }
                else
                {
                    groupCenter.RadialPosition = RadialPosition;
                }
                groupCenter.Spawn();
                Log.Normal("Created group " + groupCenter.Group);
                return groupCenter.Group;
            }
            Log.UserWarning($"API:CreateGroup: group with name {groupName} already exists.");
            return "";
        }

        public static bool RemoveGroup(string groupName, string bodyName = null)
        {
            if (bodyName == null)
            {
                bodyName = StaticDatabase.lastActiveBody.name;
            }

            string groupNameB = $"{bodyName}_{groupName}";
            if (StaticDatabase.HasGroupCenter(groupNameB))
            {
                StaticsEditorGUI.SetActiveGroup(StaticDatabase.GetGroupCenter(groupNameB));
                GroupEditor.selectedGroup = StaticDatabase.GetGroupCenter(groupNameB);
                GroupEditor.instance.DeleteGroupCenter();
                return true;
            }
            Log.UserWarning($"API:RemoveGroup: group with name {groupName} does not exists.");
            return false;
        }

        public static GroupCenter GetGroupCenter(string name, string bodyName = null)
        {
            if (bodyName == null)
            {
                bodyName = StaticDatabase.lastActiveBody.name;
            }   

            string groupNameB = $"{bodyName}_{name}";
            if (StaticDatabase.HasGroupCenter(groupNameB))
            {
                return StaticDatabase.GetGroupCenter(groupNameB);
            }
            Log.UserWarning($"API:GetGroupCenter: group with name {name} does not exists.");
            return null;
        }

        /// <summary>
        /// Copies the statics of a group into another group, with their facilities and launch sites
        /// (see the overload with launchSiteName for how copied launch sites are named and set up).
        /// </summary>
        public static bool CopyGroup(string toGroupName, string fromGroupName, string toBodyName = null, string fromBodyName = null)
        {
            return CopyGroup(toGroupName, fromGroupName, toBodyName, fromBodyName, GroupCenter.DefaultLaunchSiteNamePattern, false);
        }

        /// <summary>
        /// Copies the statics of a group into another group, with their facilities and launch sites.
        /// launchSiteName: the name of each copied launch site; {site} is the template site's name, {group} the target
        /// group, {body} its body (default "{site} ({group})"). A number is added when the name is taken.
        /// Copied launch sites start visible and open, free to open and worth nothing when closed, whatever the
        /// template's settings: a template may stay hidden, and the calling mod handles any cost.
        /// inSavegame: the target group and the copies are stored in the save game instead of config files. Only for a
        /// target group that is in the save game already, or a new, empty one that has no config file yet (e.g. from
        /// CreateGroup): a group from config files can't move into the save game (its file would load it a second time).
        /// </summary>
        public static bool CopyGroup(string toGroupName, string fromGroupName, string toBodyName, string fromBodyName, string launchSiteName, bool inSavegame)
        {
            if (toBodyName == null) { toBodyName = StaticDatabase.lastActiveBody.name; }
            if (fromBodyName == null) { fromBodyName = StaticDatabase.lastActiveBody.name; }
            string toGroupNameB = $"{toBodyName}_{toGroupName}";
            string fromGroupNameB = $"{fromBodyName}_{fromGroupName}";
            if (StaticDatabase.HasGroupCenter(toGroupNameB) && StaticDatabase.HasGroupCenter(fromGroupNameB))
            {
                GroupCenter target = StaticDatabase.GetGroupCenter(toGroupNameB);
                if (inSavegame && !target.MoveToSavegame())
                {
                    Log.UserWarning($"API:CopyGroup: the group {toGroupName} is stored in config files and can't move into the save game; copy into a new group or one in the save game");
                    return false;
                }
                StaticsEditorGUI.SetActiveGroup(target);
                target.CopyGroup(StaticDatabase.GetGroupCenter(fromGroupNameB), launchSiteName);
                return true;
            }
            Log.UserWarning($"API:CopyGroup: at least one of the groups does not exists.");
            return false;
        }

        /// <summary>
        /// Unfinished, currently it does nothing
        /// </summary>
        public static void MoveGroup(string groupname, CelestialBody body, Vector3 radialPosition, Vector3 orientation, bool seaLevelAsReference = false) { }

        /// <summary>
        /// Moves a static into another group. False when one of them doesn't exist, or when one is stored in the save game and
        /// the other in config files.
        /// </summary>
        public static bool AddStaticToGroup(string uuid, string groupName, string bodyName = null)
        {
            if (bodyName == null)
            {
                bodyName = StaticDatabase.lastActiveBody.name;
            }
            if (StaticDatabase.instancedByUUID.ContainsKey(uuid) && StaticDatabase.HasGroupCenter($"{bodyName}_{groupName}"))
            {
                StaticInstance instance = StaticDatabase.instancedByUUID[uuid];
                GroupCenter group = StaticDatabase.GetGroupCenter($"{bodyName}_{groupName}");
                if (!group.CanHold(instance.isInSavegame))
                {
                    Log.UserWarning(instance.isInSavegame
                        ? $"API:AddStaticToGroup: {uuid} belongs to the save game, the group {groupName} is stored in config files"
                        : $"API:AddStaticToGroup: {uuid} is stored in a config file, the group {groupName} only exists in this save game");
                    return false;
                }

                InstanceEditor.selectedInstance = instance;
                InstanceEditor.instance.SetGroup(group);

                return true;
            }
            Log.UserWarning($"API:AddStaticToGroup: the uuid and/or the groupname weren't found.");
            return false;
        }

        public static List<StaticInstance> GetGroupStatics(string groupName, string bodyName = null)
        {
            if (bodyName == null)
            {
                bodyName = StaticDatabase.lastActiveBody.name;
            }

            string groupNameB = $"{bodyName}_{groupName}";
            if (StaticDatabase.HasGroupCenter(groupNameB))
            {
                return StaticDatabase.GetGroupCenter(groupNameB).childInstances;
            }
            else
            {
                return new List<StaticInstance>();
            }
        }

        #endregion

        public static bool AddEnterTriggerCallback(string uuid, Action<Part> myFunction)
        {
            if (StaticDatabase.instancedByUUID.ContainsKey(uuid))
            {
                //do stuff
                StaticInstance instance = StaticDatabase.instancedByUUID[uuid];

                KKCallBack controller = instance.gameObject.GetComponent<KKCallBack>();
                if (controller == null)
                {
                    Log.UserWarning("API:AddEnterTriggerCallback: Can´t find a CallBack controller");
                    return false;
                }

                controller.RegisterEnterFunc(myFunction);
                return true;
            }
            else
            {
                Log.UserWarning("API:AddEnterTriggerCallback: Can´t find a static with the UUID: " + uuid);
                return false;
            }
        }

        public static bool AddStayTriggerCallback(string uuid, Action<Part> myFunction)
        {
            if (StaticDatabase.instancedByUUID.ContainsKey(uuid))
            {
                //do stuff
                StaticInstance instance = StaticDatabase.instancedByUUID[uuid];

                KKCallBack controller = instance.gameObject.GetComponent<KKCallBack>();
                if (controller == null)
                {
                    Log.UserWarning("API:AddStayTriggerCallback: Can´t find a CallBack controller");
                    return false;
                }

                controller.RegisterStayFunc(myFunction);
                return true;
            }
            else
            {
                Log.UserWarning("API:AddStayTriggerCallback: Can´t find a static with the UUID: " + uuid);
                return false;
            }
        }

        public static bool AddExitTriggerCallback(string uuid, Action<Part> myFunction)
        {
            if (StaticDatabase.instancedByUUID.ContainsKey(uuid))
            {
                //do stuff
                StaticInstance instance = StaticDatabase.instancedByUUID[uuid];

                KKCallBack controller = instance.gameObject.GetComponent<KKCallBack>();
                if (controller == null)
                {
                    Log.UserWarning("API:AddExitTriggerCallback: Can´t find a CallBack controller");
                    return false;
                }

                controller.RegisterExitFunc(myFunction);
                return true;
            }
            else
            {
                Log.UserWarning("API:AddExitTriggerCallback: Can´t find a static with the UUID: " + uuid);
                return false;
            }
        }

        public static void Save()
        {
            KerbalKonstructs.instance.SaveObjects();
        }

        /// <summary>
        /// Adds a check to the tests KSP runs before a launch from the VAB or SPH. The function is called with the
        /// name of the launch site for every launch and returns the test to add (or null for none).
        /// Same as CustomPreLaunchChecks.CPLC.RegisterCheck, which stays for mods built against the old DLL.
        /// </summary>
        public static void RegisterPreLaunchCheck(Func<string, PreFlightTests.IPreFlightTest> check)
        {
            CustomPreLaunchChecks.CPLC.RegisterCheck(check);
        }

        public static void RegisterOnBuildingSpawned(Action<GameObject> action)
        {
            OnBuildingSpawned += action;
        }

        public static void UnregisterOnBuildingSpawned(Action<GameObject> action)
        {
            OnBuildingSpawned -= action;
        }

        public static void RegisterOnStaticClicked(Action<StaticInstance> action)
        {
            OnStaticClicked += action;
        }

        public static void UnRegisterOnStaticClicked(Action<StaticInstance> action)
        {
            OnStaticClicked -= action;
        }

        public static void RegisterOnStaticMouseEnter(Action<StaticInstance> action)
        {
            OnStaticMouseEnter += action;
        }

        public static void UnRegisterOnStaticMouseEnter(Action<StaticInstance> action)
        {
            OnStaticMouseEnter -= action;
        }

        public static void RegisterOnStaticMouseExit(Action<StaticInstance> action)
        {
            OnStaticMouseExit += action;
        }

        public static void UnRegisterOnStaticMouseExit(Action<StaticInstance> action)
        {
            OnStaticMouseExit -= action;
        }


        public static void RegisterOnGroupSaved(Action<GroupCenter> action)
        {
            OnGroupSaved += action;
        }
        public static void UnRegisterOnGroupSaved(Action<GroupCenter> action)
        {
            OnGroupSaved -= action;
        }
    }
}
