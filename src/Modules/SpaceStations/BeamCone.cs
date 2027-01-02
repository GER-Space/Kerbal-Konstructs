using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace KerbalKonstructs.Modules.SpaceStations
{
    /// <summary>
    /// Shows where the tractor beam works: a cone of dots in front of the wharf. Yellow: fly in here; green: the beam can take
    /// the ship; blue: the beam moves a ship. Faint when the ship is inside, so the view stays free.
    /// </summary>
    internal class BeamCone
    {
        private const int rings = 26;
        private const int dotsPerRing = 36;

        private static readonly Color waitColor = new Color(1f, 0.76f, 0.1f);
        private static readonly Color readyColor = new Color(0.49f, 0.88f, 0.18f);
        private static readonly Color pullColor = new Color(0.35f, 0.75f, 1f);

        private readonly SpaceStation station;
        private GameObject holder;
        private MeshRenderer renderer;
        private Mesh mesh;
        private Material material;
        private Color color = Color.clear;


        internal BeamCone(SpaceStation station)
        {
            this.station = station;
        }


        internal void Remove()
        {
            if (holder != null)
            {
                Object.Destroy(holder);
            }
            if (mesh != null)
            {
                Object.Destroy(mesh);
            }
            if (material != null)
            {
                Object.Destroy(material);
            }
        }


        /// <summary>Every frame</summary>
        internal void Update(Vessel vessel, StationBeam beam)
        {
            bool isVisible = station.IsShown && !station.IsAboard(vessel) && !vessel.isEVA;
            if (holder == null)
            {
                if (!isVisible)
                {
                    return;
                }
                Create();
            }
            if (renderer.enabled != isVisible)
            {
                renderer.enabled = isVisible;
                color = Color.clear;
            }
            if (!isVisible)
            {
                return;
            }

            bool isInside = station.layout.IsInBeam(station.Transform.InverseTransformPoint(vessel.CoM));
            Color target = beam.IsMoving ? pullColor : (isInside && beam.Speed(vessel) <= StationBeam.maxCatchSpeed) ? readyColor : waitColor;
            target.a = isInside ? 0.3f : 0.6f;
            color = Color.Lerp(color, target, Time.unscaledDeltaTime * 4f);
            material.SetColor("_Color", color);
        }


        private void Create()
        {
            mesh = CreateMesh(station.layout);
            material = LandingGuide.LineMaterial();
            holder = new GameObject("KK_BeamCone") { layer = SpaceStation.Layer };
            holder.transform.SetParent(station.Transform, false);
            holder.AddComponent<MeshFilter>().sharedMesh = mesh;
            renderer = holder.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
        }


        /// <summary>
        /// Small octahedrons on the cone, larger to its end; the last ring has more of them: up to here one has to fly
        /// </summary>
        private static Mesh CreateMesh(StationLayout layout)
        {
            List<Vector3> vertices = new List<Vector3>();
            List<int> triangles = new List<int>();
            for (int ring = 0; ring <= rings; ring++)
            {
                float part = (float)ring / rings;
                // closer together near the station
                float distance = layout.beamRange * Mathf.Pow(part, 1.3f);
                float radius = layout.BeamRadius(distance);
                float size = Mathf.Lerp(0.15f, 0.7f, part);
                int dots = (ring == rings) ? dotsPerRing * 4 : dotsPerRing;
                for (int i = 0; i < dots; i++)
                {
                    // every second ring is turned by half a dot
                    float angle = (i + (ring % 2) * 0.5f) * 2f * Mathf.PI / dots;
                    AddDot(vertices, triangles, layout.mouth + new Vector3(Mathf.Cos(angle) * radius, Mathf.Sin(angle) * radius, distance), size);
                }
            }
            Mesh mesh = new Mesh { name = "KK_BeamCone" };
            mesh.SetVertices(vertices);
            mesh.SetTriangles(triangles, 0);
            Color[] colors = new Color[vertices.Count];
            for (int i = 0; i < colors.Length; i++)
            {
                colors[i] = Color.white;
            }
            mesh.colors = colors;
            mesh.RecalculateBounds();
            return mesh;
        }


        private static void AddDot(List<Vector3> vertices, List<int> triangles, Vector3 position, float size)
        {
            int first = vertices.Count;
            vertices.Add(position + Vector3.up * size);
            vertices.Add(position + Vector3.right * size);
            vertices.Add(position + Vector3.forward * size);
            vertices.Add(position + Vector3.left * size);
            vertices.Add(position + Vector3.back * size);
            vertices.Add(position + Vector3.down * size);
            for (int i = 0; i < 4; i++)
            {
                int a = first + 1 + i;
                int b = first + 1 + (i + 1) % 4;
                triangles.Add(first);
                triangles.Add(a);
                triangles.Add(b);
                triangles.Add(first + 5);
                triangles.Add(b);
                triangles.Add(a);
            }
        }
    }
}
