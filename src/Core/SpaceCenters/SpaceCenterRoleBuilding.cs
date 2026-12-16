using System.Collections;
using KSP.UI;
using KSP.UI.Screens;
using KSP.UI.TooltipTypes;
using UnityEngine;
using UnityEngine.EventSystems;

namespace KerbalKonstructs.Core
{
    /// <summary>
    /// A static with a KSC building role in the Space Center scene, behaving like KSP's own buildings
    /// (SpaceCenterBuilding, which can't be used itself: it sets itself up as one of the KSC's facilities):
    /// - hovering it lights its rim like KSP's buildings, shows the building's name in the scene's top bar and KSP's
    ///   tooltip with the building's name and description,
    /// - a short click (a tap, not a drag of the camera) enters the building: KSP's building of the role handles it.
    /// - a closed facility or launch site lights red; a closed launch site's click opens the base manager to open it.
    /// The rim light is set with a property block, the static's materials are not changed.
    /// </summary>
    internal class SpaceCenterRoleBuilding : MonoBehaviour, ITooltipController
    {
        // like KSP's SpaceCenterBuilding
        private const float tapTime = 0.5f;
        private const ControlTypes facilityLock = ControlTypes.KSC_FACILITIES;
        private const ControlTypes tooltipLock = ControlTypes.KSC_FACILITIES | ControlTypes.KSC_UI;

        // a closed facility or launch site
        private static readonly Color closedColor = new Color(0.9f, 0.4f, 0.4f);

        private static readonly int rimColorID = Shader.PropertyToID("_RimColor");
        private static readonly int rimFalloffID = Shader.PropertyToID("_RimFalloff");

        // the statics with a role in the scene (for the facility buttons' lines, BuildingPickerHoverPatch)
        internal static readonly System.Collections.Generic.List<SpaceCenterRoleBuilding> all = new System.Collections.Generic.List<SpaceCenterRoleBuilding>();

        internal StaticInstance staticInstance;
        internal SpaceCenterRole.Role role;

        private Renderer[] renderers = new Renderer[0];
        // the middle of the model: the facility buttons' lines point at it (the static's origin can be at its edge)
        internal Transform anchor;
        private MaterialPropertyBlock block;
        private bool hover;
        // highlighted for a hovered facility button
        private bool pickerHover;
        private bool highlighted;
        private bool tooltipWarned;
        private bool loggedHover;
        private bool tapping;
        private bool tapped;


        internal void Setup(StaticInstance instance, SpaceCenterRole.Role buildingRole)
        {
            staticInstance = instance;
            role = buildingRole;
            renderers = GetComponentsInChildren<Renderer>(true);
            PlaceAnchor();
            foreach (Collider collider in GetComponentsInChildren<Collider>(true))
            {
                if (collider.isTrigger)
                {
                    continue;
                }
                SpaceCenterRoleCollider hoverCollider = collider.gameObject.GetComponent<SpaceCenterRoleCollider>();
                if (hoverCollider == null)
                {
                    hoverCollider = collider.gameObject.AddComponent<SpaceCenterRoleCollider>();
                }
                hoverCollider.building = this;
            }
            enabled = true;
            if (!all.Contains(this))
            {
                all.Add(this);
            }
        }


        private void PlaceAnchor()
        {
            if (anchor == null)
            {
                anchor = new GameObject("KK_KSCRoleAnchor").transform;
                anchor.SetParent(transform, false);
            }
            Bounds bounds = new Bounds();
            bool any = false;
            foreach (Renderer renderer in renderers)
            {
                if (renderer == null || renderer is ParticleSystemRenderer)
                {
                    continue;
                }
                if (!any)
                {
                    bounds = renderer.bounds;
                    any = true;
                }
                else
                {
                    bounds.Encapsulate(renderer.bounds);
                }
            }
            anchor.position = any ? bounds.center : transform.position;
        }


        /// <summary>
        /// Highlighted while the facility button of its role is hovered (the button shows the tooltip)
        /// </summary>
        internal void PickerHighlight(bool on)
        {
            pickerHover = on;
            Highlight(on, false);
        }


        /// <summary>
        /// The static lost its role (or left the Space Center): no highlight, no tooltip, no clicks
        /// </summary>
        internal void Remove()
        {
            Highlight(false);
            foreach (SpaceCenterRoleCollider hoverCollider in GetComponentsInChildren<SpaceCenterRoleCollider>(true))
            {
                Destroy(hoverCollider);
            }
            Destroy(this);
        }


        internal void ColliderHover(bool isHovered)
        {
            hover = isHovered;
        }


        private void LateUpdate()
        {
            if (!InputLockManager.IsUnlocked(tooltipLock))
            {
                DespawnTooltip();
            }
            if (InputLockManager.IsLocked(facilityLock) || InputLockManager.GetControlLock("KK_KSC") == ControlTypes.UI)
            {
                return;
            }
            if (EventSystem.current != null && EventSystem.current.IsPointerOverGameObject())
            {
                return;
            }
            if (!hover)
            {
                if (highlighted && !pickerHover)
                {
                    Highlight(false);
                }
                return;
            }
            if (!highlighted)
            {
                Highlight(true, true);
            }
            if (Mouse.Left.GetButtonDown() && !tapping)
            {
                StartCoroutine(Tap());
            }
            if (Mouse.Left.GetButtonUp() && tapping)
            {
                tapped = true;
            }
        }


        /// <summary>
        /// A click: the button released within half a second (a longer press moves the camera)
        /// </summary>
        private IEnumerator Tap()
        {
            tapping = true;
            tapped = false;
            float delay = tapTime;
            while (delay >= 0f && !tapped)
            {
                delay -= Time.deltaTime;
                yield return null;
            }
            tapping = false;
            if (tapped)
            {
                Enter();
            }
        }


        private void Enter()
        {
            SpaceCenterBuilding building = SpaceCenterRole.StockBuilding(role);
            if (building == null)
            {
                Log.UserWarning("No KSC building found for the role " + role.name + " of " + staticInstance?.model?.name);
                return;
            }
            if (role.IsLaunchSite)
            {
                // KSP's launch dialog launches from the editors' default site: this static's site
                KKLaunchSite site = SpaceCenterRole.LaunchSiteOf(staticInstance, role);
                if (site == null)
                {
                    MiscUtils.HUDMessage("No launch site at this " + role.title.ToLower(), 10, 2);
                    return;
                }
                if (!site.isOpen)
                {
                    // the base manager opens (buys) it
                    Highlight(false);
                    UI2.BaseManager.selectedSite = site;
                    UI2.BaseManager.Open();
                    return;
                }
                LaunchSiteManager.setLaunchSite(site, true);
            }
            Highlight(false);
            Log.Normal("Entering " + role.title + " from " + staticInstance?.model?.name + " (" + staticInstance?.Group + ")");
            // like a click on KSP's building (at a site on another body BuildingLeftClickPatch sets it up first)
            building.OnLeftClick();
        }


        private void Highlight(bool on, bool withTooltip = false)
        {
            highlighted = on;
            Color color = IsClosed() ? closedColor : SpaceCenterBuilding.highlightColor;
            if (block == null)
            {
                block = new MaterialPropertyBlock();
            }
            foreach (Renderer renderer in renderers)
            {
                if (renderer == null)
                {
                    continue;
                }
                if (on)
                {
                    block.Clear();
                    renderer.GetPropertyBlock(block);
                    block.SetFloat(rimFalloffID, SpaceCenterBuilding.highlightRimFalloff);
                    block.SetColor(rimColorID, color);
                    renderer.SetPropertyBlock(block);
                }
                else
                {
                    // the materials' own rim (e.g. the editor's selection highlight) shows again
                    renderer.SetPropertyBlock(null);
                }
            }
            if (UISpaceCenter.Instance != null)
            {
                UISpaceCenter.Instance.SetBuildingText(on ? Title() : "");
            }
            if (on && withTooltip)
            {
                if (!loggedHover)
                {
                    loggedHover = true;
                    Log.Normal("Hovering " + staticInstance?.model?.name + " (" + staticInstance?.Group + "), KSC building role " + role.name);
                }
                SpawnTooltip();
            }
            else
            {
                DespawnTooltip();
            }
        }


        /// <summary>
        /// The static's facility is closed (career: not bought yet): its launch site (a launch pad or runway) or one of
        /// its facilities
        /// </summary>
        private bool IsClosed()
        {
            if (role != null && role.IsLaunchSite)
            {
                KKLaunchSite site = SpaceCenterRole.LaunchSiteOf(staticInstance, role);
                if (site != null && !site.isOpen)
                {
                    return true;
                }
            }
            if (staticInstance != null && staticInstance.hasFacilities)
            {
                foreach (Modules.KKFacility facility in staticInstance.myFacilities)
                {
                    if (facility != null && !facility.isOpen)
                    {
                        return true;
                    }
                }
            }
            return false;
        }


        private void OnDisable()
        {
            hover = false;
            pickerHover = false;
            tapping = false;
            if (highlighted)
            {
                Highlight(false);
            }
        }


        private void OnDestroy()
        {
            DespawnTooltip();
            all.Remove(this);
        }


        #region tooltip (KSP's tooltip of its buildings)

        private string Title()
        {
            SpaceCenterBuilding building = SpaceCenterRole.StockBuilding(role);
            return (building != null && !string.IsNullOrEmpty(building.buildingInfoName)) ? building.buildingInfoName : role.title;
        }

        private void SpawnTooltip()
        {
            if (!InputLockManager.IsUnlocked(tooltipLock) || UIMasterController.Instance == null)
            {
                if (!tooltipWarned)
                {
                    tooltipWarned = true;
                    Log.Normal("No tooltip for " + role.name + ": " + (UIMasterController.Instance == null ? "no UI master controller" : "KSC input locked"));
                }
                return;
            }
            if (TooltipPrefabType == null)
            {
                if (!tooltipWarned)
                {
                    tooltipWarned = true;
                    Log.UserWarning("No tooltip prefab for the KSC building role " + role.name);
                }
                return;
            }
            UIMasterController.Instance.SpawnTooltip(this);
        }

        private void DespawnTooltip()
        {
            if (UIMasterController.Instance != null)
            {
                UIMasterController.Instance.DespawnTooltip(this);
            }
        }

        private Tooltip prefab;

        public Tooltip TooltipPrefabType
        {
            get
            {
                if (prefab == null)
                {
                    prefab = FindTooltipPrefab(role);
                }
                return prefab;
            }
            set { prefab = value; }
        }

        /// <summary>
        /// KSP's building tooltip: the one of the role's building, otherwise any building's or any title and text tooltip
        /// </summary>
        private static Tooltip FindTooltipPrefab(SpaceCenterRole.Role role)
        {
            SpaceCenterBuilding stock = SpaceCenterRole.StockBuilding(role);
            if (stock != null && stock.tooltipPrefab != null)
            {
                return stock.tooltipPrefab;
            }
            foreach (SpaceCenterBuilding building in Resources.FindObjectsOfTypeAll<SpaceCenterBuilding>())
            {
                if (building != null && building.tooltipPrefab != null)
                {
                    return building.tooltipPrefab;
                }
            }
            foreach (TooltipController_TitleAndText controller in Resources.FindObjectsOfTypeAll<TooltipController_TitleAndText>())
            {
                if (controller != null && controller.prefab != null)
                {
                    return controller.prefab;
                }
            }
            return null;
        }

        public Tooltip TooltipPrefabInstance { get; set; }

        public RectTransform TooltipPrefabInstanceTransform { get; set; }

        public bool OnTooltipAboutToSpawn() => true;

        public bool OnTooltipAboutToDespawn() => true;

        public void OnTooltipSpawned(Tooltip instance)
        {
            if (instance is Tooltip_TitleAndText tooltip)
            {
                SpaceCenterBuilding building = SpaceCenterRole.StockBuilding(role);
                tooltip.title.text = Title();
                tooltip.label.text = building != null ? building.buildingDescription : "";
            }
        }

        public void OnTooltipDespawned(Tooltip instance)
        {
        }

        public bool OnTooltipUpdate(Tooltip instance) => true;

        #endregion
    }


    /// <summary>
    /// Tells the building when the mouse is over one of its colliders (like KSP's SpaceCenterBuildingCollider)
    /// </summary>
    internal class SpaceCenterRoleCollider : MonoBehaviour
    {
        internal SpaceCenterRoleBuilding building;

        private void OnMouseOver()
        {
            if (building != null)
            {
                building.ColliderHover(true);
            }
        }

        private void OnMouseExit()
        {
            if (building != null)
            {
                building.ColliderHover(false);
            }
        }
    }
}
