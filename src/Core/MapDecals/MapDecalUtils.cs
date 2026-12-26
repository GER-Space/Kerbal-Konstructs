using KerbalKonstructs.UI;
using System.Linq;
using UnityEngine;


namespace KerbalKonstructs.Core
{
    class MapDecalUtils
    {
        /// <summary>
        /// Rebuilds a body's terrain after its map decals changed (placed, moved, deleted while the scene runs).
        /// KSP restarts the sphere of the body a scene is on when the scene loads (PSystemSetup.SetPQSActive:
        /// ForceStart, StartSphere(force) -> SetupMods: the Space Center scene, the flight when a vessel is loaded or
        /// launched) and resets all others (ResetAndWait), which collect their mods when they start again. So decals
        /// that exist before a scene loads (KK's configs, loaded in the main menu, and the save game's, see
        /// CareerMapDecals.PreloadDecals) are part of the terrain without a rebuild. Only a sphere that is running in
        /// the flight or Space Center scene, where the decal tools are, is rebuilt here. A rebuild elsewhere would be
        /// wasted (the next scene restarts the sphere) or harmful: started outside those scenes KSP's texture atlas mod
        /// (PQSMod_TextureAtlas, the Ultra terrain shader's textures) doesn't set itself up, and the terrain stays
        /// untextured.
        /// </summary>
        internal static void RebuildSphere(CelestialBody body)
        {
            if (body == null || body.pqsController == null || !body.pqsController.isStarted)
            {
                return;
            }
            if (HighLogic.LoadedScene == GameScenes.FLIGHT || HighLogic.LoadedScene == GameScenes.SPACECENTER)
            {
                Log.Normal("Rebuilding PQS sphere on: " + body.name);
                body.pqsController.RebuildSphere();
            }
        }


        internal static void GetSquadMaps()
        {
            MapDecalsMap noHeighmap = ScriptableObject.CreateInstance<MapDecalsMap>();
            noHeighmap.map = null;
            noHeighmap.isHeightMap = true;
            noHeighmap.Name = "None";

            MapDecalsMap noColormap = ScriptableObject.CreateInstance<MapDecalsMap>();
            noColormap.map = null;
            noColormap.isHeightMap = false;
            noColormap.Name = "None";

            DecalsDatabase.RegisterMap(noHeighmap);
            DecalsDatabase.RegisterMap(noColormap);


            PQSMod_MapDecal[] allMapDecals = Resources.FindObjectsOfTypeAll<PQSMod_MapDecal>();

            foreach (var mapDecal in allMapDecals)
            {
                //Log.Normal("");
                //    Log.Normal("Stats for: " + mapDecal.name);
                if (mapDecal.heightMap != null)
                {
                    MapDecalsMap heightMap = ScriptableObject.CreateInstance<MapDecalsMap>();
                    heightMap.isHeightMap = true;
                    heightMap.map = mapDecal.heightMap;
                    heightMap.Name = "height_" + mapDecal.name;
                    DecalsDatabase.RegisterMap(heightMap);

                    // Log.Normal("MapDecal: heightmap: " + mapDecal.heightMap.name);

                }

                if (mapDecal.colorMap != null)
                {
                    MapDecalsMap colorMap = ScriptableObject.CreateInstance<MapDecalsMap>();
                    colorMap.isHeightMap = false;
                    colorMap.map = mapDecal.colorMap;
                    colorMap.Name = "color_" + mapDecal.name;
                    DecalsDatabase.RegisterMap(colorMap);
                    //      Log.Normal("MapDecal: colormap: " + mapDecal.colorMap.name);
                }


                //Log.Normal("MapDecal: Radius: " + mapDecal.radius.ToString());
                //Log.Normal("MapDecal: Vector: " + mapDecal.position.ToString());
                //Log.Normal("MapDecal: Offset: " + mapDecal.absoluteOffset);
                //Log.Normal("MapDecal: UseABS: " + mapDecal.absolute.ToString());

                //Log.Normal("MapDecal: Heightmapdeformity: " + mapDecal.heightMapDeformity.ToString());

                //Log.Normal("MapDecal: modisenabled " + mapDecal.modEnabled.ToString());
                //Log.Normal("MapDecal: order: " + mapDecal.order.ToString());
                //Log.Normal("MapDecal: requirement: " + mapDecal.requirements.ToString());
                //Log.Normal("MapDecal: smoothcolor: " + mapDecal.smoothColor.ToString());
                //Log.Normal("MapDecal: smoothhheight: " + mapDecal.smoothHeight.ToString());
                //if (mapDecal.sphere != null )
                //    Log.Normal("MapDecal: sphere: " + mapDecal.sphere.name.ToString());
                //Log.Normal("MapDecal: Alphaheight: " + mapDecal.useAlphaHeightSmoothing.ToString());
                //Log.Normal("MapDecal: Cullblack: " + mapDecal.cullBlack.ToString());


            }

            PQSMod_MapDecalTangent[] allMapDecalTangents = Resources.FindObjectsOfTypeAll<PQSMod_MapDecalTangent>();

            foreach (var mapDecal in allMapDecalTangents)
            {
                //Log.Normal("");
                //Log.Normal("Stats for: " + mapDecal.name);

                if (mapDecal.heightMap != null)
                {
                    MapDecalsMap heightMap = ScriptableObject.CreateInstance<MapDecalsMap>();
                    heightMap.isHeightMap = true;
                    heightMap.map = mapDecal.heightMap;
                    heightMap.Name = "height_" + mapDecal.name;
                    DecalsDatabase.RegisterMap(heightMap);
                    //Log.Normal("MapDecalTGT: heightmap: " + mapDecal.heightMap.name);
                }

                if (mapDecal.colorMap != null)
                {
                    MapDecalsMap colorMap = ScriptableObject.CreateInstance<MapDecalsMap>();
                    colorMap.isHeightMap = false;
                    colorMap.map = mapDecal.colorMap;
                    colorMap.Name = "color_" + mapDecal.name;
                    DecalsDatabase.RegisterMap(colorMap);
                    //Log.Normal("MapDecalTGT: colormap: " + mapDecal.colorMap.name);
                }

                //Log.Normal("MapDecalTGT: Radius: " + mapDecal.radius.ToString());
                //Log.Normal("MapDecalTGT: Vector:  " + mapDecal.position.ToString());
                //Log.Normal("MapDecalTGT: Offset: " + mapDecal.absoluteOffset);
                //Log.Normal("MapDecalTGT: UseABS: " + mapDecal.absolute.ToString());

                //Log.Normal("MapDecalTGT: Heightmapdeformity: " + mapDecal.heightMapDeformity.ToString());

                //Log.Normal("MapDecalTGT: modisenabled: " + mapDecal.modEnabled.ToString());
                //Log.Normal("MapDecalTGT: order: " + mapDecal.order.ToString());
                //Log.Normal("MapDecalTGT: requirement: " + mapDecal.requirements.ToString());
                //Log.Normal("MapDecalTGT: smoothcolor: " + mapDecal.smoothColor.ToString());
                //Log.Normal("MapDecalTGT: smoothhheight: " + mapDecal.smoothHeight.ToString());
                //if (mapDecal.sphere != null)
                //    Log.Normal("MapDecalTGT: sphere: " + mapDecal.sphere.name.ToString());
                //Log.Normal("MapDecalTGT: Alphaheight: " + mapDecal.useAlphaHeightSmoothing.ToString());
                //Log.Normal("MapDecalTGT: Cullblack: " + mapDecal.cullBlack.ToString());


            }

            Log.Normal("Imported " + (DecalsDatabase.allHeightMaps.Count + DecalsDatabase.allColorMaps.Count) + " Maps from around the universe");
            //foreach (var map in DecalsDatabase.allDecalMaps)
            //{
            //    Log.Normal("DecalMap: " + map.name);
            //}
        }

        #region creating, placing and deleting decals
        // Shared by the API (src/ExternalAPI/MapDecalAPI.cs), the terrain editor and the save game (CareerMapDecals).

        /// <summary>
        /// A decal name nobody uses yet: the base name, then "_2", "_3", ...
        /// </summary>
        internal static string GetUniqueDecalName(string baseName)
        {
            if (string.IsNullOrEmpty(baseName))
            {
                baseName = "KK_MapDecal";
            }
            string name = baseName;
            int number = 2;
            while (DecalsDatabase.allMapDecalInstances.Any(d => d.Name == name))
            {
                name = baseName + "_" + number;
                number++;
            }
            return name;
        }


        /// <summary>
        /// The decal with that name, or null
        /// </summary>
        internal static MapDecalInstance GetDecalByName(string name)
        {
            return string.IsNullOrEmpty(name) ? null : DecalsDatabase.allMapDecalInstances.FirstOrDefault(d => d.Name == name);
        }


        // a decal without a group (MapDecalInstance's default)
        private const string noGroup = "Ungrouped";

        /// <summary>
        /// The group center closest to a point on the same body, or null. Decals of the save game only go into save-game
        /// groups, those of config files into the others.
        /// </summary>
        internal static GroupCenter GetClosestCenter(CelestialBody body, Vector3 position, bool inSavegame)
        {
            return StaticDatabase.allGroupCenters
                .Where(g => g.CelestialBody == body && g.gameObject != null && g.isInSavegame == inSavegame)
                .OrderBy(g => Vector3.Distance(position, g.gameObject.transform.position))
                .FirstOrDefault();
        }


        /// <summary>
        /// A decal keeps the group that was chosen for it. Only when that doesn't exist (none chosen yet, deleted), or isn't
        /// a save-game group for a decal of the save game, it gets the closest one on its body.
        /// </summary>
        internal static void SetGroupIfMissing(MapDecalInstance decal)
        {
            string key = decal.CelestialBody.name + "_" + decal.Group;
            if (StaticDatabase.HasGroupCenter(key) && (!decal.isInSavegame || StaticDatabase.GetGroupCenter(key).isInSavegame))
            {
                return;
            }
            GroupCenter closest = GetClosestCenter(decal.CelestialBody, decal.mapDecal.transform.position, decal.isInSavegame);
            if (closest != null)
            {
                decal.Group = closest.Group;
            }
            else if (decal.isInSavegame)
            {
                decal.Group = noGroup;
            }
        }


        /// <summary>
        /// Puts a decal at its latitude, longitude and altitude (AbsolutOffset) and applies its settings to the terrain.
        /// rebuildSphere: rebuild the body's terrain now (false when several decals change: rebuild once after them).
        /// </summary>
        internal static void PlaceDecal(MapDecalInstance decal, bool rebuildSphere)
        {
            decal.mapDecal.transform.position = decal.CelestialBody.GetWorldSurfacePosition(decal.Latitude, decal.Longitude, decal.AbsolutOffset);
            decal.mapDecal.transform.up = decal.CelestialBody.GetSurfaceNVector(decal.Latitude, decal.Longitude);
            decal.Update(false);
            if (rebuildSphere)
            {
                RebuildSphere(decal.CelestialBody);
            }
        }


        /// <summary>
        /// Creates a decal and applies it to the terrain.
        /// altitude: the height (above sea level) the decal levels the ground to; null: the terrain height at its center.
        /// group: null for the closest group on the body. inSavegame: stored in the save game, not in a config file.
        /// Returns null when neither map exists.
        /// </summary>
        internal static MapDecalInstance CreateDecal(CelestialBody body, double latitude, double longitude, double radius,
            string heightMapName, string colorMapName, double? altitude, double heightMapDeformity, float angle,
            string group, bool inSavegame, string name, bool cullBlack = false)
        {
            if (DecalsDatabase.GetHeightMapByName(heightMapName) == null && DecalsDatabase.GetColorMapByName(colorMapName) == null)
            {
                Log.UserError("Map decal not created: neither the height map \"" + heightMapName + "\" nor the color map \"" + colorMapName + "\" exists");
                return null;
            }

            MapDecalInstance decal = new MapDecalInstance();
            decal.Name = GetUniqueDecalName(name);
            decal.isInSavegame = inSavegame;
            decal.CelestialBody = body;
            decal.Latitude = latitude;
            decal.Longitude = longitude;
            decal.Radius = radius;
            decal.HeightMapName = string.IsNullOrEmpty(heightMapName) ? "None" : heightMapName;
            decal.ColorMapName = string.IsNullOrEmpty(colorMapName) ? "None" : colorMapName;
            decal.HeightMapDeformity = heightMapDeformity;
            decal.Angle = angle;
            decal.CullBlack = cullBlack;
            decal.UseAbsolut = true;
            decal.AbsolutOffset = (float)(altitude ?? (body.pqsController.GetSurfaceHeight(body.GetRelSurfaceNVector(latitude, longitude)) - body.Radius));

            Vector3 center = body.GetWorldSurfacePosition(latitude, longitude, decal.AbsolutOffset);
            if (!string.IsNullOrEmpty(group))
            {
                decal.Group = inSavegame ? InstanceUtil.FindOrCreateLocalGroup(body, group, latitude, longitude, true).Group : group;
            }
            else
            {
                GroupCenter closest = GetClosestCenter(body, center, inSavegame);
                if (closest != null)
                {
                    decal.Group = closest.Group;
                }
            }

            PlaceDecal(decal, true);
            return decal;
        }


        /// <summary>
        /// Removes a decal from the terrain and the database. A decal from a config file is also removed from its
        /// file at the next Save All.
        /// rebuildSphere: rebuild the body's terrain now (false when several decals go: rebuild once after them).
        /// </summary>
        internal static void DeleteDecal(MapDecalInstance decal, bool rebuildSphere = true)
        {
            decal.gameObject.transform.parent = null;
            decal.mapDecal.transform.parent = null;
            decal.gameObject.DestroyGameObject();

            if (rebuildSphere && decal.CelestialBody != null)
            {
                RebuildSphere(decal.CelestialBody);
            }

            DecalsDatabase.DeleteMapDecalInstance(decal);
            if (!decal.isInSavegame)
            {
                DecalsDatabase.deletedMapDecals.Add(decal);
            }
        }

        #endregion


        internal static MapDecalInstance SpawnNewDecalInstance(bool inSavegame)
        {
            MapDecalInstance newMapDecal = new MapDecalInstance();
            newMapDecal.isInSavegame = inSavegame;
            newMapDecal.CelestialBody = FlightGlobals.currentMainBody;

            // at the center of the active (or closest local) group, in that group; without one at the vessel
            Vector3 position = FlightGlobals.ActiveVessel.transform.position;
            StaticsEditorGUI.ResetLocalGroupList();
            GroupCenter center = StaticsEditorGUI.GetCloesedCenter(position);
            if (inSavegame && center != null && !center.isInSavegame)
            {
                // a decal of the save game: only save-game groups
                center = GetClosestCenter(newMapDecal.CelestialBody, position, true);
                if (center != null && Vector3.Distance(position, center.gameObject.transform.position) > KerbalKonstructs.localGroupRange)
                {
                    center = null;
                }
            }
            if (center != null && center.gameObject != null)
            {
                position = center.gameObject.transform.position;
                newMapDecal.Group = center.Group;
            }

            newMapDecal.mapDecal.position = FlightGlobals.currentMainBody.transform.InverseTransformPoint(position);

            newMapDecal.mapDecal.transform.position = position;

            double lat, lon, alt;


            FlightGlobals.currentMainBody.GetLatLonAlt(position, out lat, out lon, out alt);

            newMapDecal.Latitude = lat;
            newMapDecal.Longitude = lon;
            newMapDecal.AbsolutOffset = (float)alt;
            newMapDecal.mapDecal.transform.up = FlightGlobals.currentMainBody.GetSurfaceNVector(lat, lon);

            //Log.Normal("New MapDecalInstance created");
            return newMapDecal;

        }

    }
}
