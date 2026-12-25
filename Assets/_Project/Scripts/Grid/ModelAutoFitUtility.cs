using System.Collections.Generic;
using UnityEngine;

namespace FactoryTycoon.Grid
{
    /// <summary>
    /// Shared auto-fitting helper for real 3D .fbx / Prefab assets (Kenney, Synty, custom Blender).
    /// Strips nested colliders, aligns base flush to ground Y, and fits cleanly within target grid/world bounds
    /// without squashing or floating.
    /// </summary>
    public static class ModelAutoFitUtility
    {
        public static GameObject InstantiateFitToFootprint(
            GameObject prefab,
            Transform parent,
            string instanceName,
            float targetWidth,
            float targetDepth,
            float baseY,
            float yawDegrees = 0f,
            float heightScale = 1f,
            bool autoAlignLongAxis = true)
        {
            if (prefab == null) return null;

            var holder = new GameObject(instanceName);
            holder.transform.SetParent(parent, false);
            holder.transform.localPosition = new Vector3(0f, baseY, 0f);
            holder.transform.localRotation = Quaternion.identity;
            holder.transform.localScale = Vector3.one;

            var model = Object.Instantiate(prefab, holder.transform);
            model.name = prefab.name;
            model.transform.localPosition = Vector3.zero;
            model.transform.localRotation = Quaternion.Euler(0f, yawDegrees, 0f);
            model.transform.localScale = Vector3.one;

            StripAllColliders(model);

            if (!TryComputeLocalBounds(holder.transform, model, out var bounds))
            {
                return holder;
            }

            // If target footprint is noticeably rectangular and model's natural longer axis is perpendicular, rotate 90° so proportions stay crisp
            if (autoAlignLongAxis)
            {
                bool targetLongZ = targetDepth > targetWidth * 1.25f;
                bool targetLongX = targetWidth > targetDepth * 1.25f;
                bool modelLongZ = bounds.size.z > bounds.size.x * 1.15f;
                bool modelLongX = bounds.size.x > bounds.size.z * 1.15f;

                if ((targetLongZ && modelLongX) || (targetLongX && modelLongZ))
                {
                    model.transform.localRotation = Quaternion.Euler(0f, yawDegrees + 90f, 0f);
                    TryComputeLocalBounds(holder.transform, model, out bounds);
                }
            }

            float bx = Mathf.Max(0.01f, bounds.size.x);
            float by = Mathf.Max(0.01f, bounds.size.y);
            float bz = Mathf.Max(0.01f, bounds.size.z);

            float sx = targetWidth / bx;
            float sz = targetDepth / bz;
            // Keep height natural (weighted average of X/Z scales) so windows & roofs never stretch awkwardly
            float sy = Mathf.Lerp(Mathf.Min(sx, sz), (sx + sz) * 0.5f, 0.45f) * Mathf.Clamp(heightScale, 0.5f, 2.0f);

            // Apply scale on holder pivot after centering model horizontally & grounding its bottom at local Y = 0
            Vector3 centerOffset = new Vector3(-bounds.center.x, -bounds.min.y, -bounds.center.z);
            model.transform.localPosition = centerOffset;
            holder.transform.localScale = new Vector3(sx, sy, sz);

            return holder;
        }

        public static GameObject InstantiateUniformHeight(
            GameObject prefab,
            Transform parent,
            string instanceName,
            Vector3 localPosition,
            float targetHeight,
            float yawDegrees = 0f)
        {
            if (prefab == null) return null;

            var holder = new GameObject(instanceName);
            holder.transform.SetParent(parent, false);
            holder.transform.localPosition = localPosition;
            holder.transform.localRotation = Quaternion.Euler(0f, yawDegrees, 0f);
            holder.transform.localScale = Vector3.one;

            var model = Object.Instantiate(prefab, holder.transform);
            model.name = prefab.name;
            model.transform.localPosition = Vector3.zero;
            model.transform.localRotation = Quaternion.identity;
            model.transform.localScale = Vector3.one;

            StripAllColliders(model);

            if (TryComputeLocalBounds(holder.transform, model, out var bounds))
            {
                float s = targetHeight / Mathf.Max(0.01f, bounds.size.y);
                model.transform.localPosition = new Vector3(-bounds.center.x, -bounds.min.y, -bounds.center.z);
                holder.transform.localScale = Vector3.one * s;
            }

            return holder;
        }

        /// <summary>
        /// Uniformly scales a model so it fits completely inside (maxWidth, maxHeight, maxDepth)
        /// without flat wide props (like solar panels or containers) ever blowing up horizontally.
        /// </summary>
        public static GameObject InstantiateFitWithinBox(
            GameObject prefab,
            Transform parent,
            string instanceName,
            Vector3 localPosition,
            float maxWidth,
            float maxHeight,
            float maxDepth,
            float yawDegrees = 0f)
        {
            if (prefab == null) return null;

            var holder = new GameObject(instanceName);
            holder.transform.SetParent(parent, false);
            holder.transform.localPosition = localPosition;
            holder.transform.localRotation = Quaternion.Euler(0f, yawDegrees, 0f);
            holder.transform.localScale = Vector3.one;

            var model = Object.Instantiate(prefab, holder.transform);
            model.name = prefab.name;
            model.transform.localPosition = Vector3.zero;
            model.transform.localRotation = Quaternion.identity;
            model.transform.localScale = Vector3.one;

            StripAllColliders(model);

            if (TryComputeLocalBounds(holder.transform, model, out var bounds))
            {
                float sx = maxWidth / Mathf.Max(0.01f, bounds.size.x);
                float sy = maxHeight / Mathf.Max(0.01f, bounds.size.y);
                float sz = maxDepth / Mathf.Max(0.01f, bounds.size.z);
                float s = Mathf.Min(sx, Mathf.Min(sy, sz));
                model.transform.localPosition = new Vector3(-bounds.center.x, -bounds.min.y, -bounds.center.z);
                holder.transform.localScale = Vector3.one * s;
            }

            return holder;
        }

        /// <summary>
        /// Preserves the prefab's XZ origin (ideal for poles/streetlamps whose base is at 0,0 while an arm overhangs).
        /// </summary>
        public static GameObject InstantiateGroundedAtOrigin(
            GameObject prefab,
            Transform parent,
            string instanceName,
            Vector3 localPosition,
            float targetHeight,
            float yawDegrees = 0f)
        {
            if (prefab == null) return null;

            var holder = new GameObject(instanceName);
            holder.transform.SetParent(parent, false);
            holder.transform.localPosition = localPosition;
            holder.transform.localRotation = Quaternion.Euler(0f, yawDegrees, 0f);
            holder.transform.localScale = Vector3.one;

            var model = Object.Instantiate(prefab, holder.transform);
            model.name = prefab.name;
            model.transform.localPosition = Vector3.zero;
            model.transform.localRotation = Quaternion.identity;
            model.transform.localScale = Vector3.one;

            StripAllColliders(model);

            if (TryComputeLocalBounds(holder.transform, model, out var bounds))
            {
                float s = targetHeight / Mathf.Max(0.01f, bounds.size.y);
                model.transform.localPosition = new Vector3(0f, -bounds.min.y, 0f);
                holder.transform.localScale = Vector3.one * s;
            }

            return holder;
        }

        public static GameObject InstantiateVehicleFitLength(
            GameObject prefab,
            Transform parent,
            string instanceName,
            float targetLengthZ,
            float yawOffset = 0f)
        {
            if (prefab == null) return null;

            var holder = new GameObject(instanceName);
            holder.transform.SetParent(parent, false);
            holder.transform.localPosition = Vector3.zero;
            holder.transform.localRotation = Quaternion.identity;
            holder.transform.localScale = Vector3.one;

            var model = Object.Instantiate(prefab, holder.transform);
            model.name = prefab.name;
            model.transform.localPosition = Vector3.zero;
            model.transform.localRotation = Quaternion.Euler(0f, yawOffset, 0f);
            model.transform.localScale = Vector3.one;

            StripAllColliders(model);

            if (TryComputeLocalBounds(holder.transform, model, out var bounds))
            {
                float longest = Mathf.Max(0.01f, Mathf.Max(bounds.size.z, bounds.size.x));
                float s = targetLengthZ / longest;
                model.transform.localPosition = new Vector3(-bounds.center.x, -bounds.min.y, -bounds.center.z);
                holder.transform.localScale = Vector3.one * s;
            }

            return holder;
        }

        public static void StripAllColliders(GameObject root)
        {
            if (root == null) return;
            var cols = root.GetComponentsInChildren<Collider>(true);
            for (int i = 0; i < cols.Length; i++)
            {
                if (Application.isPlaying) Object.Destroy(cols[i]);
                else Object.DestroyImmediate(cols[i]);
            }
        }

        /// <summary>
        /// Applies a cached, GPU-instanced URP Lit color tint across all renderers under root.
        /// Keyed by paletteId (not Color32) so bright >1.0 channel boosts stay intact without clamping,
        /// keeping SRP Batcher & GPU Instancing 100% active.
        /// </summary>
        public static void ApplyCachedColorTint(
            GameObject root,
            Color tint,
            int paletteId,
            Dictionary<(Material source, int paletteId), Material> cache)
        {
            if (root == null || cache == null) return;

            bool isIdentity = paletteId < 0;

            var renderers = root.GetComponentsInChildren<Renderer>(true);
            for (int i = 0; i < renderers.Length; i++)
            {
                var r = renderers[i];
                if (r == null) continue;
                var srcMats = r.sharedMaterials;
                if (srcMats == null || srcMats.Length == 0) continue;

                if (isIdentity)
                {
                    for (int m = 0; m < srcMats.Length; m++)
                    {
                        if (srcMats[m] != null) srcMats[m].enableInstancing = true;
                    }
                    continue;
                }

                var dstMats = new Material[srcMats.Length];
                for (int m = 0; m < srcMats.Length; m++)
                {
                    var src = srcMats[m];
                    if (src == null) continue;

                    var key = (src, paletteId);
                    if (!cache.TryGetValue(key, out var tinted) || tinted == null)
                    {
                        tinted = new Material(src);
                        tinted.name = $"{src.name}_Palette_{paletteId}";
                        tinted.enableInstancing = true;
                        if (tinted.HasProperty("_BaseColor"))
                        {
                            tinted.SetColor("_BaseColor", tinted.GetColor("_BaseColor") * tint);
                        }
                        else if (tinted.HasProperty("_Color"))
                        {
                            tinted.color *= tint;
                        }
                        cache[key] = tinted;
                    }
                    dstMats[m] = tinted;
                }

                r.sharedMaterials = dstMats;
            }
        }

        public static bool TryComputeLocalBounds(Transform referenceSpace, GameObject root, out Bounds localBounds)
        {
            localBounds = default;
            var renderers = root.GetComponentsInChildren<Renderer>(true);
            bool hasAny = false;

            for (int i = 0; i < renderers.Length; i++)
            {
                var r = renderers[i];
                if (r == null) continue;
                var mf = r.GetComponent<MeshFilter>();
                if (mf == null || mf.sharedMesh == null) continue;

                Bounds meshB = mf.sharedMesh.bounds;
                Matrix4x4 toRef = referenceSpace.worldToLocalMatrix * r.transform.localToWorldMatrix;

                Vector3 c = meshB.center;
                Vector3 e = meshB.extents;
                for (int dx = -1; dx <= 1; dx += 2)
                {
                    for (int dy = -1; dy <= 1; dy += 2)
                    {
                        for (int dz = -1; dz <= 1; dz += 2)
                        {
                            Vector3 corner = toRef.MultiplyPoint3x4(c + new Vector3(e.x * dx, e.y * dy, e.z * dz));
                            if (!hasAny)
                            {
                                localBounds = new Bounds(corner, Vector3.zero);
                                hasAny = true;
                            }
                            else
                            {
                                localBounds.Encapsulate(corner);
                            }
                        }
                    }
                }
            }

            return hasAny;
        }
    }
}
