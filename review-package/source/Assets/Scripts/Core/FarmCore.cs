using System;
using System.Collections.Generic;

namespace IdleFarm.Core
{
    public enum Product { Egg = 0, Milk = 1, Wheat = 2, Corn = 3, Tomato = 4, Potato = 5 }
    public enum Crop { Wheat = 0, Corn = 1, Tomato = 2, Potato = 3 }

    [Serializable]
    public class CropDef
    {
        public string Name; public int SeedCost; public int GrowSeconds; public int Yield; public int SellPrice;
        public CropDef(string n, int seed, int grow, int yield, int sell)
        { Name = n; SeedCost = seed; GrowSeconds = grow; Yield = yield; SellPrice = sell; }
        public Product Product { get { return (Product)(2 + (int)Enum.Parse(typeof(Crop), Name)); } }
    }

    /// All balance numbers live here so prices/profits are easy to tune.
    [Serializable]
    public class FarmConfig
    {
        public int StartMoney = 500;
        public int ChickenPrice = 50; public int CowPrice = 200;
        public double EggsPerChickenPerHour = 6;   // 1 egg / 10 min
        public double MilkPerCowPerHour = 3;       // 1 milk / 20 min
        public int EggPrice = 8; public int MilkPrice = 25;
        public int BaseStorageCapacity = 100; public int StoragePerUpgrade = 100;
        public int BaseCoopCapacity = 5; public int CoopCapacityPerLevel = 5;
        public int BaseBarnCapacity = 3; public int BarnCapacityPerLevel = 3;
        public int CoopUpgradeBase = 150; public int BarnUpgradeBase = 400;
        public int FieldUpgradeBase = 120; public int StorageUpgradeBase = 200;
        public int LandPrice = 1000;
        public double OfflineCapHours = 12;
        public List<CropDef> Crops = new List<CropDef>
        {
            new CropDef("Wheat",  10,  120, 4, 6),
            new CropDef("Corn",   25,  300, 4, 14),
            new CropDef("Tomato", 60,  600, 5, 30),
            new CropDef("Potato", 40,  450, 6, 18),
        };
        public int SellPrice(Product p)
        {
            if (p == Product.Egg) return EggPrice;
            if (p == Product.Milk) return MilkPrice;
            return Crops[(int)p - 2].SellPrice;
        }
    }

    [Serializable]
    public class FieldState
    {
        public int CropId = -1;          // -1 empty
        public long PlantedAtUnix = 0;
        public int Level = 1;
    }

    [Serializable]
    public class FarmState
    {
        public int Money;
        public int Chickens = 2;
        public int Cows = 1;
        public int CoopLevel = 1;
        public int BarnLevel = 1;
        public int StorageLevel = 1;
        public bool LandUnlocked = false;
        public List<int> UnlockedParcels = new List<int> { 44, 45, 54, 55 }; // 10x10 parcels, 300m each; central 2x2 is the starting farm
        public int[] Storage = new int[6];       // indexed by Product
        public int PendingEggs = 0;              // produced, not yet collected
        public int PendingMilk = 0;
        public double EggProgress = 0;           // fractional production
        public double MilkProgress = 0;
        public List<FieldState> Fields = new List<FieldState>();
        public long LastSeenUnix = 0;
        public long TotalEarned = 0;
        public long LostToFullStorage = 0;

        public static FarmState NewGame(FarmConfig cfg, long nowUnix)
        {
            var s = new FarmState { Money = cfg.StartMoney, LastSeenUnix = nowUnix };
            for (int i = 0; i < 4; i++) s.Fields.Add(new FieldState());
            return s;
        }
    }

    public class OfflineReport
    {
        public double ElapsedSeconds; public bool Capped; public bool ClockWentBackwards;
        public int EggsProduced; public int MilkProduced; public int CropsReady; public long Lost;
    }

    public class FarmEngine
    {
        public readonly FarmConfig Cfg;
        public FarmState S;
        public bool TrialFreeStore { get; private set; }
        public FarmEngine(FarmConfig cfg, FarmState state)
            : this(cfg, state, TrialStoreConfig.TRIAL_FREE_STORE) { }

        // Internal test seam only. Runtime code uses the public constructor,
        // whose value is fixed at compile time by TrialStoreConfig.
        internal FarmEngine(FarmConfig cfg, FarmState state, bool trialFreeStore)
        {
            Cfg = cfg; S = state; TrialFreeStore = trialFreeStore;
            if (S.UnlockedParcels == null) S.UnlockedParcels = new List<int>();
            foreach (int start in new[] { 44, 45, 54, 55 }) if (!S.UnlockedParcels.Contains(start)) S.UnlockedParcels.Add(start); // migrate pre-expansion saves
            S.UnlockedParcels.RemoveAll(id => id < 0 || id >= 100);
        }
        // Commercial prices remain untouched in FarmConfig. In an explicit
        // trial build every purchasable item's effective price is zero.
        int EffectiveCost(int commercialCost) { return TrialFreeStore ? 0 : commercialCost; }
        public int ChickenPrice { get { return EffectiveCost(Cfg.ChickenPrice); } }
        public int CowPrice { get { return EffectiveCost(Cfg.CowPrice); } }
        public int LandPrice { get { return EffectiveCost(Cfg.LandPrice); } }
        public int SeedCost(Crop crop) { return EffectiveCost(Cfg.Crops[(int)crop].SeedCost); }

        public bool IsParcelUnlocked(int id) { return S.UnlockedParcels.Contains(id); }
        public bool IsParcelAdjacentToOwned(int id)
        {
            if (id < 0 || id >= 100 || IsParcelUnlocked(id)) return false;
            int x = id % 10, z = id / 10;
            return (x > 0 && IsParcelUnlocked(id - 1)) || (x < 9 && IsParcelUnlocked(id + 1)) ||
                   (z > 0 && IsParcelUnlocked(id - 10)) || (z < 9 && IsParcelUnlocked(id + 10));
        }
        public int ParcelPrice(int id)
        {
            int dx = Math.Max(0, Math.Max(4 - id % 10, id % 10 - 5)), dz = Math.Max(0, Math.Max(4 - id / 10, id / 10 - 5));
            int ring = Math.Max(dx, dz);
            return EffectiveCost(2500 * ring * ring + 1000 * ring);
        }
        public bool UnlockParcel(int id)
        {
            // Trial: every locked parcel is immediately available. Commercial
            // progression still requires adjacency and the original price.
            if (id < 0 || id >= 100 || IsParcelUnlocked(id)) return false;
            if (!TrialFreeStore && (!IsParcelAdjacentToOwned(id) || S.Money < ParcelPrice(id))) return false;
            S.Money -= ParcelPrice(id); S.UnlockedParcels.Add(id); return true;
        }

        public int StorageCapacity { get { return Cfg.BaseStorageCapacity + (S.StorageLevel - 1) * Cfg.StoragePerUpgrade; } }
        public int StorageUsed { get { int t = 0; foreach (var v in S.Storage) t += v; return t; } }
        public int StorageFree { get { return Math.Max(0, StorageCapacity - StorageUsed); } }
        public int CoopCapacity { get { return Cfg.BaseCoopCapacity + (S.CoopLevel - 1) * Cfg.CoopCapacityPerLevel; } }
        public int BarnCapacity { get { return Cfg.BaseBarnCapacity + (S.BarnLevel - 1) * Cfg.BarnCapacityPerLevel; } }
        public double EggsPerHour { get { return S.Chickens * Cfg.EggsPerChickenPerHour; } }
        public double MilkPerHour { get { return S.Cows * Cfg.MilkPerCowPerHour; } }
        public double CoinsPerHourPotential { get { return EggsPerHour * Cfg.EggPrice + MilkPerHour * Cfg.MilkPrice; } }

        int PendingCap { get { return StorageCapacity; } } // pending cannot exceed what storage could hold

        /// Advance production by elapsed seconds. Returns produced (eggs, milk) before caps.
        public void Tick(double seconds, out int eggs, out int milk)
        {
            eggs = 0; milk = 0;
            if (seconds <= 0) return;
            S.EggProgress += EggsPerHour * seconds / 3600.0;
            S.MilkProgress += MilkPerHour * seconds / 3600.0;
            eggs = (int)Math.Floor(S.EggProgress); S.EggProgress -= eggs;
            milk = (int)Math.Floor(S.MilkProgress); S.MilkProgress -= milk;
            int eggRoom = Math.Max(0, PendingCap - S.PendingEggs);
            int milkRoom = Math.Max(0, PendingCap - S.PendingMilk);
            if (eggs > eggRoom) { S.LostToFullStorage += eggs - eggRoom; eggs = eggRoom; }
            if (milk > milkRoom) { S.LostToFullStorage += milk - milkRoom; milk = milkRoom; }
            S.PendingEggs += eggs; S.PendingMilk += milk;
        }

        public OfflineReport ApplyOffline(long nowUnix)
        {
            var r = new OfflineReport();
            long lostBefore = S.LostToFullStorage;
            double elapsed = nowUnix - S.LastSeenUnix;
            if (elapsed < 0) { r.ClockWentBackwards = true; elapsed = 0; } // device clock moved back: no reward
            double cap = Cfg.OfflineCapHours * 3600;
            if (elapsed > cap) { r.Capped = true; elapsed = cap; }
            r.ElapsedSeconds = elapsed;
            int eggs, milk; Tick(elapsed, out eggs, out milk);
            r.EggsProduced = eggs; r.MilkProduced = milk;
            foreach (var f in S.Fields) if (IsCropReady(f, nowUnix)) r.CropsReady++;
            r.Lost = S.LostToFullStorage - lostBefore;
            S.LastSeenUnix = Math.Max(S.LastSeenUnix, nowUnix); // never move the watermark backwards
            return r;
        }

        public bool BuyChicken() { if (!TrialFreeStore && (S.Money < ChickenPrice || S.Chickens >= CoopCapacity)) return false; S.Money -= ChickenPrice; S.Chickens++; return true; }
        public bool BuyCow() { if (!TrialFreeStore && (S.Money < CowPrice || S.Cows >= BarnCapacity)) return false; S.Money -= CowPrice; S.Cows++; return true; }

        public int Collect()
        {
            int moved = 0;
            int eggs = Math.Min(S.PendingEggs, StorageFree); S.PendingEggs -= eggs; S.Storage[(int)Product.Egg] += eggs; moved += eggs;
            int milk = Math.Min(S.PendingMilk, StorageFree); S.PendingMilk -= milk; S.Storage[(int)Product.Milk] += milk; moved += milk;
            return moved;
        }

        public int Sell(Product p)
        {
            int count = S.Storage[(int)p]; if (count <= 0) return 0;
            int gain = count * Cfg.SellPrice(p);
            S.Storage[(int)p] = 0; S.Money += gain; S.TotalEarned += gain; return gain;
        }
        public int SellAll() { int g = 0; for (int i = 0; i < 6; i++) g += Sell((Product)i); return g; }

        public bool Plant(int field, Crop crop, long nowUnix)
        {
            if (field < 0 || field >= S.Fields.Count) return false;
            var f = S.Fields[field]; var def = Cfg.Crops[(int)crop];
            if (f.CropId != -1 || S.Money < SeedCost(crop)) return false;
            S.Money -= SeedCost(crop); f.CropId = (int)crop; f.PlantedAtUnix = nowUnix; return true;
        }
        public double CropProgress(FieldState f, long nowUnix)
        {
            if (f.CropId < 0) return 0;
            double p = (double)(nowUnix - f.PlantedAtUnix) / Cfg.Crops[f.CropId].GrowSeconds;
            return Math.Max(0, Math.Min(1, p));
        }
        public bool IsCropReady(FieldState f, long nowUnix) { return f.CropId >= 0 && CropProgress(f, nowUnix) >= 1; }
        public int Harvest(int field, long nowUnix)
        {
            if (field < 0 || field >= S.Fields.Count) return 0;
            var f = S.Fields[field];
            if (!IsCropReady(f, nowUnix)) return 0;
            var def = Cfg.Crops[f.CropId];
            int yield = def.Yield + (f.Level - 1) * 2;
            int stored = Math.Min(yield, StorageFree);
            S.LostToFullStorage += yield - stored;
            S.Storage[(int)def.Product] += stored;
            f.CropId = -1; f.PlantedAtUnix = 0;
            return stored;
        }

        static int UpgradeCost(int baseCost, int level) { return (int)Math.Round(baseCost * Math.Pow(1.8, level - 1)); }
        public int CoopUpgradeCost { get { return EffectiveCost(UpgradeCost(Cfg.CoopUpgradeBase, S.CoopLevel)); } }
        public int BarnUpgradeCost { get { return EffectiveCost(UpgradeCost(Cfg.BarnUpgradeBase, S.BarnLevel)); } }
        public int StorageUpgradeCost { get { return EffectiveCost(UpgradeCost(Cfg.StorageUpgradeBase, S.StorageLevel)); } }
        public int FieldUpgradeCost(int field) { return EffectiveCost(UpgradeCost(Cfg.FieldUpgradeBase, S.Fields[field].Level)); }

        public bool UpgradeCoop() { if (S.Money < CoopUpgradeCost) return false; S.Money -= CoopUpgradeCost; S.CoopLevel++; return true; }
        public bool UpgradeBarn() { if (S.Money < BarnUpgradeCost) return false; S.Money -= BarnUpgradeCost; S.BarnLevel++; return true; }
        public bool UpgradeStorage() { if (S.Money < StorageUpgradeCost) return false; S.Money -= StorageUpgradeCost; S.StorageLevel++; return true; }
        public bool UpgradeField(int field)
        {
            if (field < 0 || field >= S.Fields.Count || S.Money < FieldUpgradeCost(field)) return false;
            S.Money -= FieldUpgradeCost(field); S.Fields[field].Level++; return true;
        }
        public bool UnlockLand()
        {
            if (S.LandUnlocked || S.Money < LandPrice) return false;
            S.Money -= LandPrice; S.LandUnlocked = true;
            S.Fields.Add(new FieldState()); S.Fields.Add(new FieldState()); // expansion adds 2 fields
            return true;
        }
    }
}
