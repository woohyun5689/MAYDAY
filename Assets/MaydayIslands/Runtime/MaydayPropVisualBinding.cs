using UnityEngine;

namespace Mayday
{
    // Serialized provenance on the visual child, never a second WorldItem.
    [DisallowMultipleComponent]
    public sealed class MaydayPropVisualBinding : MonoBehaviour
    {
        public GameObject sourcePrefab;
        public ItemKind kind;
        public int version = 1;
    }
}
