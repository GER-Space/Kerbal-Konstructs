using KerbalKonstructs.Core;
using KerbalKonstructs.UI;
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
        internal enum RunwayEnd { Auto, Spawn, Other }

        /// <summary>The guide shows nothing farther away than this from the touchdown point (m)</summary>
        internal const double range = 20000;

        internal static readonly Color onPathColor = new Color(0.49f, 0.88f, 0.18f);
        internal static readonly Color offColor = new Color(1f, 0.76f, 0.1f);
        internal static readonly Color tooLowColor = new Color(1f, 0.35f, 0.27f);

        // distances of the frames to the touchdown point: none close to it, they would hide the runway
        private static readonly float[] frameDistances = { 300f, 500f, 750f, 1000f, 1500f, 2000f, 2500f, 3000f, 3500f, 4000f, 4500f, 5000f, 5500f, 6000f, 6500f, 7000f, 7500f, 8000f, 8500f, 9000f, 9500f, 10000f };
        private static readonly float[] glideAngles = { 3f, 6f, 12f };

        // chosen in the navigation window, kept for the game session
        internal static bool isOn = true;
        private static int glideIndex = 0;
        private static RunwayEnd end = RunwayEnd.Auto;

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
        // the end that is landed on, when it's chosen automatically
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
        /// The runway button: from automatic to the end that isn't landed on now, then the other one, then automatic again
        /// </summary>
        internal void NextEnd()
        {
            RunwayEnd current = otherWay ? RunwayEnd.Other : RunwayEnd.Spawn;
            RunwayEnd opposite = otherWay ? RunwayEnd.Spawn : RunwayEnd.Other;
            if (end == RunwayEnd.Auto)
            {
                end = opposite;
                firstChosen = opposite;
            }
            else
            {
                end = (current == firstChosen) ? opposite : RunwayEnd.Auto;
            }
        }

        private static RunwayEnd firstChosen = RunwayEnd.Auto;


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
            runway = RunwayGeometry.Get(site);
            if (runway == null)
            {
                return false;
            }

            Vector3d position = vessel.GetWorldPos3D();
            ChooseEnd(site, position);
            Touchdown = runway.Touchdown(otherWay);
            Vector3d direction = runway.LandingDirection(otherWay);
            path = new LandingPath(vessel.mainBody.position, Touchdown, direction, GlideAngle);
            Place = path.Locate(position);
            Advice = path.Judge(Place);
            double along = Vector3d.Dot(position - (Vector3d)runway.Center, runway.Direction);
            IsAtRunway = System.Math.Abs(along) <= runway.Length / 2 + 50 && System.Math.Abs(Place.lateral) < 200 && Place.height < 200;
            SteerPoint = (IsAtRunway && Place.distance <= 0) ? position + direction * 1000 : path.Point(LandingPath.SteerDistance(Place), 0, 0);

            bool isFixed = end != RunwayEnd.Auto || !runway.HasBothEnds;
            RunwayName = LandingPath.RunwayNumber(NavGuidanceSystem.Heading(vessel.mainBody, Touchdown, direction)) + (isFixed ? "" : " (auto)");
            return true;
        }


        /// <summary>
        /// Automatic: the end the vessel comes from. Next to the runway and above it the choice stays.
        /// </summary>
        private void ChooseEnd(KKLaunchSite site, Vector3d position)
        {
            bool isNew = site != lastSite;
            if (isNew)
            {
                lastSite = site;
                end = RunwayEnd.Auto;
            }
            if (!runway.HasBothEnds)
            {
                otherWay = false;
                return;
            }
            if (end != RunwayEnd.Auto)
            {
                otherWay = end == RunwayEnd.Other;
                return;
            }
            double along = Vector3d.Dot(position - (Vector3d)runway.Center, runway.Direction);
            if (isNew || System.Math.Abs(along) > runway.Length / 2)
            {
                otherWay = along > 0;
            }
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
        private static Material LineMaterial()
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
