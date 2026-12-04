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
    /// The terrain is sampled at up to maxSamples vertices of the mesh, spread over it (farthest point sampling, no closer
    /// than minSampleSpacing); every vertex blends its nearest samples (inverse distance weighting, up to blendSamples of
    /// them), so the values change smoothly between the samples. From the samples: the terrain color per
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
        /// At most this many terrain samples per ground mesh
        /// </summary>
        private const int maxSamples = 31;

        /// <summary>
        /// Samples are at least this far apart (meters)
        /// </summary>
        private const double minSampleSpacing = 10d;

        /// <summary>
        /// A vertex blends up to this many of its nearest samples
        /// </summary>
        private const int blendSamples = 4;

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

            // farthest point sampling: start at the vertex nearest to the mesh's center, then always the vertex farthest
            // from all samples so far
            double[] distance = new double[vertices.Length];
            Vector3d center = Vector3d.zero;
            for (int v = 0; v < positions.Length; v++)
            {
                center += positions[v];
                distance[v] = double.MaxValue;
            }
            center /= positions.Length;
            int next = 0;
            double best = double.MaxValue;
            for (int v = 0; v < positions.Length; v++)
            {
                double d = (positions[v] - center).sqrMagnitude;
                if (d < best)
                {
                    best = d;
                    next = v;
                }
            }
            List<int> chosen = new List<int>();
            while (chosen.Count < maxSamples)
            {
                chosen.Add(next);
                double farthest = -1d;
                for (int v = 0; v < positions.Length; v++)
                {
                    double d = (positions[v] - positions[next]).sqrMagnitude;
                    if (d < distance[v])
                    {
                        distance[v] = d;
                    }
                    if (distance[v] > farthest)
                    {
                        farthest = distance[v];
                        next = v;
                    }
                }
                if (farthest < minSampleSpacing * minSampleSpacing)
                {
                    break;
                }
            }

            // the PQS vertex color at each sample (the static's sample where one fails)
            samples = new VertexSamples
            {
                origin = origin,
                rotation = rotation,
                scale = scale,
                vertexCount = vertices.Length,
                positions = new Vector3d[chosen.Count],
                colors = new Color[chosen.Count]
            };
            for (int i = 0; i < chosen.Count; i++)
            {
                samples.positions[i] = positions[chosen[i]];
                Color color;
                samples.colors[i] = TrySampleTerrain(body, samples.positions[i], out color) ? color : terrainSample;
            }
            SetBlendWeights(samples, positions);
            vertexSamples[key] = samples;
            return samples;
        }


        /// <summary>
        /// Per vertex: its blendSamples nearest samples, weighted by inverse squared distance (a vertex on a sample takes
        /// only that one)
        /// </summary>
        private static void SetBlendWeights(VertexSamples samples, Vector3d[] positions)
        {
            int sampleCount = samples.positions.Length;
            samples.blendIndices = new int[positions.Length * blendSamples];
            samples.blendWeights = new float[positions.Length * blendSamples];
            int[] indices = new int[blendSamples];
            double[] distances = new double[blendSamples];
            for (int v = 0; v < positions.Length; v++)
            {
                // the nearest samples, sorted (insertion into a short list)
                int found = 0;
                for (int i = 0; i < sampleCount; i++)
                {
                    double d = (positions[v] - samples.positions[i]).sqrMagnitude;
                    if (found == blendSamples && d >= distances[blendSamples - 1])
                    {
                        continue;
                    }
                    int at = found < blendSamples ? found++ : blendSamples - 1;
                    while (at > 0 && distances[at - 1] > d)
                    {
                        distances[at] = distances[at - 1];
                        indices[at] = indices[at - 1];
                        at--;
                    }
                    distances[at] = d;
                    indices[at] = i;
                }
                double total = 0d;
                double[] weights = new double[blendSamples];
                for (int k = 0; k < found; k++)
                {
                    if (distances[k] < 1e-6)
                    {
                        // on a sample
                        Array.Clear(weights, 0, weights.Length);
                        weights[k] = 1d;
                        total = 1d;
                        break;
                    }
                    weights[k] = 1d / distances[k];
                    total += weights[k];
                }
                for (int k = 0; k < blendSamples; k++)
                {
                    samples.blendIndices[v * blendSamples + k] = k < found && weights[k] > 0d ? indices[k] : -1;
                    samples.blendWeights[v * blendSamples + k] = k < found && total > 0d ? (float)(weights[k] / total) : 0f;
                }
            }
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
