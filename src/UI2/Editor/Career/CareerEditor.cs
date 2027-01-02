using KerbalKonstructs.Core;
using KerbalKonstructs.UI;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using UnityEngine;

namespace KerbalKonstructs.UI2
{
    /// <summary>
    /// Career placement editor: places a static that another mod spawned through the API
    /// (API.SpawnObject) within maxEditorRange of where it was spawned. UI2 version of the old IMGUI window.
    /// </summary>
    public class CareerEditor : KKEditorWindow
    {
        private static CareerEditor _instance = null;
        public static CareerEditor instance
        {
            get
            {
                if (_instance == null)
                {
                    _instance = new CareerEditor();
                }
                return _instance;
            }
        }

        protected override string WindowName => "CareerEditor";
        protected override string WindowTitle => "Placement Editor";
        protected override float WindowWidth => 360f;
        protected override Vector2 DefaultPosition => new Vector2(0.8f, 0.5f);

        #region Variable Declarations

        private CelestialBody body;

        private static double cameraDistance;

        internal static StaticInstance selectedInstance = null;
        internal StaticInstance selectedObjectPrevious = null;

        private float increment = 1f;

        /// <summary>the step of the buttons and keys: the increment, ×10 with Shift, ×0.1 with Ctrl</summary>
        private float Step => increment * StepMultiplier();

        // what the mod that spawned the static wants (API.SpawnObject with PlacementOptions), or null
        private static PlacementOptions options = null;
        private static StaticInstance optionsInstance = null;
        private static bool placed = false;

        // moving a static that was placed before (EditInstance): where it was, to put it back when not placed again
        private static StaticInstance editedInstance = null;
        private static Vector3 editedPosition;
        private static Quaternion editedRotation;

        private bool HeadingSteps => options != null && options.headingStep > 0f;
        private bool MoveSteps => options != null && options.moveStep > 0f;

        /// <summary>the step of the move buttons and keys: the mod's move step, else Step</summary>
        private float MoveStep => MoveSteps ? options.moveStep : Step;

        /// <summary>the step of the heading buttons and keys: the mod's heading step, else Step</summary>
        private float TurnStep => HeadingSteps ? options.headingStep : Step;

        private static UIStyle undoStyle = null;
        private static UIStyle redoStyle = null;

        // undo / redo of the position and rotation
        private struct PlaceState
        {
            internal Vector3 position;
            internal Vector3 rotation;
        }
        private KKUndoHistory<PlaceState> history = null;

        private VectorRenderer upVR = new VectorRenderer();
        private VectorRenderer fwdVR = new VectorRenderer();
        private VectorRenderer rightVR = new VectorRenderer();

        private static Space referenceSystem = Space.Self;

        // where the static was spawned, as latitude, longitude and altitude (a world position moves with the floating origin)
        private static double startLatitude, startLongitude, startAltitude;
        // it can be placed where it was in the last frame: in range, and nothing in the way (the static is green, else red)
        private static bool wasInRange = true;
        // why the mod says that it can't be placed here (PlacementOptions.placementProblem, asked once a frame), or null
        private static string placementProblem = null;

        internal static float maxEditorRange = 250;

        // draws the collider outlines (GL drawing only works in OnGUI)
        private Action overlay = null;

        #endregion


        #region Window handling

        internal void Open()
        {
            if (dialog != null)
            {
                return;
            }
            EditorGizmo.SetupCam();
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
            if (editedInstance != null)
            {
                if (!placed && editedInstance.gameObject != null)
                {
                    // closed without "Place here": back where it was
                    editedInstance.transform.localPosition = editedPosition;
                    editedInstance.transform.localRotation = editedRotation;
                    editedInstance.Update();
                }
                editedInstance.HighlightObject(Color.clear);
                editedInstance = null;
            }
            if (options != null)
            {
                PlacementOptions closing = options;
                options = null;
                closing.onClosed?.Invoke(optionsInstance, placed);
                optionsInstance = null;
            }
            CloseVectors();
            CloseGizmo();
            CloseEditors();
            if (overlay != null && WindowManager.IsOpen(overlay))
            {
                WindowManager.CloseWindow(overlay);
            }
            DismissDialog();
        }


        protected override void OnCloseButton()
        {
            KerbalKonstructs.DeselectObject(true, true);
            Close();
        }


        protected override void OnUpdate()
        {
            if (KerbalKonstructs.selectedInstance == null || selectedInstance == null)
            {
                Close();
                return;
            }
            if (selectedObjectPrevious != selectedInstance)
            {
                selectedObjectPrevious = selectedInstance;
                SetupVectors();
                SetupGizmo();
                StaticInstance instance = selectedInstance;
                history = new KKUndoHistory<PlaceState>(
                    delegate { return new PlaceState { position = instance.transform.localPosition, rotation = instance.transform.localEulerAngles }; },
                    delegate (PlaceState state) { instance.transform.localPosition = state.position; instance.transform.localEulerAngles = state.rotation; ApplySettings(); },
                    delegate (PlaceState a, PlaceState b) { return (a.position - b.position).sqrMagnitude < 1e-10f && Quaternion.Angle(Quaternion.Euler(a.rotation), Quaternion.Euler(b.rotation)) < 0.0001f; });
                history.Reset();
            }
            if (history != null)
            {
                history.Poll();
            }

            placementProblem = FindPlacementProblem();
            bool inRange = isInRange && placementProblem == null;
            if (wasInRange && !inRange)
            {
                wasInRange = false;
                selectedInstance.HighlightObject(XKCDColors.Reddish);
            }
            if (!wasInRange && inRange)
            {
                wasInRange = true;
                selectedInstance.HighlightObject(XKCDColors.FreshGreen);
            }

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


        /// <summary>
        /// closes the sub editor windows
        /// </summary>
        public static void CloseEditors()
        {
            FacilityEditor.instance.Close();
            LaunchSiteEditor.instance.Close();
            CareerLaunchSiteEditor.instance.Close();
        }

        #endregion


        #region Content

        protected override void CreateContent()
        {
            if (undoStyle == null)
            {
                undoStyle = KKStyle.CreateIconButtonStyle("KerbalKonstructs/Assets/instanceUndo");
                redoStyle = KKStyle.CreateIconButtonStyle("KerbalKonstructs/Assets/instanceRedo");
            }

            // the static, undo and redo
            DialogGUIButton undoButton = IconOrTextButton(undoStyle, "Undo", "Undo the last move or turn (Ctrl+Z)", Undo);
            DialogGUIButton redoButton = IconOrTextButton(redoStyle, "Redo", "Redo (Ctrl+Y)", Redo);
            KKControls.DimWhen(undoButton, delegate { return history == null || !history.CanUndo; });
            KKControls.DimWhen(redoButton, delegate { return history == null || !history.CanRedo; });
            content.Add(new DialogGUIHorizontalLayout(false, false, 4f, new RectOffset(), TextAnchor.MiddleLeft,
                GoldLabel(delegate { return (selectedInstance == null) ? "" : selectedInstance.model.title; }),
                new DialogGUIFlexibleSpace(),
                undoButton, redoButton
                ));

            // how far it may still go
            content.Add(new DialogGUIHorizontalLayout(
                Label(delegate
                {
                    if (selectedInstance == null)
                    {
                        return "";
                    }
                    float distance = DistanceFromStart;
                    string text = Math.Round(distance).ToString(CultureInfo.InvariantCulture) + " m of " + maxEditorRange.ToString(CultureInfo.InvariantCulture) + " m from where it was spawned";
                    if (distance >= maxEditorRange)
                    {
                        return "<color=red>Out of range: " + text + "</color>";
                    }
                    return (placementProblem == null) ? text : "<color=red>" + placementProblem + "</color>";
                })));

            if (!MoveSteps || !HeadingSteps)
            {
                content.Add(StepSizeRow(delegate { return increment; }, delegate (float value) { increment = value; }, 0.01f, 0.1f, 1f, 10f, 25f));
            }
            content.Add(SwitchRow(delegate { return (referenceSystem == Space.Self) ? "Reference: model axes" : "Reference: group center axes"; },
                delegate { return referenceSystem == Space.Self; },
                delegate (bool useModel) { SetReference(useModel ? Space.Self : Space.World); },
                "On: move along the model's own axes. Off: move along the group center's axes. (Key: F)"));

            Separator();

            // position
            DialogGUIButton terrainButton = new DialogGUIButton("To Terrain", SnapToTerrain, 80f, itemHeight, false);
            terrainButton.tooltipText = "Put the static on the terrain surface";
            DialogGUIButton startButton = new DialogGUIButton("To Start", MoveToStart, 80f, itemHeight, false);
            startButton.tooltipText = "Move the static back to where it was spawned";
            content.Add(new DialogGUIHorizontalLayout(false, false, 4f, new RectOffset(), TextAnchor.MiddleLeft,
                Label("Position:"), new DialogGUIFlexibleSpace(), startButton, terrainButton));
            content.Add(KKRows.StepMoveRow("Back / Fwd (m):", delegate { SetTransform(Vector3.back * MoveStep); }, delegate { SetTransform(Vector3.forward * MoveStep); }, "Move back / forward (keys: S / W)"));
            content.Add(KKRows.StepMoveRow("Left / Right (m):", delegate { SetTransform(Vector3.left * MoveStep); }, delegate { SetTransform(Vector3.right * MoveStep); }, "Move left / right (keys: A / D)"));
            content.Add(StepRow("Altitude (m):",
                delegate { return Math.Round(selectedInstance.RadiusOffset, 3).ToString(CultureInfo.InvariantCulture); },
                SetRadiusOffset,
                delegate { SetTransform(Vector3.down * Step); },
                delegate { SetTransform(Vector3.up * Step); },
                "Lower / raise (keys: Page Down / Page Up)"));
            content.Add(StepRow("Heading (°):",
                delegate { return Math.Round(heading, 2).ToString(CultureInfo.InvariantCulture); },
                SetHeading,
                delegate { SetRotation(-TurnStep); },
                delegate { SetRotation(TurnStep); },
                HeadingSteps ? "Turn left / right by " + options.headingStep.ToString(CultureInfo.InvariantCulture) + "° (keys: Q / E)" : "Turn left / right (keys: Q / E)"));

            // the model's variant (models with VARIANT nodes, e.g. the shapes of a road or tunnel piece)
            if (selectedInstance != null && selectedInstance.model.hasVariants && selectedInstance.model.variants.Count > 1)
            {
                DialogGUIButton previousVariant = new DialogGUIButton("<", delegate { StepVariant(-1); }, 24f, itemHeight, false);
                previousVariant.tooltipText = "The previous variant of the model";
                DialogGUIButton nextVariant = new DialogGUIButton(">", delegate { StepVariant(1); }, 24f, itemHeight, false);
                nextVariant.tooltipText = "The next variant of the model";
                content.Add(new DialogGUIHorizontalLayout(false, false, 4f, new RectOffset(), TextAnchor.MiddleLeft,
                    Label("Variant:"), new DialogGUIFlexibleSpace(), previousVariant,
                    new DialogGUILabel(delegate { return (selectedInstance == null) ? "" : API.GetVariant(selectedInstance.UUID); }, 120f),
                    nextVariant));
            }

            Separator();

            // launch site of the static: add one (when the model knows where vessels spawn), rename or remove it
            if (CareerLaunchSiteEditor.CanEdit(selectedInstance))
            {
                DialogGUIButton siteButton = new DialogGUIButton(delegate { return (selectedInstance != null && selectedInstance.hasLauchSites) ? selectedInstance.launchSite.LaunchSiteName : "Add"; },
                    delegate { CareerLaunchSiteEditor.instance.Open(selectedInstance); },
                    delegate { return !CareerLaunchSiteEditor.instance.IsOpen(); },
                    185f, itemHeight, false);
                siteButton.tooltipText = "Vessels can be launched from this building: name, category and type of its launch site";
                content.Add(new DialogGUIHorizontalLayout(Label("Launch site:"), new DialogGUIFlexibleSpace(), siteButton));
                Separator();
            }

            // place; destroying asks first and sits apart
            DialogGUIButton placeButton = new DialogGUIButton("Place here", delegate { PlaceHere(); }, delegate { return selectedInstance != null && isInRange && placementProblem == null; }, 140f, itemHeight, false);
            placeButton.tooltipText = "Place the static here (only within " + maxEditorRange + " m of where it was spawned)";
            content.Add(new DialogGUIHorizontalLayout(placeButton, new DialogGUIFlexibleSpace()));
            content.Add(new DialogGUISpace(10f));
            DialogGUIButton destroyButton = new DialogGUIButton("Destroy", ConfirmDestroy, 100f, itemHeight, false);
            destroyButton.tooltipText = "Remove the static (asks first)";
            content.Add(new DialogGUIHorizontalLayout(new DialogGUIFlexibleSpace(), destroyButton));
        }


        private static DialogGUIButton IconOrTextButton(UIStyle style, string text, string tooltip, Callback action)
        {
            DialogGUIButton button = (style != null) ? KKStyle.IconButton(style, action, 32f, 32f) : new DialogGUIButton(text, action, 50f, itemHeight, false);
            button.tooltipText = tooltip;
            return button;
        }

        #endregion


        #region Actions

        private void SetReference(Space reference)
        {
            referenceSystem = reference;
            UpdateGizmo();
            UpdateVectors();
            MiscUtils.HUDMessage("Reference: " + ((reference == Space.Self) ? "model axes" : "group center axes"), 3, 2);
        }


        private void SetRadiusOffset(string text)
        {
            float value;
            if (!TryParseFloat(text, out value) || value == selectedInstance.RadiusOffset)
            {
                return;
            }
            selectedInstance.RadiusOffset = value;
            ApplySettings();
        }


        /// <summary>Switches the static to the next or previous variant of its model (respawned, still being placed)</summary>
        private void StepVariant(int step)
        {
            StaticInstance instance = selectedInstance;
            if (instance == null || !instance.model.hasVariants)
            {
                return;
            }
            List<string> names = instance.model.variants.Keys.ToList();
            int index = names.IndexOf(API.GetVariant(instance.UUID));
            string next = names[((index + step) % names.Count + names.Count) % names.Count];
            if (API.SetVariant(instance.UUID, next))
            {
                // the new mesh: still without colliders and highlighted while it's being placed
                instance.ToggleAllColliders(false);
                instance.HighlightObject(wasInRange ? XKCDColors.FreshGreen : XKCDColors.Reddish);
            }
        }


        private void SaveAndClose()
        {
            StaticInstance instance = selectedInstance;
            instance.ToggleAllColliders(true);
            KerbalKonstructs.DeselectObject(true, true);
            instance.HighlightObject(Color.clear);
            placed = true;
            Close();
            // the placement of the static (from API.SpawnObject) is final
            API.OnStaticPlaced.Invoke(instance);
        }

        #endregion


        #region Utility Functions

        private bool isInRange => DistanceFromStart < maxEditorRange;


        private float DistanceFromStart => DistanceFromStartTo(selectedInstance.position);

        private float DistanceFromStartTo(Vector3 worldPosition)
        {
            Vector3 start = selectedInstance.CelestialBody.GetWorldSurfacePosition(startLatitude, startLongitude, startAltitude);
            return (worldPosition - start).magnitude;
        }


        /// <summary>Whether this static is the one being placed or moved now</summary>
        internal bool IsPlacing(StaticInstance instance)
        {
            return instance != null && instance == selectedInstance && instance.gameObject != null && IsOpen();
        }


        /// <summary>Whether the static could be placed at a position in its group's local frame (maxEditorRange)</summary>
        internal bool InRangeAt(Vector3 localPosition)
        {
            Transform frame = selectedInstance.transform.parent;
            return DistanceFromStartTo(frame != null ? frame.TransformPoint(localPosition) : localPosition) < maxEditorRange;
        }


        /// <summary>Moves the static to a position in its group's local frame, snapped like any other move</summary>
        internal void MoveTo(Vector3 localPosition)
        {
            selectedInstance.transform.localPosition = localPosition;
            ApplySettings();
        }


        /// <summary>Why the static can't be placed where it is now, as the mod that places it sees it, or null</summary>
        private string FindPlacementProblem()
        {
            string problem = (selectedInstance == null || optionsInstance != selectedInstance) ? null : options?.placementProblem?.Invoke(selectedInstance);
            return string.IsNullOrEmpty(problem) ? null : problem;
        }


        /// <summary>"Place here": false when the static is out of range, or its mod says it can't go there</summary>
        internal bool PlaceHere()
        {
            // (asked again: it may have moved since the last frame)
            if (!isInRange || FindPlacementProblem() != null)
            {
                return false;
            }
            SaveAndClose();
            return true;
        }


        internal void DeleteInstance()
        {
            StaticInstance instance = selectedInstance;
            if (instance == null)
            {
                return;
            }
            if (selectedObjectPrevious == instance)
            {
                selectedObjectPrevious = null;
            }

            // close the editor first, while the static still exists: closing touches its highlight, gizmo and vectors
            // (and a moved static goes back to where it was). Its mod hears it wasn't placed.
            KerbalKonstructs.DeselectObject(true, true);
            Close();
            selectedInstance = null;

            // OnStaticRemoved, then deleted with its launch site (StaticInstance.Destroy); unless the mod removed it
            // already (a new static that wasn't placed)
            if (StaticDatabase.instancedByUUID.ContainsKey(instance.UUID))
            {
                KerbalKonstructs.instance.RemoveInstance(instance);
            }
        }


        /// <summary>
        /// Spawns an Instance of an defined StaticModel and opens the editor for it
        /// </summary>
        public string SpawnInstance(StaticModel model, float fOffset, Vector3 vPosition, PlacementOptions placementOptions = null)
        {
            if (model == null)
            {
                Log.UserError("CareerEditor.SpawnInstance: no model");
                return null;
            }
            if (dialog != null)
            {
                // another static was still being placed: its window closes (and its mod hears it wasn't placed)
                Close();
            }

            StaticInstance instance = new StaticInstance();

            instance.Orientation = Vector3.up;
            instance.heighReference = HeightReference.Terrain;
            instance.VisibilityRange = (PhysicsGlobals.Instance.VesselRangesDefault.flying.unload + 3000);

            instance.Group = string.IsNullOrEmpty(placementOptions?.groupName) ? "SaveGame" : placementOptions.groupName;
            instance.RadialPosition = vPosition;
            // a group created for it below belongs to the save game too
            instance.isInSavegame = true;

            instance.model = model;

            instance.CelestialBody = KerbalKonstructs.instance.GetCurrentBody();
            if (placementOptions != null && placementOptions.spawnAtGroupCenter)
            {
                // at the group center instead of the vessel (when the group exists)
                GroupCenter center = StaticDatabase.HasGroupCenter(instance.groupCenterName) ? StaticDatabase.GetGroupCenter(instance.groupCenterName) : null;
                if (center == null || !center.CanHoldSavegameObjects)
                {
                    // the name belongs to a group from config files: the save game's one has a number
                    center = InstanceUtil.FindLocalGroup(instance.CelestialBody, instance.Group, KKMath.GetLatitudeInDeg(vPosition), KKMath.GetLongitudeInDeg(vPosition), true);
                }
                if (center != null)
                {
                    instance.RadialPosition = center.RadialPosition;
                }
            }

            instance.RadiusOffset = fOffset;
            instance.RotationAngle = 0;

            instance.RefLatitude = KKMath.GetLatitudeInDeg(instance.RadialPosition);
            instance.RefLongitude = KKMath.GetLongitudeInDeg(instance.RadialPosition);

            InstanceUtil.CreateGroupCenterIfMissing(instance);

            bool oldLegacySpawn = KerbalKonstructs.convertLegacyConfigs;

            instance.Orientate();
            instance.Activate();
            // new statics: terrain shader with the terrain color
            KKTerrain.SetupNewStatic(instance);

            KerbalKonstructs.convertLegacyConfigs = oldLegacySpawn;

            KerbalKonstructs.SelectInstance(instance, true);

            selectedInstance = instance;
            instance.CelestialBody.GetLatLonAlt(instance.position, out startLatitude, out startLongitude, out startAltitude);
            wasInRange = true;
            placementProblem = null;

            instance.Update();
            instance.isInSavegame = true;

            instance.HighlightObject(XKCDColors.FreshGreen);

            options = placementOptions;
            optionsInstance = instance;
            placed = false;
            SnapHeading();
            SnapPosition();
            instance.Update();
            Open();

            return instance.UUID;
        }


        /// <summary>
        /// Opens the editor for a save-game static that was placed before, to move or turn it (within maxEditorRange
        /// of where it is now). "Place here" fires OnStaticPlaced again; closing otherwise puts it back.
        /// </summary>
        public bool EditInstance(StaticInstance instance, PlacementOptions placementOptions = null)
        {
            if (instance == null || !instance.isInSavegame)
            {
                Log.UserWarning("CareerEditor.EditInstance: only save-game statics can be moved here");
                return false;
            }
            if (dialog != null)
            {
                Close();
            }
            editedInstance = instance;
            editedPosition = instance.transform.localPosition;
            editedRotation = instance.transform.localRotation;

            KerbalKonstructs.SelectInstance(instance, true);
            selectedInstance = instance;
            instance.CelestialBody.GetLatLonAlt(instance.position, out startLatitude, out startLongitude, out startAltitude);
            wasInRange = true;
            placementProblem = null;
            instance.HighlightObject(XKCDColors.FreshGreen);

            options = placementOptions;
            optionsInstance = instance;
            placed = false;
            Open();
            return true;
        }


        private Vector3 vectorDrawPosition => selectedInstance.position;


        /// <summary>
        /// returns the heading the selected object
        /// </summary>
        public float heading
        {
            get
            {
                Vector3 myForward = Vector3.ProjectOnPlane(selectedInstance.transform.forward, upVector);
                if (Vector3.Dot(myForward, eastVector) > 0)
                {
                    return Vector3.Angle(myForward, northVector);
                }
                return 360 - Vector3.Angle(myForward, northVector);
            }
        }


        private Vector3 eastVector => Vector3.Cross(upVector, northVector).normalized;


        private Vector3 northVector
        {
            get
            {
                body = selectedInstance.CelestialBody;
                return Vector3.ProjectOnPlane(body.transform.up, upVector).normalized;
            }
        }


        /// <summary>
        /// the up vector at the static's current position
        /// </summary>
        private Vector3 upVector
        {
            get
            {
                body = selectedInstance.CelestialBody;
                return (selectedInstance.position - body.transform.position).normalized;
            }
        }


        private void UpdateVectors()
        {
            if (selectedInstance == null)
            {
                return;
            }

            cameraDistance = Vector3.Distance(selectedInstance.position, FlightCamera.fetch.transform.position) / 4;

            Transform reference = (referenceSystem == Space.World) ? selectedInstance.groupCenter.gameObject.transform : selectedInstance.transform;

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


        private void SetupVectors()
        {
            fwdVR.Color = new Color(0, 0, 1);
            fwdVR.Vector = selectedInstance.groupCenter.gameObject.transform.forward;
            fwdVR.Scale = 30d;
            fwdVR.Start = vectorDrawPosition;
            fwdVR.SetLabel("forward");
            fwdVR.Width = 0.01d;
            fwdVR.SetLayer(5);

            upVR.Color = new Color(0, 1, 0);
            upVR.Vector = selectedInstance.groupCenter.gameObject.transform.up;
            upVR.Scale = 30d;
            upVR.Start = vectorDrawPosition;
            upVR.SetLabel("up");
            upVR.Width = 0.01d;

            rightVR.Color = new Color(1, 0, 0);
            rightVR.Vector = selectedInstance.groupCenter.gameObject.transform.right;
            rightVR.Scale = 30d;
            rightVR.Start = vectorDrawPosition;
            rightVR.SetLabel("right");
            rightVR.Width = 0.01d;
        }


        private void CloseVectors()
        {
            fwdVR.SetShow(false);
            upVR.SetShow(false);
            rightVR.SetShow(false);
        }


        internal void SetRotation(float increment)
        {
            selectedInstance.transform.Rotate(Vector3.up, increment);
            SnapHeading();
            ApplySettings();
        }


        /// <summary>The heading relative to the group, to the nearest multiple of the mod's heading step</summary>
        private void SnapHeading()
        {
            if (!HeadingSteps || selectedInstance == null)
            {
                return;
            }
            Vector3 angles = selectedInstance.transform.localEulerAngles;
            angles.y = Mathf.Round(angles.y / options.headingStep) * options.headingStep;
            selectedInstance.transform.localEulerAngles = angles;
        }


        /// <summary>The position, snapped by the mod (in the group's local frame)</summary>
        private void SnapPosition()
        {
            if (options?.snapPosition == null || selectedInstance == null)
            {
                return;
            }
            selectedInstance.transform.localPosition = options.snapPosition(selectedInstance, selectedInstance.transform.localPosition);
        }


        internal void SetTransform(Vector3 direction)
        {
            direction = direction / selectedInstance.ModelScale;
            if (referenceSystem == Space.World)
            {
                selectedInstance.transform.localPosition += direction;
            }
            else
            {
                if (direction.y == 0)
                {
                    float oldY = selectedInstance.transform.localPosition.y;
                    selectedInstance.transform.Translate(direction);
                    Vector3 newPos = selectedInstance.transform.localPosition;
                    selectedInstance.transform.localPosition = new Vector3(newPos.x, oldY, newPos.z);
                }
                else
                {
                    selectedInstance.transform.localPosition += direction;
                }
            }
            ApplySettings();
        }


        internal void ApplySettings()
        {
            SnapPosition();
            selectedInstance.Update();
            UpdateGizmo();
            if (history != null && IsOpen())
            {
                history.Poll();
            }
        }


        private void SetHeading(string text)
        {
            float target;
            if (!TryParseFloat(text, out target) || Math.Abs(target - Math.Round(heading, 2)) < 0.001)
            {
                return;
            }
            SetRotation(target - heading);
        }


        private void SnapToTerrain()
        {
            Vector3 pos = selectedInstance.CelestialBody.GetWorldSurfacePosition(selectedInstance.RefLatitude, selectedInstance.RefLongitude, selectedInstance.surfaceHeight);
            selectedInstance.transform.position = pos;
            ApplySettings();
        }


        private void MoveToStart()
        {
            selectedInstance.transform.position = selectedInstance.CelestialBody.GetWorldSurfacePosition(startLatitude, startLongitude, startAltitude);
            ApplySettings();
        }


        private void ConfirmDestroy()
        {
            if (selectedInstance == null)
            {
                return;
            }
            PopupDialog.SpawnPopupDialog(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new MultiOptionDialog("KKConfirmDestroyPlacement", "Remove " + selectedInstance.model.title + "?",
                    "Remove static", HighLogic.UISkin,
                    new DialogGUIButton("Remove", DeleteInstance, true),
                    new DialogGUIButton("Cancel", delegate { }, true)),
                false, HighLogic.UISkin);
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
        /// The editor keys (called every frame from KerbalKonstructs.Update; the ship controls are locked while a
        /// static is selected). Ignored while typing in a text field.
        /// </summary>
        public void CheckEditorKeys()
        {
            if (selectedInstance == null || !IsOpen() || IsTyping())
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
            // with the mod's steps, one step per key press; otherwise while the key is held
            Func<KeyCode, bool> moveKey = MoveSteps ? (Func<KeyCode, bool>)Input.GetKeyDown : Input.GetKey;
            Func<KeyCode, bool> turnKey = HeadingSteps ? (Func<KeyCode, bool>)Input.GetKeyDown : Input.GetKey;
            if (moveKey(KeyCode.W))
            {
                SetTransform(Vector3.forward * MoveStep);
            }
            if (moveKey(KeyCode.S))
            {
                SetTransform(Vector3.back * MoveStep);
            }
            if (moveKey(KeyCode.D))
            {
                SetTransform(Vector3.right * MoveStep);
            }
            if (moveKey(KeyCode.A))
            {
                SetTransform(Vector3.left * MoveStep);
            }
            if (turnKey(KeyCode.E))
            {
                SetRotation(TurnStep);
            }
            if (turnKey(KeyCode.Q))
            {
                SetRotation(-TurnStep);
            }
            if (Input.GetKeyDown(KeyCode.F))
            {
                SetReference((referenceSystem == Space.Self) ? Space.World : Space.Self);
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


        private void SetupGizmo()
        {
            Quaternion moveRotation = (referenceSystem == Space.World) ? selectedInstance.transform.localRotation : Quaternion.identity;
            // move or rotate (the tool of the editor bar); placing turns the static around its up axis only
            EditorGizmo.SetupGizmo(selectedInstance.gameObject, moveRotation, OnMoveCB, WhenMovedCB, OnRotateCB, OnRotatedCB, true,
                delegate { if (IsOpen() && selectedInstance != null) { UpdateGizmo(); } });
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


        internal void OnMoveCB(Vector3 vector)
        {
            selectedInstance.transform.position = EditorGizmo.moveGizmo.transform.position;
            // jumps from cell to cell while dragging
            SnapPosition();
        }


        internal void WhenMovedCB(Vector3 vector)
        {
            ApplySettings();
        }


        internal void OnRotateCB(Quaternion rotation)
        {
            if (EditorGizmo.rotateGizmo != null)
            {
                selectedInstance.transform.rotation = rotation * EditorGizmo.rotateGizmo.HostRot0;
                SnapHeading();
            }
        }


        internal void OnRotatedCB(Quaternion rotation)
        {
            OnRotateCB(rotation);
            ApplySettings();
        }

        #endregion
    }
}
