using KerbalKonstructs.Core;
using System.Collections.Generic;
using System.Linq;

namespace KerbalKonstructs.Modules.Career
{
    /// <summary>
    /// What KK found in the save game but couldn't use: its mod, model, body or group is missing, or it had an error. KK
    /// keeps these entries in the save, so they work again when the mod is back. Here they can be counted and deleted.
    /// </summary>
    internal static class BrokenSaveEntries
    {
        internal class Kind
        {
            internal string title;
            /// <summary>One name per entry</summary>
            internal string[] names;
        }


        internal static List<Kind> GetAll()
        {
            return new List<Kind>
            {
                new Kind { title = "Statics", names = CareerObjects.UnloadableNames.ToArray() },
                new Kind { title = "Groups", names = CareerGroups.UnloadableNames.ToArray() },
                new Kind { title = "Map decals", names = CareerMapDecals.UnloadableNames.ToArray() },
                new Kind { title = "Facility states", names = CareerState.UnmatchedFacilityNames.ToArray() },
                new Kind { title = "Launch site states", names = CareerState.UnmatchedLaunchSiteNames.ToArray() },
            };
        }


        internal static int Count => GetAll().Sum(kind => kind.names.Length);


        /// <summary>
        /// The names of a kind, each once, with its number: "Hangar (3)"
        /// </summary>
        internal static IEnumerable<string> Summary(Kind kind)
        {
            return kind.names.GroupBy(name => name).OrderBy(same => same.Key).Select(same => same.Key + ((same.Count() > 1) ? " (" + same.Count() + ")" : ""));
        }


        /// <summary>
        /// Forgets all of them: the next save of the game doesn't have them any more
        /// </summary>
        internal static void DeleteAll()
        {
            foreach (Kind kind in GetAll())
            {
                if (kind.names.Length > 0)
                {
                    Log.UserInfo("Broken entries deleted from the save game, " + kind.title + " (" + kind.names.Length + "): " + string.Join(", ", Summary(kind)));
                }
            }
            CareerObjects.DeleteUnloadable();
            CareerGroups.DeleteUnloadable();
            CareerMapDecals.DeleteUnloadable();
            CareerState.DeleteUnmatched();
        }
    }
}
