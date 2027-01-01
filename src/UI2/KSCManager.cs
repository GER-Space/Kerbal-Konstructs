using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using KerbalKonstructs.Core;
using KerbalKonstructs.Modules.Career;
using UnityEngine;
using UnityEngine.UI;

namespace KerbalKonstructs.UI2
{
    /// <summary>
    /// The Base Manager's Space Center menu ("Action from the KSC"). A KKWindowFrame: position, title bar, dragging and
    /// the control lock come from the frame.
    /// </summary>
    internal class KSCManager
    {
        private static readonly KKWindowFrame frame = new KKWindowFrame(new WindowSpec
        {
            Name = "KSCManager",
            Title = "Kerbal Konstructs Base Manager",
            Width = 250f,
            MinHeight = 200f,
            ControlLock = "KK_KSC",
        }, CreateContent);


        internal static PopupDialog dialog => frame.Dialog;

        internal static bool isOpen => frame.IsOpen;


        private static void CreateContent(List<DialogGUIBase> content)
        {
            content.Add(new DialogGUILabel("Action from the KSC", HighLogic.UISkin.label));
            content.Add(new DialogGUIButton("Show Stored Vessels", delegate { HangarKSCGUI.Open(); } , HangarKSCGUI.IsClosed, false));
            content.Add(new DialogGUIButton("Repair All Buildings", RepairAllBuildings, 140.0f, 30.0f, true));
            DialogGUIButton resetButton = new DialogGUIButton("Reset Window Positions", ResetWindowPositions, 140.0f, 30.0f, false);
            resetButton.tooltipText = "All Kerbal Konstructs windows go back to their default positions";
            content.Add(resetButton);
            AddBrokenEntries(content);
            AddBuiltinSiteView(content);
            content.Add(new DialogGUIButton("Close", delegate { Close(); }, 140.0f, 30.0f, false));
        }


        /// <summary>
        /// Debug mode, in the Space Center scene: the number of save game entries KK can't use, and their window
        /// </summary>
        private static void AddBrokenEntries(List<DialogGUIBase> content)
        {
            if (!KerbalKonstructs.instance.debugMode || HighLogic.LoadedScene != GameScenes.SPACECENTER)
            {
                return;
            }
            DialogGUIButton button = new DialogGUIButton("Broken Save Entries: " + BrokenSaveEntries.Count, BrokenEntriesWindow.Open, 140.0f, 30.0f, false);
            button.tooltipText = "Entries of the save game that KK can't use, e.g. of a mod that was removed: shows and deletes them";
            content.Add(button);
        }


        /// <summary>
        /// Debug mode, in the Space Center scene at a built-in site (KSC2, Making History's sites): its camera view and
        /// preview, which ship with KK (see BuiltinSiteViews), from the Space Center camera
        /// </summary>
        private static void AddBuiltinSiteView(List<DialogGUIBase> content)
        {
            KKLaunchSite site = SiteCameraView.placedSite;
            if (!KerbalKonstructs.instance.debugMode || HighLogic.LoadedScene != GameScenes.SPACECENTER || !BuiltinSiteViews.IsBuiltin(site))
            {
                return;
            }
            content.Add(new DialogGUILabel(delegate { return "View of " + site.LaunchSiteName + ": " + (SiteCameraView.HasSavedView(site) ? "saved" : "automatic"); }, KKStyle.whiteLabel));

            DialogGUIButton saveButton = new DialogGUIButton("Save View", delegate
            {
                bool saved = BuiltinSiteViews.SaveView(site);
                MiscUtils.HUDMessage(saved ? "View and preview of " + site.LaunchSiteName + " saved in KerbalKonstructs/BuiltinSites" : "Could not save the view of " + site.LaunchSiteName, 10, 2);
            }, 140.0f, 30.0f, false);
            saveButton.tooltipText = "The camera's current view becomes the site's Space Center view, with a preview image (KerbalKonstructs/BuiltinSites)";
            content.Add(saveButton);

            DialogGUIButton showButton = new DialogGUIButton("Go to View", delegate { PlaceAtSite(site); }, 140.0f, 30.0f, false);
            showButton.tooltipText = "The camera back at the site's view (saved, or the automatic one)";
            content.Add(showButton);

            DialogGUIButton clearButton = new DialogGUIButton("Clear View", delegate
            {
                BuiltinSiteViews.ClearView(site);
                PlaceAtSite(site);
            }, delegate { return SiteCameraView.HasSavedView(site); }, 140.0f, 30.0f, false);
            clearButton.tooltipText = "Removes the saved view and preview: the site gets the automatic view";
            content.Add(clearButton);
        }


        private static void PlaceAtSite(KKLaunchSite site)
        {
            SpaceCenterCamera2 camera = CameraController.GetSceneSpaceCenterCam();
            if (camera != null)
            {
                SiteCameraView.PlaceAtSite(camera, site);
            }
        }


        internal static void Open()
        {
            frame.Open();
        }


        internal static void Close()
        {
            frame.Close();
        }


        internal static void ReloadLater()
        {
            frame.ReloadLater();
        }


        internal static bool IsOpen()
        {
            return frame.IsOpen;
        }


        internal static void Toggle()
        {
            frame.Toggle();
        }


        /// <summary>
        /// Forgets the saved positions of all KK windows; the open ones move to their default positions
        /// </summary>
        internal static void ResetWindowPositions()
        {
            WindowManager2.ResetPositions();
            MiscUtils.HUDMessage("Window positions reset: windows are at their default positions", 10, 2);
        }


        internal static void RepairAllBuildings()
        {
            foreach (StaticInstance instance in StaticDatabase.allStaticInstances)
            {
                foreach (DestructibleBuilding building in instance.transform.gameObject.GetComponentsInChildren<DestructibleBuilding>(true))
                {
                    if (building.IsDestroyed)
                    {
                        //building.RepairCost = 0;
                        //building.Repair();
                        building.Reset();
                        // reactivate the Building Spawn if the building was active before
                        if (instance.isActive)
                        {
                            instance.Activate();
                        }
                        instance.isDestroyed = false;
                    }
                }
            }
            InputLockManager.RemoveControlLock("KK_KSC");
        }


    }
}
