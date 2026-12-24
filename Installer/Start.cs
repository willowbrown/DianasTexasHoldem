// The game starts but never shows a window when Windows opens it straight from a shortcut.
// Shortcuts run this instead, which starts the game directly.
using System;
using System.Diagnostics;
using System.IO;

static class Start
{
    static void Main()
    {
        string folder = AppDomain.CurrentDomain.BaseDirectory;
        Process.Start(new ProcessStartInfo(Path.Combine(folder, "DianasTexasHoldem.exe"))
        {
            UseShellExecute = false,
            WorkingDirectory = folder
        });
    }
}
