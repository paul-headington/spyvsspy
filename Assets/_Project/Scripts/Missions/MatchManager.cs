using System.Collections.Generic;
using System.Linq;
using Spy.Core;
using Spy.Items;
using Spy.Networking;
using Spy.Player;
using Unity.Netcode;
using UnityEngine;

namespace Spy.Missions
{
    /// <summary>
    /// Host-side referee for a match: Lobby → Briefing → Hunt → Results → Lobby.
    ///
    /// Deals each spy a secret mission and drop point, hides item copies in hiding spots, times and resolves searches
    /// and mission steps, runs the public world events (the VIP's visits to the plaza, the vault blowing, the
    /// blackout, the Townhouse lock) and decides the winner. Everything here exists only on the host; players hear
    /// about their own share through <see cref="PlayerMission"/>'s owner-only RPCs.
    /// </summary>
    public class MatchManager : MonoBehaviour
    {
        public static MatchManager Instance { get; private set; }

        [SerializeField] MissionCatalog catalog;
        [Header("Phases")]
        [SerializeField] float briefingSeconds = 8f;
        [SerializeField] float huntMinutes = 12f;
        [SerializeField] float resultsSeconds = 15f;
        [Header("Actions")]
        [SerializeField] float searchSeconds = 2f;
        [Tooltip("Delay before a fresh copy of a contested item turns up after one is used.")]
        [SerializeField] float respawnSeconds = 20f;
        [Header("World events")]
        [Tooltip("Seconds into the hunt when the VIP first stands in the plaza.")]
        [SerializeField] float vipFirstAt = 90f;
        [SerializeField] float vipEvery = 180f;
        [SerializeField] float vipStays = 60f;
        [SerializeField] float blackoutSeconds = 60f;
        [Tooltip("Seconds between planting the bomb and the bang.")]
        [SerializeField] float fuseSeconds = 5f;

        public MissionCatalog Catalog => catalog;
        public MatchPhase Phase { get; private set; } = MatchPhase.Lobby;
        public double PhaseEndsAt { get; private set; }
        public WorldFlags World { get; private set; }

        // Tuning hooks (tests shorten everything).
        public float SearchSeconds { get => searchSeconds; set => searchSeconds = value; }
        public float BriefingSeconds { get => briefingSeconds; set => briefingSeconds = value; }
        public float RespawnSeconds { get => respawnSeconds; set => respawnSeconds = value; }
        /// <summary>Multiplies every step's duration and the bomb fuse.</summary>
        public float ActionTimeScale { get; set; } = 1f;
        public void SetVipTimetable(float firstAt, float every, float stays) { vipFirstAt = firstAt; vipEvery = every; vipStays = stays; }
        /// <summary>Seed for dealing and hiding (0 = random).</summary>
        public int Seed { get; set; }
        /// <summary>Deal this mission index to everyone (-1 = deal normally). For tests.</summary>
        public int ForceMission { get; set; } = -1;

        class SpyState
        {
            public PlayerMission Player;
            public int Mission = -1;
            public int DropPoint = -1;
            public int[] Needs = new int[0];
            public List<MissionStep> Steps = new();
            public int StepIndex;
            public readonly List<int> Carried = new();
            public readonly HashSet<int> Used = new();
            public readonly List<string> Made = new();
            public Activity Busy;
            public int BusySpot = -1;
            public double BusyEndsAt;
            public MissionStep Current => StepIndex < Steps.Count ? Steps[StepIndex] : null;
            public bool StillNeeds(int item) => Needs.Contains(item) && !Used.Contains(item);
        }

        readonly Dictionary<ulong, SpyState> _spies = new();
        readonly Dictionary<int, int> _spotItems = new();               // hiding spot id → item index
        readonly List<(double at, int item)> _respawns = new();
        double _huntStartedAt, _blackoutEndsAt, _bangAt;
        System.Random _rng = new();

        NetworkManager Net => NetworkManager.Singleton;
        bool IsHost => Net != null && Net.IsServer;
        double Now => Net.ServerTime.Time;

        void Awake()
        {
            Instance = this;
            WorldState.Reset();
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        // ---------- Queries (host) ----------

        public int ItemIn(int spotId) => _spotItems.TryGetValue(spotId, out var item) ? item : -1;
        public IEnumerable<int> SpotsHolding(int item) => _spotItems.Where(kv => kv.Value == item).Select(kv => kv.Key);
        public int MissionOf(PlayerMission p) => Spy(p)?.Mission ?? -1;
        public int DropPointOf(PlayerMission p) => Spy(p)?.DropPoint ?? -1;
        public int StepIndexOf(PlayerMission p) => Spy(p)?.StepIndex ?? 0;
        public IReadOnlyList<int> CarriedBy(PlayerMission p) => Spy(p)?.Carried ?? new List<int>();
        public IReadOnlyList<string> MadeBy(PlayerMission p) => Spy(p)?.Made ?? new List<string>();
        public bool IsBusy(PlayerMission p) => (Spy(p)?.Busy ?? Activity.None) != Activity.None;

        SpyState Spy(PlayerMission p) => p != null && _spies.TryGetValue(p.OwnerClientId, out var s) ? s : null;

        // ---------- Players coming and going ----------

        internal void ServerPlayerJoined(PlayerMission p)
        {
            // Late joiners watch the current match and play the next one.
            p.PhaseRpc(Phase, PhaseEndsAt);
            p.WorldRpc(World, NextVipChange());
            if (Phase != MatchPhase.Lobby) p.MessageRpc("A match is under way. You'll join the next one.");
        }

        internal void ServerPlayerLeft(PlayerMission p)
        {
            if (!_spies.TryGetValue(p.OwnerClientId, out var spy)) return;
            _spies.Remove(p.OwnerClientId);
            // Whatever they carried goes back into hiding, so nobody is locked out.
            foreach (var item in spy.Carried) Hide(item);
            SendStateToAll();
        }

        // ---------- Phases ----------

        /// <summary>Host: deal missions to everyone connected and start the briefing.</summary>
        public bool ServerStartMatch(out string error)
        {
            error = null;
            if (!IsHost) { error = "Only the host can start a match."; return false; }
            if (Phase != MatchPhase.Lobby) { error = "A match is already running."; return false; }
            if (catalog == null || catalog.missions.Length == 0) { error = "No missions in the catalog."; return false; }

            var players = FindPlayers();
            if (players.Count == 0) { error = "No players."; return false; }
            var dropPoints = DropPoint.All.Select(d => d.Id).OrderBy(id => id).ToList();
            if (dropPoints.Count == 0) { error = "The map has no drop points."; return false; }

            _rng = Seed != 0 ? new System.Random(Seed) : new System.Random();
            _spies.Clear();
            _spotItems.Clear();
            _respawns.Clear();
            SetWorld(WorldFlags.None);

            var missionItems = Enumerable.Range(0, catalog.missions.Length).Select(catalog.ItemsOf).ToList();
            var picks = ForceMission >= 0
                ? Enumerable.Repeat(ForceMission, players.Count).ToArray()
                : MissionGenerator.PickMissions(missionItems, players.Count, _rng);
            var drops = dropPoints.OrderBy(_ => _rng.Next()).ToList();
            for (int i = 0; i < players.Count; i++)
            {
                _spies[players[i].OwnerClientId] = new SpyState
                {
                    Player = players[i],
                    Mission = picks[i],
                    Needs = missionItems[picks[i]],
                    Steps = catalog.Mission(picks[i]).steps,
                    DropPoint = drops[i % drops.Count],
                };
            }

            foreach (var kv in MissionGenerator.CopiesNeeded(_spies.Values.Select(s => s.Needs)))
                for (int c = 0; c < kv.Value; c++) Hide(kv.Key);

            SetPhase(MatchPhase.Briefing, briefingSeconds);
            SendStateToAll();
            Debug.Log($"[Match] Started: {players.Count} spies, {_spotItems.Count} items hidden in {HidingSpot.All.Count} spots");
            return true;
        }

        void SetPhase(MatchPhase phase, float seconds)
        {
            Phase = phase;
            PhaseEndsAt = seconds > 0 ? Now + seconds : 0;
            if (phase == MatchPhase.Hunt) _huntStartedAt = Now;
            foreach (var p in FindPlayers()) p.PhaseRpc(Phase, PhaseEndsAt);
        }

        void Update()
        {
            if (!IsHost || Phase == MatchPhase.Lobby) return;

            if (PhaseEndsAt > 0 && Now >= PhaseEndsAt)
            {
                switch (Phase)
                {
                    case MatchPhase.Briefing: SetPhase(MatchPhase.Hunt, huntMinutes * 60f); break;
                    case MatchPhase.Hunt: EndOnTime(); break;
                    case MatchPhase.Results: ServerReturnToLobby(); break;
                }
                return;
            }

            if (Phase != MatchPhase.Hunt) return;

            UpdateWorldEvents();

            foreach (var spy in _spies.Values.ToList())
            {
                if (Phase != MatchPhase.Hunt) break;           // a step just won the match
                if (spy.Busy == Activity.None || Now < spy.BusyEndsAt) continue;
                if (spy.Busy == Activity.Searching) FinishSearch(spy); else FinishStep(spy);
            }

            for (int i = _respawns.Count - 1; i >= 0; i--)
            {
                if (Now < _respawns[i].at) continue;
                int item = _respawns[i].item;
                _respawns.RemoveAt(i);
                Hide(item);
                SendStateToAll();
            }
        }

        public void ServerReturnToLobby()
        {
            if (!IsHost) return;
            foreach (var spy in _spies.Values) SetBusy(spy, Activity.None, -1, 0);
            _spies.Clear();
            _spotItems.Clear();
            _respawns.Clear();
            _bangAt = 0;
            SetWorld(WorldFlags.None);
            SetPhase(MatchPhase.Lobby, 0);
        }

        void EndOnTime()
        {
            // Furthest through their mission wins; then most items found; a full tie is a draw.
            int Score(SpyState s) => s.Carried.Count + s.Used.Count;
            var ranked = _spies.Values.OrderByDescending(s => s.StepIndex).ThenByDescending(Score).ToList();
            bool draw = ranked.Count == 0 || (ranked.Count > 1 &&
                        ranked[0].StepIndex == ranked[1].StepIndex && Score(ranked[0]) == Score(ranked[1]));
            EndMatch(draw ? null : ranked[0], draw ? "Time's up: it's a draw." : "Time's up: furthest through their mission.");
        }

        void EndMatch(SpyState winner, string reason)
        {
            foreach (var spy in _spies.Values) SetBusy(spy, Activity.None, -1, 0);
            SetPhase(MatchPhase.Results, resultsSeconds);
            string name = winner != null ? NameOf(winner.Player) : "Nobody";
            foreach (var p in FindPlayers()) p.ResultsRpc(name, winner != null && p == winner.Player, reason);
            Debug.Log($"[Match] Over: {name} ({reason})");
        }

        // ---------- World events ----------

        void SetWorld(WorldFlags flags)
        {
            World = flags;
            WorldState.Server = flags;
            double next = NextVipChange();
            foreach (var p in FindPlayers()) p.WorldRpc(flags, next);
        }

        void Raise(WorldFlags flag, bool on)
        {
            var flags = on ? World | flag : World & ~flag;
            if (flags != World) SetWorld(flags);
        }

        bool VipPresentAt(double t) =>
            t >= vipFirstAt && vipStays > 0 && ((t - vipFirstAt) % Mathf.Max(vipEvery, 0.01f)) < vipStays;

        /// <summary>Server time of the VIP's next arrival or departure.</summary>
        double NextVipChange()
        {
            if (Phase != MatchPhase.Hunt) return 0;
            double t = Now - _huntStartedAt;
            if (t < vipFirstAt) return _huntStartedAt + vipFirstAt;
            double every = Mathf.Max(vipEvery, 0.01f);
            double cycleStart = vipFirstAt + System.Math.Floor((t - vipFirstAt) / every) * every;
            return _huntStartedAt + (VipPresentAt(t) ? cycleStart + vipStays : cycleStart + every);
        }

        void UpdateWorldEvents()
        {
            bool vip = VipPresentAt(Now - _huntStartedAt);
            if (vip != WorldState.HasServer(WorldFlags.VipPresent)) Raise(WorldFlags.VipPresent, vip);

            if (WorldState.HasServer(WorldFlags.Blackout) && Now >= _blackoutEndsAt)
            {
                Raise(WorldFlags.Blackout, false);
                Broadcast("The lights are back on.");
            }

            if (_bangAt > 0 && Now >= _bangAt)
            {
                _bangAt = 0;
                Raise(WorldFlags.VaultBlown, true);
                Broadcast("BOOM! An explosion at the Museum!");
            }
        }

        void Trigger(WorldFlags flag)
        {
            switch (flag)
            {
                case WorldFlags.VaultBlown:
                    _bangAt = Now + fuseSeconds * ActionTimeScale;
                    break;
                case WorldFlags.Blackout:
                    _blackoutEndsAt = Now + blackoutSeconds;
                    Raise(WorldFlags.Blackout, true);
                    Broadcast("The power's gone out across the city!");
                    break;
                case WorldFlags.None:
                    break;
                default:
                    Raise(flag, true);
                    break;
            }
        }

        // ---------- Searching ----------

        /// <summary>Host: validate and begin a timed search of a hiding spot.</summary>
        public bool ServerTryStartSearch(PlayerMission p, int spotId, out string error)
        {
            error = null;
            if (Phase != MatchPhase.Hunt) { error = Phase == MatchPhase.Briefing ? "Wait for the briefing to end." : "No match running."; return false; }
            var spy = Spy(p);
            if (spy == null) { error = "You're not in this match."; return false; }
            if (spy.Busy != Activity.None) { error = "You're already busy."; return false; }
            var spot = HidingSpot.Get(spotId);
            if (spot == null) { error = "Nothing to search there."; return false; }
            if (!InReach(p, spot.AreaId, spot.Position, HidingSpot.UseRange)) { error = "Too far away to search that."; return false; }

            SetBusy(spy, Activity.Searching, spotId, Now + searchSeconds);
            return true;
        }

        public void ServerCancel(PlayerMission p, string why)
        {
            var spy = Spy(p);
            if (spy == null || spy.Busy == Activity.None) return;
            SetBusy(spy, Activity.None, -1, 0);
            p.MessageRpc(why);
            Debug.Log($"[Match] {NameOf(p)} stopped: {why}");
        }

        void SetBusy(SpyState spy, Activity what, int spotId, double endsAt)
        {
            spy.Busy = what;
            spy.BusySpot = spotId;
            spy.BusyEndsAt = endsAt;
            if (spy.Player == null || !spy.Player.IsSpawned) return;
            spy.Player.PublicActivity.Value = what;
            spy.Player.BusyRpc(what, spotId, what != Activity.None ? Now : 0, endsAt);
        }

        void FinishSearch(SpyState spy)
        {
            var spot = HidingSpot.Get(spy.BusySpot);
            var p = spy.Player;
            if (spot == null || !InReach(p, spot.AreaId, spot.Position, HidingSpot.UseRange))
            {
                ServerCancel(p, "You moved away before you finished searching.");
                return;
            }

            int spotId = spy.BusySpot;
            SetBusy(spy, Activity.None, -1, 0);
            int item = ItemIn(spotId);
            if (item < 0) { p.MessageRpc($"Nothing in the {spot.Label}."); return; }

            string name = catalog.ItemName(item);
            if (!spy.StillNeeds(item)) { p.MessageRpc($"{name} in the {spot.Label}. Not something you need, so you leave it."); return; }
            if (spy.Carried.Contains(item)) { p.MessageRpc($"Another {name} in the {spot.Label}. You already have one."); return; }

            _spotItems.Remove(spotId);
            spy.Carried.Add(item);
            p.MessageRpc($"Found the {name}!");
            SendStateToAll(); // other spies' hints for this item may change
        }

        // ---------- Mission steps ----------

        /// <summary>Host: validate and begin the spy's next mission step.</summary>
        public bool ServerTryStartStep(PlayerMission p, out string error)
        {
            error = null;
            if (Phase != MatchPhase.Hunt) { error = Phase == MatchPhase.Briefing ? "Wait for the briefing to end." : "No match running."; return false; }
            var spy = Spy(p);
            if (spy == null) { error = "You're not in this match."; return false; }
            if (spy.Busy != Activity.None) { error = "You're already busy."; return false; }
            var step = spy.Current;
            if (step == null) { error = "Your mission is complete."; return false; }
            if (!CanDoStep(spy, step, out error)) return false;

            SetBusy(spy, Activity.Working, -1, Now + step.seconds * ActionTimeScale);
            return true;
        }

        bool CanDoStep(SpyState spy, MissionStep step, out string error)
        {
            error = null;
            var missing = step.uses.Select(catalog.IndexOf).Where(i => !spy.Carried.Contains(i)).Select(catalog.ItemName).ToList();
            if (missing.Count > 0) { error = $"You still need: {string.Join(", ", missing)}."; return false; }
            if (!string.IsNullOrEmpty(step.needs) && !spy.Made.Contains(step.needs)) { error = $"You need the {step.needs} first."; return false; }
            if (step.requires != WorldFlags.None && !WorldState.HasServer(step.requires)) { error = WaitingFor(step.requires); return false; }
            if (!AtStepLocation(spy, step)) { error = $"That has to be done at {StepPlace(spy, step)}."; return false; }
            return true;
        }

        static string WaitingFor(WorldFlags flag) => flag switch
        {
            WorldFlags.VipPresent => "The target isn't in position.",
            WorldFlags.Blackout => "Only while the lights are out.",
            WorldFlags.VaultBlown => "The vault is still sealed.",
            _ => "Not yet.",
        };

        bool AtStepLocation(SpyState spy, MissionStep step)
        {
            if (!string.IsNullOrEmpty(step.site))
            {
                var site = MissionSite.Get(step.site);
                return site != null && InReach(spy.Player, site.AreaId, site.Position, MissionSite.UseRange);
            }
            if (step.kind == StepKind.Extract)
            {
                var drop = DropPoint.Get(spy.DropPoint);
                return drop != null && InReach(spy.Player, drop.AreaId, drop.Position, DropPoint.UseRange);
            }
            return true; // prepare anywhere
        }

        /// <summary>Where a step happens, for messages and the HUD.</summary>
        public static string StepPlace(string site, StepKind kind, int dropPoint) =>
            !string.IsNullOrEmpty(site) ? MissionSite.NameOf(site) :
            kind == StepKind.Extract ? DropPoint.NameOf(dropPoint) : "anywhere";

        string StepPlace(SpyState spy, MissionStep step) => StepPlace(step.site, step.kind, spy.DropPoint);

        void FinishStep(SpyState spy)
        {
            var step = spy.Current;
            var p = spy.Player;
            string error = null;
            if (step == null || !CanDoStep(spy, step, out error))
            {
                SetBusy(spy, Activity.None, -1, 0);
                p.MessageRpc(error ?? "Interrupted.");
                Debug.Log($"[Match] {NameOf(p)} couldn't finish '{step?.verb}': {error}");
                return;
            }
            SetBusy(spy, Activity.None, -1, 0);

            if (step.consumes)
            {
                foreach (var item in step.uses.Select(catalog.IndexOf))
                {
                    spy.Carried.Remove(item);
                    spy.Used.Add(item);
                    // A contested item: once one copy is used, make sure a rival who still needs it gets another chance.
                    bool rivalNeeds = _spies.Values.Any(s => s != spy && s.StillNeeds(item) && !s.Carried.Contains(item));
                    if (rivalNeeds && !SpotsHolding(item).Any()) _respawns.Add((Now + respawnSeconds, item));
                }
            }
            if (!string.IsNullOrEmpty(step.needs)) spy.Made.Remove(step.needs);
            if (!string.IsNullOrEmpty(step.produces)) spy.Made.Add(step.produces);
            Trigger(step.triggers);
            spy.StepIndex++;

            if (spy.Current == null)
            {
                SendStateToAll();
                EndMatch(spy, $"{NameOf(p)} completed their mission: {catalog.Mission(spy.Mission)?.title}.");
                return;
            }
            p.MessageRpc($"Done: {step.verb}.");
            SendStateToAll();
        }

        // ---------- Helpers ----------

        /// <summary>Hide a copy of an item in a random empty spot (preferring an area with no copy of it yet).</summary>
        void Hide(int item)
        {
            var empty = HidingSpot.All.Where(s => !_spotItems.ContainsKey(s.Id)).ToList();
            if (empty.Count == 0) { Debug.LogWarning("[Match] No empty hiding spot left"); return; }
            var usedAreas = new HashSet<int>(SpotsHolding(item).Select(id => HidingSpot.Get(id).AreaId));
            var fresh = empty.Where(s => !usedAreas.Contains(s.AreaId)).ToList();
            var pool = fresh.Count > 0 ? fresh : empty;
            _spotItems[pool[_rng.Next(pool.Count)].Id] = item;
        }

        static bool InReach(PlayerMission p, int areaId, Vector2 position, float range) =>
            p != null && p.TryGetComponent(out AreaMember area) && area.CurrentArea == areaId &&
            Vector2.Distance(p.transform.position, position) <= range + 0.5f;

        string HintFor(SpyState spy, int item)
        {
            if (spy.Used.Contains(item)) return "used";
            if (spy.Carried.Contains(item)) return "carrying";
            var spots = SpotsHolding(item).Select(HidingSpot.Get).Where(s => s != null).ToList();
            if (spots.Count == 0) return "no copy hidden right now";
            // Only the building or alley it's in, never the exact spot. Stable, so the hint doesn't jump about.
            return spots.OrderBy(s => s.Id).First().Hint;
        }

        void SendStateToAll()
        {
            foreach (var spy in _spies.Values)
            {
                if (spy.Player == null || !spy.Player.IsSpawned) continue;
                var hints = string.Join("\n", spy.Needs.Select(i => HintFor(spy, i)));
                spy.Player.StateRpc(spy.Mission, spy.DropPoint, spy.StepIndex, spy.Needs, spy.Carried.ToArray(),
                    spy.Used.ToArray(), string.Join("\n", spy.Made), hints);
            }
        }

        void Broadcast(string text)
        {
            foreach (var p in FindPlayers()) p.MessageRpc(text);
        }

        static List<PlayerMission> FindPlayers()
        {
            var nm = NetworkManager.Singleton;
            var list = new List<PlayerMission>();
            if (nm == null) return list;
            foreach (var c in nm.ConnectedClientsList)
                if (c.PlayerObject != null && c.PlayerObject.TryGetComponent(out PlayerMission p)) list.Add(p);
            return list;
        }

        static string NameOf(PlayerMission p)
        {
            if (p != null && p.TryGetComponent(out PlayerIdentity id) && id.DisplayName.Value.Length > 0)
                return id.DisplayName.Value.ToString();
            return p != null ? $"Agent{p.OwnerClientId}" : "?";
        }
    }
}
