using System.Collections.Generic;
using UnityEngine;

namespace KerbalKonstructs.Core
{
    /// <summary>
    /// While the editor is open, every local group center gets a large flag: a 40 m pole with the agency's flag, a beam
    /// of light reaching up 500 m and the group's name at three quarters of its height, readable from 1 km and further
    /// (it grows with the distance beyond that), so the center of a new base is easy to find.
    /// </summary>
    [KSPAddon(KSPAddon.Startup.Flight, false)]
    internal class GroupCenterMarkers : MonoBehaviour
    {
        private const float poleHeight = 40f;
        private const float flagWidth = 18f;
        private const float flagHeight = 12f;
        private const float beamHeight = 500f;
        private const float beamWidth = 0.8f;
        // the name at three quarters of the beam, about 30 m tall: readable from 1 km
        private const float labelHeight = beamHeight * 0.75f;
        private const float labelSize = 4.5f;
        private const float labelDistance = 1000f;
        private const float refreshInterval = 0.5f;
        private const int layer = 15;
        private static readonly Color poleColor = new Color(1f, 0.55f, 0f, 1f);

        private readonly Dictionary<GroupCenter, Marker> markers = new Dictionary<GroupCenter, Marker>();
        private static GroupCenterMarkers instance;
        private readonly List<Material> materials = new List<Material>();
        private Material poleMaterial;
        private Material flagMaterial;
        private Material beamMaterial;
        private Font font;
        private float nextRefresh;

        private class Marker
        {
            internal GameObject root;
            internal TextMesh label;
            internal string group;
        }


        private void Awake()
        {
            instance = this;
        }


        /// <summary>
        /// Hides the markers (while a site preview is rendered)
        /// </summary>
        internal static void SetHidden(bool hidden)
        {
            if (instance == null)
            {
                return;
            }
            foreach (Marker marker in instance.markers.Values)
            {
                if (marker.root != null)
                {
                    marker.root.SetActive(!hidden);
                }
            }
        }


        private void Update()
        {
            if (Time.time < nextRefresh)
            {
                return;
            }
            nextRefresh = Time.time + refreshInterval;
            Refresh();
        }


        private void LateUpdate()
        {
            Camera camera = FlightCamera.fetch != null ? FlightCamera.fetch.mainCamera : Camera.main;
            if (camera == null || markers.Count == 0)
            {
                return;
            }
            // the names face the camera, upright along the group's up
            foreach (Marker marker in markers.Values)
            {
                if (marker.root == null || marker.label == null)
                {
                    continue;
                }
                Transform label = marker.label.transform;
                Vector3 up = marker.root.transform.up;
                Vector3 toLabel = label.position - camera.transform.position;
                Vector3 forward = Vector3.ProjectOnPlane(toLabel, up);
                if (forward.sqrMagnitude > 0.01f)
                {
                    label.rotation = Quaternion.LookRotation(forward, up);
                }
                // beyond 1 km the name keeps its size on screen
                label.localScale = Vector3.one * Mathf.Max(1f, toLabel.magnitude / labelDistance);
            }
        }


        private void Refresh()
        {
            bool show = KKEditorLogic.IsAnyEditorOpen() && FlightGlobals.ActiveVessel != null;
            HashSet<GroupCenter> wanted = new HashSet<GroupCenter>();
            if (show)
            {
                Vector3 vessel = FlightGlobals.ActiveVessel.transform.position;
                foreach (GroupCenter center in StaticDatabase.allGroupCenters)
                {
                    if (center.gameObject != null && center.CelestialBody == FlightGlobals.currentMainBody && Vector3.Distance(vessel, center.gameObject.transform.position) < KerbalKonstructs.localGroupRange)
                    {
                        wanted.Add(center);
                    }
                }
            }

            List<GroupCenter> gone = new List<GroupCenter>();
            foreach (KeyValuePair<GroupCenter, Marker> marker in markers)
            {
                if (!wanted.Contains(marker.Key) || marker.Value.root == null)
                {
                    gone.Add(marker.Key);
                }
            }
            foreach (GroupCenter center in gone)
            {
                Remove(center);
            }

            foreach (GroupCenter center in wanted)
            {
                if (!markers.TryGetValue(center, out Marker marker))
                {
                    markers[center] = Create(center);
                }
                else if (marker.group != center.Group)
                {
                    marker.group = center.Group;
                    marker.label.text = center.Group;
                }
            }
        }


        private void Remove(GroupCenter center)
        {
            if (markers.TryGetValue(center, out Marker marker) && marker.root != null)
            {
                Destroy(marker.root);
            }
            markers.Remove(center);
        }


        private Marker Create(GroupCenter center)
        {
            SetupMaterials();
            GameObject root = new GameObject("KK_GroupCenterMarker_" + center.Group);
            root.layer = layer;
            root.transform.SetParent(center.gameObject.transform, false);
            root.transform.localPosition = Vector3.zero;
            root.transform.localRotation = Quaternion.identity;

            Part(root, PrimitiveType.Cylinder, "Pole", new Vector3(0f, poleHeight / 2f, 0f), new Vector3(0.6f, poleHeight / 2f, 0.6f), poleMaterial);
            Part(root, PrimitiveType.Sphere, "Top", new Vector3(0f, poleHeight, 0f), new Vector3(1.5f, 1.5f, 1.5f), poleMaterial);
            Part(root, PrimitiveType.Cube, "Flag", new Vector3(flagWidth / 2f + 0.3f, poleHeight - flagHeight / 2f - 0.5f, 0f), new Vector3(flagWidth, flagHeight, 0.15f), flagMaterial);
            Part(root, PrimitiveType.Cylinder, "Beam", new Vector3(0f, beamHeight / 2f, 0f), new Vector3(beamWidth, beamHeight / 2f, beamWidth), beamMaterial);

            GameObject labelObject = new GameObject("Label");
            labelObject.layer = layer;
            labelObject.transform.SetParent(root.transform, false);
            labelObject.transform.localPosition = new Vector3(0f, labelHeight, 0f);
            TextMesh label = labelObject.AddComponent<TextMesh>();
            label.text = center.Group;
            label.font = font;
            label.fontSize = 64;
            label.characterSize = labelSize;
            label.anchor = TextAnchor.MiddleCenter;
            label.alignment = TextAlignment.Center;
            label.color = poleColor;
            MeshRenderer labelRenderer = labelObject.GetComponent<MeshRenderer>();
            if (font != null)
            {
                labelRenderer.sharedMaterial = font.material;
            }

            return new Marker { root = root, label = label, group = center.Group };
        }


        private static void Part(GameObject root, PrimitiveType type, string name, Vector3 position, Vector3 scale, Material material)
        {
            GameObject part = GameObject.CreatePrimitive(type);
            // no physics: vessels and clicks pass through
            Collider collider = part.GetComponent<Collider>();
            if (collider != null)
            {
                DestroyImmediate(collider);
            }
            part.name = name;
            part.layer = layer;
            part.transform.SetParent(root.transform, false);
            part.transform.localPosition = position;
            part.transform.localRotation = Quaternion.identity;
            part.transform.localScale = scale;
            Renderer renderer = part.GetComponent<Renderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
        }


        private void SetupMaterials()
        {
            if (poleMaterial != null)
            {
                return;
            }
            Shader unlit = Shader.Find("KSP/Unlit") ?? Shader.Find("Unlit/Texture") ?? Shader.Find("Legacy Shaders/Diffuse");
            Shader unlitColor = Shader.Find("KSP/UnlitColor") ?? unlit;

            poleMaterial = new Material(unlitColor);
            poleMaterial.color = poleColor;
            materials.Add(poleMaterial);

            flagMaterial = new Material(unlit);
            Texture flag = null;
            if (HighLogic.CurrentGame != null && !string.IsNullOrEmpty(HighLogic.CurrentGame.flagURL))
            {
                flag = GameDatabase.Instance.GetTexture(HighLogic.CurrentGame.flagURL, false);
            }
            if (flag != null)
            {
                flagMaterial.mainTexture = flag;
                flagMaterial.color = Color.white;
            }
            else
            {
                flagMaterial.color = poleColor;
            }
            materials.Add(flagMaterial);

            Shader additive = Shader.Find("Legacy Shaders/Particles/Additive");
            beamMaterial = new Material(additive ?? unlitColor);
            Color beam = new Color(poleColor.r, poleColor.g, poleColor.b, 0.5f);
            if (beamMaterial.HasProperty("_TintColor"))
            {
                beamMaterial.SetColor("_TintColor", beam);
            }
            else
            {
                beamMaterial.color = beam;
            }
            materials.Add(beamMaterial);

            font = Resources.GetBuiltinResource<Font>("Arial.ttf");
        }


        private void OnDestroy()
        {
            foreach (Marker marker in markers.Values)
            {
                if (marker.root != null)
                {
                    Destroy(marker.root);
                }
            }
            markers.Clear();
            foreach (Material material in materials)
            {
                Destroy(material);
            }
            materials.Clear();
        }
    }
}
