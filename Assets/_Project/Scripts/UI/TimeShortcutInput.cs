using FactoryTycoon.Core;
using UnityEngine;
using UnityEngine.InputSystem;

namespace FactoryTycoon.UI
{
    /// <summary>
    /// Keyboard shortcuts for TimeController (non-conflicting with 1-4 building hotkeys):
    /// Space = Pause/Resume, + / - = Step speed up/down, F1..F6 = 1x, 2x, 3x, 4x, 6x, 8x.
    /// </summary>
    public sealed class TimeShortcutInput : MonoBehaviour
    {
        [SerializeField] private TimeController _timeController;

        private void Awake()
        {
            if (_timeController == null)
            {
                _timeController = FindAnyObjectByType<TimeController>();
            }
        }

        private void Update()
        {
            if (_timeController == null)
            {
                return;
            }

            var kb = Keyboard.current;
            if (kb == null)
            {
                return;
            }

            if (kb.spaceKey.wasPressedThisFrame) _timeController.TogglePause();
            if (kb.equalsKey.wasPressedThisFrame || kb.numpadPlusKey.wasPressedThisFrame) _timeController.StepSpeedUp();
            if (kb.minusKey.wasPressedThisFrame || kb.numpadMinusKey.wasPressedThisFrame) _timeController.StepSpeedDown();

            if (kb.f1Key.wasPressedThisFrame) _timeController.SetSpeed(GameSpeed.Normal1x);
            if (kb.f2Key.wasPressedThisFrame) _timeController.SetSpeed(GameSpeed.Fast2x);
            if (kb.f3Key.wasPressedThisFrame) _timeController.SetSpeed(GameSpeed.Fast3x);
            if (kb.f4Key.wasPressedThisFrame) _timeController.SetSpeed(GameSpeed.Fast4x);
            if (kb.f5Key.wasPressedThisFrame) _timeController.SetSpeed(GameSpeed.Fast6x);
            if (kb.f6Key.wasPressedThisFrame) _timeController.SetSpeed(GameSpeed.Fast8x);
        }
    }
}
