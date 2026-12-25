using System.Collections.Generic;
using UnityEngine;

namespace FactoryTycoon.Grid
{
    /// <summary>
    /// Pure-C# procedural low-poly mesh generator for organic industrial city features:
    /// smooth curved & sloped ribbons (expressways, ramps, arched bridges, bypasses),
    /// circular roundabouts, meandering industrial canals, and sculpted rolling hills.
    /// Produces crisp, collider-free meshes with proper UVs and flat-shaded / clean normals.
    /// </summary>
    public static class ProceduralRoadMeshBuilder
    {
        public static Vector3[] SampleCatmullRom(Vector3[] controlPoints, int samplesPerSegment = 12, bool closed = false)
        {
            if (controlPoints == null || controlPoints.Length < 2) return controlPoints;
            int n = controlPoints.Length;
            int segCount = closed ? n : n - 1;
            var result = new List<Vector3>(segCount * samplesPerSegment + 1);

            for (int i = 0; i < segCount; i++)
            {
                Vector3 p0 = closed ? controlPoints[(i - 1 + n) % n] : controlPoints[Mathf.Max(0, i - 1)];
                Vector3 p1 = controlPoints[i % n];
                Vector3 p2 = controlPoints[(i + 1) % n];
                Vector3 p3 = closed ? controlPoints[(i + 2) % n] : controlPoints[Mathf.Min(n - 1, i + 2)];

                int steps = (i == segCount - 1 && !closed) ? samplesPerSegment : samplesPerSegment;
                for (int s = 0; s < steps; s++)
                {
                    float t = s / (float)samplesPerSegment;
                    result.Add(EvalCatmullRom(p0, p1, p2, p3, t));
                }
            }

            if (!closed)
            {
                result.Add(controlPoints[n - 1]);
            }
            else
            {
                result.Add(result[0]);
            }

            return result.ToArray();
        }

        private static Vector3 EvalCatmullRom(Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3, float t)
        {
            float t2 = t * t;
            float t3 = t2 * t;
            return 0.5f * (
                (2f * p1) +
                (-p0 + p2) * t +
                (2f * p0 - 5f * p1 + 4f * p2 - p3) * t2 +
                (-p0 + 3f * p1 - 3f * p2 + p3) * t3);
        }

        /// <summary>
        /// Offset a 3D centerline laterally in the XZ plane (positive offset = right side of travel direction).
        /// Ideal for generating left/right traffic lanes from a single highway or curved road spline.
        /// </summary>
        public static Vector3[] OffsetPathLateral(Vector3[] centerline, float lateralOffset, float yOffset = 0f, bool reverse = false, bool closed = false)
        {
            if (centerline == null || centerline.Length < 2) return centerline;
            int n = centerline.Length;
            var pts = new Vector3[n];
            for (int i = 0; i < n; i++)
            {
                Vector3 tan;
                if (closed && (i == 0 || i == n - 1))
                {
                    Vector3 d = centerline[1] - centerline[n - 2];
                    d.y = 0f;
                    tan = d.sqrMagnitude > 0.0001f ? d.normalized : Vector3.forward;
                }
                else
                {
                    tan = ComputeTangentXZ(centerline, i);
                }
                Vector3 right = new Vector3(tan.z, 0f, -tan.x);
                pts[i] = centerline[i] + right * lateralOffset + new Vector3(0f, yOffset, 0f);
            }

            if (reverse)
            {
                System.Array.Reverse(pts);
            }
            return pts;
        }

        public static Vector3 ComputeTangentXZ(Vector3[] path, int index)
        {
            int n = path.Length;
            Vector3 a = path[Mathf.Max(0, index - 1)];
            Vector3 b = path[Mathf.Min(n - 1, index + 1)];
            Vector3 d = b - a;
            d.y = 0f;
            if (d.sqrMagnitude < 0.0001f) return Vector3.forward;
            return d.normalized;
        }

        /// <summary>
        /// Builds a complete 3D curved/sloped road: asphalt ribbon, left & right curbs or elevated highway parapets,
        /// curved dashed centerlines, and optional concrete bridge piers when elevated.
        /// </summary>
        public static Transform BuildCurvedRoad(
            Transform parent,
            string name,
            Vector3[] path,
            float roadWidth,
            Material asphaltMat,
            Material concreteMat,
            Material roadWhiteMat,
            Material pierMat,
            bool isElevatedViaduct = false,
            bool buildPiers = false,
            float pierSpacing = 22f,
            System.Func<Vector3, bool> shouldSkipPierAt = null,
            bool closed = false,
            IReadOnlyList<Vector3> curbExclusions = null)
        {
            if (path == null || path.Length < 2) return null;

            var root = new GameObject(name).transform;
            root.SetParent(parent, false);

            // 1. Main asphalt ribbon (slight deck thickness for viaducts/bridges)
            float deckThickness = isElevatedViaduct ? 0.58f : 0.08f;
            float deckTopOffset = isElevatedViaduct ? 0.0f : -0.008f;
            CreateMeshObject(
                root,
                "AsphaltRibbon",
                BuildRibbonBoxMesh(path, roadWidth, deckThickness, deckTopOffset, closed: closed, uvTileMeters: 8f),
                asphaltMat);

            // 2. Left & right concrete curbs (split cleanly around roundabouts & T-junctions so ZERO curbs cross intersections!)
            float curbW = isElevatedViaduct ? 0.52f : 0.65f;
            float curbH = isElevatedViaduct ? 0.92f : 0.11f;
            float curbTopOffset = isElevatedViaduct ? 0.65f : 0.032f;
            float halfSide = roadWidth * 0.5f + curbW * 0.45f;

            var rightEdge = OffsetPathLateral(path, halfSide, closed: closed);
            var leftEdge = OffsetPathLateral(path, -halfSide, closed: closed);
            BuildTrimmedRibbons(root, "CurbRight", rightEdge, curbW, curbH, curbTopOffset, closed, 6f, concreteMat, curbExclusions);
            BuildTrimmedRibbons(root, "CurbLeft", leftEdge, curbW, curbH, curbTopOffset, closed, 6f, concreteMat, curbExclusions);

            // 3. Curved dashed center markings (trimmed cleanly around roundabouts & junctions!)
            if (curbExclusions == null || curbExclusions.Count == 0)
            {
                CreateMeshObject(
                    root,
                    "DashedCenterline",
                    BuildDashedStripMesh(path, stripWidth: 0.24f, dashLength: 2.6f, gapLength: 3.2f, yOffset: deckTopOffset + 0.032f),
                    roadWhiteMat);
            }
            else
            {
                var dashRuns = SplitPathOutsideCircles(path, curbExclusions);
                for (int r = 0; r < dashRuns.Count; r++)
                {
                    CreateMeshObject(
                        root,
                        $"DashedCenterline_{r}",
                        BuildDashedStripMesh(dashRuns[r], stripWidth: 0.24f, dashLength: 2.6f, gapLength: 3.2f, yOffset: deckTopOffset + 0.032f),
                        roadWhiteMat);
                }
            }

            // 4. Concrete bridge piers under elevated sections (sunk safely below sloping deck so caps NEVER poke through!)
            if (buildPiers)
            {
                float accum = 0f;
                float nextPier = pierSpacing * 0.5f;
                for (int i = 1; i < path.Length; i++)
                {
                    float seg = Vector3.Distance(path[i - 1], path[i]);
                    accum += seg;
                    if (accum < nextPier) continue;
                    nextPier += pierSpacing;

                    Vector3 p = path[i];
                    if (p.y < 1.35f) continue;
                    if (shouldSkipPierAt != null && shouldSkipPierAt(p)) continue;

                    Vector3 tan = ComputeTangentXZ(path, i);
                    Vector3 right = new Vector3(tan.z, 0f, -tan.x);
                    Quaternion yawRot = Quaternion.LookRotation(tan, Vector3.up);

                    float pierTopY = p.y - Mathf.Max(deckThickness, 0.52f) - 0.14f;
                    float pierHeight = Mathf.Max(0.4f, pierTopY + 0.35f);
                    float pierCenterY = pierTopY - pierHeight * 0.5f;
                    float colOffset = roadWidth * 0.30f;

                    Vector3 leftColPos = new Vector3(p.x - right.x * colOffset, pierCenterY, p.z - right.z * colOffset);
                    Vector3 rightColPos = new Vector3(p.x + right.x * colOffset, pierCenterY, p.z + right.z * colOffset);
                    Vector3 capPos = new Vector3(p.x, pierTopY - 0.28f, p.z);

                    CreateSimpleBox(root, $"PierL_{i}", leftColPos, new Vector3(1.05f, pierHeight, 1.25f), yawRot, pierMat ?? concreteMat);
                    CreateSimpleBox(root, $"PierR_{i}", rightColPos, new Vector3(1.05f, pierHeight, 1.25f), yawRot, pierMat ?? concreteMat);
                    CreateSimpleBox(root, $"PierCap_{i}", capPos, new Vector3(roadWidth * 0.86f, 0.50f, 1.40f), yawRot, concreteMat);
                }
            }

            return root;
        }

        private static void BuildTrimmedRibbons(
            Transform root,
            string baseName,
            Vector3[] edgePts,
            float width,
            float height,
            float topOffset,
            bool closed,
            float uvTile,
            Material mat,
            IReadOnlyList<Vector3> exclusions)
        {
            if (exclusions == null || exclusions.Count == 0)
            {
                CreateMeshObject(root, baseName, BuildRibbonBoxMesh(edgePts, width, height, topOffset, closed, uvTile), mat);
                return;
            }

            var runs = SplitPathOutsideCircles(edgePts, exclusions);
            for (int r = 0; r < runs.Count; r++)
            {
                CreateMeshObject(root, $"{baseName}_{r}", BuildRibbonBoxMesh(runs[r], width, height, topOffset, closed: false, uvTile), mat);
            }
        }

        private static List<Vector3[]> SplitPathOutsideCircles(Vector3[] pts, IReadOnlyList<Vector3> circles)
        {
            var runs = new List<Vector3[]>();
            var current = new List<Vector3>();

            bool IsExcluded(Vector3 p)
            {
                if (p.y > 1.8f) return false; // Elevated bridge deck clears ground junctions
                for (int c = 0; c < circles.Count; c++)
                {
                    Vector3 ex = circles[c]; // x, radius, z
                    float dx = p.x - ex.x;
                    float dz = p.z - ex.z;
                    if (dx * dx + dz * dz < ex.y * ex.y) return true;
                }
                return false;
            }

            for (int i = 0; i < pts.Length; i++)
            {
                if (!IsExcluded(pts[i]))
                {
                    current.Add(pts[i]);
                }
                else if (current.Count >= 2)
                {
                    runs.Add(current.ToArray());
                    current.Clear();
                }
                else
                {
                    current.Clear();
                }
            }
            if (current.Count >= 2) runs.Add(current.ToArray());
            return runs;
        }

        /// <summary>
        /// Builds a pure stone park walking trail (no curbs, no dashed white road stripes).
        /// </summary>
        public static Transform BuildStoneParkTrail(
            Transform parent,
            string name,
            Vector3[] path,
            float width,
            Material stoneMat)
        {
            if (path == null || path.Length < 2) return null;
            var root = new GameObject(name).transform;
            root.SetParent(parent, false);
            CreateMeshObject(root, "TrailStone", BuildRibbonBoxMesh(path, width, 0.05f, 0.028f, closed: false, uvTileMeters: 4f), stoneMat);
            return root;
        }

        /// <summary>
        /// Builds a smooth 32-segment circular roundabout with asphalt ring, inner/outer concrete curbs,
        /// circular dashed lane markings, and a raised green center island.
        /// </summary>
        public static Transform BuildRoundabout(
            Transform parent,
            string name,
            Vector3 center,
            float innerRadius,
            float outerRadius,
            Material asphaltMat,
            Material concreteMat,
            Material roadWhiteMat,
            Material grassMat)
        {
            var root = new GameObject(name).transform;
            root.SetParent(parent, false);
            root.localPosition = center;

            const int segs = 32;
            float midRadius = (innerRadius + outerRadius) * 0.5f;
            float ringWidth = outerRadius - innerRadius;

            var midRing = BuildCirclePoints(Vector3.zero, midRadius, segs);
            var innerCurbRing = BuildCirclePoints(Vector3.zero, innerRadius - 0.25f, segs);

            // Slightly elevated asphalt (+0.016f) cleanly blends over incoming diagonal roads without curb artifacts
            CreateMeshObject(root, "RingAsphalt", BuildRibbonBoxMesh(midRing, ringWidth + 0.45f, 0.09f, 0.016f, closed: true, uvTileMeters: 8f), asphaltMat);
            CreateMeshObject(root, "InnerCurb", BuildRibbonBoxMesh(innerCurbRing, 0.55f, 0.16f, 0.075f, closed: true, uvTileMeters: 6f), concreteMat);
            CreateMeshObject(root, "LaneDashes", BuildDashedStripMesh(midRing, 0.20f, 1.6f, 1.9f, 0.032f), roadWhiteMat);

            // Lush green center island disc
            CreateMeshObject(root, "CenterIsland", BuildDiscMesh(innerRadius - 0.35f, 0.18f, 0.085f, segs), grassMat);

            return root;
        }

        public static Vector3[] BuildArcPoints(Vector3 center, float radius, float startDeg, float endDeg, int segments)
        {
            var pts = new Vector3[segments + 1];
            for (int i = 0; i <= segments; i++)
            {
                float deg = Mathf.Lerp(startDeg, endDeg, i / (float)segments);
                float rad = deg * Mathf.Deg2Rad;
                pts[i] = center + new Vector3(Mathf.Cos(rad) * radius, 0f, Mathf.Sin(rad) * radius);
            }
            return pts;
        }

        /// <summary>
        /// Builds a meandering curved industrial canal with glossy deep water ribbon & stepped concrete embankments.
        /// </summary>
        public static Transform BuildCurvedCanal(
            Transform parent,
            string name,
            Vector3[] centerPath,
            float waterWidth,
            Material waterMat,
            Material embankmentMat)
        {
            if (centerPath == null || centerPath.Length < 2) return null;

            var root = new GameObject(name).transform;
            root.SetParent(parent, false);

            // Shimmering water surface cleanly ABOVE the grass plane (-0.06) and recessed below the concrete quay walls (+0.16)
            CreateMeshObject(
                root,
                "CanalWater",
                BuildRibbonBoxMesh(centerPath, waterWidth, 0.08f, 0.01f, closed: false, uvTileMeters: 16f),
                waterMat);

            // Left & right raised concrete quay walls framing the water cleanly
            float bankW = 1.65f;
            float sideDist = waterWidth * 0.5f + bankW * 0.42f;
            var rightBank = OffsetPathLateral(centerPath, sideDist);
            var leftBank = OffsetPathLateral(centerPath, -sideDist);
            CreateMeshObject(root, "EmbankmentRight", BuildRibbonBoxMesh(rightBank, bankW, 0.32f, 0.16f, closed: false, uvTileMeters: 8f), embankmentMat);
            CreateMeshObject(root, "EmbankmentLeft", BuildRibbonBoxMesh(leftBank, bankW, 0.32f, 0.16f, closed: false, uvTileMeters: 8f), embankmentMat);

            return root;
        }

        /// <summary>
        /// Builds an organic, flat-shaded low-poly rolling hill mesh with deterministic radial ridges.
        /// Pair with SampleHillHeight() so hilltop trees & wind turbines sit flush on the surface.
        /// </summary>
        public static Transform BuildSculptedHill(
            Transform parent,
            string name,
            Vector3 center,
            float radiusX,
            float radiusZ,
            float peakHeight,
            int seed,
            Material grassMat)
        {
            var root = new GameObject(name).transform;
            root.SetParent(parent, false);
            root.localPosition = new Vector3(center.x, -0.08f, center.z);

            const int rings = 6;
            const int slices = 16;

            var ringVerts = new Vector3[rings + 1, slices];
            Vector3 apex = new Vector3(0f, peakHeight, 0f);

            for (int r = 1; r <= rings; r++)
            {
                float u = r / (float)rings; // 0 = center, 1 = outer skirt
                for (int s = 0; s < slices; s++)
                {
                    float ang = (s / (float)slices) * Mathf.PI * 2f;
                    float radialNoise = 1f + 0.14f * Mathf.Sin(ang * 3f + seed * 1.3f) + 0.08f * Mathf.Cos(ang * 5f - seed * 0.7f);
                    float lx = Mathf.Cos(ang) * radiusX * u * radialNoise;
                    float lz = Mathf.Sin(ang) * radiusZ * u * radialNoise;
                    float h = EvalHillElevation(u, ang, peakHeight, seed);
                    ringVerts[r, s] = new Vector3(lx, h, lz);
                }
            }

            // Build flat-shaded triangle soup for crisp low-poly faceted hillside shading!
            var verts = new List<Vector3>();
            var uvs = new List<Vector2>();
            var tris = new List<int>();

            void AddTri(Vector3 a, Vector3 b, Vector3 c)
            {
                int idx = verts.Count;
                verts.Add(a);
                verts.Add(b);
                verts.Add(c);
                uvs.Add(new Vector2(a.x * 0.06f, a.z * 0.06f));
                uvs.Add(new Vector2(b.x * 0.06f, b.z * 0.06f));
                uvs.Add(new Vector2(c.x * 0.06f, c.z * 0.06f));
                tris.Add(idx);
                tris.Add(idx + 1);
                tris.Add(idx + 2);
            }

            for (int s = 0; s < slices; s++)
            {
                int next = (s + 1) % slices;
                AddTri(apex, ringVerts[1, next], ringVerts[1, s]);
            }

            for (int r = 1; r < rings; r++)
            {
                for (int s = 0; s < slices; s++)
                {
                    int next = (s + 1) % slices;
                    Vector3 v00 = ringVerts[r, s];
                    Vector3 v01 = ringVerts[r, next];
                    Vector3 v10 = ringVerts[r + 1, s];
                    Vector3 v11 = ringVerts[r + 1, next];
                    AddTri(v00, v01, v11);
                    AddTri(v00, v11, v10);
                }
            }

            var mesh = new Mesh { name = $"{name}_Mesh" };
            mesh.SetVertices(verts);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();

            CreateMeshObject(root, "HillSurface", mesh, grassMat);
            return root;
        }

        public static float SampleHillHeight(Vector3 hillCenter, float radiusX, float radiusZ, float peakHeight, int seed, float worldX, float worldZ)
        {
            float dx = worldX - hillCenter.x;
            float dz = worldZ - hillCenter.z;
            float ang = Mathf.Atan2(dz, dx);
            float radialNoise = 1f + 0.14f * Mathf.Sin(ang * 3f + seed * 1.3f) + 0.08f * Mathf.Cos(ang * 5f - seed * 0.7f);
            float nx = dx / Mathf.Max(0.1f, radiusX * radialNoise);
            float nz = dz / Mathf.Max(0.1f, radiusZ * radialNoise);
            float u = Mathf.Sqrt(nx * nx + nz * nz);
            if (u >= 1f) return -0.06f;
            return -0.08f + EvalHillElevation(u, ang, peakHeight, seed);
        }

        private static float EvalHillElevation(float u, float ang, float peakHeight, int seed)
        {
            // Smooth cosine bell profile with subtle natural ridge undulation
            float baseProfile = Mathf.Cos(Mathf.Clamp01(u) * Mathf.PI * 0.5f);
            baseProfile = baseProfile * baseProfile * (1.25f - 0.25f * baseProfile);
            float terraceRipple = 1f + 0.06f * Mathf.Sin(ang * 2f + seed) * (1f - u);
            return Mathf.Max(0f, peakHeight * baseProfile * terraceRipple);
        }

        public static Vector3[] BuildCirclePoints(Vector3 center, float radius, int segments)
        {
            var pts = new Vector3[segments + 1];
            for (int i = 0; i <= segments; i++)
            {
                float a = (i / (float)segments) * Mathf.PI * 2f;
                pts[i] = center + new Vector3(Mathf.Cos(a) * radius, 0f, Mathf.Sin(a) * radius);
            }
            return pts;
        }

        private static Mesh BuildRibbonBoxMesh(Vector3[] path, float width, float thickness, float topOffsetY, bool closed, float uvTileMeters)
        {
            int n = path.Length;
            float halfW = width * 0.5f;

            var verts = new List<Vector3>(n * 6);
            var uvs = new List<Vector2>(n * 6);
            var tris = new List<int>(n * 18);

            // Top surface (2 verts per point) + Left/Right vertical side skirts (4 verts per point for crisp normals)
            float dist = 0f;
            var leftTop = new Vector3[n];
            var rightTop = new Vector3[n];
            var leftBot = new Vector3[n];
            var rightBot = new Vector3[n];
            var vCoords = new float[n];

            for (int i = 0; i < n; i++)
            {
                if (i > 0) dist += Vector3.Distance(path[i - 1], path[i]);
                vCoords[i] = dist / Mathf.Max(0.5f, uvTileMeters);

                Vector3 tan;
                if (closed && (i == 0 || i == n - 1))
                {
                    Vector3 prev = path[n - 2];
                    Vector3 next = path[1];
                    Vector3 d = next - prev;
                    d.y = 0f;
                    tan = d.sqrMagnitude > 0.0001f ? d.normalized : Vector3.forward;
                }
                else
                {
                    tan = ComputeTangentXZ(path, i);
                }

                Vector3 right = new Vector3(tan.z, 0f, -tan.x);
                Vector3 cTop = path[i] + new Vector3(0f, topOffsetY, 0f);
                Vector3 cBot = cTop - new Vector3(0f, thickness, 0f);

                leftTop[i] = cTop - right * halfW;
                rightTop[i] = cTop + right * halfW;
                leftBot[i] = cBot - right * halfW;
                rightBot[i] = cBot + right * halfW;
            }

            // 1. Top ribbon strip
            int topStart = verts.Count;
            for (int i = 0; i < n; i++)
            {
                verts.Add(leftTop[i]);
                verts.Add(rightTop[i]);
                uvs.Add(new Vector2(0f, vCoords[i]));
                uvs.Add(new Vector2(1f, vCoords[i]));
            }
            for (int i = 0; i < n - 1; i++)
            {
                int a = topStart + i * 2;
                int b = a + 1;
                int c = a + 2;
                int d = a + 3;
                tris.Add(a); tris.Add(c); tris.Add(b);
                tris.Add(b); tris.Add(c); tris.Add(d);
            }

            // 2. Right side skirt
            int rightStart = verts.Count;
            for (int i = 0; i < n; i++)
            {
                verts.Add(rightTop[i]);
                verts.Add(rightBot[i]);
                uvs.Add(new Vector2(0f, vCoords[i]));
                uvs.Add(new Vector2(0.25f, vCoords[i]));
            }
            for (int i = 0; i < n - 1; i++)
            {
                int a = rightStart + i * 2;
                tris.Add(a); tris.Add(a + 2); tris.Add(a + 1);
                tris.Add(a + 1); tris.Add(a + 2); tris.Add(a + 3);
            }

            // 3. Left side skirt
            int leftStart = verts.Count;
            for (int i = 0; i < n; i++)
            {
                verts.Add(leftBot[i]);
                verts.Add(leftTop[i]);
                uvs.Add(new Vector2(0.25f, vCoords[i]));
                uvs.Add(new Vector2(0f, vCoords[i]));
            }
            for (int i = 0; i < n - 1; i++)
            {
                int a = leftStart + i * 2;
                tris.Add(a); tris.Add(a + 2); tris.Add(a + 1);
                tris.Add(a + 1); tris.Add(a + 2); tris.Add(a + 3);
            }

            var mesh = new Mesh { name = "RibbonMesh" };
            mesh.SetVertices(verts);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        private static Mesh BuildDashedStripMesh(Vector3[] path, float stripWidth, float dashLength, float gapLength, float yOffset)
        {
            var verts = new List<Vector3>();
            var uvs = new List<Vector2>();
            var tris = new List<int>();

            float halfW = stripWidth * 0.5f;
            float period = dashLength + gapLength;
            float dist = 0f;

            for (int i = 0; i < path.Length - 1; i++)
            {
                Vector3 a = path[i];
                Vector3 b = path[i + 1];
                float segLen = Vector3.Distance(a, b);
                if (segLen < 0.05f) continue;

                Vector3 dir = (b - a) / segLen;
                Vector3 flatDir = new Vector3(dir.x, 0f, dir.z);
                if (flatDir.sqrMagnitude < 0.0001f) continue;
                flatDir.Normalize();
                Vector3 right = new Vector3(flatDir.z, 0f, -flatDir.x);

                float localPos = 0f;
                while (localPos < segLen)
                {
                    float phase = (dist + localPos) % period;
                    if (phase < dashLength)
                    {
                        float remainDash = dashLength - phase;
                        float step = Mathf.Min(remainDash, segLen - localPos);
                        if (step > 0.15f)
                        {
                            Vector3 p0 = a + dir * localPos + Vector3.up * yOffset;
                            Vector3 p1 = a + dir * (localPos + step) + Vector3.up * yOffset;
                            int idx = verts.Count;
                            verts.Add(p0 - right * halfW);
                            verts.Add(p0 + right * halfW);
                            verts.Add(p1 - right * halfW);
                            verts.Add(p1 + right * halfW);
                            uvs.Add(new Vector2(0f, 0f));
                            uvs.Add(new Vector2(1f, 0f));
                            uvs.Add(new Vector2(0f, 1f));
                            uvs.Add(new Vector2(1f, 1f));
                            tris.Add(idx); tris.Add(idx + 2); tris.Add(idx + 1);
                            tris.Add(idx + 1); tris.Add(idx + 2); tris.Add(idx + 3);
                        }
                        localPos += step + 0.001f;
                    }
                    else
                    {
                        float skipGap = period - phase;
                        localPos += skipGap + 0.001f;
                    }
                }

                dist += segLen;
            }

            var mesh = new Mesh { name = "DashedStripMesh" };
            mesh.SetVertices(verts);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        private static Mesh BuildDiscMesh(float radius, float height, float topY, int segments)
        {
            var verts = new List<Vector3>(segments + 2);
            var uvs = new List<Vector2>(segments + 2);
            var tris = new List<int>(segments * 3);

            verts.Add(new Vector3(0f, topY, 0f));
            uvs.Add(new Vector2(0.5f, 0.5f));
            for (int i = 0; i <= segments; i++)
            {
                float a = (i / (float)segments) * Mathf.PI * 2f;
                float cx = Mathf.Cos(a);
                float sz = Mathf.Sin(a);
                verts.Add(new Vector3(cx * radius, topY, sz * radius));
                uvs.Add(new Vector2(0.5f + cx * 0.5f, 0.5f + sz * 0.5f));
            }
            for (int i = 1; i <= segments; i++)
            {
                tris.Add(0);
                tris.Add(i + 1);
                tris.Add(i);
            }

            var mesh = new Mesh { name = "DiscMesh" };
            mesh.SetVertices(verts);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        private static void CreateMeshObject(Transform parent, string name, Mesh mesh, Material mat)
        {
            if (mesh == null || mesh.vertexCount == 0) return;
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var mf = go.AddComponent<MeshFilter>();
            mf.sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            if (mat != null) mr.sharedMaterial = mat;
        }

        private static void CreateSimpleBox(Transform parent, string name, Vector3 pos, Vector3 scale, Quaternion rot, Material mat)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localRotation = rot;
            go.transform.localScale = scale;
            if (go.TryGetComponent<Collider>(out var col))
            {
                if (Application.isPlaying) Object.Destroy(col);
                else Object.DestroyImmediate(col);
            }
            if (go.TryGetComponent<Renderer>(out var r) && mat != null)
            {
                r.sharedMaterial = mat;
            }
        }

        // ==================== v6 ORGANIK OSB BUILDERS (2+2 HIGHWAY, BRIDGE INTERCHANGES, POLYGON SLABS, PARK) ====================

        /// <summary>
        /// Builds only left & right raised concrete bridge parapets along an elevated bridge span
        /// (avoids duplicating the road asphalt ribbon so there is zero Z-fighting on canal arches!).
        /// </summary>
        public static Transform BuildBridgeParapets(
            Transform parent,
            string name,
            Vector3[] span,
            float roadWidth,
            Material concreteMat)
        {
            if (span == null || span.Length < 2) return null;
            var root = new GameObject(name).transform;
            root.SetParent(parent, false);

            float side = roadWidth * 0.5f + 0.34f;
            var rightRail = OffsetPathLateral(span, side, closed: false);
            var leftRail = OffsetPathLateral(span, -side, closed: false);
            CreateMeshObject(root, "ParapetR", BuildRibbonBoxMesh(rightRail, 0.54f, 0.95f, 0.72f, false, 6f), concreteMat);
            CreateMeshObject(root, "ParapetL", BuildRibbonBoxMesh(leftRail, 0.54f, 0.95f, 0.72f, false, 6f), concreteMat);
            return root;
        }

        /// <summary>
        /// Builds a true 2+2 divided 4-lane outer ring highway:
        /// 17.4m asphalt bed, raised concrete + green median barrier, outer concrete shoulders/curbs,
        /// 2 dashed white lane dividers (+4.9m / -4.9m), outer white edge stripes, and piers over arched canal spans.
        /// </summary>
        public static Transform BuildDividedFourLaneHighway(
            Transform parent,
            string name,
            Vector3[] centerline,
            Material asphaltMat,
            Material concreteMat,
            Material roadWhiteMat,
            Material medianGreenMat,
            Material pierMat,
            bool closed = true)
        {
            if (centerline == null || centerline.Length < 3) return null;

            var root = new GameObject(name).transform;
            root.SetParent(parent, false);

            const float totalWidth = 17.4f;
            CreateMeshObject(root, "HighwayAsphalt", BuildRibbonBoxMesh(centerline, totalWidth, 0.36f, 0.0f, closed, 10f), asphaltMat);

            // Outer concrete shoulders/curbs
            var rightOuter = OffsetPathLateral(centerline, totalWidth * 0.5f + 0.55f, closed: closed);
            var leftOuter = OffsetPathLateral(centerline, -(totalWidth * 0.5f + 0.55f), closed: closed);
            CreateMeshObject(root, "OuterCurbRight", BuildRibbonBoxMesh(rightOuter, 1.15f, 0.42f, 0.08f, closed, 8f), concreteMat);
            CreateMeshObject(root, "OuterCurbLeft", BuildRibbonBoxMesh(leftOuter, 1.15f, 0.42f, 0.08f, closed, 8f), concreteMat);

            // Central concrete median barrier + green planter strip down the center
            CreateMeshObject(root, "CentralMedianConcrete", BuildRibbonBoxMesh(centerline, 1.95f, 0.48f, 0.40f, closed, 6f), concreteMat);
            CreateMeshObject(root, "CentralMedianGreen", BuildRibbonBoxMesh(centerline, 1.05f, 0.14f, 0.46f, closed, 8f), medianGreenMat);

            // Crisp dashed lane dividers for BOTH 2-lane carriageways (+4.9m & -4.9m)
            var innerDash = OffsetPathLateral(centerline, +4.9f, closed: closed);
            var outerDash = OffsetPathLateral(centerline, -4.9f, closed: closed);
            CreateMeshObject(root, "LaneDashInner", BuildDashedStripMesh(innerDash, 0.24f, 3.2f, 4.0f, 0.032f), roadWhiteMat);
            CreateMeshObject(root, "LaneDashOuter", BuildDashedStripMesh(outerDash, 0.24f, 3.2f, 4.0f, 0.032f), roadWhiteMat);

            // Solid outer edge lines (+8.05m & -8.05m)
            var edgeR = OffsetPathLateral(centerline, +8.05f, closed: closed);
            var edgeL = OffsetPathLateral(centerline, -8.05f, closed: closed);
            CreateMeshObject(root, "EdgeLineR", BuildRibbonBoxMesh(edgeR, 0.22f, 0.02f, 0.026f, closed, 12f), roadWhiteMat);
            CreateMeshObject(root, "EdgeLineL", BuildRibbonBoxMesh(edgeL, 0.22f, 0.02f, 0.026f, closed, 12f), roadWhiteMat);

            // Support piers ONLY on elevated canal-crossing bridge arches (avoiding canal water center)
            float accum = 0f;
            for (int i = 1; i < centerline.Length; i++)
            {
                accum += Vector3.Distance(centerline[i - 1], centerline[i]);
                if (accum < 14f) continue;
                Vector3 p = centerline[i];
                if (p.y < 1.15f) continue;
                accum = 0f;

                Vector3 tan = ComputeTangentXZ(centerline, i);
                Vector3 right = new Vector3(tan.z, 0f, -tan.x);
                Quaternion rot = Quaternion.LookRotation(tan, Vector3.up);
                float topY = p.y - 0.36f;
                float h = Mathf.Max(0.5f, topY + 0.35f);
                float cy = topY - h * 0.5f;
                CreateSimpleBox(root, $"HwPierL_{i}", new Vector3(p.x - right.x * 5.8f, cy, p.z - right.z * 5.8f), new Vector3(1.2f, h, 1.4f), rot, pierMat ?? concreteMat);
                CreateSimpleBox(root, $"HwPierC_{i}", new Vector3(p.x, cy, p.z), new Vector3(1.2f, h, 1.4f), rot, pierMat ?? concreteMat);
                CreateSimpleBox(root, $"HwPierR_{i}", new Vector3(p.x + right.x * 5.8f, cy, p.z + right.z * 5.8f), new Vector3(1.2f, h, 1.4f), rot, pierMat ?? concreteMat);
            }

            return root;
        }

        /// <summary>
        /// Builds a clean 4-quadrant grade-separated diamond bridge interchange (KK1-KK4):
        /// - Elevated 3D overpass bridge deck rising smoothly over the 2+2 highway (Y = 0 -> +6.2m -> 0)
        /// - Twin structural bridge abutments & flank piers positioned strictly OUTSIDE the 2+2 highway lanes
        /// - 4 independent curved non-overlapping quadrant slip ramps connecting highway shoulders to inner/outer roundabouts
        /// - Inner & outer bridgehead roundabouts with green center islands.
        /// </summary>
        public static Transform BuildDiamondBridgeInterchange(
            Transform parent,
            string name,
            Vector3 center,
            Vector3 tangentXZ,
            Vector3 inwardNormalXZ,
            Vector3 innerNode,
            Vector3 outerNode,
            Vector3[] bridgeDeck3D,
            Vector3[][] quadrantRamps,
            Material asphaltMat,
            Material concreteMat,
            Material roadWhiteMat,
            Material grassMat,
            Material pierMat)
        {
            var root = new GameObject(name).transform;
            root.SetParent(parent, false);

            // 1. Four clean non-overlapping curved quadrant slip ramps (curbs trimmed cleanly outside roundabouts & highway merge!)
            var rampExclusions = new List<Vector3>
            {
                new Vector3(innerNode.x, 8.2f, innerNode.z),
                new Vector3(outerNode.x, 7.2f, outerNode.z)
            };

            for (int r = 0; r < quadrantRamps.Length; r++)
            {
                var rampPts = quadrantRamps[r];
                if (rampPts == null || rampPts.Length < 2) continue;
                CreateMeshObject(root, $"RampAsphalt_{r}", BuildRibbonBoxMesh(rampPts, 4.8f, 0.09f, 0.004f, false, 7f), asphaltMat);
                // Trim first/last 2 samples off ramp curbs so curbs merge smoothly without poking into highway lanes or roundabouts
                var trimmed = TrimEndpoints(rampPts, trimStart: 2, trimEnd: 2);
                var rRight = OffsetPathLateral(trimmed, 2.75f);
                var rLeft = OffsetPathLateral(trimmed, -2.75f);
                BuildTrimmedRibbons(root, $"RampCurbR_{r}", rRight, 0.55f, 0.12f, 0.035f, false, 6f, concreteMat, rampExclusions);
                BuildTrimmedRibbons(root, $"RampCurbL_{r}", rLeft, 0.55f, 0.12f, 0.035f, false, 6f, concreteMat, rampExclusions);
                CreateMeshObject(root, $"RampDash_{r}", BuildDashedStripMesh(trimmed, 0.18f, 2.2f, 2.8f, 0.025f), roadWhiteMat);
            }

            // 2. Inner & Outer bridgehead roundabouts
            BuildRoundabout(root, "InnerBridgeRoundabout", innerNode, innerRadius: 3.0f, outerRadius: 7.4f, asphaltMat, concreteMat, roadWhiteMat, grassMat);
            BuildRoundabout(root, "OuterBridgeRoundabout", outerNode, innerRadius: 2.5f, outerRadius: 6.4f, asphaltMat, concreteMat, roadWhiteMat, grassMat);

            // 3. Elevated 3D Overpass Bridge Deck arching cleanly over the 2+2 Ring Highway
            // Deck starts/stops right at the outer rims of outerNode & innerNode so parapets NEVER enter the roundabouts!
            const float bridgeW = 8.4f;
            const float deckThick = 0.62f;
            CreateMeshObject(root, "BridgeDeckAsphalt", BuildRibbonBoxMesh(bridgeDeck3D, bridgeW, deckThick, 0.0f, false, 8f), asphaltMat);
            var parapetSpan = TrimEndpoints(bridgeDeck3D, trimStart: 1, trimEnd: 1);
            var bRight = OffsetPathLateral(parapetSpan, bridgeW * 0.5f + 0.34f);
            var bLeft = OffsetPathLateral(parapetSpan, -(bridgeW * 0.5f + 0.34f));
            CreateMeshObject(root, "BridgeParapetR", BuildRibbonBoxMesh(bRight, 0.56f, 0.95f, 0.66f, false, 6f), concreteMat);
            CreateMeshObject(root, "BridgeParapetL", BuildRibbonBoxMesh(bLeft, 0.56f, 0.95f, 0.66f, false, 6f), concreteMat);
            CreateMeshObject(root, "BridgeCenterDash", BuildDashedStripMesh(parapetSpan, 0.24f, 2.6f, 3.2f, 0.036f), roadWhiteMat);

            // 4. Bridge Piers positioned strictly at the highway shoulders (±11.4m from centerline) AND center median (0m) so ZERO lanes are blocked!
            Quaternion bridgeRot = Quaternion.LookRotation(inwardNormalXZ, Vector3.up);
            float[] pierDists = { -11.6f, 0f, 11.6f };
            for (int p = 0; p < pierDists.Length; p++)
            {
                float d = pierDists[p];
                Vector3 basePos = center + inwardNormalXZ * d;
                float deckY = SamplePathHeightNearestXZ(bridgeDeck3D, basePos);
                if (deckY < 1.3f) continue;

                float topY = deckY - deckThick;
                float pierH = Mathf.Max(0.8f, topY + 0.3f);
                float cy = topY - pierH * 0.5f;

                if (Mathf.Abs(d) < 1f)
                {
                    // Slim center pier sitting neatly inside the 2+2 central median strip!
                    CreateSimpleBox(root, "BridgeMedianPierA", new Vector3(basePos.x - tangentXZ.x * 2.5f, cy, basePos.z - tangentXZ.z * 2.5f), new Vector3(1.1f, pierH, 1.1f), bridgeRot, pierMat ?? concreteMat);
                    CreateSimpleBox(root, "BridgeMedianPierB", new Vector3(basePos.x + tangentXZ.x * 2.5f, cy, basePos.z + tangentXZ.z * 2.5f), new Vector3(1.1f, pierH, 1.1f), bridgeRot, pierMat ?? concreteMat);
                    CreateSimpleBox(root, "BridgeMedianCap", new Vector3(basePos.x, topY - 0.30f, basePos.z), new Vector3(bridgeW * 0.92f, 0.60f, 1.45f), bridgeRot, concreteMat);
                }
                else
                {
                    // Flank twin piers outside the 2+2 outer shoulders
                    CreateSimpleBox(root, $"BridgeFlankPierL_{p}", new Vector3(basePos.x - tangentXZ.x * 2.8f, cy, basePos.z - tangentXZ.z * 2.8f), new Vector3(1.15f, pierH, 1.35f), bridgeRot, pierMat ?? concreteMat);
                    CreateSimpleBox(root, $"BridgeFlankPierR_{p}", new Vector3(basePos.x + tangentXZ.x * 2.8f, cy, basePos.z + tangentXZ.z * 2.8f), new Vector3(1.15f, pierH, 1.35f), bridgeRot, pierMat ?? concreteMat);
                    CreateSimpleBox(root, $"BridgeFlankCap_{p}", new Vector3(basePos.x, topY - 0.30f, basePos.z), new Vector3(bridgeW * 0.94f, 0.60f, 1.55f), bridgeRot, concreteMat);
                }
            }

            return root;
        }

        private static Vector3[] TrimEndpoints(Vector3[] pts, int trimStart, int trimEnd)
        {
            if (pts == null || pts.Length <= trimStart + trimEnd + 1) return pts;
            int len = pts.Length - trimStart - trimEnd;
            var result = new Vector3[len];
            System.Array.Copy(pts, trimStart, result, 0, len);
            return result;
        }

        private static float SamplePathHeightNearestXZ(Vector3[] path, Vector3 worldPos)
        {
            float bestD2 = float.MaxValue;
            float bestY = 0f;
            for (int i = 0; i < path.Length; i++)
            {
                float dx = path[i].x - worldPos.x;
                float dz = path[i].z - worldPos.z;
                float d2 = dx * dx + dz * dz;
                if (d2 < bestD2) { bestD2 = d2; bestY = path[i].y; }
            }
            return bestY;
        }

        /// <summary>
        /// Builds a true 3D triangulated polygon slab (supports convex and non-convex organic road-conforming blocks!)
        /// with flat planar world UVs, vertical side skirts, and an optional subtle concrete curb perimeter (NO yellow borders).
        /// </summary>
        public static Transform BuildOrganicPolygonSlab(
            Transform parent,
            string name,
            Vector2[] polyXZ,
            float topY,
            float thickness,
            Material surfaceMat,
            Material curbMat = null,
            float curbWidth = 0.45f,
            float uvScale = 0.12f)
        {
            if (polyXZ == null || polyXZ.Length < 3) return null;

            var root = new GameObject(name).transform;
            root.SetParent(parent, false);

            // Ensure counter-clockwise winding in XZ so top triangles face +Y up!
            var pts = new List<Vector2>(polyXZ);
            if (ComputeSignedAreaXZ(pts) < 0f) pts.Reverse();

            var triIndices = TriangulateEarClipping(pts);
            int n = pts.Count;
            var verts = new List<Vector3>(n * 5);
            var uvs = new List<Vector2>(n * 5);
            var tris = new List<int>(triIndices.Count + n * 6);

            // Top face vertices
            for (int i = 0; i < n; i++)
            {
                verts.Add(new Vector3(pts[i].x, topY, pts[i].y));
                uvs.Add(new Vector2(pts[i].x * uvScale, pts[i].y * uvScale));
            }
            // In Unity left-handed (+X right, +Y up, +Z forward), CCW in XZ gives clockwise when viewed from +Y,
            // so swap b/c to make normals point strictly UP (+Y)!
            for (int i = 0; i < triIndices.Count; i += 3)
            {
                tris.Add(triIndices[i]);
                tris.Add(triIndices[i + 2]);
                tris.Add(triIndices[i + 1]);
            }

            // Crisp side skirts
            float botY = topY - thickness;
            for (int i = 0; i < n; i++)
            {
                Vector2 a = pts[i];
                Vector2 b = pts[(i + 1) % n];
                int idx = verts.Count;
                verts.Add(new Vector3(a.x, topY, a.y));
                verts.Add(new Vector3(b.x, topY, b.y));
                verts.Add(new Vector3(a.x, botY, a.y));
                verts.Add(new Vector3(b.x, botY, b.y));
                float segLen = Vector2.Distance(a, b) * uvScale;
                uvs.Add(new Vector2(0f, 1f));
                uvs.Add(new Vector2(segLen, 1f));
                uvs.Add(new Vector2(0f, 0f));
                uvs.Add(new Vector2(segLen, 0f));
                tris.Add(idx); tris.Add(idx + 1); tris.Add(idx + 3);
                tris.Add(idx); tris.Add(idx + 3); tris.Add(idx + 2);
            }

            var mesh = new Mesh { name = $"{name}_PolyMesh" };
            mesh.SetVertices(verts);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();

            CreateMeshObject(root, "PolygonSlab", mesh, surfaceMat);

            if (curbMat != null && curbWidth > 0.05f)
            {
                var rim = new Vector3[n + 1];
                for (int i = 0; i < n; i++) rim[i] = new Vector3(pts[i].x, topY, pts[i].y);
                rim[n] = rim[0];
                CreateMeshObject(root, "PerimeterCurb", BuildRibbonBoxMesh(rim, curbWidth, thickness + 0.04f, 0.02f, closed: true, uvTileMeters: 6f), curbMat);
            }

            return root;
        }

        /// <summary>
        /// Builds a circular cul-de-sac turnaround cap with asphalt ring, concrete outer curb, and green center island.
        /// </summary>
        public static Transform BuildCulDeSacCap(
            Transform parent,
            string name,
            Vector3 center,
            float outerRadius,
            float islandRadius,
            Material asphaltMat,
            Material concreteMat,
            Material grassMat)
        {
            var root = new GameObject(name).transform;
            root.SetParent(parent, false);
            root.localPosition = center;

            const int segs = 24;
            CreateMeshObject(root, "CulDeSacAsphalt", BuildDiscMesh(outerRadius, 0.09f, -0.002f, segs), asphaltMat);
            var outerRing = BuildCirclePoints(Vector3.zero, outerRadius + 0.30f, segs);
            CreateMeshObject(root, "CulDeSacCurb", BuildRibbonBoxMesh(outerRing, 0.62f, 0.12f, 0.032f, closed: true, uvTileMeters: 6f), concreteMat);
            if (islandRadius > 0.5f)
            {
                CreateMeshObject(root, "CulDeSacIsland", BuildDiscMesh(islandRadius, 0.14f, 0.055f, segs), grassMat);
            }
            return root;
        }

        /// <summary>
        /// Builds an elliptical landscaped pond with a raised stone embankment rim and reflective water disc (for PK1 Park).
        /// </summary>
        public static Transform BuildParkPond(
            Transform parent,
            string name,
            Vector3 center,
            float radiusX,
            float radiusZ,
            float yawDeg,
            Material waterMat,
            Material stoneMat)
        {
            var root = new GameObject(name).transform;
            root.SetParent(parent, false);
            root.localPosition = center;
            root.localRotation = Quaternion.Euler(0f, yawDeg, 0f);

            const int segs = 28;
            var rimPts = new Vector3[segs + 1];
            var waterVerts = new List<Vector3>(segs + 2) { new Vector3(0f, 0.025f, 0f) };
            var waterUvs = new List<Vector2>(segs + 2) { new Vector2(0.5f, 0.5f) };
            var waterTris = new List<int>(segs * 3);

            for (int i = 0; i <= segs; i++)
            {
                float a = (i / (float)segs) * Mathf.PI * 2f;
                float c = Mathf.Cos(a);
                float s = Mathf.Sin(a);
                rimPts[i] = new Vector3(c * (radiusX + 0.65f), 0f, s * (radiusZ + 0.65f));
                waterVerts.Add(new Vector3(c * radiusX, 0.025f, s * radiusZ));
                waterUvs.Add(new Vector2(0.5f + c * 0.5f, 0.5f + s * 0.5f));
            }
            for (int i = 1; i <= segs; i++)
            {
                waterTris.Add(0);
                waterTris.Add(i + 1);
                waterTris.Add(i);
            }

            var wMesh = new Mesh { name = $"{name}_Water" };
            wMesh.SetVertices(waterVerts);
            wMesh.SetUVs(0, waterUvs);
            wMesh.SetTriangles(waterTris, 0);
            wMesh.RecalculateNormals();
            wMesh.RecalculateBounds();

            CreateMeshObject(root, "PondWater", wMesh, waterMat);
            CreateMeshObject(root, "PondStoneRim", BuildRibbonBoxMesh(rimPts, 1.4f, 0.24f, 0.10f, closed: true, uvTileMeters: 5f), stoneMat);
            return root;
        }

        private static float ComputeSignedAreaXZ(List<Vector2> poly)
        {
            float sum = 0f;
            for (int i = 0; i < poly.Count; i++)
            {
                Vector2 a = poly[i];
                Vector2 b = poly[(i + 1) % poly.Count];
                sum += (a.x * b.y - b.x * a.y);
            }
            return sum * 0.5f;
        }

        private static List<int> TriangulateEarClipping(List<Vector2> poly)
        {
            var tris = new List<int>();
            int n = poly.Count;
            if (n < 3) return tris;

            var idx = new List<int>(n);
            for (int i = 0; i < n; i++) idx.Add(i);

            int guard = 0;
            while (idx.Count > 3 && guard++ < n * n + 20)
            {
                bool clipped = false;
                for (int i = 0; i < idx.Count; i++)
                {
                    int prev = idx[(i - 1 + idx.Count) % idx.Count];
                    int curr = idx[i];
                    int next = idx[(i + 1) % idx.Count];

                    Vector2 a = poly[prev], b = poly[curr], c = poly[next];
                    float cross = (b.x - a.x) * (c.y - a.y) - (b.y - a.y) * (c.x - a.x);
                    if (cross <= 1e-5f) continue;

                    bool anyInside = false;
                    for (int j = 0; j < idx.Count; j++)
                    {
                        int test = idx[j];
                        if (test == prev || test == curr || test == next) continue;
                        if (PointInTriangle2D(poly[test], a, b, c))
                        {
                            anyInside = true;
                            break;
                        }
                    }

                    if (!anyInside)
                    {
                        tris.Add(prev);
                        tris.Add(curr);
                        tris.Add(next);
                        idx.RemoveAt(i);
                        clipped = true;
                        break;
                    }
                }

                if (!clipped) break;
            }

            if (idx.Count == 3)
            {
                tris.Add(idx[0]);
                tris.Add(idx[1]);
                tris.Add(idx[2]);
            }

            return tris;
        }

        private static bool PointInTriangle2D(Vector2 p, Vector2 a, Vector2 b, Vector2 c)
        {
            float d1 = (p.x - b.x) * (a.y - b.y) - (a.x - b.x) * (p.y - b.y);
            float d2 = (p.x - c.x) * (b.y - c.y) - (b.x - c.x) * (p.y - c.y);
            float d3 = (p.x - a.x) * (c.y - a.y) - (c.x - a.x) * (p.y - a.y);
            bool hasNeg = (d1 < 0f) || (d2 < 0f) || (d3 < 0f);
            bool hasPos = (d1 > 0f) || (d2 > 0f) || (d3 > 0f);
            return !(hasNeg && hasPos);
        }
    }
}
