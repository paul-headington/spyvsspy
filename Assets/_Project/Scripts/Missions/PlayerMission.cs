using System;
using Spy.Core;
using Spy.MiniGames;
using Spy.Networking;
using Spy.UI;
using Unity.Netcode;
using UnityEngine;

namespace Spy.Missions
{
    public enum MatchPhase : byte { Lobby, Briefing, Hunt, Results }

    /// <summary>What a spy is visibly doing right now (public: rummaging or tinkering gives you away).</summary>
    public enum Activity : byte { None, Searching, Working }

    /// <summary>
    /// One spy's link to the match. The host keeps the truth (<see cref="MatchManager"/>); this component carries
    /// requests up (search, do your next step) and private news down to its owner only: your mission, what you carry,
    /// how far along you are. Owner-targeted RPCs on your own player object always reach you, whichever area you're
    /// in, and never reach anyone else.
    ///
    /// Public parts: <see cref="PublicActivity"/> (others see you searching or working) and world events (relayed to every
    /// player through their own object).
    /// </summary>
    public class PlayerMission : NetworkBehaviour
    {
        public static PlayerMission Local { get; private set; }

        /// <summary>Visible to everyone in the same area.</summary>
        public readonly NetworkVariable<Activity> PublicActivity = new();

        // ---------- What the owner knows (sent privately by the host) ----------

        public MatchPhase Phase { get; private set; } = MatchPhase.Lobby;
        /// <summary>Server time when the current phase ends (0 = no limit).</summary>
        public double PhaseEndsAt { get; private set; }

        public int MissionId { get; private set; } = -1;
        public int DropPointId { get; private set; } = -1;
        public int StepIndex { get; private set; }
        public int[] MissionItems { get; private set; } = Array.Empty<int>();
        public int[] Carried { get; private set; } = Array.Empty<int>();
        /// <summary>Items already used up by a step.</summary>
        public int[] Used { get; private set; } = Array.Empty<int>();
        /// <summary>Things you've made and still carry (e.g. "Sniper rifle", "Ledger").</summary>
        public string[] Made { get; private set; } = Array.Empty<string>();
        /// <summary>Where each mission item can be found (same order as <see cref="MissionItems"/>).</summary>
        public string[] Hints { get; private set; } = Array.Empty<string>();

        /// <summary>The timed action in progress: searching a spot (id ≥ 0) or working on your step.</summary>
        public Activity Busy { get; private set; }
        public int BusySpot { get; private set; } = -1;
        public double BusyStartedAt { get; private set; }
        public double BusyEndsAt { get; private set; }

        public string Message { get; private set; }
        float _messageUntil;

        /// <summary>Why your last mission failed, while the new orders are on screen (null otherwise).</summary>
        public string NewOrdersReason => Time.unscaledTime < _newOrdersUntil ? _newOrdersReason : null;
        string _newOrdersReason;
        float _newOrdersUntil;

        public string WinnerName { get; private set; }
        public bool YouWon { get; private set; }
        public string ResultReason { get; private set; }

        public bool HasMission => MissionId >= 0;
        public bool IsBusy => Busy != Missions.Activity.None;

        public override void OnNetworkSpawn()
        {
            if (IsOwner)
            {
                Local = this;
                WorldState.SetLocal(WorldFlags.None, 0);
            }
            if (IsServer) MatchManager.Instance?.ServerPlayerJoined(this);
        }

        public override void OnNetworkDespawn()
        {
            if (Local == this) Local = null;
            if (IsServer) MatchManager.Instance?.ServerPlayerLeft(this);
        }

        void Update()
        {
            if (IsOwner && Message != null && Time.unscaledTime > _messageUntil) Message = null;
        }

        // ---------- Requests (owner → host) ----------

        public void RequestSearch(int spotId)
        {
            if (IsOwner && !IsBusy) StartSearchRpc(spotId);
        }

        public void RequestStep()
        {
            if (IsOwner && !IsBusy) StartStepRpc();
        }

        public void RequestCancel()
        {
            if (IsOwner && IsBusy) CancelRpc();
        }

        /// <summary>Owner: tell the host you've finished the mini-game for your current action.</summary>
        public void RequestFinishGame()
        {
            if (IsOwner && IsBusy) GameDoneRpc();
        }

        [Rpc(SendTo.Server)]
        void GameDoneRpc(RpcParams p = default)
        {
            if (p.Receive.SenderClientId != OwnerClientId || MatchManager.Instance == null) return;
            MatchManager.Instance.ServerGameDone(this);
        }

        [Rpc(SendTo.Server)]
        void StartSearchRpc(int spotId, RpcParams p = default)
        {
            if (p.Receive.SenderClientId != OwnerClientId || MatchManager.Instance == null) return;
            if (!MatchManager.Instance.ServerTryStartSearch(this, spotId, out var error)) MessageRpc(error);
        }

        [Rpc(SendTo.Server)]
        void StartStepRpc(RpcParams p = default)
        {
            if (p.Receive.SenderClientId != OwnerClientId || MatchManager.Instance == null) return;
            if (!MatchManager.Instance.ServerTryStartStep(this, out var error)) MessageRpc(error);
        }

        [Rpc(SendTo.Server)]
        void CancelRpc(RpcParams p = default)
        {
            if (p.Receive.SenderClientId != OwnerClientId || MatchManager.Instance == null) return;
            MatchManager.Instance.ServerCancel(this, "You stopped.");
        }

        // ---------- Private news (host → owner) ----------

        [Rpc(SendTo.Owner)]
        internal void PhaseRpc(MatchPhase phase, double endsAt)
        {
            Phase = phase;
            PhaseEndsAt = endsAt;
            if (phase == MatchPhase.Lobby)
            {
                MissionId = -1;
                DropPointId = -1;
                StepIndex = 0;
                MissionItems = Carried = Used = Array.Empty<int>();
                Made = Hints = Array.Empty<string>();
                WinnerName = ResultReason = null;
                YouWon = false;
                _newOrdersUntil = 0;
            }
        }

        [Rpc(SendTo.Owner)]
        internal void StateRpc(int missionId, int dropPointId, int stepIndex, int[] missionItems, int[] carried, int[] used,
            string made, string hints)
        {
            MissionId = missionId;
            DropPointId = dropPointId;
            StepIndex = stepIndex;
            MissionItems = missionItems ?? Array.Empty<int>();
            Carried = carried ?? Array.Empty<int>();
            Used = used ?? Array.Empty<int>();
            Made = string.IsNullOrEmpty(made) ? Array.Empty<string>() : made.Split('\n');
            Hints = string.IsNullOrEmpty(hints) ? new string[MissionItems.Length] : hints.Split('\n');
        }

        /// <summary>What you're busy doing, for the progress bar ("Searching", "Setting the tripwire").</summary>
        public string BusyLabel { get; private set; } = "";

        /// <summary>The mini-game for the current action (<see cref="MiniGameKind.None"/>: just a progress bar).</summary>
        public MiniGameKind BusyGame { get; private set; }
        public int BusySeed { get; private set; }
        public int BusySize { get; private set; }

        [Rpc(SendTo.Owner)]
        internal void BusyRpc(Activity what, int spotId, double startedAt, double endsAt, string label, MiniGameKind game,
            int seed, int size)
        {
            BusyLabel = label ?? "";
            BusyGame = what == Missions.Activity.None ? MiniGameKind.None : game;
            BusySeed = seed;
            BusySize = size;
            Busy = what;
            BusySpot = spotId;
            BusyStartedAt = startedAt;
            BusyEndsAt = endsAt;
        }

        /// <summary>Your mission failed and you have a new one (it arrives with the next state update).</summary>
        [Rpc(SendTo.Owner)]
        internal void NewOrdersRpc(string why)
        {
            _newOrdersReason = why;
            _newOrdersUntil = Time.unscaledTime + 9f;
        }

        [Rpc(SendTo.Owner)]
        internal void MessageRpc(string text)
        {
            Message = text;
            _messageUntil = Time.unscaledTime + 4f;
        }

        [Rpc(SendTo.Owner)]
        internal void WorldRpc(WorldFlags flags, double nextVipChange, double blackoutEndsAt) =>
            WorldState.SetLocal(flags, nextVipChange, blackoutEndsAt);

        [Rpc(SendTo.Owner)]
        internal void ResultsRpc(string winner, bool youWon, string reason)
        {
            WinnerName = winner;
            YouWon = youWon;
            ResultReason = reason;
        }

        // Prototype tell over the player's head; replaced by animations in the art pass.
        void OnGUI()
        {
            var cam = Camera.main;
            if (!IsSpawned || PublicActivity.Value == Missions.Activity.None || cam == null) return;
            if (TryGetComponent(out AreaMember area) && !area.IsVisibleLocally) return;
            if (!IsOwner && Spy.Player.PlayerIdentity.InTheDark(transform.position)) return;

            var screen = cam.WorldToScreenPoint(transform.position + Vector3.up * 1.85f);
            if (screen.z < 0) return;
            var s = DebugGui.ScaleFactor;
            DebugGui.Scale();
            string text = PublicActivity.Value == Missions.Activity.Searching ? "searching…" : "up to something…";
            GUI.Label(new Rect(screen.x / s - 60, (Screen.height - screen.y) / s - 20, 120, 20),
                $"<i><color=#ffe28a>{text}</color></i>", DebugGui.Rich);
        }
    }
}
