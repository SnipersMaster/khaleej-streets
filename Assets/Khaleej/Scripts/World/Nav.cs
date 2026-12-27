// GPS navigation (port of routeTiles / corners / navUpdate / navInstr / navMesh): a road route to the
// job target or the pinned waypoint, drawn as a blue ribbon on the road and on the maps.
using System.Collections.Generic;
using UnityEngine;

namespace Khaleej
{
    public class Nav
    {
        public List<Vector2> pts;       // route corners in game metres, starting at the player
        public Vector2? end;            // off-road final leg
        string key = ""; float t;
        GameObject meshGo; Mesh mesh;
        static int[] prev; static int[] queue;

        // during an activity a job's route is hidden (the job waits); only a route the activity sets itself shows
        public Vector2? Target(GameManager g) => g.jobs.mission != null && !g.activities.Busy ? g.jobs.mission.t.P : g.waypoint;

        public static Vector2Int RoadTileOf(float x, float z) { var r = World.NearestRoad(x, z); return new Vector2Int(Mathf.FloorToInt(r.x / World.TS), Mathf.FloorToInt(r.y / World.TS)); }

        public static List<Vector2Int> RouteTiles(Vector2Int a, Vector2Int b)
        {
            int N = World.MW * World.MH;
            if (prev == null || prev.Length != N) { prev = new int[N]; queue = new int[N]; }
            for (int i = 0; i < N; i++) prev[i] = -1;
            int s = World.I(a.x, a.y), goal = World.I(b.x, b.y);
            if (s == goal) return new List<Vector2Int> { a };
            prev[s] = s; int h = 0, tl = 0; queue[tl++] = s;
            while (h < tl)
            {
                int c = queue[h++]; if (c == goal) break;
                int x = c % World.MW, y = c / World.MW;
                for (int k = 0; k < 4; k++)
                {
                    int nx = x + World.DIRS[k, 0], ny = y + World.DIRS[k, 1];
                    if (!World.Inb(nx, ny) || !World.IsRoad(nx, ny)) continue;
                    int n = World.I(nx, ny); if (prev[n] != -1) continue;
                    prev[n] = c; queue[tl++] = n;
                }
            }
            if (prev[goal] == -1) return null;
            var outp = new List<Vector2Int>();
            for (int c = goal; ; c = prev[c]) { outp.Add(new Vector2Int(c % World.MW, c / World.MW)); if (c == s) break; }
            outp.Reverse();
            return outp;
        }

        public static List<Vector2> Corners(List<Vector2Int> tiles)
        {
            var o = new List<Vector2>();
            Vector2 P(Vector2Int q) => new Vector2((q.x + .5f) * World.TS, (q.y + .5f) * World.TS);
            if (tiles.Count < 2) { foreach (var q in tiles) o.Add(P(q)); return o; }
            o.Add(P(tiles[0]));
            for (int i = 1; i < tiles.Count - 1; i++)
            {
                var a = tiles[i - 1]; var b = tiles[i]; var c = tiles[i + 1];
                if (b.x - a.x != c.x - b.x || b.y - a.y != c.y - b.y) o.Add(P(b));
            }
            o.Add(P(tiles[tiles.Count - 1]));
            return o;
        }

        /// The route as it is driven: on the right-hand carriageway of each two-tile road, `laneOff` metres to
        /// the right of the tile centre (the right-hand lane), turning at the crossing point of the two lanes.
        public static List<Vector2> LaneCorners(List<Vector2Int> tiles, float laneOff)
        {
            if (tiles == null || tiles.Count < 2) return Corners(tiles ?? new List<Vector2Int>());
            int DirOf(Vector2Int a, Vector2Int b) { int dx = b.x - a.x, dy = b.y - a.y; for (int k = 0; k < 4; k++) if (World.DIRS[k, 0] == dx && World.DIRS[k, 1] == dy) return k; return 0; }
            // straight runs of tiles going the same way
            var runs = new List<(int d, int i0, int i1)>();
            int start = 0, cur = DirOf(tiles[0], tiles[1]);
            for (int i = 1; i < tiles.Count - 1; i++) { int d = DirOf(tiles[i], tiles[i + 1]); if (d != cur) { runs.Add((cur, start, i)); start = i; cur = d; } }
            runs.Add((cur, start, tiles.Count - 1));
            // each run sits on one line: the right-hand tile of the pair (most tiles vote), plus the lane offset
            var line = new float[runs.Count];
            for (int r = 0; r < runs.Count; r++)
            {
                var (d, i0, i1) = runs[r]; int rx = -World.DIRS[d, 1], ry = World.DIRS[d, 0]; bool ew = World.DIRS[d, 0] != 0;
                var votes = new Dictionary<int, int>(); int best = 0, bestN = -1;
                for (int i = i0; i <= i1; i++)
                {
                    var t = tiles[i]; if (World.IsRoad(t.x + rx, t.y + ry) && !World.IsRoad(t.x + 2 * rx, t.y + 2 * ry)) t = new Vector2Int(t.x + rx, t.y + ry);
                    int c = ew ? t.y : t.x; votes[c] = (votes.TryGetValue(c, out var n) ? n : 0) + 1;
                    if (votes[c] > bestN) { bestN = votes[c]; best = c; }
                }
                line[r] = (best + .5f) * World.TS + (ew ? ry : rx) * laneOff;
            }
            bool EW(int r) => World.DIRS[runs[r].d, 0] != 0;
            Vector2 On(int r, Vector2Int t) => EW(r) ? new Vector2((t.x + .5f) * World.TS, line[r]) : new Vector2(line[r], (t.y + .5f) * World.TS);
            var o = new List<Vector2> { On(0, tiles[0]) };
            for (int r = 0; r < runs.Count - 1; r++)
            {
                if (EW(r) != EW(r + 1)) o.Add(EW(r) ? new Vector2(line[r + 1], line[r]) : new Vector2(line[r], line[r + 1]));   // where the two lanes cross
                else { o.Add(On(r, tiles[runs[r].i1])); o.Add(On(r + 1, tiles[runs[r + 1].i0])); }                         // U-turn
            }
            o.Add(On(runs.Count - 1, tiles[tiles.Count - 1]));
            return o;
        }

        public void Update(GameManager g, bool force, float dt)
        {
            var tg = Target(g);
            if (!tg.HasValue) { if (pts != null) { pts = null; key = ""; BuildMesh(); } return; }
            var p = g.Focus; string k = Mathf.RoundToInt(tg.Value.x) + "," + Mathf.RoundToInt(tg.Value.y);
            t -= dt;
            if (!force && k == key && t > 0) return;
            t = 1; key = k;
            if (g.AirNav)
            {   // flying or sailing: a straight line to the pin, no ribbon on the road
                t = .2f; key = k + "air";
                pts = new List<Vector2> { p, tg.Value }; end = null; if (mesh != null) mesh.Clear();
                return;
            }
            var tl = RouteTiles(RoadTileOf(p.x, p.y), RoadTileOf(tg.Value.x, tg.Value.y));
            pts = new List<Vector2> { p };
            if (tl == null) { pts.Add(tg.Value); end = null; }
            else { pts.AddRange(LaneCorners(tl, Car.LaneR)); end = tg.Value; }
            BuildMesh();
        }

        static float Len(List<Vector2> P) { float d = 0; for (int i = 1; i < P.Count; i++) d += Vector2.Distance(P[i], P[i - 1]); return d; }

        public struct Instr { public string turn; public float d, total, eta; }
        public bool Instruction(GameManager g, out Instr r)
        {
            r = new Instr();
            var P = pts; if (P == null || P.Count < 2) return false;
            float total = Len(P) + (end.HasValue ? Vector2.Distance(end.Value, P[P.Count - 1]) : 0);
            float d = Vector2.Distance(P[1], P[0]) + (P.Count > 2 ? Vector2.Distance(P[2], P[1]) : 0); string turn = null;
            for (int i = 2; i < P.Count - 1; i++)
            {
                float ax = P[i].x - P[i - 1].x, az = P[i].y - P[i - 1].y, bx = P[i + 1].x - P[i].x, bz = P[i + 1].y - P[i].y;
                if (Mathf.Sqrt(ax * ax + az * az) < 1) continue;
                float cr = ax * bz - az * bx;
                if (Mathf.Abs(cr) > 1e-3f) { turn = cr > 0 ? "right" : "left"; break; }
                d += Mathf.Sqrt(bx * bx + bz * bz);
            }
            if (turn == null) d = total;
            var c = g.playerCar; float sp = c != null ? Mathf.Max(8, c.Speed) : (g.player.moving ? 3.5f : 13.9f);
            r.turn = turn; r.d = d; r.total = total; r.eta = total / sp;
            return true;
        }

        void BuildMesh()
        {
            if (meshGo == null)
            {
                meshGo = new GameObject("GPS route", typeof(MeshFilter), typeof(MeshRenderer));
                mesh = new Mesh { name = "route" }; mesh.MarkDynamic();
                meshGo.GetComponent<MeshFilter>().sharedMesh = mesh;
                var mr = meshGo.GetComponent<MeshRenderer>(); mr.sharedMaterial = Mats.NavRoute; mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; mr.receiveShadows = false;
            }
            mesh.Clear();
            if (pts == null || pts.Count < 2) return;
            var v = new List<Vector3>(); var tri = new List<int>();
            float w = 1.1f, left = 900;
            void Tri(Vector3 a, Vector3 b, Vector3 c) { int n = v.Count; v.Add(a); v.Add(b); v.Add(c); tri.Add(n); tri.Add(n + 1); tri.Add(n + 2); tri.Add(n); tri.Add(n + 2); tri.Add(n + 1); }
            for (int i = 1; i < pts.Count && left > 0; i++)
            {
                Vector2 p0 = pts[i - 1], p1 = pts[i]; float L = Vector2.Distance(p0, p1); if (L < .01f) continue;
                float ux = (p1.x - p0.x) / L, uz = (p1.y - p0.y) / L, nx = -uz * w, nz = ux * w, len = Mathf.Min(L, left); left -= len;
                for (float s = 0; s < len; s += 4)
                {
                    float e = Mathf.Min(len, s + 2.6f), ax = p0.x + ux * s, az = p0.y + uz * s, bx = p0.x + ux * e, bz = p0.y + uz * e;
                    float y = World.ElevAt(ax, az) + .1f;
                    Vector3 U(float x, float z) => Coords.U(x, y, z);
                    Tri(U(ax + nx, az + nz), U(bx + nx, bz + nz), U(bx - nx, bz - nz));
                    Tri(U(ax + nx, az + nz), U(bx - nx, bz - nz), U(ax - nx, az - nz));
                    float tx = bx + ux * .9f, tz = bz + uz * .9f;
                    Tri(U(bx + nx * 1.4f, bz + nz * 1.4f), U(tx, tz), U(bx - nx * 1.4f, bz - nz * 1.4f));
                }
            }
            mesh.indexFormat = v.Count > 65000 ? UnityEngine.Rendering.IndexFormat.UInt32 : UnityEngine.Rendering.IndexFormat.UInt16;
            mesh.SetVertices(v); mesh.SetTriangles(tri, 0); mesh.RecalculateBounds();
        }
    }
}
