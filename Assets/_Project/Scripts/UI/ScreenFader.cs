using System;
using UnityEngine;

namespace Spy.UI
{
    /// <summary>Full-screen fade to/from black, used for area transitions. Creates itself on first use.</summary>
    public class ScreenFader : MonoBehaviour
    {
        static ScreenFader _instance;

        float _alpha, _from, _to, _start, _duration;
        Action _onDone;

        static ScreenFader Instance
        {
            get
            {
                if (_instance == null)
                {
                    var go = new GameObject("ScreenFader");
                    DontDestroyOnLoad(go);
                    _instance = go.AddComponent<ScreenFader>();
                }
                return _instance;
            }
        }

        public static bool IsBlack => _instance != null && _instance._alpha >= 0.99f;

        public static void FadeOut(float seconds, Action onDone = null) => Instance.Begin(1f, seconds, onDone);
        public static void FadeIn(float seconds, Action onDone = null) => Instance.Begin(0f, seconds, onDone);

        void Begin(float target, float seconds, Action onDone)
        {
            // An interrupted fade's callback is dropped on purpose (e.g. a door request that timed out).
            _from = _alpha;
            _to = target;
            _start = Time.unscaledTime;
            _duration = Mathf.Max(0.0001f, seconds);
            _onDone = onDone;
        }

        void Update()
        {
            if (_onDone == null && Mathf.Approximately(_alpha, _to)) return;
            float t = Mathf.Clamp01((Time.unscaledTime - _start) / _duration);
            _alpha = Mathf.Lerp(_from, _to, t);
            if (t >= 1f)
            {
                var done = _onDone;
                _onDone = null;
                done?.Invoke();
            }
        }

        void OnGUI()
        {
            if (_alpha <= 0.001f) return;
            GUI.depth = -1000;
            var old = GUI.color;
            GUI.color = new Color(0, 0, 0, _alpha);
            GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), Texture2D.whiteTexture);
            GUI.color = old;
        }
    }
}
