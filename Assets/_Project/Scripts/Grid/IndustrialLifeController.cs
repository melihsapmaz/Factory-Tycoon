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

            SpawnAmbientHighwayTraffic();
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
            // Pulls over PARALLEL onto the north asphalt shoulder (z = -3.45) clear of curb (-2.5) and trees (-1.5)
            Vector3 dockTarget = FindBuildingCurbPosition("raw_warehouse", defaultPos: new Vector3(5.5f, 0f, -3.45f));
            float dockX = Mathf.Clamp(dockTarget.x, 3.5f, 52f);
            var waypoints = new[]
            {
                new Vector3(-36f, 0f, -4.45f),
                new Vector3(dockX - 5.5f, 0f, -4.45f),
                new Vector3(dockX, 0f, -3.45f),
                new Vector3(dockX + 5.5f, 0f, -4.45f),
                new Vector3(92f, 0f, -4.45f)
            };

            var root = BuildTruckOrPrefab("SupplyTruck", _supplyTruckPrefab, targetLength: 4.3f, _steelBlueMaterial, _accentOrangeMaterial, _roadWhiteMaterial);
            root.position = waypoints[0];
            root.rotation = Quaternion.LookRotation(Vector3.right, Vector3.up);
            _trucks.Add(new ActiveTruck
            {
                Root = root,
                Waypoints = waypoints,
                WaypointIndex = 1,
                Speed = 11.5f,
                IsLoopingAmbient = false,
                PauseAtMiddle = true
            });
        }

        public void SpawnShippingTruck()
        {
            // Westbound on Road_SouthMain: pulls over PARALLEL onto south asphalt shoulder (z = -8.45), never crossing curb/trees
            Vector3 dockTarget = FindBuildingCurbPosition("shipping_warehouse", defaultPos: new Vector3(11.5f, 0f, -8.45f));
            float dockX = Mathf.Clamp(dockTarget.x, 4.5f, 52f);
            var waypoints = new[]
            {
                new Vector3(92f, 0f, -7.55f),
                new Vector3(dockX + 5.5f, 0f, -7.55f),
                new Vector3(dockX, 0f, -8.45f),
                new Vector3(dockX - 5.5f, 0f, -7.55f),
                new Vector3(-36f, 0f, -7.55f)
            };

            var root = BuildTruckOrPrefab("ShippingTruck", _shippingTruckPrefab, targetLength: 4.5f, _safetyYellowMaterial, _roadWhiteMaterial, _accentOrangeMaterial);
            root.position = waypoints[0];
            root.rotation = Quaternion.LookRotation(Vector3.left, Vector3.up);
            _trucks.Add(new ActiveTruck
            {
                Root = root,
                Waypoints = waypoints,
                WaypointIndex = 1,
                Speed = 12.0f,
                IsLoopingAmbient = false,
                PauseAtMiddle = true
            });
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
            // Bustling bi-directional OSB metropolis traffic across 11 avenues with staggered start phases
            var routes = new (Vector3[] pts, float startT, float speed)[]
            {
                // Road_SouthMain (Eastbound z=-4.45 & Westbound z=-7.55) — 6 hero avenue vehicles
                (new[] { new Vector3(-110f, 0f, -4.45f), new Vector3(166f, 0f, -4.45f) }, 0.14f, 9.2f),
                (new[] { new Vector3(-110f, 0f, -4.45f), new Vector3(166f, 0f, -4.45f) }, 0.44f, 9.6f),
                (new[] { new Vector3(-110f, 0f, -4.45f), new Vector3(166f, 0f, -4.45f) }, 0.74f, 8.8f),
                (new[] { new Vector3(166f, 0f, -7.55f), new Vector3(-110f, 0f, -7.55f) }, 0.18f, 9.8f),
                (new[] { new Vector3(166f, 0f, -7.55f), new Vector3(-110f, 0f, -7.55f) }, 0.50f, 8.6f),
                (new[] { new Vector3(166f, 0f, -7.55f), new Vector3(-110f, 0f, -7.55f) }, 0.82f, 9.4f),

                // Road_MidBoulevard (Eastbound z=25.4 & Westbound z=22.1) — 6 vehicles
                (new[] { new Vector3(-110f, 0f, 25.4f), new Vector3(166f, 0f, 25.4f) }, 0.12f, 9.5f),
                (new[] { new Vector3(-110f, 0f, 25.4f), new Vector3(166f, 0f, 25.4f) }, 0.48f, 10.2f),
                (new[] { new Vector3(-110f, 0f, 25.4f), new Vector3(166f, 0f, 25.4f) }, 0.80f, 9.1f),
                (new[] { new Vector3(166f, 0f, 22.1f), new Vector3(-110f, 0f, 22.1f) }, 0.22f, 9.0f),
                (new[] { new Vector3(166f, 0f, 22.1f), new Vector3(-110f, 0f, 22.1f) }, 0.56f, 9.6f),
                (new[] { new Vector3(166f, 0f, 22.1f), new Vector3(-110f, 0f, 22.1f) }, 0.86f, 8.9f),

                // Road_NorthOuter (Eastbound z=56.55 & Westbound z=53.45) — 4 vehicles
                (new[] { new Vector3(-110f, 0f, 56.55f), new Vector3(166f, 0f, 56.55f) }, 0.22f, 10.0f),
                (new[] { new Vector3(-110f, 0f, 56.55f), new Vector3(166f, 0f, 56.55f) }, 0.68f, 9.2f),
                (new[] { new Vector3(166f, 0f, 53.45f), new Vector3(-110f, 0f, 53.45f) }, 0.34f, 9.4f),
                (new[] { new Vector3(166f, 0f, 53.45f), new Vector3(-110f, 0f, 53.45f) }, 0.78f, 8.9f),

                // Road_WestMain (Southbound x=-4.45 & Northbound x=-7.55) — 4 vehicles
                (new[] { new Vector3(-4.45f, 0f, 148f), new Vector3(-4.45f, 0f, -100f) }, 0.18f, 9.2f),
                (new[] { new Vector3(-4.45f, 0f, 148f), new Vector3(-4.45f, 0f, -100f) }, 0.62f, 8.8f),
                (new[] { new Vector3(-7.55f, 0f, -100f), new Vector3(-7.55f, 0f, 148f) }, 0.30f, 9.8f),
                (new[] { new Vector3(-7.55f, 0f, -100f), new Vector3(-7.55f, 0f, 148f) }, 0.72f, 9.3f),

                // Road_EastMain (Southbound x=64.05 & Northbound x=60.95) — 4 vehicles
                (new[] { new Vector3(64.05f, 0f, 148f), new Vector3(64.05f, 0f, -100f) }, 0.24f, 9.4f),
                (new[] { new Vector3(64.05f, 0f, 148f), new Vector3(64.05f, 0f, -100f) }, 0.70f, 9.0f),
                (new[] { new Vector3(60.95f, 0f, -100f), new Vector3(60.95f, 0f, 148f) }, 0.38f, 8.9f),
                (new[] { new Vector3(60.95f, 0f, -100f), new Vector3(60.95f, 0f, 148f) }, 0.80f, 9.6f),

                // Outer Ring Avenues — S1 (z=-37), S2 (z=-68), N1 (z=86), N2 (z=117), W1 (x=-40), E1 (x=96.5) — 12 vehicles
                (new[] { new Vector3(-110f, 0f, -35.45f), new Vector3(166f, 0f, -35.45f) }, 0.26f, 9.5f),
                (new[] { new Vector3(166f, 0f, -38.55f), new Vector3(-110f, 0f, -38.55f) }, 0.58f, 9.1f),
                (new[] { new Vector3(-110f, 0f, -66.45f), new Vector3(166f, 0f, -66.45f) }, 0.40f, 10.1f),
                (new[] { new Vector3(166f, 0f, -69.55f), new Vector3(-110f, 0f, -69.55f) }, 0.72f, 9.4f),
                (new[] { new Vector3(-110f, 0f, 87.55f), new Vector3(166f, 0f, 87.55f) }, 0.30f, 9.8f),
                (new[] { new Vector3(166f, 0f, 84.45f), new Vector3(-110f, 0f, 84.45f) }, 0.66f, 9.2f),
                (new[] { new Vector3(-110f, 0f, 118.55f), new Vector3(166f, 0f, 118.55f) }, 0.45f, 10.0f),
                (new[] { new Vector3(166f, 0f, 115.45f), new Vector3(-110f, 0f, 115.45f) }, 0.78f, 9.0f),
                (new[] { new Vector3(-38.45f, 0f, 148f), new Vector3(-38.45f, 0f, -100f) }, 0.35f, 9.3f),
                (new[] { new Vector3(-41.55f, 0f, -100f), new Vector3(-41.55f, 0f, 148f) }, 0.68f, 9.7f),
                (new[] { new Vector3(98.05f, 0f, 148f), new Vector3(98.05f, 0f, -100f) }, 0.42f, 9.4f),
                (new[] { new Vector3(94.95f, 0f, -100f), new Vector3(94.95f, 0f, 148f) }, 0.74f, 8.9f)
            };

            Material[] cabMats = { _steelBlueMaterial, _accentOrangeMaterial, _safetyYellowMaterial, _anthraciteMaterial };
            Material[] trailerMats = { _roadWhiteMaterial, _concreteMaterial, _steelBlueMaterial, _roadWhiteMaterial };

            int desired = Mathf.Clamp(_ambientTrafficCount, 1, routes.Length);
            for (int i = 0; i < desired; i++)
            {
                var r = routes[i];
                var pts = r.pts;
                GameObject ambPrefab = (_ambientVehiclePrefabs != null && _ambientVehiclePrefabs.Length > 0)
                    ? _ambientVehiclePrefabs[_ambientVehicleIndex++ % _ambientVehiclePrefabs.Length]
                    : null;
                var truckRoot = BuildTruckOrPrefab($"AmbientVehicle_{i + 1}", ambPrefab, targetLength: 3.4f, cabMats[i % cabMats.Length], trailerMats[i % trailerMats.Length], _safetyYellowMaterial);
                truckRoot.position = Vector3.Lerp(pts[0], pts[1], r.startT);
                Vector3 initDir = (pts[1] - pts[0]).normalized;
                if (initDir.sqrMagnitude > 0.001f) truckRoot.rotation = Quaternion.LookRotation(initDir, Vector3.up);
                _trucks.Add(new ActiveTruck
                {
                    Root = truckRoot,
                    Waypoints = pts,
                    WaypointIndex = 1,
                    Speed = r.speed,
                    IsLoopingAmbient = true
                });
            }
        }

        private bool IsBlockedByTruckAhead(int selfIndex, Vector3 pos, Vector3 moveDir)
        {
            for (int j = 0; j < _trucks.Count; j++)
            {
                if (j == selfIndex || _trucks[j].Root == null) continue;
                Vector3 toOther = _trucks[j].Root.position - pos;
                toOther.y = 0f;
                float sqrDist = toOther.sqrMagnitude;
                if (sqrDist > 42.25f) continue; // > 6.5m away

                float forwardDot = Vector3.Dot(toOther, moveDir);
                if (forwardDot <= 0.5f) continue; // behind or beside
                float lateral = Vector3.Cross(moveDir, toOther).magnitude;
                if (lateral < 1.95f) return true; // directly ahead in same lane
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
                toTarget.y = 0f;
                float dist = toTarget.magnitude;

                if (dist <= 0.25f)
                {
                    t.Root.position = target;
                    if (t.PauseAtMiddle && !t.HasPaused && t.WaypointIndex == 2)
                    {
                        t.HasPaused = true;
                        t.PauseTimer = 2.0f; // Brief loading/unloading dwell parallel at dock curb
                    }

                    t.WaypointIndex++;
                    if (t.WaypointIndex >= t.Waypoints.Length)
                    {
                        if (t.IsLoopingAmbient)
                        {
                            t.Root.position = t.Waypoints[0];
                            t.WaypointIndex = 1;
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
                    continue; // Yield cleanly to truck ahead so vehicles never overlap
                }

                t.Root.position += dir * Mathf.Min(dist, t.Speed * dt);
                Quaternion desiredRot = Quaternion.LookRotation(dir, Vector3.up);
                t.Root.rotation = Quaternion.Slerp(t.Root.rotation, desiredRot, Mathf.Clamp01(dt * 8f));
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
