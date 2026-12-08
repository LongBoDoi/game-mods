namespace LastFrontier.Core
{
    public sealed class Rng
    {
        public int State;

        public Rng(int seed)
        {
            // Spread small or similar seeds so they do not start on nearby xorshift states.
            uint x = unchecked((uint)seed * 2654435761u) ^ 0x9E3779B9u;
            State = unchecked((int)(x == 0 ? 0x6D2B79F5u : x));
        }

        private uint NextUInt()
        {
            uint x = unchecked((uint)State);
            if (x == 0) x = 0x6D2B79F5u;   // xorshift never leaves 0; a hand-edited save could hold it
            x ^= x << 13;
            x ^= x >> 17;
            x ^= x << 5;
            State = unchecked((int)x);
            return x;
        }

        public double NextDouble()
        {
            return NextUInt() / 4294967296.0;
        }

        public int Next(int maxExclusive)
        {
            if (maxExclusive <= 1) return 0;
            int v = (int)(NextDouble() * maxExclusive);
            return v < maxExclusive ? v : maxExclusive - 1;
        }
    }
}
