using KerbalKonstructs.UI;
using UnityEngine;

namespace KerbalKonstructs.Modules.SpaceStations
{
    /// <summary>
    /// The window of the nearest space station in flight: distance, speed, and the tractor beam. It opens by itself near a
    /// station; the flight tools window has a button for it.
    /// </summary>
    internal class StationWindow : KKWindow
    {
        private static StationWindow _instance = null;
        internal static StationWindow instance => _instance ?? (_instance = new StationWindow());

        private const float windowWidth = 280f;
        private const float refreshTime = 0.25f;

        private Rect rect = new Rect(340, 190, windowWidth, 0);
        private GUIStyle windowStyle;
        private GUIStyle labelStyle;

        // the same for the whole GUI pass
        private SpaceStation station;
        private StationBeam beam;
        private double distance;
        private float speed;
        private string refusal;
        private float lastRefresh;
        private bool onBelly = false;
        private Vessel chosenFor;


        /// <summary>"12.3 km", or an empty text when there is no station at this planet</summary>
        internal static string NearestText
        {
            get
            {
                StationManager manager = StationManager.instance;
                return (manager == null || manager.Nearest == null) ? "" : manager.Nearest.title + ", " + Distance(manager.NearestDistance);
            }
        }


        private static string Distance(double meters)
        {
            return (meters < 10000) ? meters.ToString("0") + " m" : (meters / 1000).ToString("#,0.0") + " km";
        }


        public override void Draw()
        {
            if (MapView.MapIsEnabled || FlightGlobals.ActiveVessel == null || StationManager.instance == null)
            {
                return;
            }
            if (windowStyle == null)
            {
                windowStyle = new GUIStyle(GUI.skin.window) { padding = new RectOffset(6, 6, 20, 6) };
                labelStyle = new GUIStyle(GUI.skin.label) { wordWrap = true };
                labelStyle.normal.textColor = Color.white;
            }
            if (Event.current.type == EventType.Layout)
            {
                Refresh();
                rect.height = 0f;
            }
            if (station == null)
            {
                return;
            }
            rect = GUILayout.Window(0xB00B1F4, rect, DrawWindow, station.title, windowStyle, GUILayout.Width(windowWidth));
        }


        private void Refresh()
        {
            StationManager manager = StationManager.instance;
            Vessel vessel = FlightGlobals.ActiveVessel;
            station = manager.Nearest;
            beam = manager.Beam;
            distance = manager.NearestDistance;
            if (station == null)
            {
                return;
            }
            if (vessel != chosenFor)
            {
                chosenFor = vessel;
                onBelly = vessel.vesselType == VesselType.Plane || vessel.vesselType == VesselType.Rover;
                lastRefresh = 0f;
            }
            if (Time.unscaledTime - lastRefresh < refreshTime && lastRefresh > 0f)
            {
                return;
            }
            lastRefresh = Time.unscaledTime;
            if (beam != null && station.IsShown)
            {
                speed = vessel.packed ? 0f : beam.Speed(vessel);
                refusal = beam.Refusal(vessel, onBelly);
            }
            else
            {
                station.GetState(Planetarium.GetUniversalTime(), out Vector3d _, out Vector3d velocity);
                speed = (float)(vessel.obt_velocity - velocity).magnitude;
                refusal = "Fly to the front of the station";
            }
        }


        private void DrawWindow(int id)
        {
            if (GUI.Button(new Rect(windowWidth - 24f, 3f, 20f, 16f), "x"))
            {
                Close();
                return;
            }
            Vessel vessel = FlightGlobals.ActiveVessel;
            GUILayout.Label("Distance " + Distance(distance) + ", speed " + speed.ToString("0.0") + " m/s", labelStyle);

            if (beam != null && beam.Holds(vessel))
            {
                DrawHeld();
            }
            else
            {
                DrawFree(vessel);
            }
            if (KerbalKonstructs.instance.debugMode && distance > 1500 && GUILayout.Button("Debug: bring this ship here", GUILayout.Height(23)))
            {
                BringHere();
            }
            GUI.DragWindow(new Rect(0, 0, 10000, 10000));
        }


        private void DrawFree(Vessel vessel)
        {
            if (refusal != null)
            {
                GUILayout.Label(refusal, labelStyle);
            }
            if (vessel.isEVA)
            {
                return;
            }
            GUILayout.BeginHorizontal();
            GUILayout.Label("Set down", labelStyle);
            if (GUILayout.Button(onBelly ? "On its belly" : "Upright", GUILayout.Width(120), GUILayout.Height(23)))
            {
                onBelly = !onBelly;
                lastRefresh = 0f;
            }
            GUILayout.EndHorizontal();
            GUI.enabled = refusal == null;
            if (GUILayout.Button("Ask for the tractor beam", GUILayout.Height(26)) && beam != null)
            {
                beam.PullIn(vessel, onBelly);
            }
            GUI.enabled = true;
        }


        private void DrawHeld()
        {
            GUILayout.Label(Status(beam.Step), labelStyle);
            if (beam.Step == BeamPath.Step.Berthed && GUILayout.Button("Leave the station", GUILayout.Height(26)))
            {
                beam.BringOut();
            }
            else if (beam.Step != BeamPath.Step.Berthed && GUILayout.Button("Let go", GUILayout.Height(26)))
            {
                beam.Stop();
            }
        }


        private static string Status(BeamPath.Step step)
        {
            switch (step)
            {
                case BeamPath.Step.Approach:
                    return "The beam brings the ship in front of the wharf";
                case BeamPath.Step.Enter:
                    return "The beam pulls the ship in";
                case BeamPath.Step.Lower:
                    return "Setting down";
                case BeamPath.Step.Berthed:
                    return "In the berth";
                case BeamPath.Step.Lift:
                case BeamPath.Step.Exit:
                    return "The beam pushes the ship out of the wharf";
                default:
                    return "The beam lets go at the end of the cone";
            }
        }


        /// <summary>For tests: puts the ship in front of the station, like the "Set Orbit" cheat</summary>
        private void BringHere()
        {
            double now = Planetarium.GetUniversalTime();
            station.GetState(now, out Vector3d position, out Vector3d velocity);
            Vector3d offset = (Vector3d)(SpaceStation.Rotation(position, velocity) * (station.layout.mouth + new Vector3(0f, 0f, 900f)));
            Orbit orbit = new Orbit();
            orbit.UpdateFromStateVectors((position + offset).xzy, velocity.xzy, station.body, now);
            FlightGlobals.fetch.SetShipOrbit(FlightGlobals.Bodies.IndexOf(station.body), orbit.eccentricity, orbit.semiMajorAxis, orbit.inclination,
                orbit.LAN, orbit.meanAnomaly, orbit.argumentOfPeriapsis, 0);
        }
    }
}
