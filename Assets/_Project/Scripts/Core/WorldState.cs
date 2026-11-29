using System;

namespace Spy.Core
{
    /// <summary>Public things that happen in the city during a match. Everyone hears about these.</summary>
    [Flags]
    public enum WorldFlags : byte
    {
        None = 0,
        /// <summary>The VIP (Long Shot's target) is standing in the plaza.</summary>
        VipPresent = 1,
        /// <summary>Somebody blew the Museum vault.</summary>
        VaultBlown = 2,
        /// <summary>Somebody picked the Townhouse lock; its door stays open for everyone.</summary>
        TownhouseOpen = 4,
        /// <summary>Somebody cut the power: the city is dark.</summary>
        Blackout = 8,
    }

    /// <summary>
    /// The public world state. <see cref="Server"/> is the host's truth (set by the match referee);
    /// <see cref="Local"/> is what this machine has been told (set from the host's messages) and drives visuals.
    /// </summary>
    public static class WorldState
    {
        public static WorldFlags Server { get; set; }
        public static WorldFlags Local { get; private set; }
        /// <summary>Server time of the VIP's next arrival or departure (0 = none scheduled).</summary>
        public static double NextVipChange { get; private set; }
        /// <summary>Server time the lights come back on during a blackout (0 = no blackout).</summary>
        public static double BlackoutEndsAt { get; private set; }

        public static event Action Changed;

        public static bool HasLocal(WorldFlags flag) => flag != WorldFlags.None && (Local & flag) == flag;
        public static bool HasServer(WorldFlags flag) => flag != WorldFlags.None && (Server & flag) == flag;

        public static void SetLocal(WorldFlags flags, double nextVipChange, double blackoutEndsAt = 0)
        {
            Local = flags;
            NextVipChange = nextVipChange;
            BlackoutEndsAt = (flags & WorldFlags.Blackout) != 0 ? blackoutEndsAt : 0;
            Changed?.Invoke();
        }

        public static void Reset()
        {
            Server = WorldFlags.None;
            SetLocal(WorldFlags.None, 0);
        }
    }
}
