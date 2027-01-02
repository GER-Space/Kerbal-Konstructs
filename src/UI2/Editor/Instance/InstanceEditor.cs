using KerbalKonstructs.Core;
using KerbalKonstructs.UI;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Globalization;
using System.IO;
using UnityEngine;

namespace KerbalKonstructs.UI2
{
    /// <summary>
    /// Instance editor: moves, rotates and scales the selected static and opens its sub editors
    /// (facility, launch site, grass, variant, group). UI2 version of the old IMGUI "EditorGUI".
    /// The options are on/off switches; a text field applies its value when you press Enter or leave the field.
    /// </summary>
    public class InstanceEditor : KKEditorWindow
    {
        protected enum Reference
        {
            Model,
            Center
        }

        private static InstanceEditor _instance = null;
        public static InstanceEditor instance
        {
            get
            {
                if (_instance == null)
                {
                    _instance = new InstanceEditor();
                }
                return _instance;
            }
        }

        protected override string WindowName => "InstanceEditor";
        protected override string WindowTitle => "Instance Editor";
        protected override float WindowWidth => 360f;
        protected override Vector2 DefaultPosition => new Vector2(0.8f, 0.5f);

        #region Variable Declarations

        private CelestialBody body;

        // square icon buttons in the style of the Editor Mode buttons (made by Docs/Icons/InstanceEditor/make_icons.py)
        private static UIStyle copyPositionStyle = null;
        private static UIStyle zeroStyle = null;
        private static UIStyle centerUpStyle = null;
        private static UIStyle positionUpStyle = null;
        private static UIStyle pastePositionStyle = null;
        private static UIStyle snapStyle = null;
        private static UIStyle undoStyle = null;
        private static UIStyle redoStyle = null;

        // the folded sections (kept for the session); opening one rebuilds the window in the next OnUpdate
        private static bool showProperties = false;
        private static bool showFacility = false;
        private static bool showAppearance = false;
        private static bool showAdvanced = false;
        private const float toolButtonSize = 32f;

        // Switches
        public bool enableColliders = false;

        public static bool grassColor2Enabled = false;

        // Holders
        public static StaticInstance selectedInstance = null;
        public StaticInstance selectedObjectPrevious = null;

        private float increment = 1f;

        /// <summary>the step of the buttons and keys: the increment, ×10 with Shift, ×0.1 with Ctrl</summary>
        private float Step => increment * StepMultiplier();

        // undo / redo of position, rotation and scale
        private struct EditState
        {
            internal Vector3 position;
            internal Vector3 rotation;
            internal float scale;
            internal GroupCenter center;
        }
        private KKUndoHistory<EditState> history;

        // the saved state of each static edited in this session ("unsaved" mark, question when leaving the editor);
        // forcedUnsaved: changes the state doesn't show (e.g. a grass shader switch)
        private static readonly KKSavedStates<StaticInstance, EditState> savedStates =
            new KKSavedStates<StaticInstance, EditState>(CaptureState, SameState, IsAlive);
        private static readonly HashSet<StaticInstance> forcedUnsaved = new HashSet<StaticInstance>();

        private VectorRenderer upVR = new VectorRenderer();
        private VectorRenderer fwdVR = new VectorRenderer();
        private VectorRenderer rightVR = new VectorRenderer();

        private Vector3d savedPosition;
        private bool savedpos = false;
        private Vector3d savedRotation = Vector3d.zero;

        private static Reference referenceSystem = Reference.Center;

        private static double cameraDistance;

        private static Vector3 origPosition, origRotation;
        private static GroupCenter origCenter;
        private static float origScale;

        private static Vector3 origLocalPosition;

        // draws the collider outlines (GL drawing only works in OnGUI)
        private Action overlay = null;

        #endregion


        #region Window handling

        public virtual void Open()
        {
            if (KerbalKonstructs.selectedInstance == null || KerbalKonstructs.selectedInstance.isPreview)
            {
                return;
            }
            if (dialog != null)
            {
                return;
            }
            SetupSelection(KerbalKonstructs.selectedInstance);
            Build();
            if (overlay == null)
            {
                overlay = DrawOverlay;
            }
            if (WindowManager.instance != null && !WindowManager.IsOpen(overlay))
            {
                WindowManager.OpenWindow(overlay);
            }
        }


        public override void Close()
        {
            CloseGizmo();
            CloseVectors();
            CloseEditors();
            if (overlay != null && WindowManager.IsOpen(overlay))
            {
                WindowManager.CloseWindow(overlay);
            }
            DismissDialog();
            selectedInstance = null;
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


        protected override void OnCloseButton()
        {
            KerbalKonstructs.DeselectObject(true, true);
            Close();
        }


        protected override void OnUpdate()
        {
            if (KerbalKonstructs.selectedInstance == null)
            {
                Log.Warning("No instance selected and editor is open --> Closing it");
                Close();
                return;
            }
            if (KerbalKonstructs.selectedInstance != selectedInstance)
            {
                // another static was selected: show it (the rows follow the selection; only the rows for some
                // statics, e.g. the variant, are shown or hidden)
                SetupSelection(KerbalKonstructs.selectedInstance);
                RefreshVisibility();
                return;
            }
            RecordChange();
            UpdateVectors();
        }


        private void DrawOverlay()
        {
            if (MapView.MapIsEnabled || dialog == null || selectedInstance == null || selectedInstance.gameObject == null)
            {
                return;
            }
            DrawObject.DrawObjects(selectedInstance.gameObject);
        }


        private void SetupSelection(StaticInstance newInstance)
        {
            selectedInstance = newInstance;
            SetupVectors();
            SetupGizmo();

            grassColor2Enabled = (selectedInstance.mesh.GetComponent<GrassColor2>() != null);

            origCenter = selectedInstance.groupCenter;
            origPosition = selectedInstance.transform.localPosition;
            origRotation = selectedInstance.transform.localEulerAngles;
            origScale = selectedInstance.ModelScale;

            ResetHistory();
        }


        #region Undo / redo, unsaved changes

        private static EditState CaptureState(StaticInstance instance)
        {
            return new EditState
            {
                position = instance.transform.localPosition,
                rotation = instance.transform.localEulerAngles,
                scale = instance.ModelScale,
                center = instance.groupCenter
            };
        }


        private static bool SameState(EditState a, EditState b)
        {
            return a.center == b.center && a.scale == b.scale && (a.position - b.position).sqrMagnitude < 1e-10f
                && Quaternion.Angle(Quaternion.Euler(a.rotation), Quaternion.Euler(b.rotation)) < 0.0001f;
        }


        private static bool IsAlive(StaticInstance instance)
        {
            return instance != null && instance.gameObject != null && !instance.isPreview;
        }


        private void ResetHistory()
        {
            if (history == null)
            {
                history = new KKUndoHistory<EditState>(
                    delegate { return CaptureState(selectedInstance); },
                    RestoreState,
                    SameState,
                    // a change of the group can't be undone: a new history
                    delegate (EditState before, EditState after) { return before.center != after.center; });
            }
            history.Reset();
            savedStates.Remember(selectedInstance);
        }


        private void RestoreState(EditState state)
        {
            selectedInstance.transform.localPosition = state.position;
            selectedInstance.transform.localEulerAngles = state.rotation;
            selectedInstance.ModelScale = state.scale;
            ApplySettings();
        }


        /// <summary>
        /// Called after every change (ApplySettings) and every frame: records the change for Undo
        /// </summary>
        private void RecordChange()
        {
            if (history != null && selectedInstance != null)
            {
                history.Poll();
            }
        }


        private void Undo()
        {
            if (history != null && history.Undo())
            {
                MiscUtils.HUDMessage("Undo", 1, 2);
            }
        }


        private void Redo()
        {
            if (history != null && history.Redo())
            {
                MiscUtils.HUDMessage("Redo", 1, 2);
            }
        }


        /// <summary>
        /// True when the static was changed since it was saved (position, rotation, scale, group, grass)
        /// </summary>
        internal static bool HasUnsavedChanges(StaticInstance instance)
        {
            return savedStates.IsDirty(instance) || (instance != null && forcedUnsaved.Contains(instance) && IsAlive(instance))
                || GrassEditor.HasUnsavedChanges(instance);
        }


        /// <summary>
        /// The number of statics with unsaved changes (for the question when leaving the editor)
        /// </summary>
        internal static int UnsavedCount
        {
            get
            {
                return StaticDatabase.allStaticInstances.Count(HasUnsavedChanges);
            }
        }


        /// <summary>
        /// A change the saved state doesn't show (e.g. the grass shader was switched)
        /// </summary>
        internal static void MarkUnsaved(StaticInstance instance)
        {
            if (instance != null)
            {
                forcedUnsaved.Add(instance);
            }
        }


        internal static void MarkSaved(StaticInstance instance)
        {
            savedStates.MarkSaved(instance);
            forcedUnsaved.Remove(instance);
            GrassEditor.MarkSaved(instance);
        }


        /// <summary>
        /// After "Save all"
        /// </summary>
        internal static void MarkAllSaved()
        {
            savedStates.MarkAllSaved();
            forcedUnsaved.Clear();
            GrassEditor.MarkAllSaved();
        }

        #endregion


        /// <summary>
        /// closes the sub editor windows
        /// </summary>
        public static void CloseEditors()
        {
            FacilityEditor.instance.Close();
            LaunchSiteEditor.instance.Close();
            VariantSelector.CloseWindow();
            SpaceCenterRoleSelector.CloseWindow();
        }

        #endregion


        #region Content

        protected override void CreateContent()
        {
            if (copyPositionStyle == null)
            {
                copyPositionStyle = KKStyle.CreateIconButtonStyle("KerbalKonstructs/Assets/instanceCopyPos");
                pastePositionStyle = KKStyle.CreateIconButtonStyle("KerbalKonstructs/Assets/instancePastePos");
                snapStyle = KKStyle.CreateIconButtonStyle("KerbalKonstructs/Assets/instanceSnap");
                zeroStyle = KKStyle.CreateIconButtonStyle("KerbalKonstructs/Assets/instanceZero");
                centerUpStyle = KKStyle.CreateIconButtonStyle("KerbalKonstructs/Assets/instanceCenterUp");
                positionUpStyle = KKStyle.CreateIconButtonStyle("KerbalKonstructs/Assets/instancePositionUp");
                undoStyle = KKStyle.CreateIconButtonStyle("KerbalKonstructs/Assets/instanceUndo");
                redoStyle = KKStyle.CreateIconButtonStyle("KerbalKonstructs/Assets/instanceRedo");
            }

            // the static, undo and redo
            DialogGUIButton undoButton = ToolButton(undoStyle, "Undo", "Undo the last change of position, rotation or scale (Ctrl+Z)", Undo);
            DialogGUIButton redoButton = ToolButton(redoStyle, "Redo", "Redo (Ctrl+Y)", Redo);
            KKControls.DimWhen(undoButton, delegate { return history == null || !history.CanUndo; });
            KKControls.DimWhen(redoButton, delegate { return history == null || !history.CanRedo; });
            content.Add(new DialogGUIHorizontalLayout(false, false, 4f, new RectOffset(), TextAnchor.MiddleLeft,
                GoldLabel(delegate { return (selectedInstance == null) ? "" : selectedInstance.model.title + " (" + selectedInstance.indexInGroup.ToString() + ")"; }),
                new DialogGUIFlexibleSpace(),
                Label(delegate { return HasUnsavedChanges(selectedInstance) ? "unsaved" : ""; }),
                undoButton, redoButton
                ));

            // step and reference: used by all moves, turns and the scale
            content.Add(StepSizeRow(delegate { return increment; }, delegate (float value) { increment = value; }, 0.01f, 0.1f, 1f, 10f, 25f));
            // the label shows the axes in use: with an unrotated static (new ones spawn with the group's rotation) both
            // are the same, so the gizmo and the moves look alike either way
            content.Add(SwitchRow(delegate { return "Reference: " + ReferenceName(referenceSystem); },
                delegate { return referenceSystem == Reference.Model; },
                delegate (bool useModel) { SetReference(useModel ? Reference.Model : Reference.Center); },
                "On: move along the model's own axes. Off: move along the group center's axes. (Key: F)"));

            Separator();

            // position: meters from the group center
            DialogGUIButton centerButton = new DialogGUIButton("To Center", MoveToGroupCenter, 72f, itemHeight, false);
            centerButton.tooltipText = "Move the static to its group center, on the terrain";
            DialogGUIButton snapTerrainButton = new DialogGUIButton("To Terrain", SnapToTerrain, 72f, itemHeight, false);
            snapTerrainButton.tooltipText = "Put the static on the terrain surface";
            content.Add(new DialogGUIHorizontalLayout(false, false, 4f, new RectOffset(), TextAnchor.MiddleLeft,
                Label("Position:"),
                ToolButton(copyPositionStyle, "Copy", "Copy position and rotation", CopyPosition),
                ToolButton(pastePositionStyle, "Paste", "Paste position and rotation", PastePosition),
                ToolButton(snapStyle, "Snap", "Snap to the snap target", SnapToTarget),
                new DialogGUIFlexibleSpace(),
                centerButton, snapTerrainButton
                ));
            content.Add(StepRow("Back / Fwd (m):", delegate { return PositionText(2); }, delegate (string s) { SetPositionComponent(2, s); },
                delegate { SetTransform(Vector3.back * Step); }, delegate { SetTransform(Vector3.forward * Step); },
                "Move back / forward (keys: S / W)"));
            content.Add(StepRow("Left / Right (m):", delegate { return PositionText(0); }, delegate (string s) { SetPositionComponent(0, s); },
                delegate { SetTransform(Vector3.left * Step); }, delegate { SetTransform(Vector3.right * Step); },
                "Move left / right (keys: A / D)"));
            content.Add(StepRow("Down / Up (m):", delegate { return PositionText(1); }, delegate (string s) { SetPositionComponent(1, s); },
                delegate { SetTransform(Vector3.down * Step); }, delegate { SetTransform(Vector3.up * Step); },
                "Move down / up (keys: Page Down / Page Up)"));

            Separator();

            // rotation: degrees, relative to the group center
            DialogGUIButton zeroButton = ToolButton(zeroStyle, "Zero", "Zero rotation", delegate { selectedInstance.transform.localEulerAngles = Vector3.zero; ApplySettings(); });
            DialogGUIButton centerUpButton = ToolButton(centerUpStyle, "C-U", "Align up to the group center's up vector", AlignToCenterUp);
            DialogGUIButton positionUpButton = ToolButton(positionUpStyle, "P-U", "Align up to the up vector at the static's position", AlignToPositionUp);
            content.Add(new DialogGUIHorizontalLayout(false, false, 4f, new RectOffset(), TextAnchor.MiddleLeft,
                Label("Orientation:"), zeroButton, centerUpButton, positionUpButton, new DialogGUIFlexibleSpace(),
                Label("Heading:"), GoldLabel(delegate { return instanceHeading.ToString("0.00", CultureInfo.InvariantCulture) + "°"; })));
            content.Add(StepRow("Yaw (°):", delegate { return RotationText(1); }, delegate (string s) { SetRotationComponent(1, s); },
                delegate { SetRotation(Vector3.up, -Step); }, delegate { SetRotation(Vector3.up, Step); },
                "Turn left / right (keys: Q / E)"));
            content.Add(StepRow("Pitch (°):", delegate { return RotationText(0); }, delegate (string s) { SetRotationComponent(0, s); },
                delegate { SetRotation(Vector3.right, Step); }, delegate { SetRotation(Vector3.left, Step); },
                "Pitch"));
            content.Add(StepRow("Roll (°):", delegate { return RotationText(2); }, delegate (string s) { SetRotationComponent(2, s); },
                delegate { SetRotation(Vector3.forward, Step); }, delegate { SetRotation(Vector3.back, Step); },
                "Roll"));

            content.Add(StepRow("Scale (×):",
                delegate { return Math.Round(selectedInstance.ModelScale, 4).ToString(CultureInfo.InvariantCulture); },
                SetScale,
                delegate { selectedInstance.ModelScale = Math.Max(0.01f, selectedInstance.ModelScale - Step); ApplySettings(); },
                delegate { selectedInstance.ModelScale += Step; ApplySettings(); },
                "Scale the model"));

            // the sections that are used less often: folded, they show a summary
            Separator();
            // properties: the variant only for models with variants
            DialogGUIButton variantButton = new DialogGUIButton(
                delegate { return string.IsNullOrEmpty(selectedInstance.VariantName) ? "Default" : selectedInstance.VariantName; },
                delegate { VariantSelector.staticInstance = selectedInstance; VariantSelector.Open(); },
                185f, itemHeight, false);
            variantButton.tooltipText = "Choose a model variant";
            DialogGUIButton groupButton = new DialogGUIButton(delegate { return selectedInstance.Group; }, SelectGroup, delegate { return !GroupSelectorUI.instance.IsOpen(); }, 185f, itemHeight, false);
            groupButton.tooltipText = "Move this static to another group";
            AddSection("Properties", delegate { return showProperties; }, delegate (bool open) { showProperties = open; },
                delegate { return selectedInstance.Group + (string.IsNullOrEmpty(selectedInstance.VariantName) ? "" : ", " + selectedInstance.VariantName); },
                ShowWhen(delegate { return selectedInstance.model.hasVariants; }, new DialogGUIHorizontalLayout(Label("Variant:"), new DialogGUIFlexibleSpace(), variantButton)),
                new DialogGUIHorizontalLayout(Label("Group:"), new DialogGUIFlexibleSpace(), groupButton));

            // facility and launch site: the launch site only for statics that have one or can have one
            DialogGUIButton facilityButton = new DialogGUIButton(delegate { return selectedInstance.facilityType.ToString(); },
                delegate { if (!FacilityEditor.instance.IsOpen()) { FacilityEditor.instance.Open(); } },
                delegate { return !FacilityEditor.instance.IsOpen(); },
                185f, itemHeight, false);
            facilityButton.tooltipText = "Edit the facility of this static";
            DialogGUIButton roleButton = new DialogGUIButton(delegate { return SpaceCenterRoleSelector.RoleText(selectedInstance); },
                delegate { SpaceCenterRoleSelector.staticInstance = selectedInstance; SpaceCenterRoleSelector.Open(); },
                185f, itemHeight, false);
            roleButton.tooltipText = "The KSC building this static stands in for in the Space Center: it is highlighted like KSP's buildings and clicking it enters that building";
            DialogGUIButton launchSiteButton = new DialogGUIButton(
                delegate { return (selectedInstance.hasLauchSites ? "Edit" : "Make") + " Launchsite"; },
                delegate { LaunchSiteEditor.instance.Open(); },
                delegate { return !LaunchSiteEditor.instance.IsOpen(); },
                185f, itemHeight, false);
            launchSiteButton.tooltipText = "Make this static a launch site, or edit its launch site";
            AddSection("Facility and launch site", delegate { return showFacility; }, delegate (bool open) { showFacility = open; },
                delegate { return selectedInstance.facilityType.ToString() + (selectedInstance.hasLauchSites ? ", launch site" : ""); },
                new DialogGUIHorizontalLayout(Label("Facility type:"), new DialogGUIFlexibleSpace(), facilityButton),
                new DialogGUIHorizontalLayout(Label("KSC building:"), new DialogGUIFlexibleSpace(), roleButton),
                ShowWhen(delegate { return selectedInstance.hasLauchSites || !string.IsNullOrEmpty(selectedInstance.model.DefaultLaunchPadTransform); },
                    new DialogGUIHorizontalLayout(Label("Launch site:"), new DialogGUIFlexibleSpace(), launchSiteButton)));

            // appearance: only for statics with grass
            DialogGUIButton grassEditButton = new DialogGUIButton("Edit", OpenGrassEditor, GrassButtonsEnabled, 90f, itemHeight, false);
            grassEditButton.tooltipText = "Open the grass editor";
            AddSection(delegate { return grassColor2Enabled; }, "Appearance", delegate { return showAppearance; }, delegate (bool open) { showAppearance = open; },
                delegate { return "grass and terrain"; },
                new DialogGUIHorizontalLayout(Label("Grass color:"), new DialogGUIFlexibleSpace(), grassEditButton));

            AddSection("Advanced", delegate { return showAdvanced; }, delegate (bool open) { showAdvanced = open; },
                delegate { return "colliders " + (enableColliders ? "on" : "off") + (selectedInstance.isScanable ? ", scannable" : ""); },
                SwitchRow("Enable colliders:", delegate { return enableColliders; }, SetColliders, "Turn the colliders on while editing"),
                SwitchRow("Show on anomaly scanners:", delegate { return selectedInstance.isScanable; }, delegate (bool value) { selectedInstance.isScanable = value; ApplySettings(); }));

            CreateActions();
        }


        /// <summary>
        /// The buttons at the end of the window (save, duplicate, delete, ...); another mod's subclass can put its own there
        /// </summary>
        protected virtual void CreateActions()
        {
            // save; the actions that lose work apart from it (deleting asks first)
            Separator();
            DialogGUIButton saveButton = new DialogGUIButton("Save", Save, 100f, itemHeight, false);
            saveButton.tooltipText = "Save the changes to this static";
            DialogGUIButton duplicateButton = new DialogGUIButton("Duplicate", Duplicate, 100f, itemHeight, false);
            duplicateButton.tooltipText = "Save this static and spawn a copy at the same place";
            DialogGUIButton saveCloseButton = new DialogGUIButton("Save & Close", delegate { Save(); KerbalKonstructs.DeselectObject(true, true); Close(); }, 110f, itemHeight, false);
            saveCloseButton.tooltipText = "Save the changes and close the editor";
            content.Add(new DialogGUIHorizontalLayout(saveButton, duplicateButton, new DialogGUIFlexibleSpace(), saveCloseButton));

            content.Add(new DialogGUISpace(10f));
            DialogGUIButton revertButton = new DialogGUIButton("Revert all", RevertChanges, 100f, itemHeight, false);
            revertButton.tooltipText = "Go back to the position, rotation, scale and group of the last selection";
            DialogGUIButton deleteButton = new DialogGUIButton("Delete", ConfirmDelete, 100f, itemHeight, false);
            deleteButton.tooltipText = "Delete this static (asks first)";
            content.Add(new DialogGUIHorizontalLayout(revertButton, new DialogGUIFlexibleSpace(), deleteButton));
        }


        private static DialogGUIButton ToolButton(UIStyle iconStyle, string text, string tooltip, Callback action)
        {
            DialogGUIButton button = (iconStyle != null) ? KKStyle.IconButton(iconStyle, action, toolButtonSize, toolButtonSize) : new DialogGUIButton(text, action, 50f, itemHeight, false);
            button.tooltipText = tooltip;
            return button;
        }


        private bool GrassButtonsEnabled()
        {
            return grassColor2Enabled && !GrassEditor.isOpen;
        }


        private string PositionText(int axis)
        {
            return Math.Round(selectedInstance.transform.localPosition[axis], 4).ToString(CultureInfo.InvariantCulture);
        }


        private string RotationText(int axis)
        {
            return Math.Round(selectedInstance.transform.localEulerAngles[axis], 4).ToString(CultureInfo.InvariantCulture);
        }

        #endregion


        #region Actions

        private void SetPositionComponent(int axis, string text)
        {
            float value;
            if (!TryParseFloat(text, out value))
            {
                return;
            }
            Vector3 position = selectedInstance.transform.localPosition;
            // the field also reports the value it shows: only apply real changes
            if (Math.Abs(value - Math.Round(position[axis], 4)) < 0.00001)
            {
                return;
            }
            position[axis] = value;
            selectedInstance.transform.localPosition = position;
            ApplySettings();
        }


        private void SetRotationComponent(int axis, string text)
        {
            float value;
            if (!TryParseFloat(text, out value))
            {
                return;
            }
            Vector3 angles = selectedInstance.transform.localEulerAngles;
            if (Math.Abs(value - Math.Round(angles[axis], 4)) < 0.00001)
            {
                return;
            }
            angles[axis] = value;
            selectedInstance.transform.localEulerAngles = angles;
            ApplySettings();
        }


        private void SetScale(string text)
        {
            float value;
            if (!TryParseFloat(text, out value))
            {
                return;
            }
            value = Math.Max(0.01f, value);
            if (Math.Abs(value - Math.Round(selectedInstance.ModelScale, 4)) < 0.00001)
            {
                return;
            }
            selectedInstance.ModelScale = value;
            ApplySettings();
        }


        private void SetReference(Reference reference)
        {
            referenceSystem = reference;
            UpdateGizmo();
            UpdateVectors();
            MiscUtils.HUDMessage("Reference: " + ReferenceName(reference), 3, 2);
            Log.Normal("Instance editor reference: " + reference);
        }


        private static string ReferenceName(Reference reference)
        {
            return (reference == Reference.Model) ? "model axes" : "group center axes";
        }


        private void CopyPosition()
        {
            savedpos = true;
            savedPosition = selectedInstance.transform.localPosition;
            savedRotation = selectedInstance.transform.localEulerAngles;
            MiscUtils.HUDMessage("Position copied", 5, 2);
        }


        private void PastePosition()
        {
            if (!savedpos)
            {
                return;
            }
            selectedInstance.transform.localPosition = savedPosition;
            selectedInstance.transform.localEulerAngles = savedRotation;
            ApplySettings();
        }


        private void SnapToTarget()
        {
            if (StaticsEditorGUI.instance.snapTargetInstance == null)
            {
                Log.UserError("No Snaptarget selected");
                return;
            }
            selectedInstance.transform.localPosition = StaticsEditorGUI.instance.snapTargetInstance.transform.localPosition;
            selectedInstance.transform.localEulerAngles = StaticsEditorGUI.instance.snapTargetInstance.transform.localEulerAngles;
            ApplySettings();
        }


        private void SnapToTerrain()
        {
            Vector3 pos = selectedInstance.CelestialBody.GetWorldSurfacePosition(selectedInstance.RefLatitude, selectedInstance.RefLongitude, selectedInstance.surfaceHeight);
            selectedInstance.transform.position = pos;
            ApplySettings();
        }


        /// <summary>
        /// Moves the static to the position of its group center, on the terrain surface there
        /// </summary>
        private void MoveToGroupCenter()
        {
            GroupCenter center = selectedInstance.groupCenter;
            if (center == null || center.gameObject == null)
            {
                MiscUtils.HUDMessage("This static has no group center", 10, 2);
                return;
            }
            CelestialBody body = selectedInstance.CelestialBody;
            body.GetLatLonAlt(center.gameObject.transform.position, out double latitude, out double longitude, out double _);
            double height = body.pqsController != null ? body.pqsController.GetSurfaceHeight(body.GetRelSurfaceNVector(latitude, longitude)) - body.Radius : center.RadiusOffset;
            selectedInstance.transform.position = body.GetWorldSurfacePosition(latitude, longitude, height);
            ApplySettings();
            MiscUtils.HUDMessage("Moved to the center of " + center.Group, 10, 2);
        }


        private void AlignToCenterUp()
        {
            Vector3 newfwd = Vector3.ProjectOnPlane(selectedInstance.transform.forward, selectedInstance.transform.parent.up).normalized;
            Quaternion rotation = new Quaternion();
            rotation.SetLookRotation(newfwd, selectedInstance.transform.parent.up);
            selectedInstance.transform.rotation = rotation;
            ApplySettings();
        }


        private void AlignToPositionUp()
        {
            Vector3 newfwd = Vector3.ProjectOnPlane(selectedInstance.transform.forward, upVector).normalized;
            Quaternion rotation = new Quaternion();
            rotation.SetLookRotation(newfwd, upVector);
            selectedInstance.transform.rotation = rotation;
            ApplySettings();
        }


        private void OpenGrassEditor()
        {
            if (grassColor2Enabled)
            {
                GrassEditor.Open();
            }
        }


        private void SelectGroup()
        {
            GroupSelectorUI.instance.Close();
            GroupSelectorUI.showOnlyLocal = true;
            GroupSelectorUI.titleText = "Select a new Group";
            bool inSavegame = selectedInstance.isInSavegame;
            GroupSelectorUI.filter = group => group.CanHold(inSavegame);
            GroupSelectorUI.callBack = SetGroup;
            GroupSelectorUI.instance.Open();
        }


        private void SetColliders(bool enable)
        {
            enableColliders = enable;
            selectedInstance.ToggleAllColliders(enable);
        }


        private void Duplicate()
        {
            StaticInstance original = selectedInstance;
            original.SaveConfig();
            GroupCenter group = original.groupCenter;
            if (!group.CanHold(original.isInSavegame))
            {
                if (!original.isInSavegame)
                {
                    MiscUtils.HUDMessage("Move this static to another group first: " + group.Group + " only exists in this save game", 10, 3);
                    return;
                }
                // placed in a mod's group by an older version: the duplicate goes into a save-game group
                original.CelestialBody.GetLatLonAlt(original.position, out double latitude, out double longitude, out double _);
                group = InstanceUtil.FindOrCreateLocalGroup(original.CelestialBody, group.Group, latitude, longitude, true);
            }
            KerbalKonstructs.DeselectObject(true, true);
            Spawn(original.model, group, original.position, original.Orientation, original.isInSavegame);
            MiscUtils.HUDMessage("Spawned duplicate " + original.model.title, 10, 2);
        }


        protected void Save()
        {
            selectedInstance.SaveConfig();
            MarkSaved(selectedInstance);
            MiscUtils.HUDMessage("Saved changes to this object.", 10, 2);
        }


        private void RevertChanges()
        {
            if (selectedInstance.groupCenter != origCenter)
            {
                StaticDatabase.ChangeGroup(selectedInstance, origCenter);
            }
            selectedInstance.RelativePosition = origPosition;
            selectedInstance.transform.localPosition = origPosition;
            selectedInstance.transform.localEulerAngles = origRotation;
            selectedInstance.Orientation = origRotation;
            selectedInstance.ModelScale = origScale;
            ApplySettings();
        }

        #endregion


        #region Utility Functions

        /// <summary>
        /// Asks before deleting the selected static
        /// </summary>
        private void ConfirmDelete()
        {
            if (selectedInstance == null)
            {
                return;
            }
            string title = selectedInstance.model.title + " (" + selectedInstance.indexInGroup.ToString() + ")";
            PopupDialog.SpawnPopupDialog(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new MultiOptionDialog("KKConfirmDeleteInstance", "Delete " + title + " from the group " + selectedInstance.Group + "?",
                    "Delete static", HighLogic.UISkin,
                    new DialogGUIButton("Delete", DeleteInstance, true),
                    new DialogGUIButton("Cancel", delegate { }, true)),
                false, HighLogic.UISkin);
        }


        public void DeleteInstance()
        {
            if (selectedInstance == null)
            {
                return;
            }
            if (StaticsEditorGUI.instance.snapTargetInstance == selectedInstance)
                StaticsEditorGUI.instance.snapTargetInstance = null;
            if (StaticsEditorGUI.instance.selectedObjectPrevious == selectedInstance)
                StaticsEditorGUI.instance.selectedObjectPrevious = null;
            if (selectedObjectPrevious == selectedInstance)
                selectedObjectPrevious = null;

            // OnStaticRemoved, then deleted with its launch site (StaticInstance.Destroy)
            KerbalKonstructs.instance.RemoveInstance(selectedInstance);
            selectedInstance = null;

            StaticsEditorGUI.ResetInstancesList();
            Close();
        }


        /// <summary>
        /// Spawns an Instance of an defined StaticModel. It is stored in a config file, so not in a group of the save game.
        /// </summary>
        public void SpawnInstance(StaticModel model, GroupCenter groupCenter, Vector3 position, Vector3 rotation)
        {
            if (!groupCenter.CanHold(false))
            {
                Log.UserWarning("InstanceEditor.SpawnInstance: " + model.name + " not spawned, the group " + groupCenter.Group + " only exists in this save game");
                return;
            }
            Spawn(model, groupCenter, position, rotation, false);
        }


        private void Spawn(StaticModel model, GroupCenter groupCenter, Vector3 position, Vector3 rotation, bool inSavegame)
        {
            StaticInstance instance = new StaticInstance();
            instance.model = model;
            instance.isInSavegame = inSavegame;
            instance.CelestialBody = FlightGlobals.currentMainBody;

            instance.groupCenter = groupCenter;
            instance.Group = groupCenter.Group;

            instance.transform.position = position;
            instance.transform.parent = groupCenter.anchorTransform;

            instance.RelativePosition = instance.transform.localPosition;
            instance.Orientation = rotation;

            instance.configPath = inSavegame ? null : ConfigUtil.NewInstanceDir(groupCenter.Group) + "/" + model.name + "-instances.cfg";
            instance.configUrl = null;

            enableColliders = false;

            instance.Orientate();
            instance.Activate();
            // new statics: terrain shader with the terrain color
            KKTerrain.SetupNewStatic(instance);
            API.OnStaticPlaced.Invoke(instance);

            KerbalKonstructs.SelectInstance(instance, true);
        }


        /// <summary>
        /// the starting position of direction vectors
        /// </summary>
        private Vector3 vectorDrawPosition => selectedInstance.transform.position;


        /// <summary>
        /// the up vector at the static's current position (RefLatitude / RefLongitude are only updated when it is
        /// saved, so they are behind while it is moved)
        /// </summary>
        private Vector3 upVector
        {
            get
            {
                body = selectedInstance.CelestialBody;
                return (selectedInstance.transform.position - body.transform.position).normalized;
            }
        }


        /// <summary>
        /// Sets the vectors active and updates thier position and directions
        /// </summary>
        private void UpdateVectors()
        {
            if (selectedInstance == null)
            {
                return;
            }

            cameraDistance = Vector3.Distance(selectedInstance.transform.position, FlightCamera.fetch.transform.position) / 4;

            Transform reference = (referenceSystem == Reference.Center) ? selectedInstance.groupCenter.gameObject.transform : selectedInstance.transform;

            fwdVR.SetShow(true);
            upVR.SetShow(true);
            rightVR.SetShow(true);

            fwdVR.Vector = reference.forward;
            fwdVR.Start = vectorDrawPosition;
            fwdVR.Scale = cameraDistance;
            fwdVR.Draw();

            upVR.Vector = reference.up;
            upVR.Start = vectorDrawPosition;
            upVR.Scale = cameraDistance;
            upVR.Draw();

            rightVR.Vector = reference.right;
            rightVR.Start = vectorDrawPosition;
            rightVR.Scale = cameraDistance;
            rightVR.Draw();
        }


        /// <summary>
        /// creates the Vectors for later display
        /// </summary>
        private void SetupVectors()
        {
            cameraDistance = Vector3.Distance(selectedInstance.position, FlightCamera.fetch.transform.position) / 4;

            fwdVR.Color = new Color(0, 0, 1);
            fwdVR.Vector = selectedInstance.groupCenter.gameObject.transform.forward;
            fwdVR.Scale = cameraDistance;
            fwdVR.Start = vectorDrawPosition;
            fwdVR.SetLabel("forward");
            fwdVR.Width = 0.01d;

            upVR.Color = new Color(0, 1, 0);
            upVR.Vector = selectedInstance.groupCenter.gameObject.transform.up;
            upVR.Scale = cameraDistance;
            upVR.Start = vectorDrawPosition;
            upVR.SetLabel("up");
            upVR.Width = 0.01d;

            rightVR.Color = new Color(1, 0, 0);
            rightVR.Vector = selectedInstance.groupCenter.gameObject.transform.right;
            rightVR.Scale = cameraDistance;
            rightVR.Start = vectorDrawPosition;
            rightVR.SetLabel("right");
            rightVR.Width = 0.01d;
        }


        /// <summary>
        /// stops the drawing of the vectors
        /// </summary>
        private void CloseVectors()
        {
            fwdVR.SetShow(false);
            upVR.SetShow(false);
            rightVR.SetShow(false);
        }


        private void SetupGizmo()
        {
            origLocalPosition = selectedInstance.transform.localPosition;
            Quaternion moveRotation = (referenceSystem == Reference.Center) ? selectedInstance.transform.localRotation : Quaternion.identity;
            // move or rotate (the tool of the editor bar); the rotate gizmo turns around all three axes
            EditorGizmo.SetupGizmo(selectedInstance.gameObject, moveRotation, OnMoveCB, WhenMovedCB, OnRotateCB, OnRotatedCB, false,
                delegate { if (IsOpen() && selectedInstance != null) { UpdateGizmo(); } });
        }


        /// <summary>
        /// While the rotate gizmo is dragged: the rotation since the drag started
        /// </summary>
        public void OnRotateCB(Quaternion rotation)
        {
            if (EditorGizmo.rotateGizmo != null)
            {
                selectedInstance.transform.rotation = rotation * EditorGizmo.rotateGizmo.HostRot0;
            }
        }


        public void OnRotatedCB(Quaternion rotation)
        {
            OnRotateCB(rotation);
            ApplySettings();
        }


        private void CloseGizmo()
        {
            EditorGizmo.CloseGizmo();
        }


        private void UpdateGizmo()
        {
            EditorGizmo.CloseGizmo();
            SetupGizmo();
        }


        public void OnMoveCB(Vector3 vector)
        {
            selectedInstance.transform.position = EditorGizmo.moveGizmo.transform.position;
        }


        public void WhenMovedCB(Vector3 vector)
        {
            selectedInstance.transform.localPosition = origLocalPosition + selectedInstance.groupCenter.gameObject.transform.InverseTransformDirection(vector);
            ApplySettings();
        }


        /// <summary>
        /// changes the rotation by a defined amount
        /// </summary>
        public void SetRotation(Vector3 axis, float increment)
        {
            selectedInstance.transform.Rotate(axis, increment);
            ApplySettings();
        }


        /// <summary>
        /// Updates the StaticObject position with a new transform
        /// </summary>
        public void SetTransform(Vector3 direction)
        {
            direction = direction / selectedInstance.ModelScale;
            if (referenceSystem == Reference.Center)
            {
                selectedInstance.transform.localPosition += direction;
            }
            else
            {
                Transform groupTransform = selectedInstance.groupCenter.anchorTransform;
                if (direction.x != 0)
                {
                    selectedInstance.transform.localPosition += groupTransform.InverseTransformDirection(selectedInstance.transform.right * direction.x);
                }
                if (direction.y != 0)
                {
                    selectedInstance.transform.localPosition += groupTransform.InverseTransformDirection(selectedInstance.transform.up * direction.y);
                }
                if (direction.z != 0)
                {
                    selectedInstance.transform.localPosition += groupTransform.InverseTransformDirection(selectedInstance.transform.forward * direction.z);
                }
            }
            ApplySettings();
        }


        /// <summary>
        /// CallBack Functions for Group Selection
        /// </summary>
        public void SetGroup(GroupCenter newGroup)
        {
            if (newGroup == null || selectedInstance == null)
            {
                return;
            }
            if (!newGroup.CanHold(selectedInstance.isInSavegame))
            {
                MiscUtils.HUDMessage(selectedInstance.isInSavegame
                    ? "A static of the save game can't go into " + newGroup.Group + ": that group is stored in config files"
                    : "A static of a config file can't go into " + newGroup.Group + ": that group only exists in this save game", 10, 3);
                return;
            }
            if (selectedInstance.isInSavegame)
            {
                newGroup.MoveToSavegame();
            }
            Log.Normal("setting Group from " + selectedInstance.groupCenter.Group + " to " + newGroup.Group);
            StaticDatabase.ChangeGroup(selectedInstance, newGroup);
            ApplySettings();
        }


        /// <summary>
        /// Saves the current instance settings to the object.
        /// </summary>
        public void ApplySettings()
        {
            selectedInstance.Update();
            // (SetGroup is also called through the API while the editor is closed: no gizmo then)
            if (IsOpen())
            {
                UpdateGizmo();
                RecordChange();
            }
        }


        public double instanceHeading
        {
            get
            {
                body = selectedInstance.CelestialBody;

                Vector3 northVector = Vector3.ProjectOnPlane(body.transform.up, upVector).normalized;
                Vector3 eastVector = Vector3.Cross(upVector, northVector).normalized;
                Vector3 forwardVector = Vector3.ProjectOnPlane(selectedInstance.transform.forward, upVector);

                double heading = Vector3.Angle(forwardVector, northVector);

                if (Vector3.Dot(forwardVector, eastVector) < 0)
                {
                    heading = 360 - heading;
                }

                return Math.Round(heading, 2);
            }
        }


        /// <summary>
        /// The editor keys (called every frame from KerbalKonstructs.Update). Ignored while typing in a text field.
        /// </summary>
        public void CheckEditorKeys()
        {
            if (selectedInstance == null || !IsOpen() || IsTyping())
            {
                return;
            }

            bool ctrl = Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.RightControl);
            bool shift = Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift);
            if (ctrl && (Input.GetKeyDown(KeyCode.Z) || Input.GetKeyDown(KeyCode.Y)))
            {
                bool redoKey = Input.GetKeyDown(KeyCode.Y) || shift;
                // with the grass editor open the keys undo its changes
                if (GrassEditor.HandleUndoKeys(!redoKey, redoKey))
                {
                    return;
                }
            }
            if (ctrl && Input.GetKeyDown(KeyCode.Z))
            {
                if (shift)
                {
                    Redo();
                }
                else
                {
                    Undo();
                }
                return;
            }
            if (ctrl && Input.GetKeyDown(KeyCode.Y))
            {
                Redo();
                return;
            }

            if (Input.GetKey(KeyCode.W))
            {
                SetTransform(Vector3.forward * Step);
            }
            if (Input.GetKey(KeyCode.S))
            {
                SetTransform(Vector3.back * Step);
            }
            if (Input.GetKey(KeyCode.D))
            {
                SetTransform(Vector3.right * Step);
            }
            if (Input.GetKey(KeyCode.A))
            {
                SetTransform(Vector3.left * Step);
            }
            // Q / E turn like the < / > buttons of the yaw row (and like the group and career editors)
            if (Input.GetKey(KeyCode.E))
            {
                SetRotation(Vector3.up, Step);
            }
            if (Input.GetKey(KeyCode.Q))
            {
                SetRotation(Vector3.up, -Step);
            }
            if (Input.GetKeyDown(KeyCode.F))
            {
                SetReference((referenceSystem == Reference.Center) ? Reference.Model : Reference.Center);
            }
            if (Input.GetKey(KeyCode.PageUp))
            {
                SetTransform(Vector3.up * Step);
            }
            if (Input.GetKey(KeyCode.PageDown))
            {
                SetTransform(Vector3.down * Step);
            }
        }

        #endregion
    }
}
