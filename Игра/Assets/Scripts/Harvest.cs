using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Zastava
{
    internal sealed partial class Battle
    {
        private static bool IsHarvest(Effect effect) => effect.id == "gather_gold" || effect.id == "gather_wood";

        private void RefreshFieldActions(Structure building)
        {
            building.FieldActions.RemoveAll(action => !building.FieldWords.Contains(action.Field));
            building.Harvests.RemoveAll(cycle => cycle.Field != null && !building.FieldWords.Contains(cycle.Field));
            foreach (var effect in Catalog.Effects(building.Origin.Reading.effects).Where(IsHarvest))
                if (!building.Harvests.Any(cycle => cycle.Field == null && cycle.Effect == effect))
                    building.Harvests.Add(new HarvestCycle { Effect = effect });
            foreach (var field in building.FieldWords)
                foreach (var effect in field.Effects)
                {
                    if (IsHarvest(effect))
                    {
                        if (!building.Harvests.Any(cycle => cycle.Field == field && cycle.Effect == effect))
                            building.Harvests.Add(new HarvestCycle { Field = field, Effect = effect });
                    }
                    else if ((effect.interval > 0 || effect.id == "death_burst")
                        && !building.FieldActions.Any(action => action.Field == field && action.Effect == effect))
                        building.FieldActions.Add(new FieldAction { Field = field, Effect = effect });
                }
        }

        private float HarvestSpeed(Structure building) => 1 + (Stat(building, "harvest_rate") + bonuses.Harvest) / 100;

        private void Gather(Structure building, double delta, float speed,
            HashSet<(Vector2Int from, Vector2Int to, bool gold)> acceleratedFx = null)
        {
            foreach (var cycle in building.Harvests)
            {
                var effect = cycle.Effect;
                bool gold = effect.id == "gather_gold";
                var deposit = SourceFor(building.Cell, gold);
                if (deposit == null)
                {
                    cycle.Progress = 0;
                    continue;
                }
                cycle.Progress += delta * speed;
                while (deposit != null && cycle.Progress + 0.000001 >= effect.interval)
                {
                    cycle.Progress = Math.Max(0, cycle.Progress - effect.interval);
                    float upgrade = cycle.Field == null ? HarvestLevel : HarvestLevel * 0.5f;
                    cycle.Credit += effect.value + upgrade;
                    int payout = Mathf.FloorToInt(cycle.Credit);
                    cycle.Credit -= payout;
                    int amount = Mathf.Min(deposit.Amount, payout);
                    if (amount == 0)
                        continue;
                    deposit.Amount -= amount;
                    if (gold)
                    {
                        Gold += amount;
                        Report.Gold += amount;
                    }
                    else
                    {
                        Wood += amount;
                        Report.Wood += amount;
                    }
                    if (acceleratedFx == null)
                        AddFx(deposit.Cell, building.Cell, gold ? "gold" : "wood");
                    else
                        acceleratedFx.Add((deposit.Cell, building.Cell, gold));
                    if (deposit.Amount == 0)
                        deposit = SourceFor(building.Cell, gold);
                }
                if (deposit == null)
                    cycle.Progress = 0;
            }
        }

        private void CollectRemainingHarvest(double seconds)
        {
            var gatherers = Structures.Where(building => building.Hp > 0 && building.Harvests.Count > 0)
                .Select(building => (building, speed: HarvestSpeed(building))).ToArray();
            if (gatherers.Length == 0)
                return;
            int previousWood = Wood, previousGold = Gold;
            var harvestFx = new HashSet<(Vector2Int from, Vector2Int to, bool gold)>();
            // Сохраняем порядок обычных циклов, когда несколько построек делят один источник.
            while (seconds > 0)
            {
                double step = Math.Min(seconds, StepSeconds);
                foreach (var (building, speed) in gatherers)
                    Gather(building, step, speed, harvestFx);
                seconds -= step;
            }
            Report.BonusWood = Wood - previousWood;
            Report.BonusGold = Gold - previousGold;
            foreach (var (from, to, gold) in harvestFx)
                AddFx(from, to, gold ? "gold" : "wood");
        }
    }
}
