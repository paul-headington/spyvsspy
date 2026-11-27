using UnityEngine;

namespace Spy.Player
{
    /// <summary>Distinct player colours. Index is synced over the network.</summary>
    public static class PlayerPalette
    {
        public static readonly Color[] Colors =
        {
            Hex(0xE53935), // red
            Hex(0x1E88E5), // blue
            Hex(0x43A047), // green
            Hex(0xFDD835), // yellow
            Hex(0xFB8C00), // orange
            Hex(0x8E24AA), // purple
            Hex(0x00ACC1), // cyan
            Hex(0xEC407A), // pink
            Hex(0x6D4C41), // brown
            Hex(0xFAFAFA), // white
            Hex(0x7CB342), // lime
            Hex(0x3949AB), // indigo
        };

        public static int Count => Colors.Length;

        public static Color Get(int index) => Colors[Mathf.Abs(index) % Colors.Length];

        static Color Hex(int rgb) => new Color(((rgb >> 16) & 0xFF) / 255f, ((rgb >> 8) & 0xFF) / 255f, (rgb & 0xFF) / 255f);
    }
}
