// Started by the protected game (EasyAntiCheat.cs): UberStrikeWatch.exe <process id of the game>
// EAC closes the game with exit code 0xEEACxxxx when it finds a cheat tool, and nobody else gets to know.
// This program waits for that code and reports it to the server, or keeps the report for the next start.
// stdin: "<report url> <token>" lines from the game, the token says who is logged in. Built by SceneExporter.BuildWindows64Standalone.
using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;

static class UberStrikeWatch
{
    const uint Synchronize = 0x00100000, QueryLimitedInformation = 0x1000, Infinite = 0xFFFFFFFF;
    const int MaxPending = 20;

    static readonly object Lock = new object();
    static readonly char[] Space = { ' ' };
    static readonly string PendingFile = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "UberStrike", "eac-closed.txt");
    static string _url, _token;

    static int Main(string[] args)
    {
        uint pid;
        if (args.Length != 1 || !uint.TryParse(args[0], out pid))
            return 2;
        // only what is needed to wait and to read the exit code
        IntPtr game = OpenProcess(Synchronize | QueryLimitedInformation, false, pid);
        if (game == IntPtr.Zero)
            return 3;
        ServicePointManager.SecurityProtocol = SecurityProtocolType.Tls12;

        var input = new Thread(ReadLogins) { IsBackground = true };
        input.Start();
        WaitForSingleObject(game, Infinite);
        uint code;
        if (!GetExitCodeProcess(game, out code) || code >> 16 != 0xEEAC)
            return 0;
        lock (Lock)
        {
            if (_token == null)
                return 0; // nobody was logged in
            try
            {
                List<string> pending = Load();
                pending.Add(code + " " + (long)(DateTime.UtcNow - new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc)).TotalSeconds + " " + _token);
                Save(pending);
                SendPending();
            }
            catch (Exception)
            {
                return 1; // Windows would show an error window
            }
        }
        return 0;
    }

    static void ReadLogins()
    {
        string line;
        while ((line = Console.In.ReadLine()) != null)
        {
            // the game's writer can put a byte order mark in front
            int start = line.IndexOf("http", StringComparison.Ordinal);
            string[] p = start < 0 ? new string[0] : line.Substring(start).Split(Space);
            if (p.Length != 2)
                continue;
            lock (Lock)
            {
                _url = p[0];
                _token = p[1];
                try
                {
                    SendPending();
                }
                catch (Exception)
                {
                    // an error here must not end the process: the report stays in the file, the wait for the game goes on
                }
            }
        }
    }

    static void SendPending()
    {
        List<string> pending = Load();
        if (pending.Count == 0)
            return;
        pending.RemoveAll(Send);
        Save(pending);
    }

    // report = "<code> <unix time> <token>", the token of the player it is about: the next player can be another one.
    // true = the server has it or never wants it
    static bool Send(string report)
    {
        string[] p = report.Split(Space);
        uint code;
        long at;
        if (p.Length != 3 || !uint.TryParse(p[0], out code) || !long.TryParse(p[1], out at))
            return true;
        try
        {
            var r = (HttpWebRequest)WebRequest.Create(_url);
            r.Method = "POST";
            r.ContentType = "application/json";
            r.Timeout = 10000;
            r.Headers["Authorization"] = "Bearer " + p[2];
            byte[] body = Encoding.ASCII.GetBytes("{\"code\":" + code + ",\"at\":" + at + "}");
            using (Stream s = r.GetRequestStream())
                s.Write(body, 0, body.Length);
            using (r.GetResponse())
                return true;
        }
        catch (WebException e)
        {
            var response = e.Response as HttpWebResponse;
            return response != null && (response.StatusCode == HttpStatusCode.BadRequest || response.StatusCode == HttpStatusCode.Unauthorized);
        }
        catch (IOException)
        {
            return false;
        }
    }

    static List<string> Load()
    {
        try
        {
            return new List<string>(File.ReadAllLines(PendingFile));
        }
        catch (IOException)
        {
            return new List<string>();
        }
    }

    static void Save(List<string> pending)
    {
        if (pending.Count == 0)
        {
            File.Delete(PendingFile);
            return;
        }
        if (pending.Count > MaxPending)
            pending.RemoveRange(0, pending.Count - MaxPending);
        Directory.CreateDirectory(Path.GetDirectoryName(PendingFile));
        File.WriteAllLines(PendingFile, pending.ToArray());
    }

    [DllImport("kernel32.dll", SetLastError = true)]
    static extern IntPtr OpenProcess(uint access, bool inherit, uint pid);

    [DllImport("kernel32.dll", SetLastError = true)]
    static extern uint WaitForSingleObject(IntPtr handle, uint ms);

    [DllImport("kernel32.dll", SetLastError = true)]
    static extern bool GetExitCodeProcess(IntPtr handle, out uint code);
}
