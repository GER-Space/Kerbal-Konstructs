using KerbalKonstructs.Core;
using KerbalKonstructs.UI;
using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

namespace KerbalKonstructs.UI2
{
    /// <summary>
    /// Terrain editor: edits a map decal, which shapes and colors the terrain (was "MapDecalEditor").
    /// UI2 / PopupDialog version; was an IMGUI KKWindow.
    /// Keeps the old API (TerrainEditor.Instance.Open / Close / IsOpen, selectedDecal), so the
    /// windows that use it don't change. The toggles are on/off switches (KKControls.Switch).
    /// </summary>
    public class TerrainEditor
    {

        private static TerrainEditor _instance = null;
        public static TerrainEditor Instance
        {
            get
            {
                if (_instance == null)
                {
                    _instance = new TerrainEditor();

                }
                return _instance;
            }
        }

        #region Variable Declarations
        private CelestialBody body;

        #region Window
        private PopupDialog dialog;
        private MultiOptionDialog optionDialog;
        private List<DialogGUIBase> content;

        private const string windowName = "TerrainEditor";
        private const string windowTitle = "Terrain Editor";
        // the widest row: label + number field + 4 buttons
        private const float windowWidth = 370f;
        private const float windowHeight = 100f;
        private const float itemHeight = 23f;
        private const float smallButton = 30f;
        private const float numberWidth = 75f;
        private static readonly Vector2 defaultPosition = new Vector2(0.75f, 0.5f);
        #endregion

        #region Holders
        // Holders

        internal static MapDecalInstance selectedDecal = null;
        internal static MapDecalInstance selectedDecalPrevious = null;

        internal float increment = 1f;

        /// <summary>the step of the buttons: the increment, ×10 with Shift, ×0.1 with Ctrl</summary>
        private float Step => increment * KKRows.StepMultiplier();

        private static UIStyle undoStyle = null;
        private static UIStyle redoStyle = null;

        // the folded sections, kept for the session; opening one rebuilds the window in the next frame
        private static bool showHeightMap = true;
        private static bool showColorMap = true;
        private static bool showOptions = false;
        private bool reloadPending = false;

        // dots and outline of the terrain the current settings make, before Apply
        private static bool showPreview = true;
        private readonly TerrainPreview preview = new TerrainPreview();

        // undo / redo; the saved state of every decal edited in this session ("unsaved"); the state the terrain
        // shows ("not applied")
        private KKUndoHistory<DecalState> history = null;
        private static readonly KKSavedStates<MapDecalInstance, DecalState> savedStates =
            new KKSavedStates<MapDecalInstance, DecalState>(DecalState.Capture, DecalState.Same, delegate (MapDecalInstance decal) { return decal != null && decal.gameObject != null; });
        private DecalState appliedState;
        private bool hasAppliedState = false;


        private VectorRenderer upVR = new VectorRenderer();
        private VectorRenderer fwdVR = new VectorRenderer();
        private VectorRenderer rightVR = new VectorRenderer();
        private VectorRenderer backVR = new VectorRenderer();
        private VectorRenderer leftVR = new VectorRenderer();

        private VectorRenderer northVR = new VectorRenderer();
        private VectorRenderer eastVR = new VectorRenderer();
        private VectorRenderer southVR = new VectorRenderer();
        private VectorRenderer westVR = new VectorRenderer();


        private static Space referenceSystem = Space.World;

        private static Vector3d position = Vector3d.zero;
        private Vector3d referenceVector = Vector3d.zero;

        private static double altitude = 0;
        private static double latitude, longitude = 0;

        #endregion

        #endregion


        #region Window handling

        /// <summary>
        /// Opens the editor for selectedDecal
        /// </summary>
        public void Open()
        {
            if (dialog != null || selectedDecal == null)
            {
                return;
            }
            Build();
        }


        public void Close()
        {
            if (KerbalKonstructs.camControl.active)
            {
                KerbalKonstructs.camControl.disable();
            }

            CloseVectors();
            EditorGizmo.CloseGizmo();
            preview.Clear();
            DismissDialog();
            selectedDecal = null;
            selectedDecalPrevious = null;
            history = null;
            hasAppliedState = false;
        }


        public bool IsOpen()
        {
            return (dialog != null);
        }


        public void Toggle()
        {
            if (IsOpen())
            {
                Close();
            }
            else
            {
                Open();
            }
        }


        private void Build()
        {
            KKStyle.Init();
            content = new List<DialogGUIBase>();
            CreateContent();

            Rect windowRect = new Rect(WindowManager2.GetPosition(windowName, defaultPosition), new Vector2(windowWidth, windowHeight));
            optionDialog = new MultiOptionDialog(windowName, null, windowTitle, null, windowRect, content.ToArray());
            dialog = PopupDialog.SpawnPopupDialog(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), optionDialog, false, null, false);
            // allow dragging the window up to the screen border
            KKWindowDrag.Attach(dialog);
            dialog.gameObject.GetChild("Title").SetActive(false);
            dialog.dialogToDisplay.OnUpdate += OnUpdate;
            KKStyle.ApplyIconButtons(content);
            KKControls.ApplyControls(content);
            KKStyle.AttachTooltips(content);
        }


        private void DismissDialog()
        {
            if (dialog != null)
            {
                WindowManager2.SavePosition(dialog);
                dialog.Dismiss();
            }
            dialog = null;
            optionDialog = null;
        }


        /// <summary>
        /// Rebuilds the window (when the reference system changes the position rows)
        /// </summary>
        private void Reload()
        {
            if (dialog == null)
            {
                return;
            }
            DismissDialog();
            Build();
        }


        /// <summary>
        /// Every frame: follow a new selection, update the direction vectors
        /// (was DrawEditor / the start of MapDecalEditorWindow)
        /// </summary>
        private void OnUpdate()
        {
            if (selectedDecal == null || selectedDecal.gameObject == null)
            {
                Close();
                return;
            }

            if (selectedDecal != selectedDecalPrevious)
            {
                SetupSelection();
            }
            if (reloadPending)
            {
                reloadPending = false;
                Reload();
                return;
            }

            if (position == Vector3d.zero)
            {
                position = selectedDecal.gameObject.transform.position;
                Planetarium.fetch.CurrentMainBody.GetLatLonAlt(position, out latitude, out longitude, out altitude);
            }
            if (history != null)
            {
                history.Poll();
            }
            CheckKeys();
            UpdateVectors();
            preview.Update(selectedDecal, showPreview);
        }


        private void CheckKeys()
        {
            if (KKEditorWindow.IsTyping() || !(Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.RightControl)))
            {
                return;
            }
            bool shift = Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift);
            if (Input.GetKeyDown(KeyCode.Z))
            {
                if (shift)
                {
                    Redo();
                }
                else
                {
                    Undo();
                }
            }
            else if (Input.GetKeyDown(KeyCode.Y))
            {
                Redo();
            }
        }


        private void SetupSelection()
        {
            UpdateSelection(selectedDecal);
            selectedDecalPrevious = selectedDecal;
            position = selectedDecal.gameObject.transform.position;
            Planetarium.fetch.CurrentMainBody.GetLatLonAlt(position, out latitude, out longitude, out altitude);
            body = selectedDecal.CelestialBody;
            savedStates.Remember(selectedDecal);
            appliedState = DecalState.Capture(selectedDecal);
            hasAppliedState = true;
            MapDecalInstance decal = selectedDecal;
            history = new KKUndoHistory<DecalState>(
                delegate { return DecalState.Capture(decal); },
                delegate (DecalState state) { RestoreState(decal, state); },
                DecalState.Same);
            history.Reset();
            SetupVectors();
            SetupDecalGizmo();
            if (!KerbalKonstructs.camControl.active)
            {
                KerbalKonstructs.camControl.enable(selectedDecal.gameObject);
            }
        }

        #endregion


        #region Content

        private void CreateContent()
        {
            if (undoStyle == null)
            {
                undoStyle = KKStyle.CreateIconButtonStyle("KerbalKonstructs/Assets/instanceUndo");
                redoStyle = KKStyle.CreateIconButtonStyle("KerbalKonstructs/Assets/instanceRedo");
            }

            content.Add(new DialogGUIHorizontalLayout(
                new DialogGUILabel("-KK-", KKStyle.windowTitle),
                new DialogGUIFlexibleSpace(),
                new DialogGUILabel(windowTitle, KKStyle.windowTitle),
                new DialogGUIFlexibleSpace(),
                new DialogGUIButton("X", delegate { Close(); }, 21f, 21.0f, true, KKStyle.DeadButtonRed)
                ));

            // name, state, undo and redo
            DialogGUIButton undoButton = IconOrTextButton(undoStyle, "Undo", "Undo the last change (Ctrl+Z); press Apply to change the terrain", Undo);
            DialogGUIButton redoButton = IconOrTextButton(redoStyle, "Redo", "Redo (Ctrl+Y)", Redo);
            KKControls.DimWhen(undoButton, delegate { return history == null || !history.CanUndo; });
            KKControls.DimWhen(redoButton, delegate { return history == null || !history.CanRedo; });
            content.Add(new DialogGUIHorizontalLayout(false, false, 4f, new RectOffset(), TextAnchor.MiddleLeft,
                new DialogGUILabel("Name:", KKStyle.whiteLabel),
                KKRows.TextField(delegate { return selectedDecal.Name; }, delegate (string s) { selectedDecal.Name = s; }, 60, 170f),
                new DialogGUIFlexibleSpace(),
                undoButton, redoButton
                ));
            content.Add(new DialogGUIHorizontalLayout(
                new DialogGUIFlexibleSpace(),
                new DialogGUILabel(StateText, KKStyle.goldLabel)
                ));

            // step and reference
            content.Add(KKRows.StepSizeRow(delegate { return increment; }, delegate (float value) { increment = value; }, 0.1f, 1f, 10f, 100f, 250f));
            DialogGUIButton referenceSwitch = KKControls.Switch(delegate { return referenceSystem == Space.Self; }, SetModelReference);
            referenceSwitch.tooltipText = "Off: move along north / east (world). On: move along the decal's own axes (model).";
            content.Add(new DialogGUIHorizontalLayout(
                new DialogGUILabel(delegate { return "Reference: " + ((referenceSystem == Space.Self) ? "decal axes" : "north / east"); }, KKStyle.whiteLabel),
                new DialogGUIFlexibleSpace(),
                referenceSwitch
                ));

            Separator();

            // position
            if (referenceSystem == Space.Self)
            {
                content.Add(KKRows.StepMoveRow("Back / Fwd (m):", delegate { SetTransform(Vector3.back * Step); }, delegate { SetTransform(Vector3.forward * Step); }, "Move back / forward"));
                content.Add(KKRows.StepMoveRow("Left / Right (m):", delegate { SetTransform(Vector3.left * Step); }, delegate { SetTransform(Vector3.right * Step); }, "Move left / right"));
            }
            else
            {
                content.Add(KKRows.StepMoveRow("West / East (m):", delegate { Setlatlng(0d, -Step); }, delegate { Setlatlng(0d, Step); }, "Move west / east"));
                content.Add(KKRows.StepMoveRow("South / North (m):", delegate { Setlatlng(-Step, 0d); }, delegate { Setlatlng(Step, 0d); }, "Move south / north"));
            }
            content.Add(new DialogGUIHorizontalLayout(
                new DialogGUILabel("Lat (°)", KKStyle.whiteLabel),
                KKRows.TextField(delegate { return latitude.ToString("#0.0000000"); }, SetLatitude, 12, 105f),
                new DialogGUIFlexibleSpace(),
                new DialogGUILabel("Lon (°)", KKStyle.whiteLabel),
                KKRows.TextField(delegate { return longitude.ToString("#0.0000000"); }, SetLongitude, 12, 105f)
                ));

            // altitude
            DialogGUIButton snapButton = new DialogGUIButton("To Terrain", SnapToSurface, 80f, itemHeight, false);
            snapButton.tooltipText = "Put the decal 1 m above the terrain at its position";
            DialogGUIButton centerButton = new DialogGUIButton("To Center", MoveToGroupCenter, 80f, itemHeight, false);
            centerButton.tooltipText = "Move the decal to its group center, 1 m above the terrain";
            content.Add(new DialogGUIHorizontalLayout(false, false, 4f, new RectOffset(), TextAnchor.MiddleLeft,
                new DialogGUILabel("Absolute altitude:", KKStyle.whiteLabel),
                SwitchFor(delegate { return selectedDecal.UseAbsolut; }, delegate (bool value) { selectedDecal.UseAbsolut = value; }),
                new DialogGUIFlexibleSpace(),
                centerButton, snapButton
                ));
            content.Add(KKRows.StepRow("Altitude (m):",
                delegate { return selectedDecal.AbsolutOffset.ToString(CultureInfo.InvariantCulture); },
                delegate (string s) { float value; if (MiscUtils.TryParseFloat(s, out value)) { selectedDecal.AbsolutOffset = value; } },
                delegate { SetTransform(Vector3.down * Step); },
                delegate { SetTransform(Vector3.up * Step); },
                "Lower / raise the decal"));

            // heading, size
            content.Add(KKRows.StepRow("Heading (°):",
                delegate { return selectedDecal.Angle.ToString(CultureInfo.InvariantCulture); },
                delegate (string s) { float value; if (MiscUtils.TryParseFloat(s, out value) && value != selectedDecal.Angle) { SetRotation(value - selectedDecal.Angle); } },
                delegate { SetRotation(-Step); },
                delegate { SetRotation(Step); },
                "Turn the decal"));
            content.Add(KKRows.StepRow("Radius (m):",
                delegate { return selectedDecal.Radius.ToString(CultureInfo.InvariantCulture); },
                delegate (string s) { double value; if (TryParseDouble(s, out value)) { selectedDecal.Radius = Math.Max(1, value); } },
                delegate { selectedDecal.Radius = Math.Max(1, selectedDecal.Radius - Step); },
                delegate { selectedDecal.Radius += Step; },
                "Make the decal smaller / larger"));

            // the maps
            Separator();
            content.Add(KKRows.SectionHeader("Height map", delegate { return showHeightMap; }, delegate { showHeightMap = !showHeightMap; reloadPending = true; },
                delegate { return selectedDecal.HeightMapName; }));
            if (showHeightMap)
            {
                DialogGUIButton heightMapButton = new DialogGUIButton(delegate { return selectedDecal.HeightMapName; }, delegate { MapSelector.Toggle(MapSelector.MapType.Height); }, 185f, itemHeight, false);
                heightMapButton.tooltipText = "Choose the height map";
                content.Add(new DialogGUIHorizontalLayout(new DialogGUILabel("Map:", KKStyle.whiteLabel), new DialogGUIFlexibleSpace(), heightMapButton));
                content.Add(KKRows.StepRow("Deformity (m):",
                    delegate { return selectedDecal.HeightMapDeformity.ToString(CultureInfo.InvariantCulture); },
                    delegate (string s) { double value; if (TryParseDouble(s, out value)) { selectedDecal.HeightMapDeformity = value; } },
                    delegate { selectedDecal.HeightMapDeformity -= Step; },
                    delegate { selectedDecal.HeightMapDeformity += Step; },
                    "How high white is above black"));
                content.Add(KKRows.StepRow("Smoothing:",
                    delegate { return selectedDecal.SmoothHeight.ToString(CultureInfo.InvariantCulture); },
                    delegate (string s) { float value; if (MiscUtils.TryParseFloat(s, out value)) { selectedDecal.SmoothHeight = Math.Max(0, value); } },
                    delegate { selectedDecal.SmoothHeight = Math.Max(0, selectedDecal.SmoothHeight - Step); },
                    delegate { selectedDecal.SmoothHeight += Step; },
                    "Blend the height into the terrain at the edge"));
            }

            content.Add(KKRows.SectionHeader("Color map", delegate { return showColorMap; }, delegate { showColorMap = !showColorMap; reloadPending = true; },
                delegate { return selectedDecal.ColorMapName; }));
            if (showColorMap)
            {
                DialogGUIButton colorMapButton = new DialogGUIButton(delegate { return selectedDecal.ColorMapName; }, delegate { MapSelector.Toggle(MapSelector.MapType.Color); }, 185f, itemHeight, false);
                colorMapButton.tooltipText = "Choose the color map";
                content.Add(new DialogGUIHorizontalLayout(new DialogGUILabel("Map:", KKStyle.whiteLabel), new DialogGUIFlexibleSpace(), colorMapButton));
                content.Add(KKRows.StepRow("Smoothing:",
                    delegate { return selectedDecal.SmoothColor.ToString(CultureInfo.InvariantCulture); },
                    delegate (string s) { float value; if (MiscUtils.TryParseFloat(s, out value)) { selectedDecal.SmoothColor = Math.Max(0, value); } },
                    delegate { selectedDecal.SmoothColor = Math.Max(0, selectedDecal.SmoothColor - Step); },
                    delegate { selectedDecal.SmoothColor += Step; },
                    "Blend the color into the terrain at the edge"));
            }

            content.Add(KKRows.SectionHeader("Options", delegate { return showOptions; }, delegate { showOptions = !showOptions; reloadPending = true; },
                delegate { return selectedDecal.Group + ", order " + selectedDecal.Order; }));
            if (showOptions)
            {
                content.Add(KKRows.StepRow("Placement order:",
                    delegate { return selectedDecal.Order.ToString(); },
                    delegate (string s) { int value; if (int.TryParse(s, out value)) { selectedDecal.Order = Math.Max(100000, value); } },
                    delegate { selectedDecal.Order = Math.Max(100000, selectedDecal.Order - 1); },
                    delegate { selectedDecal.Order += 1; },
                    "Decals with a higher order are placed later (on top)"));
                content.Add(SwitchRow("Remove trees and rocks:", delegate { return selectedDecal.RemoveScatter; }, delegate (bool value) { selectedDecal.RemoveScatter = value; }));
                content.Add(SwitchRow("Alpha height smoothing:", delegate { return selectedDecal.UseAlphaHeightSmoothing; }, delegate (bool value) { selectedDecal.UseAlphaHeightSmoothing = value; }));
                content.Add(SwitchRow("Cull black:", delegate { return selectedDecal.CullBlack; }, delegate (bool value) { selectedDecal.CullBlack = value; }));
                DialogGUIButton groupButton = new DialogGUIButton(delegate { return selectedDecal.Group; }, SelectGroup, delegate { return !GroupSelectorUI.instance.IsOpen(); }, 185f, itemHeight, false);
                groupButton.tooltipText = "Choose the group of this map decal";
                content.Add(new DialogGUIHorizontalLayout(new DialogGUILabel("Group:", KKStyle.whiteLabel), new DialogGUIFlexibleSpace(), groupButton));
            }

            // apply, save; deleting asks first and sits apart
            Separator();
            DialogGUIBase previewRow = SwitchRow("Preview before Apply:", delegate { return showPreview; }, delegate (bool value) { showPreview = value; });
            content.Add(previewRow);
            DialogGUIButton applyButton = new DialogGUIButton("Apply", Apply, 90f, itemHeight, false);
            applyButton.tooltipText = "Change the terrain with the current settings (not saved to disk)";
            DialogGUIButton saveButton = new DialogGUIButton("Save", Save, 90f, itemHeight, false);
            saveButton.tooltipText = "Apply the changes and save the map decal's config file";
            DialogGUIButton closeButton = new DialogGUIButton("Close", Deselect, 90f, itemHeight, false);
            closeButton.tooltipText = "Close the editor; changes that were not saved are not written to disk";
            content.Add(new DialogGUIHorizontalLayout(applyButton, saveButton, new DialogGUIFlexibleSpace(), closeButton));
            content.Add(new DialogGUISpace(10f));
            DialogGUIButton deleteButton = new DialogGUIButton("Delete", ConfirmDelete, 90f, itemHeight, false);
            deleteButton.tooltipText = "Delete this map decal (asks first)";
            content.Add(new DialogGUIHorizontalLayout(new DialogGUIFlexibleSpace(), deleteButton));
        }


        private static DialogGUIButton IconOrTextButton(UIStyle style, string text, string tooltip, Callback action)
        {
            DialogGUIButton button = (style != null) ? KKStyle.IconButton(style, action, 32f, 32f) : new DialogGUIButton(text, action, 50f, itemHeight, false);
            button.tooltipText = tooltip;
            return button;
        }


        /// <summary>
        /// "not applied" when the terrain doesn't show the settings yet, "unsaved" when they differ from the file
        /// </summary>
        private string StateText()
        {
            if (selectedDecal == null)
            {
                return "";
            }
            bool notApplied = hasAppliedState && !DecalState.SameShape(DecalState.Capture(selectedDecal), appliedState);
            bool unsaved = savedStates.IsDirty(selectedDecal);
            if (notApplied && unsaved)
            {
                return "not applied, unsaved";
            }
            return notApplied ? "not applied (press Apply)" : (unsaved ? "unsaved" : "");
        }


        private void ConfirmDelete()
        {
            if (selectedDecal == null)
            {
                return;
            }
            PopupDialog.SpawnPopupDialog(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new MultiOptionDialog("KKConfirmDeleteDecal", "Delete the map decal " + selectedDecal.Name + "?",
                    "Delete map decal", HighLogic.UISkin,
                    new DialogGUIButton("Delete", DeleteInstance, true),
                    new DialogGUIButton("Cancel", delegate { }, true)),
                false, HighLogic.UISkin);
        }


        private void Separator()
        {
            content.Add(new DialogGUISpace(4f));
        }


        private DialogGUIBase TextField(Func<string> getValue, Action<string> setValue, int maxLength, float width)
        {
            DialogGUITextInput input = new DialogGUITextInput(getValue(), false, maxLength, delegate (string s) { setValue(s); return s; }, getValue, TMPro.TMP_InputField.ContentType.Standard, itemHeight);
            return new DialogGUIHorizontalLayout(width, itemHeight, 0f, new RectOffset(), TextAnchor.MiddleLeft, input);
        }








        private DialogGUIButton SwitchFor(Func<bool> getValue, Action<bool> setValue)
        {
            return KKControls.Switch(getValue, setValue);
        }


        private DialogGUIBase SwitchRow(string label, Func<bool> getValue, Action<bool> setValue)
        {
            return new DialogGUIHorizontalLayout(
                new DialogGUILabel(label, KKStyle.whiteLabel),
                new DialogGUIFlexibleSpace(),
                SwitchFor(getValue, setValue)
                );
        }


        private static bool TryParseDouble(string text, out double value)
        {
            value = 0;
            if (string.IsNullOrEmpty(text))
            {
                return false;
            }
            if (!double.TryParse(text.Trim().Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out value)
                || double.IsNaN(value) || double.IsInfinity(value))
            {
                value = 0;
                return false;
            }
            return true;
        }

        #endregion


        #region Actions

        private void SetModelReference(bool useModel)
        {
            referenceSystem = useModel ? Space.Self : Space.World;
            UpdateVectors();
            // the position rows differ between the two reference systems
            Reload();
        }


        private void SetLatitude(string text)
        {
            double lat;
            if (!TryParseDouble(text, out lat) || lat == Math.Round(latitude, 7))
            {
                return;
            }
            latitude = Math.Round(lat, 7);
            MoveToLatLon();
        }


        private void SetLongitude(string text)
        {
            double lon;
            if (!TryParseDouble(text, out lon) || lon == Math.Round(longitude, 7))
            {
                return;
            }
            longitude = Math.Round(lon, 7);
            MoveToLatLon();
        }


        private void MoveToLatLon()
        {
            body = selectedDecal.CelestialBody;
            Vector3d newpos = body.GetWorldSurfacePosition(latitude, longitude, altitude);
            selectedDecal.mapDecal.transform.position = newpos;
            referenceVector = body.GetRelSurfaceNVector(latitude, longitude).normalized * body.Radius;
            UpdateMoveGizmo();
        }


        private void SnapToSurface()
        {
            altitude = (selectedDecal.CelestialBody.pqsController.GetSurfaceHeight(selectedDecal.CelestialBody.GetRelSurfaceNVector(latitude, longitude)) - selectedDecal.CelestialBody.Radius + 1);
            selectedDecal.mapDecal.transform.position = selectedDecal.CelestialBody.GetWorldSurfacePosition(latitude, longitude, altitude);
            selectedDecal.AbsolutOffset = (float)altitude;
        }


        /// <summary>
        /// Moves the decal to the position of its group center (without a group: the closest local one), 1 m above the
        /// terrain like Snap Surface
        /// </summary>
        private void MoveToGroupCenter()
        {
            CelestialBody decalBody = selectedDecal.CelestialBody;
            GroupCenter center = null;
            foreach (GroupCenter group in StaticDatabase.GetGroupsForPlanet(decalBody.name) ?? new GroupCenter[0])
            {
                if (group.Group == selectedDecal.Group)
                {
                    center = group;
                    break;
                }
            }
            if (center == null)
            {
                StaticsEditorGUI.ResetLocalGroupList();
                center = StaticsEditorGUI.GetCloesedCenter(selectedDecal.mapDecal.transform.position);
            }
            if (center == null || center.gameObject == null)
            {
                MiscUtils.HUDMessage("No group center found", 10, 2);
                return;
            }
            decalBody.GetLatLonAlt(center.gameObject.transform.position, out double lat, out double lon, out double _);
            latitude = lat;
            longitude = lon;
            SnapToSurface();
            MoveToLatLon();
            MiscUtils.HUDMessage("Moved to the center of " + center.Group + "; press Apply to change the terrain", 10, 2);
        }


        private void SelectGroup()
        {
            GroupSelectorUI.instance.Close();
            GroupSelectorUI.showOnlyLocal = true;
            GroupSelectorUI.titleText = "Select a new Group";
            if (selectedDecal.isInSavegame)
            {
                GroupSelectorUI.filter = group => group.CanHoldSavegameObjects;
            }
            GroupSelectorUI.callBack = SetGroup;
            GroupSelectorUI.instance.Open();
        }


        private void SetGroup(GroupCenter newGroup)
        {
            if (newGroup == null || selectedDecal == null)
            {
                return;
            }
            if (selectedDecal.isInSavegame && !newGroup.MoveToSavegame())
            {
                MiscUtils.HUDMessage("A map decal of the save game can't go into " + newGroup.Group + ": that group is stored in config files", 10, 3);
                return;
            }
            selectedDecal.Group = newGroup.Group;
        }


        private void Apply()
        {
            ApplySettings();
            appliedState = DecalState.Capture(selectedDecal);
            hasAppliedState = true;
            MiscUtils.HUDMessage("Applied the changes to the terrain.", 10, 2);
        }


        private void Save()
        {
            SaveSettings();
            appliedState = DecalState.Capture(selectedDecal);
            hasAppliedState = true;
            savedStates.MarkSaved(selectedDecal);
            MiscUtils.HUDMessage("Saved " + selectedDecal.configPath, 10, 2);
        }


        private void Deselect()
        {
            if (savedStates.IsDirty(selectedDecal))
            {
                MiscUtils.HUDMessage("The map decal has unsaved changes (Save all in the editor bar saves them)", 10, 2);
            }
            Close();
        }

        #endregion


        #region Utility Functions

        /// <summary>
        /// Deletes an selected MapDecalInstance
        /// </summary>
        internal void DeleteInstance()
        {
            if (selectedDecalPrevious == selectedDecal)
                selectedDecalPrevious = null;

            MapDecalUtils.DeleteDecal(selectedDecal);

            this.Close();
        }



        /// <summary>
        /// the starting position of direction vectors (a bit right and up from the Objects position)
        /// </summary>
        private Vector3 VectorDrawPosition
        {
            get
            {
                return (selectedDecal.gameObject.transform.position + 1 * selectedDecal.gameObject.transform.up + selectedDecal.gameObject.transform.right);
            }
        }


        /// <summary>
        /// returns the heading the selected object
        /// </summary>
        /// <returns></returns>
        public float Heading
        {
            get
            {
                Vector3 myForward = Vector3.ProjectOnPlane(selectedDecal.gameObject.transform.forward, UpVector);
                float myHeading;

                if (Vector3.Dot(myForward, EastVector) > 0)
                {
                    myHeading = Vector3.Angle(myForward, NorthVector);
                }
                else
                {
                    myHeading = 360 - Vector3.Angle(myForward, NorthVector);
                }
                return myHeading;
            }
        }

        /// <summary>
        /// gives a vector to the east
        /// </summary>
        private Vector3 EastVector
        {
            get
            {
                return Vector3.Cross(UpVector, NorthVector).normalized;
            }
        }

        /// <summary>
        /// vector to north
        /// </summary>
        private Vector3 NorthVector
        {
            get
            {
                body = FlightGlobals.ActiveVessel.mainBody;
                return Vector3.ProjectOnPlane(body.transform.up, UpVector).normalized;
            }
        }

        private Vector3 UpVector
        {
            get
            {
                body = FlightGlobals.ActiveVessel.mainBody;
                return (Vector3)body.GetSurfaceNVector(latitude, longitude).normalized;
            }
        }

        /// <summary>
        /// Sets the vectors active and updates thier position and directions
        /// </summary>
        private void UpdateVectors()
        {
            if (selectedDecal == null)
            {
                return;
            }

            if (referenceSystem == Space.Self)
            {
                fwdVR.SetShow(true);
                upVR.SetShow(true);
                rightVR.SetShow(true);
                backVR.SetShow(true);
                leftVR.SetShow(true);

                northVR.SetShow(false);
                eastVR.SetShow(false);
                southVR.SetShow(false);
                westVR.SetShow(false);

                fwdVR.Vector = selectedDecal.gameObject.transform.forward;
                fwdVR.Start = VectorDrawPosition;
                fwdVR.Scale = Math.Max(1, selectedDecal.Radius);
                fwdVR.Draw();

                backVR.Vector = -selectedDecal.gameObject.transform.forward;
                backVR.Start = VectorDrawPosition;
                backVR.Scale = Math.Max(1, selectedDecal.Radius);
                backVR.Draw();

                upVR.Vector = selectedDecal.gameObject.transform.up;
                upVR.Start = VectorDrawPosition;
                upVR.Scale = Math.Min(30d, Math.Max(1, selectedDecal.Radius));
                upVR.Draw();

                rightVR.Vector = selectedDecal.gameObject.transform.right;
                rightVR.Start = VectorDrawPosition;
                rightVR.Scale = Math.Max(1, selectedDecal.Radius);
                rightVR.Draw();

                leftVR.Vector = -selectedDecal.gameObject.transform.right;
                leftVR.Start = VectorDrawPosition;
                leftVR.Scale = Math.Max(1, selectedDecal.Radius);
                leftVR.Draw();
            }
            if (referenceSystem == Space.World)
            {
                northVR.SetShow(true);
                eastVR.SetShow(true);
                southVR.SetShow(true);
                westVR.SetShow(true);

                fwdVR.SetShow(false);
                upVR.SetShow(false);
                rightVR.SetShow(false);
                backVR.SetShow(false);
                leftVR.SetShow(false);

                northVR.Vector = NorthVector;
                northVR.Start = VectorDrawPosition;
                northVR.Scale = Math.Max(1, selectedDecal.Radius);
                northVR.Draw();

                southVR.Vector = -NorthVector;
                southVR.Start = VectorDrawPosition;
                southVR.Scale = Math.Max(1, selectedDecal.Radius);
                southVR.Draw();

                eastVR.Vector = EastVector;
                eastVR.Start = VectorDrawPosition;
                eastVR.Scale = Math.Max(1, selectedDecal.Radius);
                eastVR.Draw();

                westVR.Vector = -EastVector;
                westVR.Start = VectorDrawPosition;
                westVR.Scale = Math.Max(1, selectedDecal.Radius);
                westVR.Draw();
            }
        }

        /// <summary>
        /// creates the Vectors for later display
        /// </summary>
        private void SetupVectors()
        {
            // draw vectors
            fwdVR.Color = new Color(0, 0, 1);
            fwdVR.Vector = selectedDecal.gameObject.transform.forward;
            fwdVR.Scale = Math.Max(1, selectedDecal.Radius);
            fwdVR.Start = VectorDrawPosition;
            fwdVR.SetLabel("forward");
            fwdVR.Width = 0.01d;
            fwdVR.SetLayer(5);

            backVR.Color = new Color(0.972f, 1, 0.627f);
            backVR.Vector = -selectedDecal.gameObject.transform.forward;
            backVR.Scale = Math.Max(1, selectedDecal.Radius);
            backVR.Start = VectorDrawPosition;
            backVR.Width = 0.01d;
            backVR.SetLayer(5);

            upVR.Color = new Color(0, 1, 0);
            upVR.Vector = selectedDecal.gameObject.transform.up;
            upVR.Scale = 30d;
            upVR.Start = VectorDrawPosition;
            upVR.SetLabel("up");
            upVR.Width = 0.01d;

            rightVR.Color = new Color(1, 0, 0);
            rightVR.Vector = selectedDecal.gameObject.transform.right;
            rightVR.Scale = Math.Max(1, selectedDecal.Radius);
            rightVR.Start = VectorDrawPosition;
            rightVR.SetLabel("right");
            rightVR.Width = 0.01d;

            leftVR.Color = new Color(0.972f, 1, 0.627f);
            leftVR.Vector = -selectedDecal.gameObject.transform.right;
            leftVR.Scale = Math.Max(1, selectedDecal.Radius);
            leftVR.Start = VectorDrawPosition;
            leftVR.Width = 0.01d;

            northVR.Color = new Color(0.9f, 0.3f, 0.3f);
            northVR.Vector = NorthVector;
            northVR.Scale = Math.Max(1, selectedDecal.Radius);
            northVR.Start = VectorDrawPosition;
            northVR.SetLabel("north");
            northVR.Width = 0.01d;

            southVR.Color = new Color(0.972f, 1, 0.627f);
            southVR.Vector = -NorthVector;
            southVR.Scale = Math.Max(1, selectedDecal.Radius);
            southVR.Start = VectorDrawPosition;
            southVR.Width = 0.01d;

            eastVR.Color = new Color(0.3f, 0.3f, 0.9f);
            eastVR.Vector = EastVector;
            eastVR.Scale = Math.Max(1, selectedDecal.Radius);
            eastVR.Start = VectorDrawPosition;
            eastVR.SetLabel("east");
            eastVR.Width = 0.01d;

            westVR.Color = new Color(0.972f, 1, 0.627f);
            westVR.Vector = -EastVector;
            westVR.Scale = Math.Max(1, selectedDecal.Radius);
            westVR.Start = VectorDrawPosition;
            westVR.Width = 0.01d;

        }

        /// <summary>
        /// stops the drawing of the vectors
        /// </summary>
        private void CloseVectors()
        {
            northVR.SetShow(false);
            eastVR.SetShow(false);
            fwdVR.SetShow(false);
            upVR.SetShow(false);
            rightVR.SetShow(false);

            backVR.SetShow(false);
            leftVR.SetShow(false);
            westVR.SetShow(false);
            southVR.SetShow(false);

        }

        /// <summary>
        /// sets the latitude and lognitude from the deltas of north and east and creates a new reference vector
        /// </summary>
        /// <param name="north"></param>
        /// <param name="east"></param>
        internal void Setlatlng(double north, double east)
        {
            body = selectedDecal.CelestialBody;
            double latOffset = north / (body.Radius * KKMath.deg2rad);
            latitude += latOffset;
            double lonOffset = east / (body.Radius * KKMath.deg2rad);
            longitude += lonOffset * Math.Cos(Mathf.Deg2Rad * latitude);

            Vector3d newpos = body.GetWorldSurfacePosition(latitude, longitude, altitude);
            selectedDecal.mapDecal.transform.position = newpos;

            referenceVector = body.GetRelSurfaceNVector(latitude, longitude).normalized * body.Radius;

            UpdateMoveGizmo();
        }


        /// <summary>
        /// changes the rotation by a defined amount
        /// </summary>
        /// <param name="increment"></param>
        internal void SetRotation(double increment)
        {
            //selectedDecal.mapDecal.transform.Rotate(Vector3.up, (float)increment);
            selectedDecal.Angle += (float)increment;
            selectedDecal.Angle = (selectedDecal.Angle + 360) % 360;

        }


        /// <summary>
        /// Updates the StaticObject position with a new transform
        /// </summary>
        /// <param name="direction"></param>
        internal void SetTransform(Vector3 direction)
        {
            direction = selectedDecal.gameObject.transform.TransformVector(direction);
            double northInc = Vector3d.Dot(NorthVector, direction);
            double eastInc = Vector3d.Dot(EastVector, direction);
            double upInc = Vector3d.Dot(UpVector, direction);

            altitude += upInc;
            selectedDecal.AbsolutOffset += (float)upInc;
            Setlatlng(northInc, eastInc);
        }

        internal void OnMoveCallBack(Vector3 vector)
        {
            // Log.Normal("OnMove: " + vector.ToString());
            //moveGizmo.transform.position += 3* vector;

            selectedDecal.gameObject.transform.position = EditorGizmo.moveGizmo.transform.position;
            position = EditorGizmo.moveGizmo.transform.position;
            FlightGlobals.currentMainBody.GetLatLonAlt(position, out latitude, out longitude, out altitude);

            //selectedDecal.Latitude = KKMath.GetLatitudeInDeg(selectedDecal.gameObject.transform.localPosition);
            //selectedDecal.Longitude = KKMath.GetLongitudeInDeg(selectedDecal.gameObject.transform.localPosition);
            //latitude = selectedDecal.Latitude;
            //longitude = selectedDecal.Longitude;

            //float oldY = selectedInstance.gameObject.transform.localPosition.y;

            //selectedInstance.gameObject.transform.position += (vector * Time.deltaTime);

            //Vector3 newPos = selectedInstance.gameObject.transform.localPosition;
            //selectedInstance.gameObject.transform.localPosition = new Vector3(newPos.x, oldY, newPos.z);

            //moveGizmo.transform.position = selectedInstance.gameObject.transform.position;

        }

        internal void WhenMovedCallBack(Vector3 vector)
        {
            //Log.Normal("WhenMoved: " + vector.ToString());
            //            selectedDecal.Latitude = KKMath.GetLatitudeInDeg(selectedDecal.gameObject.transform.localPosition);
            //            selectedDecal.Longitude = KKMath.GetLongitudeInDeg(selectedDecal.gameObject.transform.localPosition);
            position = EditorGizmo.moveGizmo.transform.position;
            FlightGlobals.currentMainBody.GetLatLonAlt(position, out latitude, out longitude, out altitude);
            //      latitude = selectedDecal.Latitude;
            //      longitude = selectedDecal.Longitude;

            double upInc = Vector3d.Dot(UpVector, vector);
            selectedDecal.AbsolutOffset += (float)upInc;

        }

        /// <summary>
        /// Move or rotate (the tool of the editor bar): a decal turns around its up axis only (its heading)
        /// </summary>
        private void SetupDecalGizmo()
        {
            EditorGizmo.SetupGizmo(selectedDecal.gameObject, Quaternion.identity, OnMoveCallBack, WhenMovedCallBack, OnRotateCallBack, OnRotatedCallBack, true,
                delegate { if (IsOpen() && selectedDecal != null) { UpdateMoveGizmo(); } });
        }


        // the heading when the rotate gizmo's drag started
        private bool rotating = false;
        private float rotateStartAngle = 0f;


        internal void OnRotateCallBack(Quaternion rotation)
        {
            if (!rotating)
            {
                rotating = true;
                rotateStartAngle = selectedDecal.Angle;
            }
            float delta = EditorGizmo.AngleAround(rotation, selectedDecal.gameObject.transform.up);
            selectedDecal.Angle = (rotateStartAngle + delta + 720f) % 360f;
        }


        internal void OnRotatedCallBack(Quaternion rotation)
        {
            OnRotateCallBack(rotation);
            rotating = false;
            MiscUtils.HUDMessage("Press Apply to turn the decal on the terrain", 3, 2);
        }


        internal void UpdateMoveGizmo()
        {
            EditorGizmo.CloseGizmo();
            SetupDecalGizmo();
        }


        /// <summary>
        /// Saves the current instance settings to the object.
        /// </summary>
        internal void SaveSettings()
        {
            ApplySettings();
            ConfigParser.SaveMapDecalInstance(selectedDecal);
        }


        /// <summary>
        /// Applies the current settings to the decal and the terrain, without saving them.
        /// </summary>
        internal void ApplySettings()
        {
            // replace at some day the latitude and longitude with 
            selectedDecal.Latitude = latitude;
            selectedDecal.Longitude = longitude;

            selectedDecal.Update();
        }

        /// <summary>
        /// Updates the Window Strings to the new settings
        /// </summary>
        /// <param name="instance"></param>
        public static void UpdateSelection(MapDecalInstance instance)
        {
            selectedDecal = instance;
        }

        #endregion
    

        #region Undo / redo, unsaved changes

        /// <summary>
        /// The settings of a map decal that the editor changes
        /// </summary>
        private class DecalState
        {
            internal string name, group, heightMap, colorMap;
            internal double latitude, longitude, altitude, radius, deformity;
            internal float absolutOffset, angle, smoothHeight, smoothColor;
            internal int order;
            internal bool useAbsolut, removeScatter, alphaSmoothing, cullBlack;

            internal static DecalState Capture(MapDecalInstance decal)
            {
                double lat = decal.Latitude, lon = decal.Longitude, alt = decal.AbsolutOffset;
                if (decal.mapDecal != null)
                {
                    decal.CelestialBody.GetLatLonAlt(decal.mapDecal.transform.position, out lat, out lon, out alt);
                }
                return new DecalState
                {
                    name = decal.Name,
                    group = decal.Group,
                    heightMap = decal.HeightMapName,
                    colorMap = decal.ColorMapName,
                    latitude = lat,
                    longitude = lon,
                    altitude = alt,
                    radius = decal.Radius,
                    deformity = decal.HeightMapDeformity,
                    absolutOffset = decal.AbsolutOffset,
                    angle = decal.Angle,
                    smoothHeight = decal.SmoothHeight,
                    smoothColor = decal.SmoothColor,
                    order = decal.Order,
                    useAbsolut = decal.UseAbsolut,
                    removeScatter = decal.RemoveScatter,
                    alphaSmoothing = decal.UseAlphaHeightSmoothing,
                    cullBlack = decal.CullBlack
                };
            }

            internal static bool Same(DecalState a, DecalState b)
            {
                return SameShape(a, b) && a.name == b.name && a.group == b.group;
            }

            /// <summary>
            /// The same terrain: everything but the name and the group
            /// </summary>
            internal static bool SameShape(DecalState a, DecalState b)
            {
                return a.heightMap == b.heightMap && a.colorMap == b.colorMap
                    && Math.Abs(a.latitude - b.latitude) < 1e-8 && Math.Abs(a.longitude - b.longitude) < 1e-8 && Math.Abs(a.altitude - b.altitude) < 1e-3
                    && a.radius == b.radius && a.deformity == b.deformity && a.absolutOffset == b.absolutOffset
                    && a.angle == b.angle && a.smoothHeight == b.smoothHeight && a.smoothColor == b.smoothColor
                    && a.order == b.order && a.useAbsolut == b.useAbsolut && a.removeScatter == b.removeScatter
                    && a.alphaSmoothing == b.alphaSmoothing && a.cullBlack == b.cullBlack;
            }
        }


        private void RestoreState(MapDecalInstance decal, DecalState state)
        {
            decal.Name = state.name;
            decal.Group = state.group;
            decal.HeightMapName = state.heightMap;
            decal.ColorMapName = state.colorMap;
            decal.Radius = state.radius;
            decal.HeightMapDeformity = state.deformity;
            decal.AbsolutOffset = state.absolutOffset;
            decal.Angle = state.angle;
            decal.SmoothHeight = state.smoothHeight;
            decal.SmoothColor = state.smoothColor;
            decal.Order = state.order;
            decal.UseAbsolut = state.useAbsolut;
            decal.RemoveScatter = state.removeScatter;
            decal.UseAlphaHeightSmoothing = state.alphaSmoothing;
            decal.CullBlack = state.cullBlack;
            if (decal == selectedDecal)
            {
                latitude = state.latitude;
                longitude = state.longitude;
                altitude = state.altitude;
                MoveToLatLon();
            }
        }


        private void Undo()
        {
            if (history != null && history.Undo())
            {
                MiscUtils.HUDMessage("Undo: press Apply to change the terrain", 2, 2);
            }
        }


        private void Redo()
        {
            if (history != null && history.Redo())
            {
                MiscUtils.HUDMessage("Redo: press Apply to change the terrain", 2, 2);
            }
        }


        internal static bool HasUnsavedChanges(MapDecalInstance decal)
        {
            return savedStates.IsDirty(decal);
        }


        internal static int UnsavedCount => savedStates.DirtyCount;


        internal static void MarkAllSaved()
        {
            savedStates.MarkAllSaved();
        }

        #endregion
}
}
