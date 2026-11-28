using HarmonyLib;
using KerbalKonstructs.Core;
using KSP.UI.Screens.Mapview;
using System.Collections.Generic;
using UnityEngine;

namespace KerbalKonstructs.Modules
{
    /// <summary>
    /// Makes KSP's own map icons (vessels, KSC, launch sites, ground stations, ...) follow KK's setting for icons behind
    /// the planet (MapIconDraw.occludedIcons): hidden, half transparent (the stock behavior) or shown.
    /// MapNode.NodeUpdate fades a node towards its private behindBodyOpacity when it is behind a planet; the prefix sets that
    /// value for the current setting. When the icons are hidden, the postfix also stops hidden nodes from reacting to the
    /// mouse, as KSP shows a node fully while it is hovered.
    /// </summary>
    [HarmonyPatch(typeof(MapNode), nameof(MapNode.NodeUpdate))]
    internal static class StockMapNodePatch
    {
        private static readonly AccessTools.FieldRef<MapNode, float> behindBodyOpacity = AccessTools.FieldRefAccess<MapNode, float>("behindBodyOpacity");
        private static readonly AccessTools.FieldRef<MapNode, float> fadeEnd = AccessTools.FieldRefAccess<MapNode, float>("fadeEnd");
        private static readonly AccessTools.FieldRef<MapNode, bool> fading = AccessTools.FieldRefAccess<MapNode, bool>("fading");
        private static readonly AccessTools.FieldRef<MapNode, CanvasGroup> canvasGroup = AccessTools.FieldRefAccess<MapNode, CanvasGroup>("canvasGroup");

        // nodes made non-interactable here, so only those are made interactable again
        private static readonly HashSet<MapNode> disabledNodes = new HashSet<MapNode>();

        /// <summary>
        /// The opacity of icons behind the planet for the current setting
        /// </summary>
        internal static float BehindBodyOpacity
        {
            get
            {
                switch (MapIconDraw.occludedIcons)
                {
                    case MapIconDraw.OccludedIcons.Hide:
                        return 0f;
                    case MapIconDraw.OccludedIcons.Show:
                        return 1f;
                    default:
                        return GameSettings.MAPNODE_BEHINDBODY_OPACITY;
                }
            }
        }

        private static void Prefix(MapNode __instance)
        {
            if (KerbalKonstructs.instance == null)
            {
                return;
            }
            behindBodyOpacity(__instance) = BehindBodyOpacity;
        }

        private static void Postfix(MapNode __instance)
        {
            if (KerbalKonstructs.instance == null)
            {
                return;
            }

            bool hideNode = false;
            if (MapIconDraw.occludedIcons == MapIconDraw.OccludedIcons.Hide && !__instance.Pinned)
            {
                // behind the planet: the node fades (or has faded) towards behindBodyOpacity
                CanvasGroup group = canvasGroup(__instance);
                float opacity = (group != null) ? group.alpha : 1f;
                hideNode = fadeEnd(__instance) == behindBodyOpacity(__instance) && (fading(__instance) || opacity != 1f);
            }

            if (hideNode)
            {
                if (__instance.Hover)
                {
                    __instance.OnPointerExit(null);
                }
                if (__instance.Interactable)
                {
                    __instance.Interactable = false;
                    if (disabledNodes.Count > 64)
                    {
                        // forget nodes that were destroyed meanwhile
                        disabledNodes.RemoveWhere(node => node == null);
                    }
                    disabledNodes.Add(__instance);
                }
            }
            else if (disabledNodes.Count > 0 && disabledNodes.Remove(__instance))
            {
                __instance.Interactable = true;
            }
        }


        private static bool patched = false;

        /// <summary>
        /// Applies the patch once (KK's Awake)
        /// </summary>
        internal static void Apply()
        {
            if (patched)
            {
                return;
            }
            patched = true;
            try
            {
                Harmony harmony = new Harmony("KerbalKonstructs.StockMapNodes");
                harmony.CreateClassProcessor(typeof(StockMapNodePatch)).Patch();
                Log.Normal("Patched the stock map icons for icons behind the planet");
            }
            catch (System.Exception e)
            {
                Log.UserWarning("Could not patch the stock map icons: " + e.Message);
            }
        }
    }
}
