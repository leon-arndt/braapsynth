namespace BraapSynth
{
    /// <summary>
    /// Very fast random numbers (a method called xorshift).
    /// The one that comes with C# is better, but too slow to ask 200,000 times per second on a phone.
    /// </summary>
    internal sealed class Dice
    {
        private uint state;

        public Dice(int seed)
        {
            // Mix the seed, so that 1 and 2 give very different sounds. Zero would never change.
            state = (uint)seed * 2654435769u + 1013904223u;
            if (state == 0) state = 1;
        }

        /// <summary>Returns a number from 0 to 1.</summary>
        public double Roll()
        {
            state ^= state << 13;
            state ^= state >> 17;
            state ^= state << 5;
            return state * (1.0 / 4294967296.0);
        }
    }
}
