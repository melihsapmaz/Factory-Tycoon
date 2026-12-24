using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

namespace FactoryTycoon.Core
{
    public enum GameLanguage
    {
        Turkish = 0,
        English = 1
    }

    [Serializable]
    internal sealed class LocalizationTableFile
    {
        public LocalizationEntry[] entries;
    }

    [Serializable]
    internal sealed class LocalizationEntry
    {
        public string key;
        public string value;
    }

    /// <summary>
    /// Lightweight, zero-dependency, data-driven Localization service living in FactoryTycoon.Core
    /// so Simulation, Grid, Audio, and UI layers can all resolve localized text cleanly.
    /// Language tables live in Assets/Resources/Localization/{code}.json (tr.json, en.json, etc.).
    /// </summary>
    public static class Loc
    {
        private const string PrefKeyLanguage = "FT_Language";
        private static readonly CultureInfo TrCulture = new CultureInfo("tr-TR");
        private static readonly CultureInfo EnCulture = new CultureInfo("en-US");

        private static readonly Dictionary<GameLanguage, Dictionary<string, string>> Tables =
            new Dictionary<GameLanguage, Dictionary<string, string>>();

        private static bool _initialized;

        public static event Action<GameLanguage> OnLanguageChanged;

        public static GameLanguage CurrentLanguage { get; private set; } = GameLanguage.Turkish;

        public static CultureInfo CurrentCulture => CurrentLanguage == GameLanguage.English ? EnCulture : TrCulture;

        public static bool IsEnglish => CurrentLanguage == GameLanguage.English;

        public static void EnsureInitialized()
        {
            if (_initialized) return;
            _initialized = true;

            LoadTableFromResources(GameLanguage.Turkish, "tr");
            LoadTableFromResources(GameLanguage.English, "en");

            string saved = PlayerPrefs.GetString(PrefKeyLanguage, string.Empty);
            if (saved == "en")
            {
                CurrentLanguage = GameLanguage.English;
            }
            else if (saved == "tr")
            {
                CurrentLanguage = GameLanguage.Turkish;
            }
            else
            {
                CurrentLanguage = Application.systemLanguage == SystemLanguage.Turkish
                    ? GameLanguage.Turkish
                    : GameLanguage.English;
            }
        }

        public static void SetLanguage(GameLanguage language, bool save = true)
        {
            EnsureInitialized();
            if (CurrentLanguage == language && _initialized)
            {
                if (save)
                {
                    PlayerPrefs.SetString(PrefKeyLanguage, GetLanguageCode(language));
                    PlayerPrefs.Save();
                }
                OnLanguageChanged?.Invoke(CurrentLanguage);
                return;
            }

            CurrentLanguage = language;
            if (save)
            {
                PlayerPrefs.SetString(PrefKeyLanguage, GetLanguageCode(language));
                PlayerPrefs.Save();
            }

            OnLanguageChanged?.Invoke(CurrentLanguage);
        }

        public static string GetLanguageCode(GameLanguage language)
        {
            return language == GameLanguage.English ? "en" : "tr";
        }

        public static string Get(string key)
        {
            EnsureInitialized();
            if (string.IsNullOrEmpty(key)) return string.Empty;

            if (Tables.TryGetValue(CurrentLanguage, out var active) && active.TryGetValue(key, out string val))
            {
                return val;
            }

            // Fallback to English, then Turkish, then raw key
            if (Tables.TryGetValue(GameLanguage.English, out var en) && en.TryGetValue(key, out string enVal))
            {
                return enVal;
            }

            if (Tables.TryGetValue(GameLanguage.Turkish, out var tr) && tr.TryGetValue(key, out string trVal))
            {
                return trVal;
            }

            return key;
        }

        public static string Format(string key, params object[] args)
        {
            string pattern = Get(key);
            if (args == null || args.Length == 0) return pattern;
            try
            {
                return string.Format(CurrentCulture, pattern, args);
            }
            catch (FormatException)
            {
                return pattern;
            }
        }

        /// <summary>
        /// Compact bilingual helper for runtime messages/notifications without duplicating boilerplate.
        /// </summary>
        public static string Bi(string tr, string en)
        {
            EnsureInitialized();
            return CurrentLanguage == GameLanguage.English ? en : tr;
        }

        public static string FormatCash(int amount)
        {
            EnsureInitialized();
            return CurrentLanguage == GameLanguage.English
                ? $"${amount.ToString("N0", EnCulture)}"
                : $"{amount.ToString("N0", TrCulture)} $";
        }

        public static IReadOnlyDictionary<string, string> GetLoadedTable(GameLanguage language)
        {
            EnsureInitialized();
            return Tables.TryGetValue(language, out var dict) ? dict : null;
        }

        public static int LoadTableFromJson(GameLanguage language, string json)
        {
            var dict = new Dictionary<string, string>(StringComparer.Ordinal);
            if (!string.IsNullOrWhiteSpace(json))
            {
                var parsed = JsonUtility.FromJson<LocalizationTableFile>(json);
                if (parsed?.entries != null)
                {
                    for (int i = 0; i < parsed.entries.Length; i++)
                    {
                        var e = parsed.entries[i];
                        if (e != null && !string.IsNullOrEmpty(e.key))
                        {
                            dict[e.key] = e.value ?? string.Empty;
                        }
                    }
                }
            }

            Tables[language] = dict;
            return dict.Count;
        }

        private static void LoadTableFromResources(GameLanguage language, string code)
        {
            var asset = Resources.Load<TextAsset>($"Localization/{code}");
            if (asset != null)
            {
                LoadTableFromJson(language, asset.text);
            }
            else if (!Tables.ContainsKey(language))
            {
                Tables[language] = new Dictionary<string, string>(StringComparer.Ordinal);
            }
        }
    }
}
