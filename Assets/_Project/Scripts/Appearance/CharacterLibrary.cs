using System;
using UnityEngine;

namespace Spy.Appearance
{
    /// <summary>One townsperson look: the same body drawn from the front, the side (facing right) and the back.</summary>
    [Serializable]
    public class CharacterLook
    {
        public string name;
        public Sprite front, side, back;
    }

    /// <summary>
    /// Every look a townsperson can have. Spies and (later) NPCs draw from the same pool, so nobody can be spotted by
    /// their clothes. Looks are referred to over the network by index, so all machines must share this asset.
    /// </summary>
    [CreateAssetMenu(menuName = "Spy/Character Library", fileName = "CharacterLibrary")]
    public class CharacterLibrary : ScriptableObject
    {
        public CharacterLook[] looks = new CharacterLook[0];

        public int Count => looks.Length;
        public CharacterLook Get(int index) => looks.Length == 0 ? null : looks[Mathf.Abs(index) % looks.Length];
    }

    public enum Facing : byte { Front, Back, Left, Right }

    /// <summary>Pure rules for which view to show (unit tested).</summary>
    public static class CharacterFacing
    {
        /// <summary>Below this speed (tiles/s) a character keeps facing the way it was.</summary>
        public const float MinSpeed = 0.3f;

        /// <summary>
        /// The view for a velocity. Mostly-sideways movement shows the side view; otherwise front (moving down) or back
        /// (moving up). A slight bias towards the current facing stops diagonal walking from flickering between views.
        /// </summary>
        public static Facing From(Vector2 velocity, Facing current)
        {
            if (velocity.magnitude < MinSpeed) return current;
            bool wasSide = current == Facing.Left || current == Facing.Right;
            float bias = wasSide ? 0.8f : 1.25f;
            if (Mathf.Abs(velocity.x) > Mathf.Abs(velocity.y) * bias)
                return velocity.x < 0 ? Facing.Left : Facing.Right;
            return velocity.y > 0 ? Facing.Back : Facing.Front;
        }
    }
}
