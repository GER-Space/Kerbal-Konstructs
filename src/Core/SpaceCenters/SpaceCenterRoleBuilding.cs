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
    /// The rim light is set with a property block, the static's materials are not changed.
    /// </summary>
    internal class SpaceCenterRoleBuilding : MonoBehaviour, ITooltipController
    {
        // like KSP's SpaceCenterBuilding
        private const float tapTime = 0.5f;
        private const ControlTypes facilityLock = ControlTypes.KSC_FACILITIES;
        private const ControlTypes tooltipLock = ControlTypes.KSC_FACILITIES | ControlTypes.KSC_UI;

        private static readonly int rimColorID = Shader.PropertyToID("_RimColor");
        private static readonly int rimFalloffID = Shader.PropertyToID("_RimFalloff");

        internal StaticInstance staticInstance;
        internal SpaceCenterRole.Role role;

        private Renderer[] renderers = new Renderer[0];
        private MaterialPropertyBlock block;
        private bool hover;
        private bool highlighted;
        private bool tapping;
        private bool tapped;


        internal void Setup(StaticInstance instance, SpaceCenterRole.Role buildingRole)
        {
            staticInstance = instance;
            role = buildingRole;
            renderers = GetComponentsInChildren<Renderer>(true);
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
                if (highlighted)
                {
                    Highlight(false);
                }
                return;
            }
            if (!highlighted)
            {
                Highlight(true);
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
            Highlight(false);
            Log.Normal("Entering " + role.title + " from " + staticInstance?.model?.name + " (" + staticInstance?.Group + ")");
            building.EnterBuilding();
        }


        private void Highlight(bool on)
        {
            highlighted = on;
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
                    block.SetColor(rimColorID, SpaceCenterBuilding.highlightColor);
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
            if (on)
            {
                SpawnTooltip();
            }
            else
            {
                DespawnTooltip();
            }
        }


        private void OnDisable()
        {
            hover = false;
            tapping = false;
            if (highlighted)
            {
                Highlight(false);
            }
        }


        private void OnDestroy()
        {
            DespawnTooltip();
        }


        #region tooltip (KSP's tooltip of its buildings)

        private string Title()
        {
            SpaceCenterBuilding building = SpaceCenterRole.StockBuilding(role);
            return (building != null && !string.IsNullOrEmpty(building.buildingInfoName)) ? building.buildingInfoName : role.title;
        }

        private void SpawnTooltip()
        {
            if (!InputLockManager.IsUnlocked(tooltipLock) || UIMasterController.Instance == null || TooltipPrefabType == null)
            {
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
                    SpaceCenterBuilding building = SpaceCenterRole.StockBuilding(role);
                    prefab = building != null ? building.tooltipPrefab : null;
                }
                return prefab;
            }
            set { prefab = value; }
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
