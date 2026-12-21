using System;
using System.Collections.Generic;

namespace Offgrid.Core
{
    /// <summary>Small random source abstraction so reward logic can be tested deterministically.</summary>
    public interface IRandomSource
    {
        /// <summary>Uniform double in [0, 1).</summary>
        double NextDouble();
        /// <summary>Uniform int in [0, maxExclusive).</summary>
        int NextInt(int maxExclusive);
    }

    public sealed class SystemRandomSource : IRandomSource
    {
        private readonly Random _random;

        public SystemRandomSource() { _random = new Random(); }
        public SystemRandomSource(int seed) { _random = new Random(seed); }

        public double NextDouble() { return _random.NextDouble(); }

        public int NextInt(int maxExclusive)
        {
            if (maxExclusive <= 0) return 0;
            return _random.Next(maxExclusive);
        }
    }

    /// <summary>Deterministic xorshift64* generator. Used for tests and reproducible rolls.</summary>
    public sealed class XorShiftRng : IRandomSource
    {
        private ulong _state;

        public XorShiftRng(ulong seed)
        {
            _state = seed == 0UL ? 0x9E3779B97F4A7C15UL : seed;
        }

        public ulong NextUInt64()
        {
            ulong x = _state;
            x ^= x >> 12;
            x ^= x << 25;
            x ^= x >> 27;
            _state = x;
            return unchecked(x * 0x2545F4914F6CDD1DUL);
        }

        public double NextDouble()
        {
            return (NextUInt64() >> 11) * (1.0 / 9007199254740992.0);
        }

        public int NextInt(int maxExclusive)
        {
            if (maxExclusive <= 0) return 0;
            return (int)(NextUInt64() % (ulong)maxExclusive);
        }
    }

    public static class RngExtensions
    {
        public static int Range(this IRandomSource rng, int minInclusive, int maxInclusive)
        {
            if (maxInclusive <= minInclusive) return minInclusive;
            return minInclusive + rng.NextInt(maxInclusive - minInclusive + 1);
        }

        public static float Range(this IRandomSource rng, float min, float max)
        {
            return min + (float)(rng.NextDouble() * (max - min));
        }

        public static T Pick<T>(this IRandomSource rng, IList<T> items)
        {
            if (items == null || items.Count == 0) return default(T);
            return items[rng.NextInt(items.Count)];
        }

        public static void Shuffle<T>(this IRandomSource rng, IList<T> items)
        {
            if (items == null) return;
            for (int i = items.Count - 1; i > 0; i--)
            {
                int j = rng.NextInt(i + 1);
                T tmp = items[i];
                items[i] = items[j];
                items[j] = tmp;
            }
        }
    }
}
