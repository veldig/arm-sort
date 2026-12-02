using System;
using Unity.Services.Analytics;
using Unity.Services.Core;
using UnityEngine;
#if ENABLE_UNITY_CONSENT
using UnityEngine.UnityConsent;
#endif

namespace ArmSort
{
    /// <summary>
    /// Opt-in gameplay analytics (Unity Analytics). Nothing is sent until the player says yes.
    /// Consent is stored in PlayerPrefs: -1 = not asked yet, 0 = no, 1 = yes.
    /// Event schemas (levelStart, levelEnd) must exist in the Unity Cloud dashboard's Event Manager.
    /// </summary>
    public static class Telemetry
    {
        const string ConsentKey = "analytics_consent";
        static bool ready;
        static bool collecting;

        public static int Consent => PlayerPrefs.GetInt(ConsentKey, -1);
        public static bool NeedsAnswer => Consent < 0;

        public static async void Init()
        {
            try
            {
                await UnityServices.InitializeAsync();
                ready = true;
                if (Consent == 1) Start();
            }
            catch (Exception e)
            {
                // Offline, or the project isn't linked to Unity Cloud yet: the game still plays.
                Debug.LogWarning("Analytics unavailable: " + e.Message);
            }
        }

        public static void SetConsent(bool yes)
        {
            bool wasYes = Consent == 1;
            PlayerPrefs.SetInt(ConsentKey, yes ? 1 : 0);
            PlayerPrefs.Save();
            if (!ready) return;
            if (yes) Start();
            else if (wasYes)
            {
                Apply(false);
                collecting = false;
                // Consent must be denied first; then Unity deletes what this install already sent.
                AnalyticsService.Instance.RequestDataDeletion();
            }
        }

        static void Start()
        {
            if (collecting) return;
            Apply(true);
            collecting = true;
        }

        static void Apply(bool granted)
        {
#if ENABLE_UNITY_CONSENT
            EndUserConsent.SetConsentState(new ConsentState
            {
                AnalyticsIntent = granted ? ConsentStatus.Granted : ConsentStatus.Denied,
                AdsIntent = ConsentStatus.Denied, // the game has no ads
            });
#else
            if (granted) AnalyticsService.Instance.StartDataCollection();
            else AnalyticsService.Instance.StopDataCollection();
#endif
        }

        public static void LevelStart(int level)
        {
            if (!collecting) return;
            var e = new CustomEvent("levelStart") { { "levelIndex", level + 1 } };
            AnalyticsService.Instance.RecordEvent(e);
        }

        public static void LevelEnd(int level, bool won, int sorted, int misses, int score, int stars, int flips, float seconds)
        {
            if (!collecting) return;
            var e = new CustomEvent("levelEnd")
            {
                { "levelIndex", level + 1 },
                { "won", won },
                { "sortedCount", sorted },
                { "missCount", misses },
                { "score", score },
                { "stars", stars },
                { "flipCount", flips },
                { "durationSec", seconds },
            };
            AnalyticsService.Instance.RecordEvent(e);
            AnalyticsService.Instance.Flush();
        }
    }
}
