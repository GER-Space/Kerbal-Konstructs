using KerbalKonstructs.Core;
using KerbalKonstructs.UI;
using System;

namespace KerbalKonstructs.UI2
{
    /// <summary>
    /// The instance editor mode: opening it shows the Instances window (InstanceList: Spawn New, search and the
    /// statics nearby), closing it closes that window, the model list, the instance editor and the preview.
    /// (It had a window of its own with "Spawn New" and "Local Instances"; both are in the Instances window now.)
    /// </summary>
    class InstanceEditorToolbar
    {
        private static bool active = false;

        internal static void Open()
        {
            KKStyle.Init();
            active = true;
            ConfigUtil.CreateNewInstanceDirIfNeeded();
            StaticsEditorGUI.ResetLocalGroupList();
            InstanceList.Open();
        }


        internal static void Close()
        {
            active = false;
            // leaving the instance editor closes its windows
            InstanceList.Close();
            ModelList.Close();
            InstanceEditor.instance.Close();
            KerbalKonstructs.instance.DeletePreviewObject();
        }


        internal static bool isOpen
        {
            get
            {
                return active;
            }
        }

        internal static bool IsOpen()
        {
            return active;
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
