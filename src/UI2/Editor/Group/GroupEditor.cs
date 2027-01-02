using KerbalKonstructs.Core;
using KerbalKonstructs.UI;
using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

namespace KerbalKonstructs.UI2
{
    /// <summary>
    /// Group editor: moves, rotates and renames a group center (or, in "static offset" mode, moves all statics
    /// of the group without moving the group). UI2 version of the old IMGUI window.
    /// </summary>
    public class GroupEditor : KKEditorWindow
    {
        public enum GroupEditorMode
        {
            Group,
            StaticOffset
        }

        private static GroupEditor _instance = null;
        public static GroupEditor instance
        {
            get
            {
                if (_instance == null)
                {
                    _instance = new GroupEditor();
                }
                return _instance;
            }
        }

        protected override string WindowName => "GroupEditor";
        protected override string WindowTitle => "Group Editor";
        protected override float WindowWidth => 360f;
        protected override Vector2 DefaultPosition => new Vector2(0.8f, 0.5f);

        #region Variable Declarations

        private CelestialBody body;
        private bool showNameField = false;
        private string newGroupName = "";

        public static GroupCenter selectedGroup = null;
        public GroupCenter selectedObjectPrevious = null;
        public static GroupEditorMode editorMode = GroupEditorMode.Group;

        private float increment = 1f;

        /// <summary>the step of the buttons and keys: the increment, ×10 with Shift, ×0.1 with Ctrl</summary>
        private float Step => increment * StepMultiplier();

        private static UIStyle undoStyle = null;
        private static UIStyle redoStyle = null;

        // undo / redo of position, altitude, heading and (in "Statics only" mode) the statics' offsets;
        // the saved state of every group edited in this session (for the "unsaved" mark)
        private KKUndoHistory<GroupState> history = null;
        private static readonly KKSavedStates<GroupCenter, GroupState> savedStates =
            new KKSavedStates<GroupCenter, GroupState>(GroupState.Capture, GroupState.Same, delegate (GroupCenter group) { return group != null && group.gameObject != null; });

        private VectorRenderer upVR = new VectorRenderer();
        private VectorRenderer fwdVR = new VectorRenderer();
        private VectorRenderer rightVR = new VectorRenderer();

        private VectorRenderer northVR = new VectorRenderer();
        private VectorRenderer eastVR = new VectorRenderer();

        private static Space referenceSystem = Space.Self;

        public static float maxEditorRange = 0;

        #endregion


        #region Window handling

        public virtual void Open()
        {
            if (selectedGroup == null || dialog != null)
            {
                return;
            }
            SetupSelection();
            Build();
        }


        public override void Close()
        {
            if (KerbalKonstructs.camControl.active)
            {
                KerbalKonstructs.camControl.disable();
            }

            CloseVectors();
            EditorGizmo.CloseGizmo();
            CloseEditors();
            selectedObjectPrevious = null;
            editorMode = GroupEditorMode.Group;
            showNameField = false;
            DismissDialog();
        }


        protected override void OnUpdate()
        {
            if (selectedGroup == null)
            {
                Close();
                return;
            }
            if (selectedObjectPrevious != selectedGroup)
            {
                SetupSelection();
                // the rows follow the selection; the rename row closes
                showNameField = false;
                RefreshVisibility();
                return;
            }
            if (history != null)
            {
                history.Poll();
            }
            UpdateVectors();
        }


        private void SetupSelection()
        {
            selectedObjectPrevious = selectedGroup;
            savedStates.Remember(selectedGroup);
            GroupCenter group = selectedGroup;
            history = new KKUndoHistory<GroupState>(
                delegate { return GroupState.Capture(group); },
                delegate (GroupState state) { state.Restore(group); ApplySettings(); },
                GroupState.Same,
                // statics added or removed: a new history
                delegate (GroupState before, GroupState after) { return before.childPositions.Length != after.childPositions.Length; });
            history.Reset();
            SetupVectors();
            SetupGroupGizmo();
            if (!KerbalKonstructs.camControl.active)
            {
                KerbalKonstructs.camControl.enable(selectedGroup.gameObject);
            }
        }


        /// <summary>
        /// closes the sub editor windows
        /// </summary>
        public static void CloseEditors()
        {
            FacilityEditor.instance.Close();
            LaunchSiteEditor.instance.Close();
        }

        #endregion


        #region Content

        private void Rename()
        {
            if (!selectedGroup.IsNameFree(newGroupName))
            {
                // the name field stays open for another one
                MiscUtils.HUDMessage("There is already a group " + newGroupName + " on " + selectedGroup.CelestialBody.name + ": choose another name", 10, 2);
                return;
            }
            selectedGroup.RenameGroup(newGroupName);
            showNameField = false;
            RefreshVisibility();
        }


        protected override void CreateContent()
        {
            if (undoStyle == null)
            {
                undoStyle = KKStyle.CreateIconButtonStyle("KerbalKonstructs/Assets/instanceUndo");
                redoStyle = KKStyle.CreateIconButtonStyle("KerbalKonstructs/Assets/instanceRedo");
            }

            // name (the button opens the rename row), unsaved mark, undo and redo
            DialogGUIButton nameButton = new DialogGUIButton(delegate { return selectedGroup.Group; }, delegate { showNameField = true; newGroupName = selectedGroup.Group; RefreshVisibility(); }, delegate { return !showNameField; }, 200f, itemHeight, false);
            nameButton.tooltipText = "Rename the group";
            DialogGUIButton undoButton = IconOrTextButton(undoStyle, "Undo", "Undo the last change of position, altitude or heading (Ctrl+Z)", Undo);
            DialogGUIButton redoButton = IconOrTextButton(redoStyle, "Redo", "Redo (Ctrl+Y)", Redo);
            KKControls.DimWhen(undoButton, delegate { return history == null || !history.CanUndo; });
            KKControls.DimWhen(redoButton, delegate { return history == null || !history.CanRedo; });
            content.Add(new DialogGUIHorizontalLayout(false, false, 4f, new RectOffset(), TextAnchor.MiddleLeft,
                nameButton,
                new DialogGUIFlexibleSpace(),
                Label(delegate { return HasUnsavedChanges(selectedGroup) ? "unsaved" : ""; }),
                undoButton, redoButton));

            // the rename row: shown by the name button
            DialogGUIButton okButton = new DialogGUIButton("OK", Rename, delegate { return !string.IsNullOrEmpty(newGroupName); }, 120f, itemHeight, false);
            content.Add(ShowWhen(delegate { return showNameField; },
                TextRow("New name:", delegate { return newGroupName ?? ""; }, delegate (string s) { newGroupName = s; }, 60, 200f),
                new DialogGUIHorizontalLayout(okButton, new DialogGUIFlexibleSpace(), new DialogGUIButton("Cancel", delegate { showNameField = false; RefreshVisibility(); }, 120f, itemHeight, false))));

            // step, what moves and along which axes
            content.Add(StepSizeRow(delegate { return increment; }, delegate (float value) { increment = value; }, 0.01f, 0.1f, 1f, 10f, 25f));
            content.Add(ChoiceRow("Move:", new List<KeyValuePair<string, GroupEditorMode>>
                {
                    new KeyValuePair<string, GroupEditorMode>("Group", GroupEditorMode.Group),
                    new KeyValuePair<string, GroupEditorMode>("Statics only", GroupEditorMode.StaticOffset)
                }, delegate { return editorMode; }, SetEditorMode, 100f));
            content.Add(ShowWhen(delegate { return editorMode == GroupEditorMode.StaticOffset; }, Label("Moves all statics of the group, the group center stays.")));
            content.Add(SwitchRow(delegate { return (referenceSystem == Space.Self) ? "Reference: group axes" : "Reference: north / east"; },
                delegate { return referenceSystem == Space.Self; },
                delegate (bool useModel) { referenceSystem = useModel ? Space.Self : Space.World; UpdateVectors(); RefreshVisibility(); },
                "On: move along the group's own axes. Off: move along north / east."));

            Separator();

            // position: along the group's axes or north / east, by the reference
            content.Add(ShowWhen(delegate { return referenceSystem == Space.Self; },
                KKRows.StepMoveRow("Back / Fwd (m):", delegate { SetTransform(Vector3.back * Step); }, delegate { SetTransform(Vector3.forward * Step); }, "Move back / forward (keys: S / W)"),
                KKRows.StepMoveRow("Left / Right (m):", delegate { SetTransform(Vector3.left * Step); }, delegate { SetTransform(Vector3.right * Step); }, "Move left / right (keys: A / D)")));
            content.Add(ShowWhen(delegate { return referenceSystem != Space.Self; },
                KKRows.StepMoveRow("West / East (m):", delegate { Setlatlng(0d, -Step); }, delegate { Setlatlng(0d, Step); }, "Move west / east"),
                KKRows.StepMoveRow("South / North (m):", delegate { Setlatlng(-Step, 0d); }, delegate { Setlatlng(Step, 0d); }, "Move south / north")));
            content.Add(new DialogGUIHorizontalLayout(
                Label("Lat (°)"),
                TextField(delegate { return Math.Round(selectedGroup.RefLatitude, 6).ToString(CultureInfo.InvariantCulture); }, SetLatitude, 14, 105f),
                new DialogGUIFlexibleSpace(),
                Label("Lon (°)"),
                TextField(delegate { return Math.Round(selectedGroup.RefLongitude, 6).ToString(CultureInfo.InvariantCulture); }, SetLongitude, 14, 105f)
                ));
            content.Add(StepRow("Altitude (m):",
                delegate { return selectedGroup.RadiusOffset.ToString(CultureInfo.InvariantCulture); },
                SetRadiusOffset,
                delegate { ChangeAltitude(-Step); },
                delegate { ChangeAltitude(Step); },
                "Lower / raise (keys: Page Down / Page Up)"));
            content.Add(StepRow("Heading (°):",
                delegate { return Math.Round(selectedGroup.heading, 3).ToString(CultureInfo.InvariantCulture); },
                SetHeading,
                delegate { SetRotation(-Step); },
                delegate { SetRotation(Step); },
                "Turn left / right (keys: Q / E)"));
            content.Add(SwitchRow("Sea level as reference:", delegate { return selectedGroup.SeaLevelAsReference; }, delegate (bool value) { selectedGroup.SeaLevelAsReference = value; ApplySettings(); },
                "On: the altitude is above sea level. Off: above the terrain."));

            CreateActions();
        }


        /// <summary>
        /// The buttons at the end of the window (save, destroy); another mod's subclass can put its own there
        /// </summary>
        protected virtual void CreateActions()
        {
            // save; destroying asks first and sits apart
            Separator();
            DialogGUIButton saveButton = new DialogGUIButton("Save", SaveGroup, 100f, itemHeight, false);
            saveButton.tooltipText = "Save the group (and its statics when they were moved)";
            DialogGUIButton saveCloseButton = new DialogGUIButton("Save & Close", delegate { SaveGroup(); Close(); }, 110f, itemHeight, false);
            saveCloseButton.tooltipText = "Save the group and close the editor";
            content.Add(new DialogGUIHorizontalLayout(saveButton, new DialogGUIFlexibleSpace(), saveCloseButton));
            content.Add(new DialogGUISpace(10f));
            DialogGUIButton destroyButton = new DialogGUIButton("Destroy Group", ConfirmDestroy, 120f, itemHeight, false);
            destroyButton.tooltipText = "Delete the group and all its statics (asks first)";
            content.Add(new DialogGUIHorizontalLayout(new DialogGUIFlexibleSpace(), destroyButton));
        }


        private static DialogGUIButton IconOrTextButton(UIStyle style, string text, string tooltip, Callback action)
        {
            DialogGUIButton button = (style != null) ? KKStyle.IconButton(style, action, 32f, 32f) : new DialogGUIButton(text, action, 50f, itemHeight, false);
            button.tooltipText = tooltip;
            return button;
        }


        private void ConfirmDestroy()
        {
            if (selectedGroup == null)
            {
                return;
            }
            PopupDialog.SpawnPopupDialog(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new MultiOptionDialog("KKConfirmDestroyGroup",
                    "Destroy the group " + selectedGroup.Group + " and its " + selectedGroup.childInstances.Count + " statics?",
                    "Destroy group", HighLogic.UISkin,
                    new DialogGUIButton("Destroy", DeleteGroupCenter, true),
                    new DialogGUIButton("Cancel", delegate { }, true)),
                false, HighLogic.UISkin);
        }


        protected void SaveGroup()
        {
            if (selectedGroup == null)
            {
                return;
            }
            selectedGroup.Save();
            // statics moved in "Statics only" mode are saved with the group
            if (StaticsChangedSinceSave(selectedGroup))
            {
                foreach (StaticInstance instance in selectedGroup.childInstances.ToArray())
                {
                    instance.SaveConfig();
                }
            }
            savedStates.MarkSaved(selectedGroup);
            MiscUtils.HUDMessage("Saved the group " + selectedGroup.Group, 5, 2);
        }

        #endregion


        #region Actions

        private void SetEditorMode(GroupEditorMode mode)
        {
            editorMode = mode;
            // "Statics only" can't rotate: the move gizmo
            UpdateMoveGizmo();
            // the static offset note appears / disappears
            RefreshVisibility();
        }


        private void SetLatitude(string text)
        {
            double lat;
            if (!TryParseDouble(text, out lat) || lat == Math.Round(selectedGroup.RefLatitude, 4))
            {
                return;
            }
            MoveToLatLon(lat, selectedGroup.RefLongitude);
        }


        private void SetLongitude(string text)
        {
            double lon;
            if (!TryParseDouble(text, out lon) || lon == Math.Round(selectedGroup.RefLongitude, 4))
            {
                return;
            }
            MoveToLatLon(selectedGroup.RefLatitude, lon);
        }


        private void MoveToLatLon(double lat, double lon)
        {
            selectedGroup.RefLatitude = lat;
            selectedGroup.RefLongitude = lon;
            selectedGroup.RadialPosition = KKMath.GetRadiadFromLatLng(selectedGroup.CelestialBody, selectedGroup.RefLatitude, selectedGroup.RefLongitude);
            ApplySettings();
            selectedGroup.RefLatitude = lat;
            selectedGroup.RefLongitude = lon;
        }


        private void SetHeading(string text)
        {
            float targetHeading;
            if (!TryParseFloat(text, out targetHeading) || Math.Abs(targetHeading - Math.Round(selectedGroup.heading, 3)) < 0.0001)
            {
                return;
            }
            selectedGroup.RotationAngle = selectedGroup.RotationAngle + (targetHeading - selectedGroup.heading);
            ApplySettings();
        }


        private void SetRadiusOffset(string text)
        {
            float value;
            if (!TryParseFloat(text, out value) || value == selectedGroup.RadiusOffset)
            {
                return;
            }
            float oldValue = selectedGroup.RadiusOffset;
            selectedGroup.RadiusOffset = value;
            ApplySettings();
            if (!CheckRange(selectedGroup.gameObject.transform.position))
            {
                Log.Debug("Position out of range, reverting changes.");
                selectedGroup.RadiusOffset = oldValue;
                ApplySettings();
            }
        }


        private void ChangeAltitude(float change)
        {
            if (editorMode == GroupEditorMode.Group)
            {
                selectedGroup.RadiusOffset += change;
                ApplySettings();
                if (!CheckRange(selectedGroup.gameObject.transform.position))
                {
                    Log.Debug("Position out of range, reverting changes.");
                    selectedGroup.RadiusOffset -= change;
                    ApplySettings();
                }
            }
            else if (editorMode == GroupEditorMode.StaticOffset)
            {
                selectedGroup.childInstances.ForEach(instance =>
                {
                    instance.RelativePosition.y += change;
                    instance.RadiusOffset += change;
                    instance.gameObject.transform.localPosition += Vector3.up * change;
                });
                ApplySettings();
            }
        }

        #endregion


        #region Utility Functions

        public bool CheckRange(Vector3 targetPos) => maxEditorRange == 0 || FlightGlobals.ActiveVessel == null || Vector3.Distance(FlightGlobals.ActiveVessel.transform.position, targetPos) <= maxEditorRange;


        public void DeleteGroupCenter()
        {
            if (selectedObjectPrevious == selectedGroup)
            {
                selectedObjectPrevious = null;
            }

            InputLockManager.RemoveControlLock("KKShipLock");
            InputLockManager.RemoveControlLock("KKEVALock");
            InputLockManager.RemoveControlLock("KKCamModes");

            if (KerbalKonstructs.camControl.active)
            {
                KerbalKonstructs.camControl.disable();
            }

            if (selectedGroup == StaticsEditorGUI.GetActiveGroup())
            {
                StaticsEditorGUI.SetActiveGroup(null);
            }

            // removed by the player (or API.RemoveGroup): OnStaticRemoved for each static
            selectedGroup.DeleteGroupCenter(true);
            selectedGroup = null;

            StaticsEditorGUI.ResetLocalGroupList();
            Close();
        }


        private Vector3 vectorDrawPosition => selectedGroup.gameObject.transform.position;


        private Vector3 eastVector => Vector3.Cross(upVector, northVector).normalized;


        private Vector3 northVector
        {
            get
            {
                body = FlightGlobals.ActiveVessel.mainBody;
                return Vector3.ProjectOnPlane(body.transform.up, upVector).normalized;
            }
        }


        private Vector3 upVector
        {
            get
            {
                body = FlightGlobals.ActiveVessel.mainBody;
                return (Vector3)body.GetSurfaceNVector(selectedGroup.RefLatitude, selectedGroup.RefLongitude).normalized;
            }
        }


        /// <summary>
        /// Sets the vectors active and updates thier position and directions
        /// </summary>
        private void UpdateVectors()
        {
            if (selectedGroup == null)
            {
                return;
            }

            if (referenceSystem == Space.Self)
            {
                fwdVR.SetShow(true);
                upVR.SetShow(true);
                rightVR.SetShow(true);

                northVR.SetShow(false);
                eastVR.SetShow(false);

                fwdVR.Vector = selectedGroup.gameObject.transform.forward;
                fwdVR.Start = vectorDrawPosition;
                fwdVR.Draw();

                upVR.Vector = selectedGroup.gameObject.transform.up;
                upVR.Start = vectorDrawPosition;
                upVR.Draw();

                rightVR.Vector = selectedGroup.gameObject.transform.right;
                rightVR.Start = vectorDrawPosition;
                rightVR.Draw();
            }
            else
            {
                northVR.SetShow(true);
                eastVR.SetShow(true);

                fwdVR.SetShow(false);
                upVR.SetShow(false);
                rightVR.SetShow(false);

                northVR.Vector = northVector;
                northVR.Start = vectorDrawPosition;
                northVR.Draw();

                eastVR.Vector = eastVector;
                eastVR.Start = vectorDrawPosition;
                eastVR.Draw();
            }
        }


        /// <summary>
        /// creates the Vectors for later display
        /// </summary>
        private void SetupVectors()
        {
            fwdVR.Color = new Color(0, 0, 1);
            fwdVR.Vector = selectedGroup.gameObject.transform.forward;
            fwdVR.Scale = 30d;
            fwdVR.Start = vectorDrawPosition;
            fwdVR.SetLabel("forward");
            fwdVR.Width = 0.01d;
            fwdVR.SetLayer(5);

            upVR.Color = new Color(0, 1, 0);
            upVR.Vector = selectedGroup.gameObject.transform.up;
            upVR.Scale = 30d;
            upVR.Start = vectorDrawPosition;
            upVR.SetLabel("up");
            upVR.Width = 0.01d;

            rightVR.Color = new Color(1, 0, 0);
            rightVR.Vector = selectedGroup.gameObject.transform.right;
            rightVR.Scale = 30d;
            rightVR.Start = vectorDrawPosition;
            rightVR.SetLabel("right");
            rightVR.Width = 0.01d;

            northVR.Color = new Color(0.9f, 0.3f, 0.3f);
            northVR.Vector = northVector;
            northVR.Scale = 30d;
            northVR.Start = vectorDrawPosition;
            northVR.SetLabel("north");
            northVR.Width = 0.01d;

            eastVR.Color = new Color(0.3f, 0.3f, 0.9f);
            eastVR.Vector = eastVector;
            eastVR.Scale = 30d;
            eastVR.Start = vectorDrawPosition;
            eastVR.SetLabel("east");
            eastVR.Width = 0.01d;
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
        }


        /// <summary>
        /// sets the latitude and lognitude from the deltas of north and east and creates a new reference vector
        /// </summary>
        public void Setlatlng(double north, double east)
        {
            body = Planetarium.fetch.CurrentMainBody;
            double latOffset = north / (body.Radius * KKMath.deg2rad);
            double lonOffset = east / (body.Radius * KKMath.deg2rad);

            if (editorMode == GroupEditorMode.Group)
            {
                double oldLat = selectedGroup.RefLatitude;
                double oldLon = selectedGroup.RefLongitude;
                Vector3 oldRad = selectedGroup.RadialPosition;

                selectedGroup.RefLatitude += latOffset;
                selectedGroup.RefLongitude += lonOffset * Math.Cos(Mathf.Deg2Rad * selectedGroup.RefLatitude);
                selectedGroup.RadialPosition = body.GetRelSurfaceNVector(selectedGroup.RefLatitude, selectedGroup.RefLongitude).normalized * body.Radius;

                ApplySettings();

                if (!CheckRange(selectedGroup.gameObject.transform.position))
                {
                    Log.Debug("Position out of range, reverting changes.");
                    selectedGroup.RefLatitude = oldLat;
                    selectedGroup.RefLongitude = oldLon;
                    selectedGroup.RadialPosition = oldRad;
                    ApplySettings();
                }
            }
            else if (editorMode == GroupEditorMode.StaticOffset)
            {
                selectedGroup.childInstances.ForEach(instance =>
                {
                    instance.RefLatitude += latOffset;
                    instance.RefLongitude += lonOffset * Math.Cos(Mathf.Deg2Rad * instance.RefLatitude);

                    instance.gameObject.transform.position = instance.CelestialBody.GetWorldSurfacePosition(instance.RefLatitude, instance.RefLongitude, instance.RadiusOffset);

                    instance.RelativePosition = instance.gameObject.transform.localPosition;
                    instance.RadiusOffset = (float)((instance.surfaceHeight - instance.groupCenter.surfaceHeight) + instance.RelativePosition.y);

                    ApplySettings();
                });
            }
        }


        /// <summary>
        /// changes the rotation by a defined amount
        /// </summary>
        public void SetRotation(float increment)
        {
            selectedGroup.RotationAngle += increment;
            selectedGroup.RotationAngle = (360f + selectedGroup.RotationAngle) % 360f;
            ApplySettings();
        }


        /// <summary>
        /// Updates the StaticObject position with a new transform
        /// </summary>
        public void SetTransform(Vector3 direction)
        {
            if (editorMode == GroupEditorMode.Group)
            {
                direction = selectedGroup.gameObject.transform.TransformVector(direction);
                double northInc = Vector3d.Dot(northVector, direction);
                double eastInc = Vector3d.Dot(eastVector, direction);

                Setlatlng(northInc, eastInc);
            }
            else if (editorMode == GroupEditorMode.StaticOffset)
            {
                selectedGroup.childInstances.ForEach(instance =>
                {
                    instance.transform.localPosition += direction;
                    instance.Update();
                });
            }
        }


        public void OnMoveCallBack(Vector3 vector)
        {
            if (editorMode == GroupEditorMode.Group)
            {
                if (!CheckRange(EditorGizmo.moveGizmo.transform.position))
                {
                    Log.Debug("Position out of range, reverting changes.");
                    return;
                }

                selectedGroup.gameObject.transform.position = EditorGizmo.moveGizmo.transform.position;
                selectedGroup.RadialPosition = selectedGroup.gameObject.transform.localPosition;

                double alt;
                selectedGroup.CelestialBody.GetLatLonAlt(EditorGizmo.moveGizmo.transform.position, out selectedGroup.RefLatitude, out selectedGroup.RefLongitude, out alt);

                selectedGroup.RadiusOffset = (float)(alt - selectedGroup.surfaceHeight);
                // the statics are children of the anchor, not of the group's object moved here: they follow it now
                selectedGroup.UpdateAnchorAltitude();
                selectedGroup.UpdateAnchor();
            }
            else if (editorMode == GroupEditorMode.StaticOffset)
            {
                // continues movement, longitude and height are swapped
                vector /= 8;

                selectedGroup.childInstances.ForEach(instance =>
                {
                    instance.gameObject.transform.position += vector;

                    instance.RelativePosition = instance.gameObject.transform.localPosition;
                    instance.RadiusOffset = -(float)((instance.surfaceHeight - instance.groupCenter.surfaceHeight) + instance.RelativePosition.y);
                });

                EditorGizmo.moveGizmo.transform.position += vector;
            }
        }


        public void WhenMovedCallBack(Vector3 vector)
        {
            ApplySettings();
        }


        public void UpdateMoveGizmo()
        {
            EditorGizmo.CloseGizmo();
            SetupGroupGizmo();
        }


        /// <summary>
        /// Move or rotate (the tool of the editor bar): a group turns around its up axis only; in "Statics only"
        /// mode there is nothing to turn, it always gets the move gizmo
        /// </summary>
        private void SetupGroupGizmo()
        {
            bool canRotate = editorMode == GroupEditorMode.Group;
            EditorGizmo.SetupGizmo(selectedGroup.gameObject, Quaternion.identity, OnMoveCallBack, WhenMovedCallBack,
                canRotate ? (Callback<Quaternion>)OnRotateCallBack : null, canRotate ? (Callback<Quaternion>)OnRotatedCallBack : null, true,
                delegate { if (IsOpen() && selectedGroup != null) { UpdateMoveGizmo(); } });
        }


        // the heading when the rotate gizmo's drag started
        private bool rotating = false;
        private float rotateStartAngle = 0f;


        public void OnRotateCallBack(Quaternion rotation)
        {
            if (!rotating)
            {
                rotating = true;
                rotateStartAngle = selectedGroup.RotationAngle;
            }
            float delta = EditorGizmo.AngleAround(rotation, selectedGroup.gameObject.transform.up);
            selectedGroup.RotationAngle = (rotateStartAngle + delta + 720f) % 360f;
            selectedGroup.Update();
        }


        public void OnRotatedCallBack(Quaternion rotation)
        {
            OnRotateCallBack(rotation);
            rotating = false;
            ApplySettings();
        }


        /// <summary>
        /// Saves the current instance settings to the object.
        /// </summary>
        public void ApplySettings()
        {
            selectedGroup.Update();
            UpdateMoveGizmo();
            if (history != null && IsOpen())
            {
                history.Poll();
            }
        }


        /// <summary>
        /// The editor keys (called every frame from KerbalKonstructs.Update). Ignored while typing in a text field.
        /// </summary>
        public void CheckEditorKeys()
        {
            if (selectedGroup == null || !IsOpen() || IsTyping())
            {
                return;
            }

            bool ctrl = Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.RightControl);
            bool shift = Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift);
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
            if (Input.GetKey(KeyCode.E))
            {
                SetRotation(Step);
            }
            if (Input.GetKey(KeyCode.Q))
            {
                SetRotation(-Step);
            }
            if (Input.GetKey(KeyCode.PageUp))
            {
                ChangeAltitude(Step);
            }
            if (Input.GetKey(KeyCode.PageDown))
            {
                ChangeAltitude(-Step);
            }
        }

        #endregion
    

        #region Undo / redo, unsaved changes

        /// <summary>
        /// What the group editor changes: the group center's place, altitude and heading, and the offsets of its
        /// statics ("Statics only" mode)
        /// </summary>
        private class GroupState
        {
            internal double latitude, longitude;
            internal Vector3 radialPosition;
            internal float radiusOffset, rotationAngle;
            internal bool seaLevel;
            internal StaticInstance[] children;
            internal Vector3[] childPositions, childRelative;
            internal float[] childRadius;
            internal double[] childLatitude, childLongitude;

            internal static GroupState Capture(GroupCenter group)
            {
                StaticInstance[] children = group.childInstances.ToArray();
                GroupState state = new GroupState
                {
                    latitude = group.RefLatitude,
                    longitude = group.RefLongitude,
                    radialPosition = group.RadialPosition,
                    radiusOffset = group.RadiusOffset,
                    rotationAngle = group.RotationAngle,
                    seaLevel = group.SeaLevelAsReference,
                    children = children,
                    childPositions = new Vector3[children.Length],
                    childRelative = new Vector3[children.Length],
                    childRadius = new float[children.Length],
                    childLatitude = new double[children.Length],
                    childLongitude = new double[children.Length]
                };
                for (int i = 0; i < children.Length; i++)
                {
                    StaticInstance child = children[i];
                    state.childPositions[i] = (child.gameObject != null) ? child.transform.localPosition : child.RelativePosition;
                    state.childRelative[i] = child.RelativePosition;
                    state.childRadius[i] = child.RadiusOffset;
                    state.childLatitude[i] = child.RefLatitude;
                    state.childLongitude[i] = child.RefLongitude;
                }
                return state;
            }

            internal void Restore(GroupCenter group)
            {
                group.RefLatitude = latitude;
                group.RefLongitude = longitude;
                group.RadialPosition = radialPosition;
                group.RadiusOffset = radiusOffset;
                group.RotationAngle = rotationAngle;
                group.SeaLevelAsReference = seaLevel;
                for (int i = 0; i < children.Length; i++)
                {
                    StaticInstance child = children[i];
                    if (child == null || child.gameObject == null)
                    {
                        continue;
                    }
                    child.RelativePosition = childRelative[i];
                    child.RadiusOffset = childRadius[i];
                    child.RefLatitude = childLatitude[i];
                    child.RefLongitude = childLongitude[i];
                    child.transform.localPosition = childPositions[i];
                    child.Update();
                }
            }

            internal static bool Same(GroupState a, GroupState b)
            {
                if (a.latitude != b.latitude || a.longitude != b.longitude || a.radiusOffset != b.radiusOffset
                    || a.rotationAngle != b.rotationAngle || a.seaLevel != b.seaLevel || (a.radialPosition - b.radialPosition).sqrMagnitude > 1e-6f
                    || a.childPositions.Length != b.childPositions.Length)
                {
                    return false;
                }
                return SameStatics(a, b);
            }

            internal static bool SameStatics(GroupState a, GroupState b)
            {
                if (a.childPositions.Length != b.childPositions.Length)
                {
                    return false;
                }
                for (int i = 0; i < a.childPositions.Length; i++)
                {
                    if (a.children[i] != b.children[i] || (a.childPositions[i] - b.childPositions[i]).sqrMagnitude > 1e-10f)
                    {
                        return false;
                    }
                }
                return true;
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
        /// True when the group was changed since it was saved
        /// </summary>
        internal static bool HasUnsavedChanges(GroupCenter group)
        {
            return savedStates.IsDirty(group);
        }


        internal static int UnsavedCount => savedStates.DirtyCount;


        internal static void MarkAllSaved()
        {
            savedStates.MarkAllSaved();
        }


        /// <summary>
        /// True when the group's statics were moved ("Statics only") since the group was last saved
        /// </summary>
        private static bool StaticsChangedSinceSave(GroupCenter group)
        {
            GroupState saved;
            return !savedStates.TryGetSaved(group, out saved) || !GroupState.SameStatics(saved, GroupState.Capture(group));
        }

        #endregion
}
}
