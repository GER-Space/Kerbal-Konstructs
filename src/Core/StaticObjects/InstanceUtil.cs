using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace KerbalKonstructs.Core
{
    internal static class InstanceUtil
    {

        //        private static List<Type> behaviosToRemove = new List<Type> { typeof(DestructibleBuilding), typeof(CollisionEventsHandler), typeof(CrashObjectName), typeof(CommNet.CommNetHome), typeof(PQSCity2) };

        //private static List<Type> behavioursToRemove = new List<Type> { typeof(DestructibleBuilding), typeof(CrashObjectName), typeof(CommNet.CommNetHome), typeof(PQSCity2) };
        private static List<Type> behavioursToRemove = new List<Type> { typeof(CrashObjectName), typeof(CommNet.CommNetHome), typeof(PQSCity2), typeof(PQSCity), typeof(ScenarioUpgradeableFacilities), typeof(Upgradeables.UpgradeableFacility) };

        internal static List<TimeOfDayAnimation.MaterialProperty> dayNightEmissives = null;
        internal static Color dotColor;
        internal static string dotPoperty;
        internal static AnimationCurve dotAnimationCurve;
        internal static List<string> materialPropertyNames = new List<string>();




        /// <summary>
        /// Returns a StaticObject object for a gives GameObject
        /// </summary>
        /// <param name="gameObject"></param>
        /// <returns></returns>
		internal static StaticInstance GetStaticInstanceForGameObject(GameObject gameObject)
        {
            //Log.UserWarning("Depricated call");
            List<StaticInstance> objList = (from obj in StaticDatabase.allStaticInstances where obj.gameObject == gameObject select obj).ToList();

            if (objList.Count >= 1)
            {
                if (objList.Count > 1)
                {
                    Log.UserError("More than one StaticObject references to GameObject " + gameObject.name);
                }
                return objList[0];
            }

            Log.UserWarning("StaticObject doesn't exist for " + gameObject.name);
            return null;
        }

        /// <summary>
        /// Removes some unneeded behaviours from squad models and sets up the Destructibles
        /// </summary>
        internal static void MangleSquadStatic(StaticInstance instance)
        {
            GameObject gameObject = instance.mesh;
            //Log.Normal("Called for:" + instance.gameObject.name);

            foreach (var component in gameObject.GetComponentsInChildren<MonoBehaviour>(true))
            {

                if (behavioursToRemove.Contains(component.GetType()))
                {
                    //Log.Normal("Removed: " + component.GetType().ToString());
                    UnityEngine.Object.DestroyImmediate(component);
                }
            }

            //instance.gameObject.tag = String.Empty;

            //foreach (Transform transform in gameObject.transform.GetComponentsInChildren<Transform>(true))
            //{
            //    //transform.gameObject.tag = String.Empty;
            //    if (transform.name.Equals("wreck", StringComparison.InvariantCultureIgnoreCase))
            //    {
            //        transform.parent = null;
            //        GameObject.Destroy(transform.gameObject);
            //    }

            //    //if (transform.name.Equals("commnetnode", StringComparison.InvariantCultureIgnoreCase))
            //    //{
            //    //    transform.parent = null;
            //    //    GameObject.Destroy(transform.gameObject);
            //    //}
            //}
            int counter = 0;
            foreach (var component in gameObject.GetComponentsInChildren<DestructibleBuilding>(true))
            {
                component.id = instance.UUID + "_" + counter;
                component.preCompiledId = true;
                instance.destructible = component;
                //Log.Normal("registering destructible: " + component.id);
                counter++;
            }


            TimeOfDayAnimation dotAnim = gameObject.AddComponent<TimeOfDayAnimation>();
            dotAnim.emissives = new List<TimeOfDayAnimation.MaterialProperty>();
            foreach (var renderer in gameObject.GetComponentsInChildren<Renderer>(true))
            {
                foreach (Material mat in renderer.materials)
                {
                    // Log.Normal("found Material: " + gameObject.name +" " +  mat.name);
                    foreach (string matname in materialPropertyNames)
                    {
                        if (mat.name.Contains(matname))
                        //if (mat.name.Contains(matname) && mat.HasProperty(dotPoperty))
                        {
                            //Log.Normal("added Materialproperty to: " + gameObject.name + " "+ mat.name);

                            TimeOfDayAnimation.MaterialProperty mp = new TimeOfDayAnimation.MaterialProperty();
                            mp.material = mat;
                            mp.propertyName = dotPoperty;
                            mp.isDirty = true;
                            dotAnim.emissives.Add(mp);
                            break;
                        }
                    }
                }
            }
            dotAnim.emissiveTgtColor = dotColor;
            dotAnim.emissiveColorProperty = dotPoperty;
            dotAnim.emissivesCurve = dotAnimationCurve;
            dotAnim.enabled = true;

            // Lv3 Tracking Dish Animation
            if (instance.model.name == "SQUAD_LV3_Tracking_Dish")
            {
                DishController controller = gameObject.AddComponent<DishController>();

                controller.fakeTimeWarp = 1f;
                controller.maxSpeed = 2 / instance.ModelScale;
                controller.maxElevation = 90f;
                controller.minElevation = 5f;

                DishController.Dish dish = new DishController.Dish();
                dish.rotationTransform = gameObject.transform.FindRecursive("Lower Assembly");
                dish.elevationTransform = gameObject.transform.FindRecursive("Satellite Dish");
                controller.dishes = new DishController.Dish[] { dish };
                controller.enabled = true;
            }

        }

        /// <summary>
        /// Sets tje Layer of the Colliders
        /// </summary>
        /// <param name="sGameObject"></param>
        /// <param name="newLayerNumber"></param>
        internal static void SetLayerRecursively(StaticInstance instance, int newLayerNumber)
        {

            var transforms = instance.transform.gameObject.GetComponentsInChildren<Transform>(true);
            for (int i = 0; i < transforms.Length; i++)
            {
                // don't set trigger collider 
                if ((transforms[i].gameObject.GetComponent<Collider>() != null) && (transforms[i].gameObject.GetComponent<Collider>().isTrigger))
                {
                    continue;
                }
                transforms[i].gameObject.layer = newLayerNumber;
            }
        }

        /// <summary>
        /// Finds the group of a static, or creates it. A new static (or one of an old config) has a position on the body, but
        /// none in the group yet: it goes into the group with its name nearby (FindLocalGroup).
        /// </summary>
        /// <param name="instance"></param>
        internal static void CreateGroupCenterIfMissing(StaticInstance instance)
        {
            bool isUnplaced = instance.RelativePosition.Equals(Vector3.zero) && !instance.RadialPosition.Equals(Vector3.zero);
            if (!isUnplaced && StaticDatabase.HasGroupCenter(instance.groupCenterName))
            {
                return;
            }
            if (instance.RadialPosition.Equals(Vector3.zero))
            {
                Log.UserError("No Group Found and no position found to create a Group: " + instance.configPath);
                return;
            }

            instance.Group = FindOrCreateLocalGroup(instance.CelestialBody, instance.Group, KKMath.GetLatitudeInDeg(instance.RadialPosition),
                KKMath.GetLongitudeInDeg(instance.RadialPosition), instance.isInSavegame).Group;
        }


        /// <summary>
        /// The group with this name within localGroupRange of a position, or the closest one of the same name with a number
        /// (Name_0, Name_1, ...); null if there is none. Only groups that are stored in the same place: save-game groups for
        /// the statics and map decals of the save game, the others for those of config files.
        /// </summary>
        internal static GroupCenter FindLocalGroup(CelestialBody body, string name, double latitude, double longitude, bool inSavegame)
        {
            GroupCenter closest = null;
            double closestDistance = KerbalKonstructs.localGroupRange;
            foreach (GroupCenter center in StaticDatabase.allGroupCenters)
            {
                if (center.CelestialBody != body || !IsNameOrNumbered(center.Group, name)
                    || !(inSavegame ? center.CanHoldSavegameObjects : !center.isInSavegame))
                {
                    continue;
                }
                // (needs no terrain height, so it also works on gas giants)
                double distance = KKMath.SurfaceDistance(body, latitude, longitude, center.RefLatitude, center.RefLongitude);
                if (distance > KerbalKonstructs.localGroupRange)
                {
                    continue;
                }
                if (center.Group == name)
                {
                    return center;
                }
                if (closest == null || distance < closestDistance)
                {
                    closest = center;
                    closestDistance = distance;
                }
            }
            return closest;
        }


        /// <summary>
        /// The group for a new static or map decal at this position, see FindLocalGroup. A new one is created when there is
        /// none; it gets a number when the name is taken.
        /// </summary>
        internal static GroupCenter FindOrCreateLocalGroup(CelestialBody body, string name, double latitude, double longitude, bool inSavegame)
        {
            GroupCenter center = FindLocalGroup(body, name, latitude, longitude, inSavegame);
            if (center != null)
            {
                if (inSavegame)
                {
                    center.MoveToSavegame();
                }
                return center;
            }

            center = new GroupCenter();
            center.Group = name;
            center.RadialPosition = KKMath.GetRadiadFromLatLng(body, latitude, longitude);
            center.CelestialBody = body;
            center.isInSavegame = inSavegame;
            center.Spawn();
            Log.Normal("New GroupCenter Created: " + center.dbKey);
            return center;
        }


        // Name, or Name_<number>
        private static bool IsNameOrNumbered(string group, string name)
        {
            return group == name || (group.StartsWith(name + "_", System.StringComparison.Ordinal) && int.TryParse(group.Substring(name.Length + 1), out int _));
        }
    }
}
