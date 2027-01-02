using System;

namespace KerbalKonstructs.Modules
{
    /// <summary>
    /// The path down to a runway's touchdown point: along the ground (around the planet) in line with the runway, and
    /// rising with a constant angle. All distances in m, all angles in degrees.
    /// </summary>
    internal struct LandingPath
    {
        private const double degToRad = Math.PI / 180;

        // within this angle left and right of the path the approach can be flown directly
        private const double maxApproachAngle = 15;
        // the path's left and right limits, seen from the touchdown point
        private const double lateralAngle = 2.5;
        private const double minLateralLimit = 25;
        // above and below the path: this part of its height, but at least these heights
        private const double heightPart = 0.5;
        private const double minBelow = 10;
        private const double minAbove = 15;
        // where an approach begins when the vessel has to turn around
        private const double approachStart = 5000;

        private readonly Vector3d center;
        private readonly double radius;
        private readonly Vector3d up;
        private readonly Vector3d back;
        private readonly Vector3d right;
        private readonly double glideAngle;

        /// <summary>The vessel's place on the path</summary>
        internal struct Place
        {
            /// <summary>Along the ground to the touchdown point; negative behind it</summary>
            internal double distance;
            /// <summary>Right of the path (seen in landing direction); negative: left of it</summary>
            internal double lateral;
            /// <summary>Above the touchdown point</summary>
            internal double height;
        }

        internal enum State { OnPath, Off, TooLow }

        /// <summary>What the pilot sees</summary>
        internal struct Advice
        {
            internal State state;
            internal string text;
            /// <summary>Where the path is, seen from the vessel: right (up) is positive, 1 is the limit of "on the path"</summary>
            internal double needleX;
            internal double needleY;
        }


        internal LandingPath(Vector3d bodyCenter, Vector3d touchdown, Vector3d landingDirection, double glideAngle)
        {
            center = bodyCenter;
            Vector3d radial = touchdown - bodyCenter;
            radius = radial.magnitude;
            up = radial / radius;
            Vector3d forward = (landingDirection - up * Vector3d.Dot(landingDirection, up)).normalized;
            back = forward * -1;
            right = Vector3d.Cross(up, forward);
            this.glideAngle = glideAngle;
        }


        /// <summary>
        /// How far a position is off the line of an approach, seen from the touchdown point: 0 is exactly in front of the
        /// runway, 180 behind it
        /// </summary>
        internal static double AngleToApproach(Vector3d position, Vector3d touchdown, Vector3d landingDirection, Vector3d bodyCenter)
        {
            Vector3d up = (touchdown - bodyCenter).normalized;
            Vector3d offset = position - touchdown;
            offset = offset - up * Vector3d.Dot(offset, up);
            Vector3d back = (landingDirection - up * Vector3d.Dot(landingDirection, up)) * -1;
            double length = offset.magnitude * back.magnitude;
            return (length < 1e-6) ? 0 : Math.Acos(Math.Max(-1, Math.Min(1, Vector3d.Dot(offset, back) / length))) / degToRad;
        }


        /// <summary>
        /// The approach with the smallest angle. The current one (-1: none) is kept unless another is clearly better, so the
        /// choice doesn't jump between two.
        /// </summary>
        internal static int BestApproach(double[] angles, int current)
        {
            const double clearlyBetter = 15;
            int best = (current < 0) ? 0 : current;
            for (int i = 0; i < angles.Length; i++)
            {
                if (angles[i] < angles[best])
                {
                    best = i;
                }
            }
            return (current >= 0 && angles[best] > angles[current] - clearlyBetter) ? current : best;
        }


        internal double PathHeight(double distance)
        {
            return Math.Max(0, distance) * Math.Tan(glideAngle * degToRad);
        }


        /// <summary>A point in world space: its distance to the touchdown point along the ground, right of the path, above the touchdown point</summary>
        internal Vector3d Point(double distance, double lateral, double height)
        {
            double angle = distance / radius;
            return center + (up * Math.Cos(angle) + back * Math.Sin(angle)) * (radius + height) + right * lateral;
        }


        internal Place Locate(Vector3d position)
        {
            Vector3d radial = position - center;
            double magnitude = radial.magnitude;
            radial = radial / magnitude;
            return new Place
            {
                distance = Math.Atan2(Vector3d.Dot(radial, back), Vector3d.Dot(radial, up)) * radius,
                lateral = Math.Asin(Math.Max(-1, Math.Min(1, Vector3d.Dot(radial, right)))) * radius,
                height = magnitude - radius
            };
        }


        /// <summary>In front of the runway and roughly in line with it</summary>
        internal static bool IsOnApproach(Place place)
        {
            return place.distance > 0 && Math.Abs(place.lateral) <= Math.Max(minLateralLimit, place.distance * Math.Tan(maxApproachAngle * degToRad));
        }


        /// <summary>
        /// The distance of the point on the path to fly to: ahead of the vessel, so that it joins the path and then stays on it
        /// </summary>
        internal static double SteerDistance(Place place)
        {
            double off = Math.Abs(place.lateral);
            if (IsOnApproach(place))
            {
                double ahead = Math.Max(300, Math.Min(1500, place.distance * 0.3));
                return place.distance - Math.Max(2 * off, ahead);
            }
            if (place.distance > 3000 && off < 2 * place.distance)
            {
                return place.distance / 2;
            }
            // beside or behind the touchdown point: back to the beginning
            return approachStart;
        }


        internal Advice Judge(Place place)
        {
            double lateralLimit = Math.Max(minLateralLimit, place.distance * Math.Tan(lateralAngle * degToRad));
            double pathHeight = PathHeight(place.distance);
            double slope = Math.Max(0, place.distance);
            // the limits are angles, near the ground heights (the angles get too fine there)
            double lowest = Math.Min(slope * Math.Tan(glideAngle * (1 - heightPart) * degToRad), pathHeight - minBelow);
            double highest = Math.Max(slope * Math.Tan(glideAngle * (1 + heightPart) * degToRad), pathHeight + minAbove);

            Advice advice = new Advice
            {
                needleX = -place.lateral / lateralLimit,
                needleY = (place.height < pathHeight) ? (pathHeight - place.height) / (pathHeight - lowest) : (pathHeight - place.height) / (highest - pathHeight)
            };

            if (!IsOnApproach(place))
            {
                advice.state = State.Off;
                advice.text = "Fly to the approach";
                if (place.distance <= 0)
                {
                    advice.needleY = 0;
                }
                return advice;
            }

            string height = (advice.needleY > 1) ? "Too low: climb" : (advice.needleY < -1) ? "Too high: descend" : null;
            string side = (advice.needleX > 1) ? "right" : (advice.needleX < -1) ? "left" : null;
            advice.state = (advice.needleY > 1) ? State.TooLow : (height != null || side != null) ? State.Off : State.OnPath;
            advice.text = (height == null && side == null) ? "On the path"
                : (height == null) ? "Fly " + side
                : (side == null) ? height
                : height + ", fly " + side;
            return advice;
        }


        /// <summary>The runway's number for a landing heading: 90 degrees is "09"</summary>
        internal static string RunwayNumber(double heading)
        {
            int number = (int)Math.Round((heading % 360 + 360) % 360 / 10);
            return (number == 0 ? 36 : number).ToString("00");
        }
    }
}
