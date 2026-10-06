using UnityEngine;

namespace Mayday
{
    // A Resources-backed reference asset includes the art in player builds while
    // keeping the gameplay item enum, network messages and save data unchanged.
    [CreateAssetMenu(menuName = "MAYDAY/Gameplay Prop Library", fileName = "GameplayProps")]
    public sealed class MaydayPropLibrary : ScriptableObject
    {
        public const string ResourcePath = "MAYDAY/GameplayProps";
        public GameObject[] itemPrefabs = new GameObject[9];
        public GameObject repairHammer;
        public GameObject[] repairKitPrefabs = new GameObject[5];
        // UI slots, not ItemKind: materials 0..2 and repair systems 3..7.
        public Texture2D[] craftingIcons = new Texture2D[8];

        static MaydayPropLibrary current;
        public static MaydayPropLibrary Current => Load();
        public static MaydayPropLibrary Load()
        {
            if (!current) current = Resources.Load<MaydayPropLibrary>(ResourcePath);
            return current;
        }

        public static Texture2D Icon(int slot)
        {
            var library = Current;
            return library && library.craftingIcons != null && slot >= 0 && slot < library.craftingIcons.Length
                ? library.craftingIcons[slot] : null;
        }

        public static GameObject HammerPrefab
        {
            get { var library = Current; return library ? library.repairHammer : null; }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetCache() { current = null; }
    }
}
