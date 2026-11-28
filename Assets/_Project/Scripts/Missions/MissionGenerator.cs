using System.Collections.Generic;
using System.Linq;

namespace Spy.Missions
{
    /// <summary>
    /// Pure match-setup rules (no Unity dependencies, unit tested):
    /// which missions to deal, and how many copies of each item to hide.
    /// </summary>
    public static class MissionGenerator
    {
        /// <summary>
        /// Picks one mission per player. Missions are distinct while there are enough of them, and with two or more
        /// players every picked mission shares at least one item with another picked mission, so every spy has a
        /// rival for something.
        /// </summary>
        public static int[] PickMissions(IReadOnlyList<int[]> missionItems, int players, System.Random rng)
        {
            if (players <= 0 || missionItems.Count == 0) return new int[0];

            bool Shares(int a, int b) => missionItems[a].Intersect(missionItems[b]).Any();

            int[] best = null;
            for (int attempt = 0; attempt < 200; attempt++)
            {
                // Build the deal one mission at a time: while some picked mission has no rival yet, prefer a mission
                // that shares with it; otherwise prefer one that shares with anything already picked.
                var picks = new List<int>();
                var pool = new List<int>();
                while (picks.Count < players)
                {
                    if (pool.Count == 0) pool.AddRange(Enumerable.Range(0, missionItems.Count).OrderBy(_ => rng.Next()));
                    var lonely = picks.Where(a => !picks.Any(b => b != a && Shares(a, b))).ToList();
                    int choice = First(pool, c => lonely.Any(l => Shares(c, l)));
                    if (choice < 0 && lonely.Count == 0 && picks.Count > 0 && players - picks.Count == 1)
                        choice = First(pool, c => picks.Any(p => Shares(c, p))); // the last spy needs a rival too
                    if (choice < 0) choice = pool[0];
                    pool.Remove(choice);
                    picks.Add(choice);
                }
                best = picks.ToArray();
                if (EverySpyHasARival(missionItems, best)) break;
            }
            return best;
        }

        static int First(List<int> list, System.Func<int, bool> match)
        {
            foreach (var x in list) if (match(x)) return x;
            return -1;
        }

        /// <summary>True when each pick shares an item with at least one other pick (always true for a single player).</summary>
        public static bool EverySpyHasARival(IReadOnlyList<int[]> missionItems, int[] picks)
        {
            if (picks.Length < 2) return true;
            for (int a = 0; a < picks.Length; a++)
            {
                bool shares = false;
                for (int b = 0; b < picks.Length && !shares; b++)
                    if (a != b && missionItems[picks[a]].Intersect(missionItems[picks[b]]).Any()) shares = true;
                if (!shares) return false;
            }
            return true;
        }

        /// <summary>
        /// Copies of each item to hide: one per item nobody else needs; for a contested item, one fewer than the
        /// number of spies needing it, so somebody always loses the race for the first copy. (A fresh copy turns up
        /// after one is delivered, so nobody is locked out of winning.)
        /// </summary>
        public static Dictionary<int, int> CopiesNeeded(IEnumerable<int[]> pickedMissionItems)
        {
            var needers = new Dictionary<int, int>();
            foreach (var items in pickedMissionItems)
            foreach (var item in items.Distinct())
                needers[item] = needers.TryGetValue(item, out var n) ? n + 1 : 1;
            return needers.ToDictionary(kv => kv.Key, kv => kv.Value > 1 ? kv.Value - 1 : 1);
        }
    }
}
