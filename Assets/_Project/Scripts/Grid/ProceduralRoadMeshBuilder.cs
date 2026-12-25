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
            bool closed = false)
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

            // 2. Left & right concrete curbs (or bridge parapets)
            float curbW = isElevatedViaduct ? 0.52f : 0.65f;
            float curbH = isElevatedViaduct ? 0.92f : 0.11f;
            float curbTopOffset = isElevatedViaduct ? 0.65f : 0.032f;
            float halfSide = roadWidth * 0.5f + curbW * 0.45f;

            var rightEdge = OffsetPathLateral(path, halfSide, closed: closed);
            var leftEdge = OffsetPathLateral(path, -halfSide, closed: closed);
            CreateMeshObject(root, "CurbRight", BuildRibbonBoxMesh(rightEdge, curbW, curbH, curbTopOffset, closed: closed, uvTileMeters: 6f), concreteMat);
            CreateMeshObject(root, "CurbLeft", BuildRibbonBoxMesh(leftEdge, curbW, curbH, curbTopOffset, closed: closed, uvTileMeters: 6f), concreteMat);

            // 3. Curved dashed center markings combined into ONE single lightweight mesh!
            CreateMeshObject(
                root,
                "DashedCenterline",
                BuildDashedStripMesh(path, stripWidth: 0.24f, dashLength: 2.6f, gapLength: 3.2f, yOffset: deckTopOffset + 0.032f),
                roadWhiteMat);

            // 4. Concrete bridge piers under elevated sections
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
                    if (p.y < 1.1f) continue;
                    if (shouldSkipPierAt != null && shouldSkipPierAt(p)) continue;

                    Vector3 tan = ComputeTangentXZ(path, i);
                    Vector3 right = new Vector3(tan.z, 0f, -tan.x);
                    Quaternion yawRot = Quaternion.LookRotation(tan, Vector3.up);

                    // Twin sturdy T-pier columns + horizontal concrete cap beam cleanly UNDERNEATH the deck!
                    float pierTopY = p.y - deckThickness - 0.05f;
                    float pierHeight = Mathf.Max(0.4f, pierTopY + 0.35f);
                    float pierCenterY = pierTopY - pierHeight * 0.5f;
                    float colOffset = roadWidth * 0.30f;

                    Vector3 leftColPos = new Vector3(p.x - right.x * colOffset, pierCenterY, p.z - right.z * colOffset);
                    Vector3 rightColPos = new Vector3(p.x + right.x * colOffset, pierCenterY, p.z + right.z * colOffset);
                    Vector3 capPos = new Vector3(p.x, pierTopY - 0.28f, p.z);

                    CreateSimpleBox(root, $"PierL_{i}", leftColPos, new Vector3(1.05f, pierHeight, 1.25f), yawRot, pierMat ?? concreteMat);
                    CreateSimpleBox(root, $"PierR_{i}", rightColPos, new Vector3(1.05f, pierHeight, 1.25f), yawRot, pierMat ?? concreteMat);
                    CreateSimpleBox(root, $"PierCap_{i}", capPos, new Vector3(roadWidth * 0.88f, 0.58f, 1.50f), yawRot, concreteMat);
                }
            }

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
            var outerCurbRing = BuildCirclePoints(Vector3.zero, outerRadius + 0.30f, segs);

            CreateMeshObject(root, "RingAsphalt", BuildRibbonBoxMesh(midRing, ringWidth + 0.3f, 0.09f, -0.004f, closed: true, uvTileMeters: 8f), asphaltMat);
            CreateMeshObject(root, "InnerCurb", BuildRibbonBoxMesh(innerCurbRing, 0.55f, 0.14f, 0.05f, closed: true, uvTileMeters: 6f), concreteMat);

            // 4 curved corner fillet curbs ONLY in the 4 diagonal quadrants (leaving N/S/E/W road entries completely open!)
            float[] arcStarts = { 31f, 121f, 211f, 301f };
            for (int q = 0; q < 4; q++)
            {
                var arcPts = BuildArcPoints(Vector3.zero, outerRadius + 0.30f, arcStarts[q], arcStarts[q] + 28f, 6);
                CreateMeshObject(root, $"OuterCurbArc_{q}", BuildRibbonBoxMesh(arcPts, 0.65f, 0.11f, 0.032f, closed: false, uvTileMeters: 6f), concreteMat);
            }

            CreateMeshObject(root, "LaneDashes", BuildDashedStripMesh(midRing, 0.20f, 1.6f, 1.9f, 0.012f), roadWhiteMat);

            // Lush green center island disc
            CreateMeshObject(root, "CenterIsland", BuildDiscMesh(innerRadius - 0.35f, 0.16f, 0.06f, segs), grassMat);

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
    }
}
