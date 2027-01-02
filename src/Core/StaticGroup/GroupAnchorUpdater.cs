using UnityEngine;

namespace KerbalKonstructs.Core
{
    /// <summary>
    /// Keeps the anchors of the groups (GroupCenter.anchor) at their place. The anchors aren't children of the PQS:
    /// floating origin shifts and the body's movement don't move them, so they are set again every physics step
    /// (colliders under landed vessels) and every frame (rendering).
    /// Groups out of range (isActive false) are skipped: their anchors are attached to the group's PQSCity object and move
    /// with the planet; SetInstancesEnabled detaches and places them when they come into range. A group in range whose
    /// PQSCity object the PQS switches off gets its anchor attached here, and detached when it is switched on again.
    /// </summary>
    internal class GroupAnchorUpdater : MonoBehaviour
    {
        private void FixedUpdate()
        {
            UpdateAnchors();
        }


        private void LateUpdate()
        {
            UpdateAnchors();
        }


        private static void UpdateAnchors()
        {
            for (int i = GroupCenter.anchoredGroups.Count - 1; i >= 0; i--)
            {
                GroupCenter group = GroupCenter.anchoredGroups[i];
                if (group == null || group.gameObject == null || group.anchor == null)
                {
                    // destroyed without DeleteGroupCenter
                    GroupCenter.anchoredGroups.RemoveAt(i);
                    continue;
                }
                if (!group.isActive)
                {
                    continue;
                }
                group.UpdateAnchor();
            }
        }
    }
}
