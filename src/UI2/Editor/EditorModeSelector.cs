using KerbalKonstructs.Core;
using KerbalKonstructs.UI;
using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using KerbalKonstructs.Addons;

namespace KerbalKonstructs.UI2
{
    class EditorModeSelector
    {
        internal static PopupDialog dialog;
        internal static MultiOptionDialog optionDialog;
        internal static List<DialogGUIBase> content;

        internal static string windowName = "ModeSelector";
        internal static string windowMessage = null;
        internal static string windowTitle = "Editor Mode";

        internal static Rect windowRect;

        // the window is as wide as its buttons: one per editor mode, the gizmo tools (move, rotate, angle snap),
        // Save and Export, with a gap between the groups
        private const float buttonSpacing = 4f;
        private const float groupGap = 10f;
        private const float windowPadding = 28f;
        private static int buttonCount = Enum.GetValues(typeof(KKEditorLogic.MainEditorMode)).Length + 3 + 2;
        internal static float windowWidth = buttonCount * buttonSize + (buttonCount - 1 + 2) * buttonSpacing + 2 * groupGap + windowPadding;
        internal static float windowHeight = 50f;

        internal static bool showTitle = false;

        private const float buttonSize = 48f;

        private static Dictionary<KKEditorLogic.MainEditorMode, UIStyle> modeStyles = null;
        private static UIStyle saveStyle = null;
        private static UIStyle exportStyle = null;
        private static UIStyle moveStyle = null;
        private static UIStyle rotateStyle = null;
        private static UIStyle snapOnStyle = null;
        private static UIStyle snapOffStyle = null;

        // the angle snap button shows the state with its icon: rebuilt in the next frame after a change
        private static bool rebuildPending = false;


        /// <summary>
        /// Icon file (in KerbalKonstructs/Assets) for each editor mode
        /// </summary>
        private static string GetIconName(KKEditorLogic.MainEditorMode mode)
        {
            switch (mode)
            {
                case KKEditorLogic.MainEditorMode.Instance:
                    return "KerbalKonstructs/Assets/editorModeInstance";
                case KKEditorLogic.MainEditorMode.Group:
                    return "KerbalKonstructs/Assets/editorModeGroup";
                case KKEditorLogic.MainEditorMode.Terrain:
                    return "KerbalKonstructs/Assets/editorModeTerrain";
                default:
                    return null;
            }
        }


        /// <summary>
        /// Mouse-over text for each editor mode
        /// </summary>
        private static string GetTooltip(KKEditorLogic.MainEditorMode mode)
        {
            switch (mode)
            {
                case KKEditorLogic.MainEditorMode.Instance:
                    return "Instance Editor: place, move and edit single statics";
                case KKEditorLogic.MainEditorMode.Group:
                    return "Group Editor: create, move and edit groups of statics";
                case KKEditorLogic.MainEditorMode.Terrain:
                    return "Terrain Editor: edit map decals and the terrain";
                default:
                    return mode.ToString();
            }
        }


        /// <summary>
        /// Builds one button style per icon. The icon images contain the whole button
        /// (plate + glyph) for each state, so the default button skin can't replace them on hover.
        /// </summary>
        private static void LoadIcons()
        {
            if (modeStyles != null)
            {
                return;
            }
            modeStyles = new Dictionary<KKEditorLogic.MainEditorMode, UIStyle>();
            foreach (KKEditorLogic.MainEditorMode mode in Enum.GetValues(typeof(KKEditorLogic.MainEditorMode)))
            {
                string iconName = GetIconName(mode);
                UIStyle style = (iconName == null) ? null : KKStyle.CreateIconButtonStyle(iconName);
                if (style != null)
                {
                    modeStyles.Add(mode, style);
                }
            }
            saveStyle = KKStyle.CreateIconButtonStyle("KerbalKonstructs/Assets/editorModeSave");
            exportStyle = KKStyle.CreateIconButtonStyle("KerbalKonstructs/Assets/editorModeExport");
            moveStyle = KKStyle.CreateIconButtonStyle("KerbalKonstructs/Assets/editorModeMove");
            rotateStyle = KKStyle.CreateIconButtonStyle("KerbalKonstructs/Assets/editorModeRotate");
            snapOnStyle = KKStyle.CreateIconButtonStyle("KerbalKonstructs/Assets/editorModeSnapOn");
            snapOffStyle = KKStyle.CreateIconButtonStyle("KerbalKonstructs/Assets/editorModeSnapOff");
        }


        internal static void CreateContent()
        {
            LoadIcons();

            List<DialogGUIBase> buttons = new List<DialogGUIBase>();

            foreach (KKEditorLogic.MainEditorMode mode in Enum.GetValues(typeof(KKEditorLogic.MainEditorMode)))
            {
                // local copy for the delegates
                KKEditorLogic.MainEditorMode thisMode = mode;
                DialogGUIButton button;

                if (modeStyles.ContainsKey(thisMode))
                {
                    button = KKStyle.IconButton(modeStyles[thisMode], delegate { KKEditorLogic.SetMainMode(thisMode); }, buttonSize, buttonSize);
                }
                else
                {
                    // fallback if the icon is missing
                    button = new DialogGUIButton(thisMode.ToString(), delegate { KKEditorLogic.SetMainMode(thisMode); }, buttonSize, buttonSize, false);
                }

                // the button of the active mode is disabled; editors that need a group are dimmed without one nearby
                button.OptionInteractableCondition = () => CheckMode(thisMode);
                button.tooltipText = GetTooltip(thisMode);
                if (thisMode != KKEditorLogic.MainEditorMode.Group)
                {
                    button.tooltipText += " (needs a group nearby)";
                    KKControls.DimWhen(button, () => !KKEditorLogic.IsModeAvailable(thisMode));
                }

                buttons.Add(button);
            }

            // the gizmo tools, like in the VAB / SPH: move (offset), rotate and angle snap
            buttons.Add(new DialogGUISpace(groupGap));
            DialogGUIButton moveButton = IconOrText(moveStyle, "Move", delegate { EditorGizmo.SetTool(EditorGizmo.Tool.Move); });
            moveButton.OptionInteractableCondition = () => EditorGizmo.tool != EditorGizmo.Tool.Move;
            moveButton.tooltipText = "Move tool: the gizmo moves the selection [" + KeyName(GameSettings.Editor_modeOffset) + "]";
            buttons.Add(moveButton);
            DialogGUIButton rotateButton = IconOrText(rotateStyle, "Rotate", delegate { EditorGizmo.SetTool(EditorGizmo.Tool.Rotate); });
            rotateButton.OptionInteractableCondition = () => EditorGizmo.tool != EditorGizmo.Tool.Rotate;
            rotateButton.tooltipText = "Rotate tool: the gizmo turns the selection (groups and map decals: their heading) [" + KeyName(GameSettings.Editor_modeRotate) + "]";
            buttons.Add(rotateButton);
            DialogGUIButton snapButton = IconOrText(EditorGizmo.angleSnap ? snapOnStyle : snapOffStyle, EditorGizmo.angleSnap ? "Snap" : "Free", ToggleAngleSnap);
            snapButton.tooltipText = (EditorGizmo.angleSnap ? "Angle snap is on: the rotate gizmo turns in 15° steps (5° with " + KeyName(GameSettings.Editor_fineTweak) + ")" : "Angle snap is off: the rotate gizmo turns freely")
                + " [" + KeyName(GameSettings.Editor_toggleAngleSnap) + "]";
            buttons.Add(snapButton);
            buttons.Add(new DialogGUISpace(groupGap));

            // "save all" button
            DialogGUIButton saveButton;
            if (saveStyle != null)
            {
                saveButton = KKStyle.IconButton(saveStyle, SaveAll, buttonSize, buttonSize);
            }
            else
            {
                saveButton = new DialogGUIButton("Save", SaveAll, buttonSize, buttonSize, false);
            }
            saveButton.tooltipText = "Save all: save all statics, groups and map decals to disk";
            buttons.Add(saveButton);

            // "export all" button (was in the old Statics Editor)
            DialogGUIButton exportButton;
            if (exportStyle != null)
            {
                exportButton = KKStyle.IconButton(exportStyle, ExportAll, buttonSize, buttonSize);
            }
            else
            {
                exportButton = new DialogGUIButton("Export", ExportAll, buttonSize, buttonSize, false);
            }
            exportButton.tooltipText = "Export all: export all groups and map decals into zip files";
            buttons.Add(exportButton);

            content.Add(new DialogGUIHorizontalLayout(false, false, buttonSpacing, new RectOffset(), TextAnchor.MiddleCenter, buttons.ToArray()));
        }


        private static DialogGUIButton IconOrText(UIStyle style, string text, Callback action)
        {
            return (style != null) ? KKStyle.IconButton(style, action, buttonSize, buttonSize) : new DialogGUIButton(text, action, buttonSize, buttonSize, false);
        }


        private static string KeyName(KeyBinding binding)
        {
            return (binding != null && binding.primary != null) ? binding.primary.ToString() : "-";
        }


        internal static void ToggleAngleSnap()
        {
            EditorGizmo.SetAngleSnap(!EditorGizmo.angleSnap);
            MiscUtils.HUDMessage(EditorGizmo.angleSnap ? "Angle snap on" : "Angle snap off", 2, 2);
            rebuildPending = true;
        }


        /// <summary>
        /// The keys of the VAB / SPH tools (as set in KSP's settings): move, rotate, angle snap. Called every frame
        /// in flight; ignored while typing or without the editor.
        /// </summary>
        internal static void CheckToolKeys()
        {
            if (dialog == null || KKEditorWindow.IsTyping())
            {
                return;
            }
            if (GameSettings.Editor_modeOffset.GetKeyDown(true))
            {
                EditorGizmo.SetTool(EditorGizmo.Tool.Move);
            }
            else if (GameSettings.Editor_modeRotate.GetKeyDown(true))
            {
                EditorGizmo.SetTool(EditorGizmo.Tool.Rotate);
            }
            else if (GameSettings.Editor_toggleAngleSnap.GetKeyDown(true))
            {
                ToggleAngleSnap();
            }
        }


        /// <summary>
        /// Builds the window again at its place (without leaving the editor)
        /// </summary>
        private static void Rebuild()
        {
            if (dialog == null)
            {
                return;
            }
            WindowManager2.SavePosition(dialog);
            dialog.Dismiss();
            dialog = null;
            content = new List<DialogGUIBase>();
            KKTitle();
            CreateContent();
            CreateMultiOptionDialog();
            CreatePopUp();
        }


        internal static void SaveAll()
        {
            KerbalKonstructs.instance.SaveObjects();
            MiscUtils.HUDMessage("All statics, groups and map decals saved", 5, 0);
        }


        /// <summary>
        /// Closes the editor; with unsaved changes it asks first: save all and close, close (the changes stay in the
        /// game until they are saved or KSP is closed) or keep editing
        /// </summary>
        internal static void CloseAndAskToSave()
        {
            string unsaved = UnsavedText();
            if (unsaved == null)
            {
                Close();
                return;
            }
            PopupDialog.SpawnPopupDialog(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new MultiOptionDialog("KKUnsavedChanges",
                    unsaved + " have unsaved changes. Without saving they stay in the game until KSP is closed, but are not written to disk.",
                    "Unsaved changes", HighLogic.UISkin,
                    new DialogGUIButton("Save all and close", delegate { SaveAll(); Close(); }, true),
                    new DialogGUIButton("Close without saving", delegate { Close(); }, true),
                    new DialogGUIButton("Keep editing", delegate { }, true)),
                false, HighLogic.UISkin);
        }


        /// <summary>
        /// "2 statics and 1 map decal", or null without unsaved changes
        /// </summary>
        private static string UnsavedText()
        {
            List<string> parts = new List<string>();
            AddCount(parts, InstanceEditor.UnsavedCount, "static", "statics");
            AddCount(parts, GroupEditor.UnsavedCount, "group", "groups");
            AddCount(parts, TerrainEditor.UnsavedCount, "map decal", "map decals");
            if (parts.Count == 0)
            {
                return null;
            }
            if (parts.Count == 1)
            {
                return parts[0];
            }
            return string.Join(", ", parts.GetRange(0, parts.Count - 1).ToArray()) + " and " + parts[parts.Count - 1];
        }


        private static void AddCount(List<string> parts, int count, string one, string many)
        {
            if (count > 0)
            {
                parts.Add(count + " " + (count == 1 ? one : many));
            }
        }


        internal static void ExportAll()
        {
            ConfigParser.ExportAll();
            MiscUtils.HUDMessage("Exported all groups and map decals to GameData/KerbalKonstructs/ExportedInstances", 5, 0);
        }


        internal static bool CheckMode(KKEditorLogic.MainEditorMode mode)
        {
            return (KKEditorLogic.CurrentMode != mode);
        }


        internal static void KKTitle()
        {
            content.Add(new DialogGUIHorizontalLayout(
                new DialogGUILabel("-KK-", KKStyle.windowTitle),
                new DialogGUIFlexibleSpace(),

                new DialogGUILabel(windowTitle, KKStyle.windowTitle),
                new DialogGUIFlexibleSpace(),
                new DialogGUIButton("X", delegate { CloseAndAskToSave(); }, 21f, 21.0f, true, KKStyle.DeadButtonRed)

                ));
        }


        internal static void CreateMultiOptionDialog()
        {
            windowRect = new Rect(WindowManager2.GetPosition(windowName), new Vector2(windowWidth, windowHeight));
            optionDialog = new MultiOptionDialog(windowName, windowMessage, windowTitle, null, windowRect, content.ToArray());
            // leave the Instance / Terrain Editor when there is no group nearby anymore
            optionDialog.OnUpdate += delegate
            {
                if (rebuildPending)
                {
                    rebuildPending = false;
                    Rebuild();
                    return;
                }
                KKEditorLogic.SelectAvailableMode(true);
            };
        }


        internal static void CreatePopUp()
        {
            dialog = PopupDialog.SpawnPopupDialog(new Vector2(0.5f, 0.5f),
                   new Vector2(0.5f, 0.5f), optionDialog,
                   false,
                   null, false);
            // allow dragging the window up to the screen border
            KKWindowDrag.Attach(dialog);
            if (!showTitle)
            {
                dialog.gameObject.GetChild("Title").SetActive(false);
            }

            // tooltipText alone doesn't show anything; attach real tooltips to the created buttons
            KKStyle.ApplyIconButtons(content);
            KKStyle.AttachTooltips(content);
            KKControls.ApplyControls(content);

            //if (SDTest.pickerPrefab == null)
            //    return;

            //GameObject obj = GameObject.Instantiate(SDTest.pickerPrefab, Vector3.zero , Quaternion.identity);

            //if (obj == null)
            //    return;

            //obj.transform.SetParent(MainCanvasUtil.MainCanvas.transform);

            //obj.transform.SetParent(KSP.UI.UIMasterController.Instance.dialogCanvas.transform, false);

            //obj.transform.SetAsFirstSibling();
            //obj.SetActive(true);
        }

        internal static void Open()
        {
            //windowRect = new Rect(CreateBesidesMainwindow(), new Vector2(windowWidth, windowHeight));
            // one editor at a time: the career toolbar (Ctrl+L) shares the model list and the editors
            CareerToolbar.Close();
            // without a group nearby the editor starts with the Group Editor
            KKEditorLogic.HasLocalGroup(true);
            KKEditorLogic.SelectAvailableMode(false);

            content = new List<DialogGUIBase>();
            KKTitle();
            CreateContent();
            CreateMultiOptionDialog();
            CreatePopUp();
            KKEditorLogic.OpenCurrentToolbar();

        }


        internal static void Close()
        {
            bool wasOpen = (dialog != null);
            if (dialog != null)
            {
                WindowManager2.SavePosition(dialog);
                dialog.Dismiss();
            }
            dialog = null;

            WindowManager2.SavePresets();

            if (wasOpen)
            {
                // leaving the editor: close the current editor's windows right away
                // and clean up the selection (was StaticsEditorGUI.ToggleEditor / Close)
                KKEditorLogic.CloseCurrentEditor();
                TerrainEditor.Instance.Close();
                KerbalKonstructs.instance.DeletePreviewObject();
                if (KerbalKonstructs.selectedInstance != null)
                {
                    KerbalKonstructs.DeselectObject(true, true);
                }
                StaticsEditorGUI.ClearSnapTarget();
            }
        }


        internal static bool isOpen
        {
            get
            {
                return (dialog != null);
            }
        }

        internal static bool IsOpen()
        {
            return (dialog != null);
        }

        internal static void Toggle()
        {
            if (isOpen)
            {
                Close();
            }
            else
            {
                Open();
            }
        }

    }
}
