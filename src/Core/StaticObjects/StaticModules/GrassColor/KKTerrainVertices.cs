using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace KerbalKonstructs.Core
{
    /// <summary>
    /// The terrain under a KK ground mesh, per vertex: the stock terrain changes its color and textures from vertex to
    /// vertex (the PQS vertex color, its altitude value, and on the texture array shaders the atlas slices by latitude and
    /// longitude), so a large static on a transition (a pad between beach and grass) needs more than the one sample at
    /// its origin.
    ///
    /// The terrain is sampled at seven points in a hex grid: the mesh's center and six points around it at the distance of
    /// its farthest vertex (in the planet's tangent plane, the first one in the renderer's forward direction). The hex
    /// splits into six triangles (center and two neighboring corners); every vertex lerps the values of the three corners
    /// of its triangle (barycentric weights, clamped to the triangle for vertices beyond the hex's edges). Meshes smaller
    /// than minHexRadius use the center only. From the samples: the terrain color per
    /// vertex (mesh colors, rgb; adjusted like the stock vertex shader) and the strengths of KK/Terrain's two layers per
    /// vertex (uv3: x layer A, y layer B). The two layers are the strongest over the whole mesh. _KKVertexTerrain = 1 makes
    /// KK/Terrain read them; the material's uniform color and weights stay as the fallback (the mesh averages).
    ///
    /// Sampling runs once per renderer and static position: the samples are kept per instance and renderer (also over a
    /// respawn) and only taken again when the static was moved, turned or scaled. Color changes in the grass editor and
    /// terrain quality changes reuse them. Meshes that can't be read (KSP's own KSC meshes) keep the uniform values.
    /// </summary>
    internal static partial class KKTerrainShader
    {
        /// <summary>
        /// A mesh whose farthest vertex is closer to its center than this (meters) gets only the center sample
        /// </summary>
        private const double minHexRadius = 5d;

        /// <summary>
        /// A vertex blends this many samples: the corners of its hex triangle
        /// </summary>
        private const int blendSamples = 3;

        private static readonly int vertexTerrainID = Shader.PropertyToID("_KKVertexTerrain");


        /// <summary>
        /// The samples of one ground mesh: where it was when they were taken, which vertex uses which sample, and the PQS
        /// vertex color per sample (alpha: altitude value). The atlas strengths per sample are added when first needed.
        /// </summary>
        private class VertexSamples
        {
            internal Vector3d origin;
            internal Quaternion rotation;
            internal Vector3 scale;
            internal int vertexCount;
            internal Vector3d[] positions;
            // per vertex: blendSamples sample indices (-1: none) and their weights (adding up to 1)
            internal int[] blendIndices;
            internal float[] blendWeights;
            internal Color[] colors;
            internal Dictionary<int, float>[] atlasStrengths;
            internal int atlasSliceCount;
        }

        private static readonly Dictionary<string, VertexSamples> vertexSamples = new Dictionary<string, VertexSamples>();


        /// <summary>
        /// Sets the per-vertex terrain of a ground renderer (after SetTerrainProperties). key: the instance and renderer
        /// (kept samples), terrainSample: the sample at the static (used where a vertex sample fails), overwriteColor: the
        /// grass editor's color instead of the terrain color (the layers still follow the terrain).
        /// </summary>
        internal static void SetVertexTerrain(Renderer renderer, Material material, CelestialBody body, string key, Color terrainSample, Color? overwriteColor)
        {
            if (renderer == null || material == null || body == null || body.pqsController == null || body.pqsController.surfaceMaterial == null)
            {
                return;
            }
            material.SetFloat(vertexTerrainID, 0f);
            MeshFilter filter = renderer.GetComponent<MeshFilter>();
            if (filter == null || filter.sharedMesh == null || !filter.sharedMesh.isReadable || filter.sharedMesh.vertexCount == 0)
            {
                return;
            }
            Transform planet = body.pqsController.transform;
            VertexSamples samples = GetVertexSamples(key, filter, planet, body, terrainSample);
            if (samples == null)
            {
                return;
            }
            Material surfaceMaterial = body.pqsController.surfaceMaterial;
            int sampleCount = samples.colors.Length;
            int vertexCount = samples.vertexCount;

            // the layer weights per sample: atlas slices (texture array shaders) or low / mid / high (the others)
            bool atlasShader = surfaceMaterial.HasProperty(pqsAtlasTexID);
            Material atlasMaterial = null;
            Dictionary<int, float>[] sampleWeights = new Dictionary<int, float>[sampleCount];
            if (atlasShader)
            {
                PQSMod_TextureAtlas atlasMod = AtlasMod(body);
                atlasMaterial = AtlasMaterial(atlasMod, surfaceMaterial);
                Texture2DArray atlas = atlasMaterial.GetTexture(pqsAtlasTexID) as Texture2DArray;
                int sliceCount = atlas != null ? atlas.depth : 0;
                if (samples.atlasStrengths == null || samples.atlasSliceCount != sliceCount)
                {
                    samples.atlasStrengths = new Dictionary<int, float>[sampleCount];
                    for (int i = 0; i < sampleCount; i++)
                    {
                        samples.atlasStrengths[i] = AtlasStrengths(body, atlasMod, samples.positions[i], sliceCount);
                    }
                    samples.atlasSliceCount = sliceCount;
                }
                sampleWeights = samples.atlasStrengths;
            }
            else
            {
                float powerNear = PowerNear(surfaceMaterial);
                for (int i = 0; i < sampleCount; i++)
                {
                    float[] weights = HeightWeights(surfaceMaterial, samples.colors[i].a, powerNear);
                    sampleWeights[i] = new Dictionary<int, float> { { 0, weights[0] }, { 1, weights[1] }, { 2, weights[2] } };
                }
            }

            // the two layers with the most weight over the mesh's vertices
            Dictionary<int, float> totals = new Dictionary<int, float>();
            for (int v = 0; v < vertexCount; v++)
            {
                for (int k = 0; k < blendSamples; k++)
                {
                    int sample = samples.blendIndices[v * blendSamples + k];
                    if (sample < 0)
                    {
                        continue;
                    }
                    float blend = samples.blendWeights[v * blendSamples + k];
                    foreach (KeyValuePair<int, float> weight in sampleWeights[sample])
                    {
                        float total;
                        totals.TryGetValue(weight.Key, out total);
                        totals[weight.Key] = total + weight.Value * blend;
                    }
                }
            }
            int[] layers = totals.Where(pair => pair.Value > 0f).OrderByDescending(pair => pair.Value).Take(2).Select(pair => pair.Key).ToArray();
            if (layers.Length == 0)
            {
                return;
            }

            // per vertex: the terrain color and the strengths of layer A and B
            Color[] colors = new Color[vertexCount];
            List<Vector2> strengths = new List<Vector2>(vertexCount);
            Color[] sampleColors = new Color[sampleCount];
            for (int i = 0; i < sampleCount; i++)
            {
                sampleColors[i] = AdjustTerrainColor(body, overwriteColor ?? samples.colors[i]);
            }
            Vector2 sum = Vector2.zero;
            for (int v = 0; v < vertexCount; v++)
            {
                // the nearest samples' colors and layer weights, blended
                Color color = Color.clear;
                float a = 0f;
                float b = 0f;
                for (int k = 0; k < blendSamples; k++)
                {
                    int sample = samples.blendIndices[v * blendSamples + k];
                    if (sample < 0)
                    {
                        continue;
                    }
                    float blend = samples.blendWeights[v * blendSamples + k];
                    color += sampleColors[sample] * blend;
                    float weight;
                    if (sampleWeights[sample].TryGetValue(layers[0], out weight))
                    {
                        a += weight * blend;
                    }
                    if (layers.Length > 1 && sampleWeights[sample].TryGetValue(layers[1], out weight))
                    {
                        b += weight * blend;
                    }
                }
                color.a = 1f;
                colors[v] = color;
                if (atlasShader)
                {
                    // like the uniform path: the two slices' strengths scaled to add up to 1
                    float total = a + b;
                    if (total > 0f)
                    {
                        a /= total;
                        b /= total;
                    }
                    else
                    {
                        a = 1f;
                    }
                }
                Vector2 strength = new Vector2(a, b);
                strengths.Add(strength);
                sum += strength;
            }
            Vector2 average = sum / vertexCount;

            // the layers' textures, the mesh averages as the uniform fallback
            for (int slot = 0; slot < layerSlots.Length; slot++)
            {
                float weight = slot == 0 ? average.x : average.y;
                if (slot >= layers.Length)
                {
                    material.SetFloat(layerSlots[slot].weight, 0f);
                }
                else if (atlasShader)
                {
                    SetAtlasSlot(material, layerSlots[slot], atlasMaterial, layers[slot], weight);
                }
                else
                {
                    SetLayer(material, layerSlots[slot], surfaceMaterial, layerNames[layers[slot]], weight, IsZoomShader(surfaceMaterial));
                }
            }

            // this renderer's own copy of the mesh gets the vertex data
            Mesh mesh = filter.mesh;
            if (mesh.vertexCount != vertexCount)
            {
                return;
            }
            mesh.colors = colors;
            mesh.SetUVs(2, strengths);
            material.SetFloat(vertexTerrainID, 1f);
        }


        /// <summary>
        /// The kept samples of a ground mesh, or new ones when there are none or the static moved, turned or was scaled
        /// </summary>
        private static VertexSamples GetVertexSamples(string key, MeshFilter filter, Transform planet, CelestialBody body, Color terrainSample)
        {
            Vector3d origin;
            if (!TryGetPlanetFramePosition(filter.transform, planet, out origin))
            {
                return null;
            }
            Quaternion rotation = Quaternion.Inverse(planet.rotation) * filter.transform.rotation;
            Vector3 scale = filter.transform.lossyScale;
            Vector3[] vertices = filter.sharedMesh.vertices;

            VertexSamples samples;
            if (vertexSamples.TryGetValue(key, out samples) && samples.vertexCount == vertices.Length && (samples.origin - origin).magnitude < 0.1d
                && Quaternion.Angle(samples.rotation, rotation) < 0.01f && (samples.scale - scale).sqrMagnitude < 1e-6f)
            {
                return samples;
            }

            // the vertices in the planet frame
            Vector3d[] positions = new Vector3d[vertices.Length];
            for (int v = 0; v < vertices.Length; v++)
            {
                if (!TryGetPlanetFramePosition(filter.transform, planet, vertices[v], out positions[v]))
                {
                    return null;
                }
            }

            // the hex: the center and six corners at the distance of the farthest vertex, in the tangent plane
            Vector3d center = Vector3d.zero;
            for (int v = 0; v < positions.Length; v++)
            {
                center += positions[v];
            }
            center /= positions.Length;
            Vector3d up = center.normalized;
            Vector3d forward = (Vector3d)(Quaternion.Inverse(planet.rotation) * filter.transform.forward);
            forward = forward - Vector3d.Dot(forward, up) * up;
            if (forward.magnitude < 1e-6)
            {
                forward = Vector3d.Cross(up, Math.Abs(up.y) < 0.9 ? new Vector3d(0, 1, 0) : new Vector3d(1, 0, 0));
            }
            Vector3d axisX = forward.normalized;
            Vector3d axisY = Vector3d.Cross(up, axisX).normalized;
            double[] x = new double[positions.Length];
            double[] y = new double[positions.Length];
            double radius = 0d;
            for (int v = 0; v < positions.Length; v++)
            {
                Vector3d delta = positions[v] - center;
                x[v] = Vector3d.Dot(delta, axisX);
                y[v] = Vector3d.Dot(delta, axisY);
                radius = Math.Max(radius, Math.Sqrt(x[v] * x[v] + y[v] * y[v]));
            }
            int corners = radius < minHexRadius ? 0 : 6;
            samples = new VertexSamples
            {
                origin = origin,
                rotation = rotation,
                scale = scale,
                vertexCount = vertices.Length,
                positions = new Vector3d[1 + corners],
                colors = new Color[1 + corners]
            };
            samples.positions[0] = center;
            for (int k = 0; k < corners; k++)
            {
                double angle = k * Math.PI / 3d;
                samples.positions[1 + k] = center + radius * (Math.Cos(angle) * axisX + Math.Sin(angle) * axisY);
            }

            // the PQS vertex color at each sample (the static's sample where one fails)
            for (int i = 0; i < samples.positions.Length; i++)
            {
                Color color;
                samples.colors[i] = TrySampleTerrain(body, samples.positions[i], out color) ? color : terrainSample;
            }

            // per vertex: the corners of its hex triangle with barycentric weights
            samples.blendIndices = new int[positions.Length * blendSamples];
            samples.blendWeights = new float[positions.Length * blendSamples];
            for (int v = 0; v < positions.Length; v++)
            {
                int at = v * blendSamples;
                if (corners == 0)
                {
                    samples.blendIndices[at] = 0;
                    samples.blendWeights[at] = 1f;
                    samples.blendIndices[at + 1] = -1;
                    samples.blendIndices[at + 2] = -1;
                    continue;
                }
                double angleV = Math.Atan2(y[v], x[v]);
                if (angleV < 0d)
                {
                    angleV += 2d * Math.PI;
                }
                int sector = Math.Min(5, (int)(angleV / (Math.PI / 3d)));
                int cornerA = 1 + sector;
                int cornerB = 1 + (sector + 1) % 6;
                double ax = radius * Math.Cos(sector * Math.PI / 3d);
                double ay = radius * Math.Sin(sector * Math.PI / 3d);
                double bx = radius * Math.Cos((sector + 1) * Math.PI / 3d);
                double by = radius * Math.Sin((sector + 1) * Math.PI / 3d);
                // barycentric coordinates in the triangle (center, A, B): p = wA * A + wB * B + wC * center
                double det = ax * by - bx * ay;
                double wA = (x[v] * by - bx * y[v]) / det;
                double wB = (ax * y[v] - x[v] * ay) / det;
                wA = Math.Max(0d, wA);
                wB = Math.Max(0d, wB);
                double wCenter = 1d - wA - wB;
                if (wCenter < 0d)
                {
                    // beyond the hex's edge: on the edge
                    double edge = wA + wB;
                    wA /= edge;
                    wB /= edge;
                    wCenter = 0d;
                }
                samples.blendIndices[at] = 0;
                samples.blendWeights[at] = (float)wCenter;
                samples.blendIndices[at + 1] = cornerA;
                samples.blendWeights[at + 1] = (float)wA;
                samples.blendIndices[at + 2] = cornerB;
                samples.blendWeights[at + 2] = (float)wB;
            }
            vertexSamples[key] = samples;
            return samples;
        }


        /// <summary>
        /// The planet frame position of a point given in a transform's local space (like TryGetPlanetFramePosition)
        /// </summary>
        private static bool TryGetPlanetFramePosition(Transform transform, Transform planet, Vector3 localPoint, out Vector3d position)
        {
            Vector3d result = (Vector3d)localPoint;
            Transform current = transform;
            while (current != null && current != planet)
            {
                Vector3 scaled = Vector3.Scale(current.localScale, (Vector3)result);
                result = (Vector3d)(current.localRotation * scaled) + (Vector3d)current.localPosition;
                current = current.parent;
            }
            position = result;
            return current == planet;
        }
    }
}
