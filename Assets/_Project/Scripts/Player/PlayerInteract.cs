using System.Linq;
using Spy.Core;
using Spy.Items;
using Spy.Map;
using Spy.Missions;
using Spy.Networking;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Spy.Player
{
    /// <summary>
    /// The owner's Use key [E]: acts on the best thing within reach. In order: your next mission step when you're at
    /// its place (or anywhere, for a step that can be done anywhere, when nothing else is near), then the nearest
    /// hiding spot or door. Walking away from a search or a step cancels it.
    /// </summary>
    public class PlayerInteract : NetworkBehaviour
    {
        public static PlayerInteract Local { get; private set; }

        public enum Kind { None, Door, Search, Step }

        public Kind Target { get; private set; }
        public string Prompt { get; private set; }
        /// <summary>The mission step's place, when known (for the HUD's marker).</summary>
        public Vector2? StepPosition { get; private set; }
        public int StepArea { get; private set; } = -1;

        PlayerTravel _travel;
        PlayerMission _mission;
        AreaMember _area;
        InputAction _use;
        HidingSpot _spot;
        Vector2 _busyFrom;
        bool _wasBusy;

        void Awake()
        {
            _travel = GetComponent<PlayerTravel>();
            _mission = GetComponent<PlayerMission>();
            _area = GetComponent<AreaMember>();
        }

        public override void OnNetworkSpawn()
        {
            if (!IsOwner) return;
            Local = this;
            _use = new InputAction("Use", InputActionType.Button);
            _use.AddBinding("<Keyboard>/e");
            _use.AddBinding("<Gamepad>/buttonSouth");
            _use.performed += _ => Use();
            _use.Enable();
        }

        public override void OnNetworkDespawn()
        {
            if (Local == this) Local = null;
            _use?.Disable();
            _use?.Dispose();
            _use = null;
        }

        /// <summary>The owner's current mission step, or null.</summary>
        public static MissionStep CurrentStep(PlayerMission m)
        {
            var catalog = MatchManager.Instance != null ? MatchManager.Instance.Catalog : null;
            var def = catalog != null && m != null ? catalog.Mission(m.MissionId) : null;
            return def != null && m.StepIndex < def.steps.Count ? def.steps[m.StepIndex] : null;
        }

        void Update()
        {
            if (!IsOwner) return;
            Vector2 pos = transform.position;
            int area = _area.CurrentArea;
            UpdateStepPlace();

            // Busy: walking off abandons it (the host checks too). Measured from where you stood when it started.
            bool busy = _mission != null && _mission.IsBusy;
            if (busy && !_wasBusy) _busyFrom = pos;
            _wasBusy = busy;
            if (busy)
            {
                if (Vector2.Distance(pos, _busyFrom) > 1.0f) _mission.RequestCancel();
                Set(Kind.None, null);
                return;
            }

            bool hunting = _mission != null && _mission.Phase == MatchPhase.Hunt && _mission.HasMission;
            var step = hunting ? CurrentStep(_mission) : null;
            bool stepHere = false, stepAnywhere = false;
            if (step != null && Ready(step))
            {
                if (StepPosition.HasValue)
                    stepHere = StepArea == area && Vector2.Distance(pos, StepPosition.Value) <= MissionSite.UseRange;
                else
                    stepAnywhere = true;
            }

            var door = _travel != null ? _travel.NearDoor : null;
            _spot = hunting ? HidingSpot.Nearest(pos, area) : null;
            float dDoor = door != null ? Vector2.Distance(pos, door.Position) : float.MaxValue;
            float dSpot = _spot != null ? Vector2.Distance(pos, _spot.Position) : float.MaxValue;

            if (stepHere) Set(Kind.Step, StepPrompt(step));
            else if (_spot != null && dSpot <= dDoor) Set(Kind.Search, $"Search {_spot.Label}");
            else if (door != null) Set(Kind.Door, door.Prompt);
            else if (stepAnywhere) Set(Kind.Step, StepPrompt(step));
            else Set(Kind.None, null);
        }

        void UpdateStepPlace()
        {
            StepPosition = null;
            StepArea = -1;
            var step = _mission != null && _mission.HasMission ? CurrentStep(_mission) : null;
            if (step == null) return;
            if (!string.IsNullOrEmpty(step.site))
            {
                var site = MissionSite.Get(step.site);
                if (site != null) { StepPosition = site.Position; StepArea = site.AreaId; }
            }
            else if (step.kind == StepKind.Extract)
            {
                var drop = DropPoint.Get(_mission.DropPointId);
                if (drop != null) { StepPosition = drop.Position; StepArea = drop.AreaId; }
            }
        }

        /// <summary>Whether you carry everything the step needs (the host re-checks).</summary>
        bool Ready(MissionStep step)
        {
            var catalog = MatchManager.Instance.Catalog;
            if (step.uses.Any(i => System.Array.IndexOf(_mission.Carried, catalog.IndexOf(i)) < 0)) return false;
            return string.IsNullOrEmpty(step.needs) || System.Array.IndexOf(_mission.Made, step.needs) >= 0;
        }

        static string StepPrompt(MissionStep step)
        {
            if (step.requires != WorldFlags.None && !WorldState.HasLocal(step.requires))
                return step.verb + (step.requires == WorldFlags.VipPresent ? " (target not in position)" :
                                    step.requires == WorldFlags.Blackout ? " (lights still on)" : " (not yet)");
            return step.verb;
        }

        void Set(Kind kind, string prompt)
        {
            Target = kind;
            Prompt = prompt;
        }

        /// <summary>Owner: act on the current target (also called by the on-screen prompt button).</summary>
        public void Use()
        {
            if (!IsOwner) return;
            switch (Target)
            {
                case Kind.Door: _travel.TryUseDoor(); break;
                case Kind.Search: if (_spot != null) _mission.RequestSearch(_spot.Id); break;
                case Kind.Step: _mission.RequestStep(); break;
            }
        }
    }
}
