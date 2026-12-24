using System;
using System.Collections.Generic;
using FactoryTycoon.Core;

namespace FactoryTycoon.Simulation
{
    public enum StaffRole
    {
        Hr = 0,
        Accounting = 1,
        Purchasing = 2,
        SalesMarketing = 3,
        ProductionOperator = 4,
        RawWarehouse = 5,
        ShippingWarehouse = 6,
        Driver = 7,
        RndEngineer = 8,
        ProductEngineer = 9,
        Security = 10,
        RetailSales = 11
    }

    public enum OperatorTitle
    {
        Apprentice = 0,          // Çırak (0h)
        Operator = 1,            // Üretim Operatörü (200h)
        SeniorOperator = 2,      // Kıdemli Operatör (1.000h)
        Foreman = 3,             // Ustabaşı (2.500h)
        ProductionChief = 4      // Üretim Şefi (5.000h)
    }

    public enum BusinessServiceType
    {
        Cafeteria = 0,          // Replaces default FoodTruck when built
        Cleaning = 1,
        Osha = 2,               // İSG
        StaffTraining = 3,
        DisasterInsurance = 4
    }

    /// <summary>
    /// 6-axis positive radar profile (1-100, higher is always better) per Docs/GDD.md Section 8.1.
    /// Salary expectation is tracked outside the radar as currency.
    /// </summary>
    [Serializable]
    public sealed class EmployeeRadarStats
    {
        // 3 Common positive attributes across all roles
        public int Loyalty { get; private set; }      // Bağlılık
        public int Resilience { get; private set; }   // Dayanıklılık
        public int Intelligence { get; private set; } // Zekâ (sets max growth potential ceiling)

        // 3 Role-specific positive attributes (mapped by role label)
        public int PrimarySkill { get; private set; }   // e.g. ProductionQuality / Scouting / TaxIncentive / Negotiation / ResearchSkill / SpaceManagement / DeliverySpeed / Instinct
        public int SecondarySkill { get; private set; } // e.g. WorkSpeed / Persuasion / Calculation / ResearchSpeed / VehicleMaintenance / PrestigeImpact
        public int TertiarySkill { get; private set; }  // e.g. Teamwork / Caution (Dikkat) / SpaceManagement

        public EmployeeRadarStats(int loyalty, int resilience, int intelligence, int primarySkill, int secondarySkill, int tertiarySkill)
        {
            Loyalty = Math.Clamp(loyalty, 1, 100);
            Resilience = Math.Clamp(resilience, 1, 100);
            Intelligence = Math.Clamp(intelligence, 1, 100);
            PrimarySkill = Math.Clamp(primarySkill, 1, 100);
            SecondarySkill = Math.Clamp(secondarySkill, 1, 100);
            TertiarySkill = Math.Clamp(tertiarySkill, 1, 100);
        }

        public int MaxPotentialCeiling => Math.Clamp(50 + Intelligence / 2, 55, 100);

        public void AdjustLoyalty(int delta) => Loyalty = Math.Clamp(Loyalty + delta, 1, 100);

        /// <summary>
        /// Multi-directional skill growth capped by Intelligence-driven potential ceiling.
        /// </summary>
        public void ApplyPeriodExperienceGrowth(int primaryGain, int secondaryGain, int tertiaryGain)
        {
            int cap = MaxPotentialCeiling;
            if (primaryGain > 0 && PrimarySkill < cap) PrimarySkill = Math.Min(cap, PrimarySkill + primaryGain);
            if (secondaryGain > 0 && SecondarySkill < cap) SecondarySkill = Math.Min(cap, SecondarySkill + secondaryGain);
            if (tertiaryGain > 0 && TertiarySkill < cap) TertiarySkill = Math.Min(cap, TertiarySkill + tertiaryGain);
        }

        public static (string Primary, string Secondary, string Tertiary) GetRoleAxisLabelsTr(StaffRole role)
        {
            return role switch
            {
                StaffRole.Hr => (Loc.Bi("Keşfedicilik", "Scouting"), Loc.Bi("İkna Kabiliyeti", "Persuasion"), Loc.Bi("Takım Çalışması", "Teamwork")),
                StaffRole.Accounting => (Loc.Bi("Teşvik Bilgisi", "Tax Incentives"), Loc.Bi("Hesaplama Yeteneği", "Accounting"), Loc.Bi("Takım Çalışması", "Teamwork")),
                StaffRole.Purchasing => (Loc.Bi("Pazarlık Becerisi", "Negotiation"), Loc.Bi("Keşfedicilik", "Sourcing"), Loc.Bi("Takım Çalışması", "Teamwork")),
                StaffRole.SalesMarketing => (Loc.Bi("Pazarlık Becerisi", "Negotiation"), Loc.Bi("Keşfedicilik", "Lead Gen"), Loc.Bi("Takım Çalışması", "Teamwork")),
                StaffRole.ProductionOperator => (Loc.Bi("Üretim Kalitesi", "Build Quality"), Loc.Bi("Çalışma Hızı", "Work Speed"), Loc.Bi("Dikkat", "Focus")),
                StaffRole.RawWarehouse => (Loc.Bi("Alan Yönetimi", "Space Mgmt"), Loc.Bi("Çalışma Hızı", "Work Speed"), Loc.Bi("Dikkat", "Focus")),
                StaffRole.ShippingWarehouse => (Loc.Bi("Alan Yönetimi", "Space Mgmt"), Loc.Bi("Çalışma Hızı", "Work Speed"), Loc.Bi("Dikkat", "Focus")),
                StaffRole.Driver => (Loc.Bi("Sevkiyat Hızı", "Driving Speed"), Loc.Bi("Araç Bakımı", "Maintenance"), Loc.Bi("Dikkat", "Focus")),
                StaffRole.RndEngineer => (Loc.Bi("Araştırma Yeteneği", "Research Skill"), Loc.Bi("Araştırma Hızı", "Research Speed"), Loc.Bi("Takım Çalışması", "Teamwork")),
                StaffRole.ProductEngineer => (Loc.Bi("Geliştirme Yeteneği", "Dev Skill"), Loc.Bi("Geliştirme Hızı", "Dev Speed"), Loc.Bi("Takım Çalışması", "Teamwork")),
                StaffRole.Security => (Loc.Bi("İçgüdü", "Instinct"), Loc.Bi("Prestij Etkisi", "Prestige Impact"), Loc.Bi("Takım Çalışması", "Teamwork")),
                StaffRole.RetailSales => (Loc.Bi("Çalışma Hızı", "Sales Speed"), Loc.Bi("Prestij Etkisi", "Prestige Impact"), Loc.Bi("Alan Yönetimi", "Store Mgmt")),
                _ => (Loc.Bi("Ana Yetenek", "Primary Skill"), Loc.Bi("İkincil Yetenek", "Secondary Skill"), Loc.Bi("Uyum", "Cooperation"))
            };
        }

        public static bool UsesTeamworkSynergy(StaffRole role)
        {
            return role == StaffRole.Hr
                || role == StaffRole.Accounting
                || role == StaffRole.Purchasing
                || role == StaffRole.SalesMarketing
                || role == StaffRole.RndEngineer
                || role == StaffRole.ProductEngineer
                || role == StaffRole.Security;
        }
    }

    public sealed class Employee
    {
        public string Id { get; }
        public string FullName { get; }
        public StaffRole Role { get; }
        public string FactoryId { get; private set; }
        public EmployeeRadarStats Stats { get; }

        public int AgeYears { get; private set; }
        public int AgeDayRemainder { get; private set; }
        public int ServiceDays { get; private set; }
        public double ActiveWorkedHours { get; private set; }
        public int PeriodSalary { get; private set; }
        public int Happiness { get; private set; }
        public int LowMoraleConsecutiveDays { get; private set; }

        public int LastRaiseYear { get; private set; }
        public double RaisedPercentThisYear { get; private set; }
        public bool HasAge60Notice { get; internal set; }
        public bool HasAge64Warning { get; internal set; }

        public double ServiceYears => (double)ServiceDays / SimulationClock.DaysPerYear;
        public double EfficiencyMultiplier => HrAndResearchBalanceConfig.GetEfficiencyMultiplierForHappiness(Happiness);

        public Employee(
            string id,
            string fullName,
            StaffRole role,
            int ageYears,
            int periodSalary,
            EmployeeRadarStats stats,
            int initialHappiness = 80,
            string factoryId = "factory_1",
            int initialServiceDays = 0)
        {
            Id = id;
            FullName = fullName;
            Role = role;
            AgeYears = Math.Max(18, ageYears);
            PeriodSalary = Math.Max(100, periodSalary);
            Stats = stats;
            Happiness = Math.Clamp(initialHappiness, 0, 100);
            FactoryId = factoryId;
            ServiceDays = Math.Max(0, initialServiceDays);
        }

        public void TransferToFactory(string newFactoryId)
        {
            // GDD v0.4: Tenure (ServiceDays) is preserved when transferring between company factories
            if (!string.IsNullOrEmpty(newFactoryId))
            {
                FactoryId = newFactoryId;
            }
        }

        public void SetHappiness(int value) => Happiness = Math.Clamp(value, 0, 100);
        public void AdjustHappiness(int delta) => Happiness = Math.Clamp(Happiness + delta, 0, 100);

        public void RecordActiveWorkHours(double hours)
        {
            if (hours > 0.0)
            {
                ActiveWorkedHours += hours;
            }
        }

        public OperatorTitle GetOperatorTitle(HrAndResearchBalanceConfig balance)
        {
            var b = balance ?? HrAndResearchBalanceConfig.CreateDefault();
            if (ActiveWorkedHours >= b.TitleProductionChiefHours) return OperatorTitle.ProductionChief;
            if (ActiveWorkedHours >= b.TitleForemanHours) return OperatorTitle.Foreman;
            if (ActiveWorkedHours >= b.TitleSeniorOperatorHours) return OperatorTitle.SeniorOperator;
            if (ActiveWorkedHours >= b.TitleOperatorHours) return OperatorTitle.Operator;
            return OperatorTitle.Apprentice;
        }

        public static string GetOperatorTitleTr(OperatorTitle title)
        {
            return title switch
            {
                OperatorTitle.ProductionChief => Loc.Bi("Üretim Şefi", "Production Chief"),
                OperatorTitle.Foreman => Loc.Bi("Ustabaşı", "Foreman"),
                OperatorTitle.SeniorOperator => Loc.Bi("Kıdemli Operatör", "Senior Operator"),
                OperatorTitle.Operator => Loc.Bi("Üretim Operatörü", "Machine Operator"),
                _ => Loc.Bi("Çırak", "Apprentice")
            };
        }

        public bool HasFiveYearProtection(HrAndResearchBalanceConfig balance)
        {
            var b = balance ?? HrAndResearchBalanceConfig.CreateDefault();
            return ServiceDays >= b.ResignationProtectionYears * SimulationClock.DaysPerYear;
        }

        /// <summary>
        /// Exact Balance.md formula: CurrentPeriodSalary * ServiceDays / 364 if ServiceDays >= 364, else 0.
        /// Voluntary resignation always yields 0.
        /// </summary>
        public int CalculateSeverancePay(bool isVoluntaryResignation = false)
        {
            if (isVoluntaryResignation || ServiceDays < SimulationClock.DaysPerYear)
            {
                return 0;
            }

            return (int)Math.Round((double)PeriodSalary * ServiceDays / SimulationClock.DaysPerYear, MidpointRounding.AwayFromZero);
        }

        internal void AdvanceOneCalendarDay(HrAndResearchBalanceConfig balance)
        {
            ServiceDays++;
            AgeDayRemainder++;
            if (AgeDayRemainder >= SimulationClock.DaysPerYear)
            {
                AgeDayRemainder = 0;
                AgeYears++;
            }

            if (Happiness < balance.ResignationHappinessThreshold && Stats.Loyalty < balance.ResignationLoyaltyThreshold)
            {
                LowMoraleConsecutiveDays++;
            }
            else
            {
                LowMoraleConsecutiveDays = 0;
            }
        }

        internal bool TryApplyAnnualRaise(int currentGameYear, double raisePercent, HrAndResearchBalanceConfig balance, double expectedRaisePercent)
        {
            if (raisePercent < 0.0) return false;

            // Reset yearly raise tracker on a new game year
            if (LastRaiseYear != currentGameYear)
            {
                LastRaiseYear = currentGameYear;
                RaisedPercentThisYear = 0.0;
            }
            else
            {
                // GDD v0.4: Only 1 raise action per employee per year (cannot split raises to exceed 5%)
                return false;
            }

            double clamped = Math.Min(raisePercent, balance.MaxAnnualRaisePercent);
            if (clamped > balance.MaxAnnualRaisePercent + 1e-9) return false;

            RaisedPercentThisYear = clamped;
            if (clamped > 0.0)
            {
                PeriodSalary = (int)Math.Round(PeriodSalary * (1.0 + clamped / 100.0), MidpointRounding.AwayFromZero);
            }

            // Morale & loyalty reaction vs expectation
            if (clamped + 0.01 >= expectedRaisePercent)
            {
                AdjustHappiness(clamped > expectedRaisePercent ? 6 : 3);
                Stats.AdjustLoyalty(clamped > expectedRaisePercent ? 4 : 2);
            }
            else
            {
                int shortfall = (int)Math.Ceiling(expectedRaisePercent - clamped);
                AdjustHappiness(-(shortfall * 4));
                Stats.AdjustLoyalty(-(shortfall * 3));
            }

            return true;
        }
    }

    public readonly struct SeveranceForecastReport
    {
        public int TotalPotentialSeverance { get; }
        public int RetiringWithinNextYearCount { get; }
        public int EstimatedNextYearRetirementPayout { get; }

        public SeveranceForecastReport(int totalPotentialSeverance, int retiringCount, int estimatedPayout)
        {
            TotalPotentialSeverance = totalPotentialSeverance;
            RetiringWithinNextYearCount = retiringCount;
            EstimatedNextYearRetirementPayout = estimatedPayout;
        }
    }

    public sealed class HrSystem
    {
        private static readonly string[] FirstNames = { "Ahmet", "Mehmet", "Ayşe", "Fatma", "Emre", "Zeynep", "Burak", "Elif", "Murat", "Selin", "Can", "Deniz" };
        private static readonly string[] LastNames = { "Yılmaz", "Kaya", "Demir", "Çelik", "Şahin", "Arslan", "Koç", "Aydın", "Öztürk", "Yıldız" };

        private readonly HrAndResearchBalanceConfig _balance;
        private readonly List<Employee> _employees = new List<Employee>();
        private readonly List<Employee> _candidates = new List<Employee>();
        private readonly HashSet<BusinessServiceType> _activeServices = new HashSet<BusinessServiceType>();
        private readonly Random _rng;

        private int _nextEmployeeNumber = 1;
        private double _annualPriceIndex = 1.0;
        private double _lastAnnualInflationRate = 0.03;

        public event Action<Employee> OnEmployeeHired;
        public event Action<Employee, string> OnEmployeeDeparted; // reason: Resigned, Fired, Retired
        public event Action<Employee, int> OnRetirementAlert;     // (employee, age 60 or 64)
        public event Action<double, double> OnAnnualInflationApplied; // (inflationRate, newPriceIndex)
        public event Action<Employee> OnEmergencyHrCandidateReady;

        public HrAndResearchBalanceConfig Balance => _balance;
        public IReadOnlyList<Employee> Employees => _employees;
        public IReadOnlyList<Employee> CandidatePool => _candidates;
        public double AnnualPriceIndex => _annualPriceIndex;
        public double LastAnnualInflationRate => _lastAnnualInflationRate;
        public bool IsEmergencyHrOfferActive { get; private set; }

        public HrSystem(HrAndResearchBalanceConfig balance = null, int randomSeed = 101)
        {
            _balance = balance ?? HrAndResearchBalanceConfig.CreateDefault();
            _rng = new Random(randomSeed);
        }

        public Employee HireEmployee(Employee candidate)
        {
            if (candidate == null) return null;
            _candidates.Remove(candidate);
            _employees.Add(candidate);
            if (candidate.Role == StaffRole.Hr)
            {
                IsEmergencyHrOfferActive = false;
            }
            OnEmployeeHired?.Invoke(candidate);
            return candidate;
        }

        public Employee CreateAndHireStarterHr()
        {
            var stats = new EmployeeRadarStats(loyalty: 75, resilience: 78, intelligence: 74, primarySkill: 68, secondarySkill: 65, tertiarySkill: 70);
            var hr = new Employee($"emp_{_nextEmployeeNumber++:D4}", "Selin Aydın", StaffRole.Hr, ageYears: 29, periodSalary: 1_800, stats: stats);
            return HireEmployee(hr);
        }

        public int GetTotalPeriodPayroll()
        {
            int sum = 0;
            for (int i = 0; i < _employees.Count; i++) sum += _employees[i].PeriodSalary;
            return sum;
        }

        public int GetAverageHappiness(string factoryId = null)
        {
            int sum = 0, count = 0;
            for (int i = 0; i < _employees.Count; i++)
            {
                if (factoryId == null || _employees[i].FactoryId == factoryId)
                {
                    sum += _employees[i].Happiness;
                    count++;
                }
            }
            return count == 0 ? 80 : (int)Math.Round((double)sum / count);
        }

        public int CountByRole(StaffRole role, string factoryId = null)
        {
            int count = 0;
            for (int i = 0; i < _employees.Count; i++)
            {
                if (_employees[i].Role == role && (factoryId == null || _employees[i].FactoryId == factoryId))
                {
                    count++;
                }
            }
            return count;
        }

        /// <summary>
        /// Generates scouted candidates. Higher HR Scouting skill expands pool size & raises quality floor.
        /// Younger candidates tend to be cheaper/lower skill, older slightly pricier/higher, with rare talented youths.
        /// </summary>
        public IReadOnlyList<Employee> RefreshCandidatePool(StaffRole role, int hrScoutingSkill = 60, int count = 4)
        {
            _candidates.Clear();
            int baseSalary = GetBaseRoleSalary(role);
            int scaledBase = (int)Math.Round(baseSalary * _annualPriceIndex);

            for (int i = 0; i < Math.Max(1, count); i++)
            {
                int age = _rng.Next(_balance.MinHireAge, 56);
                bool youngProdigy = age <= 26 && _rng.NextDouble() < (0.12 + hrScoutingSkill * 0.002);
                int ageSkillBonus = youngProdigy ? 22 : (age - 18) / 2;
                int minStat = Math.Clamp(35 + ageSkillBonus + hrScoutingSkill / 10, 35, 82);
                int maxStat = Math.Clamp(minStat + 22, minStat + 5, 96);

                var stats = new EmployeeRadarStats(
                    loyalty: _rng.Next(45, 90),
                    resilience: _rng.Next(50, 95),
                    intelligence: _rng.Next(youngProdigy ? 75 : 45, 96),
                    primarySkill: _rng.Next(minStat, maxStat),
                    secondarySkill: _rng.Next(minStat, maxStat),
                    tertiarySkill: _rng.Next(45, 92));

                double salaryFactor = 0.85 + ((stats.PrimarySkill - 50) * 0.006) + ((age - 25) * 0.004);
                int salary = Math.Max(800, (int)Math.Round(scaledBase * Math.Clamp(salaryFactor, 0.75, 1.45) / 50.0) * 50);

                string name = $"{FirstNames[_rng.Next(FirstNames.Length)]} {LastNames[_rng.Next(LastNames.Length)]}";
                _candidates.Add(new Employee($"cand_{_nextEmployeeNumber++:D4}", name, role, age, salary, stats));
            }

            return _candidates;
        }

        /// <summary>
        /// Same-role teamwork synergy on the same factory (up to +10 primary skill bonus).
        /// </summary>
        public int GetTeamworkBonus(Employee employee)
        {
            if (employee == null || !EmployeeRadarStats.UsesTeamworkSynergy(employee.Role))
            {
                return 0;
            }

            int peerTeamworkSum = 0;
            int peers = 0;
            for (int i = 0; i < _employees.Count; i++)
            {
                var other = _employees[i];
                if (!ReferenceEquals(other, employee) && other.Role == employee.Role && other.FactoryId == employee.FactoryId)
                {
                    peerTeamworkSum += other.Stats.TertiarySkill;
                    peers++;
                }
            }

            if (peers == 0) return 0;
            double avgTeamwork = (employee.Stats.TertiarySkill + (double)peerTeamworkSum / peers) * 0.5;
            return avgTeamwork >= 60 ? (int)Math.Round((avgTeamwork - 55) * 0.22) : 0; // 0..+10
        }

        /// <summary>
        /// Accounting tax incentive discount rate derived from Accounting staff's TaxIncentiveKnowledge (0..MaxDiscount).
        /// </summary>
        public double GetAccountingTaxIncentiveDiscount(double maxDiscount = 0.50)
        {
            int sum = 0, count = 0;
            for (int i = 0; i < _employees.Count; i++)
            {
                if (_employees[i].Role == StaffRole.Accounting)
                {
                    sum += _employees[i].Stats.PrimarySkill + GetTeamworkBonus(_employees[i]);
                    count++;
                }
            }
            if (count == 0) return 0.0;
            double avgKnowledge = Math.Clamp((double)sum / count, 0.0, 100.0);
            // At 100 skill -> up to 25% reduction of base tax (well within MaxTaxIncentiveDiscount)
            return Math.Min(maxDiscount, (avgKnowledge / 100.0) * 0.25);
        }

        public void SetServiceActive(BusinessServiceType service, bool active)
        {
            if (active) _activeServices.Add(service);
            else _activeServices.Remove(service);
        }

        public bool IsServiceActive(BusinessServiceType service) => _activeServices.Contains(service);

        public int CalculatePeriodServicesCost()
        {
            int staff = Math.Max(1, _employees.Count);
            int foodCost = IsServiceActive(BusinessServiceType.Cafeteria)
                ? staff * _balance.CafeteriaPeriodCostPerStaff
                : staff * _balance.FoodTruckPeriodCostPerStaff;

            int total = foodCost;
            if (IsServiceActive(BusinessServiceType.Cleaning)) total += _balance.CleaningServicePeriodCost;
            if (IsServiceActive(BusinessServiceType.Osha)) total += _balance.OshaServicePeriodCost;
            if (IsServiceActive(BusinessServiceType.StaffTraining)) total += _balance.StaffTrainingPeriodCost;
            if (IsServiceActive(BusinessServiceType.DisasterInsurance)) total += _balance.DisasterInsurancePeriodCost;
            return total;
        }

        public bool TryFireEmployee(string employeeId, CompanyFinances finances, out int severancePaid)
        {
            severancePaid = 0;
            Employee emp = FindEmployee(employeeId);
            if (emp == null) return false;

            severancePaid = emp.CalculateSeverancePay(isVoluntaryResignation: false);
            if (severancePaid > 0)
            {
                finances?.DeductMandatory(severancePaid, $"Severance:{emp.Id}");
            }

            _employees.Remove(emp);
            OnEmployeeDeparted?.Invoke(emp, "Fired");
            EnsureHrSafetyNet();
            return true;
        }

        /// <summary>
        /// Advances all employees by 1 calendar day: updates tenure, age, retirement notices/mandatory retirement,
        /// and evaluates resignation (only on weekly check &lt; 5y &amp; 14+ consecutive days low morale+loyalty).
        /// </summary>
        public void AdvanceCalendarDay(CompanyFinances finances, bool isWeeklyCheckDay, double? deterministicRollOverride = null)
        {
            for (int i = _employees.Count - 1; i >= 0; i--)
            {
                var emp = _employees[i];
                emp.AdvanceOneCalendarDay(_balance);

                // 1. Retirement checks (5-year resignation protection does NOT block retirement)
                if (emp.AgeYears >= _balance.MandatoryRetirementAge)
                {
                    int severance = emp.CalculateSeverancePay(isVoluntaryResignation: false);
                    if (severance > 0) finances?.DeductMandatory(severance, $"RetirementSeverance:{emp.Id}");
                    _employees.RemoveAt(i);
                    OnEmployeeDeparted?.Invoke(emp, "Retired");
                    EnsureHrSafetyNet();
                    continue;
                }

                if (emp.AgeYears >= _balance.RetirementOneYearWarningAge && !emp.HasAge64Warning)
                {
                    emp.HasAge64Warning = true;
                    OnRetirementAlert?.Invoke(emp, _balance.RetirementOneYearWarningAge);
                }
                else if (emp.AgeYears >= _balance.RetirementNoticeAge && !emp.HasAge60Notice)
                {
                    emp.HasAge60Notice = true;
                    OnRetirementAlert?.Invoke(emp, _balance.RetirementNoticeAge);
                }

                // 2. Resignation check: exact 5-year day protection applies FIRST!
                if (emp.HasFiveYearProtection(_balance))
                {
                    continue;
                }

                if (isWeeklyCheckDay && emp.LowMoraleConsecutiveDays >= _balance.ResignationConsecutiveDays)
                {
                    double roll = deterministicRollOverride ?? _rng.NextDouble();
                    if (roll < _balance.WeeklyResignationChance)
                    {
                        _employees.RemoveAt(i);
                        OnEmployeeDeparted?.Invoke(emp, "Resigned");
                        EnsureHrSafetyNet();
                    }
                }
            }
        }

        /// <summary>
        /// Called at the end of each 28-day period: applies service &amp; facility building morale effects and active-hours skill growth.
        /// Idle employees gain ZERO skill growth (GDD v0.4).
        /// </summary>
        public void ProcessPeriodGrowthAndMorale(IReadOnlyDictionary<string, double> workedHoursThisPeriod, int facilityMoraleBonus = 0)
        {
            int moraleDelta = facilityMoraleBonus;
            moraleDelta += IsServiceActive(BusinessServiceType.Cafeteria) ? 3 : -1;
            moraleDelta += IsServiceActive(BusinessServiceType.Cleaning) ? 2 : -2;
            bool hasTraining = IsServiceActive(BusinessServiceType.StaffTraining);

            for (int i = 0; i < _employees.Count; i++)
            {
                var emp = _employees[i];
                emp.AdjustHappiness(moraleDelta);

                if (workedHoursThisPeriod != null && workedHoursThisPeriod.TryGetValue(emp.Id, out double hrs) && hrs > 0.0)
                {
                    emp.RecordActiveWorkHours(hrs);
                    int baseGain = hrs >= 120.0 ? 2 : 1;
                    if (hasTraining) baseGain++;
                    emp.Stats.ApplyPeriodExperienceGrowth(baseGain, Math.Max(1, baseGain - 1), 1);
                }
            }
        }

        public double RollAnnualMarketInflation(int? forcedRatePercent = null)
        {
            int chosenPercent;
            if (forcedRatePercent.HasValue)
            {
                chosenPercent = Math.Clamp(forcedRatePercent.Value, 1, 5);
            }
            else
            {
                int[] weights = _balance.InflationWeightsPercent;
                int totalWeight = 0;
                for (int i = 0; i < weights.Length; i++) totalWeight += weights[i];
                int roll = _rng.Next(0, Math.Max(1, totalWeight));
                int acc = 0;
                chosenPercent = 3;
                for (int i = 0; i < weights.Length; i++)
                {
                    acc += weights[i];
                    if (roll < acc) { chosenPercent = i + 1; break; }
                }
            }

            _lastAnnualInflationRate = chosenPercent / 100.0;
            _annualPriceIndex *= (1.0 + _lastAnnualInflationRate);
            OnAnnualInflationApplied?.Invoke(_lastAnnualInflationRate, _annualPriceIndex);
            return _lastAnnualInflationRate;
        }

        public bool TryGiveAnnualRaise(string employeeId, int currentGameYear, double raisePercent)
        {
            var emp = FindEmployee(employeeId);
            if (emp == null) return false;
            double expected = Math.Min(_balance.MaxAnnualRaisePercent, Math.Round(_lastAnnualInflationRate * 100.0, 1));
            return emp.TryApplyAnnualRaise(currentGameYear, raisePercent, _balance, expected);
        }

        public SeveranceForecastReport GetSeveranceAndRetirementForecast()
        {
            int totalLiability = 0;
            int retiringNextYear = 0;
            int retiringPayout = 0;

            for (int i = 0; i < _employees.Count; i++)
            {
                var emp = _employees[i];
                int sev = emp.CalculateSeverancePay(false);
                totalLiability += sev;

                if (emp.AgeYears >= _balance.MandatoryRetirementAge - 1)
                {
                    retiringNextYear++;
                    int projectedDays = emp.ServiceDays + (SimulationClock.DaysPerYear - emp.AgeDayRemainder);
                    int projectedSev = projectedDays >= SimulationClock.DaysPerYear
                        ? (int)Math.Round((double)emp.PeriodSalary * projectedDays / SimulationClock.DaysPerYear, MidpointRounding.AwayFromZero)
                        : 0;
                    retiringPayout += projectedSev;
                }
            }

            return new SeveranceForecastReport(totalLiability, retiringNextYear, retiringPayout);
        }

        private void EnsureHrSafetyNet()
        {
            if (CountByRole(StaffRole.Hr) == 0 && !IsEmergencyHrOfferActive)
            {
                IsEmergencyHrOfferActive = true;
                var stats = new EmployeeRadarStats(70, 75, 70, 62, 60, 65);
                int salary = (int)Math.Round(1_800 * _annualPriceIndex);
                var emergency = new Employee($"emp_hr_rescue_{_nextEmployeeNumber++}", "Deniz Kaya (Acil İK)", StaffRole.Hr, 28, salary, stats);
                _candidates.Insert(0, emergency);
                OnEmergencyHrCandidateReady?.Invoke(emergency);
            }
        }

        private Employee FindEmployee(string id)
        {
            for (int i = 0; i < _employees.Count; i++)
            {
                if (_employees[i].Id == id) return _employees[i];
            }
            return null;
        }

        public static int GetBaseRoleSalary(StaffRole role)
        {
            return role switch
            {
                StaffRole.Hr => 1_800,
                StaffRole.Accounting => 1_600,
                StaffRole.Purchasing => 1_500,
                StaffRole.SalesMarketing => 1_700,
                StaffRole.ProductionOperator => 1_200,
                StaffRole.RawWarehouse => 1_100,
                StaffRole.ShippingWarehouse => 1_100,
                StaffRole.Driver => 1_300,
                StaffRole.RndEngineer => 2_000,
                StaffRole.ProductEngineer => 2_000,
                StaffRole.Security => 1_150,
                StaffRole.RetailSales => 1_250,
                _ => 1_200
            };
        }

        public void RestoreState(List<Employee> employees, IEnumerable<BusinessServiceType> activeServices, double annualPriceIndex)
        {
            _employees.Clear();
            if (employees != null) _employees.AddRange(employees);
            _activeServices.Clear();
            if (activeServices != null)
            {
                foreach (var svc in activeServices) _activeServices.Add(svc);
            }
            _annualPriceIndex = Math.Max(0.5, annualPriceIndex);
            IsEmergencyHrOfferActive = false;
            EnsureHrSafetyNet();
        }
    }
}
