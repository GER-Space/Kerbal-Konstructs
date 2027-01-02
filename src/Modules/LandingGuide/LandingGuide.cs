using KerbalKonstructs.Core;
using KerbalKonstructs.UI;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace KerbalKonstructs.Modules
{
    /// <summary>
    /// Guides a landing on the runway that is the navigation window's target: frames in the air lead down to the
    /// touchdown zone, and the window shows where the path is (NavGuidanceSystem reads it from here). It works on both
    /// ends of every runway (RunwayGeometry). It is there while the navigation window is open and the guide is on.
    /// </summary>
    [KSPAddon(KSPAddon.Startup.Flight, false)]
    internal class LandingGuide : MonoBehaviour
    {
        /// <summary>The guide shows nothing farther away than this from the touchdown point (m)</summary>
        internal const double range = 20000;

        internal static readonly Color onPathColor = new Color(0.49f, 0.88f, 0.18f);
        internal static readonly Color offColor = new Color(1f, 0.76f, 0.1f);
        internal static readonly Color tooLowColor = new Color(1f, 0.35f, 0.27f);

        // the landing direction stays while the vessel passes the runway within this distance (m)
        private const double maxBeside = 5000;

        // distances of the frames to the touchdown point: none close to it, they would hide the runway
        private static readonly float[] frameDistances = { 300f, 500f, 750f, 1000f, 1500f, 2000f, 2500f, 3000f, 3500f, 4000f, 4500f, 5000f, 5500f, 6000f, 6500f, 7000f, 7500f, 8000f, 8500f, 9000f, 9500f, 10000f };
        private static readonly float[] glideAngles = { 3f, 6f, 12f };

        // chosen in the navigation window, kept for the game session
        internal static bool isOn = true;
        private static int glideIndex = 0;

        internal static LandingGuide instance;

        /// <summary>The target is a runway the guide can work with (also when it's switched off or too far away)</summary>
        internal bool HasRunway { get; private set; }
        internal bool InRange { get; private set; }
        internal string RunwayName { get; private set; } = "";
        internal Vector3 Touchdown { get; private set; }
        internal LandingPath.Place Place { get; private set; }
        internal LandingPath.Advice Advice { get; private set; }
        /// <summary>The point on the path to fly to; on the runway straight ahead</summary>
        internal Vector3d SteerPoint { get; private set; }

        /// <summary>On the runway or right next to it, or above it</summary>
        internal bool IsAtRunway { get; private set; }

        internal static float GlideAngle => glideAngles[glideIndex];

        private RunwayGeometry runway;
        private LandingPath path;
        private KKLaunchSite lastSite;
        // the runways of the target and the ways to land on them: two for each (one, if its other end isn't known)
        private struct Way
        {
            internal RunwayGeometry runway;
            internal bool otherWay;
        }
        private readonly List<Way> ways = new List<Way>();
        private int current = 0;
        // the landing direction is chosen with the button; else it's the best one for where the vessel is
        private bool isFixed = false;
        private int firstWay = 0;
        private bool otherWay;
        private bool uiHidden;

        private GameObject root;
        private LineRenderer[] frames;
        private LineRenderer zone;
        private Material material;
        private readonly Vector3[] corners = new Vector3[4];


        internal static Color ColorOf(LandingPath.State state)
        {
            return (state == LandingPath.State.OnPath) ? onPathColor : (state == LandingPath.State.TooLow) ? tooLowColor : offColor;
        }


        internal static void NextGlideAngle()
        {
            glideIndex = (glideIndex + 1) % glideAngles.Length;
        }


        /// <summary>
        /// The runway button: from automatic to the next landing direction, through all of them, and back to automatic
        /// </summary>
        internal void NextDirection()
        {
            if (ways.Count < 2)
            {
                return;
            }
            if (!isFixed)
            {
                isFixed = true;
                firstWay = current;
            }
            else if (current == firstWay)
            {
                isFixed = false;
                return;
            }
            current = (current + 1) % ways.Count;
        }


        private void Awake()
        {
            instance = this;
            RunwayGeometry.Forget();
            GameEvents.onHideUI.Add(OnHideUI);
            GameEvents.onShowUI.Add(OnShowUI);
        }


        private void OnDestroy()
        {
            GameEvents.onHideUI.Remove(OnHideUI);
            GameEvents.onShowUI.Remove(OnShowUI);
            if (root != null)
            {
                Destroy(root);
            }
            if (material != null)
            {
                Destroy(material);
            }
            if (instance == this)
            {
                instance = null;
            }
        }


        private void OnHideUI()
        {
            uiHidden = true;
        }


        private void OnShowUI()
        {
            uiHidden = false;
        }


        private void LateUpdate()
        {
            Vessel vessel = FlightGlobals.ActiveVessel;
            HasRunway = vessel != null && NavGuidanceSystem.instance.IsOpen() && FollowTarget(vessel);
            InRange = HasRunway && Place.distance < range && Place.distance > -range;

            bool shows = InRange && isOn && !uiHidden && !MapView.MapIsEnabled && !vessel.LandedOrSplashed;
            if (shows)
            {
                Draw();
            }
            if (root != null && root.activeSelf != shows)
            {
                root.SetActive(shows);
            }
        }


        /// <summary>
        /// Where the vessel is on the path to the target's runway; false when the target isn't a runway here
        /// </summary>
        private bool FollowTarget(Vessel vessel)
        {
            KKLaunchSite site = NavGuidanceSystem.Target;
            if (site == null || site.body != vessel.mainBody)
            {
                return false;
            }
            List<RunwayGeometry> runways = RunwayGeometry.GetAll(site);
            if (runways.Count == 0)
            {
                return false;
            }

            Vector3d position = vessel.GetWorldPos3D();
            ChooseWay(site, runways, position, vessel.mainBody.position);
            Touchdown = runway.Touchdown(otherWay);
            Vector3d direction = runway.LandingDirection(otherWay);
            path = new LandingPath(vessel.mainBody.position, Touchdown, direction, GlideAngle);
            Place = path.Locate(position);
            Advice = path.Judge(Place);
            double along = Vector3d.Dot(position - (Vector3d)runway.Center, runway.Direction);
            IsAtRunway = System.Math.Abs(along) <= runway.Length / 2 + 50 && System.Math.Abs(Place.lateral) < 200 && Place.height < 200;
            SteerPoint = (IsAtRunway && Place.distance <= 0) ? position + direction * 1000 : path.Point(LandingPath.SteerDistance(Place), 0, 0);

            RunwayName = LandingPath.RunwayNumber(NavGuidanceSystem.Heading(vessel.mainBody, Touchdown, direction)) + (isFixed || ways.Count < 2 ? "" : " (auto)");
            return true;
        }


        /// <summary>
        /// The runway and the end to land on. Automatic: the one the vessel is best lined up with. Next to the runway and
        /// above it the choice stays, and it only changes for one that is clearly better.
        /// </summary>
        private void ChooseWay(KKLaunchSite site, List<RunwayGeometry> runways, Vector3d position, Vector3d bodyCenter)
        {
            bool isNew = site != lastSite || ways.Count == 0 || !runways.Contains(ways[0].runway);
            if (isNew)
            {
                lastSite = site;
                isFixed = false;
                current = 0;
                ways.Clear();
                foreach (RunwayGeometry geometry in runways)
                {
                    ways.Add(new Way { runway = geometry, otherWay = false });
                    if (geometry.HasBothEnds)
                    {
                        ways.Add(new Way { runway = geometry, otherWay = true });
                    }
                }
            }
            if (!isFixed && (isNew || !IsBeside(ways[current].runway, position)))
            {
                double[] angles = new double[ways.Count];
                for (int i = 0; i < angles.Length; i++)
                {
                    Vector3d touchdown = ways[i].runway.Touchdown(ways[i].otherWay);
                    angles[i] = LandingPath.AngleToApproach(position, touchdown, ways[i].runway.LandingDirection(ways[i].otherWay), bodyCenter);
                }
                current = LandingPath.BestApproach(angles, isNew ? -1 : current);
            }
            runway = ways[current].runway;
            otherWay = ways[current].otherWay;
        }


        private static bool IsBeside(RunwayGeometry geometry, Vector3d position)
        {
            Vector3d offset = position - (Vector3d)geometry.Center;
            double along = Vector3d.Dot(offset, geometry.Direction);
            return System.Math.Abs(along) <= geometry.Length / 2 && offset.sqrMagnitude < maxBeside * maxBeside;
        }


        #region drawing

        private void Draw()
        {
            if (root == null)
            {
                CreateLines();
            }
            Color color = ColorOf(Advice.state);
            Vector3 camera = FlightCamera.fetch.mainCamera.transform.position;

            for (int i = 0; i < frames.Length; i++)
            {
                float distance = frameDistances[i];
                // not the ones the vessel has passed
                bool isAhead = !LandingPath.IsOnApproach(Place) || distance < Place.distance - 60;
                frames[i].enabled = isAhead;
                if (!isAhead)
                {
                    continue;
                }
                double height = path.PathHeight(distance);
                double halfWidth = 26 + distance * 0.012;
                double halfHeight = 15 + distance * 0.008;
                double bottom = System.Math.Max(height - halfHeight, 2);
                corners[0] = path.Point(distance, -halfWidth, bottom);
                corners[1] = path.Point(distance, halfWidth, bottom);
                corners[2] = path.Point(distance, halfWidth, height + halfHeight);
                corners[3] = path.Point(distance, -halfWidth, height + halfHeight);
                color.a = Mathf.Lerp(0.9f, 0.35f, distance / 10000f);
                SetLine(frames[i], color, camera);
            }

            runway.TouchdownZone(otherWay, corners);
            color.a = 0.9f;
            SetLine(zone, color, camera);
        }


        private void SetLine(LineRenderer line, Color color, Vector3 camera)
        {
            line.SetPositions(corners);
            line.startColor = color;
            line.endColor = color;
            // thinner far away, but never less than a pixel
            float width = 0.35f + Vector3.Distance(camera, corners[0]) * 0.0016f;
            line.startWidth = width;
            line.endWidth = width;
        }


        private void CreateLines()
        {
            material = LineMaterial();
            root = new GameObject("KK_LandingGuide");
            frames = new LineRenderer[frameDistances.Length];
            for (int i = 0; i < frames.Length; i++)
            {
                frames[i] = NewLine("Frame");
            }
            zone = NewLine("TouchdownZone");
        }


        private LineRenderer NewLine(string name)
        {
            GameObject holder = new GameObject(name);
            holder.transform.SetParent(root.transform, false);
            LineRenderer line = holder.AddComponent<LineRenderer>();
            line.useWorldSpace = true;
            line.loop = true;
            line.positionCount = 4;
            line.numCornerVertices = 2;
            line.sharedMaterial = material;
            line.shadowCastingMode = ShadowCastingMode.Off;
            line.receiveShadows = false;
            return line;
        }


        /// <summary>Unlit and see-through, in the lines' own colors; what is in front of them hides them</summary>
        internal static Material LineMaterial()
        {
            Shader shader = Shader.Find("Hidden/Internal-Colored");
            if (shader == null)
            {
                return new Material(Shader.Find("Legacy Shaders/Particles/Alpha Blended")) { mainTexture = Texture2D.whiteTexture };
            }
            Material lines = new Material(shader) { hideFlags = HideFlags.HideAndDontSave };
            lines.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
            lines.SetInt("_DstBlend", (int)BlendMode.OneMinusSrcAlpha);
            lines.SetInt("_Cull", (int)CullMode.Off);
            lines.SetInt("_ZWrite", 0);
            lines.SetInt("_ZTest", (int)CompareFunction.LessEqual);
            lines.renderQueue = 3100;
            return lines;
        }

        #endregion
    }
}
