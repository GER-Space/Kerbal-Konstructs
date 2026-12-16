using KerbalKonstructs.UI;
using KerbalKonstructs.UI2;
using KerbalKonstructs.Utilities;
using UnityEngine;

namespace KerbalKonstructs.Core
{
    internal static class KKEditorLogic
    {

        private static MainEditorMode currentMode = MainEditorMode.Instance;


        internal enum MainEditorMode
        {
            Instance,
            Group,
            Terrain
        }


        internal static MainEditorMode CurrentMode => currentMode;


        /// <summary>
        /// True while the editor (the Editor Mode toolbar, Ctrl+K) is open.
        /// Editor windows use this to decide whether they may stay open.
        /// </summary>
        internal static bool IsEditorOpen()
        {
            return EditorModeSelector.IsOpen();
        }


        /// <summary>
        /// True while the editor (Ctrl+K) or the career toolbar (Ctrl+L, debug mode) is open: windows both use (the
        /// group selector, the group markers) stay open with either.
        /// </summary>
        internal static bool IsAnyEditorOpen()
        {
            return EditorModeSelector.IsOpen() || CareerToolbar.IsOpen();
        }

        internal static string GetMainMode()
        {
            return currentMode.ToString();
        }

        // how often the groups near the vessel are looked up again (seconds)
        private const float groupCheckInterval = 1f;
        private static float lastGroupCheck = -100f;
        private static bool hasLocalGroup = false;


        /// <summary>
        /// Whether there is a group near the vessel (within KerbalKonstructs.localGroupRange). Looked up at most once per
        /// second, or right away with forceCheck.
        /// </summary>
        internal static bool HasLocalGroup(bool forceCheck = false)
        {
            if (forceCheck || Time.unscaledTime - lastGroupCheck > groupCheckInterval)
            {
                lastGroupCheck = Time.unscaledTime;
                StaticsEditorGUI.ResetLocalGroupList();
                GroupCenter[] groups = StaticsEditorGUI.LocalGroups;
                hasLocalGroup = (groups != null && groups.Length > 0);
            }
            return hasLocalGroup;
        }


        /// <summary>
        /// The Instance and Terrain Editors need a group nearby; the Group Editor is always available
        /// </summary>
        internal static bool IsModeAvailable(MainEditorMode mode)
        {
            return (mode == MainEditorMode.Group || HasLocalGroup());
        }


        /// <summary>
        /// Switches to the Group Editor when the current editor needs a group and there is none nearby
        /// (opening the editor, flying away, deleting the last group). editorIsOpen: also switch the toolbars.
        /// </summary>
        internal static void SelectAvailableMode(bool editorIsOpen)
        {
            if (IsModeAvailable(currentMode))
            {
                return;
            }
            if (editorIsOpen)
            {
                CloseCurrentEditor();
            }
            currentMode = MainEditorMode.Group;
            if (editorIsOpen)
            {
                OpenCurrentToolbar();
            }
            MiscUtils.HUDMessage("No group nearby: create or place a group first", 5, 0);
        }


        internal static void SetMainMode(MainEditorMode newMode)
        {
            if (!IsModeAvailable(newMode))
            {
                MiscUtils.HUDMessage("No group nearby: create or place a group first", 5, 0);
                return;
            }
            if (currentMode != newMode)
            {
                CloseCurrentEditor();
                currentMode = newMode;
                OpenCurrentToolbar();
            }

        }


        internal static void OpenCurrentToolbar()
        {
            switch (currentMode)
            {
                case MainEditorMode.Instance:
                    InstanceEditorToolbar.Open();
                    break;

                case MainEditorMode.Group:
                    GroupEditorToolbar.Open();
                    break;

                case MainEditorMode.Terrain:
                    TerrainEditorToolbar.Open();
                    break;
                default:
                    Log.UserError("Not implemented");
                    break;
            }
        }

        internal static void CloseCurrentEditor()
        {
            switch (currentMode)
            {
                case MainEditorMode.Instance:
                    InstanceEditorToolbar.Close();
                    break;

                case MainEditorMode.Group:
                    GroupEditorToolbar.Close();
                    break;

                case MainEditorMode.Terrain:
                    TerrainEditorToolbar.Close();
                    break;
                default:
                    Log.UserError("Not implemented");
                    break;
            }
        }



    }
}
