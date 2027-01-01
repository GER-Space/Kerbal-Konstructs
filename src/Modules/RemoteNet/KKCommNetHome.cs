using CommNet;
#if!KSP12
using KSP.Localization;
#endif
namespace KerbalKonstructs.Modules
{

    internal class KKCommNetHome : CommNetHome
    {
        // one of KK's stations: its range is antennaPower (the TrackingShort of its config)
        internal bool hasOwnRange = false;

        internal void RestoreStockStation(ConnectionManager.StockStation stockHome)
        {
            this.nodeName = stockHome.nodeName;
#if !KSP12
            this.displaynodeName = Localizer.Format(stockHome.displaynodeName);
#endif
            this.nodeTransform = stockHome.nodeTransform;
            this.isKSC = stockHome.isKSC;
            this.isPermanent = stockHome.isPermanent;
            this.antennaPower = stockHome.antennaPower;
        }

        /// <summary>
        /// KSP gives all ground stations the range of its tracking station's level (except the permanent ones of its launch
        /// sites): KK's get their own.
        /// </summary>
        protected override void CreateNode()
        {
            base.CreateNode();
            if (hasOwnRange && comm != null)
            {
                comm.antennaRelay.Update(antennaPower, GameVariables.Instance.GetDSNRangeCurve(), false);
            }
        }
    }
}
