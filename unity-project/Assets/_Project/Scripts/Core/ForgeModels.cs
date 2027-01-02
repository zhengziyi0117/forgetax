using System;
using System.Collections.Generic;

namespace ForgeTax.Core
{
    public enum StrikeOutcome
    {
        Destroy,
        Damage,
        Maintain,
        Success,
        GreatSuccess,
        PendingShatter
    }

    public enum GamePhase
    {
        Workshop,
        GhostMerchant,
        DragonBoss,
        GameOver,
        Victory,
        Endless
    }

    public enum RelicRarity
    {
        Common,
        Rare,
        Legendary
    }

    /// <summary>Shop = always in pool once UnlockDay is reached.
    /// Masterwork / Achievement = only after meta unlock (default locked).</summary>
    public enum RelicUnlockKind
    {
        Shop,
        Masterwork,
        Achievement,
        Fusion
    }

    public enum RelicArchetype
    {
        Damage,
        Shield,
        Fallback,
        Frenzy,
        Deck,
        Duplicate
    }

    public interface IRng
    {
        /// <summary>Returns a double in [0.0, 1.0).</summary>
        double NextDouble();

        /// <summary>Returns an integer in [0, maxExclusive).</summary>
        int NextInt(int maxExclusive);
    }

    public sealed class SystemRng : IRng
    {
        private readonly Random _random;

        public SystemRng()
        {
            _random = new Random();
        }

        public SystemRng(int seed)
        {
            _random = new Random(seed);
        }

        public double NextDouble() => _random.NextDouble();
        public int NextInt(int maxExclusive) => _random.Next(maxExclusive);
    }

    [Serializable]
    public struct TicketRow
    {
        public int Destroy;
        public int Damage;
        public int Maintain;
        public int Success;
        public int GreatSuccess;

        public TicketRow(int destroy, int damage, int maintain, int success, int greatSuccess)
        {
            Destroy = destroy;
            Damage = damage;
            Maintain = maintain;
            Success = success;
            GreatSuccess = greatSuccess;
        }

        public int Total => Destroy + Damage + Maintain + Success + GreatSuccess;
    }

    [Serializable]
    public struct EffectiveProbabilities
    {
        public int Destroy;
        public int Damage;
        public int Maintain;
        public int Success;
        public int GreatSuccess;

        public int Total => Destroy + Damage + Maintain + Success + GreatSuccess;
        public float DestroyPct => Destroy / 10f;
        public float DamagePct => Damage / 10f;
        public float MaintainPct => Maintain / 10f;
        public float SuccessPct => Success / 10f;
        public float GreatSuccessPct => GreatSuccess / 10f;
    }

    [Serializable]
    public sealed class RelicDef
    {
        public string Id;
        public string Name;
        public RelicArchetype Archetype;
        public RelicRarity Rarity;
        public int CostSwords;
        public int UnlockDay;
        public bool IsOriginal;
        public RelicUnlockKind UnlockKind;
        public string Icon;
        public string ShortDesc;
        public string Description;

        public RelicDef(
            string id,
            string name,
            RelicArchetype archetype,
            RelicRarity rarity,
            int costSwords,
            int unlockDay,
            bool isOriginal,
            string icon,
            string shortDesc,
            string description,
            RelicUnlockKind unlockKind = RelicUnlockKind.Shop)
        {
            Id = id;
            Name = name;
            Archetype = archetype;
            Rarity = rarity;
            CostSwords = costSwords;
            UnlockDay = unlockDay;
            IsOriginal = isOriginal;
            UnlockKind = unlockKind;
            Icon = icon;
            ShortDesc = shortDesc;
            Description = description;
        }

        public bool RequiresMetaUnlock =>
            UnlockKind == RelicUnlockKind.Masterwork || UnlockKind == RelicUnlockKind.Achievement;
    }

    [Serializable]
    public sealed class GhostItemDef
    {
        public string Id;
        public string Name;
        public string Icon;
        public double TributeRate;
        public int MinPrice;
        public int BaseStock;
        public int UnlockDay;
        public string Description;

        public GhostItemDef(
            string id,
            string name,
            string icon,
            double tributeRate,
            int minPrice,
            int baseStock,
            string description,
            int unlockDay = 3)
        {
            Id = id;
            Name = name;
            Icon = icon;
            TributeRate = tributeRate;
            MinPrice = minPrice;
            BaseStock = baseStock;
            Description = description;
            UnlockDay = unlockDay;
        }
    }

    [Serializable]
    public sealed class Sword
    {
        public int Id;
        public int Level;
        /// <summary>Highest grade ever reached; drives visual form (Damage never lowers it).</summary>
        public int PeakLevel;
        public int BaseValue;
        public double FlatBonusValue;
        public double GreatMult = 1.0;
        public double ValueMult = 1.0;
        public int Strikes;
        public bool Preheated;
        public int PreheatLeft;
        public int FrenzyPips;
        public int DamageStacks;
        public int StoredGreatLevels;
        public int ConsecutiveSuccesses;
        public bool PhoenixAshUsed;
        public bool UnyieldingUsed;
        public bool HungryMolarBuff;
        public bool BlindDieGreatBoost;
        public bool ClosedThirdEyeBoost;
        public bool HeavyPaperweightBoost;
        public int ScorchedStacks;
        public int ConsecutiveGreats;
        public int ConsecutiveHolds;
        public int ConsecutiveSame;
        public StrikeOutcome LastOutcome = StrikeOutcome.Maintain;
        public int LittleWindBellStored;
        public int SealingStoneHoldCount;
        public int BronzeCogSuccesses;
        public int CeaselessSuccesses;
        public int EternalSeedHolds;
        public int EternalSeedShields;
        public bool FirstStrikeDone;
        public bool BoundIdolTriggered;
        public int DopamineStacks;
        public int DawnInheritBreakLevels;
        public int BoundIdolMask;
        public int StrikesResolved;
        public bool SkipNextEternalSeedHold;
        public int EchoPending;
        public long PeakValue;
        public bool OnAltar;
        public bool Inherited;
        public SwordSource Source = SwordSource.Delivered;
        public DeliveryLane Lane = DeliveryLane.CitadelHoly;
        /// <summary>0 or 1; with Lane picks the +15 family for delivered swords.</summary>
        public int FamilyBranch;
        public SwordFamily Family = SwordFamily.Basic;
        /// <summary>Blacksmith nickname engraved onto the sword when first forged.</summary>
        public string ForgedBy = "";

        public SwordFormDef GetCurrentForm()
        {
            return SwordForms.Resolve(Math.Max(PeakLevel, Level), Family, Source, Lane, FamilyBranch);
        }

        public void NotePeakLevel()
        {
            if (Level > PeakLevel) PeakLevel = Level;
        }

        public Sword Clone()
        {
            return new Sword
            {
                Id = Id,
                Level = Level,
                PeakLevel = PeakLevel,
                BaseValue = BaseValue,
                FlatBonusValue = FlatBonusValue,
                GreatMult = GreatMult,
                ValueMult = ValueMult,
                Strikes = Strikes,
                Preheated = Preheated,
                PreheatLeft = PreheatLeft,
                FrenzyPips = FrenzyPips,
                DamageStacks = DamageStacks,
                StoredGreatLevels = StoredGreatLevels,
                ConsecutiveSuccesses = ConsecutiveSuccesses,
                PhoenixAshUsed = PhoenixAshUsed,
                UnyieldingUsed = UnyieldingUsed,
                HungryMolarBuff = HungryMolarBuff,
                BlindDieGreatBoost = BlindDieGreatBoost,
                ClosedThirdEyeBoost = ClosedThirdEyeBoost,
                HeavyPaperweightBoost = HeavyPaperweightBoost,
                ScorchedStacks = ScorchedStacks,
                ConsecutiveGreats = ConsecutiveGreats,
                ConsecutiveHolds = ConsecutiveHolds,
                ConsecutiveSame = ConsecutiveSame,
                LastOutcome = LastOutcome,
                LittleWindBellStored = LittleWindBellStored,
                SealingStoneHoldCount = SealingStoneHoldCount,
                BronzeCogSuccesses = BronzeCogSuccesses,
                CeaselessSuccesses = CeaselessSuccesses,
                EternalSeedHolds = EternalSeedHolds,
                EternalSeedShields = EternalSeedShields,
                FirstStrikeDone = FirstStrikeDone,
                BoundIdolTriggered = BoundIdolTriggered,
                DopamineStacks = DopamineStacks,
                DawnInheritBreakLevels = DawnInheritBreakLevels,
                BoundIdolMask = BoundIdolMask,
                StrikesResolved = StrikesResolved,
                SkipNextEternalSeedHold = SkipNextEternalSeedHold,
                EchoPending = EchoPending,
                PeakValue = PeakValue,
                OnAltar = OnAltar,
                Inherited = Inherited,
                Source = Source,
                Lane = Lane,
                FamilyBranch = FamilyBranch,
                Family = Family,
                ForgedBy = ForgedBy ?? ""
            };
        }
    }

    [Serializable]
    public sealed class ShopRelicSlot
    {
        public string RelicId;
        public bool Bought;
        public int DisplayedFateOutcome;
    }

    [Serializable]
    public sealed class FrenzyState
    {
        public bool Active;
        public int SwordId;
        public float TimeLeft;
        public float Duration;
        public bool TookDamage;
        public int StrikesInFrenzy;

        public FrenzyState Clone()
        {
            return new FrenzyState
            {
                Active = Active,
                SwordId = SwordId,
                TimeLeft = TimeLeft,
                Duration = Duration,
                TookDamage = TookDamage,
                StrikesInFrenzy = StrikesInFrenzy
            };
        }
    }

    [Serializable]
    public sealed class GhostMerchantState
    {
        public bool Active;
        public int DisplaySlots = 4;
        /// <summary>Ordered offer ids currently shown (DisplaySlots normal offers, plus the credit stand's own slot from day 18 until bought).</summary>
        public List<string> Offers = new List<string>();
        public Dictionary<string, int> Stock = new Dictionary<string, int>();
    }

    [Serializable]
    public sealed class DragonBossState
    {
        public bool Active;
        public bool Victory;
        public bool Defeat;
        public int Hp;
        public int MaxHp;
        public int PlayerHp;
        public int PlayerMaxHp;
        public int Shield;
        public float DragonAtkTimer;
        public float TimeLeft;
        public int SwordId;
        public float UltCooldown;
        public int Slashes;
        public int TotalDamage;
    }

    [Serializable]
    public sealed class PendingShatterState
    {
        public int SwordId;
        public int Level;
        public long PeakValue;
        public bool InFrenzy;
    }

    [Serializable]
    public sealed class StrikeSnapshot
    {
        public List<Sword> Swords = new List<Sword>();
        public int SelectedSwordId;
        public long Gold;
        public long ChaliceTributeToday;
        public int GiantSpineCharge;
        public int GiantSpineShields;
        public bool WireSheathUsedToday;
        public int TwinCountToday;

        public int PendingInheritLevel;
        public int PendingInheritPips;
        public int PendingDawnBreakLevels;
        public bool PendingHungryMolar;
        public FrenzyState Frenzy = new FrenzyState();
    }

    [Serializable]
    public sealed class RunStats
    {
        public int TotalStrikes;
        public int TotalGreat;
        public int TotalShatters;
        public int MaxSwordLevel;
        public long MaxSwordValue;
        public int TributesMet;
        public int FrenziesEntered;
        public int EndlessTributesMet;
    }

    [Serializable]
    public sealed class RunState
    {
        public int Day = 1;
        /// <summary>Real-world local date (yyyy-MM-dd) when this run started, anchoring the north-wall calendar.</summary>
        public string CalendarStartDate;
        public GamePhase Phase = GamePhase.Workshop;
        public long Gold;
        public int DragonRage;
        public int NextSwordId = 1;
        public int SelectedSwordId;
        public int VendingSwordCoins;

        public List<Sword> Swords = new List<Sword>();
        public List<string> Relics = new List<string>();
        /// <summary>Meta-unlocked masterwork / achievement relic ids. Default empty = locked.</summary>
        public List<string> UnlockedRelics = new List<string>();
        public List<string> StarterRelicChoices = new List<string>();
        public List<ShopRelicSlot> ShopRelics = new List<ShopRelicSlot>();

        public int RerollsToday;
        /// <summary>Relic shop: how many times each relic id has been stocked today (same-day repeat weight decay).</summary>
        public Dictionary<string, int> ShopSeenToday = new Dictionary<string, int>();
        public bool AdRerollUsedToday;
        public bool AdRescueUsedToday;
        public bool AdRageForgiveUsedInRun;

        public long ChaliceTributeToday;
        public int GiantSpineCharge;
        public int GiantSpineShields;
        public bool WireSheathUsedToday;
        public int TwinCountToday;
        public int WornVoucherRerollsLeft;
        public int CollectorsHookUsedToday;
        public int ExtraSwordsTomorrow;
        public int UndertakerLedgerExtra;
        public bool DragonsPardonUsed;
        public int OssuaryTicketDamage;
        public int OssuaryTicketMaintain;
        public int OssuaryTicketSuccess;
        public int OssuaryTicketGreat;
        public int FateKnifeRemoved; // 0 none, 1-5 outcome
        public int MerchantExtraOffers;
        /// <summary>Merchant's Credit Stand: +1 relic slot this run (max 9).</summary>
        public int ExtraRelicSlots;
        /// <summary>At most one run-ticket purchase per ghost visit.</summary>
        public bool GhostTicketBoughtThisVisit;
        public double RoyalChangeCredit;
        public int TaxTallyCredits;
        public int ChrysalisDaysLeft;
        public bool TwoFacedAltarBreak; // alternates: true=Break, false=Great
        public bool PendingTwoFacedForce;
        public int CrystalBallCharges;
        public int CrystalBallReveal = -1;
        /// <summary>Ticket signature captured when the crystal ball revealed; must match next strike or the reveal is void.</summary>
        public string CrystalBallSig;
        /// <summary>Sword id on the anvil that this crystal ball reveal is bound to.</summary>
        public int CrystalBallSwordId;
        public int SplitTwinMirrorCount;
        public double LastRelicValueBonus;
        public int SmithWillLeft = 2;
        public int PendingInheritLevel;
        public int PendingInheritPips;
        public int PendingDawnBreakLevels;
        public bool PendingHungryMolar;
        public bool TwinMoldUsedToday;
        public bool MirrorAnvilUsedRun;

        public Dictionary<string, int> Items = new Dictionary<string, int>();
        public FrenzyState Frenzy = new FrenzyState();
        public GhostMerchantState GhostMerchant = new GhostMerchantState();
        public DragonBossState Boss = new DragonBossState();
        public PendingShatterState PendingShatter;
        public StrikeSnapshot PrevStrikeSnapshot;
        public RunStats Stats = new RunStats();

        public bool DragonDefeated;
        public bool EndlessMode;
        public bool GameOver;
    }

    public sealed class StrikeResult
    {
        public bool Ok;
        public string Reason;
        public StrikeOutcome Outcome;
        public int Roll;
        public EffectiveProbabilities Probabilities;
        public int SwordLevel;
        public long SwordValue;
        public bool FrenzyJustStarted;
        public bool Duplicated;
        public string RelicTriggered;
        public long ChaliceTributeAdded;
        public int InheritedLevel;
        public long AshGoldAdded;
    }

    public sealed class AltarSummary
    {
        public int AltarCount;
        public long AltarSwordValue;
        public long ChaliceTribute;
        public long TotalTribute;
        public long Target;
        public long GoldReward;
        public bool Met;
        public long Shortfall;
        public bool WillSave;
    }

    public sealed class BellSettlementResult
    {
        public bool Ok;
        public string Reason;
        public bool Passed;
        public bool WaivedByWill;
        public bool BossStarted;
        public bool GameOver;
        public long GoldEarned;
        public long TotalTribute;
        public long Target;
        public int DragonRage;
        public int NextDay;
        public bool GhostArrived;
    }

    public sealed class BossAttackResult
    {
        public bool Ok;
        public string Reason;
        public int Damage;
        public int BossHpLeft;
        public bool Victory;
        public bool UsedUltimate;
    }

    public sealed class ActionResult
    {
        public bool Ok;
        public string Reason;
        public string Message;

        public static ActionResult Success(string message = "") => new ActionResult { Ok = true, Message = message };
        public static ActionResult Fail(string reason) => new ActionResult { Ok = false, Reason = reason };
    }
}
