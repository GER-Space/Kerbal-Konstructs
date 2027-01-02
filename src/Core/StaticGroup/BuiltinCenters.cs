namespace KerbalKonstructs.Core
{
    class BuiltinCenters
    {
        internal static void AddAllBuiltinCenters()
        {
            AddPQSCenter("KSC");
            AddPQSCenter("KSC2");
            AddPQSCenter("Pyramids");
            AddPQSCenter("IslandAirfield");

            if (Expansions.ExpansionsLoader.IsExpansionInstalled("MakingHistory"))
            {
                AddPQSCenter2("Desert_Airfield");
                AddPQSCenter2("Woomerang_Launch_Site");
            }
        }


        internal static void AddPQSCenter2(string tgtName)
        {
            CelestialBody body = ConfigUtil.GetCelestialBody("HomeWorld");
            var mods = body.pqsController.GetComponentsInChildren<PQSCity2>(true);
            PQSCity2 tgtPQS = null;

            foreach (var m in mods)
            {
                //Log.Normal("PQS2Name: " + m.name);
                if (m.name == tgtName)
                {
                    tgtPQS = m;
                    continue;
                }
            }
            if (tgtPQS == null)
            {
                Log.Normal("No BasePQS found: " + tgtName);
                return;
            }
            AddPQSCity2Center(tgtPQS, body);
        }


        /// <summary>
        /// The built-in group of a KSP PQSCity2 object (e.g. a launch site of Making History), made if it is missing;
        /// null if it can't be made
        /// </summary>
        internal static GroupCenter GetOrAddPQSCity2Center(PQSCity2 city, CelestialBody body)
        {
            string key = body.name + "_" + city.name + "_Builtin";
            if (!StaticDatabase.HasGroupCenter(key))
            {
                AddPQSCity2Center(city, body);
            }
            return StaticDatabase.HasGroupCenter(key) ? StaticDatabase.GetGroupCenter(key) : null;
        }


        private static void AddPQSCity2Center(PQSCity2 tgtPQS, CelestialBody body)
        {
            string tgtName = tgtPQS.name;
            GroupCenter newGroup = new GroupCenter();
            newGroup.isBuiltIn = true;
            newGroup.Group = tgtName + "_Builtin";
            newGroup.CelestialBody = body;

            newGroup.RotationAngle = (float)tgtPQS.rotation;
            newGroup.RadialPosition = KKMath.GetRadiadFromLatLng(body, tgtPQS.lat, tgtPQS.lon);

            //newGroup.RadiusOffset = (float)0;
            newGroup.RadiusOffset = (float)tgtPQS.alt;
            newGroup.SeaLevelAsReference = true;
            //newGroup.repositionToSphere = tgtPQS.repositionToSphere;
            newGroup.Spawn();

        }

        internal static void AddPQSCenter(string tgtName)
        {
            CelestialBody body = ConfigUtil.GetCelestialBody("HomeWorld");
            var mods = body.pqsController.GetComponentsInChildren<PQSCity>(true);
            PQSCity tgtPQS = null;

            foreach (var m in mods)
            {
                //Log.Normal("PQSName: " + m.name);
                if (m.name == tgtName)
                {
                    tgtPQS = m;
                    continue;
                }
            }
            if (tgtPQS == null)
            {
                Log.Normal("No BasePQS found: " + tgtName);
                return;
            }

            GroupCenter newGroup = new GroupCenter();
            newGroup.isBuiltIn = true;
            newGroup.Group = tgtName + "_Builtin";
            newGroup.CelestialBody = body;

            newGroup.RotationAngle = tgtPQS.reorientFinalAngle;
            newGroup.RadialPosition = tgtPQS.repositionRadial;

            //newGroup.RadiusOffset = (float)0;
            newGroup.RadiusOffset = (float)tgtPQS.repositionRadiusOffset;
            //newGroup.repositionToSphere = false;
            newGroup.SeaLevelAsReference = tgtPQS.repositionToSphere;

            newGroup.Spawn();




            //newGroup.Update();
            //Log.Normal("Added GroupCenter:" + newGroup.Group);
        }



    }
}
