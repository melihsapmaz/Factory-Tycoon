using UnityEngine;

namespace FactoryTycoon.Grid
{
    /// <summary>
    /// Procedural low-poly 7-stage construction visual for a placed building.
    /// Uses official HEX palette URP materials until final 3D models replace placeholders.
    /// </summary>
    public sealed class BuildingConstructionVisual : MonoBehaviour
    {
        private GameObject _barriersGroup;
        private GameObject _foundationGroup;
        private GameObject _columnsGroup;
        private GameObject _wallsGroup;
        private GameObject _roofWindowsGroup;
        private GameObject _detailsGroup;

        public string InstanceId { get; private set; }

        public void Initialize(
            string instanceId,
            float width,
            float depth,
            float height,
            Material mainWallMat,
            Material concreteMat,
            Material anthraciteMat,
            Material safetyYellowMat,
            Material skylightMat,
            Material accentOrangeMat)
        {
            InstanceId = instanceId;

            // Ensure a single root BoxCollider for reliable click-to-inspect raycasting
            var rootCol = gameObject.AddComponent<BoxCollider>();
            rootCol.center = new Vector3(0f, height * 0.5f, 0f);
            rootCol.size = new Vector3(width, height, depth);

            // Stage 1: Perimeter safety barriers (0-15%, hidden on Completed)
            _barriersGroup = CreateGroup("Stage1_Barriers");
            float bw = width + 0.35f;
            float bd = depth + 0.35f;
            CreatePart(_barriersGroup.transform, "Barrier_N", new Vector3(0f, 0.35f, bd * 0.5f), new Vector3(bw, 0.7f, 0.12f), safetyYellowMat);
            CreatePart(_barriersGroup.transform, "Barrier_S", new Vector3(0f, 0.35f, -bd * 0.5f), new Vector3(bw, 0.7f, 0.12f), safetyYellowMat);
            CreatePart(_barriersGroup.transform, "Barrier_E", new Vector3(bw * 0.5f, 0.35f, 0f), new Vector3(0.12f, 0.7f, bd), safetyYellowMat);
            CreatePart(_barriersGroup.transform, "Barrier_W", new Vector3(-bw * 0.5f, 0.35f, 0f), new Vector3(0.12f, 0.7f, bd), safetyYellowMat);

            // Stage 2: Concrete foundation slab (15-30%)
            _foundationGroup = CreateGroup("Stage2_Foundation");
            CreatePart(_foundationGroup.transform, "FoundationPad", new Vector3(0f, 0.16f, 0f), new Vector3(width + 0.12f, 0.32f, depth + 0.12f), concreteMat);

            // Stage 3: Anthracite steel columns (30-50%)
            _columnsGroup = CreateGroup("Stage3_SteelColumns");
            float colH = height * 0.88f;
            float cx = width * 0.5f - 0.18f;
            float cz = depth * 0.5f - 0.18f;
            CreatePart(_columnsGroup.transform, "Col_NW", new Vector3(-cx, colH * 0.5f, cz), new Vector3(0.28f, colH, 0.28f), anthraciteMat);
            CreatePart(_columnsGroup.transform, "Col_NE", new Vector3(cx, colH * 0.5f, cz), new Vector3(0.28f, colH, 0.28f), anthraciteMat);
            CreatePart(_columnsGroup.transform, "Col_SW", new Vector3(-cx, colH * 0.5f, -cz), new Vector3(0.28f, colH, 0.28f), anthraciteMat);
            CreatePart(_columnsGroup.transform, "Col_SE", new Vector3(cx, colH * 0.5f, -cz), new Vector3(0.28f, colH, 0.28f), anthraciteMat);
            if (depth > width * 1.4f)
            {
                CreatePart(_columnsGroup.transform, "Col_MW", new Vector3(-cx, colH * 0.5f, 0f), new Vector3(0.26f, colH, 0.26f), anthraciteMat);
                CreatePart(_columnsGroup.transform, "Col_ME", new Vector3(cx, colH * 0.5f, 0f), new Vector3(0.26f, colH, 0.26f), anthraciteMat);
            }
            else if (width > depth * 1.4f)
            {
                CreatePart(_columnsGroup.transform, "Col_MN", new Vector3(0f, colH * 0.5f, cz), new Vector3(0.26f, colH, 0.26f), anthraciteMat);
                CreatePart(_columnsGroup.transform, "Col_MS", new Vector3(0f, colH * 0.5f, -cz), new Vector3(0.26f, colH, 0.26f), anthraciteMat);
            }

            // Stage 4: Outer walls (50-70%)
            _wallsGroup = CreateGroup("Stage4_Walls");
            float wallH = height * 0.84f;
            CreatePart(_wallsGroup.transform, "MainBody", new Vector3(0f, 0.32f + wallH * 0.5f, 0f), new Vector3(width - 0.1f, wallH, depth - 0.1f), mainWallMat);

            // Stage 5: Roof cap + skylights/windows (70-85%)
            _roofWindowsGroup = CreateGroup("Stage5_RoofAndWindows");
            float roofY = 0.32f + wallH + 0.14f;
            CreatePart(_roofWindowsGroup.transform, "RoofCap", new Vector3(0f, roofY, 0f), new Vector3(width + 0.08f, 0.28f, depth + 0.08f), anthraciteMat);
            CreatePart(_roofWindowsGroup.transform, "Skylight", new Vector3(0f, roofY + 0.16f, 0f), new Vector3(width * 0.45f, 0.08f, depth * 0.45f), skylightMat);

            // Stage 6: Rooftop HVAC / industrial details (85-95%)
            _detailsGroup = CreateGroup("Stage6_IndustrialDetails");
            float detailY = roofY + 0.38f;
            CreatePart(_detailsGroup.transform, "HVAC_Unit1", new Vector3(-width * 0.26f, detailY, -depth * 0.24f), new Vector3(0.85f, 0.5f, 0.85f), anthraciteMat);
            CreatePart(_detailsGroup.transform, "HVAC_Accent", new Vector3(width * 0.26f, detailY, depth * 0.24f), new Vector3(0.65f, 0.45f, 0.65f), accentOrangeMat);

            ApplyStage(ConstructionStage.Barriers);
        }

        public void ApplyStage(ConstructionStage stage)
        {
            int s = (int)stage;
            if (_barriersGroup != null) _barriersGroup.SetActive(stage != ConstructionStage.Completed && stage != ConstructionStage.ScaffoldingRemoval);
            if (_foundationGroup != null) _foundationGroup.SetActive(s >= (int)ConstructionStage.Foundation);
            if (_columnsGroup != null) _columnsGroup.SetActive(s >= (int)ConstructionStage.SteelColumns);
            if (_wallsGroup != null) _wallsGroup.SetActive(s >= (int)ConstructionStage.Walls);
            if (_roofWindowsGroup != null) _roofWindowsGroup.SetActive(s >= (int)ConstructionStage.RoofAndWindows);
            if (_detailsGroup != null) _detailsGroup.SetActive(s >= (int)ConstructionStage.IndustrialDetails);
        }

        private GameObject CreateGroup(string groupName)
        {
            var go = new GameObject(groupName);
            go.transform.SetParent(transform, false);
            return go;
        }

        private static void CreatePart(Transform parent, string partName, Vector3 localPos, Vector3 scale, Material mat)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = partName;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = scale;

            if (go.TryGetComponent<Collider>(out var col))
            {
                Destroy(col);
            }

            if (go.TryGetComponent<Renderer>(out var rend) && mat != null)
            {
                rend.sharedMaterial = mat;
            }
        }
    }
}
