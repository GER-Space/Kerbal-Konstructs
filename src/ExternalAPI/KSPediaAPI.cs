using KerbalKonstructs.UIKit;
using System;
using System.Collections.Generic;

namespace KerbalKonstructs
{
    /// <summary>
    /// Chapters of other mods in KSP's KSPedia, drawn in code (no Unity, no asset bundle): see UIKit.PediaCanvas
    /// </summary>
    public static partial class API
    {
        /// <summary>
        /// Adds a chapter at the end of KSPedia's contents. pages is asked for the pages when KSPedia sets up its
        /// database (each time a scene's KSPedia starts), so the pages can be made from the configs as they are loaded
        /// then; the first page belongs to the chapter itself (its title page). Each page is drawn when it is opened.
        /// Call it when KSP starts (e.g. from a KSPAddon at Startup.Instantly or MainMenu); adding a chapter of the same
        /// title again replaces it. A page's name must be unique among all KSPedia screens.
        /// </summary>
        public static void AddKSPediaChapter(string title, Func<IEnumerable<PediaPage>> pages)
        {
            if (string.IsNullOrEmpty(title) || pages == null)
            {
                Core.Log.UserWarning("API:AddKSPediaChapter: needs a title and the pages");
                return;
            }
            PediaChapters.Add(title, pages);
        }
    }
}
