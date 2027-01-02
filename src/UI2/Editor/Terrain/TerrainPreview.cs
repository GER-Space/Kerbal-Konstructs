using KerbalKonstructs.Core;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using UnityEngine;
using UnityEngine.Rendering;

namespace KerbalKonstructs.UI2
{
    /// <summary>
    /// Shows what a map decal will do to the terrain before it's applied: dots on the surface the decal makes with the
    /// editor's current settings, and a line on the ground around the part of the terrain it changes (with cull black only
    /// around the parts that aren't black). Dots and line below the terrain show faintly through it.
    /// The heights are worked out like KSP does it (PQSMod_MapDecal.OnVertexBuildHeight): the decal's square is mapped to
    /// the height map (u, v), the height map is sampled, faded out at the edges (smoothing, the map's alpha) and blended
    /// into the ground without this decal (KSP's PQS.GetSurfaceHeight while the decal's height map is taken away).
    /// The ground is sampled a few rows per frame when the decal moves, turns or changes its size; everything else (map,
    /// deformity, altitude, smoothing, cull black) only needs the samples it has.
    /// The real terrain has a vertex every few meters, so details smaller than that come out softer than the dots.
    /// </summary>
    internal class TerrainPreview
    {
        private const double targetSpacing = 3d;
        private const int minCells = 16, maxCells = 96;
        // field values above this are inside (KSP: smoothing and, with cull black, the height above 0)
        private const float inside = 1e-4f;
        // milliseconds per frame for sampling the ground
        private const double frameBudget = 5d;

        private static readonly Color dotColor = new Color(0.45f, 0.9f, 1f, 1f);
        private static readonly Color lineColor = new Color(1f, 0.85f, 0.2f, 1f);
        private static Material visibleMaterial, hiddenMaterial;

        private MapDecalInstance decal;
        private CelestialBody body;

        // the square of the decal: (n + 1)² samples, row by row (i along u, j along v)
        private int n;
        private Vector3d[] directions;
        private double[] ground;
        private int sampledRows;
        private bool sampled;
        private string geometryKey;
        private string shapeKey;

        // the decal's center and frame when the samples were made
        private Vector3d centerDirection;
        private double pqsRadius;

        private GameObject root;
        private MeshFilter dots, outline;
        private Watchdog watchdog;
        private readonly Stopwatch watch = new Stopwatch();


        /// <summary>
        /// Every frame while the editor is open: follows the decal's settings. show: whether the preview is wanted
        /// </summary>
        internal void Update(MapDecalInstance selected, bool show)
        {
            if (watchdog != null)
            {
                watchdog.lastUpdate = Time.frameCount;
            }
            if (!show || selected == null || selected.gameObject == null || selected.CelestialBody == null || selected.CelestialBody.pqsController == null)
            {
                Hide();
                return;
            }
            if (selected != decal || selected.CelestialBody != body)
            {
                Clear();
                decal = selected;
                body = selected.CelestialBody;
            }

            body.GetLatLonAlt(decal.gameObject.transform.position, out double latitude, out double longitude, out double _);
            string geometry = string.Join("|", latitude.ToString("R"), longitude.ToString("R"), decal.Radius.ToString("R"), decal.Angle.ToString("R"));
            if (geometry != geometryKey)
            {
                geometryKey = geometry;
                shapeKey = null;
                StartSampling(latitude, longitude);
                // the old dots are somewhere else now
                SetVisible(false);
            }
            if (!sampled)
            {
                SampleSome();
                if (!sampled)
                {
                    return;
                }
            }

            string shape = string.Join("|", decal.HeightMapName, decal.ColorMapName, decal.HeightMapDeformity.ToString("R"), decal.UseAbsolut, decal.AbsolutOffset.ToString("R"),
                decal.SmoothHeight.ToString("R"), decal.UseAlphaHeightSmoothing, decal.CullBlack);
            if (shape != shapeKey)
            {
                shapeKey = shape;
                Build();
            }
            SetVisible(true);
        }


        /// <summary>Hides the preview; the samples are kept</summary>
        internal void Hide()
        {
            SetVisible(false);
        }


        /// <summary>Forgets the decal and removes the preview</summary>
        internal void Clear()
        {
            if (root != null)
            {
                UnityEngine.Object.Destroy(dots.sharedMesh);
                UnityEngine.Object.Destroy(outline.sharedMesh);
                UnityEngine.Object.Destroy(root);
            }
            root = null;
            watchdog = null;
            decal = null;
            body = null;
            geometryKey = null;
            shapeKey = null;
            sampled = false;
        }


        #region Ground

        /// <summary>
        /// The directions of the samples (PQS frame) for the decal at that spot, as KSP maps them to the height map:
        /// u = (x × R / radius + 1) / 2 and v likewise from z, where x, z are the direction turned by the decal's rotation
        /// </summary>
        private void StartSampling(double latitude, double longitude)
        {
            PQS pqs = body.pqsController;
            pqsRadius = pqs.radius;
            double radius = Math.Max(1d, decal.Radius);
            n = Mathf.Clamp((int)Math.Round(2d * radius / targetSpacing), minCells, maxCells);
            int count = (n + 1) * (n + 1);
            if (directions == null || directions.Length != count)
            {
                directions = new Vector3d[count];
                ground = new double[count];
            }

            centerDirection = body.GetRelSurfaceNVector(latitude, longitude).normalized;
            Quaternion rot = Quaternion.AngleAxis(decal.Angle, Vector3.up) * Quaternion.FromToRotation((Vector3)centerDirection, Vector3.up);
            Quaternion back = Quaternion.Inverse(rot);
            double scale = radius / pqsRadius;
            for (int i = 0; i <= n; i++)
            {
                for (int j = 0; j <= n; j++)
                {
                    double x = (2d * i / n - 1d) * scale, z = (2d * j / n - 1d) * scale;
                    double y = Math.Sqrt(Math.Max(0d, 1d - x * x - z * z));
                    Vector3 turned = back * new Vector3((float)x, (float)y, (float)z);
                    directions[i * (n + 1) + j] = ((Vector3d)turned).normalized;
                }
            }
            sampledRows = 0;
            sampled = false;
        }


        /// <summary>
        /// The ground without this decal, a few rows per frame: KSP's height of the terrain while the decal has no height
        /// map (then it leaves every vertex alone); the map is put back before anything else can build terrain
        /// </summary>
        private void SampleSome()
        {
            PQS pqs = body.pqsController;
            PQSMod_MapDecal mod = decal.mapDecal;
            MapSO map = mod != null ? mod.heightMap : null;
            watch.Reset();
            watch.Start();
            try
            {
                if (mod != null)
                {
                    mod.heightMap = null;
                }
                while (sampledRows <= n && watch.Elapsed.TotalMilliseconds < frameBudget)
                {
                    int row = sampledRows * (n + 1);
                    for (int j = 0; j <= n; j++)
                    {
                        ground[row + j] = pqs.GetSurfaceHeight(directions[row + j]);
                    }
                    sampledRows++;
                }
            }
            finally
            {
                if (mod != null)
                {
                    mod.heightMap = map;
                }
                watch.Stop();
            }
            sampled = sampledRows > n;
        }

        #endregion


        #region Shape

        /// <summary>KSP's fading at the edges of the square (PQSMod_MapDecal.GetHeightSmoothing)</summary>
        private static float Smoothing(float u, float v, float smoothHeight)
        {
            float rate = 1f / smoothHeight, far = 1f - smoothHeight;
            float su = u < smoothHeight ? u * rate : (u > far ? (1f - u) * rate : 1f);
            float sv = v < smoothHeight ? v * rate : (v > far ? (1f - v) * rate : 1f);
            return Mathf.Min(su, sv);
        }


        /// <summary>
        /// The new surface at every sample and the field the outline follows (above inside: the decal changes the
        /// ground there), then the dots and the line
        /// </summary>
        private void Build()
        {
            MapSO map = DecalsDatabase.FindHeightMap(decal.HeightMapName)?.map;
            bool colorOnly = map == null;
            if (colorOnly && DecalsDatabase.FindColorMap(decal.ColorMapName) == null)
            {
                // a decal without maps changes nothing
                SetMeshes(new Shape(), new Shape());
                return;
            }

            int count = (n + 1) * (n + 1);
            double[] height = new double[count];
            float[] field = new float[count];
            float smoothHeight = decal.SmoothHeight;
            for (int i = 0; i <= n; i++)
            {
                float u = (float)i / n;
                for (int j = 0; j <= n; j++)
                {
                    float v = (float)j / n;
                    int k = i * (n + 1) + j;
                    height[k] = ground[k];
                    if (colorOnly)
                    {
                        // the color covers the whole square
                        field[k] = 1f;
                        continue;
                    }
                    MapSO.HeightAlpha ha = map.GetPixelHeightAlpha(u, v);
                    float smooth = Smoothing(u, v, smoothHeight);
                    if (decal.UseAlphaHeightSmoothing)
                    {
                        smooth *= ha.alpha;
                    }
                    field[k] = decal.CullBlack ? Mathf.Min(smooth, ha.height) : smooth;
                    if (smooth <= 0f || (decal.CullBlack && ha.height <= 0f))
                    {
                        continue;
                    }
                    double target = decal.UseAbsolut
                        ? pqsRadius + decal.AbsolutOffset + decal.HeightMapDeformity * ha.height
                        : ground[k] + decal.HeightMapDeformity * ha.height;
                    height[k] = target * smooth + ground[k] * (1d - smooth);
                }
            }

            if (root == null)
            {
                CreateObjects();
            }
            Transform frame = root.transform;
            frame.SetParent(body.transform, false);
            frame.position = WorldPosition(centerDirection, ground[(n / 2) * (n + 1) + n / 2]);
            frame.rotation = Quaternion.identity;

            double spacing = 2d * decal.Radius / n;
            float dotSize = Mathf.Clamp((float)(spacing * 0.12d), 0.15f, 3f);
            float lineWidth = Mathf.Clamp((float)(spacing * 0.2d), 0.25f, 4f);
            Vector3 up = (WorldPosition(centerDirection, pqsRadius + 1d) - WorldPosition(centerDirection, pqsRadius));
            up = frame.InverseTransformDirection(up).normalized;
            Vector3 east = Vector3.Cross(up, Vector3.up);
            if (east.sqrMagnitude < 1e-6f)
            {
                east = Vector3.Cross(up, Vector3.right);
            }
            east.Normalize();
            Vector3 north = Vector3.Cross(east, up);

            Shape dotShape = new Shape();
            if (!colorOnly)
            {
                for (int k = 0; k < count; k++)
                {
                    if (field[k] > inside)
                    {
                        Vector3 p = frame.InverseTransformPoint(WorldPosition(directions[k], height[k])) + up * dotSize;
                        dotShape.AddDot(p, up, east, north, dotSize);
                    }
                }
            }

            Shape lineShape = new Shape();
            foreach (KeyValuePair<Vector3d, Vector3d> segment in Contour(field, height))
            {
                Vector3 a = frame.InverseTransformPoint(segment.Key) + up * lineWidth;
                Vector3 b = frame.InverseTransformPoint(segment.Value) + up * lineWidth;
                lineShape.AddSegment(a, b, up, lineWidth);
            }
            SetMeshes(dotShape, lineShape);
        }


        /// <summary>A point of the PQS frame at that distance from the body's center, in world space</summary>
        private Vector3d WorldPosition(Vector3d direction, double distance)
        {
            // KSP's surface vector: (cos lat cos lon, sin lat, cos lat sin lon)
            double latitude = Math.Asin(Math.Max(-1d, Math.Min(1d, direction.y))) * (180d / Math.PI);
            double longitude = Math.Atan2(direction.z, direction.x) * (180d / Math.PI);
            return body.GetWorldSurfacePosition(latitude, longitude, distance - body.Radius);
        }


        /// <summary>
        /// The line where the field crosses the inside value (marching squares, the crossing found along the edges).
        /// The square is surrounded by outside, so the line closes at its border when the decal reaches it
        /// </summary>
        private IEnumerable<KeyValuePair<Vector3d, Vector3d>> Contour(float[] field, double[] height)
        {
            for (int i = -1; i <= n; i++)
            {
                for (int j = -1; j <= n; j++)
                {
                    // corners: 0 (i, j), 1 (i + 1, j), 2 (i + 1, j + 1), 3 (i, j + 1)
                    float f0 = Field(field, i, j), f1 = Field(field, i + 1, j), f2 = Field(field, i + 1, j + 1), f3 = Field(field, i, j + 1);
                    int index = (f0 > inside ? 1 : 0) | (f1 > inside ? 2 : 0) | (f2 > inside ? 4 : 0) | (f3 > inside ? 8 : 0);
                    if (index == 0 || index == 15)
                    {
                        continue;
                    }
                    bool middleInside = (f0 + f1 + f2 + f3) / 4f > inside;
                    foreach (int[] pair in Segments(index, middleInside))
                    {
                        yield return new KeyValuePair<Vector3d, Vector3d>(EdgePoint(field, height, i, j, pair[0]), EdgePoint(field, height, i, j, pair[1]));
                    }
                }
            }
        }


        // edges of a cell: 0 bottom (corner 0-1), 1 right (1-2), 2 top (2-3), 3 left (3-0)
        private static readonly int[][][] segmentTable =
        {
            new int[0][],
            new[] { new[] { 3, 0 } },
            new[] { new[] { 0, 1 } },
            new[] { new[] { 3, 1 } },
            new[] { new[] { 1, 2 } },
            null,
            new[] { new[] { 0, 2 } },
            new[] { new[] { 3, 2 } },
            new[] { new[] { 2, 3 } },
            new[] { new[] { 0, 2 } },
            null,
            new[] { new[] { 1, 2 } },
            new[] { new[] { 1, 3 } },
            new[] { new[] { 0, 1 } },
            new[] { new[] { 3, 0 } },
            new int[0][]
        };

        private static int[][] Segments(int index, bool middleInside)
        {
            if (index == 5)
            {
                // corners 0 and 2 inside: joined through the middle, or two corners on their own
                return middleInside ? new[] { new[] { 0, 1 }, new[] { 2, 3 } } : new[] { new[] { 3, 0 }, new[] { 1, 2 } };
            }
            if (index == 10)
            {
                return middleInside ? new[] { new[] { 3, 0 }, new[] { 1, 2 } } : new[] { new[] { 0, 1 }, new[] { 2, 3 } };
            }
            return segmentTable[index];
        }


        private float Field(float[] field, int i, int j)
        {
            if (i < 0 || j < 0 || i > n || j > n)
            {
                return 0f;
            }
            return field[i * (n + 1) + j];
        }


        /// <summary>Where the field crosses the inside value on that edge of the cell, on the new surface</summary>
        private Vector3d EdgePoint(float[] field, double[] height, int i, int j, int edge)
        {
            int ai, aj, bi, bj;
            switch (edge)
            {
                case 0: ai = i; aj = j; bi = i + 1; bj = j; break;
                case 1: ai = i + 1; aj = j; bi = i + 1; bj = j + 1; break;
                case 2: ai = i + 1; aj = j + 1; bi = i; bj = j + 1; break;
                default: ai = i; aj = j + 1; bi = i; bj = j; break;
            }
            float fa = Field(field, ai, aj), fb = Field(field, bi, bj);
            double t = Math.Abs(fb - fa) > 1e-9f ? (inside - fa) / (fb - fa) : 0.5d;
            t = Math.Max(0d, Math.Min(1d, t));
            // the samples outside the square lie on its border
            int ka = Clamp(ai) * (n + 1) + Clamp(aj), kb = Clamp(bi) * (n + 1) + Clamp(bj);
            Vector3d direction = (directions[ka] * (1d - t) + directions[kb] * t).normalized;
            double distance = height[ka] * (1d - t) + height[kb] * t;
            return WorldPosition(direction, distance);
        }

        private int Clamp(int index) => Math.Max(0, Math.Min(n, index));

        #endregion


        #region Drawing

        /// <summary>
        /// Hides the preview when the editor stops updating it without closing (e.g. a scene change: the preview hangs
        /// on the body, which stays)
        /// </summary>
        private class Watchdog : MonoBehaviour
        {
            internal int lastUpdate;

            private void LateUpdate()
            {
                if (Time.frameCount - lastUpdate > 2)
                {
                    gameObject.SetActive(false);
                }
            }
        }


        /// <summary>Vertices and triangles of the dots or the line</summary>
        private class Shape
        {
            internal readonly List<Vector3> vertices = new List<Vector3>();
            internal readonly List<int> triangles = new List<int>();

            private static readonly int[] octahedron = { 0, 2, 4, 0, 4, 3, 0, 3, 5, 0, 5, 2, 1, 4, 2, 1, 3, 4, 1, 5, 3, 1, 2, 5 };

            /// <summary>A small octahedron, so a dot looks the same from every side</summary>
            internal void AddDot(Vector3 p, Vector3 up, Vector3 east, Vector3 north, float size)
            {
                int first = vertices.Count;
                vertices.Add(p + up * size);
                vertices.Add(p - up * size);
                vertices.Add(p + east * size);
                vertices.Add(p - east * size);
                vertices.Add(p + north * size);
                vertices.Add(p - north * size);
                foreach (int corner in octahedron)
                {
                    triangles.Add(first + corner);
                }
            }

            /// <summary>A piece of the line: a flat band and an upright one, so it can be seen from above and from the side</summary>
            internal void AddSegment(Vector3 a, Vector3 b, Vector3 up, float width)
            {
                Vector3 along = b - a;
                if (along.sqrMagnitude < 1e-8f)
                {
                    return;
                }
                Vector3 side = Vector3.Cross(up, along).normalized * (width * 0.5f);
                Vector3 high = up * (width * 0.5f);
                AddQuad(a - side, b - side, b + side, a + side);
                AddQuad(a - high, b - high, b + high, a + high);
            }

            private void AddQuad(Vector3 a, Vector3 b, Vector3 c, Vector3 d)
            {
                int first = vertices.Count;
                vertices.Add(a);
                vertices.Add(b);
                vertices.Add(c);
                vertices.Add(d);
                triangles.Add(first);
                triangles.Add(first + 1);
                triangles.Add(first + 2);
                triangles.Add(first);
                triangles.Add(first + 2);
                triangles.Add(first + 3);
            }
        }


        private void CreateObjects()
        {
            if (visibleMaterial == null)
            {
                visibleMaterial = OverlayMaterial(CompareFunction.LessEqual, 0.9f);
                hiddenMaterial = OverlayMaterial(CompareFunction.Greater, 0.25f);
            }
            root = new GameObject("KK_TerrainPreview");
            watchdog = root.AddComponent<Watchdog>();
            watchdog.lastUpdate = Time.frameCount;
            dots = NewPart("Dots");
            outline = NewPart("Outline");
        }


        private MeshFilter NewPart(string name)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(root.transform, false);
            MeshFilter filter = go.AddComponent<MeshFilter>();
            filter.sharedMesh = new Mesh { name = "KK_TerrainPreview_" + name, indexFormat = IndexFormat.UInt32 };
            MeshRenderer renderer = go.AddComponent<MeshRenderer>();
            // one mesh, two passes: in front of the terrain and faintly behind it
            renderer.sharedMaterials = new[] { visibleMaterial, hiddenMaterial };
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            return filter;
        }


        private void SetMeshes(Shape dotShape, Shape lineShape)
        {
            if (root == null)
            {
                CreateObjects();
            }
            Fill(dots.sharedMesh, dotShape, dotColor);
            Fill(outline.sharedMesh, lineShape, lineColor);
        }


        /// <summary>The material's color is only the opacity of its pass; the color comes from the vertices</summary>
        private static void Fill(Mesh mesh, Shape shape, Color color)
        {
            mesh.Clear();
            mesh.SetVertices(shape.vertices);
            Color[] colors = new Color[shape.vertices.Count];
            for (int i = 0; i < colors.Length; i++)
            {
                colors[i] = color;
            }
            mesh.colors = colors;
            mesh.SetTriangles(shape.triangles, 0);
            mesh.RecalculateBounds();
        }


        private void SetVisible(bool visible)
        {
            if (root != null && root.activeSelf != visible)
            {
                root.SetActive(visible);
            }
        }


        /// <summary>Unlit, see-through, drawn over the scenery; the colors come from the vertices</summary>
        private static Material OverlayMaterial(CompareFunction zTest, float opacity)
        {
            Shader shader = Shader.Find("Hidden/Internal-Colored");
            if (shader == null)
            {
                Material fallback = new Material(Shader.Find("Legacy Shaders/Particles/Alpha Blended")) { mainTexture = Texture2D.whiteTexture };
                fallback.color = new Color(1f, 1f, 1f, opacity);
                return fallback;
            }
            Material material = new Material(shader) { hideFlags = HideFlags.HideAndDontSave };
            material.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
            material.SetInt("_DstBlend", (int)BlendMode.OneMinusSrcAlpha);
            material.SetInt("_Cull", (int)CullMode.Off);
            material.SetInt("_ZWrite", 0);
            material.SetInt("_ZTest", (int)zTest);
            material.color = new Color(1f, 1f, 1f, opacity);
            material.renderQueue = 3100;
            return material;
        }

        #endregion
    }
}
