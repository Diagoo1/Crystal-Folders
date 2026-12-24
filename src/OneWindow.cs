using System;
using System.IO;
using System.IO.Pipes;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Threading;

namespace CrystalFolders
{
    /// <summary>Windows starts the program once for each selected folder. The first one stays, the others give it their folder and close.</summary>
    internal sealed class OneWindow
    {
        private readonly string _name;
        private Mutex? _mutex; // held as long as the program runs
        private readonly Mutex _open = new Mutex(false, "CrystalFolders-Open"); // for the uninstaller

        public OneWindow(string dataFolder)
        {
            using var sha = SHA256.Create();
            _name = "CrystalFolders-" + BitConverter.ToString(sha.ComputeHash(Encoding.UTF8.GetBytes(Environment.UserName + "|" + dataFolder.ToUpperInvariant())), 0, 8).Replace("-", "");
        }

        /// <summary>True: another one is open and has taken the paths.</summary>
        public bool GiveToOther(string[] paths)
        {
            _mutex = new Mutex(false, _name, out var first);
            if (first) return false;
            try
            {
                AllowSetForegroundWindow(-1);
                using var pipe = new NamedPipeClientStream(".", _name, PipeDirection.Out);
                pipe.Connect(10000);
                using var writer = new BinaryWriter(pipe, Encoding.UTF8);
                writer.Write(paths.Length);
                foreach (var path in paths) writer.Write(path);
                writer.Flush();
                return true;
            }
            catch (Exception e) when (e is IOException || e is TimeoutException || e is UnauthorizedAccessException) { return false; } // then a window of its own
        }

        /// <summary>For the next version, which starts before this process is gone.</summary>
        public void Release() => _mutex?.Dispose();

        public void Listen(Action<string[]> take) => new Thread(() =>
        {
            while (true)
            {
                try
                {
                    using var pipe = new NamedPipeServerStream(_name, PipeDirection.In, NamedPipeServerStream.MaxAllowedServerInstances);
                    pipe.WaitForConnection();
                    using var reader = new BinaryReader(pipe, Encoding.UTF8);
                    var paths = new string[Math.Min(Math.Max(reader.ReadInt32(), 0), 10000)];
                    for (var i = 0; i < paths.Length; i++) paths[i] = reader.ReadString();
                    take(paths);
                }
                catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { Thread.Sleep(200); }
            }
        }) { IsBackground = true, Name = "Other starts" }.Start();

        [DllImport("user32.dll")] private static extern bool AllowSetForegroundWindow(int process);
    }
}
