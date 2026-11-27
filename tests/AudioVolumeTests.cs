using System;
using System.Diagnostics;
using System.IO;
using System.Media;
using System.Threading;

namespace ChessStage
{
    internal static class AudioVolumeTests
    {
        [STAThread]
        private static int Main()
        {
            // A silent PCM stream creates a real Windows audio session without
            // playing a tone or touching any other process's volume.
            var wave = new MemoryStream();
            var writer = new BinaryWriter(wave);
            int bytes = 44100 * 2;
            writer.Write(System.Text.Encoding.ASCII.GetBytes("RIFF"));
            writer.Write(36 + bytes);
            writer.Write(System.Text.Encoding.ASCII.GetBytes("WAVEfmt "));
            writer.Write(16); writer.Write((short)1); writer.Write((short)1);
            writer.Write(44100); writer.Write(88200); writer.Write((short)2); writer.Write((short)16);
            writer.Write(System.Text.Encoding.ASCII.GetBytes("data")); writer.Write(bytes);
            writer.Write(new byte[bytes]); writer.Flush(); wave.Position = 0;
            using (var player = new SoundPlayer(wave))
            {
                player.PlayLooping();
                uint pid = (uint)Process.GetCurrentProcess().Id;
                var controller = new AudioVolume();
                int applied = 0;
                for (int i = 0; i < 40 && applied == 0; i++)
                {
                    Thread.Sleep(100);
                    applied = controller.Apply(pid, 37);
                }
                var values = AudioVolume.ReadVolumes(pid);
                bool lowered = applied > 0 && values.Exists(v => Math.Abs(v - .37f) < .01f);
                Console.WriteLine((lowered ? "PASS" : "FAIL") + " session volume reaches 37% (sessions=" + values.Count + ")");
                controller.Apply(pid, 0);
                values = AudioVolume.ReadVolumes(pid);
                bool muted = values.Exists(v => Math.Abs(v) < .01f);
                Console.WriteLine((muted ? "PASS" : "FAIL") + " session volume reaches 0%");
                controller.Apply(pid, 100);
                values = AudioVolume.ReadVolumes(pid);
                bool restored = values.Exists(v => Math.Abs(v - 1f) < .01f);
                Console.WriteLine((restored ? "PASS" : "FAIL") + " session volume returns to 100%");
                player.Stop();
                return lowered && muted && restored ? 0 : 1;
            }
        }
    }
}
