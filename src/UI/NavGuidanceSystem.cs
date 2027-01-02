using KerbalKonstructs.Core;
using KerbalKonstructs.Modules;
using System;
using UnityEngine;

namespace KerbalKonstructs.UI
{
    /// <summary>
    /// The navigation window of the flight scene: the way to the chosen launch site and, when it is a runway, the landing
    /// guide (LandingGuide). The site is chosen in the launch site list, or on the map in the site's window.
    /// </summary>
    class NavGuidanceSystem : KKWindow
    {
        private static NavGuidanceSystem _instance = null;
        internal static NavGuidanceSystem instance
        {
            get
            {
                if (_instance == null)
                {
                    _instance = new NavGuidanceSystem();

                }
                return _instance;
            }
        }

        private const float windowWidth = 400f;
        private const float windowHeight = 124f;
        private const float guideHeight = 88f;
        private const float contentWidth = 392f;
        private Rect NGSRect = new Rect(340, 50, windowWidth, windowHeight);

        private static readonly Color panelColor = new Color(0.08f, 0.1f, 0.11f, 0.85f);
        private static readonly Color tooltipColor = new Color(0.1f, 0.11f, 0.12f, 1f);
        private static readonly Color idleColor = new Color(0.92f, 0.94f, 0.95f, 1f);
        private static readonly Color dotColor = new Color(0.68f, 0.73f, 0.76f, 1f);

        private static KKLaunchSite lTargetSite = null;

        private bool bClosing = false;
        private float fRangeToTarget = 0f;
        // the distance is compared with the one a moment ago: from frame to frame it flickers
        private float fOldRange = 0f;
        private float fOldRangeTime = 0f;

        private double disLat;
        private double disLon;
        private double disBaseLat;
        private double disBaseLon;
        private double dshipheading;
        private double dreqheading;

        private Texture tTextureLeft;
        private Texture tTextureRight;
        private Texture tTextureMiddle;
        private readonly Texture tCloser = GameDatabase.Instance.GetTexture("KerbalKonstructs/Assets/ngsCloser", false);
        private readonly Texture tAway = GameDatabase.Instance.GetTexture("KerbalKonstructs/Assets/ngsAway", false);
        private readonly Texture tSwitchOn = GameDatabase.Instance.GetTexture("KerbalKonstructs/Assets/switchOn", false);
        private readonly Texture tSwitchOff = GameDatabase.Instance.GetTexture("KerbalKonstructs/Assets/switchOff", false);
        private string middleTooltip = "";
        // the lamp is dimmed when there is nothing to show: no site, or the vessel has arrived
        private bool lampIsOn = false;

        private GUIStyle buttonStyle;
        private GUIStyle closeStyle;
        private GUIStyle labelStyle;
        private GUIStyle cellStyle;
        private GUIStyle adviceStyle;


        #region target

        /// <summary>The chosen launch site, or null (also when it doesn't exist anymore)</summary>
        internal static KKLaunchSite Target
        {
            get
            {
                if (lTargetSite != null && (lTargetSite.staticInstance == null || lTargetSite.staticInstance.gameObject == null
                    || Array.IndexOf(LaunchSiteManager.allLaunchSites, lTargetSite) < 0))
                {
                    lTargetSite = null;
                }
                return lTargetSite;
            }
        }


        public static void setTargetSite(KKLaunchSite lsTarget, string sName = "")
        {
            lTargetSite = lsTarget;
            instance.fOldRangeTime = 0f;
        }


        internal static string SiteName(KKLaunchSite site)
        {
            return (site.LaunchSiteName == "Runway") ? "KSC Runway" : (site.LaunchSiteName == "LaunchPad") ? "KSC LaunchPad" : site.LaunchSiteName;
        }


        /// <summary>
        /// Navigates to a site (chosen in the list or on the map), with the window
        /// </summary>
        internal static void NavigateTo(KKLaunchSite site)
        {
            setTargetSite(site);
            instance.Open();
            MiscUtils.HUDMessage("Navigation set to " + SiteName(site), 5, 2);
        }


        /// <summary>
        /// Opens the launch site list with the runways, open and closed ones, next to the window that asks
        /// </summary>
        private static void ChooseRunway(Rect window)
        {
            SiteListPanel.OpenForChoice("Where do you want to land?", IsRunwayToLandOn, NavigateTo, window);
        }


        /// <summary>
        /// A "Choose" button: opens the list, or closes it when it's open
        /// </summary>
        internal static void ToggleChoice(Rect window)
        {
            if (SiteListPanel.IsChoosing)
            {
                SiteListPanel.CloseChoice();
            }
            else
            {
                ChooseRunway(window);
            }
        }


        private static bool IsRunwayToLandOn(KKLaunchSite site)
        {
            // (a hidden base only once it is discovered)
            return site.sitecategory == LaunchSiteCategory.Runway && !(CareerUtils.isCareerGame && site.LaunchSiteIsHidden && !site.isOpen);
        }

        #endregion


        #region window

        public override void Open()
        {
            base.Open();
            if (Target == null)
            {
                ChooseRunway(NGSRect);
            }
        }


        public override void Close()
        {
            SiteListPanel.CloseChoice();
            base.Close();
        }


        public override void Draw()
        {
            if (MapView.MapIsEnabled || FlightGlobals.ActiveVessel == null)
            {
                return;
            }
            drawNGS();
        }

        public void drawNGS()
        {
            if (Event.current.type == EventType.Layout)
            {
                prepNGS();
                NGSRect.height = HasGuide ? windowHeight + guideHeight : windowHeight;
            }
            NGSRect = GUI.Window(0xB00B1E9, NGSRect, drawNGSWindow, "", UIMain.navStyle);
        }

        /// <summary>The landing guide's part of the window: for runways on this planet</summary>
        private static bool HasGuide => LandingGuide.instance != null && LandingGuide.instance.HasRunway;

        private static bool OnThisPlanet => Target != null && Target.body == FlightGlobals.ActiveVessel.mainBody;

        #endregion


        #region values

        /// <summary>
        /// The compass heading of a direction at a position on a planet
        /// </summary>
        internal static double Heading(CelestialBody body, Vector3d position, Vector3d direction)
        {
            Vector3d up = (position - body.position).normalized;
            Vector3d pole = body.transform.up;
            Vector3d north = (pole - up * Vector3d.Dot(pole, up)).normalized;
            Vector3d east = Vector3d.Cross(up, north);
            double heading = Math.Atan2(Vector3d.Dot(direction, east), Vector3d.Dot(direction, north)) * 180 / Math.PI;
            return (heading + 360) % 360;
        }


        private void prepNGS()
        {
            Vessel vessel = FlightGlobals.ActiveVessel;
            disLat = vessel.latitude;
            disLon = (vessel.longitude + 360) % 360;
            dshipheading = (FlightGlobals.ship_heading + 360) % 360;
            tTextureLeft = UIMain.tLeftOff;
            tTextureRight = UIMain.tRightOff;
            tTextureMiddle = tAway;
            lampIsOn = false;

            if (Target == null || !OnThisPlanet)
            {
                middleTooltip = (Target == null) ? "No site selected" : "The site is on another planet";
                return;
            }

            LandingGuide guide = HasGuide ? LandingGuide.instance : null;
            Vector3d position = vessel.GetWorldPos3D();
            Vector3d target = (guide != null) ? (Vector3d)guide.Touchdown : (Vector3d)Target.staticInstance.transform.position;
            disBaseLat = vessel.mainBody.GetLatitude(target);
            disBaseLon = (vessel.mainBody.GetLongitude(target) + 360) % 360;

            fRangeToTarget = (float)(target - position).magnitude;
            if (fOldRangeTime <= 0f || Time.time < fOldRangeTime)
            {
                fOldRange = fRangeToTarget;
                fOldRangeTime = Time.time;
            }
            else if (Time.time - fOldRangeTime > 0.5f)
            {
                if (Mathf.Abs(fRangeToTarget - fOldRange) > 0.5f)
                {
                    bClosing = fRangeToTarget < fOldRange;
                }
                fOldRange = fRangeToTarget;
                fOldRangeTime = Time.time;
            }
            // with the landing guide not straight to the runway, but onto the path to it
            Vector3d steerTo = (guide != null && LandingGuide.isOn && !vessel.LandedOrSplashed) ? guide.SteerPoint : target;
            dreqheading = Heading(vessel.mainBody, position, steerTo - position);
            if (guide != null && vessel.LandedOrSplashed && guide.IsAtRunway)
            {
                middleTooltip = "On the runway";
                return;
            }
            lampIsOn = true;
            tTextureMiddle = bClosing ? tCloser : tAway;
            middleTooltip = bClosing ? "Getting closer" : "Moving away";

            double turn = (dreqheading - dshipheading + 540) % 360 - 180;
            if (turn < -5)
            {
                tTextureLeft = UIMain.tLeftOn;
            }
            else if (turn > 5)
            {
                tTextureRight = UIMain.tRightOn;
            }
            else if (!bClosing && guide == null)
            {
                tTextureLeft = UIMain.tLeftOn;
                tTextureRight = UIMain.tRightOn;
            }
        }


        private static string DistanceText(double distance)
        {
            return (Math.Abs(distance) < 10000) ? distance.ToString("#0") + " m" : (distance / 1000).ToString("#0.0") + " km";
        }

        #endregion


        #region content

        private void CreateStyles()
        {
            if (buttonStyle != null)
            {
                return;
            }
            RectOffset none = new RectOffset(0, 0, 0, 0);
            buttonStyle = new GUIStyle(GUI.skin.button) { padding = none, alignment = TextAnchor.MiddleCenter };
            closeStyle = new GUIStyle(UIMain.DeadButtonRed) { padding = none, alignment = TextAnchor.MiddleCenter };
            labelStyle = new GUIStyle(GUI.skin.label) { padding = none, alignment = TextAnchor.MiddleLeft, fontStyle = FontStyle.Bold, wordWrap = false };
            labelStyle.normal.textColor = Color.white;
            cellStyle = new GUIStyle(GUI.skin.box) { padding = none, alignment = TextAnchor.MiddleCenter, wordWrap = false };
            adviceStyle = new GUIStyle(cellStyle) { fontStyle = FontStyle.Bold };
        }


        void drawNGSWindow(int windowID)
        {
            CreateStyles();
            Rect row = GUILayoutUtility.GetRect(contentWidth, 19f, GUILayout.Width(contentWidth), GUILayout.Height(19f));
            GUI.Box(new Rect(row.x, row.y, 34f, row.height), "-KK-", UIMain.BoxNoBorderW);
            GUI.Box(new Rect(row.x + 38f, row.y, row.width - 130f, row.height), (Target != null) ? "NGS: " + SiteName(Target) : "NGS: no site selected");
            if (GUI.Button(new Rect(row.xMax - 88f, row.y, 60f, row.height), new GUIContent("Choose", "Choose the runway to land on"), buttonStyle))
            {
                ToggleChoice(NGSRect);
            }
            if (GUI.Button(new Rect(row.xMax - 24f, row.y, 24f, row.height), "X", closeStyle))
            {
                this.Close();
                return;
            }

            string distance = (Target == null) ? "-" : OnThisPlanet ? DistanceText(fRangeToTarget) : "on " + Target.body.bodyDisplayName.LocalizeRemoveGender();
            GUILayout.Box(distance, GUILayout.Height(17));

            GUILayout.BeginHorizontal();
            {
                GUILayout.Box(tTextureLeft, UIMain.BoxNoBorderW, GUILayout.Height(25), GUILayout.Width(165));
                GUILayout.FlexibleSpace();
                Color color = GUI.color;
                GUI.color = lampIsOn ? color : new Color(color.r, color.g, color.b, color.a * 0.35f);
                GUILayout.Box(new GUIContent(tTextureMiddle, middleTooltip), UIMain.BoxNoBorderW, GUILayout.Height(25), GUILayout.Width(25));
                GUI.color = color;
                GUILayout.FlexibleSpace();
                GUILayout.Box(tTextureRight, UIMain.BoxNoBorderW, GUILayout.Height(25), GUILayout.Width(165));
            }
            GUILayout.EndHorizontal();

            ValueRow("CRFT", true, disLat, disLon, dshipheading);
            ValueRow("BASE", OnThisPlanet, disBaseLat, disBaseLon, dreqheading);

            GUILayout.Space(2);
            GUILayout.Box(UIMain.tHorizontalSep, UIMain.BoxNoBorderW, GUILayout.Height(4));

            if (HasGuide)
            {
                GuideSection(LandingGuide.instance);
            }

            DrawTooltip();
            GUI.DragWindow(new Rect(0, 0, 10000, 10000));
        }


        private static void ValueRow(string name, bool known, double latitude, double longitude, double heading)
        {
            GUILayout.BeginHorizontal();
            GUILayout.Box(name, GUILayout.Width(60), GUILayout.Height(18));
            GUILayout.Box("Lat.", GUILayout.Height(18));
            GUILayout.Box(known ? latitude.ToString("#0.00") : "-", GUILayout.Width(60), GUILayout.Height(18));
            GUILayout.Box("Lon.", GUILayout.Height(18));
            GUILayout.Box(known ? longitude.ToString("#0.00") : "-", GUILayout.Width(60), GUILayout.Height(18));
            GUILayout.Box("Head", GUILayout.Height(18));
            GUILayout.Box(known ? heading.ToString("#0") : "-", GUILayout.Width(35), GUILayout.Height(18));
            GUILayout.EndHorizontal();
        }


        /// <summary>
        /// (placed by hand: GUILayout puts boxes and buttons in a row at different heights)
        /// </summary>
        private void GuideSection(LandingGuide guide)
        {
            bool landed = FlightGlobals.ActiveVessel.LandedOrSplashed;
            bool active = LandingGuide.isOn && guide.InRange && !landed;
            Color color = active ? LandingGuide.ColorOf(guide.Advice.state) : idleColor;

            Rect area = GUILayoutUtility.GetRect(contentWidth, 78f, GUILayout.Width(contentWidth), GUILayout.Height(78f));
            CrossPointer(new Rect(area.x, area.y, 78f, 78f), guide, active, color);

            float left = area.x + 86f;
            GUI.Label(new Rect(left, area.y, 150f, 20f), "Landing guide", labelStyle);
            if (GUI.Button(new Rect(area.xMax - 36f, area.y + 1f, 36f, 18f), new GUIContent(LandingGuide.isOn ? tSwitchOn : tSwitchOff, "Frames in the air to the runway"), GUIStyle.none))
            {
                LandingGuide.isOn = !LandingGuide.isOn;
            }

            if (GUI.Button(new Rect(left, area.y + 25f, 130f, 22f), new GUIContent("Runway " + guide.RunwayName, "Change the landing direction"), buttonStyle))
            {
                guide.NextDirection();
            }
            if (GUI.Button(new Rect(left + 134f, area.y + 25f, 34f, 22f), new GUIContent(LandingGuide.GlideAngle.ToString("0") + "°", "Angle of the way down: 3°, 6° or 12°"), buttonStyle))
            {
                LandingGuide.NextGlideAngle();
            }
            string touchdown = (guide.Place.distance < 0) ? "Touchdown passed" : "Touchdown " + DistanceText(guide.Place.distance);
            GUI.Box(new Rect(left + 172f, area.y + 25f, area.xMax - left - 172f, 22f), touchdown, cellStyle);

            string text = !LandingGuide.isOn ? "Off"
                : landed ? "Landed"
                : !guide.InRange ? "Starts " + (LandingGuide.range / 1000).ToString("0") + " km before the runway"
                : guide.Advice.text;
            adviceStyle.normal.textColor = color;
            GUI.Box(new Rect(left, area.y + 52f, area.xMax - left, 26f), text, adviceStyle);
        }


        /// <summary>
        /// Where the path is, seen from the vessel: in the middle when it's on it, at the second dot it is off it
        /// </summary>
        private static void CrossPointer(Rect rect, LandingGuide guide, bool active, Color color)
        {
            if (Event.current.type != EventType.Repaint)
            {
                return;
            }
            Fill(rect, panelColor);
            Vector2 middle = rect.center;
            float dot = rect.width * 0.19f;
            for (int i = -2; i <= 2; i++)
            {
                if (i != 0)
                {
                    Fill(new Rect(middle.x + i * dot - 1.5f, middle.y - 1.5f, 3f, 3f), dotColor);
                    Fill(new Rect(middle.x - 1.5f, middle.y + i * dot - 1.5f, 3f, 3f), dotColor);
                }
            }
            if (active)
            {
                float x = middle.x + Mathf.Clamp((float)guide.Advice.needleX, -1.15f, 1.15f) * 2f * dot;
                float y = middle.y - Mathf.Clamp((float)guide.Advice.needleY, -1.15f, 1.15f) * 2f * dot;
                Fill(new Rect(x - 1.5f, rect.y + 5f, 3f, rect.height - 10f), color);
                Fill(new Rect(rect.x + 5f, y - 1.5f, rect.width - 10f, 3f), color);
            }
            Fill(new Rect(middle.x - 3f, middle.y - 3f, 6f, 6f), Color.white);
        }


        private static void Fill(Rect rect, Color color)
        {
            Color old = GUI.color;
            GUI.color = color;
            GUI.DrawTexture(rect, Texture2D.whiteTexture);
            GUI.color = old;
        }


        /// <summary>
        /// Next to the mouse, inside the window, on a dark background: it covers the lines behind it
        /// </summary>
        private void DrawTooltip()
        {
            if (string.IsNullOrEmpty(GUI.tooltip))
            {
                return;
            }
            Vector2 mouse = Event.current.mousePosition;
            float width = GUI.skin.box.CalcSize(new GUIContent(GUI.tooltip)).x + 8f;
            Rect rect = new Rect(Mathf.Clamp(mouse.x + 15f, 0f, NGSRect.width - width), Mathf.Max(mouse.y - 24f, 0f), width, 20f);
            Fill(rect, tooltipColor);
            GUI.Box(rect, GUI.tooltip);
        }

        #endregion
    }
}
