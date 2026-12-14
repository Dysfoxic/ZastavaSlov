using System;
using System.Collections.Generic;

namespace Zastava
{
    internal sealed class TimedStrength
    {
        private List<(float strength, double remaining)> active;

        public float Strength
        {
            get
            {
                int index = StrongestIndex();
                return index < 0 ? 0 : active[index].strength;
            }
        }

        public void Apply(float strength, float duration)
        {
            if (strength <= 0 || duration <= 0)
                return;
            active ??= new List<(float, double)>();
            foreach (var existing in active)
                if (existing.strength >= strength && existing.remaining >= duration)
                    return;
            for (int index = active.Count - 1; index >= 0; index--)
                if (active[index].strength <= strength && active[index].remaining <= duration)
                    active.RemoveAt(index);
            active.Add((strength, duration));
        }

        public float Advance(float seconds)
        {
            double elapsed = seconds;
            double total = 0;
            while (elapsed > 0)
            {
                int strongest = StrongestIndex();
                if (strongest < 0)
                    break;
                var peak = active[strongest];
                double step = Math.Min(peak.remaining, elapsed);
                total += peak.strength * step;
                elapsed -= step;
                for (int index = active.Count - 1; index >= 0; index--)
                {
                    var effect = active[index];
                    if (effect.remaining <= step)
                        active.RemoveAt(index);
                    else
                        active[index] = (effect.strength, effect.remaining - step);
                }
            }
            return (float)total;
        }

        private int StrongestIndex()
        {
            if (active == null || active.Count == 0)
                return -1;
            int strongest = 0;
            for (int index = 1; index < active.Count; index++)
                if (active[index].strength > active[strongest].strength)
                    strongest = index;
            return strongest;
        }
    }
}
