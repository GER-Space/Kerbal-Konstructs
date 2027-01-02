using KerbalKonstructs.Core;
using KerbalKonstructs.Modules;
using KerbalKonstructs.Modules.SpaceStations;
using KerbalKonstructs.Utilities;
using System;
using System.Collections.Generic;
using UnityEngine;

namespace KerbalKonstructs.UI
{
    internal class BaseBossFlight : KKWindow
    {
        private static BaseBossFlight _instance = null;
        internal static BaseBossFlight instance
        {
            get
            {
                if (_instance == null)
                {
                    _instance = new BaseBossFlight();

                }
                return _instance;
            }
        }


        private const float windowWidth = 320f;
        private const float contentWidth = windowWidth - 14f;
        // the list of facilities scrolls when there are more
        private const int maxShownFacilities = 6;
        private const float facilityHeight = 27f;
        private const float facilityRange = 5000f;
        private const float refreshTime = 2f;

        private readonly Texture tHorizontalSep = GameDatabase.Instance.GetTexture("KerbalKonstructs/Assets/horizontalsep3", false);
        private readonly Texture tIconClosed = GameDatabase.Instance.GetTexture("KerbalKonstructs/Assets/closedlaunchsite", false);
        private readonly Texture tIconOpen = GameDatabase.Instance.GetTexture("KerbalKonstructs/Assets/openedlaunchsite", false);
        private readonly Texture tSwitchOn = GameDatabase.Instance.GetTexture("KerbalKonstructs/Assets/switchOn", false);
        private readonly Texture tSwitchOff = GameDatabase.Instance.GetTexture("KerbalKonstructs/Assets/switchOff", false);
        private Rect managerRect = new Rect(10, 25, windowWidth, 0);

        private Vector2 scrollPos;
        private GUIStyle KKWindow;
        private GUIStyle DeadButton;
        private GUIStyle DeadButtonRed;
        private GUIStyle BoxNoBorder;
        private GUIStyle LabelInfo;
        private bool isInitialized = false;

        // what is around the landed vessel, looked up every few seconds
        private bool isLanded = false;
        private float lastRefresh = 0f;
        private static List<StaticInstance> allFacilities = new List<StaticInstance>();
        private string nearestName = "";
        private float nearestRange = 0f;
        private KKLaunchSite nearestSite = null;


        public override void Open()
        {
            lastRefresh = 0f;
            base.Open();
        }


        public override void Close()
        {
            FacilityManager.instance.Close();
            SiteListPanel.CloseChoice();
            base.Close();
        }


        public override void Draw()
        {
            if (MapView.MapIsEnabled || FlightGlobals.ActiveVessel == null)
            {
                return;
            }
            if (!isInitialized)
            {
                InitializeLayout();
            }
            if (Event.current.type == EventType.Layout)
            {
                Refresh();
                // as high as its content: it is small in flight and grows when landed
                managerRect.height = 0f;
            }
            managerRect = GUILayout.Window(0xB00B1E2, managerRect, DrawBaseManagerWindow, "", KKWindow, GUILayout.Width(windowWidth));
        }


        /// <summary>
        /// The base and the facilities near a landed vessel (only at the beginning of a GUI pass: its events must see the same)
        /// </summary>
        private void Refresh()
        {
            bool landedNow = FlightGlobals.ActiveVessel.Landed;
            if (landedNow && (!isLanded || lastRefresh <= 0f || Mathf.Abs(Time.unscaledTime - lastRefresh) > refreshTime))
            {
                lastRefresh = Time.unscaledTime;
                CacheFacilities();
                LaunchSiteManager.getNearestBase(FlightGlobals.ActiveVessel.GetTransform().position, out nearestName, out string _, out nearestRange, out nearestSite, out KKLaunchSite _);
            }
            isLanded = landedNow;
        }


        private void DrawBaseManagerWindow(int windowID)
        {
            GUILayout.BeginHorizontal();
            {
                GUI.enabled = false;
                GUILayout.Button("-KK-", DeadButton, GUILayout.Height(16));

                GUILayout.FlexibleSpace();

                GUILayout.Button("Inflight Base Boss", DeadButton, GUILayout.Height(16));

                GUILayout.FlexibleSpace();

                GUI.enabled = true;

                if (GUILayout.Button("X", DeadButtonRed, GUILayout.Height(16)))
                {
                    this.Close();
                    return;
                }
            }
            GUILayout.EndHorizontal();
            Separator();

            FlightTools();
            if (isLanded)
            {
                Separator();
                NearestBase();
                Facilities();
            }
            GUILayout.Space(3);

            CareerOnly.DrawTooltip(managerRect);
            GUI.DragWindow(new Rect(0, 0, 10000, 10000));
        }


        private void Separator()
        {
            // (the picture is wider than the window, it would widen it)
            GUILayout.Box(tHorizontalSep, BoxNoBorder, GUILayout.Height(4), GUILayout.Width(contentWidth));
        }


        private void FlightTools()
        {
            GUILayout.BeginHorizontal();
            {
                KKLaunchSite target = NavGuidanceSystem.Target;
                GUILayout.Label("Land at: " + ((target != null) ? NavGuidanceSystem.SiteName(target) : "not chosen"), LabelInfo);
                GUILayout.FlexibleSpace();
                // choosing a base also opens the navigation window
                if (GUILayout.Button("Choose base", GUILayout.Height(21), GUILayout.Width(100)))
                {
                    NavGuidanceSystem.ToggleChoice(managerRect);
                }
            }
            GUILayout.EndHorizontal();

            GUILayout.BeginHorizontal();
            {
                GUILayout.Label("Navigation (NGS)", LabelInfo);
                GUILayout.FlexibleSpace();
                if (GUILayout.Button(NavGuidanceSystem.instance.IsOpen() ? tSwitchOn : tSwitchOff, GUIStyle.none, GUILayout.Height(18), GUILayout.Width(36)))
                {
                    NavGuidanceSystem.instance.Toggle();
                }
                GUILayout.Space(2);
            }
            GUILayout.EndHorizontal();

            string stationText = StationWindow.NearestText;
            if (stationText != "")
            {
                GUILayout.BeginHorizontal();
                {
                    GUILayout.Label("Space station: " + stationText, LabelInfo);
                    GUILayout.FlexibleSpace();
                    if (GUILayout.Button(StationWindow.instance.IsOpen() ? tSwitchOn : tSwitchOff, GUIStyle.none, GUILayout.Height(18), GUILayout.Width(36)))
                    {
                        StationWindow.instance.Toggle();
                    }
                    GUILayout.Space(2);
                }
                GUILayout.EndHorizontal();
            }
        }


        private void NearestBase()
        {
            string distance = (nearestRange < 10000f) ? nearestRange.ToString("#0") + " m" : (nearestRange / 1000f).ToString("#0.0") + " km";
            GUILayout.Label(string.IsNullOrEmpty(nearestName) ? "No base found" : "Nearest base: " + nearestName + ", " + distance, LabelInfo);

            // a closed base can be opened when the vessel is there, for half the price
            if (!CareerUtils.isCareerGame || nearestSite == null || nearestSite.isOpen || nearestRange >= facilityRange)
            {
                return;
            }
            float cost = nearestSite.OpenCost / 2f;
            if (GUILayout.Button("Open " + nearestName + " for " + cost + " funds", GUILayout.Height(23)))
            {
                if (cost > Funding.Instance.Funds)
                {
                    MiscUtils.HUDMessage("Insufficient funds to open this site!", 10, 0);
                }
                else
                {
                    LaunchSiteManager.OpenLaunchSite(nearestSite);
                    Funding.Instance.AddFunds(-cost, TransactionReasons.Cheating);
                    MiscUtils.HUDMessage(nearestName + " opened", 10, 2);
                }
            }
        }


        private void Facilities()
        {
            if (allFacilities.Count == 0)
            {
                GUILayout.Label("No facilities within " + (facilityRange / 1000f).ToString("0") + " km", LabelInfo);
                return;
            }

            GUILayout.Label("Facilities:", LabelInfo);
            bool scrolls = allFacilities.Count > maxShownFacilities;
            if (scrolls)
            {
                scrollPos = GUILayout.BeginScrollView(scrollPos, GUILayout.Height(maxShownFacilities * facilityHeight));
            }
            foreach (StaticInstance facility in allFacilities)
            {
                GUILayout.BeginHorizontal();
                {
                    bool isSupported = FacilityManager.UseOf(facility) == FacilityManager.Use.Now;
                    if (CareerOnly.Button(facility.model.title, isSupported, GUI.skin.button, GUILayout.Height(23)))
                    {
                        KerbalKonstructs.SelectInstance(facility, false);
                        FacilityManager.selectedInstance = facility;
                        FacilityManager.instance.Open();
                    }
                    bool isOpen = facility.hasFacilities && (facility.myFacilities[0].isOpen || facility.myFacilities[0].OpenCost == 0f);
                    GUILayout.Label(isOpen ? tIconOpen : tIconClosed, GUILayout.Height(23), GUILayout.Width(23));
                }
                GUILayout.EndHorizontal();
            }
            if (scrolls)
            {
                GUILayout.EndScrollView();
            }
        }


        private void InitializeLayout()
        {
            KKWindow = new GUIStyle(GUI.skin.window)
            {
                padding = new RectOffset(3, 3, 5, 5)
            };

            BoxNoBorder = new GUIStyle(GUI.skin.box);
            BoxNoBorder.normal.background = null;
            BoxNoBorder.normal.textColor = Color.white;

            LabelInfo = new GUIStyle(GUI.skin.label);
            LabelInfo.normal.background = null;
            LabelInfo.normal.textColor = Color.white;
            LabelInfo.fontSize = 13;
            LabelInfo.fontStyle = FontStyle.Bold;
            LabelInfo.padding.left = 3;
            LabelInfo.padding.top = 0;
            LabelInfo.padding.bottom = 0;

            DeadButton = new GUIStyle(GUI.skin.button);
            DeadButton.normal.background = null;
            DeadButton.hover.background = null;
            DeadButton.active.background = null;
            DeadButton.focused.background = null;
            DeadButton.normal.textColor = Color.white;
            DeadButton.hover.textColor = Color.white;
            DeadButton.active.textColor = Color.white;
            DeadButton.focused.textColor = Color.white;
            DeadButton.fontSize = 14;
            DeadButton.fontStyle = FontStyle.Bold;

            DeadButtonRed = new GUIStyle(GUI.skin.button);
            DeadButtonRed.normal.background = null;
            DeadButtonRed.hover.background = null;
            DeadButtonRed.active.background = null;
            DeadButtonRed.focused.background = null;
            DeadButtonRed.normal.textColor = Color.red;
            DeadButtonRed.hover.textColor = Color.yellow;
            DeadButtonRed.active.textColor = Color.red;
            DeadButtonRed.focused.textColor = Color.red;
            DeadButtonRed.fontSize = 12;
            DeadButtonRed.fontStyle = FontStyle.Bold;

            isInitialized = true;
        }


        /// <summary>
        /// The facilities near the vessel that the user can do something with
        /// </summary>
        private void CacheFacilities()
        {

            StaticInstance[] allStatics = StaticDatabase.allStaticInstances;
            allFacilities = new List<StaticInstance>();

            for (int i = 0; i < allStatics.Length; i++)
            {
                // No facility assigned
                if (!allStatics[i].hasFacilities)
                {
                    continue;
                }
                //not anywhere here
                if (!allStatics[i].isActive)
                {
                    continue;
                }
                if (allStatics[i].myFacilities.Count == 0)
                {
                    continue;
                }
                // Facility is more than too far away
                if (Vector3.Distance(FlightGlobals.ActiveVessel.GetTransform().position, allStatics[i].position) > facilityRange)
                {
                    continue;
                }
                // is not a facility
                if (string.Equals(allStatics[i].FacilityType, "None", StringComparison.CurrentCultureIgnoreCase))
                {
                    continue;
                }
                // there is never anything to do in its window
                if (FacilityManager.UseOf(allStatics[i]) == FacilityManager.Use.None)
                {
                    continue;
                }

                allFacilities.Add(allStatics[i]);
            }
        }


    }
}
