using System.Collections.Generic;
using Spy.Core;
using UnityEngine;

namespace Spy.Map
{
    /// <summary>
    /// Builds a deterministic greybox map at runtime: a grid of rooms joined by doorways.
    /// Every client builds the same layout locally, so it needs no network sync.
    /// Replaced by a Tilemap-authored map in M3/M5.
    /// </summary>
    public class GreyboxMap : MonoBehaviour
    {
        public static GreyboxMap Instance { get; private set; }

        [SerializeField] int roomColumns = 3;
        [SerializeField] int roomRows = 3;
        [SerializeField] int roomWidth = 12;
        [SerializeField] int roomHeight = 8;
        [SerializeField] int doorWidth = 3;
        [SerializeField] Color floorColor = new(0.22f, 0.24f, 0.29f);
        [SerializeField] Color wallColor = new(0.55f, 0.58f, 0.66f);

        readonly List<Vector2> _spawnPoints = new();
        bool[,] _walls;
        int _w, _h;

        public IReadOnlyList<Vector2> SpawnPoints => _spawnPoints;

        void Awake()
        {
            Instance = this;
            Generate();
            Build();
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        public Vector2 GetSpawnPoint(int index) =>
            _spawnPoints.Count == 0 ? Vector2.zero : _spawnPoints[index % _spawnPoints.Count];

        void Generate()
        {
            _w = roomColumns * (roomWidth + 1) + 1;
            _h = roomRows * (roomHeight + 1) + 1;
            _walls = new bool[_w, _h];

            for (int x = 0; x < _w; x++)
            for (int y = 0; y < _h; y++)
                _walls[x, y] = true;

            for (int c = 0; c < roomColumns; c++)
            for (int r = 0; r < roomRows; r++)
            {
                int x0 = c * (roomWidth + 1) + 1, y0 = r * (roomHeight + 1) + 1;
                Carve(x0, y0, roomWidth, roomHeight);

                // Doorway to the room on the right / above.
                if (c < roomColumns - 1) Carve(x0 + roomWidth, y0 + (roomHeight - doorWidth) / 2, 1, doorWidth);
                if (r < roomRows - 1) Carve(x0 + (roomWidth - doorWidth) / 2, y0 + roomHeight, doorWidth, 1);
            }

            // Spawn ring in the centre room (the pre-game lobby area).
            var centre = Vector2.zero;
            for (int i = 0; i < GameInfo.MaxPlayers; i++)
            {
                float a = i * Mathf.PI * 2f / GameInfo.MaxPlayers;
                _spawnPoints.Add(centre + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * 2.5f);
            }
        }

        void Carve(int x0, int y0, int w, int h)
        {
            for (int x = x0; x < x0 + w; x++)
            for (int y = y0; y < y0 + h; y++)
                _walls[x, y] = false;
        }

        Vector2 CellToWorld(float x, float y) => new(x - _w / 2f + 0.5f, y - _h / 2f + 0.5f);

        void Build()
        {
            var floor = CreateBlock("Floor", CellToWorld((_w - 1) / 2f, (_h - 1) / 2f), new Vector2(_w, _h), floorColor, -10);
            floor.transform.SetParent(transform, true);

            var wallRoot = new GameObject("Walls").transform;
            wallRoot.SetParent(transform, false);

            // Merge horizontal runs of wall cells into single colliders.
            for (int y = 0; y < _h; y++)
            {
                int x = 0;
                while (x < _w)
                {
                    if (!_walls[x, y]) { x++; continue; }
                    int start = x;
                    while (x < _w && _walls[x, y]) x++;
                    int len = x - start;

                    var wall = CreateBlock("Wall", CellToWorld(start + (len - 1) / 2f, y), new Vector2(len, 1), wallColor, 0);
                    wall.AddComponent<BoxCollider2D>();
                    wall.transform.SetParent(wallRoot, true);
                }
            }
        }

        static GameObject CreateBlock(string name, Vector2 position, Vector2 size, Color color, int order)
        {
            var go = new GameObject(name);
            go.transform.position = position;
            go.transform.localScale = new Vector3(size.x, size.y, 1);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = PlaceholderSprites.Square;
            sr.color = color;
            sr.sortingOrder = order;
            return go;
        }
    }
}
