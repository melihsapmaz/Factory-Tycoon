using System.Collections.Generic;
using FactoryTycoon.Core;
using FactoryTycoon.Simulation;
using UnityEngine;

namespace FactoryTycoon.Grid
{
    /// <summary>
    /// Pure visual life simulation per Docs/ArtStyle.md Section 4 & Docs/Architecture.md Section 3.1:
    /// - Event-driven 3D Supply & Shipping Trucks that pull up to the factory when buying parts or delivering contracts.
    /// - Ambient OSB highway traffic cruising the surrounding asphalt boulevards.
    /// - Hard-hat & high-vis low-poly workers patrolling between placed buildings (and gathering with picket signs during strikes!).
    /// - Stylized low-poly rising chimney smoke puffs while production is actively running.
    /// Decoupled from deterministic economic ticks so 1x..8x speed never breaks physics or economy.
    /// </summary>
    public sealed class IndustrialLifeController : MonoBehaviour
    {
        private sealed class ActiveTruck
        {
            public Transform Root;
            public Vector3[] Waypoints;
            public int WaypointIndex;
            public float PauseTimer;
            public float Speed;
            public bool IsLoopingAmbient;
            public bool PauseAtMiddle;
            public int PauseWaypointIndex = 2;
            public bool HasPaused;
        }

        private sealed class WorkerNpc
        {
            public Transform Root;
            public GameObject PicketSign;
            public Vector3 TargetPos;
            public float WalkSpeed;
            public float WaitTimer;
            public float BobPhase;
        }

        private sealed class SmokePuff
        {
            public Transform Transform;
            public Vector3 Velocity;
            public float Age;
            public float Lifetime;
        }

        [Header("Scene References")]
        [SerializeField] private FactorySessionController _session;
        [SerializeField] private GridSystemView _gridSystemView;
        [SerializeField] private TimeController _timeController;

        [Header("Shared URP Palette Materials")]
        [SerializeField] private Material _anthraciteMaterial;
        [SerializeField] private Material _steelBlueMaterial;
        [SerializeField] private Material _accentOrangeMaterial;
        [SerializeField] private Material _safetyYellowMaterial;
        [SerializeField] private Material _roadWhiteMaterial;
        [SerializeField] private Material _glassMaterial;
        [SerializeField] private Material _alertRedMaterial;
        [SerializeField] private Material _concreteMaterial;

        [Header("Visual Life Limits (Performance Budget)")]
        [SerializeField, Range(4, 16)] private int _maxVisibleWorkers = 10;
        [SerializeField, Range(1, 48)] private int _ambientTrafficCount = 36;

        [Header("Real 3D Vehicle Prefabs (Kenney Car Kit — Optional Fallback)")]
        [SerializeField] private GameObject _supplyTruckPrefab;
        [SerializeField] private GameObject _shippingTruckPrefab;
        [SerializeField] private GameObject[] _ambientVehiclePrefabs;
        [SerializeField] private float _vehicleYawOffset = 0f;

        private int _ambientVehicleIndex;

        private Transform _lifeRoot;
        private readonly List<ActiveTruck> _trucks = new List<ActiveTruck>();
        private readonly List<WorkerNpc> _workers = new List<WorkerNpc>();
        private readonly List<SmokePuff> _smokePuffs = new List<SmokePuff>();
        private readonly List<Vector3> _patrolPoints = new List<Vector3>();

        private float _smokeSpawnTimer;
        private int _lastSyncedWorkerCount = -1;
        private bool _lastStrikeVisualState;

        public void ConfigureMaterials(
            Material anthracite,
            Material steelBlue,
            Material accentOrange,
            Material safetyYellow,
            Material roadWhite,
            Material glass,
            Material alertRed,
            Material concrete)
        {
            _anthraciteMaterial = anthracite;
            _steelBlueMaterial = steelBlue;
            _accentOrangeMaterial = accentOrange;
            _safetyYellowMaterial = safetyYellow;
            _roadWhiteMaterial = roadWhite;
            _glassMaterial = glass;
            _alertRedMaterial = alertRed;
            _concreteMaterial = concrete;
        }

        public void ConfigureVehiclePrefabs(GameObject supplyTruck, GameObject shippingTruck, GameObject[] ambientVehicles, float yawOffset = 0f)
        {
            _supplyTruckPrefab = supplyTruck;
            _shippingTruckPrefab = shippingTruck;
            _ambientVehiclePrefabs = ambientVehicles;
            _vehicleYawOffset = yawOffset;
        }

        private void Awake()
        {
            if (!_session) _session = FindAnyObjectByType<FactorySessionController>();
            if (!_gridSystemView) _gridSystemView = FindAnyObjectByType<GridSystemView>();
            if (!_timeController) _timeController = FindAnyObjectByType<TimeController>();

            _lifeRoot = new GameObject("IndustrialLifeActors").transform;
            _lifeRoot.SetParent(transform, false);
        }

        private void OnEnable()
        {
            if (_session != null)
            {
                _session.OnSupplyTruckDispatched += HandleSupplyTruckDispatched;
                _session.OnShippingTruckDispatched += HandleShippingTruckDispatched;
                _session.OnSessionStateChanged += HandleSessionStateChanged;
            }
        }

        private void OnDisable()
        {
            if (_session != null)
            {
                _session.OnSupplyTruckDispatched -= HandleSupplyTruckDispatched;
                _session.OnShippingTruckDispatched -= HandleShippingTruckDispatched;
                _session.OnSessionStateChanged -= HandleSessionStateChanged;
            }
        }

        private void Start()
        {
            // Runs strictly after IndustrialEnvironmentBuilder.Awake() so ClosedRingHighwayLanes are ready!
            SpawnAmbientHighwayTraffic();
            RebuildPatrolPoints();
            SyncWorkerPopulation();
        }

        private void Update()
        {
            float visualSpeedScale = GetVisualSpeedScale();
            if (visualSpeedScale <= 0f)
            {
                return;
            }

            float dt = Time.deltaTime * visualSpeedScale;
            UpdateTrucks(dt);
            UpdateWorkers(dt);
            UpdateChimneySmoke(dt);
        }

        private float GetVisualSpeedScale()
        {
            if (_timeController == null) return 1f;
            var speed = _timeController.Clock.Speed;
            return speed switch
            {
                GameSpeed.Paused => 0f,
                GameSpeed.Normal1x => 1.0f,
                GameSpeed.Fast2x => 1.45f,
                GameSpeed.Fast3x => 1.85f,
                GameSpeed.Fast4x => 2.2f,
                GameSpeed.Fast6x => 2.7f,
                GameSpeed.Fast8x => 3.2f,
                _ => 1.0f
            };
        }

        // ==================== EVENT-DRIVEN SUPPLY & SHIPPING TRUCKS ====================

        public void SpawnSupplyTruck()
        {
            // Right-hand traffic: Westbound on NORTH lane (z = -4.45) from East (+164.5) -> Canal Bridge -> East Roundabout (CCW)
            // -> pulls RIGHT onto north warehouse shoulder (z = -3.45) -> West Roundabout (CCW) -> exits West (-108)!
            Vector3 dockTarget = FindBuildingCurbPosition("raw_warehouse", defaultPos: new Vector3(5.5f, 0f, -3.45f));
            float dockX = Mathf.Clamp(dockTarget.x, 3.5f, 52f);

            var pts = new List<Vector3> { new Vector3(164.5f, 0.02f, -4.45f) };
            AppendCanalBridgePoints(pts, laneZ: -4.45f, eastbound: false);
            AppendStraightRoundaboutArc(pts, new Vector2(96.5f, -6f), eastbound: false);
            pts.Add(new Vector3(dockX + 5.5f, 0.02f, -4.45f));
            int dockIdx = pts.Count;
            pts.Add(new Vector3(dockX, 0.02f, -3.45f));
            pts.Add(new Vector3(dockX - 5.5f, 0.02f, -4.45f));
            AppendStraightRoundaboutArc(pts, new Vector2(-40f, -6f), eastbound: false);
            pts.Add(new Vector3(-108f, 0.02f, -4.45f));

            var root = BuildTruckOrPrefab("SupplyTruck", _supplyTruckPrefab, targetLength: 4.3f, _steelBlueMaterial, _accentOrangeMaterial, _roadWhiteMaterial);
            root.position = pts[0];
            root.rotation = Quaternion.LookRotation(Vector3.left, Vector3.up);
            _trucks.Add(new ActiveTruck
            {
                Root = root,
                Waypoints = pts.ToArray(),
                WaypointIndex = 1,
                Speed = 12.0f,
                IsLoopingAmbient = false,
                PauseAtMiddle = true,
                PauseWaypointIndex = dockIdx
            });
        }

        public void SpawnShippingTruck()
        {
            // Right-hand traffic: Eastbound on SOUTH lane (z = -7.55) from West (-108) -> West Roundabout (CCW)
            // -> pulls RIGHT onto south shoulder (z = -8.45) -> East Roundabout (CCW) -> Canal Bridge -> exits East (+164.5)!
            Vector3 dockTarget = FindBuildingCurbPosition("shipping_warehouse", defaultPos: new Vector3(11.5f, 0f, -8.45f));
            float dockX = Mathf.Clamp(dockTarget.x, 4.5f, 52f);

            var pts = new List<Vector3> { new Vector3(-108f, 0.02f, -7.55f) };
            AppendStraightRoundaboutArc(pts, new Vector2(-40f, -6f), eastbound: true);
            pts.Add(new Vector3(dockX - 5.5f, 0.02f, -7.55f));
            int dockIdx = pts.Count;
            pts.Add(new Vector3(dockX, 0.02f, -8.45f));
            pts.Add(new Vector3(dockX + 5.5f, 0.02f, -7.55f));
            AppendStraightRoundaboutArc(pts, new Vector2(96.5f, -6f), eastbound: true);
            AppendCanalBridgePoints(pts, laneZ: -7.55f, eastbound: true);
            pts.Add(new Vector3(164.5f, 0.02f, -7.55f));

            var root = BuildTruckOrPrefab("ShippingTruck", _shippingTruckPrefab, targetLength: 4.5f, _safetyYellowMaterial, _roadWhiteMaterial, _accentOrangeMaterial);
            root.position = pts[0];
            root.rotation = Quaternion.LookRotation(Vector3.right, Vector3.up);
            _trucks.Add(new ActiveTruck
            {
                Root = root,
                Waypoints = pts.ToArray(),
                WaypointIndex = 1,
                Speed = 12.5f,
                IsLoopingAmbient = false,
                PauseAtMiddle = true,
                PauseWaypointIndex = dockIdx
            });
        }

        private static void AppendStraightRoundaboutArc(List<Vector3> pts, Vector2 rbCenter, bool eastbound)
        {
            // Right-hand traffic: right-hand normal (+dir.y, -dir.x) and COUNTER-CLOCKWISE sweep around roundabout island!
            const float laneOff = 1.55f;
            const float rbRadius = 5.3f;
            const float rbEntryDist = 5.07f;
            Vector2 dir = eastbound ? Vector2.right : Vector2.left;
            Vector2 rightNormal = new Vector2(dir.y, -dir.x);
            Vector2 entry = rbCenter + rightNormal * laneOff - dir * rbEntryDist;
            Vector2 exit = rbCenter + rightNormal * laneOff + dir * rbEntryDist;
            float angIn = Mathf.Atan2(entry.y - rbCenter.y, entry.x - rbCenter.x);
            float angOut = Mathf.Atan2(exit.y - rbCenter.y, exit.x - rbCenter.x);
            float delta = angOut - angIn;
            while (delta <= 0.05f) delta += Mathf.PI * 2f;
            const int steps = 8;
            for (int s = 0; s <= steps; s++)
            {
                float a = angIn + delta * (s / (float)steps);
                pts.Add(new Vector3(rbCenter.x + Mathf.Cos(a) * rbRadius, 0.02f, rbCenter.y + Mathf.Sin(a) * rbRadius));
            }
        }

        private static void AppendCanalBridgePoints(List<Vector3> pts, float laneZ, bool eastbound)
        {
            float canalX = IndustrialEnvironmentBuilder.SampleCanalCenterX(laneZ);
            const float halfSpan = 13.5f;
            float startX = eastbound ? canalX - halfSpan : canalX + halfSpan;
            float endX = eastbound ? canalX + halfSpan : canalX - halfSpan;
            for (int s = 0; s <= 10; s++)
            {
                float t = s / 10f;
                float bx = Mathf.Lerp(startX, endX, t);
                float archY = Mathf.Sin(t * Mathf.PI) * 2.15f + 0.02f;
                pts.Add(new Vector3(bx, archY, laneZ));
            }
        }

        private void HandleSupplyTruckDispatched(string _) => SpawnSupplyTruck();
        private void HandleShippingTruckDispatched(string _) => SpawnShippingTruck();

        private void HandleSessionStateChanged()
        {
            RebuildPatrolPoints();
            SyncWorkerPopulation();
        }

        private void SpawnAmbientHighwayTraffic()
        {
            Material[] cabMats = { _steelBlueMaterial, _accentOrangeMaterial, _safetyYellowMaterial, _anthraciteMaterial };
            Material[] trailerMats = { _roadWhiteMaterial, _concreteMaterial, _steelBlueMaterial, _roadWhiteMaterial };

            int spawned = 0;

            void AddClosedLoopVehicles(Vector3[] closedLoopPts, int count, float baseSpeed)
            {
                if (closedLoopPts == null || closedLoopPts.Length < 3 || count <= 0) return;
                for (int k = 0; k < count; k++)
                {
                    GameObject ambPrefab = (_ambientVehiclePrefabs != null && _ambientVehiclePrefabs.Length > 0)
                        ? _ambientVehiclePrefabs[_ambientVehicleIndex++ % _ambientVehiclePrefabs.Length]
                        : null;
                    var truckRoot = BuildTruckOrPrefab(
                        $"AmbientVehicle_{spawned + 1}",
                        ambPrefab,
                        targetLength: 3.4f,
                        cabMats[spawned % cabMats.Length],
                        trailerMats[spawned % trailerMats.Length],
                        _safetyYellowMaterial);
                    spawned++;

                    float frac = (k + 0.17f * (spawned % 3)) / count;
                    PlaceAtPathFraction(closedLoopPts, frac % 0.98f, out Vector3 pos, out Vector3 dir, out int nextIdx);
                    truckRoot.position = pos;
                    if (dir.sqrMagnitude > 0.001f) truckRoot.rotation = Quaternion.LookRotation(dir, Vector3.up);
                    _trucks.Add(new ActiveTruck
                    {
                        Root = truckRoot,
                        Waypoints = closedLoopPts,
                        WaypointIndex = nextIdx,
                        Speed = baseSpeed + (k % 3) * 0.45f,
                        IsLoopingAmbient = true
                    });
                }
            }

            // 1. Closed 360° Curved Outer Ring Parkway (both directions — zero vanishing, smooth arched canal bridges!)
            var env = FindAnyObjectByType<IndustrialEnvironmentBuilder>();
            if (env != null)
            {
                var ringLanes = env.ClosedRingHighwayLanes;
                for (int r = 0; r < ringLanes.Count; r++)
                {
                    AddClosedLoopVehicles(ringLanes[r], count: 7, baseSpeed: 13.8f);
                }
            }

            // 2. Central Factory Boulevard Circuits (pass directly in front of player's factories and curve SMOOTHLY around all 4 gateway roundabouts!)
            // Clockwise & Counter-Clockwise loops around Road_SouthMain (-6) <-> Road_E1 (96.5) <-> Road_NorthOuter (55) <-> Road_W1 (-40)
            var coreCircuitA = BuildClosedCityCircuit(new[]
            {
                new Vector2(-40f, -6f),
                new Vector2(96.5f, -6f),
                new Vector2(96.5f, 55f),
                new Vector2(-40f, 55f)
            });
            var coreCircuitB = BuildClosedCityCircuit(new[]
            {
                new Vector2(-40f, -6f),
                new Vector2(-40f, 55f),
                new Vector2(96.5f, 55f),
                new Vector2(96.5f, -6f)
            });
            AddClosedLoopVehicles(coreCircuitA, count: 6, baseSpeed: 9.2f);
            AddClosedLoopVehicles(coreCircuitB, count: 6, baseSpeed: 8.9f);

            // 3. Mid-Boulevard & Arched Canal Bridge Circuits (East Waterfront — smoothly navigates roundabouts & climbs arched canal bridges!)
            var eastCanalCircuitA = BuildClosedCityCircuit(new[]
            {
                new Vector2(-6f, 23.75f),
                new Vector2(164.5f, 23.75f),
                new Vector2(164.5f, -37f),
                new Vector2(-6f, -37f)
            });
            var eastCanalCircuitB = BuildClosedCityCircuit(new[]
            {
                new Vector2(62.5f, -6f),
                new Vector2(62.5f, 86f),
                new Vector2(164.5f, 86f),
                new Vector2(164.5f, -6f)
            });
            AddClosedLoopVehicles(eastCanalCircuitA, count: 5, baseSpeed: 9.4f);
            AddClosedLoopVehicles(eastCanalCircuitB, count: 5, baseSpeed: 9.1f);

            // 4. West Industrial District Circuit (navigates West Roundabouts smoothly — zero vanishing!)
            var westCircuit = BuildClosedCityCircuit(new[]
            {
                new Vector2(-108f, -68f),
                new Vector2(-6f, -68f),
                new Vector2(-6f, 117f),
                new Vector2(-108f, 117f)
            });
            AddClosedLoopVehicles(westCircuit, count: 5, baseSpeed: 9.3f);

            // 5. North-South Mid Industrial Circuit (covers Road_WestMain, Road_MidBoulevard, Road_EastMain & North district!)
            var northMidCircuit = BuildClosedCityCircuit(new[]
            {
                new Vector2(-40f, 23.75f),
                new Vector2(96.5f, 23.75f),
                new Vector2(96.5f, 117f),
                new Vector2(-40f, 117f)
            });
            AddClosedLoopVehicles(northMidCircuit, count: 4, baseSpeed: 9.5f);
        }

        /// <summary>
        /// Converts a closed sequence of axis-aligned avenue intersections into a smooth, continuous 3D closed loop.
        /// Automatically routes around circular roundabouts along the exact R=5.3m asphalt ring, rounds 90° turns cleanly,
        /// and climbs/descends the 2.15m arched concrete bridges wherever the circuit crosses the Curved Industrial Canal.
        /// Guarantees vehicles NEVER vanish, NEVER cut through roundabout islands, and NEVER clip into canal water.
        /// </summary>
        private static Vector3[] BuildClosedCityCircuit(Vector2[] corners)
        {
            var pts = new List<Vector3>();
            int n = corners.Length;
            const float laneOff = 1.55f;
            const float rbRadius = 5.3f;
            const float rbEntryDist = 5.07f; // sqrt(5.3^2 - 1.55^2)
            const float turnRadius = 3.2f;

            var roundabouts = IndustrialEnvironmentBuilder.GetRoundaboutCenters();

            Vector2 GetUnitDir(Vector2 from, Vector2 to)
            {
                Vector2 d = to - from;
                return d.sqrMagnitude > 0.001f ? d.normalized : Vector2.right;
            }

            // Right-hand traffic normal: East (+1,0) -> South (0,-1); West (-1,0) -> North (0,+1);
            // North (0,+1) -> East (+1,0); South (0,-1) -> West (-1,0)!
            Vector2 GetLaneNormal(Vector2 unitDir) => new Vector2(unitDir.y, -unitDir.x);

            bool IsRoundabout(Vector2 c)
            {
                for (int i = 0; i < roundabouts.Count; i++)
                {
                    if ((roundabouts[i] - c).sqrMagnitude < 2.25f) return true;
                }
                return false;
            }

            void AppendPoint(Vector3 p)
            {
                if (pts.Count == 0 || Vector3.SqrMagnitude(pts[pts.Count - 1] - p) > 0.04f)
                {
                    pts.Add(p);
                }
            }

            void AppendRoundaboutArc(Vector2 rbCenter, Vector2 inDir, Vector2 outDir)
            {
                Vector2 entry2 = rbCenter + GetLaneNormal(inDir) * laneOff - inDir * rbEntryDist;
                Vector2 exit2 = rbCenter + GetLaneNormal(outDir) * laneOff + outDir * rbEntryDist;
                float angIn = Mathf.Atan2(entry2.y - rbCenter.y, entry2.x - rbCenter.x);
                float angOut = Mathf.Atan2(exit2.y - rbCenter.y, exit2.x - rbCenter.x);

                // Counter-clockwise sweep on the roundabout ring matches standard right-hand traffic!
                float delta = angOut - angIn;
                while (delta <= 0.05f) delta += Mathf.PI * 2f;
                int steps = Mathf.Max(5, Mathf.CeilToInt(Mathf.Abs(delta) / (Mathf.PI / 10f)));
                for (int s = 0; s <= steps; s++)
                {
                    float a = angIn + delta * (s / (float)steps);
                    AppendPoint(new Vector3(rbCenter.x + Mathf.Cos(a) * rbRadius, 0.02f, rbCenter.y + Mathf.Sin(a) * rbRadius));
                }
            }

            for (int i = 0; i < n; i++)
            {
                Vector2 prev = corners[(i - 1 + n) % n];
                Vector2 curr = corners[i];
                Vector2 next = corners[(i + 1) % n];

                Vector2 inDir = GetUnitDir(prev, curr);
                Vector2 outDir = GetUnitDir(curr, next);

                // 1. Handle corner curr (smooth roundabout arc OR rounded 90° intersection curve)
                if (IsRoundabout(curr))
                {
                    AppendRoundaboutArc(curr, inDir, outDir);
                }
                else
                {
                    Vector2 inLane = curr + GetLaneNormal(inDir) * laneOff;
                    Vector2 outLane = curr + GetLaneNormal(outDir) * laneOff;
                    Vector2 pStart = inLane - inDir * turnRadius;
                    Vector2 pEnd = outLane + outDir * turnRadius;
                    Vector2 pCtrl = new Vector2(
                        Mathf.Abs(inDir.x) > 0.5f ? outLane.x : inLane.x,
                        Mathf.Abs(inDir.y) > 0.5f ? outLane.y : inLane.y);

                    for (int s = 0; s <= 4; s++)
                    {
                        float t = s / 4f;
                        float u = 1f - t;
                        Vector2 b = u * u * pStart + 2f * u * t * pCtrl + t * t * pEnd;
                        AppendPoint(new Vector3(b.x, 0.02f, b.y));
                    }
                }

                // 2. Handle intermediate events strictly along straight edge curr -> next (roundabouts & arched canal bridges!)
                float edgeLen = Vector2.Distance(curr, next);
                float startClear = IsRoundabout(curr) ? rbEntryDist + 2f : turnRadius + 1f;
                float endClear = IsRoundabout(next) ? rbEntryDist + 2f : turnRadius + 1f;

                var events = new List<(float dist, bool isBridge, Vector2 center)>();

                // Find intermediate roundabouts lying on this straight edge
                for (int r = 0; r < roundabouts.Count; r++)
                {
                    Vector2 rc = roundabouts[r];
                    Vector2 toR = rc - curr;
                    float proj = Vector2.Dot(toR, outDir);
                    if (proj <= startClear || proj >= edgeLen - endClear) continue;
                    float perp = Mathf.Abs(toR.x * (-outDir.y) + toR.y * outDir.x);
                    if (perp < 1.5f)
                    {
                        events.Add((proj, false, rc));
                    }
                }

                // Check if horizontal edge crosses the Curved Industrial Canal!
                if (Mathf.Abs(outDir.x) > 0.5f)
                {
                    float laneZ = curr.y + GetLaneNormal(outDir).y * laneOff;
                    float canalX = IndustrialEnvironmentBuilder.SampleCanalCenterX(curr.y);
                    float proj = (canalX - curr.x) * outDir.x;
                    if (proj > startClear + 13.5f && proj < edgeLen - endClear - 13.5f)
                    {
                        events.Add((proj, true, new Vector2(canalX, laneZ)));
                    }
                }

                events.Sort((a, b) => a.dist.CompareTo(b.dist));

                for (int e = 0; e < events.Count; e++)
                {
                    var ev = events[e];
                    if (!ev.isBridge)
                    {
                        AppendRoundaboutArc(ev.center, outDir, outDir);
                    }
                    else
                    {
                        const float halfSpan = 13.5f;
                        float startX = ev.center.x - outDir.x * halfSpan;
                        float endX = ev.center.x + outDir.x * halfSpan;
                        for (int s = 0; s <= 10; s++)
                        {
                            float t = s / 10f;
                            float bx = Mathf.Lerp(startX, endX, t);
                            float archY = Mathf.Sin(t * Mathf.PI) * 2.15f + 0.02f;
                            AppendPoint(new Vector3(bx, archY, ev.center.y));
                        }
                    }
                }
            }

            // Close the loop smoothly back onto pts[0]
            if (pts.Count > 2)
            {
                pts.Add(pts[0]);
            }
            return pts.ToArray();
        }

        private static void PlaceAtPathFraction(Vector3[] pts, float frac, out Vector3 pos, out Vector3 dir, out int nextIndex)
        {
            float totalLen = 0f;
            for (int i = 1; i < pts.Length; i++) totalLen += Vector3.Distance(pts[i - 1], pts[i]);
            float targetDist = Mathf.Clamp01(frac) * totalLen;
            float accum = 0f;
            for (int i = 1; i < pts.Length; i++)
            {
                float seg = Vector3.Distance(pts[i - 1], pts[i]);
                if (accum + seg >= targetDist || i == pts.Length - 1)
                {
                    float localT = seg > 0.001f ? Mathf.Clamp01((targetDist - accum) / seg) : 0f;
                    pos = Vector3.Lerp(pts[i - 1], pts[i], localT);
                    dir = (pts[i] - pts[i - 1]).normalized;
                    nextIndex = i;
                    return;
                }
                accum += seg;
            }
            pos = pts[0];
            dir = (pts[1] - pts[0]).normalized;
            nextIndex = 1;
        }

        private bool IsBlockedByTruckAhead(int selfIndex, Vector3 pos, Vector3 moveDir)
        {
            for (int j = 0; j < _trucks.Count; j++)
            {
                if (j == selfIndex || _trucks[j].Root == null) continue;
                Vector3 otherPos = _trucks[j].Root.position;
                if (Mathf.Abs(otherPos.y - pos.y) > 2.2f) continue;

                Vector3 toOther = otherPos - pos;
                toOther.y = 0f;
                float sqrDist = toOther.sqrMagnitude;
                if (sqrDist > 42.25f) continue;

                Vector3 flatDir = new Vector3(moveDir.x, 0f, moveDir.z);
                if (flatDir.sqrMagnitude < 0.0001f) continue;
                flatDir.Normalize();

                float forwardDot = Vector3.Dot(toOther, flatDir);
                if (forwardDot <= 0.5f) continue;
                float lateral = Vector3.Cross(flatDir, toOther).magnitude;
                if (lateral < 1.95f) return true;
            }
            return false;
        }

        private void UpdateTrucks(float dt)
        {
            for (int i = _trucks.Count - 1; i >= 0; i--)
            {
                var t = _trucks[i];
                if (t.Root == null) { _trucks.RemoveAt(i); continue; }

                if (t.PauseTimer > 0f)
                {
                    t.PauseTimer -= dt;
                    continue;
                }

                Vector3 target = t.Waypoints[t.WaypointIndex];
                Vector3 toTarget = target - t.Root.position;
                float dist = toTarget.magnitude;

                if (dist <= 0.45f)
                {
                    t.Root.position = target;
                    if (t.PauseAtMiddle && !t.HasPaused && t.WaypointIndex == t.PauseWaypointIndex)
                    {
                        t.HasPaused = true;
                        t.PauseTimer = 2.0f;
                    }

                    t.WaypointIndex++;
                    if (t.WaypointIndex >= t.Waypoints.Length)
                    {
                        if (t.IsLoopingAmbient)
                        {
                            // True closed loop: seamlessly wrap to waypoint 1 (waypoint 0 == last waypoint) with ZERO jump or vanish!
                            t.WaypointIndex = t.Waypoints.Length > 1 ? 1 : 0;
                        }
                        else
                        {
                            Destroy(t.Root.gameObject);
                            _trucks.RemoveAt(i);
                        }
                    }
                    continue;
                }

                Vector3 dir = toTarget / dist;
                if (IsBlockedByTruckAhead(i, t.Root.position, dir))
                {
                    continue;
                }

                t.Root.position += dir * Mathf.Min(dist, t.Speed * dt);
                Quaternion desiredRot = Quaternion.LookRotation(dir, Vector3.up);
                t.Root.rotation = Quaternion.Slerp(t.Root.rotation, desiredRot, Mathf.Clamp01(dt * 10f));
            }
        }

        // ==================== HARD-HAT WORKERS & STRIKE PICKET SIGNS ====================

        private void SyncWorkerPopulation()
        {
            int staffCount = _session != null ? _session.TotalStaffCount : 1;
            bool onStrike = _session != null && _session.Strike != null && _session.Strike.IsProductionHalted;
            int desired = Mathf.Clamp(staffCount, 0, _maxVisibleWorkers);

            if (desired == _lastSyncedWorkerCount && onStrike == _lastStrikeVisualState)
            {
                return;
            }
            _lastSyncedWorkerCount = desired;
            _lastStrikeVisualState = onStrike;

            while (_workers.Count < desired)
            {
                var w = BuildLowPolyWorker(_workers.Count);
                Vector3 spawnPos = PickPatrolPoint(_workers.Count);
                w.Root.position = spawnPos;
                w.TargetPos = PickPatrolPoint(_workers.Count + 1);
                _workers.Add(w);
            }

            while (_workers.Count > desired)
            {
                int last = _workers.Count - 1;
                if (_workers[last].Root != null) Destroy(_workers[last].Root.gameObject);
                _workers.RemoveAt(last);
            }

            for (int i = 0; i < _workers.Count; i++)
            {
                if (_workers[i].PicketSign != null)
                {
                    _workers[i].PicketSign.SetActive(onStrike);
                }
                if (onStrike)
                {
                    // Gather in a neat picket line strictly on the South concrete curb (z = -2.15) & yard apron (z = -0.35),
                    // centered at x = [3.8 .. 9.6] so workers never clip the boulevard trees (x = 2, 11) or streetlamps (x = 0, 14).
                    int row = i / 5;
                    int col = i % 5;
                    float xPos = (row == 0 ? 3.8f : 4.4f) + col * 1.45f;
                    float zPos = row == 0 ? -2.15f : -0.40f;
                    _workers[i].TargetPos = new Vector3(xPos, 0f, zPos);
                    _workers[i].WaitTimer = 0f;
                }
            }
        }

        private void RebuildPatrolPoints()
        {
            _patrolPoints.Clear();
            // Keep patrol points strictly on the concrete sidewalk curb (z = -2.15) & yard edges (clear of trees at z = -1.5)
            _patrolPoints.Add(new Vector3(3.6f, 0f, -2.15f));
            _patrolPoints.Add(new Vector3(7.2f, 0f, -2.15f));
            _patrolPoints.Add(new Vector3(10.2f, 0f, -2.15f));
            _patrolPoints.Add(new Vector3(15.6f, 0f, -2.15f));
            _patrolPoints.Add(new Vector3(-2.15f, 0f, 3.0f));
            _patrolPoints.Add(new Vector3(-2.15f, 0f, 11.0f));
            _patrolPoints.Add(new Vector3(16.2f, 0f, 4.0f));
            _patrolPoints.Add(new Vector3(16.2f, 0f, 12.0f));

            if (_gridSystemView == null) return;
            foreach (var b in _gridSystemView.Grid.Buildings.Values)
            {
                Vector3 center = _gridSystemView.GridToWorldCenter(b.Origin, b.RotatedFootprint);
                float halfD = b.RotatedFootprint.Depth * _gridSystemView.CellSize * 0.5f;
                float frontZ = center.z - halfD - 0.15f;
                // Snap South-row building entrances to the concrete curb if they fall into the grass verge
                if (frontZ < 0.1f) frontZ = -2.15f;
                _patrolPoints.Add(new Vector3(center.x, 0f, frontZ));
            }
        }

        private Vector3 PickPatrolPoint(int seed)
        {
            if (_patrolPoints.Count == 0) return new Vector3(4f, 0f, -1.2f);
            int idx = Mathf.Abs(seed) % _patrolPoints.Count;
            return _patrolPoints[idx];
        }

        private void UpdateWorkers(float dt)
        {
            bool onStrike = _session != null && _session.Strike != null && _session.Strike.IsProductionHalted;
            for (int i = 0; i < _workers.Count; i++)
            {
                var w = _workers[i];
                if (w.Root == null) continue;

                if (w.WaitTimer > 0f)
                {
                    w.WaitTimer -= dt;
                    if (onStrike)
                    {
                        // Gentle protest sign bob during active strike
                        w.BobPhase += dt * 7f;
                        var p = w.Root.position;
                        p.y = Mathf.Abs(Mathf.Sin(w.BobPhase)) * 0.14f;
                        w.Root.position = p;
                    }
                    continue;
                }

                Vector3 pos = w.Root.position;
                Vector3 delta = w.TargetPos - new Vector3(pos.x, 0f, pos.z);
                delta.y = 0f;
                float dist = delta.magnitude;

                if (dist <= 0.22f)
                {
                    w.Root.position = new Vector3(w.TargetPos.x, 0f, w.TargetPos.z);
                    if (onStrike)
                    {
                        w.Root.rotation = Quaternion.LookRotation(Vector3.back, Vector3.up);
                        w.WaitTimer = 999f;
                    }
                    else
                    {
                        w.WaitTimer = 0.8f + (i % 4) * 0.45f;
                        w.TargetPos = PickPatrolPoint((int)(Time.time * 10f) + i * 3 + 1);
                    }
                    continue;
                }

                Vector3 dir = delta / dist;
                w.BobPhase += dt * 11f;
                Vector3 nextPos = new Vector3(pos.x, 0f, pos.z) + dir * Mathf.Min(dist, w.WalkSpeed * dt);
                nextPos.y = Mathf.Abs(Mathf.Sin(w.BobPhase)) * 0.10f;
                w.Root.position = nextPos;
                w.Root.rotation = Quaternion.Slerp(w.Root.rotation, Quaternion.LookRotation(dir, Vector3.up), Mathf.Clamp01(dt * 10f));
            }
        }

        // ==================== STYLIZED LOW-POLY CHIMNEY SMOKE ====================

        private void UpdateChimneySmoke(float dt)
        {
            // Advance & fade existing smoke cubes
            for (int i = _smokePuffs.Count - 1; i >= 0; i--)
            {
                var puff = _smokePuffs[i];
                if (puff.Transform == null) { _smokePuffs.RemoveAt(i); continue; }
                puff.Age += dt;
                if (puff.Age >= puff.Lifetime)
                {
                    Destroy(puff.Transform.gameObject);
                    _smokePuffs.RemoveAt(i);
                    continue;
                }

                puff.Transform.position += puff.Velocity * dt;
                float t = puff.Age / puff.Lifetime;
                float scale = t < 0.7f ? Mathf.Lerp(0.32f, 0.95f, t / 0.7f) : Mathf.Lerp(0.95f, 0.05f, (t - 0.7f) / 0.3f);
                puff.Transform.localScale = Vector3.one * scale;
            }

            if (_session == null || !_session.IsAnyMachineActivelyRunning || _gridSystemView == null)
            {
                return;
            }

            _smokeSpawnTimer -= dt;
            if (_smokeSpawnTimer > 0f) return;
            _smokeSpawnTimer = 0.75f;

            // Emit a stylized white cube puff directly from the chimney nozzle of each active Production Building
            foreach (var b in _gridSystemView.Grid.Buildings.Values)
            {
                if (b.DefinitionId != "production") continue;
                if (_gridSystemView.IsBuildingRoofOpen(b.InstanceId)) continue;
                if (_gridSystemView.Construction.Records.TryGetValue(b.InstanceId, out var rec) && !rec.IsCompleted) continue;

                if (!_gridSystemView.TryGetProductionSmokePosition(b.InstanceId, out Vector3 emitPos))
                {
                    Vector3 center = _gridSystemView.GridToWorldCenter(b.Origin, b.RotatedFootprint);
                    emitPos = center + new Vector3(1.8f, 5.8f, -2.2f);
                }

                var go = CreateBoxPart(_lifeRoot, "SmokePuff", emitPos, Vector3.one * 0.38f, _roadWhiteMaterial);
                _smokePuffs.Add(new SmokePuff
                {
                    Transform = go.transform,
                    Velocity = new Vector3(0.42f, 1.45f, 0.30f),
                    Age = 0f,
                    Lifetime = 3.2f
                });
            }
        }

        // ==================== LOW-POLY PROCEDURAL PREFAB BUILDERS ====================

        private Vector3 FindBuildingCurbPosition(string definitionId, Vector3 defaultPos)
        {
            if (_gridSystemView == null) return defaultPos;
            foreach (var b in _gridSystemView.Grid.Buildings.Values)
            {
                if (b.DefinitionId == definitionId)
                {
                    Vector3 c = _gridSystemView.GridToWorldCenter(b.Origin, b.RotatedFootprint);
                    return new Vector3(Mathf.Clamp(c.x, 1f, 54f), 0f, -3.9f);
                }
            }
            return defaultPos;
        }

        private Transform BuildTruckOrPrefab(string truckName, GameObject prefab, float targetLength, Material cabMat, Material trailerMat, Material stripeMat)
        {
            if (prefab != null)
            {
                var root = new GameObject(truckName).transform;
                root.SetParent(_lifeRoot, false);
                ModelAutoFitUtility.InstantiateVehicleFitLength(prefab, root, "KenneyVehicle", targetLength, _vehicleYawOffset);
                return root;
            }

            return BuildLowPolyTruck(truckName, cabMat, trailerMat, stripeMat);
        }

        private Transform BuildLowPolyTruck(string truckName, Material cabMat, Material trailerMat, Material stripeMat)
        {
            var root = new GameObject(truckName).transform;
            root.SetParent(_lifeRoot, false);

            // Chassis
            CreateBoxPart(root, "Chassis", new Vector3(0f, 0.42f, -0.2f), new Vector3(1.55f, 0.28f, 4.4f), _anthraciteMaterial);
            // Cargo Trailer
            CreateBoxPart(root, "Trailer", new Vector3(0f, 1.35f, -0.78f), new Vector3(1.70f, 1.62f, 3.05f), trailerMat);
            CreateBoxPart(root, "TrailerStripe", new Vector3(0f, 1.35f, -0.78f), new Vector3(1.74f, 0.26f, 2.85f), stripeMat);
            // Truck Cab + Windshield
            CreateBoxPart(root, "Cab", new Vector3(0f, 1.15f, 1.42f), new Vector3(1.56f, 1.32f, 1.18f), cabMat);
            CreateBoxPart(root, "Windshield", new Vector3(0f, 1.38f, 1.98f), new Vector3(1.32f, 0.54f, 0.10f), _glassMaterial);
            // Headlights
            CreateBoxPart(root, "HeadlightL", new Vector3(-0.52f, 0.72f, 2.02f), new Vector3(0.24f, 0.18f, 0.08f), _safetyYellowMaterial);
            CreateBoxPart(root, "HeadlightR", new Vector3(0.52f, 0.72f, 2.02f), new Vector3(0.24f, 0.18f, 0.08f), _safetyYellowMaterial);
            // 4 Wheels
            CreateBoxPart(root, "WheelFL", new Vector3(-0.82f, 0.34f, 1.35f), new Vector3(0.24f, 0.64f, 0.64f), _anthraciteMaterial);
            CreateBoxPart(root, "WheelFR", new Vector3(0.82f, 0.34f, 1.35f), new Vector3(0.24f, 0.64f, 0.64f), _anthraciteMaterial);
            CreateBoxPart(root, "WheelRL", new Vector3(-0.82f, 0.34f, -1.45f), new Vector3(0.24f, 0.64f, 0.64f), _anthraciteMaterial);
            CreateBoxPart(root, "WheelRR", new Vector3(0.82f, 0.34f, -1.45f), new Vector3(0.24f, 0.64f, 0.64f), _anthraciteMaterial);

            return root;
        }

        private WorkerNpc BuildLowPolyWorker(int index)
        {
            var root = new GameObject($"WorkerNPC_{index + 1}").transform;
            root.SetParent(_lifeRoot, false);

            Material vestMat = index % 2 == 0 ? _accentOrangeMaterial : _safetyYellowMaterial;
            CreateBoxPart(root, "Legs", new Vector3(0f, 0.36f, 0f), new Vector3(0.36f, 0.72f, 0.28f), _anthraciteMaterial);
            CreateBoxPart(root, "VestTorso", new Vector3(0f, 0.98f, 0f), new Vector3(0.46f, 0.56f, 0.32f), vestMat);
            CreateBoxPart(root, "Head", new Vector3(0f, 1.44f, 0f), new Vector3(0.32f, 0.32f, 0.32f), _concreteMaterial);
            CreateBoxPart(root, "HardHat", new Vector3(0f, 1.64f, 0f), new Vector3(0.38f, 0.14f, 0.40f), _safetyYellowMaterial);

            // Strike picket sign (hidden unless Strike is active!)
            var signGroup = new GameObject("StrikePicketSign");
            signGroup.transform.SetParent(root, false);
            CreateBoxPart(signGroup.transform, "SignPole", new Vector3(0.34f, 1.55f, 0.18f), new Vector3(0.06f, 1.55f, 0.06f), _anthraciteMaterial);
            CreateBoxPart(signGroup.transform, "SignBoard", new Vector3(0.34f, 2.38f, 0.18f), new Vector3(0.95f, 0.52f, 0.08f), _alertRedMaterial);
            CreateBoxPart(signGroup.transform, "SignStripe", new Vector3(0.34f, 2.38f, 0.22f), new Vector3(0.76f, 0.14f, 0.04f), _safetyYellowMaterial);
            signGroup.SetActive(false);

            return new WorkerNpc
            {
                Root = root,
                PicketSign = signGroup,
                WalkSpeed = 2.2f + (index % 3) * 0.35f,
                WaitTimer = (index % 4) * 0.3f,
                BobPhase = index * 1.1f
            };
        }

        private static GameObject CreateBoxPart(Transform parent, string partName, Vector3 localPos, Vector3 scale, Material mat)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = partName;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = scale;
            if (go.TryGetComponent<Collider>(out var col)) Destroy(col);
            if (go.TryGetComponent<Renderer>(out var rend) && mat != null) rend.sharedMaterial = mat;
            return go;
        }
    }
}
