using KerbalKonstructs.Core;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace KerbalKonstructs.UI2
{
    /// <summary>
    /// Debug tool (Ctrl+L in flight, KK's debug mode only): places save-game content the way mods like Foothold do
    /// through the API. Statics are spawned with the career placement editor (CareerEditor, like API.SpawnObject),
    /// groups and map decals are created or picked as save-game objects (stored in the save game, not in config files)
    /// and edited with the group and terrain editors.
    /// </summary>
    internal static class CareerToolbar
    {
        private static readonly KKWindowFrame frame = new KKWindowFrame(new WindowSpec
        {
            Name = "CareerToolbar",
            Title = "Career Editor (debug)",
            Width = 300f,
            DefaultPosition = new Vector2(0.3f, 0.85f),
        }, CreateContent);

        private const float buttonHeight = 25f;


        private static void CreateContent(List<DialogGUIBase> content)
        {
            content.Add(new DialogGUILabel("Save-game content, as mods place it through the API", KKStyle.whiteLabel));

            DialogGUIButton spawnButton = new DialogGUIButton("Spawn a model", ToggleModelList, 268f, buttonHeight, false);
            spawnButton.tooltipText = "Pick a model: it is spawned at the vessel and placed with the career placement editor (like API.SpawnObject)";
            content.Add(spawnButton);

            DialogGUIButton newGroupButton = new DialogGUIButton("New", delegate { GroupList.SpawnNewGroup(true); }, 60f, buttonHeight, false);
            newGroupButton.tooltipText = "A new save-game group at the vessel, in the group editor";
            DialogGUIButton nearestGroupButton = new DialogGUIButton("Nearest", EditNearestGroup, 80f, buttonHeight, false);
            nearestGroupButton.tooltipText = "Edit the save-game group closest to the vessel";
            content.Add(new DialogGUIHorizontalLayout(false, false, 4f, new RectOffset(), TextAnchor.MiddleLeft,
                new DialogGUILabel("Group:", KKStyle.whiteLabel), new DialogGUIFlexibleSpace(), newGroupButton, nearestGroupButton));

            DialogGUIButton newDecalButton = new DialogGUIButton("New", delegate { MapDecalList.SpawnNewDecal(true); }, 60f, buttonHeight, false);
            newDecalButton.tooltipText = "A new save-game map decal at the closest group, in the terrain editor";
            DialogGUIButton nearestDecalButton = new DialogGUIButton("Nearest", EditNearestDecal, 80f, buttonHeight, false);
            nearestDecalButton.tooltipText = "Edit the save-game map decal closest to the vessel";
            content.Add(new DialogGUIHorizontalLayout(false, false, 4f, new RectOffset(), TextAnchor.MiddleLeft,
                new DialogGUILabel("Map decal:", KKStyle.whiteLabel), new DialogGUIFlexibleSpace(), newDecalButton, nearestDecalButton));
        }


        #region open / close

        internal static bool IsOpen()
        {
            return frame.IsOpen;
        }


        internal static void Open()
        {
            if (frame.IsOpen || FlightGlobals.ActiveVessel == null)
            {
                return;
            }
            // one editor at a time: the full editor (Ctrl+K) shares the model list and the editors
            if (EditorModeSelector.IsOpen())
            {
                EditorModeSelector.Close();
            }
            frame.OnClosed = OnClosed;
            frame.Open();
        }


        internal static void Close()
        {
            frame.Close();
        }


        internal static void Toggle()
        {
            if (frame.IsOpen)
            {
                Close();
            }
            else
            {
                Open();
            }
        }


        // the windows it opened close with it
        private static void OnClosed()
        {
            if (ModelList.IsOpenFor(IsOpen))
            {
                ModelList.Close();
            }
            GroupEditor.instance.Close();
            TerrainEditor.Instance.Close();
        }

        #endregion


        #region actions

        private static void ToggleModelList()
        {
            if (ModelList.IsOpenFor(IsOpen))
            {
                ModelList.Close();
            }
            else
            {
                ModelList.OpenFor(SpawnModel, IsOpen, false);
            }
        }


        /// <summary>
        /// Spawns the model at the vessel into the career placement editor, as API.SpawnObject does (into the save game's
        /// group "SaveGame")
        /// </summary>
        private static void SpawnModel(StaticModel model)
        {
            Vessel vessel = FlightGlobals.ActiveVessel;
            CelestialBody body = KerbalKonstructs.instance.GetCurrentBody();
            if (vessel == null || body == null || model == null)
            {
                return;
            }
            GroupEditor.instance.Close();
            TerrainEditor.Instance.Close();
            CareerEditor.instance.SpawnInstance(model, 3f, body.transform.InverseTransformPoint(vessel.transform.position));
        }


        private static void EditNearestGroup()
        {
            Vessel vessel = FlightGlobals.ActiveVessel;
            if (vessel == null)
            {
                return;
            }
            GroupCenter nearest = StaticDatabase.allGroupCenters
                .Where(g => g.isInSavegame && g.CelestialBody == vessel.mainBody && g.gameObject != null)
                .OrderBy(g => Vector3.Distance(g.gameObject.transform.position, vessel.transform.position))
                .FirstOrDefault();
            if (nearest == null)
            {
                MiscUtils.HUDMessage("No save-game group on " + vessel.mainBody.name, 10, 3);
                return;
            }
            GroupList.EditGroup(nearest);
        }


        private static void EditNearestDecal()
        {
            Vessel vessel = FlightGlobals.ActiveVessel;
            if (vessel == null)
            {
                return;
            }
            MapDecalInstance nearest = DecalsDatabase.allMapDecalInstances
                .Where(d => d.isInSavegame && d.CelestialBody == vessel.mainBody && d.mapDecal != null)
                .OrderBy(d => Vector3.Distance(d.mapDecal.transform.position, vessel.transform.position))
                .FirstOrDefault();
            if (nearest == null)
            {
                MiscUtils.HUDMessage("No save-game map decal on " + vessel.mainBody.name, 10, 3);
                return;
            }
            MapDecalList.EditDecal(nearest);
        }

        #endregion
    }
}
