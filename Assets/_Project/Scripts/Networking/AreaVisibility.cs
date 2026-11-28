using System.Collections.Generic;
using Spy.Map;
using Unity.Netcode;

namespace Spy.Networking
{
    /// <summary>
    /// Host-side interest management: each client only receives the networked objects in its own area
    /// (city or a specific interior). Saves bandwidth and means a modified client can't see inside
    /// buildings it isn't in.
    /// </summary>
    public static class AreaVisibility
    {
        static readonly List<AreaMember> Members = new();

        internal static void Register(AreaMember m)
        {
            if (!Members.Contains(m)) Members.Add(m);
        }

        internal static void Unregister(AreaMember m) => Members.Remove(m);

        /// <summary>Pure rule, unit tested: same area, or it's your own player.</summary>
        public static bool ShouldSee(int viewerArea, int objectArea, bool isViewersOwnPlayer, bool objectInTransit) =>
            isViewersOwnPlayer || (!objectInTransit && viewerArea == objectArea);

        /// <summary>The area a client's player is in (players that haven't spawned yet count as being in the city).</summary>
        public static int AreaOfClient(ulong clientId)
        {
            var nm = NetworkManager.Singleton;
            if (nm != null && nm.ConnectedClients.TryGetValue(clientId, out var c) && c.PlayerObject != null &&
                c.PlayerObject.TryGetComponent(out AreaMember m))
                return m.CurrentArea;
            return Area.City;
        }

        internal static bool ShouldSee(ulong clientId, AreaMember m) =>
            ShouldSee(AreaOfClient(clientId), m.CurrentArea, m.IsPlayerObjectOf(clientId), m.InTransit);

        /// <summary>Host: show/hide every tracked object for every remote client to match the rules.</summary>
        public static void Refresh()
        {
            var nm = NetworkManager.Singleton;
            if (nm == null || !nm.IsServer) return;

            foreach (var m in Members)
            {
                var obj = m.NetworkObject;
                if (obj == null || !obj.IsSpawned) continue;

                foreach (var clientId in nm.ConnectedClientsIds)
                {
                    // The host can't hide objects from itself (handled visually by AreaMember),
                    // and an owner always sees its own object.
                    if (clientId == NetworkManager.ServerClientId || clientId == obj.OwnerClientId) continue;

                    bool should = ShouldSee(clientId, m);
                    bool sees = obj.IsNetworkVisibleTo(clientId);
                    if (should && !sees) obj.NetworkShow(clientId);
                    else if (!should && sees) obj.NetworkHide(clientId);
                }
            }
        }
    }
}
