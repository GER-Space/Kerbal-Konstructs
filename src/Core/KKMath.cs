using System;
using UnityEngine;

namespace KerbalKonstructs.Core
{
    internal class KKMath
    {

        internal static double rad2deg { get { return 180 / Math.PI; } }
        internal static double deg2rad { get { return Math.PI / 180; } }

        /// <summary>
        /// Returns a Vector3d from the body center to surface with the magnitude (body.radius + altitude)
        /// This is done by converting the spheric coorinates to cubic and multiplying with the radius.
        /// </summary>
        /// <param name="lat"></param>
        /// <param name="lon"></param>
        /// <param name="body"></param>
        /// <param name="alt"></param>
        /// <returns></returns>
        internal static Vector3d Spheric2Cubic(double lat, double lon, CelestialBody body, double alt = 0d)
        {
            double n = body.Radius;
            double rlon = Mathf.Deg2Rad * lon;
            double rlat = Mathf.Deg2Rad * lat;

            Vector3d rad = new Vector3d(Math.Cos(rlat) * Math.Cos(rlon), Math.Sin(rlat), Math.Cos(rlat) * Math.Sin(rlon));
            return rad * n;
        }

        /// <summary>
        /// simple vector rotation. Best used with 90° seperated vectors
        /// </summary>
        /// <param name="vec_from"></param>
        /// <param name="vec_to"></param>
        /// <param name="deg"></param>
        /// <returns></returns>
        internal static Vector3d RotateVector(Vector3d vec_from, Vector3d vec_to, double deg)
        {
            double deginrad = deg2rad * deg;
            return ((Math.Cos(deginrad) * vec_from) + (Math.Sin(deginrad) * vec_to));
        }


        /// <summary>
        /// Returns the Longitude of a RadialPosition (in Degrees)
        /// </summary>
        /// <param name="radialPosition"></param>
        /// <returns></returns>
        public static double GetLongitudeInDeg(Vector3d radialPosition)
        {
            Vector3d norm = radialPosition.normalized;
            double longitude = Math.Atan2(norm.z, norm.x);
            return (!double.IsNaN(longitude) ? (longitude * rad2deg) : 0.0);
        }

        /// <summary>
        /// Returns the Lattitude of a RadialPosition (in Degrees) 
        /// </summary>
        /// <param name="radialPosition"></param>
        /// <returns></returns>
        public static double GetLatitudeInDeg(Vector3d radialPosition)
        {
            double latitude = Math.Asin(radialPosition.normalized.y);
            return (!double.IsNaN(latitude) ? (latitude * rad2deg) : 0.0);
        }

        public static Vector3 GetRadiadFromLatLng(CelestialBody body, double lat, double lng)
        {
            //Log.Normal("Body Radius is: " +body.pqsController.radius);
            // bodies without a PQS (gas giants): their radius
            double radius = body.pqsController != null ? body.pqsController.radius : body.Radius;
            return (body.GetRelSurfaceNVector(lat, lng).normalized * radius);

        }

        /// <summary>
        /// The distance between two points (in degrees) along the surface of a body, in meters at sea level
        /// </summary>
        internal static double SurfaceDistance(CelestialBody body, double latitudeA, double longitudeA, double latitudeB, double longitudeB)
        {
            // haversine: also precise for a few meters
            double sinLat = Math.Sin((latitudeB - latitudeA) * Math.PI / 360d);
            double sinLon = Math.Sin((longitudeB - longitudeA) * Math.PI / 360d);
            double h = sinLat * sinLat + Math.Cos(latitudeA * Math.PI / 180d) * Math.Cos(latitudeB * Math.PI / 180d) * sinLon * sinLon;
            return 2d * body.Radius * Math.Asin(Math.Min(1d, Math.Sqrt(h)));
        }
    }
}
