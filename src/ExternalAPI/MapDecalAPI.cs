using KerbalKonstructs.Core;
using System.Linq;

namespace KerbalKonstructs
{
    /// <summary>
    /// Map decals (terrain changes) for mods that build bases: level the ground around a building, or put any
    /// height or color map on the terrain. Decals are named; save-game decals are saved with the game.
    /// The work is done by Core.MapDecalUtils, which the terrain editor and the save game use too.
    /// </summary>
    public static partial class API
    {
        /// <summary>
        /// The height map that levels the ground: flat at the decal's altitude, blended into the terrain at the edge.
        /// </summary>
        public const string FlatHeightMap = "AllBlack";


        /// <summary>
        /// Levels the ground in a circle: flat at the given altitude (above sea level), blended into the surrounding
        /// terrain at the edge. altitude null: the terrain height at the center.
        /// Returns the decal's name (for RemoveMapDecal), or null.
        /// </summary>
        public static string FlattenTerrain(string bodyName, double latitude, double longitude, double radius, double? altitude = null,
            string group = null, bool inSavegame = true, string name = null)
        {
            return PlaceMapDecal(bodyName, latitude, longitude, radius, FlatHeightMap, null, altitude, 0d, 0f, group, inSavegame, name);
        }


        /// <summary>
        /// Puts a map decal on the terrain. Returns its name (for RemoveMapDecal), or null.
        /// heightMap / colorMap: names of KK decal maps (KK_DecalsMap configs, see API.GetMapDecalMaps), null for none;
        /// at least one is needed. altitude: the height the decal works from (absolute, above sea level);
        /// null: the terrain height at the center. heightMapDeformity: how high the height map's white is above its
        /// black (0: flat). angle: rotation in degrees. group: the KK group it belongs to, null for the closest group on
        /// the body. inSavegame: stored in the save game (default) instead of a config file. A save-game decal only goes
        /// into save-game groups, chosen or created like in PlaceStatic.
        /// name: a number is added when it's taken (default "KK_MapDecal").
        /// cullBlack: the height map's black parts leave the terrain as it is; only the rest changes it. A large decal
        /// with a white shape on black changes the ground in that shape only (e.g. a long, narrow strip for a runway):
        /// small decals don't show on the terrain, so small or narrow shapes need a larger decal around them.
        /// </summary>
        public static string PlaceMapDecal(string bodyName, double latitude, double longitude, double radius,
            string heightMap, string colorMap = null, double? altitude = null, double heightMapDeformity = 0d, float angle = 0f,
            string group = null, bool inSavegame = true, string name = null, bool cullBlack = false)
        {
            CelestialBody body = ConfigUtil.GetCelestialBody(bodyName);
            if (body == null || body.pqsController == null)
            {
                Log.UserWarning("API:PlaceMapDecal: no body with terrain named " + bodyName);
                return null;
            }

            MapDecalInstance decal = MapDecalUtils.CreateDecal(body, latitude, longitude, radius, heightMap, colorMap, altitude,
                heightMapDeformity, angle, group, inSavegame, name, cullBlack);
            if (decal == null)
            {
                return null;
            }
            if (!inSavegame)
            {
                ConfigParser.SaveMapDecalInstance(decal);
            }
            return decal.Name;
        }


        /// <summary>
        /// Removes a map decal from the terrain. Returns false when there is no decal with that name.
        /// A decal from a config file is taken out of its file right away (PlaceMapDecal writes it right away too);
        /// save-game decals are saved with the game.
        /// </summary>
        public static bool RemoveMapDecal(string name)
        {
            MapDecalInstance decal = MapDecalUtils.GetDecalByName(name);
            if (decal == null)
            {
                Log.UserWarning("API:RemoveMapDecal: no map decal named " + name);
                return false;
            }
            MapDecalUtils.DeleteDecal(decal);
            ConfigParser.RemoveMapDecalFromFile(decal);
            return true;
        }


        /// <summary>
        /// The map decal with that name, or null.
        /// </summary>
        public static MapDecalInstance GetMapDecal(string name)
        {
            return MapDecalUtils.GetDecalByName(name);
        }


        /// <summary>
        /// The names of the decal maps that can be used as height maps and as color maps.
        /// </summary>
        public static void GetMapDecalMaps(out string[] heightMaps, out string[] colorMaps)
        {
            heightMaps = DecalsDatabase.allHeightMaps.Select(m => m.Name).ToArray();
            colorMaps = DecalsDatabase.allColorMaps.Select(m => m.Name).ToArray();
        }
    }
}
