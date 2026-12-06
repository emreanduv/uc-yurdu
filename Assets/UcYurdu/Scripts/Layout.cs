using System.Collections.Generic;
using UnityEngine;

namespace UcYurdu
{
    // Map layout shared by the editor (ground bake) and the game (enemy routes, plots). Units are metres; the otağ stands at the origin.
    public static class Layout
    {
        public const float Half = 38f;          // playable half-size of the map
        public const float BakeHalf = 44f;      // ground texture covers a bit more than the playable area
        public const float PlazaR = 7.5f;

        static List<Vector3[]> paths;
        public static List<Vector3[]> Paths
        {
            get
            {
                if (paths != null) return paths;
                paths = new List<Vector3[]>();
                float[] dirs = { 90f, 0f, -90f, 180f }; // north, east, south, west (0° = +X, 90° = +Z)
                for (int k = 0; k < 4; k++)
                {
                    float a = dirs[k] * Mathf.Deg2Rad, ph = k * 1.7f;
                    var dir = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
                    var side = new Vector3(-dir.z, 0, dir.x);
                    var pts = new List<Vector3>();
                    for (float r = 46f; r >= 6f; r -= 1.6f)
                    {
                        float off = 1.5f * Mathf.Sin(r * 0.27f + ph) + 0.55f * Mathf.Sin(r * 0.78f + ph * 2f);
                        pts.Add(dir * r + side * off);
                    }
                    paths.Add(pts.ToArray());
                }
                return paths;
            }
        }

        public struct Plot { public string type; public int cost; public Vector3 pos; }
        static Plot[] plots;
        public static Plot[] Plots
        {
            get
            {
                if (plots != null) return plots;
                // angle in degrees (0 = east, 90 = north), radius in metres
                object[,] d =
                {
                    { "mill", -135f, 8.6f, 5 }, { "tower", 45f, 8.6f, 10 }, { "tower", 135f, 8.8f, 15 }, { "smith", -45f, 8.8f, 20 },
                    { "oba", -62f, 14.5f, 30 }, { "kerv", -152f, 15f, 40 }, { "tower", 28f, 14.2f, 35 }, { "mill", 118f, 14.6f, 25 },
                    { "burc", -28f, 14.2f, 60 }, { "tower", 152f, 14.2f, 50 },
                };
                plots = new Plot[d.GetLength(0)];
                for (int i = 0; i < plots.Length; i++)
                {
                    float a = (float)d[i, 1] * Mathf.Deg2Rad, r = (float)d[i, 2];
                    plots[i] = new Plot { type = (string)d[i, 0], cost = (int)d[i, 3], pos = new Vector3(Mathf.Cos(a) * r, 0, Mathf.Sin(a) * r) };
                }
                return plots;
            }
        }

        // Distance from a point to the nearest road centre line (XZ plane).
        public static float PathDist(Vector3 p)
        {
            float best = 1e9f;
            foreach (var path in Paths)
                for (int i = 0; i < path.Length - 1; i++)
                {
                    Vector3 a = path[i], b = path[i + 1], ab = b - a;
                    float t = Mathf.Clamp01(Vector3.Dot(p - a, ab) / ab.sqrMagnitude);
                    Vector3 q = a + ab * t; q.y = 0; var pp = p; pp.y = 0;
                    best = Mathf.Min(best, (pp - q).magnitude);
                }
            return best;
        }

        public static readonly Vector3 Pond = new Vector3(24f, 0, -23f);
        public const float PondRX = 5.2f, PondRZ = 3.4f;

        public static bool InPond(Vector3 p, float margin)
        {
            float x = (p.x - Pond.x) / (PondRX + margin), z = (p.z - Pond.z) / (PondRZ + margin);
            return x * x + z * z < 1f;
        }
    }
}
