using System;
using KerbalKonstructs.Core;
using UnityEngine;

namespace KerbalKonstructs
{
    /// <summary>
    /// How the career placement editor places a static spawned with API.SpawnObject(modelName, options), or moves one
    /// with API.EditStatic(uuid, options): which group a new one goes into, and grid and heading steps a mod wants
    /// (for example a hex grid of a base).
    /// </summary>
    public class PlacementOptions
    {
        /// <summary>
        /// The save-game group the static goes into. A missing group is created where the static is spawned; it gets a
        /// number ("Name_0") when a group from config files has the name: see the static's Group. Null: "SaveGame".
        /// </summary>
        public string groupName = null;

        /// <summary>
        /// Spawn the static at the center of its group (when the group exists) instead of at the active vessel.
        /// </summary>
        public bool spawnAtGroupCenter = false;

        /// <summary>
        /// When above 0, the static's heading (relative to its group) only takes multiples of this many degrees:
        /// the heading buttons and the Q / E keys turn by one step, the rotate gizmo and typed headings snap to it.
        /// </summary>
        public float headingStep = 0f;

        /// <summary>
        /// When above 0, the move buttons and the W / A / S / D keys move the static by this many meters, one press
        /// at a time (for example from one grid cell to the next).
        /// </summary>
        public float moveStep = 0f;

        /// <summary>
        /// Snaps a position: called with the static and the position it is moved to, in its group's local frame;
        /// returns where it goes instead (keep y to leave the height to the editor). Null: free placement.
        /// </summary>
        public Func<StaticInstance, Vector3, Vector3> snapPosition = null;

        /// <summary>
        /// Why the static can't be placed where it is now, in a few words for the player (for example "Another building
        /// stands there"), or null when it can. Asked every frame while it is being placed: the editor shows the reason,
        /// marks the static red and doesn't place it ("Place here", API.ConfirmPlacement). Null: only the range counts.
        /// </summary>
        public Func<StaticInstance, string> placementProblem = null;

        /// <summary>
        /// Called when the placement editor closes, with the static and whether it was placed ("Place here",
        /// followed by OnStaticPlaced) or not (closed, or destroyed). A moved static (EditStatic) that wasn't
        /// placed again is back where it was.
        /// </summary>
        public Action<StaticInstance, bool> onClosed = null;
    }
}
