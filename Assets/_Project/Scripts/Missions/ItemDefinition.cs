using UnityEngine;

namespace Spy.Missions
{
    /// <summary>A kind of collectable item (e.g. Keycard). Copies of it are hidden in hiding spots each match.</summary>
    [CreateAssetMenu(menuName = "Spy/Item", fileName = "Item")]
    public class ItemDefinition : ScriptableObject
    {
        public string displayName = "Item";
        [Tooltip("Colour of the item's chip on the HUD until it has an icon.")]
        public Color color = Color.white;
    }
}
