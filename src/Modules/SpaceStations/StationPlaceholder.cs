using System.Collections.Generic;
using UnityEngine;

namespace KerbalKonstructs.Modules.SpaceStations
{
    /// <summary>
    /// A simple model for the prototype, made of boxes: the wharf with its deck, walls and lights, a core behind it and
    /// solar panels. Real models replace it later.
    /// </summary>
    internal static class StationPlaceholder
    {
        private const float wall = 2f;
        /// <summary>One repetition of the panel texture (m)</summary>
        private const float panelSize = 8f;

        private static Texture2D panels;

        private static readonly Color hullColor = new Color(0.72f, 0.74f, 0.77f);
        private static readonly Color darkColor = new Color(0.32f, 0.34f, 0.38f);
        private static readonly Color deckColor = new Color(0.45f, 0.47f, 0.5f);
        private static readonly Color markColor = new Color(0.95f, 0.72f, 0.1f);
        private static readonly Color solarColor = new Color(0.1f, 0.14f, 0.32f);
        private static readonly Color lampColor = new Color(0.85f, 0.95f, 1f);


        internal static void Build(Transform root, StationLayout layout)
        {
            Bounds hall = layout.hall;
            Vector3 center = hall.center;
            Vector3 size = hall.size;
            float back = hall.min.z;
            float front = hall.max.z;

            Material hull = Hull(hullColor);
            Material dark = Hull(darkColor);
            Material deck = Hull(deckColor);
            Material mark = Plain(markColor);
            Material lamp = Plain(lampColor);
            Material solar = Hull(solarColor);

            // the wharf
            Box(root, "Deck", new Vector3(center.x, -wall / 2f, center.z), new Vector3(size.x + 2 * wall, wall, size.z), deck);
            Box(root, "Ceiling", new Vector3(center.x, size.y + wall / 2f, center.z), new Vector3(size.x + 2 * wall, wall, size.z), hull);
            Box(root, "Left", new Vector3(hall.min.x - wall / 2f, center.y, center.z), new Vector3(wall, size.y, size.z), hull);
            Box(root, "Right", new Vector3(hall.max.x + wall / 2f, center.y, center.z), new Vector3(wall, size.y, size.z), hull);
            Box(root, "Back", new Vector3(center.x, center.y, back - wall / 2f), new Vector3(size.x + 2 * wall, size.y + 2 * wall, wall), dark);

            // the berth: a frame on the deck, and a line to the opening
            Vector3 berth = layout.berth;
            float halfWidth = layout.maxShip.x / 2f;
            float halfLength = 20f;
            Box(root, "Mark", berth + new Vector3(-halfWidth, 0.02f, 0f), new Vector3(0.6f, 0.04f, halfLength * 2f), mark, false);
            Box(root, "Mark", berth + new Vector3(halfWidth, 0.02f, 0f), new Vector3(0.6f, 0.04f, halfLength * 2f), mark, false);
            Box(root, "Mark", berth + new Vector3(0f, 0.02f, -halfLength), new Vector3(halfWidth * 2f, 0.04f, 0.6f), mark, false);
            Box(root, "Mark", berth + new Vector3(0f, 0.02f, halfLength), new Vector3(halfWidth * 2f, 0.04f, 0.6f), mark, false);
            Box(root, "Mark", new Vector3(0f, 0.02f, (berth.z + halfLength + front) / 2f), new Vector3(1.2f, 0.04f, front - berth.z - halfLength), mark, false);

            // the rim of the opening
            Box(root, "Rim", new Vector3(center.x, -wall / 2f, front + 0.3f), new Vector3(size.x + 2 * wall, wall, 0.6f), mark);
            Box(root, "Rim", new Vector3(center.x, size.y + wall / 2f, front + 0.3f), new Vector3(size.x + 2 * wall, wall, 0.6f), mark);
            Box(root, "Rim", new Vector3(hall.min.x - wall / 2f, center.y, front + 0.3f), new Vector3(wall, size.y, 0.6f), mark);
            Box(root, "Rim", new Vector3(hall.max.x + wall / 2f, center.y, front + 0.3f), new Vector3(wall, size.y, 0.6f), mark);

            // light
            for (int i = 0; i < 3; i++)
            {
                float z = Mathf.Lerp(back, front, (i + 0.5f) / 3f);
                foreach (float x in new[] { -size.x / 4f, size.x / 4f })
                {
                    Box(root, "Lamp", new Vector3(x, size.y - 0.2f, z), new Vector3(1.5f, 0.4f, 16f), lamp, false);
                }
                Lamp(root, new Vector3(0f, size.y - 4f, z));
            }

            // the core behind the wharf, and the solar panels
            Box(root, "Core", new Vector3(0f, center.y, back - wall - 30f), new Vector3(44f, 64f, 60f), hull);
            Box(root, "CoreBelt", new Vector3(0f, center.y, back - wall - 30f), new Vector3(46f, 8f, 62f), dark);
            Box(root, "Tower", new Vector3(0f, center.y + 52f, back - wall - 30f), new Vector3(16f, 40f, 16f), hull);
            Box(root, "Tower", new Vector3(0f, center.y - 52f, back - wall - 30f), new Vector3(16f, 40f, 16f), hull);
            foreach (float side in new[] { -1f, 1f })
            {
                Box(root, "Boom", new Vector3(side * 92f, center.y, back - wall - 30f), new Vector3(140f, 3f, 3f), dark);
                for (int i = 0; i < 3; i++)
                {
                    Box(root, "Panel", new Vector3(side * (60f + i * 42f), center.y, back - wall - 30f), new Vector3(36f, 0.5f, 90f), solar);
                }
            }
        }


        #region pieces

        private static void Box(Transform root, string name, Vector3 position, Vector3 size, Material material, bool isSolid = true)
        {
            GameObject box = new GameObject(name) { layer = SpaceStation.Layer };
            box.transform.SetParent(root, false);
            box.transform.localPosition = position;
            box.AddComponent<MeshFilter>().sharedMesh = BoxMesh(size);
            box.AddComponent<MeshRenderer>().sharedMaterial = material;
            if (isSolid)
            {
                box.AddComponent<BoxCollider>().size = size;
            }
        }


        private static void Lamp(Transform root, Vector3 position)
        {
            GameObject lamp = new GameObject("Light") { layer = SpaceStation.Layer };
            lamp.transform.SetParent(root, false);
            lamp.transform.localPosition = position;
            Light light = lamp.AddComponent<Light>();
            light.type = LightType.Point;
            light.range = 65f;
            light.intensity = 1.1f;
            light.color = lampColor;
            light.shadows = LightShadows.None;
            light.renderMode = LightRenderMode.ForcePixel;
        }


        /// <summary>A box with its middle at the origin. The texture has the same size on all sides.</summary>
        private static Mesh BoxMesh(Vector3 size)
        {
            List<Vector3> vertices = new List<Vector3>();
            List<Vector3> normals = new List<Vector3>();
            List<Vector2> uvs = new List<Vector2>();
            List<int> triangles = new List<int>();
            foreach (Vector3 normal in new[] { Vector3.up, Vector3.down, Vector3.left, Vector3.right, Vector3.forward, Vector3.back })
            {
                Vector3 right = (normal.y != 0f) ? Vector3.right : Vector3.Cross(normal, Vector3.up);
                Vector3 up = Vector3.Cross(right, normal);
                float width = Mathf.Abs(Vector3.Dot(size, right));
                float height = Mathf.Abs(Vector3.Dot(size, up));
                Vector3 middle = Vector3.Scale(normal, size) / 2f;
                int first = vertices.Count;
                for (int i = 0; i < 4; i++)
                {
                    float x = (i == 1 || i == 2) ? 0.5f : -0.5f;
                    float y = (i >= 2) ? 0.5f : -0.5f;
                    vertices.Add(middle + right * (x * width) + up * (y * height));
                    normals.Add(normal);
                    uvs.Add(new Vector2(x * width, y * height) / panelSize);
                }
                // seen from outside clockwise
                bool isClockwise = Vector3.Dot(Vector3.Cross(up, right), normal) > 0f;
                triangles.AddRange(isClockwise
                    ? new[] { first, first + 3, first + 2, first, first + 2, first + 1 }
                    : new[] { first, first + 2, first + 3, first, first + 1, first + 2 });
            }
            Mesh mesh = new Mesh { name = "KK_Box" };
            mesh.SetVertices(vertices);
            mesh.SetNormals(normals);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateBounds();
            return mesh;
        }


        private static Material Hull(Color color)
        {
            Material material = new Material(Shader.Find("KSP/Diffuse") ?? Shader.Find("Diffuse"));
            material.SetTexture("_MainTex", Panels());
            material.SetColor("_Color", color);
            return material;
        }


        private static Material Plain(Color color)
        {
            Material material = new Material(Shader.Find("KSP/Unlit") ?? Shader.Find("Unlit/Color"));
            material.SetTexture("_MainTex", Texture2D.whiteTexture);
            material.SetColor("_Color", color);
            return material;
        }


        /// <summary>Hull panels: plates with slightly different brightness and dark gaps</summary>
        private static Texture2D Panels()
        {
            if (panels != null)
            {
                return panels;
            }
            const int size = 256;
            const int plates = 4;
            panels = new Texture2D(size, size, TextureFormat.RGB24, true) { name = "KK_StationPanels", wrapMode = TextureWrapMode.Repeat, anisoLevel = 4 };
            System.Random random = new System.Random(7);
            float[] brightness = new float[plates * plates];
            for (int i = 0; i < brightness.Length; i++)
            {
                brightness[i] = 0.84f + (float)random.NextDouble() * 0.16f;
            }
            Color[] pixels = new Color[size * size];
            const int plate = size / plates;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    bool isGap = x % plate < 2 || y % plate < 2;
                    float value = isGap ? 0.5f : brightness[(y / plate) * plates + x / plate];
                    pixels[y * size + x] = new Color(value, value, value);
                }
            }
            panels.SetPixels(pixels);
            panels.Apply(true, true);
            return panels;
        }

        #endregion
    }
}
