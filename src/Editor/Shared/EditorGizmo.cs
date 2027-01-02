using KerbalKonstructs.Core;
using System;
using System.Collections.Generic;
using System.Reflection;
using System.Linq;
using UnityEngine;

namespace KerbalKonstructs.UI
{
    /// <summary>
    /// The editors' gizmos: KSP's move (offset) and rotate gizmos of the VAB / SPH. The editor bar picks the tool
    /// (move or rotate, keys like in the VAB: Editor_modeOffset / Editor_modeRotate) and the angle snap of the rotate
    /// gizmo (Editor_toggleAngleSnap; 15°, 5° with Editor_fineTweak). Editors call SetupGizmo with both kinds of
    /// callbacks; an editor whose rotation is only a heading gets the up ring only.
    /// </summary>
    class EditorGizmo
    {
        internal enum Tool
        {
            Move,
            Rotate
        }

        internal static bool camInitialized = false;
        internal static GameObject KKCamObject;
        internal static Camera KKCam;

        internal static EditorGizmos.GizmoOffset moveGizmo;
        internal static EditorGizmos.GizmoRotate rotateGizmo;

        /// <summary>the tool of all editors, kept for the session</summary>
        internal static Tool tool = Tool.Move;
        /// <summary>angle snap of the rotate gizmo, kept for the session</summary>
        internal static bool angleSnap = true;

        // the editor whose gizmo is shown: rebuilds it when the tool changes
        private static Action refreshGizmo = null;

        private static readonly FieldInfo handlesField = typeof(EditorGizmos.GizmoRotate).GetField("handles", BindingFlags.Instance | BindingFlags.NonPublic);
        private static readonly FieldInfo axisField = typeof(EditorGizmos.GizmoRotateHandle).GetField("axis", BindingFlags.Instance | BindingFlags.NonPublic);


        /// <summary>
        /// The gizmo of the current tool for an editor. onRotate / onRotated null: the editor can't rotate, it always
        /// gets the move gizmo. headingOnly: only the ring around the up axis. refresh: rebuilds the editor's gizmo
        /// (called when the tool changes; it should check that the editor is still open).
        /// </summary>
        internal static void SetupGizmo(GameObject target, Quaternion moveRotation, Callback<Vector3> onMove, Callback<Vector3> whenMoved,
            Callback<Quaternion> onRotate, Callback<Quaternion> onRotated, bool headingOnly, Action refresh)
        {
            refreshGizmo = refresh;
            if (tool == Tool.Rotate && onRotate != null && onRotated != null)
            {
                CloseMoveGizmo();
                SetupRotateGizmo(target, onRotate, onRotated, headingOnly);
            }
            else
            {
                CloseRotateGizmo();
                SetupMoveGizmo(target, moveRotation, onMove, whenMoved);
            }
        }


        internal static void SetTool(Tool newTool)
        {
            if (tool == newTool)
            {
                return;
            }
            tool = newTool;
            refreshGizmo?.Invoke();
        }


        internal static void SetAngleSnap(bool snap)
        {
            angleSnap = snap;
            if (rotateGizmo != null)
            {
                rotateGizmo.useAngleSnap = snap;
            }
        }


        /// <summary>
        /// The rotation angle of a rotate gizmo's quaternion around an axis (the up axis of a heading-only gizmo)
        /// </summary>
        internal static float AngleAround(Quaternion rotation, Vector3 axis)
        {
            rotation.ToAngleAxis(out float angle, out Vector3 rotationAxis);
            if (float.IsNaN(angle) || float.IsInfinity(rotationAxis.x))
            {
                return 0f;
            }
            if (angle > 180f)
            {
                angle -= 360f;
            }
            return (Vector3.Dot(rotationAxis, axis) >= 0f) ? angle : -angle;
        }


        /// <summary>
        /// KSP's rotate gizmo at the target, in the target's own axes
        /// </summary>
        internal static void SetupRotateGizmo(GameObject target, Callback<Quaternion> onRotate, Callback<Quaternion> onRotated, bool headingOnly)
        {
            CloseRotateGizmo();
            rotateGizmo = EditorGizmos.GizmoRotate.Attach(target.transform, target.transform.position, Quaternion.identity, onRotate, onRotated, FlightCamera.fetch.mainCamera);
            rotateGizmo.SetCoordSystem(Space.Self);
            rotateGizmo.useAngleSnap = angleSnap;

            if (headingOnly && handlesField != null && axisField != null)
            {
                // only the ring around the up axis (the axes are the handles' local ones until the gizmo starts)
                EditorGizmos.GizmoRotateHandle[] handles = handlesField.GetValue(rotateGizmo) as EditorGizmos.GizmoRotateHandle[];
                if (handles != null)
                {
                    foreach (EditorGizmos.GizmoRotateHandle handle in handles)
                    {
                        Vector3 axis = (Vector3)axisField.GetValue(handle);
                        if (Mathf.Abs(Vector3.Dot(axis.normalized, Vector3.up)) < 0.9f)
                        {
                            handle.gameObject.SetActive(false);
                        }
                    }
                }
            }
            SetLayer(rotateGizmo.gameObject);
        }


        private static void SetLayer(GameObject gizmo)
        {
            var transforms = gizmo.GetComponentsInChildren<Transform>(true);
            for (int i = 0; i < transforms.Length; i++)
            {
                // don't set trigger collider
                if ((transforms[i].gameObject.GetComponent<Collider>() != null) && (transforms[i].gameObject.GetComponent<Collider>().isTrigger))
                {
                    continue;
                }
                transforms[i].gameObject.layer = KerbalKonstructs.vectorLayer;
            }
        }


        private static void CloseMoveGizmo()
        {
            if (moveGizmo != null)
            {
                moveGizmo.Detach();
                moveGizmo = null;
            }
        }


        private static void CloseRotateGizmo()
        {
            if (rotateGizmo != null)
            {
                rotateGizmo.Detach();
                rotateGizmo = null;
            }
        }


        internal static void SetupCam()
        {
            if (!camInitialized)
            {
                KKCamObject = new GameObject();
                KKCam = KKCamObject.AddComponent<Camera>();
                if (KKCam == null)
                {
                    Log.UserError("Cam Setup failed");
                    camInitialized = true;
                    return;
                }

                KKCam.CopyFrom(FlightCamera.fetch.mainCamera);
                KKCam.cullingMask = (1 << KerbalKonstructs.vectorLayer);
                KKCam.depth = 1;
                KKCam.farClipPlane = 250000;
                KKCam.depthTextureMode = DepthTextureMode.None;

                KKCamObject.transform.position = FlightCamera.fetch.gameObject.transform.position;
                KKCamObject.transform.rotation = FlightCamera.fetch.gameObject.transform.rotation;
                KKCamObject.transform.parent = FlightCamera.fetch.gameObject.transform;

                List<Camera> cams = FlightCamera.fetch.cameras.ToList();
                cams.Add(KKCam);
                FlightCamera.fetch.cameras = cams.ToArray();

                camInitialized = true;
            }
        }

        internal static void SetupMoveGizmo(GameObject target, Quaternion sourceRotation, Callback<Vector3> OnMoveCB, Callback<Vector3> WhenMovedCB)
        {
            if (moveGizmo != null)
            {
                moveGizmo.Detach();
                moveGizmo = null;
            }

            moveGizmo = EditorGizmos.GizmoOffset.Attach(target.transform, sourceRotation, OnMoveCB, WhenMovedCB, FlightCamera.fetch.mainCamera);
            moveGizmo.SetCoordSystem(Space.Self);

            var transforms = moveGizmo.gameObject.GetComponentsInChildren<Transform>(true);
            for (int i = 0; i < transforms.Length; i++)
            {
                // don't set trigger collider 
                if ((transforms[i].gameObject.GetComponent<Collider>() != null) && (transforms[i].gameObject.GetComponent<Collider>().isTrigger))
                {
                    continue;
                }
                transforms[i].gameObject.layer = KerbalKonstructs.vectorLayer;
            }
        }

        internal static void CloseGizmo()
        {
            CloseMoveGizmo();
            CloseRotateGizmo();
        }
    }
}
