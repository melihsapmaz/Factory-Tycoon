using System.Collections.Generic;
using FactoryTycoon.Core;
using FactoryTycoon.Grid;
using NUnit.Framework;

namespace FactoryTycoon.Tests.EditMode
{
    public sealed class LocalizationTests
    {
        [Test]
        public void LanguageTables_HaveExact100PercentKeyParity_AndNonEmptyValues()
        {
            Loc.EnsureInitialized();
            var tr = Loc.GetLoadedTable(GameLanguage.Turkish);
            var en = Loc.GetLoadedTable(GameLanguage.English);

            Assert.IsNotNull(tr, "Turkish localization table failed to load from Resources/Localization/tr.json");
            Assert.IsNotNull(en, "English localization table failed to load from Resources/Localization/en.json");
            Assert.Greater(tr.Count, 100, "Turkish localization table should contain full UI & catalog keys");
            Assert.AreEqual(tr.Count, en.Count, "TR and EN tables must have identical key counts");

            var missingInEn = new List<string>();
            foreach (var kvp in tr)
            {
                Assert.IsFalse(string.IsNullOrWhiteSpace(kvp.Value), $"Empty Turkish value for key '{kvp.Key}'");
                if (!en.TryGetValue(kvp.Key, out string enVal) || string.IsNullOrWhiteSpace(enVal))
                {
                    missingInEn.Add(kvp.Key);
                }
            }

            Assert.IsEmpty(missingInEn, $"Keys missing or empty in en.json: {string.Join(", ", missingInEn)}");
        }

        [Test]
        public void Loc_SwitchesLanguagesLive_FormatsCurrencyAndCatalogNames()
        {
            var prev = Loc.CurrentLanguage;
            int eventCount = 0;
            void Handler(GameLanguage _) => eventCount++;
            Loc.OnLanguageChanged += Handler;

            try
            {
                Loc.SetLanguage(GameLanguage.English, save: false);
                Assert.AreEqual("CASH", Loc.Get("kpi.cash"));
                Assert.AreEqual("$150,000", Loc.FormatCash(150_000));
                Assert.AreEqual("Air Conditioner", FactorySessionController.GetProductDisplayNameTr("prod_ac"));
                Assert.AreEqual("Production Hall", FactorySessionController.GetBuildingDisplayName("production"));

                Loc.SetLanguage(GameLanguage.Turkish, save: false);
                Assert.AreEqual("NAKİT", Loc.Get("kpi.cash"));
                Assert.AreEqual("150.000 $", Loc.FormatCash(150_000));
                Assert.AreEqual("Klima", FactorySessionController.GetProductDisplayNameTr("prod_ac"));
                Assert.AreEqual("Üretim Binası", FactorySessionController.GetBuildingDisplayName("production"));

                Assert.GreaterOrEqual(eventCount, 2);
            }
            finally
            {
                Loc.OnLanguageChanged -= Handler;
                Loc.SetLanguage(prev, save: false);
            }
        }
    }
}
