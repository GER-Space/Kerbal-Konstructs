using UnityEngine;

namespace KerbalKonstructs.Modules.SpaceStations
{
    /// <summary>
    /// The places of a station's wharf, in the station's own coordinates (m): x right, y up (away from the planet), z out of
    /// the wharf, where the ships come from. The origin is on the deck.
    /// </summary>
    internal class StationLayout
    {
        /// <summary>The inside of the wharf: here the artificial gravity works, and here vessels are aboard</summary>
        internal Bounds hall = new Bounds(new Vector3(0f, 20f, -30f), new Vector3(60f, 40f, 80f));

        /// <summary>The middle of the berth, on the deck</summary>
        internal Vector3 berth = new Vector3(0f, 0f, -30f);

        /// <summary>The largest ship the berth takes: width, height, length, as it stands in the berth</summary>
        internal Vector3 maxShip = new Vector3(48f, 34f, 64f);

        /// <summary>The opening: the middle of it, where the beam starts</summary>
        internal Vector3 mouth = new Vector3(0f, 20f, 10f);

        /// <summary>The beam's cone: its radius at the opening and at its end, and its length</summary>
        internal float beamStartRadius = 18f;
        internal float beamEndRadius = 70f;
        internal float beamRange = 500f;


        /// <summary>The beam's radius at a distance from the opening</summary>
        internal float BeamRadius(float distance)
        {
            return Mathf.Lerp(beamStartRadius, beamEndRadius, distance / beamRange);
        }


        internal bool IsInBeam(Vector3 position)
        {
            float distance = position.z - mouth.z;
            float x = position.x - mouth.x;
            float y = position.y - mouth.y;
            float radius = BeamRadius(distance);
            return distance >= 0f && distance <= beamRange && x * x + y * y <= radius * radius;
        }


        /// <summary>Aboard: inside the wharf</summary>
        internal bool IsAboard(Vector3 position)
        {
            return hall.Contains(position);
        }


        internal bool Fits(Vector3 size)
        {
            return size.x <= maxShip.x && size.y <= maxShip.y && size.z <= maxShip.z;
        }
    }
}
