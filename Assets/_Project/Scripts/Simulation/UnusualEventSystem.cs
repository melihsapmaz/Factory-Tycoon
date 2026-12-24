using System;
using System.Collections.Generic;
using FactoryTycoon.Core;

namespace FactoryTycoon.Simulation
{
    public enum UnusualEventType
    {
        MachineBreakdown = 0,
        WorkplaceAccident = 1,
        PowerOutage = 2,
        TheftAttempt = 3,
        NaturalDisaster = 4
    }

    public sealed class UnusualEventRecord
    {
        public int DayOccurred { get; }
        public UnusualEventType EventType { get; }
        public string Title { get; }
        public string Description { get; }
        public int NetFinancialLoss { get; }
        public bool WasMitigated { get; }

        public UnusualEventRecord(int dayOccurred, UnusualEventType eventType, string title, string description, int netFinancialLoss, bool wasMitigated)
        {
            DayOccurred = dayOccurred;
            EventType = eventType;
            Title = title;
            Description = description;
            NetFinancialLoss = Math.Max(0, netFinancialLoss);
            WasMitigated = wasMitigated;
        }
    }

    /// <summary>
    /// Phase 5 Rare Unusual Events engine per Docs/GDD.md Section 9.5 & Docs/Balance.md Section 7.2:
    /// - Zero random negative events during the first 28 days (4 weeks / Period 1).
    /// - Minimum 14 calendar days between any two random negative events company-wide.
    /// - No positive random events.
    /// - Mitigated by player investments: OSHA (workplace accident), Security Instinct (theft), Disaster Insurance (disaster).
    /// </summary>
    public sealed class UnusualEventSystem
    {
        private readonly EventsAndStrikeBalanceConfig _balance;
        private readonly Random _rng;
        private readonly List<UnusualEventRecord> _history = new List<UnusualEventRecord>();

        public event Action<UnusualEventRecord> OnEventTriggered;

        public int LastEventDay { get; private set; } = -1000;
        public IReadOnlyList<UnusualEventRecord> History => _history;
        public UnusualEventRecord LatestEvent => _history.Count > 0 ? _history[_history.Count - 1] : null;

        public UnusualEventSystem(EventsAndStrikeBalanceConfig balance = null, int randomSeed = 505)
        {
            _balance = balance ?? EventsAndStrikeBalanceConfig.CreateDefault();
            _rng = new Random(randomSeed);
        }

        public bool CanTriggerRandomEvent(int currentGameDay)
        {
            if (currentGameDay < _balance.InitialGracePeriodDays) return false;
            return (currentGameDay - LastEventDay) >= _balance.MinDaysBetweenRandomEvents;
        }

        public UnusualEventRecord EvaluateDaily(
            int currentGameDay,
            HrSystem hr,
            CompanyFinances finances,
            bool hasRunningMachines,
            double priceIndex = 1.0,
            bool hasSecurityPostBuilding = false,
            double securityPostMitigation = 0.65)
        {
            if (!CanTriggerRandomEvent(currentGameDay)) return null;
            if (_rng.NextDouble() >= _balance.DailyRandomEventBaseChance) return null;

            UnusualEventType picked = PickEventType(hasRunningMachines);
            return TriggerSpecificEvent(currentGameDay, picked, hr, finances, priceIndex, hasSecurityPostBuilding, securityPostMitigation);
        }

        public UnusualEventRecord TriggerSpecificEvent(
            int currentGameDay,
            UnusualEventType eventType,
            HrSystem hr,
            CompanyFinances finances,
            double priceIndex = 1.0,
            bool hasSecurityPostBuilding = false,
            double securityPostMitigation = 0.65)
        {
            double scale = Math.Max(0.5, priceIndex);
            UnusualEventRecord rec;

            switch (eventType)
            {
                case UnusualEventType.MachineBreakdown:
                {
                    int cost = (int)Math.Round(_balance.MachineBreakdownRepairCost * scale);
                    finances?.DeductMandatory(cost, "Event:MachineBreakdown");
                    rec = new UnusualEventRecord(
                        currentGameDay,
                        eventType,
                        Loc.Bi("Makine Arızası", "Machine Breakdown"),
                        Loc.Bi(
                            $"Üretim hattında ani mekanik arıza çıktı. Acil bakım ve yedek parça gideri: -{Loc.FormatCash(cost)}.",
                            $"Sudden mechanical failure on the production line. Emergency repair & parts cost: -{Loc.FormatCash(cost)}."),
                        cost,
                        wasMitigated: false);
                    break;
                }

                case UnusualEventType.WorkplaceAccident:
                {
                    bool hasOsha = hr != null && hr.IsServiceActive(BusinessServiceType.Osha);
                    int avgAttention = GetAverageOperatorAttention(hr);
                    double mitigation = hasOsha ? _balance.OshaAccidentMitigationFactor : 0.0;
                    if (avgAttention >= 75) mitigation = Math.Min(0.85, mitigation + 0.20);

                    int rawCost = (int)Math.Round(_balance.WorkplaceAccidentCost * scale);
                    int netCost = (int)Math.Round(rawCost * (1.0 - mitigation));
                    finances?.DeductMandatory(netCost, "Event:WorkplaceAccident");

                    int moodHit = hasOsha ? Math.Min(-1, _balance.WorkplaceAccidentHappinessDelta / 2) : _balance.WorkplaceAccidentHappinessDelta;
                    ApplyHappinessDelta(hr, moodHit);

                    string desc = hasOsha
                        ? Loc.Bi(
                            $"Küçük iş kazası İSG önlemleriyle hafif atlatıldı! Gider: -{Loc.FormatCash(netCost)} (Mutluluk {moodHit}).",
                            $"Minor workplace incident contained by OSHA measures! Cost: -{Loc.FormatCash(netCost)} (Morale {moodHit}).")
                        : Loc.Bi(
                            $"Atölyede iş kazası yaşandı! Tedavi & tazminat: -{Loc.FormatCash(netCost)} (Mutluluk {moodHit}). İSG açılması önerilir.",
                            $"Workplace accident occurred! Medical & compensation: -{Loc.FormatCash(netCost)} (Morale {moodHit}). Enable OSHA.");

                    rec = new UnusualEventRecord(currentGameDay, eventType, Loc.Bi("İş Kazası", "Workplace Accident"), desc, netCost, wasMitigated: hasOsha);
                    break;
                }

                case UnusualEventType.PowerOutage:
                {
                    int fuelCost = (int)Math.Round(_balance.PowerOutageGeneratorFuelCost * scale);
                    finances?.DeductMandatory(fuelCost, "Event:PowerOutageGenerator");
                    rec = new UnusualEventRecord(
                        currentGameDay,
                        eventType,
                        Loc.Bi("Elektrik Kesintisi", "Power Outage"),
                        Loc.Bi(
                            $"Sanayi bölgesinde şebeke kesintisi oldu. Jeneratör devreye alındı; yakıt gideri: -{Loc.FormatCash(fuelCost)}.",
                            $"Industrial grid blackout! Backup generator kicked in; fuel cost: -{Loc.FormatCash(fuelCost)}."),
                        fuelCost,
                        wasMitigated: true);
                    break;
                }

                case UnusualEventType.TheftAttempt:
                {
                    int bestSecurity = GetBestSecurityInstinct(hr);
                    bool prevented = bestSecurity >= _balance.SecurityPreventionMinInstinct;
                    if (prevented)
                    {
                        rec = new UnusualEventRecord(
                            currentGameDay,
                            eventType,
                            Loc.Bi("Hırsızlık Engellendi", "Theft Prevented"),
                            Loc.Bi(
                                $"Güvenlik personeli (İçgüdü {bestSecurity}) gece hırsızlık girişimini durdurdu! Kayıp: 0 $.",
                                $"Security guard (Instinct {bestSecurity}) stopped a night break-in! Loss: $0."),
                            0,
                            wasMitigated: true);
                    }
                    else if (hasSecurityPostBuilding)
                    {
                        double mit = Math.Clamp(securityPostMitigation, 0.0, 0.95);
                        int loss = (int)Math.Round(_balance.TheftBaseLoss * scale * (1.0 - mit));
                        finances?.DeductMandatory(loss, "Event:TheftLossMitigated");
                        rec = new UnusualEventRecord(
                            currentGameDay,
                            eventType,
                            Loc.Bi("Hırsızlık (Güvenlik Noktası Müdahalesi)", "Theft (Security Post Response)"),
                            Loc.Bi(
                                $"Güvenlik Noktası kameraları/bariyeri sayesinde kayıp %{mit * 100:0} azaltıldı! Net kayıp: -{Loc.FormatCash(loss)}.",
                                $"Security Post cameras & gate reduced losses by {mit * 100:0}%! Net loss: -{Loc.FormatCash(loss)}."),
                            loss,
                            wasMitigated: true);
                    }
                    else
                    {
                        int loss = (int)Math.Round(_balance.TheftBaseLoss * scale);
                        finances?.DeductMandatory(loss, "Event:TheftLoss");
                        rec = new UnusualEventRecord(
                            currentGameDay,
                            eventType,
                            Loc.Bi("Depoda Hırsızlık", "Warehouse Theft"),
                            Loc.Bi(
                                $"Güvenlik yetersizliği nedeniyle tesis hırsızlığa uğradı! Zarar: -{Loc.FormatCash(loss)}.",
                                $"The facility was burglarized due to low security! Loss: -{Loc.FormatCash(loss)}."),
                            loss,
                            wasMitigated: false);
                    }
                    break;
                }

                default: // NaturalDisaster
                {
                    bool insured = hr != null && hr.IsServiceActive(BusinessServiceType.DisasterInsurance);
                    int rawDamage = (int)Math.Round(_balance.NaturalDisasterBaseDamage * scale);
                    int netDamage = insured
                        ? (int)Math.Round(rawDamage * (1.0 - _balance.InsuranceCoverageRate))
                        : rawDamage;
                    finances?.DeductMandatory(netDamage, "Event:NaturalDisaster");

                    string desc = insured
                        ? Loc.Bi(
                            $"Fırtına hasarı oluştu; Afet Sigortası %{Math.Round(_balance.InsuranceCoverageRate * 100)}'ini karşıladı! Net gider: -{Loc.FormatCash(netDamage)}.",
                            $"Storm damage occurred; Disaster Insurance covered {Math.Round(_balance.InsuranceCoverageRate * 100)}%! Net cost: -{Loc.FormatCash(netDamage)}.")
                        : Loc.Bi(
                            $"Şiddetli fırtına tesiste hasar verdi! Sigortasız onarım gideri: -{Loc.FormatCash(netDamage)}.",
                            $"Severe storm damaged the facility! Uninsured repair cost: -{Loc.FormatCash(netDamage)}.");

                    rec = new UnusualEventRecord(currentGameDay, UnusualEventType.NaturalDisaster, Loc.Bi("Doğal Afet", "Natural Disaster"), desc, netDamage, wasMitigated: insured);
                    break;
                }
            }

            LastEventDay = currentGameDay;
            _history.Add(rec);
            OnEventTriggered?.Invoke(rec);
            return rec;
        }

        private UnusualEventType PickEventType(bool hasRunningMachines)
        {
            int roll = _rng.Next(0, 100);
            if (roll < 30 && hasRunningMachines) return UnusualEventType.MachineBreakdown;
            if (roll < 55) return UnusualEventType.PowerOutage;
            if (roll < 75) return UnusualEventType.WorkplaceAccident;
            if (roll < 90) return UnusualEventType.TheftAttempt;
            return UnusualEventType.NaturalDisaster;
        }

        private static int GetAverageOperatorAttention(HrSystem hr)
        {
            if (hr == null) return 50;
            int sum = 0, count = 0;
            for (int i = 0; i < hr.Employees.Count; i++)
            {
                if (hr.Employees[i].Role == StaffRole.ProductionOperator)
                {
                    sum += hr.Employees[i].Stats.TertiarySkill;
                    count++;
                }
            }
            return count == 0 ? 50 : sum / count;
        }

        private static int GetBestSecurityInstinct(HrSystem hr)
        {
            if (hr == null) return 0;
            int best = 0;
            for (int i = 0; i < hr.Employees.Count; i++)
            {
                if (hr.Employees[i].Role == StaffRole.Security)
                {
                    best = Math.Max(best, hr.Employees[i].Stats.PrimarySkill + hr.GetTeamworkBonus(hr.Employees[i]));
                }
            }
            return best;
        }

        private static void ApplyHappinessDelta(HrSystem hr, int delta)
        {
            if (hr == null || delta == 0) return;
            for (int i = 0; i < hr.Employees.Count; i++)
            {
                hr.Employees[i].AdjustHappiness(delta);
            }
        }
    }
}
