using FactoryTycoon.Core;
using FactoryTycoon.Grid;
using UnityEngine;
using UnityEngine.InputSystem;

namespace FactoryTycoon.UI
{
    /// <summary>
    /// Full keyboard shortcut controller (automatically blocked while modals or text inputs are active):
    /// - Esc: Unified cancel / close drawer / toggle in-game Pause Menu
    /// - Space: Pause / Resume simulation
    /// - + / - (or Numpad +/-): Step speed up / down
    /// - F1..F7: Toggle Operations Tabs (Production, Supply, Contracts, HR, R&D, Company, Finance)
    /// - Home: Focus camera back on Main Factory #1
    /// - F9: Quick Save
    /// </summary>
    public sealed class TimeShortcutInput : MonoBehaviour
    {
        [SerializeField] private TimeController _timeController;
        [SerializeField] private GameplayHudController _hudController;
        [SerializeField] private FactorySessionController _sessionController;

        private void Awake()
        {
            if (_timeController == null) _timeController = FindAnyObjectByType<TimeController>();
            if (_hudController == null) _hudController = FindAnyObjectByType<GameplayHudController>();
            if (_sessionController == null) _sessionController = FindAnyObjectByType<FactorySessionController>();
        }

        private void Update()
        {
            var kb = Keyboard.current;
            if (kb == null) return;

            if (_hudController == null) _hudController = FindAnyObjectByType<GameplayHudController>();
            if (_sessionController == null) _sessionController = FindAnyObjectByType<FactorySessionController>();

            // Unified Esc always goes through GameplayHudController priority stack (even when pause/settings modal is open)
            if (kb.escapeKey.wasPressedThisFrame)
            {
                _hudController?.HandleEscapeKey();
                return;
            }

            // Block gameplay hotkeys while any modal or TextField has keyboard focus
            if (_hudController != null && _hudController.IsKeyboardCapturedByUi)
            {
                return;
            }

            if (_timeController != null)
            {
                if (kb.spaceKey.wasPressedThisFrame) _timeController.TogglePause();
                if (kb.equalsKey.wasPressedThisFrame || kb.numpadPlusKey.wasPressedThisFrame) _timeController.StepSpeedUp();
                if (kb.minusKey.wasPressedThisFrame || kb.numpadMinusKey.wasPressedThisFrame) _timeController.StepSpeedDown();
            }

            if (_hudController != null)
            {
                if (kb.f1Key.wasPressedThisFrame) _hudController.ToggleOpsTabIndex(0);
                if (kb.f2Key.wasPressedThisFrame) _hudController.ToggleOpsTabIndex(1);
                if (kb.f3Key.wasPressedThisFrame) _hudController.ToggleOpsTabIndex(2);
                if (kb.f4Key.wasPressedThisFrame) _hudController.ToggleOpsTabIndex(3);
                if (kb.f5Key.wasPressedThisFrame) _hudController.ToggleOpsTabIndex(4);
                if (kb.f6Key.wasPressedThisFrame) _hudController.ToggleOpsTabIndex(5);
                if (kb.f7Key.wasPressedThisFrame) _hudController.ToggleOpsTabIndex(6);
            }

            if (_sessionController != null)
            {
                if (kb.homeKey.wasPressedThisFrame) _sessionController.FocusFactorySite("factory_1");
                if (kb.f9Key.wasPressedThisFrame) _sessionController.SaveQuickGame("quicksave");
            }
        }
    }
}
