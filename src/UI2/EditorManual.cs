using KerbalKonstructs.Core;
using System;
using UnityEngine;

namespace KerbalKonstructs.UI2
{
    /// <summary>
    /// A short manual of the KK editor, opened with Ctrl+K in the Space Center scene (the editor itself works in
    /// flight, where Ctrl+K opens it). Foldable sections like the editors; the keys of the VAB / SPH tools are the
    /// ones set in KSP's settings.
    /// </summary>
    internal class EditorManual : KKEditorWindow
    {
        private static EditorManual _instance = null;
        internal static EditorManual instance
        {
            get
            {
                if (_instance == null)
                {
                    _instance = new EditorManual();
                }
                return _instance;
            }
        }

        protected override string WindowName => "EditorManual";
        protected override string WindowTitle => "How to edit with Kerbal Konstructs";
        protected override float WindowWidth => 470f;
        protected override Vector2 DefaultPosition => new Vector2(0.5f, 0.5f);

        // the open sections, kept for the session
        private static bool showStart = true;
        private static bool showBar = false;
        private static bool showStatics = false;
        private static bool showKeys = false;
        private static bool showGroups = false;
        private static bool showTerrain = false;
        private static bool showGrass = false;
        private static bool showSaving = false;


        internal static void Toggle()
        {
            if (instance.IsOpen())
            {
                instance.Close();
            }
            else
            {
                instance.Build();
            }
        }


        protected override void OnUpdate()
        {
            // the manual belongs to the Space Center scene
            if (HighLogic.LoadedScene != GameScenes.SPACECENTER)
            {
                Close();
            }
        }


        private void Text(string text)
        {
            content.Add(new DialogGUILabel(text, KKStyle.whiteLabel, true, false));
        }


        private static string Key(KeyBinding binding)
        {
            return (binding != null && binding.primary != null) ? binding.primary.ToString() : "-";
        }


        protected override void CreateContent()
        {
            content.Add(SectionHeader("Getting started", delegate { return showStart; }, delegate (bool open) { showStart = open; }, delegate { return ""; }));
            if (showStart)
            {
                Text("The editor works in flight. Launch a vessel (or switch to one) near the place you want to build, then press Ctrl+K. Ctrl+K again closes the editor.");
                Text("While you edit, KK locks the vessel's controls; the editor keys move the selection instead. Statics, groups and map decals within " + Math.Round(KerbalKonstructs.localGroupRange / 1000f) + " km of the vessel can be edited.");
                Text("Every static belongs to a group. Near the KSC you can edit the existing groups; elsewhere, start in the Group mode and create a group first.");
            }

            content.Add(SectionHeader("The editor bar", delegate { return showBar; }, delegate (bool open) { showBar = open; }, delegate { return ""; }));
            if (showBar)
            {
                Text("Modes: Instance (single statics), Group (groups of statics) and Terrain (map decals that shape and color the ground). Instance and Terrain need a group nearby.");
                Text("Tools, like in the VAB / SPH: Move [" + Key(GameSettings.Editor_modeOffset) + "] and Rotate [" + Key(GameSettings.Editor_modeRotate) + "] switch the gizmo, Angle snap [" + Key(GameSettings.Editor_toggleAngleSnap) + "] turns the rotate gizmo in 15° steps (5° with " + Key(GameSettings.Editor_fineTweak) + ").");
                Text("Save all writes every change to disk. Export packs all groups and map decals into zip files.");
            }

            content.Add(SectionHeader("Placing and editing statics", delegate { return showStatics; }, delegate (bool open) { showStatics = open; }, delegate { return ""; }));
            if (showStatics)
            {
                Text("Instance mode opens the Instances window: Spawn New picks a model and places it at the center of the group nearest to the vessel. The list shows the statics nearby by group; click one to edit it, or point at a static and press Tab.");
                Text("The instance editor: drag the gizmo, or use the - / + buttons and the number fields. The step row sets how far a button or key moves (in m) or turns (in °). To Terrain puts the static on the ground, To Center moves it to its group center.");
                Text("Copy / Paste carries a position and rotation to another static; the magnet makes a static the snap target, Snap moves the selection to it.");
                Text("The folded sections hold what is used less often: variant and group, facility and launch site, grass, colliders.");
            }

            content.Add(SectionHeader("Keys", delegate { return showKeys; }, delegate (bool open) { showKeys = open; }, delegate { return ""; }));
            if (showKeys)
            {
                Text("W / S: forward / back    A / D: left / right    Page Up / Page Down: up / down");
                Text("Q / E: turn left / right    F: move along the model's or the group's axes");
                Text("Shift: steps ×10    Ctrl: steps ×0.1    (buttons and keys)");
                Text("Ctrl+Z: undo    Ctrl+Y or Ctrl+Shift+Z: redo");
                Text(Key(GameSettings.Editor_modeOffset) + ": move gizmo    " + Key(GameSettings.Editor_modeRotate) + ": rotate gizmo    " + Key(GameSettings.Editor_toggleAngleSnap) + ": angle snap");
                Text("Tab: select the static under the mouse    Ctrl+K: open / close the editor");
                Text("The keys don't act while you type in a text field.");
            }

            content.Add(SectionHeader("Groups", delegate { return showGroups; }, delegate (bool open) { showGroups = open; }, delegate { return ""; }));
            if (showGroups)
            {
                Text("A group is a place on the planet with its statics around it: moving or turning the group moves all of them. Group mode lists the groups nearby and creates new ones at the vessel.");
                Text("The group editor moves the group (north / east or along its axes), sets its altitude and heading, and renames it. \"Statics only\" moves all statics of the group without moving the group center.");
                Text("Keep groups compact (about 1 to 2 km on Kerbin): far from the group center the planet curves away under the statics.");
            }

            content.Add(SectionHeader("Terrain (map decals)", delegate { return showTerrain; }, delegate (bool open) { showTerrain = open; }, delegate { return ""; }));
            if (showTerrain)
            {
                Text("A map decal changes the ground in a circle: a height map shapes it (e.g. flat for a pad or a runway), a color map colors it.");
                Text("Terrain mode lists the decals nearby and creates new ones. Changes show on the terrain after Apply; Save writes the decal's file.");
            }

            content.Add(SectionHeader("Grass and terrain shader", delegate { return showGrass; }, delegate (bool open) { showGrass = open; }, delegate { return ""; }));
            if (showGrass)
            {
                Text("Statics with a ground mesh can blend into the planet's terrain (terrain shader) or draw their own grass (grass shader). The grass editor opens from the instance editor's Appearance section.");
                Text("A blend mask paints layers onto the ground: red the tarmac, green the third, blue the fourth texture. Each layer has a texture, a color (alpha = strength) and a tiling.");
            }

            content.Add(SectionHeader("Saving", delegate { return showSaving; }, delegate (bool open) { showSaving = open; }, delegate { return ""; }));
            if (showSaving)
            {
                Text("The editors show \"unsaved\" while something differs from its file. Save in an editor writes that static, group or decal; Save all in the editor bar writes everything.");
                Text("Unsaved changes stay in the game until KSP is closed. Closing the editor with unsaved changes asks whether to save them.");
                Text("New statics are saved in GameData/" + KerbalKonstructs.newInstancePath + ".");
            }

            Separator();
            content.Add(new DialogGUIHorizontalLayout(
                Label("Ctrl+K opens and closes this manual here."),
                new DialogGUIFlexibleSpace(),
                new DialogGUIButton("Close", Close, 90f, itemHeight, false)));
        }
    }
}
