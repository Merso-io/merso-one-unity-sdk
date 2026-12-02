using System;
using System.Text.RegularExpressions;
using UnityEngine;

namespace Merso.One
{
    /// <summary>
    /// Persistent player_id and session_id for this launch.
    /// </summary>
    public static class Identity
    {
        public const string PlayerIdKey = "merso.player_id";

        static readonly Regex Email = new Regex(
            @"[A-Z0-9._%+-]+@[A-Z0-9.-]+\.[A-Z]{2,}",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.Compiled);

        static string sessionId;

        public static string PlayerId
        {
            get
            {
                var stored = PlayerPrefs.GetString(PlayerIdKey, string.Empty);
                if (!string.IsNullOrEmpty(stored))
                {
                    return stored;
                }

                stored = Guid.NewGuid().ToString("D");
                PlayerPrefs.SetString(PlayerIdKey, stored);
                PlayerPrefs.Save();
                return stored;
            }
        }

        public static string SessionId
        {
            get
            {
                if (string.IsNullOrEmpty(sessionId))
                {
                    sessionId = Guid.NewGuid().ToString("D");
                }

                return sessionId;
            }
        }

        /// <summary>
        /// Replaces the player_id with the game's own. If it looks like an email, it warns: the server will flag pii_suspected.
        /// </summary>
        public static void SetPlayerId(string playerId)
        {
            if (string.IsNullOrWhiteSpace(playerId))
            {
                Debug.LogWarning("Merso: SetPlayerId ignored because the id is empty.");
                return;
            }

            var trimmed = playerId.Trim();
            if (Email.IsMatch(trimmed))
            {
                Debug.LogWarning("Merso: player_id looks like an email. The server will flag it as pii_suspected.");
            }

            PlayerPrefs.SetString(PlayerIdKey, trimmed);
            PlayerPrefs.Save();
        }

        /// <summary>
        /// Starts a new session_id. MersoSessionTracker calls it when the app returns after the session timeout.
        /// </summary>
        public static string StartNewSession()
        {
            sessionId = Guid.NewGuid().ToString("D");
            return sessionId;
        }

        internal static void ResetForTests()
        {
            sessionId = null;
            PlayerPrefs.DeleteKey(PlayerIdKey);
        }
    }
}
