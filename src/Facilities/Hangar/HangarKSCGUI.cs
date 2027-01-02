using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using KerbalKonstructs.Core;
using UnityEngine;
using UnityEngine.UI;

namespace KerbalKonstructs.UI2
{
    internal class HangarKSCGUI
    {

        internal static PopupDialog dialog;
        internal static MultiOptionDialog optionDialog;
        internal static List<DialogGUIBase> content;

        internal static string windowName = "KSCHangar";
        internal static string windowMessage = null;
        internal static string windowTitle = "All stored Vessels";

        internal static Rect windowRect;

        internal static float windowWidth = 720;
        internal static float windowHeight = 200f;

        internal static bool showTitle = false;
        internal static bool showKKTitle = true;
        internal static bool isModal = false;


        internal static bool setToParent = false;

        internal static bool checkForParent = false;
        internal static Func<bool> parentWindow = KSCManager.IsOpen;


        internal static bool useFromFlight = false;

        private static ProtoVessel selectedVessel = null;

        private static int selectedSeat = -1;
        private static ProtoPartSnapshot selectedPart = null;

        private static DialogGUIScrollList seatList;
        private static DialogGUIScrollList availableCrewList;

        private static Modules.Hangar.StoredVessel selectedStoredVessel;
        private static Modules.Hangar selectedHangar;
        internal static StaticInstance selectedFacility;


        internal static void CreateContent()
        {
            content.Add(new DialogGUILabel("SpaceCenter,   VesselName", KKStyle.whiteLabel));
            content.Add(vesselList);
            content.Add(new DialogGUILabel(delegate { string text = (selectedVessel == null) ? "none " : "Selected Vessel: " + selectedVessel.vesselName ;  return text; }, KKStyle.whiteLabel)); ;
            content.Add( new DialogGUIHorizontalLayout( seatList, availableCrewList));
            content.Add(
                new DialogGUIHorizontalLayout(
                new DialogGUIButton("Close", delegate { Close(); }, 80, 25, false),
                new DialogGUIFlexibleSpace(),
                new DialogGUIButton("Launch Vessel", LaunchVessel, delegate { return selectedVessel != null; }, 120, 25, false)
                )) ;
        }


        internal static void KKTitle()
        {
            if (!showKKTitle)
            {
                return;
            }
            content.Add(new DialogGUIHorizontalLayout(
                new DialogGUILabel("-KK-", KKStyle.windowTitle),
                new DialogGUIFlexibleSpace(),

                new DialogGUILabel(windowTitle, KKStyle.windowTitle),
                new DialogGUIFlexibleSpace(),
                new DialogGUIButton("X", delegate { Close(); }, 21f, 21.0f, true, KKStyle.DeadButtonRed)

                ));
        }



        internal static DialogGUIScrollList vesselList
        {
            get
            {
                List<DialogGUIBase> list = new List<DialogGUIBase>();
                list.Add(new DialogGUIContentSizer(ContentSizeFitter.FitMode.Unconstrained, ContentSizeFitter.FitMode.PreferredSize, true));
                list.Add(new DialogGUIFlexibleSpace());
                //list.Add(new DialogGUIButton("Default", delegate { SetVariant(null);}, 140.0f, 30.0f, true));

                StaticInstance[] allInstances = StaticDatabase.allStaticInstances;

                if (useFromFlight && selectedFacility != null)
                {
                    allInstances = new StaticInstance[] { selectedFacility };
                }


                foreach (var staticInstance in allInstances )
                {
                    if (!staticInstance.hasFacilities || staticInstance.facilityType != Modules.KKFacilityType.Hangar)
                    {
                        continue;
                    }

                    Modules.Hangar hangar = staticInstance.GetFacility(Modules.KKFacilityType.Hangar) as Modules.Hangar;
                    foreach (Modules.Hangar.StoredVessel storedVessel in hangar.storedVessels)
                    {
                        Modules.Hangar.StoredVessel vessel = storedVessel;
                        list.Add(new DialogGUIHorizontalLayout(
                            new DialogGUILabel(staticInstance.groupCenterName, KKStyle.whiteLabel) ,
                            new DialogGUIFlexibleSpace(),
                            new DialogGUILabel(vessel.vesselName),
                            new DialogGUIFlexibleSpace(),
                            new DialogGUIButton("Select", delegate { SelectVessel(vessel, hangar); }, delegate { if (selectedVessel == null) { return true; } return selectedVessel.vesselID != vessel.uuid; }  , 60.0f, 23.0f, false))
                            );
                    }
                }
                list.Add(new DialogGUIFlexibleSpace());
                var layout = new DialogGUIVerticalLayout(10, 100, 4, new RectOffset(6, 24, 10, 10), TextAnchor.MiddleLeft, list.ToArray());
                var scroll = new DialogGUIScrollList(new Vector2(350, 200), new Vector2(330, 23f * list.Count-2), false, true, layout);

                // rreset that for next time
                useFromFlight = false;

                return scroll;

            }
        }


        internal static void CreateSeatList()
        {
            List<DialogGUIBase> list = new List<DialogGUIBase>();
            list.Add(new DialogGUIContentSizer(ContentSizeFitter.FitMode.Unconstrained, ContentSizeFitter.FitMode.PreferredSize, true));
            list.Add(new DialogGUIFlexibleSpace());
            //list.Add(new DialogGUIButton("Default", delegate { SetVariant(null);}, 140.0f, 30.0f, true));

            if (selectedVessel != null)
            {
                foreach (ProtoPartSnapshot protoPart0 in selectedVessel.protoPartSnapshots)
                {
                    ProtoPartSnapshot protoPart = protoPart0;
                    if (protoPart.partPrefab == null)
                    {
                        continue;
                    }

                    Part myPart = protoPart.partPrefab;
                    int seatCount = myPart.CrewCapacity;

                    if (seatCount > 0)
                    {
                        list.Add(new DialogGUIHorizontalLayout(
                            new DialogGUILabel(myPart.name, KKStyle.defaultLabel),
                            new DialogGUIFlexibleSpace()
                            ));
                        for (int i = 0; i < myPart.CrewCapacity; i++)
                        {
                            int seatNumber = i;                           
                            list.Add(new DialogGUIHorizontalLayout(
                                new DialogGUIFlexibleSpace(),
                                new DialogGUILabel(delegate { return GetCurrentCrewTrait(protoPart, seatNumber); }, KKStyle.whiteLabel),
                                new DialogGUIFlexibleSpace(),
                                new DialogGUILabel(delegate { return GetCurrentCrewExperience(protoPart, seatNumber); }, KKStyle.goldLabel),
                                new DialogGUIFlexibleSpace(),
                                new DialogGUIButton(delegate { return GetCurrentCrewName(protoPart, seatNumber); }, delegate { SelectSeat(protoPart, seatNumber); }, delegate { return ((protoPart != selectedPart) || selectedSeat != seatNumber); }, 140f, 25, false),
                                new DialogGUIButton(" X ", delegate { EmptySeat(protoPart, seatNumber); }, 25, 25, false, KKStyle.DeadButtonRed)
                            ));
                        }

                    }
                }
            }

            list.Add(new DialogGUIFlexibleSpace());
            var layout = new DialogGUIVerticalLayout(10, 100, 4, new RectOffset(6, 24, 10, 10), TextAnchor.MiddleCenter, list.ToArray());
            var scroll = new DialogGUIScrollList(new Vector2(350, 200), new Vector2(330, 23f * list.Count - 2), false, true, layout);

            seatList = scroll;
        }

        internal static void CreateCrewList()
        {
            List<DialogGUIBase> list = new List<DialogGUIBase>();
            list.Add(new DialogGUIContentSizer(ContentSizeFitter.FitMode.Unconstrained, ContentSizeFitter.FitMode.PreferredSize, true));
            list.Add(new DialogGUIFlexibleSpace());
            //list.Add(new DialogGUIButton("Default", delegate { SetVariant(null);}, 140.0f, 30.0f, true));

            //vesselToLaunch.protoVessel.LoadObjects();

            //foreach (ProtoCrewMember protoKerbal in HighLogic.CurrentGame.CrewRoster.Crew)
            //{
            //    Log.Normal(protoKerbal.name + " : " + protoKerbal.trait);

            //}

            foreach (ProtoCrewMember protoKerbal in HighLogic.CurrentGame.CrewRoster.Crew.Where(x => x.rosterStatus == ProtoCrewMember.RosterStatus.Available))
            {
                list.Add(new DialogGUIHorizontalLayout(
                    new DialogGUILabel(delegate { return protoKerbal.trait; }, KKStyle.whiteLabel),
                    new DialogGUIFlexibleSpace(),
                    new DialogGUILabel(delegate { return GetCurrentCrewExperience(protoKerbal); }, KKStyle.goldLabel),
                    new DialogGUIFlexibleSpace(),
                    new DialogGUIButton(delegate { return protoKerbal.name; }, delegate { SeatKerbal(protoKerbal); }, delegate { return (selectedPart != null) && !IsSeated(protoKerbal) && protoKerbal.rosterStatus == ProtoCrewMember.RosterStatus.Available; }, 140f, 25, false))
                );
            }


            list.Add(new DialogGUIFlexibleSpace());
            var layout = new DialogGUIVerticalLayout(10, 100, 4, new RectOffset(6, 24, 10, 10), TextAnchor.MiddleCenter, list.ToArray());
            var scroll = new DialogGUIScrollList(new Vector2(350, 200), new Vector2(330, 23f * list.Count - 2), false, true, layout);
            availableCrewList = scroll;
        }


        internal static void EmptySeat(ProtoPartSnapshot crewPart, int seatNumber)
        {
            foreach (ProtoCrewMember oldCrew in crewPart.protoModuleCrew.Where(x => x.seatIdx == seatNumber).ToArray())
            {
                crewPart.protoModuleCrew.Remove(oldCrew);
                oldCrew.seatIdx = -1;
                crewPart.protoCrewNames.Remove(oldCrew.name);
                selectedVessel.RemoveCrew(oldCrew);
            }
        }


        private static bool IsSeated(ProtoCrewMember crewMember)
        {
            return selectedVessel != null && selectedVessel.GetVesselCrew().Contains(crewMember);
        }


        // The crew is only assigned when the vessel is launched (LaunchVessel): until then it isn't in the game, and KSP
        // takes a kerbal that is assigned but in no vessel for lost
        internal static void SeatKerbal(ProtoCrewMember crewMember)
        {
            foreach (ProtoCrewMember oldCrew in selectedPart.protoModuleCrew.Where(x => x.seatIdx == selectedSeat).ToArray())
            {
                selectedPart.protoModuleCrew.Remove(oldCrew);
                oldCrew.seatIdx = -1;
                selectedPart.protoCrewNames.Remove(oldCrew.name);
                selectedVessel.RemoveCrew(oldCrew);
            }

            crewMember.seatIdx = selectedSeat;
            selectedPart.protoModuleCrew.Add(crewMember);
            selectedPart.protoCrewNames.Add(crewMember.name);
            selectedVessel.AddCrew(crewMember);
        }




        internal static string GetCurrentCrewTrait(ProtoPartSnapshot crewPart, int seatNumber)
        {

            ProtoCrewMember crewMember = crewPart.protoModuleCrew.Where(member => member.seatIdx == seatNumber).FirstOrDefault();

            if (crewMember == null)
            {
                return "none";
            }
            else
            {
                return crewMember.trait;
            }

        }


        internal static string GetCurrentCrewExperience(ProtoCrewMember crewMember)
        {
            if (crewMember == null)
            {
                return "";
            }
            else
            {
                string experienceStars = "";
                for (int i = 1; i <= crewMember.experienceLevel; i++)
                {
                    experienceStars += "* ";
                }

                return experienceStars;
            }
        }

        internal static string GetCurrentCrewExperience(ProtoPartSnapshot crewPart, int seatNumber)
        {
            ProtoCrewMember crewMember = crewPart.protoModuleCrew.Where(member => member.seatIdx == seatNumber).FirstOrDefault();
            if (crewMember == null)
            {
                return "";
            }
            else
            {
                string experienceStars = "";
                for (int i = 1; i <= crewMember.experienceLevel; i++)
                {
                    experienceStars += "* ";
                }

                return experienceStars;
            }
        }


        internal static void SelectSeat(ProtoPartSnapshot crewPart, int seatNumber)
        {
            selectedSeat = seatNumber;
            selectedPart = crewPart;
        }


        internal static string GetCurrentCrewName(ProtoPartSnapshot crewPart, int seatNumber)
        {

            ProtoCrewMember crewMember = crewPart.protoModuleCrew.Where(member => member.seatIdx == seatNumber).FirstOrDefault();

            if (crewMember == null)
            {
                return "select seat";
            }
            else
            {
                return crewMember.name;
            }

        }


        /// <summary>
        /// Shows the seats of a stored vessel for the crew assignment. The vessel stays in the hangar, and isn't in the
        /// game before it is launched (LaunchVessel)
        /// </summary>
        /// <param name="storedVessel"></param>
        /// <param name="hangar"></param>
        internal static void SelectVessel(Modules.Hangar.StoredVessel storedVessel, Modules.Hangar hangar)
        {


            ClearSelection();

            if (!hangar.storedVessels.Contains(storedVessel))
            {
                Log.Error("no stored vessel found:" + storedVessel.vesselName);
                return;
            }

            ProtoVessel protoVessel = new ProtoVessel(storedVessel.vesselNode, HighLogic.CurrentGame);

            // KSP doesn't load a vessel with unknown parts: it would be gone from the hangar and not in the game
            string[] missingParts = protoVessel.protoPartSnapshots.Where(part => part.partPrefab == null).Select(part => part.partName).Distinct().ToArray();
            if (missingParts.Length > 0)
            {
                string message = storedVessel.vesselName + " can't be launched and stays in the hangar. Missing parts: " + string.Join(", ", missingParts);
                Log.UserWarning(message);
                MiscUtils.HUDMessage(message, 10, 2);
                return;
            }

            selectedHangar = hangar;
            selectedStoredVessel = storedVessel;
            selectedVessel = protoVessel;

            Reload();
        }


        /// <summary>
        /// No vessel is selected any more; its crew is free again
        /// </summary>
        private static void ClearSelection()
        {
            if (selectedVessel != null)
            {
                foreach (ProtoCrewMember crew in selectedVessel.GetVesselCrew())
                {
                    crew.seatIdx = -1;
                }
            }
            selectedVessel = null;
            selectedHangar = null;
            selectedPart = null;
            selectedSeat = -1;
        }


        /// <summary>
        /// Takes the selected vessel out of its hangar into the game, and goes to it
        /// </summary>
        internal static void LaunchVessel()
        {

            if (selectedVessel == null)
            {
                Log.UserError("This was not ment to be called like this");
                return;
            }

            ProtoVessel vesselToLaunch = selectedVessel;
            Log.Normal(selectedStoredVessel.vesselName);

            vesselToLaunch.Load(HighLogic.CurrentGame.flightState);
            if (vesselToLaunch.vesselRef == null)
            {
                Log.UserError("KSP could not load " + selectedStoredVessel.vesselName + ": it stays in the hangar");
                Close();
                return;
            }
            foreach (ProtoCrewMember crew in vesselToLaunch.GetVesselCrew())
            {
                crew.rosterStatus = ProtoCrewMember.RosterStatus.Assigned;
            }

            selectedHangar.storedVessels.Remove(selectedStoredVessel);
            // (launched: its crew stays seated)
            selectedVessel = null;
            Close();

            // remove the control lock. which was created by the KSC Manager window
            InputLockManager.RemoveControlLock("KK_KSC");



            if (KSCManager.isOpen)
            {
                WindowManager2.SavePosition(KSCManager.dialog);
            }

            GamePersistence.SaveGame("persistent", HighLogic.SaveFolder, SaveMode.OVERWRITE);

            selectedFacility = null;

            if (!useFromFlight)
            {
                useFromFlight = false;
                FlightDriver.StartAndFocusVessel("persistent", FlightGlobals.Vessels.IndexOf(vesselToLaunch.vesselRef));
            } else
            {
                useFromFlight = false;
                vesselToLaunch.vesselRef.Load();
                vesselToLaunch.vesselRef.MakeActive();
            }

        }



        internal static void CreateMultiOptionDialog()
        {
            windowRect = new Rect(WindowManager2.GetPosition(windowName), new Vector2(windowWidth, windowHeight));
            optionDialog = new MultiOptionDialog(windowName, windowMessage, windowTitle, null, windowRect, content.ToArray());
            optionDialog.OnFixedUpdate += PlaceToParent;
        }


        internal static void CreatePopUp()
        {
            dialog = PopupDialog.SpawnPopupDialog(new Vector2(0.5f, 0.5f),
                   new Vector2(0.5f, 0.5f), optionDialog,
                   false,
                   null, isModal);
            // allow dragging the window up to the screen border
            KKWindowDrag.Attach(dialog);
            if (!showTitle)
            {
                dialog.gameObject.GetChild("Title").SetActive(false);
            }
            if (checkForParent)
            {
                dialog.dialogToDisplay.OnUpdate += CheckForParent;
            }
        }

        internal static void PlaceToParent()
        {
            Log.Normal(" " + dialog.dialogToDisplay.position.ToString());
        }

        internal static void CheckForParent()
        {
            if (checkForParent)
            {
                if (parentWindow != null && !parentWindow.Invoke())
                {
                    Close();
                }
            }
        }


        internal static void Reload()
        {
            if (dialog != null)
            {
                WindowManager2.SavePosition(dialog);
                dialog.Dismiss();
            }
            dialog = null;
            optionDialog = null;
            Show();
        }


        internal static void Open()
        {
            // a scene change closes the window without Close: nothing stays selected from before
            ClearSelection();
            Show();
        }


        private static void Show()
        {
            KKStyle.Init();
            //windowRect = new Rect(CreateBesidesMainwindow(), new Vector2(windowWidth, windowHeight));
            content = new List<DialogGUIBase>();
            KKTitle();

            CreateSeatList();
            CreateCrewList();

            CreateContent();
            CreateMultiOptionDialog();
            CreatePopUp();

            

        }


        internal static void Close()
        {
            if (dialog != null)
            {
                WindowManager2.SavePosition(dialog);
                dialog.Dismiss();
            }
            dialog = null;
            optionDialog = null;
            useFromFlight = false;
            ClearSelection();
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

        internal static bool IsClosed()
        {
            return (dialog == null);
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


        internal static void SetVariant(string variantName)
        {
            Log.Normal("Base Selected: " + variantName);
        }


    }
}
