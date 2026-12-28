using System;
using System.Runtime.InteropServices;

namespace BraapSynth
{
    /// <summary>
    /// Memory that C# does not clean up by itself. The sound thread of a game may only use this kind,
    /// because then the cleaning of the normal memory can never interrupt the sound.
    /// Every piece remembers the one before it, so that all of them can be given back together.
    /// </summary>
    internal unsafe struct EngineMemory
    {
        // Room for the note about the piece before. 16 bytes keep the numbers after it well placed.
        private const int NoteSize = 16;

        private byte* newest;

        /// <summary>Returns room for this many values, all zero.</summary>
        public T* Take<T>(int count) where T : unmanaged
        {
            int size = NoteSize + count * sizeof(T);
            byte* piece = (byte*)Marshal.AllocHGlobal(size);
            new Span<byte>(piece, size).Clear();
            *(byte**)piece = newest;
            newest = piece;
            return (T*)(piece + NoteSize);
        }

        public void GiveBackAll()
        {
            byte* piece = newest;
            while (piece != null)
            {
                byte* before = *(byte**)piece;
                Marshal.FreeHGlobal((IntPtr)piece);
                piece = before;
            }
        }
    }
}
