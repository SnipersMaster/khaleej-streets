// Khaleej Streets - data exported from the web build (Resources/Data/world.json).
// Coordinates in the data are "game coordinates": x east, z south, metres, exactly as in the web version.
// Coords.U() converts them to Unity world space.
using System;
using System.Collections.Generic;
using UnityEngine;

namespace Khaleej
{
    [Serializable] public class CityData { public string n; public int x0, y0, x1, y1; public int taxi, taxi2 = -1; }   // taxi livery: body, roof + stripe
    [Serializable] public class RegionData { public string n; public float x, y, r; public string label; }
    [Serializable] public class LandmarkData { public string n; public float x, z, r; public string desc; public int proc; public string glb; public float sc, ox, oz, y0; public float[] spots; }
    [Serializable] public class ShopData { public string type, city; public float x, z; }
    [Serializable] public class DeckData { public string n; public float x0, z0, dx, dz, L, w; public int fill; public float[] P; [NonSerialized] public float[] grid; [NonSerialized] public int gnt, gnv; [NonSerialized] public bool gridLive; }
    [Serializable] public class StartData { public float x, z, a; public int money; }

    [Serializable]
    public class VehicleSpec
    {
        public string type, name, cls;
        public float L, W, H, max, acc, turn, grip, off, offGrip;
        public int heavy;
        public int[] pal;
        public string model, modelHi;
        public string[] wheels;
        public string paintMat, paint2Mat, paintNode, glass, glassNode;
        public int paint2Col;
        public string[] hide;
        public float eye, eyeX;
        public int four, lux, flash, wing, loud, noEnter;
    }

    [Serializable]
    public class WorldFile
    {
        public int TS, MW, MH, CHM, NCX, NCZ;
        public float SEAY, CLEAR;
        public string T, BR, CID, LAMP;
        public CityData[] cities;
        public RegionData[] regions;
        public LandmarkData[] landmarks;
        public float[] circles, rects;
        public ShopData[] shops;
        public DeckData[] decks;
        public float[] piers;
        public string JN;            // junction kind per tile (city rebuild, Dec 2026): 1 signals, 2 other junction, 3 roundabout ring, 4 flyover square
        public int[] jsq;            // junction squares: x0, z0, x1, z1 (tiles, inclusive), kind
        public float[] rabs;         // roundabouts: centre x, centre z, half size (tiles)
        public VehicleSpec[] specs;
        public int[] cols;
        public StartData start;
    }

    public static class GameData
    {
        public static WorldFile W;
        public static Dictionary<string, VehicleSpec> Specs = new Dictionary<string, VehicleSpec>();

        public static void Load()
        {
            if (W != null) return;
            var ta = Resources.Load<TextAsset>("Data/world");
            if (ta == null) throw new Exception("Khaleej: Resources/Data/world.json is missing");
            W = JsonUtility.FromJson<WorldFile>(ta.text);
            Specs.Clear();
            foreach (var s in W.specs) Specs[s.type] = s;
        }

        public static Color Hex(int c) => new Color(((c >> 16) & 255) / 255f, ((c >> 8) & 255) / 255f, (c & 255) / 255f);
    }
}
