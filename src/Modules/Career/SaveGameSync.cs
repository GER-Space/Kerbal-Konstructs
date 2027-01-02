using KerbalKonstructs.Core;
using System;

namespace KerbalKonstructs.Modules.Career
{
    /// <summary>
    /// KK's statics, map decals and career states stay in memory from scene to scene. KSP hands every new scene the
    /// scenario data of the save it belongs to: after a normal scene change that is what KK has just saved, after a
    /// quickload or revert it is an older state. What differs from the state in memory is loaded again, the rest stays
    /// (no statics are respawned and no terrain is rebuilt in a normal scene change).
    /// </summary>
    internal static class SaveGameSync
    {
        internal static void LoadDifferences(ConfigNode saved)
        {
            ConfigNode current = new ConfigNode("SCENARIO");
            CareerMapDecals.WriteDecals(current);
            CareerGroups.WriteGroups(current);
            CareerObjects.WriteBuildings(current);
            CareerState.Save(current);

            string decalDifference = FindDifference(saved, current, CareerMapDecals.decalCFGNodeName);
            string staticDifference = FindDifference(saved, current, CareerGroups.groupCFGNodeName)
                ?? FindDifference(saved, current, CareerObjects.buildingCFGNodeName);
            string stateDifference = FindDifference(saved, current, "Facilities")
                ?? FindDifference(saved, current, "LaunchSites");

            if (decalDifference != null)
            {
                Log.UserInfo("The save differs in " + decalDifference + ": loading its map decals");
                CareerMapDecals.LoadDecals(saved);
            }

            if (staticDifference != null)
            {
                Log.UserInfo("The save differs in " + staticDifference + ": loading its groups and statics");
                if (KerbalKonstructs.selectedInstance != null)
                {
                    // as in OnLevelWasLoad: the camera of the old scene is gone
                    KerbalKonstructs.DeselectObject(false, true);
                    KerbalKonstructs.camControl.active = false;
                }
                // while the statics with the stations still exist
                ConnectionManager.ResetAll();
                CareerGroups.LoadGroups(saved);
                CareerObjects.LoadBuildings(saved);
            }

            if (staticDifference != null || stateDifference != null)
            {
                if (stateDifference != null)
                {
                    Log.UserInfo("The save differs in " + stateDifference + ": loading its facility and launch site states");
                }
                CareerState.ResetFacilitiesOpenState();
                CareerState.Load(saved);
                ConnectionManager.ResetAll();
                ConnectionManager.LoadGroundStations();
            }
        }


        /// <summary>
        /// Where the node with this name differs between the two (a path for the log), or null when it's the same.
        /// A missing node is the same as an empty one.
        /// </summary>
        internal static string FindDifference(ConfigNode saved, ConfigNode current, string nodeName)
        {
            string difference = FindDifference(saved.GetNode(nodeName) ?? new ConfigNode(nodeName), current.GetNode(nodeName) ?? new ConfigNode(nodeName));
            return (difference == null) ? null : nodeName + difference;
        }


        private static string FindDifference(ConfigNode a, ConfigNode b)
        {
            if (a.values.Count != b.values.Count)
            {
                return " (number of values)";
            }
            for (int i = 0; i < a.values.Count; i++)
            {
                if (a.values[i].name != b.values[i].name || Normalize(a.values[i].value) != Normalize(b.values[i].value))
                {
                    return "/" + a.values[i].name;
                }
            }
            if (a.nodes.Count != b.nodes.Count)
            {
                return " (number of nodes)";
            }
            for (int i = 0; i < a.nodes.Count; i++)
            {
                if (a.nodes[i].name != b.nodes[i].name)
                {
                    return "/" + a.nodes[i].name;
                }
                string difference = FindDifference(a.nodes[i], b.nodes[i]);
                if (difference != null)
                {
                    return "/" + a.nodes[i].name + difference;
                }
            }
            return null;
        }


        // what a value looks like after it was written to a file and read again: no comment, no spaces around it
        private static string Normalize(string value)
        {
            if (string.IsNullOrEmpty(value))
            {
                return "";
            }
            int comment = value.IndexOf("//", StringComparison.Ordinal);
            return ((comment >= 0) ? value.Substring(0, comment) : value).Trim();
        }
    }
}
