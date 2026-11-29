using System.Collections.Generic;
using System.Linq;
using Spy.Gadgets;
using Spy.Items;
using Spy.Map;
using Spy.Networking;
using Spy.Player;
using Unity.Netcode;
using UnityEngine;
using G = Spy.Gadgets.Gadgets;

namespace Spy.Missions
{
    /// <summary>
    /// The host's side of gadgets and traps.
    ///
    /// Gadgets hide in hiding spots like items do, as many at once as there are spies; each one picked up is replaced
    /// by a new random gadget somewhere else after a while. A spy carries one gadget at a time (finding another swaps
    /// them). Traps exist only here on the host: their owner is told where theirs are, a magnifying glass or defusing
    /// kit reveals nearby ones to its user, and nobody else's client ever hears of them. Traps never spring on their
    /// owner, or on pedestrians.
    ///
    /// A comic "death" drops everything you carry in a parcel where you fell (anyone can grab it) and sends you back
    /// to your safehouse.
    /// </summary>
    public partial class MatchManager
    {
        [Header("Gadgets")]
        [Tooltip("Seconds before a picked-up gadget is replaced by a new one somewhere else.")]
        [SerializeField] float gadgetRespawnSeconds = 30f;
        [Tooltip("Seconds before an untouched trap falls apart.")]
        [SerializeField] float trapLifetimeSeconds = 240f;
        [Tooltip("Seconds before an unclaimed dropped parcel's items go back into hiding.")]
        [SerializeField] float bagLifetimeSeconds = 90f;

        class Trap
        {
            public int Id;
            public GadgetKind Kind;
            public ulong Owner;
            public int Area;
            public Vector2 Position;
            public int Spot = -1;        // rigged hiding spot
            public LootBag Decoy;        // the fake parcel's visible lure
            public double ExpiresAt;
            public GadgetInfo Info => G.Info(Kind);
        }

        class Bag
        {
            public LootBag View;
            public List<int> Items = new();
            public double ExpiresAt;
        }

        readonly Dictionary<int, GadgetKind> _spotGadgets = new();   // hiding spot id → gadget
        readonly List<Trap> _traps = new();
        readonly Dictionary<int, Bag> _bags = new();
        readonly List<double> _gadgetRespawns = new();
        int _nextTrapId, _nextBagId;
        double _nextSense;

        /// <summary>As many gadgets hidden at once as there are spies in the match.</summary>
        public int GadgetsInPlay => _spies.Count;

        // Test hooks
        public float GadgetRespawnSeconds { get => gadgetRespawnSeconds; set => gadgetRespawnSeconds = value; }
        /// <summary>Tests: let traps spring on their own owner (a test has only one spy).</summary>
        public bool TrapsHitTheirOwner { get; set; }

        // ---------- Queries (host, tests) ----------

        public GadgetKind GadgetIn(int spotId) => _spotGadgets.TryGetValue(spotId, out var g) ? g : GadgetKind.None;
        public IEnumerable<int> SpotsWithGadgets => _spotGadgets.Keys;
        public GadgetKind GadgetOf(PlayerMission p) => Spy(p)?.Gadget ?? GadgetKind.None;
        public TrapEffect EffectOn(PlayerMission p) => Spy(p)?.Effect ?? TrapEffect.None;
        public int TrapCount => _traps.Count;
        public IEnumerable<(int id, GadgetKind kind, Vector2 position, int spot)> Traps =>
            _traps.Select(t => (t.Id, t.Kind, t.Position, t.Spot));
        public IEnumerable<int> BagIds => _bags.Keys;
        public IReadOnlyList<int> ItemsInBag(int bagId) => _bags.TryGetValue(bagId, out var b) ? b.Items : new List<int>();
        public Vector2 SafehouseOf(PlayerMission p) => PlayerSpawnPoint.Get(Spy(p)?.Safehouse ?? 0);

        /// <summary>Tests: give a spy a gadget directly.</summary>
        public void ServerGiveGadget(PlayerMission p, GadgetKind kind)
        {
            var spy = Spy(p);
            if (spy == null) return;
            spy.Gadget = kind;
            SendGadget(spy);
        }

        /// <summary>Tests: plant a trap directly, by default owned by a rival who isn't in the match.</summary>
        public int ServerAddTrap(GadgetKind kind, int area, Vector2 at, int spot = -1, ulong owner = ulong.MaxValue)
        {
            var trap = new Trap { Id = ++_nextTrapId, Kind = kind, Owner = owner, Area = area, Position = at, Spot = spot,
                                  ExpiresAt = Now + trapLifetimeSeconds };
            if (spot >= 0) trap.Position = HidingSpot.Get(spot).Position;
            if (G.Info(kind).Placement == Placement.Decoy) trap.Decoy = SpawnBagView(at, out _);
            _traps.Add(trap);
            return trap.Id;
        }

        // ---------- Hiding gadgets ----------

        void HideGadget(GadgetKind kind)
        {
            var empty = HidingSpot.All.Where(s => !_spotItems.ContainsKey(s.Id) && !_spotGadgets.ContainsKey(s.Id) &&
                                                  !_traps.Any(t => t.Spot == s.Id)).ToList();
            if (empty.Count == 0) return;
            _spotGadgets[empty[_rng.Next(empty.Count)].Id] = kind;
        }

        /// <summary>A gadget in the searched spot: take it (swapping for the one you carry, if any).</summary>
        bool TakeGadgetFrom(SpyState spy, int spotId, HidingSpot spot)
        {
            if (!_spotGadgets.TryGetValue(spotId, out var found)) return false;
            var had = spy.Gadget;
            spy.Gadget = found;
            var info = G.Info(found);
            if (had != GadgetKind.None)
            {
                _spotGadgets[spotId] = had;
                spy.Player.MessageRpc($"A {info.Name}! You swap your {G.Info(had).Name} for it. {Usage(info)}");
            }
            else
            {
                _spotGadgets.Remove(spotId);
                _gadgetRespawns.Add(Now + gadgetRespawnSeconds);
                spy.Player.MessageRpc($"Found a {info.Name}! {Usage(info)}");
            }
            SendGadget(spy);
            return true;
        }

        static string Usage(GadgetInfo info) => info.Kind switch
        {
            GadgetKind.MagnifyingGlass => "Press G to look for traps.",
            GadgetKind.DefusingKit => "Get close to a trap to disarm it.",
            GadgetKind.SpareUmbrella => "It'll take the next hit for you.",
            _ => info.Placement == Placement.HidingSpot ? "Stand by a hiding spot and press G to rig it." :
                 info.Placement == Placement.NearDoor ? "Stand by a door and press G to hang it." : "Press G to set it.",
        };

        // ---------- Using a gadget ----------

        public bool ServerTryUseGadget(PlayerMission p, out string error)
        {
            error = null;
            if (Phase != MatchPhase.Hunt) { error = "Not during the briefing."; return false; }
            var spy = Spy(p);
            if (spy == null) { error = "You're not in this match."; return false; }
            if (spy.Gadget == GadgetKind.None) { error = "You don't have a gadget."; return false; }
            if (spy.Busy != Activity.None) { error = "You're already busy."; return false; }
            if (G.BlocksActions(spy.Effect)) { error = "Not right now!"; return false; }
            var info = G.Info(spy.Gadget);
            var area = p.GetComponent<AreaMember>().CurrentArea;
            Vector2 at = p.transform.position;

            switch (info.Placement)
            {
                case Placement.Counter:
                    if (spy.Gadget == GadgetKind.MagnifyingGlass)
                    {
                        var seen = _traps.Where(t => t.Area == area && Vector2.Distance(t.Position, at) <= G.MagnifierRange &&
                                                     t.Owner != p.OwnerClientId).ToList();
                        SendSpotted(spy, seen, Now + G.MagnifierSeconds);
                        spy.Gadget = GadgetKind.None;
                        SendGadget(spy);
                        p.MessageRpc(seen.Count == 0 ? "You peer about. No traps nearby." :
                            $"You spot {seen.Count} trap{(seen.Count > 1 ? "s" : "")}!");
                        return true;
                    }
                    error = spy.Gadget == GadgetKind.DefusingKit ? "Get right next to a trap, then press E to disarm it." :
                            "Just carry the umbrella: it takes the next hit for you.";
                    return false;

                case Placement.HidingSpot:
                {
                    var spot = HidingSpot.Nearest(at, area);
                    if (spot == null) { error = $"Stand by a hiding spot to rig it with the {info.TrapName}."; return false; }
                    if (_traps.Any(t => t.Spot == spot.Id)) { error = $"The {spot.Label} is already rigged."; return false; }
                    SetBusy(spy, Activity.Working, -1, Now + info.SetupSeconds * ActionTimeScale, BusyTask.SetTrap,
                        $"Rigging the {spot.Label}", spot.Id);
                    return true;
                }

                case Placement.NearDoor:
                    if (Door.Nearest(at, area, G.DoorRange) == null) { error = "The piano has to hang over a doorway: stand by a door."; return false; }
                    goto default;

                default:
                    if (!ClearToSet(at, area, out error)) return false;
                    SetBusy(spy, Activity.Working, -1, Now + info.SetupSeconds * ActionTimeScale, BusyTask.SetTrap,
                        $"Setting the {info.TrapName}");
                    return true;
            }
        }

        bool ClearToSet(Vector2 at, int area, out string error)
        {
            error = null;
            if (_traps.Any(t => t.Area == area && Vector2.Distance(t.Position, at) < G.TrapSpacing)) { error = "There's already a trap right here."; return false; }
            bool nearLandmark = DropPoint.All.Any(d => d.AreaId == area && Vector2.Distance(d.Position, at) < G.KeepClearOfLandmarks) ||
                                (area == Area.City && PlayerSpawnPoint.Positions.Any(s => Vector2.Distance(s, at) < G.KeepClearOfLandmarks));
            if (nearLandmark) { error = "Too close to a drop point or safehouse. Set it somewhere else."; return false; }
            return true;
        }

        void FinishSetTrap(SpyState spy)
        {
            var p = spy.Player;
            var info = G.Info(spy.Gadget);
            int spotId = spy.BusyTarget;
            Vector2 at = spy.BusyAt;
            SetBusy(spy, Activity.None, -1, 0);
            if (!info.IsTrap) return;
            if (Vector2.Distance(p.transform.position, at) > 1.0f) { p.MessageRpc("You moved before you finished."); return; }

            var trap = new Trap
            {
                Id = ++_nextTrapId, Kind = spy.Gadget, Owner = p.OwnerClientId, Area = p.GetComponent<AreaMember>().CurrentArea,
                Position = at, ExpiresAt = Now + trapLifetimeSeconds,
            };
            if (info.Placement == Placement.HidingSpot)
            {
                var spot = HidingSpot.Get(spotId);
                if (spot == null || _traps.Any(t => t.Spot == spotId)) { p.MessageRpc("Someone beat you to it."); return; }
                trap.Spot = spotId;
                trap.Position = spot.Position;
            }
            if (info.Placement == Placement.Decoy) trap.Decoy = SpawnBagView(trap.Position, out _);

            _traps.Add(trap);
            spy.Gadget = GadgetKind.None;
            SendGadget(spy);
            SendMyTraps(p.OwnerClientId);
            p.MessageRpc(info.Placement == Placement.HidingSpot ? $"The {HidingSpot.Get(spotId).Label} is rigged with the {info.TrapName}." :
                $"The {info.TrapName} is set.");
            Debug.Log($"[Traps] {NameOf(p)} set a {info.TrapName} in {Area.NameOf(trap.Area)} at {trap.Position}");
        }

        // ---------- Disarming ----------

        public bool ServerTryDisarm(PlayerMission p, int trapId, out string error)
        {
            error = null;
            var spy = Spy(p);
            if (Phase != MatchPhase.Hunt || spy == null) { error = "Not now."; return false; }
            if (spy.Busy != Activity.None) { error = "You're already busy."; return false; }
            if (G.BlocksActions(spy.Effect)) { error = "Not right now!"; return false; }
            var trap = _traps.FirstOrDefault(t => t.Id == trapId);
            if (trap == null) { error = "There's nothing there any more."; return false; }
            bool mine = trap.Owner == p.OwnerClientId;
            if (!InReach(p, trap.Area, trap.Position, G.DisarmRange)) { error = "Too far away."; return false; }
            if (!mine && spy.Gadget != GadgetKind.DefusingKit) { error = "You need a defusing kit to disarm that."; return false; }
            if (mine && spy.Gadget != GadgetKind.None) { error = "Your hands are full: use your gadget first."; return false; }
            SetBusy(spy, Activity.Working, -1, Now + G.DisarmSeconds * ActionTimeScale, BusyTask.Disarm,
                mine ? $"Packing up the {trap.Info.TrapName}" : $"Disarming the {trap.Info.TrapName}", trapId);
            return true;
        }

        void FinishDisarm(SpyState spy)
        {
            var p = spy.Player;
            var trap = _traps.FirstOrDefault(t => t.Id == spy.BusyTarget);
            SetBusy(spy, Activity.None, -1, 0);
            if (trap == null) { p.MessageRpc("Too late: it's gone."); return; }
            bool mine = trap.Owner == p.OwnerClientId;
            if (!InReach(p, trap.Area, trap.Position, G.DisarmRange)) { p.MessageRpc("You moved away."); return; }
            RemoveTrap(trap);
            spy.Gadget = trap.Kind;   // the kit is used up, and the trap is yours now
            SendGadget(spy);
            SendSpotted(spy, new List<Trap>(), 0);
            p.MessageRpc(mine ? $"You pack up your {trap.Info.TrapName}." : $"Disarmed! The {trap.Info.Name} is yours now.");
        }

        // ---------- Dropped parcels ----------

        LootBag SpawnBagView(Vector2 at, out int id)
        {
            id = ++_nextBagId;
            var prefab = Resources.Load<NetworkObject>(LootBag.ResourcePath);
            if (prefab == null) { Debug.LogWarning("[Traps] No Resources/LootBag prefab"); return null; }
            var obj = Instantiate(prefab, at, Quaternion.identity);
            var bag = obj.GetComponent<LootBag>();
            bag.Id.Value = id;   // before spawning, so it arrives with its id
            obj.Spawn(destroyWithScene: true);
            return bag;
        }

        void Despawn(LootBag view)
        {
            if (view != null && view.IsSpawned) view.NetworkObject.Despawn();
        }

        public bool ServerTryPickUpBag(PlayerMission p, int bagId, out string error)
        {
            error = null;
            var spy = Spy(p);
            if (Phase != MatchPhase.Hunt || spy == null) { error = "Not now."; return false; }
            if (spy.Busy != Activity.None) { error = "You're already busy."; return false; }
            if (G.BlocksActions(spy.Effect)) { error = "Not right now!"; return false; }
            var view = LootBag.Get(bagId);
            if (view == null) { error = "It's gone."; return false; }
            var area = view.GetComponent<AreaMember>().CurrentArea;
            if (!InReach(p, area, view.Position, G.BagRange)) { error = "Too far away."; return false; }
            SetBusy(spy, Activity.Searching, -1, Now + G.BagPickupSeconds, BusyTask.PickUpBag, "Opening the parcel", bagId);
            return true;
        }

        void FinishPickUpBag(SpyState spy)
        {
            var p = spy.Player;
            int bagId = spy.BusyTarget;
            SetBusy(spy, Activity.None, -1, 0);
            var view = LootBag.Get(bagId);
            if (view == null) { p.MessageRpc("Someone got there first."); return; }

            // A fake parcel goes off in your hands (its owner just picks it back up).
            var decoy = _traps.FirstOrDefault(t => t.Decoy == view);
            if (decoy != null)
            {
                if (decoy.Owner == p.OwnerClientId && !TrapsHitTheirOwner)
                {
                    if (spy.Gadget != GadgetKind.None) { p.MessageRpc("That's your own fake parcel. Your hands are full."); return; }
                    RemoveTrap(decoy);
                    spy.Gadget = GadgetKind.FakeParcel;
                    SendGadget(spy);
                    p.MessageRpc("You pick your fake parcel back up.");
                    return;
                }
                Spring(decoy, spy);
                return;
            }

            if (!_bags.TryGetValue(bagId, out var bag)) return;
            var taken = bag.Items.Where(i => spy.StillNeeds(i) && !spy.Carried.Contains(i)).Distinct().ToList();
            if (taken.Count == 0) { p.MessageRpc("Nothing in the parcel you need."); return; }
            foreach (var i in taken) { bag.Items.Remove(i); spy.Carried.Add(i); }
            p.MessageRpc($"In the parcel: {string.Join(", ", taken.Select(catalog.ItemName))}!");
            if (bag.Items.Count == 0) { Despawn(bag.View); _bags.Remove(bagId); }
            SendStateToAll();
        }

        // ---------- Springing traps ----------

        void UpdateGadgets()
        {
            // Replacements for picked-up gadgets.
            for (int i = _gadgetRespawns.Count - 1; i >= 0; i--)
            {
                if (Now < _gadgetRespawns[i]) continue;
                _gadgetRespawns.RemoveAt(i);
                HideGadget(G.Random(_rng));
            }

            // Old traps fall apart; unclaimed parcels' items go back into hiding.
            foreach (var t in _traps.Where(t => Now >= t.ExpiresAt).ToList()) RemoveTrap(t);
            foreach (var kv in _bags.Where(kv => Now >= kv.Value.ExpiresAt).ToList())
            {
                foreach (var item in kv.Value.Items) Hide(item);
                Despawn(kv.Value.View);
                _bags.Remove(kv.Key);
                SendStateToAll();
            }

            foreach (var spy in _spies.Values.ToList())
            {
                if (spy.Player == null || !spy.Player.IsSpawned) continue;
                if (spy.Effect != TrapEffect.None) { UpdateEffect(spy); continue; }

                // Walking into a trap.
                var member = spy.Player.GetComponent<AreaMember>();
                if (member.InTransit) continue;
                Vector2 pos = spy.Player.transform.position;
                foreach (var trap in _traps.ToList())
                {
                    if (trap.Spot >= 0 || trap.Decoy != null || trap.Area != member.CurrentArea) continue;
                    if (trap.Owner == spy.Player.OwnerClientId && !TrapsHitTheirOwner) continue;
                    float radius = trap.Kind == GadgetKind.PianoRope ? G.PianoRadius : G.TriggerRadius;
                    if (Vector2.Distance(pos, trap.Position) > radius) continue;
                    Spring(trap, spy);
                    break;
                }
            }

            // The defusing kit senses traps right next to you.
            if (Now >= _nextSense)
            {
                _nextSense = Now + 0.5;
                foreach (var spy in _spies.Values)
                {
                    if (spy.Gadget != GadgetKind.DefusingKit || spy.Player == null) continue;
                    var member = spy.Player.GetComponent<AreaMember>();
                    Vector2 pos = spy.Player.transform.position;
                    var near = _traps.Where(t => t.Area == member.CurrentArea && t.Owner != spy.Player.OwnerClientId &&
                                                 Vector2.Distance(t.Position, pos) <= G.KitSenseRange).ToList();
                    if (near.Count > 0) SendSpotted(spy, near, Now + 1.0);
                }
            }
        }

        bool SpringSpotTrap(SpyState spy, int spotId, HidingSpot spot)
        {
            var trap = _traps.FirstOrDefault(t => t.Spot == spotId);
            if (trap == null || (trap.Owner == spy.Player.OwnerClientId && !TrapsHitTheirOwner)) return false;
            Spring(trap, spy);
            // Itching powder and the cigar (or an umbrella) don't stop you finding what's there; the jack-in-the-box does.
            return G.BlocksActions(spy.Effect);
        }

        void Spring(Trap trap, SpyState victim)
        {
            RemoveTrap(trap);
            var info = trap.Info;
            var p = victim.Player;

            // The owner hears their trap went off (not who it got).
            if (_spies.TryGetValue(trap.Owner, out var owner) && owner.Player != null && owner != victim)
                owner.Player.MessageRpc($"Your {info.TrapName} got someone!");

            if (victim.Gadget == GadgetKind.SpareUmbrella)
            {
                victim.Gadget = GadgetKind.None;
                SendGadget(victim);
                p.MessageRpc($"A {info.TrapName}! Your umbrella took the hit.");
                return;
            }

            p.MessageRpc(info.Kind switch
            {
                GadgetKind.Tripwire => "You walked into a tripwire!",
                GadgetKind.BananaCrate => "A banana peel!",
                GadgetKind.BearHugNet => "A net! Mash E to struggle free.",
                GadgetKind.WindUpMice => "MICE!",
                GadgetKind.GluePot => "Glue! You're stuck to a crawl.",
                GadgetKind.OilCan => "Oil! Careful now…",
                GadgetKind.ItchingPowder => "Itching powder! Scratch, scratch…",
                GadgetKind.StinkBomb => "A stink bomb! Everyone can smell you coming.",
                GadgetKind.JackInTheBox => "A jack-in-the-box! POW!",
                GadgetKind.FakeParcel => "It was a fake parcel! BOOM!",
                GadgetKind.PianoRope => "Look out above! SPLAT!",
                GadgetKind.ExplodingCigar => "A lit cigar! Get clear before it goes off!",
                _ => "A trap!",
            });
            Debug.Log($"[Traps] {NameOf(p)} sprang a {info.TrapName}");
            if (info.Kind == GadgetKind.ExplodingCigar) victim.CigarAt = p.transform.position;
            ApplyEffect(victim, info.Effect, info.EffectSeconds);
        }

        void ApplyEffect(SpyState spy, TrapEffect effect, float seconds)
        {
            if (spy.Busy != Activity.None && G.BlocksActions(effect)) SetBusy(spy, Activity.None, -1, 0);
            spy.Effect = effect;
            spy.EffectEndsAt = Now + (G.IsDeath(effect) ? G.DeathSeconds : seconds);
            var traps = spy.Player.GetComponent<PlayerTraps>();
            if (traps != null)
            {
                traps.EffectEndsAt.Value = spy.EffectEndsAt;
                traps.Effect.Value = effect;
            }
            if (G.IsDeath(effect)) DropEverything(spy);
        }

        void UpdateEffect(SpyState spy)
        {
            if (Now < spy.EffectEndsAt) return;
            var effect = spy.Effect;
            ClearEffect(spy);
            var p = spy.Player;

            if (G.IsDeath(effect))
            {
                // Back to your safehouse.
                var travel = p.GetComponent<PlayerTravel>();
                if (travel != null) travel.ServerTeleport(Area.City, PlayerSpawnPoint.Get(spy.Safehouse));
                p.MessageRpc("You dust yourself off at your safehouse.");
            }
            else if (effect == TrapEffect.Smoking)
            {
                bool clear = Vector2.Distance(p.transform.position, spy.CigarAt) >= G.CigarBlastRadius;
                if (clear) p.MessageRpc("Phew! The cigar went off behind you.");
                else ApplyEffect(spy, TrapEffect.BlownUp, 0);
            }
        }

        void ClearEffect(SpyState spy)
        {
            spy.Effect = TrapEffect.None;
            spy.EffectEndsAt = 0;
            var traps = spy.Player != null ? spy.Player.GetComponent<PlayerTraps>() : null;
            if (traps != null && traps.IsSpawned) traps.Effect.Value = TrapEffect.None;
        }

        void ClearEffects()
        {
            foreach (var spy in _spies.Values) ClearEffect(spy);
        }

        public void ServerStruggle(PlayerMission p)
        {
            var spy = Spy(p);
            if (spy == null || spy.Effect != TrapEffect.Netted) return;
            spy.EffectEndsAt = System.Math.Max(Now + 0.3, spy.EffectEndsAt - G.NetMashSeconds);
            p.GetComponent<PlayerTraps>().EffectEndsAt.Value = spy.EffectEndsAt;
        }

        /// <summary>A comic death: everything you carry spills into a parcel where you fell, free for anyone.</summary>
        void DropEverything(SpyState spy)
        {
            if (spy.Carried.Count == 0) return;
            var view = SpawnBagView(spy.Player.transform.position, out int id);
            var bag = new Bag { View = view, Items = spy.Carried.ToList(), ExpiresAt = Now + bagLifetimeSeconds };
            _bags[id] = bag;
            spy.Carried.Clear();
            spy.Player.MessageRpc("You dropped everything you were carrying!");
            SendStateToAll();
        }

        void RemoveTrap(Trap trap)
        {
            _traps.Remove(trap);
            if (trap.Decoy != null) Despawn(trap.Decoy);
            SendMyTraps(trap.Owner);
        }

        void ResetGadgets()
        {
            foreach (var t in _traps) if (t.Decoy != null) Despawn(t.Decoy);
            foreach (var b in _bags.Values) Despawn(b.View);
            _traps.Clear();
            _bags.Clear();
            _spotGadgets.Clear();
            _gadgetRespawns.Clear();
            ClearEffects();
            foreach (var p in FindPlayers())
                if (p.TryGetComponent(out PlayerTraps traps)) traps.ResetRpc();
        }

        // ---------- Telling owners ----------

        void SendGadget(SpyState spy)
        {
            if (spy.Player != null && spy.Player.TryGetComponent(out PlayerTraps traps)) traps.GadgetRpc(spy.Gadget);
        }

        void SendMyTraps(ulong owner)
        {
            if (!_spies.TryGetValue(owner, out var spy) || spy.Player == null || !spy.Player.TryGetComponent(out PlayerTraps traps)) return;
            var mine = _traps.Where(t => t.Owner == owner).ToList();
            traps.MyTrapsRpc(mine.Select(t => t.Id).ToArray(), mine.Select(t => (byte)t.Kind).ToArray(),
                mine.Select(t => t.Area).ToArray(), mine.Select(t => t.Position).ToArray());
        }

        void SendSpotted(SpyState spy, List<Trap> seen, double until)
        {
            if (spy.Player == null || !spy.Player.TryGetComponent(out PlayerTraps traps)) return;
            traps.SpottedRpc(seen.Select(t => t.Id).ToArray(), seen.Select(t => (byte)t.Kind).ToArray(),
                seen.Select(t => t.Area).ToArray(), seen.Select(t => t.Position).ToArray(), until);
        }
    }
}
