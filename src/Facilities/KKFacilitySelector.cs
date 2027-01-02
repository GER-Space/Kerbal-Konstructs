using KerbalKonstructs.Modules;
using KerbalKonstructs.UI;
using KSP.UI;
using KSP.UI.Screens;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace KerbalKonstructs.Core
{

    /// <summary>
    /// Clicks on a facility's static in flight. In the Space Center scene statics enter KSC buildings by their role
    /// (see SpaceCenterRole; a barracks, business, research facility or ground station has one by default).
    /// </summary>
    internal class KKFacilitySelector : MonoBehaviour
    {
        // we get this passed through the facility module
        internal StaticInstance staticInstance = null;
        internal KKFacilityType facType = KKFacilityType.None;
        internal KKFacility facility = null;


        internal bool initialized = false;



        internal void Initialize()
        {
            staticInstance = facility.staticInstance;

            if (this.gameObject == null)
            {
                Destroy(this);
            }
            if (staticInstance == null)
            {
                staticInstance = InstanceUtil.GetStaticInstanceForGameObject(this.gameObject);
            }
            if (staticInstance == null)
            {
                Log.UserInfo("Cound not determin instance for mouse selector");
                Destroy(this);
            }
            facType = facility.facType;
            initialized = true;
        }


        #region Unity mouse extension

        void OnMouseDown()
        {
            if (!initialized)
            {
                Initialize();
            }

            if (HighLogic.LoadedScene == GameScenes.FLIGHT && !InputLockManager.IsLocked(ControlTypes.FLIGHTUIMODE))
            {
                FacilityManager.selectedInstance = facility.staticInstance;
                FacilityManager.instance.Open();
            }



        }

        void OnMouseEnter()
        {
            if (!initialized)
            {
                Initialize();
            }

            if (HighLogic.LoadedScene == GameScenes.FLIGHT)
            {
                if (!KerbalKonstructs.enableInflightHighlight && facType != KKFacilityType.Merchant)
                {
                    return;
                }
                try
                {
                    if (staticInstance.myFacilities.First().isOpen)
                    {
                        staticInstance.HighlightObject(new Color(0.4f, 0.9f, 0.4f, 0.5f));
                    }
                    else
                    {
                        staticInstance.HighlightObject(new Color(0.9f, 0.4f, 0.4f, 0.5f));
                    }
                }
                catch
                {
                    Destroy(this);
                }
            }
        }

        void OnMouseExit()
        {
            if (!initialized)
            {
                Initialize();
            }
            if (HighLogic.LoadedScene == GameScenes.FLIGHT)
            {
                staticInstance.HighlightObject(Color.clear);
            }
        }
        #endregion


    }

}
