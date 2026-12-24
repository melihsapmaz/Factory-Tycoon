using FactoryTycoon.Audio;
using FactoryTycoon.Core;
using FactoryTycoon.Grid;
using FactoryTycoon.Simulation;
using UnityEngine;

namespace FactoryTycoon.UI
{
    /// <summary>
    /// Bridges live gameplay, UI, Grid, and Simulation events into FactoryAudioManager
    /// while preserving strict one-way asmdef boundaries (Audio never depends on Simulation/Grid).
    /// </summary>
    public sealed class GameplayAudioBridge : MonoBehaviour
    {
        [SerializeField] private FactoryAudioManager _audio;
        [SerializeField] private FactorySessionController _session;
        [SerializeField] private GridSystemView _grid;
        [SerializeField] private GameplayHudController _hud;
        [SerializeField] private TimeController _time;

        private bool _subscribed;

        private void Awake()
        {
            if (!_audio) _audio = GetComponent<FactoryAudioManager>() ?? FindAnyObjectByType<FactoryAudioManager>();
            if (!_session) _session = FindAnyObjectByType<FactorySessionController>();
            if (!_grid) _grid = FindAnyObjectByType<GridSystemView>();
            if (!_hud) _hud = FindAnyObjectByType<GameplayHudController>();
            if (!_time) _time = FindAnyObjectByType<TimeController>();
        }

        private void OnEnable()
        {
            Subscribe();
        }

        private void Start()
        {
            // Ensure late-initialized references are subscribed cleanly
            Subscribe();
        }

        private void OnDisable()
        {
            Unsubscribe();
        }

        private void Update()
        {
            if (_audio == null || _session == null) return;
            bool running = _session.IsSessionStarted
                && _session.IsAnyMachineActivelyRunning
                && (_time == null || _time.Clock.Speed != GameSpeed.Paused);
            _audio.SetFactoryMachineryActive(running);
        }

        private void Subscribe()
        {
            if (_subscribed || _audio == null) return;
            _subscribed = true;

            if (_hud != null)
            {
                _hud.OnUiClickSfx += HandleUiClick;
            }

            if (_grid != null)
            {
                _grid.Grid.OnBuildingPlaced += HandleBuildingPlaced;
                _grid.Construction.OnCompleted += HandleBuildingCompleted;
            }

            if (_session != null)
            {
                _session.OnSubsystemsRebuilt += HandleSubsystemsRebuilt;
                _session.OnShippingTruckDispatched += HandleShippingDispatched;
                _session.OnRawMaterialsDepleted += HandleWarning;
                if (_session.Production != null) _session.Production.OnOrderCompleted += HandleOrderCompleted;
                if (_session.Research != null)
                {
                    _session.Research.OnProductUnlocked += HandleResearchUnlocked;
                    _session.Research.OnProductLevelUpgraded += HandleResearchUpgraded;
                }
                if (_session.Progression != null) _session.Progression.OnMilestoneCompleted += HandleMilestone;
                if (_session.BuildingUpgrades != null) _session.BuildingUpgrades.OnUpgradeCompleted += HandleUpgradeCompleted;
                if (_session.MultiFactory != null) _session.MultiFactory.OnRetailDailySale += HandleRetailSale;
                if (_session.Strike != null) _session.Strike.OnStrikeStarted += HandleStrikeStarted;
                if (_session.UnusualEvents != null) _session.UnusualEvents.OnEventTriggered += HandleUnusualEvent;
                if (_session.Tutorial != null)
                {
                    _session.Tutorial.OnStepCompleted += HandleTutorialStepCompleted;
                    _session.Tutorial.OnTutorialCompleted += HandleTutorialCompleted;
                }
            }
        }

        private void Unsubscribe()
        {
            if (!_subscribed) return;
            _subscribed = false;

            if (_hud != null)
            {
                _hud.OnUiClickSfx -= HandleUiClick;
            }

            if (_grid != null)
            {
                _grid.Grid.OnBuildingPlaced -= HandleBuildingPlaced;
                _grid.Construction.OnCompleted -= HandleBuildingCompleted;
            }

            if (_session != null)
            {
                _session.OnSubsystemsRebuilt -= HandleSubsystemsRebuilt;
                _session.OnShippingTruckDispatched -= HandleShippingDispatched;
                _session.OnRawMaterialsDepleted -= HandleWarning;
                if (_session.Production != null) _session.Production.OnOrderCompleted -= HandleOrderCompleted;
                if (_session.Research != null)
                {
                    _session.Research.OnProductUnlocked -= HandleResearchUnlocked;
                    _session.Research.OnProductLevelUpgraded -= HandleResearchUpgraded;
                }
                if (_session.Progression != null) _session.Progression.OnMilestoneCompleted -= HandleMilestone;
                if (_session.BuildingUpgrades != null) _session.BuildingUpgrades.OnUpgradeCompleted -= HandleUpgradeCompleted;
                if (_session.MultiFactory != null) _session.MultiFactory.OnRetailDailySale -= HandleRetailSale;
                if (_session.Strike != null) _session.Strike.OnStrikeStarted -= HandleStrikeStarted;
                if (_session.UnusualEvents != null) _session.UnusualEvents.OnEventTriggered -= HandleUnusualEvent;
                if (_session.Tutorial != null)
                {
                    _session.Tutorial.OnStepCompleted -= HandleTutorialStepCompleted;
                    _session.Tutorial.OnTutorialCompleted -= HandleTutorialCompleted;
                }
            }
        }

        private void HandleSubsystemsRebuilt()
        {
            Unsubscribe();
            Subscribe();
        }

        private void HandleUiClick() => _audio?.PlaySfx(SoundEffectId.UiClick, 0.85f, 0.04f);
        private void HandleBuildingPlaced(PlacedBuilding _) => _audio?.PlaySfx(SoundEffectId.BuildPlace, 1.0f, 0.05f);
        private void HandleBuildingCompleted(ConstructionRecord _) => _audio?.PlaySfx(SoundEffectId.BuildComplete, 0.95f, 0.02f);
        private void HandleShippingDispatched(string _) => _audio?.PlaySfx(SoundEffectId.CashRegister, 1.0f, 0.02f);
        private void HandleOrderCompleted(ProductionOrder _) => _audio?.PlaySfx(SoundEffectId.ContractSigned, 0.80f, 0.02f);
        private void HandleResearchUnlocked(string _) => _audio?.PlaySfx(SoundEffectId.ResearchComplete, 1.0f, 0.01f);
        private void HandleResearchUpgraded(string _, int __) => _audio?.PlaySfx(SoundEffectId.ResearchComplete, 0.95f, 0.02f);
        private void HandleMilestone(MilestoneDefinition _) => _audio?.PlaySfx(SoundEffectId.MilestoneFanfare, 1.0f, 0f);
        private void HandleUpgradeCompleted(string _, int __) => _audio?.PlaySfx(SoundEffectId.MilestoneFanfare, 0.90f, 0.02f);
        private void HandleRetailSale(RetailSaleResult _) => _audio?.PlaySfx(SoundEffectId.CashRegister, 0.55f, 0.04f);
        private void HandleWarning() => _audio?.PlaySfx(SoundEffectId.WarningAlert, 0.95f, 0f);
        private void HandleStrikeStarted(StrikeDemand _) => _audio?.PlaySfx(SoundEffectId.StrikeAlarm, 1.0f, 0f);
        private void HandleUnusualEvent(UnusualEventRecord _) => _audio?.PlaySfx(SoundEffectId.WarningAlert, 0.95f, 0f);
        private void HandleTutorialStepCompleted(TutorialStepId _) => _audio?.PlaySfx(SoundEffectId.ContractSigned, 0.78f, 0.02f);
        private void HandleTutorialCompleted() => _audio?.PlaySfx(SoundEffectId.MilestoneFanfare, 1.0f, 0f);
    }
}
