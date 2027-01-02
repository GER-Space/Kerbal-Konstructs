using UnityEngine;

namespace KerbalKonstructs.Modules.SpaceStations
{
    /// <summary>
    /// The way of a ship through the tractor beam, in the station's coordinates: in front of the opening, into the wharf,
    /// down to the deck; and the same way back. Only numbers here, StationBeam moves the ship.
    /// </summary>
    internal class BeamPath
    {
        internal enum Step
        {
            /// <summary>From anywhere in the cone to the point in front of the opening; the ship is turned on the way</summary>
            Approach,
            /// <summary>Through the opening to the place above the berth</summary>
            Enter,
            /// <summary>Down to the deck</summary>
            Lower,
            /// <summary>In the berth</summary>
            Berthed,
            /// <summary>Up from the deck</summary>
            Lift,
            /// <summary>Out of the wharf</summary>
            Exit,
            /// <summary>To the end of the cone, where the beam lets go</summary>
            Leave,
            /// <summary>Released</summary>
            Done,
        }

        /// <summary>Above the deck on the way in and out (m)</summary>
        private const float hoverHeight = 2f;
        private const float maxSpeedOutside = 20f;
        private const float maxSpeedInside = 4f;
        private const float maxSpeedLowering = 0.6f;
        /// <summary>The beam slows down before the next point with this (m/s²)</summary>
        private const float braking = 0.8f;
        /// <summary>The ship's speed away from the station when the beam lets go (m/s)</summary>
        internal const float releaseSpeed = 3f;

        private readonly StationLayout layout;
        // from the ship's center of mass down to its lowest point, and half its length, as it stands in the berth
        private readonly float below;
        private readonly float front;

        internal Step step;


        internal BeamPath(StationLayout layout, float below, float front, Step start)
        {
            this.layout = layout;
            this.below = below;
            this.front = front;
            step = start;
        }


        /// <summary>The point the ship's center of mass goes to in this step</summary>
        internal Vector3 Target
        {
            get
            {
                Vector3 berth = layout.berth + Vector3.up * below;
                Vector3 hover = berth + Vector3.up * hoverHeight;
                switch (step)
                {
                    case Step.Approach:
                    case Step.Exit:
                        return new Vector3(hover.x, hover.y, layout.mouth.z + front + 8f);
                    case Step.Enter:
                    case Step.Lift:
                        return hover;
                    case Step.Lower:
                    case Step.Berthed:
                        return berth;
                    default:
                        return new Vector3(layout.mouth.x, layout.mouth.y, layout.mouth.z + layout.beamRange);
                }
            }
        }


        private float MaxSpeed
        {
            get
            {
                switch (step)
                {
                    case Step.Approach:
                    case Step.Leave:
                        return maxSpeedOutside;
                    case Step.Lower:
                    case Step.Lift:
                        return maxSpeedLowering;
                    default:
                        return maxSpeedInside;
                }
            }
        }


        /// <summary>The velocity the ship should have at a position</summary>
        internal Vector3 Velocity(Vector3 position)
        {
            Vector3 way = Target - position;
            float distance = way.magnitude;
            if (distance < 0.001f || step == Step.Done)
            {
                return Vector3.zero;
            }
            // as fast as it can still stop at the target; at the end of the beam it keeps the release speed
            float end = (step == Step.Leave) ? releaseSpeed : 0f;
            float speed = Mathf.Sqrt(end * end + 2f * braking * distance);
            // close to the target in proportion to the distance, so it doesn't swing around it
            speed = Mathf.Min(speed, Mathf.Max(end, distance * 1.5f), MaxSpeed);
            return way * (speed / distance);
        }


        /// <summary>
        /// The next step, when the ship has reached the target of this one. isTurned: it has the berth's orientation;
        /// touches: it stands on the deck
        /// </summary>
        internal void Advance(Vector3 position, bool isTurned, bool touches)
        {
            float distance = (Target - position).magnitude;
            switch (step)
            {
                case Step.Approach:
                    if (distance < 1f && isTurned)
                    {
                        step = Step.Enter;
                    }
                    break;
                case Step.Enter:
                    if (distance < 0.15f)
                    {
                        step = Step.Lower;
                    }
                    break;
                case Step.Lower:
                    if (distance < 0.03f || touches)
                    {
                        step = Step.Berthed;
                    }
                    break;
                case Step.Lift:
                    if (distance < 0.15f)
                    {
                        step = Step.Exit;
                    }
                    break;
                case Step.Exit:
                    if (distance < 1f)
                    {
                        step = Step.Leave;
                    }
                    break;
                case Step.Leave:
                    if (distance < 2f || position.z > layout.mouth.z + layout.beamRange)
                    {
                        step = Step.Done;
                    }
                    break;
            }
        }
    }
}
