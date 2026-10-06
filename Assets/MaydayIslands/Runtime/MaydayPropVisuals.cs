using UnityEngine;

namespace Mayday
{
    public static class MaydayPropVisuals
    {
        public const string VisualName = "MAYDAY Item Visual";

        public static MaydayPropVisualBinding Binding(WorldItem item)
        {
            if (!item) return null;
            foreach (Transform child in item.transform)
            {
                var binding = child.GetComponent<MaydayPropVisualBinding>();
                // activeSelf allows fitting inactive/consumed scene items, while
                // excluding an obsolete binding awaiting delayed destruction.
                if (binding && binding.enabled && child.gameObject.activeSelf) return binding;
            }
            return null;
        }

        public static bool Apply(WorldItem item)
        {
            if (!item) return false;
            var library = MaydayPropLibrary.Current;
            int index = (int)item.kind;
            if (!library || library.itemPrefabs == null || index < 0 || index >= library.itemPrefabs.Length) return false;
            GameObject prefab = library.itemPrefabs[index];
            // Tool stays an unbound legacy kind; the independent repair hammer
            // is spawned by the repair-motion component, not as a world item.
            if (!prefab || item.kind == ItemKind.Tool) return false;
            var existing = Binding(item);
            if (existing && existing.sourcePrefab == prefab && existing.kind == item.kind)
            {
                EnsureRootCollider(item);
                DisableChildColliders(item);
                item.FitCollider();
                return true;
            }

            // Prepare the new instance before hiding the old art. None of the
            // item's root identity, state, parent, transform or collider is replaced.
            var visual = new GameObject(VisualName);
            visual.transform.SetParent(item.transform, false);
            visual.layer = item.gameObject.layer;
            var binding = visual.AddComponent<MaydayPropVisualBinding>();
            binding.sourcePrefab = prefab; binding.kind = item.kind;
            GameObject instance;
#if UNITY_EDITOR
            if (!Application.isPlaying)
                instance = (GameObject)UnityEditor.PrefabUtility.InstantiatePrefab(prefab, visual.transform);
            else
#endif
                instance = Object.Instantiate(prefab, visual.transform, false);
            if (!instance)
            {
                DestroyObject(visual);
                return false;
            }
            instance.name = prefab.name;
            instance.transform.localPosition = Vector3.zero;
            instance.transform.localRotation = Quaternion.identity;
            instance.transform.localScale = Vector3.one;
            instance.SetActive(true);

            foreach (Renderer renderer in item.GetComponentsInChildren<Renderer>(true))
                if (!renderer.transform.IsChildOf(visual.transform)) renderer.enabled = false;
            if (existing)
            {
                existing.enabled = false;
                existing.gameObject.SetActive(false);
                DestroyObject(existing.gameObject);
            }
            EnsureRootCollider(item);
            DisableChildColliders(item);
            item.FitCollider();
            return true;
        }

        static void EnsureRootCollider(WorldItem item)
        {
            var rootCollider = item.GetComponent<BoxCollider>();
            if (!rootCollider) rootCollider = item.gameObject.AddComponent<BoxCollider>();
            foreach (Collider collider in item.GetComponents<Collider>())
            {
                if (collider == rootCollider) continue;
                collider.enabled = false;
                DestroyObject(collider);
            }
        }

        static void DisableChildColliders(WorldItem item)
        {
            foreach (Collider collider in item.GetComponentsInChildren<Collider>(true))
            {
                if (collider.transform == item.transform) continue;
                // Disable immediately: Destroy is deferred during Play Mode,
                // and held-item collision is controlled only at the item root.
                collider.enabled = false;
                DestroyObject(collider);
            }
        }

        static void DestroyObject(Object value)
        {
            if (Application.isPlaying) Object.Destroy(value);
            else Object.DestroyImmediate(value);
        }
    }
}
