using System;
using System.Collections.Generic;
using System.Text;
using ForgeTax.Core;
using ForgeTax.UI;

namespace ForgeTax.Workshop
{
    /// <summary>
    /// Read-only inspection snapshot for any sword in the workshop (rack, anvil, furnace, altar, floor, or held).
    /// Consumed by Track B's SwordInfoOverlay.cs so aiming at or holding any sword immediately shows its
    /// NameZh, +Level, Value, preheat turns, family, and location.
    /// </summary>
    public struct SwordInspectInfo
    {
        public int SwordId;
        public string Name;
        public int Level;
        public long Value;
        public int PreheatLeft;
        public bool Preheated;
        public string FamilyLabel;
        public string LocationLabel; // 剑架 / 铁砧 / 熔炉 / 贡台 / 地上 / 手持
        public int AltarSwordCount;
        public long AltarTotalValue;
        public long DailyQuota;
        public string AltarSummary;
        public string ForgedBy;
    }

    /// <summary>
    /// Track A data & interaction resolver for v23 #3 (instant sword inspection).
    /// </summary>
    public static class SwordInspectResolver
    {
        public static event Action Changed;

        public static void NotifyChanged()
        {
            Changed?.Invoke();
        }

        /// <summary>
        /// Resolves the currently aimed 3D interactable into a SwordInspectInfo snapshot.
        /// Returns false if the aimed interactable does not currently hold a sword.
        /// </summary>
        public static bool TryResolveAimed(ForgeGameController c, WorkshopInteractable aimed, out SwordInspectInfo info)
        {
            info = default;
            if (c == null || aimed == null) return false;

            ForgeEngine engine = aimed.IsRemoteOwned ? aimed.remoteWorkshop.Engine : c.Engine;
            if (engine == null || engine.State == null) return false;
            SwordCarryLocation loc = aimed.IsRemoteOwned ? aimed.remoteWorkshop.SwordLocation : c.SwordLocation;
            SwordRackStation rack = aimed.IsRemoteOwned ? aimed.remoteWorkshop.RackStation : c.swordRackStation;

            switch (aimed.kind)
            {
                case InteractableKind.SwordRack:
                {
                    int id = rack != null ? rack.GetSwordIdAtSlot(aimed.slotIndex) : -1;
                    return TryResolveById(engine, id, "剑架", out info);
                }
                case InteractableKind.Anvil:
                {
                    if (loc != SwordCarryLocation.OnAnvil) return false;
                    Sword sw = engine.GetSelectedSword();
                    if (sw == null || sw.OnAltar) return false;
                    return BuildInfo(engine, sw, "铁砧", out info);
                }
                case InteractableKind.Furnace:
                {
                    if (loc != SwordCarryLocation.InFurnace) return false;
                    Sword sw = engine.GetSelectedSword();
                    if (sw == null || sw.OnAltar) return false;
                    return BuildInfo(engine, sw, "熔炉", out info);
                }
                case InteractableKind.FloorSword:
                {
                    return TryResolveById(engine, aimed.swordId, "地上", out info);
                }
                case InteractableKind.DragonAltar:
                {
                    return TryResolveAltar(engine, out info);
                }
                default:
                    return false;
            }
        }

        /// <summary>
        /// Resolves the sword currently held in the player's hand, if any.
        /// </summary>
        public static bool TryGetHeld(ForgeGameController c, out SwordInspectInfo info)
        {
            info = default;
            if (c == null || c.Engine == null || c.Engine.State == null) return false;
            if (c.SwordLocation != SwordCarryLocation.InPlayerHand) return false;
            Sword sw = c.Engine.GetSelectedSword();
            if (sw == null || sw.OnAltar) return false;
            return BuildInfo(c.Engine, sw, "手持", out info);
        }

        /// <summary>
        /// Resolves any sword in Engine.State.Swords by its unique Sword.Id.
        /// </summary>
        public static bool TryResolveById(ForgeGameController c, int swordId, string locationLabel, out SwordInspectInfo info)
        {
            return TryResolveById(c != null ? c.Engine : null, swordId, locationLabel, out info);
        }

        private static bool TryResolveById(ForgeEngine engine, int swordId, string locationLabel, out SwordInspectInfo info)
        {
            info = default;
            if (engine == null || engine.State == null || swordId < 0) return false;
            List<Sword> swords = engine.State.Swords;
            if (swords == null) return false;
            for (int i = 0; i < swords.Count; i++)
            {
                Sword sw = swords[i];
                if (sw != null && sw.Id == swordId)
                {
                    return BuildInfo(engine, sw, locationLabel, out info);
                }
            }
            return false;
        }

        private static bool TryResolveAltar(ForgeEngine engine, out SwordInspectInfo info)
        {
            info = default;
            List<Sword> swords = engine.State.Swords;
            if (swords == null || swords.Count == 0) return false;

            Sword primary = null;
            int count = 0;
            long totalVal = 0;
            StringBuilder sb = null;

            for (int i = 0; i < swords.Count; i++)
            {
                Sword s = swords[i];
                if (s == null || !s.OnAltar) continue;
                long val = engine.GetSwordValue(s);
                if (primary == null) primary = s;
                count++;
                totalVal += val;
                if (count == 1) sb = new StringBuilder(96);
                else sb.Append('\n');
                SwordFormDef form = s.GetCurrentForm();
                string name = form != null && !string.IsNullOrEmpty(form.NameZh) ? form.NameZh : "旧剑";
                sb.Append(name).Append(" +").Append(s.Level).Append(" · ").Append(ForgeData.FormatGold(val)).Append(" G");
            }

            if (primary == null) return false;
            if (!BuildInfo(engine, primary, "贡台", out info)) return false;

            info.AltarSwordCount = count;
            info.AltarTotalValue = totalVal;
            info.DailyQuota = ForgeData.GetTributeTarget(engine.State.Day);
            if (count > 1)
            {
                info.Name = $"贡台 {count} 把";
                info.Value = totalVal;
            }
            info.AltarSummary = sb != null ? sb.ToString() : string.Empty;
            return true;
        }

        private static bool BuildInfo(ForgeEngine engine, Sword sword, string locationLabel, out SwordInspectInfo info)
        {
            info = default;
            if (engine == null || sword == null) return false;

            SwordFormDef form = sword.GetCurrentForm();
            string name = (form != null && !string.IsNullOrEmpty(form.NameZh)) ? form.NameZh : "旧剑";
            long val = engine.GetSwordValue(sword);

            info = new SwordInspectInfo
            {
                SwordId = sword.Id,
                Name = name,
                Level = sword.Level,
                Value = val,
                PreheatLeft = sword.PreheatLeft,
                Preheated = sword.PreheatLeft > 0,
                FamilyLabel = ResolveFamilyLabel(form),
                LocationLabel = string.IsNullOrEmpty(locationLabel) ? "剑架" : locationLabel,
                AltarSwordCount = 0,
                AltarTotalValue = 0,
                DailyQuota = ForgeData.GetTributeTarget(engine.State.Day),
                AltarSummary = string.Empty,
                ForgedBy = sword.ForgedBy ?? string.Empty
            };
            return true;
        }

        /// <summary>
        /// Track B contract: adapts SwordInspectResolver to SwordInfoOverlay.ExternalAimedResolver.
        /// Returns null when the aimed interactable is not a sword, so the overlay hides the aim card.
        /// </summary>
        public static SwordInfoOverlay.SwordOverlayInfo? ResolveForOverlay(ForgeGameController c, WorkshopInteractable aimed)
        {
            if (!TryResolveAimed(c, aimed, out SwordInspectInfo info)) return null;
            bool altar = aimed != null && aimed.kind == InteractableKind.DragonAltar;
            string loc = info.LocationLabel;
            if (loc == "剑架") loc = ForgeUiText.LocWestSwordRack;
            else if (loc == "手持") loc = ForgeUiText.LocInHand;
            return new SwordInfoOverlay.SwordOverlayInfo
            {
                SwordId = altar ? -1 : info.SwordId,
                Name = altar ? ForgeUiText.Altar : info.Name,
                Level = altar ? 0 : info.Level,
                Value = altar ? info.AltarTotalValue : info.Value,
                PreheatLeft = altar ? 0 : info.PreheatLeft,
                Preheated = !altar && info.Preheated,
                LocationLabel = loc,
                IsAltarSummary = altar,
                AltarSwordCount = info.AltarSwordCount,
                AltarTotalValue = info.AltarTotalValue,
                DailyQuota = altar ? info.DailyQuota : 0,
                AltarDetailLines = altar ? info.AltarSummary : null,
                ForgedBy = altar ? string.Empty : (info.ForgedBy ?? string.Empty)
            };
        }

        private static string ResolveFamilyLabel(SwordFormDef form)
        {
            if (form == null) return "基础";
            switch (form.Family)
            {
                case SwordFamily.Basic: return "基础";
                case SwordFamily.LaneCitadelHoly: return "城塞/圣光";
                case SwordFamily.LaneSawDragon: return "锯刃/龙牙";
                case SwordFamily.LaneRuneSplit: return "符文/分岔";
                case SwordFamily.Citadel: return "城塞";
                case SwordFamily.Holy: return "圣光";
                case SwordFamily.Sawblade: return "锯刃";
                case SwordFamily.Dragonfang: return "龙牙";
                case SwordFamily.Runeblade: return "符文";
                case SwordFamily.Splitblade: return "分岔";
                case SwordFamily.WorldTree: return "世界树";
                case SwordFamily.Fishblade: return "鱼刃";
                case SwordFamily.Funerary: return "葬仪";
                default: return "基础";
            }
        }
    }
}
