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
            // Right-hand traffic along Ana Sanayi Bulvari: Westbound on NORTH lane (z = -4.2) from East (+198)
            // -> arches smoothly over the meandering Canal Bridge -> pulls RIGHT onto north shoulder in front of P1 (7x7)
            // -> exits West toward KK1!
            Vector3 dockTarget = FindBuildingCurbPosition("raw_warehouse", defaultPos: new Vector3(8f, 0f, -3.15f));
            float dockX = Mathf.Clamp(dockTarget.x, 3.5f, 25f);

            var env = FindAnyObjectByType<IndustrialEnvironmentBuilder>();
            var pts = BuildMainSpinalDeliveryPath(env, eastbound: false, dockX: dockX, out int dockIdx);

            var root = BuildTruckOrPrefab("SupplyTruck", _supplyTruckPrefab, targetLength: 4.3f, _steelBlueMaterial, _accentOrangeMaterial, _roadWhiteMaterial);
            root.position = pts[0];
            if (pts.Length > 1) root.rotation = Quaternion.LookRotation((pts[1] - pts[0]).normalized, Vector3.up);
            _trucks.Add(new ActiveTruck
            {
                Root = root,
                Waypoints = pts,
                WaypointIndex = 1,
                Speed = 12.5f,
                IsLoopingAmbient = false,
                PauseAtMiddle = true,
                PauseWaypointIndex = dockIdx
            });
        }

        public void SpawnShippingTruck()
        {
            // Right-hand traffic along Ana Sanayi Bulvari: Eastbound on SOUTH lane (z = -7.8) from West (-160)
            // -> pulls RIGHT onto south shoulder across from P1 (7x7) -> arches smoothly over Canal Bridge -> exits East toward KK3!
            Vector3 dockTarget = FindBuildingCurbPosition("shipping_warehouse", defaultPos: new Vector3(18f, 0f, -8.55f));
            float dockX = Mathf.Clamp(dockTarget.x, 3.5f, 25f);

            var env = FindAnyObjectByType<IndustrialEnvironmentBuilder>();
            var pts = BuildMainSpinalDeliveryPath(env, eastbound: true, dockX: dockX, out int dockIdx);

            var root = BuildTruckOrPrefab("ShippingTruck", _shippingTruckPrefab, targetLength: 4.5f, _safetyYellowMaterial, _roadWhiteMaterial, _accentOrangeMaterial);
            root.position = pts[0];
            if (pts.Length > 1) root.rotation = Quaternion.LookRotation((pts[1] - pts[0]).normalized, Vector3.up);
            _trucks.Add(new ActiveTruck
            {
                Root = root,
                Waypoints = pts,
                WaypointIndex = 1,
                Speed = 12.8f,
                IsLoopingAmbient = false,
                PauseAtMiddle = true,
                PauseWaypointIndex = dockIdx
            });
        }

        private static Vector3[] BuildMainSpinalDeliveryPath(IndustrialEnvironmentBuilder env, bool eastbound, float dockX, out int dockIdx)
        {
            dockIdx = 1;
            Vector3[] spinal = env != null ? env.MainSpinalRoadPath : null;
            if (spinal == null || spinal.Length < 4)
            {
                float z = eastbound ? -7.8f : -4.2f;
                return eastbound
                    ? new[] { new Vector3(-60f, 0.04f, z), new Vector3(dockX, 0.04f, z - 0.75f), new Vector3(160f, 0.04f, z) }
                    : new[] { new Vector3(160f, 0.04f, z), new Vector3(dockX, 0.04f, z + 0.75f), new Vector3(-60f, 0.04f, z) };
            }

            // Right-hand lane along Ana Sanayi Bulvari:
            // Eastbound = +1.9m (south side of road, z ~ -7.9); Westbound = -1.9m reversed (north side of road, z ~ -4.1)
            var lane = ProceduralRoadMeshBuilder.OffsetPathLateral(spinal, eastbound ? +1.9f : -1.9f, yOffset: 0.04f, reverse: !eastbound, closed: false);
            var pts = new List<Vector3>(lane.Length + 3);
            bool insertedDock = false;
            float shoulderZ = eastbound ? -8.65f : -3.25f;

            for (int i = 0; i < lane.Length; i++)
            {
                Vector3 p = lane[i];
                if (!insertedDock)
                {
                    bool passedDock = eastbound ? (p.x >= dockX) : (p.x <= dockX);
                    if (passedDock)
                    {
                        insertedDock = true;
                        dockIdx = pts.Count;
                        pts.Add(new Vector3(dockX, 0.04f, shoulderZ));
                    }
                }
                pts.Add(p);
            }

            if (!insertedDock)
            {
                dockIdx = pts.Count / 2;
            }
            return pts.ToArray();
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

            // 1. 2+2 Divided Outer Ring Highway (4 right-hand closed lanes — 2 fast + 2 slow, zero vanishing!)
            var env = FindAnyObjectByType<IndustrialEnvironmentBuilder>();
            if (env != null)
            {
                var ringLanes = env.ClosedRingHighwayLanes;
                for (int r = 0; r < ringLanes.Count; r++)
                {
                    bool isFastLane = (r == 0 || r == 2);
                    AddClosedLoopVehicles(ringLanes[r], count: 7, baseSpeed: isFastLane ? 17.5f : 12.8f);
                }

                // 2. Internal Organic Curved OSB Boulevards (smooth right-hand closed round-trip loops + arched canal bridges!)
                var innerRoutes = env.InternalTrafficRoutes;
                for (int i = 0; i < innerRoutes.Count; i++)
                {
                    int cnt = i <= 1 ? 6 : 4;
                    AddClosedLoopVehicles(innerRoutes[i], count: cnt, baseSpeed: 10.2f - (i % 3) * 0.5f);
                }

                // 3. Elevated 3D Bridge Interchanges (KK1–KK4 — vehicles smoothly drive over the +6.0m highway bridges!)
                var kkRoutes = env.InterchangeTrafficRoutes;
                for (int k = 0; k < kkRoutes.Count; k++)
                {
                    AddClosedLoopVehicles(kkRoutes[k], count: 2, baseSpeed: 9.8f);
                }
            }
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
            // Keep patrol points along the 7x7 starter campus South/North edges & concrete aprons
            _patrolPoints.Add(new Vector3(4.0f, 0f, -0.55f));
            _patrolPoints.Add(new Vector3(11.0f, 0f, -0.55f));
            _patrolPoints.Add(new Vector3(18.0f, 0f, -0.55f));
            _patrolPoints.Add(new Vector3(24.0f, 0f, -0.55f));
            _patrolPoints.Add(new Vector3(0.55f, 0f, 8.0f));
            _patrolPoints.Add(new Vector3(0.55f, 0f, 20.0f));
            _patrolPoints.Add(new Vector3(27.45f, 0f, 8.0f));
            _patrolPoints.Add(new Vector3(27.45f, 0f, 20.0f));

            if (_gridSystemView == null) return;
            foreach (var b in _gridSystemView.Grid.Buildings.Values)
            {
                Vector3 center = _gridSystemView.GridToWorldCenter(b.Origin, b.RotatedFootprint);
                float halfD = b.RotatedFootprint.Depth * _gridSystemView.CellSize * 0.5f;
                float frontZ = center.z - halfD - 0.15f;
                if (frontZ < 0.1f) frontZ = -0.55f;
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
