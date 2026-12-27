using System;
using UnityEngine;

namespace ForgeTax.Multiplayer
{
    public enum CoopConnectionState
    {
        Disconnected = 0,
        Connecting = 1,
        Connected = 2,
        Reconnecting = 3,
        Error = 4
    }

    [Serializable]
    public sealed class CoopPlayerDto
    {
        public string playerId;
        public string nickname;
        public int slot;
        public bool isHost;
    }

    /// <summary>
    /// Flat JsonUtility-friendly envelope matching server/node/index.js &amp; server/cloudflare/src/index.js JSON v1.
    /// </summary>
    [Serializable]
    public sealed class CoopEnvelope
    {
        public string type;
        public string code;
        public string message;

        // Ping / Pong
        public long t;
        public long serverNow;

        // Room state
        public string roomCode;
        public string playerId;
        public string nickname;
        public bool isHost;
        public string hostId;
        public string hostName;
        public CoopPlayerDto[] players;
        public string cachedSnapshot;
        public string forPlayerId;
        public string forName;

        // Pose
        public float x;
        public float y;
        public float z;
        public float yaw;
        public float pitch;
        public bool holding;
        public int swordLevel;
        public string swordForm;
        public bool swinging;

        // Action -> Host
        public string fromPlayerId;
        public string fromName;
        public string action;
        public int intArg;
        public string strArg;
        public float clientRttMs;

        // Snapshot & FX
        public string snapshot;
        public string kind;
        public string actorPlayerId;
        public string actorName;
        public string outcome;
        public int syncCombo;

        // Quick Emote (preset integer ID only — zero free-text chat for WeChat compliance)
        public int emoteId;
    }

    [Serializable]
    public sealed class CoopWorldSnapshot
    {
        public string engineJson;
        public int swordLocation;
        public int selectedSwordId;
        public int syncCombo;
        public string lastStrikerId;
        public string lastStrikerName;
        public float resonanceLeftSec;
    }

    public static class CoopConstants
    {
        public const int MaxPlayers = 4;
        public const float ResonanceBaseWindowSec = 1.80f;
        public const float MaxRttCompensationSec = 0.35f;

        /// <summary>Preset workshop signals (WeChat MiniGame compliant — no free-text chat).</summary>
        public static readonly string[] QuickEmotes =
        {
            "快预热！",
            "换你接锤！",
            "稳住别敲！",
            "快去摇铃！",
            "大成功！",
            "冲遗物！"
        };

        /// <summary>Distinct slot accent colors for up to 4 blacksmith teammates.</summary>
        public static readonly Color[] SlotColors =
        {
            new Color(0.95f, 0.65f, 0.22f, 1f), // Slot 0: Forged Amber
            new Color(0.28f, 0.80f, 0.96f, 1f), // Slot 1: Quench Cyan
            new Color(0.32f, 0.86f, 0.56f, 1f), // Slot 2: Jade Emerald
            new Color(0.78f, 0.52f, 0.98f, 1f), // Slot 3: Arcane Violet
        };

        public static Color GetSlotColor(int slot)
        {
            if (slot < 0) slot = 0;
            return SlotColors[slot % SlotColors.Length];
        }

        public static string GetEmoteText(int emoteId)
        {
            if (emoteId < 0 || emoteId >= QuickEmotes.Length) return QuickEmotes[0];
            return QuickEmotes[emoteId];
        }
    }
}
