using DiceBastion.Domain;
using DiceSiege.UI;
using UnityEngine;

namespace DiceSiege.Dice
{
    /// <summary>
    /// Touch and mouse input for throwing: press, pull back, release. It only reads the screen and tells
    /// <see cref="DieThrower"/> which die is aimed, where and how hard; the throw itself stays there.
    /// VR controllers get their own input class that uses the same three calls.
    /// </summary>
    public class TouchThrowInput
    {
        private const float CmPerInch = 2.54f;

        private readonly DieThrower _thrower;
        private readonly Camera _camera;
        private readonly float _maxSideAngleDeg;

        private Vector2 _startScreen;
        private Vector3 _lastDirection = Vector3.forward;
        private Plane _ground = new Plane(Vector3.up, Vector3.zero);

        public TouchThrowInput(DieThrower thrower, Camera camera, float maxSideAngleDeg)
        {
            _thrower = thrower;
            _camera = camera;
            _maxSideAngleDeg = maxSideAngleDeg;
        }

        /// <summary>Reads one frame of input. Call once per frame while throwing is allowed.</summary>
        public void Tick()
        {
            if (!_thrower.HasActiveDie && Input.GetMouseButtonDown(0)) TryPick(Input.mousePosition);
            if (!_thrower.HasActiveDie) return;

            Vector2 current = Input.mousePosition;
            ThrowRules rules = _thrower.Config.Rules;
            float pullCm = (current - _startScreen).magnitude / Dpi() * CmPerInch;
            _thrower.SetAim(rules.IsArmed(pullCm), Direction(_startScreen, current), rules.Power(rules.PullRatio(pullCm)));

            if (Input.GetMouseButtonUp(0)) _thrower.ReleaseAim();
        }

        private void TryPick(Vector2 screen)
        {
            if (_thrower.Config.bottomHalfOnly && screen.y >= Screen.height * 0.5f) return;
            if (UiInput.IsPointerOverUI(screen)) return;   // a tap on a button does not throw

            int die = NearestReadyDie(screen);
            if (die < 0) return;
            _thrower.BeginAim(die);
            _startScreen = screen;
        }

        /// <summary>The ready die closest to the touch on the screen's x axis, or -1.</summary>
        private int NearestReadyDie(Vector2 screen)
        {
            int best = -1;
            float bestDistance = float.MaxValue;
            for (int i = 0; i < _thrower.Count; i++)
            {
                DieBody die = _thrower.Dice[i];
                if (die.State != DieState.Held || _thrower.IsFrozen(i)) continue;
                float distance = Mathf.Abs(_camera.WorldToScreenPoint(die.Body.position).x - screen.x);
                if (distance < bestDistance) { bestDistance = distance; best = i; }
            }
            return best;
        }

        /// <summary>Slingshot: the die flies opposite to the pull. Keeps the last direction when the pull has none.</summary>
        private Vector3 Direction(Vector2 start, Vector2 current)
        {
            if (TryGround(start, out var from) && TryGround(current, out var to))
            {
                Vector3 pull = from - to;
                pull.y = 0f;
                if (pull.sqrMagnitude > 1e-6f)
                {
                    float angle = Vector3.SignedAngle(Vector3.forward, pull.normalized, Vector3.up);
                    angle = Mathf.Clamp(angle, -_maxSideAngleDeg, _maxSideAngleDeg);
                    _lastDirection = Quaternion.Euler(0f, angle, 0f) * Vector3.forward;
                }
            }
            return _lastDirection;
        }

        private bool TryGround(Vector2 screen, out Vector3 point)
        {
            var ray = _camera.ScreenPointToRay(screen);
            if (_ground.Raycast(ray, out float enter)) { point = ray.GetPoint(enter); return true; }
            point = default;
            return false;
        }

        private float Dpi()
        {
            var config = _thrower.Config;
#if UNITY_EDITOR
            // In the editor Screen.dpi belongs to the monitor; measure the Game view like a phone instead.
            return Screen.width / Mathf.Max(0.5f, config.editorPhoneWidthInches);
#else
            return Screen.dpi > 1f ? Screen.dpi : config.fallbackDpi;
#endif
        }
    }
}
