using System.Collections.Generic;
using UnityEngine;

namespace Spy.Map
{
    /// <summary>Where players appear when they join, and each spy's safehouse (respawn point) in a match.</summary>
    public class PlayerSpawnPoint : MonoBehaviour
    {
        static readonly List<PlayerSpawnPoint> Points = new();

        void OnEnable() => Points.Add(this);
        void OnDisable() => Points.Remove(this);

        public static int Count => Points.Count;

        public static IEnumerable<Vector2> Positions
        {
            get { foreach (var p in Points) yield return p.transform.position; }
        }

        public static Vector2 Get(int index) =>
            Points.Count == 0 ? Vector2.zero : (Vector2)Points[index % Points.Count].transform.position;

        void OnDrawGizmos()
        {
            Gizmos.color = Color.cyan;
            Gizmos.DrawWireSphere(transform.position, 0.4f);
        }
    }
}
