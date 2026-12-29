using System;
using System.IO;
using System.Media;
using System.Text;

namespace BuildGuide
{
    /// <summary>The sound of a pop-up: two soft tones, a quarter of a second, made here so the program needs no sound file.</summary>
    static class Ding
    {
        static SoundPlayer player;
        public static void Play() { if (player == null) { player = new SoundPlayer(new MemoryStream(Wave())); player.Load(); } player.Play(); }
        static byte[] Wave()
        {
            const int Rate = 22050, Count = Rate * 45 / 100; MemoryStream m = new MemoryStream(); BinaryWriter w = new BinaryWriter(m); w.Write(Encoding.ASCII.GetBytes("RIFF")); w.Write(36 + Count * 2); w.Write(Encoding.ASCII.GetBytes("WAVEfmt ")); w.Write(16); w.Write((short)1); w.Write((short)1); w.Write(Rate); w.Write(Rate * 2); w.Write((short)2); w.Write((short)16); w.Write(Encoding.ASCII.GetBytes("data")); w.Write(Count * 2);
            for (int i = 0; i < Count; i++) { double t = (double)i / Rate, v = Tone(t, 659.3) + Tone(t - 0.09, 987.8); w.Write((short)(v * 2600)); } w.Flush(); return m.ToArray();
        }
        static double Tone(double t, double hertz) { return t < 0 ? 0 : Math.Sin(2 * Math.PI * hertz * t) * Math.Min(1, t / 0.006) * Math.Exp(-t * 13); }
    }
}
