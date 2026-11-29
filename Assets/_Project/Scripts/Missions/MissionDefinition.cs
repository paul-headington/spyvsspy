using System;
using System.Collections.Generic;
using Spy.Core;
using Spy.MiniGames;
using UnityEngine;

namespace Spy.Missions
{
    public enum StepKind
    {
        /// <summary>Put things together (assemble, forge, wire up). At a site, or anywhere when no site is set.</summary>
        Prepare,
        /// <summary>The job itself, at a site.</summary>
        Job,
        /// <summary>Get away: at your drop point, or at a site when one is set. Completing it completes the mission.</summary>
        Extract,
    }

    /// <summary>One step of a mission. Steps are done in order; each is a timed action others can see you doing.</summary>
    [Serializable]
    public class MissionStep
    {
        public StepKind kind = StepKind.Job;
        [Tooltip("What the Use prompt says, e.g. \"Plant the bomb\".")]
        public string verb = "Do the job";
        [Tooltip("MissionSite key where this happens. Empty: anywhere (Prepare) or your drop point (Extract).")]
        public string site = "";
        [Tooltip("Items you must be carrying.")]
        public ItemDefinition[] uses = new ItemDefinition[0];
        [Tooltip("Whether the items are used up. Off for tools you need again in a later step.")]
        public bool consumes = true;
        [Tooltip("Something an earlier step made (e.g. \"Sniper rifle\"); used up by this step.")]
        public string needs = "";
        [Tooltip("What this step makes, carried until a later step needs it (e.g. \"Ledger\").")]
        public string produces = "";
        [Tooltip("Roughly how long the step takes; also sets how big its mini-game is.")]
        public float seconds = 5f;
        [Tooltip("The mini-game played for this step. Auto picks one from the verb (locks, safes, wiring, a steady hand…).")]
        public MiniGameKind game = MiniGameKind.Auto;
        [Tooltip("Only possible while this is true in the world (e.g. the VIP is in the plaza).")]
        public WorldFlags requires = WorldFlags.None;
        [Tooltip("What this step does to the world when it completes.")]
        public WorldFlags triggers = WorldFlags.None;
    }

    /// <summary>
    /// A secret mission: four items to find, then a few steps that use them (prepare, the job, the getaway).
    /// Missions share items on purpose, so rivals end up hunting for the same things (see <see cref="MissionGenerator"/>).
    /// </summary>
    [CreateAssetMenu(menuName = "Spy/Mission", fileName = "Mission")]
    public class MissionDefinition : ScriptableObject
    {
        public const int ItemsPerMission = 4;

        public string title = "Mission";
        [TextArea] public string briefing = "";
        [Tooltip("Exactly four items, each used by at least one step.")]
        public ItemDefinition[] items = new ItemDefinition[0];
        public List<MissionStep> steps = new();
    }
}
