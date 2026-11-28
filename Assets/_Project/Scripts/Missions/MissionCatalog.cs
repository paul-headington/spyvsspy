using System;
using UnityEngine;

namespace Spy.Missions
{
    /// <summary>
    /// Every item and mission available in a match. Items and missions are referred to over the network by their
    /// index in these arrays, so host and clients must share the same catalog asset.
    /// </summary>
    [CreateAssetMenu(menuName = "Spy/Mission Catalog", fileName = "MissionCatalog")]
    public class MissionCatalog : ScriptableObject
    {
        public ItemDefinition[] items = new ItemDefinition[0];
        public MissionDefinition[] missions = new MissionDefinition[0];

        public int IndexOf(ItemDefinition item) => Array.IndexOf(items, item);

        public ItemDefinition Item(int index) => index >= 0 && index < items.Length ? items[index] : null;
        public MissionDefinition Mission(int index) => index >= 0 && index < missions.Length ? missions[index] : null;

        public string ItemName(int index) => Item(index) != null ? Item(index).displayName : $"Item {index}";

        /// <summary>A mission's items as catalog indices.</summary>
        public int[] ItemsOf(int missionIndex)
        {
            var m = Mission(missionIndex);
            if (m == null) return new int[0];
            var result = new int[m.items.Length];
            for (int i = 0; i < result.Length; i++) result[i] = IndexOf(m.items[i]);
            return result;
        }
    }
}
