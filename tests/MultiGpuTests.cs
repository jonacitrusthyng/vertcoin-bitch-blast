using System.Text.Json;
using VertcoinOcm;

internal static class MultiGpuTests
{
    internal static void Run(Action<bool, string> check, string dataFile)
    {
        var settings = JsonSerializer.Deserialize<Settings>("""{"GpuKey":"cu:2"}""")!;
        settings.MinerPath = Environment.ProcessPath!;
        settings.DataPath = dataFile;
        settings.Address = "vtc1q49ed04t8vqclja67awkjjgxdre5n0exzumlm62";
        settings.Occupancy = 64;
        settings.Temperature = 72;
        var legacyArgs = settings.MinerArguments();
        check(settings.GpuKeys.SequenceEqual(["cu:2"]) &&
              Option(legacyArgs, "--cu-devices") == "2:b50:o64:m1:t72" && !legacyArgs.Contains("--cl-devices"),
              "v0.5 single-GPU settings launch the original CUDA card");

        settings.GpuKeys = ["cu:0", "cl:0", "cu:2"];
        var restored = JsonSerializer.Deserialize<Settings>(JsonSerializer.Serialize(settings))!;
        check(restored.GpuKeys.SequenceEqual(settings.GpuKeys), "mixed-backend selection survives settings round-trip");
        var snapshot = settings.Copy();
        snapshot.GpuKeys[0] = "cu:8";
        check(settings.GpuKeys[0] == "cu:0", "worker snapshot owns its GPU selection");
        var args = restored.MinerArguments();
        check(Option(args, "--cl-devices") == "0:b50:o64:m1:t72" &&
              Option(args, "--cu-devices") == "0:b50:o64:m1:t72,2:b50:o64:m1:t72",
              "one worker groups selected cards by backend and configures intensity and temperature on each");
        foreach (string[] invalid in new string[][] { [], ["cl:0", "cl:0"], ["cu:1", "cl:-1"], ["cu:0,1"] })
        {
            settings.GpuKeys = invalid;
            bool rejected = false;
            try { settings.MinerArguments(); }
            catch (ArgumentException) { rejected = true; }
            check(rejected, $"invalid GPU selection [{string.Join(", ", invalid)}] prevents launch");
        }

        var stats = new MinerStats();
        stats.Read("INFO Configured 1(CL) and 1(CUDA) workers");
        stats.Read("INFO cl_device(0): hashrate: 100.00 kH/s");
        stats.Read("INFO cl_device(0): hashrate: 150.00 kH/s");
        check(stats.ReportingGpuCount == 1 && stats.Hashrate == 150, "repeated samples from one GPU count once");
        stats.Read("INFO cu_device(0): hashrate: 200.00 kH/s");
        check(stats.ReportingGpuCount == 2 && stats.Hashrate == 350, "OpenCL and CUDA worker zero report independently");
        stats.Read("WARN cl_device(0): gpu temperature limit has reached 76C(max:75C), stopping.");
        check(stats.ReportingGpuCount == 1 && stats.Hashrate == 200, "paused GPU stops contributing to the active rate");
        stats.Read("INFO Exiting worker thread id(1)...");
        check(stats.ReportingGpuCount == 0 && stats.Hashrate == 0, "exiting CUDA worker clears its last sample");
    }

    internal static async Task CheckBenchmarkAsync(Action<bool, string> check, string scratch, string dataFile)
    {
        var cards = new Gpu[] { new("cl", 3, "First GPU"), new("cu", 2, "Second GPU") };
        foreach (bool partial in new[] { true, false })
        {
            string directory = Path.Combine(scratch, partial ? "partial" : "complete");
            Directory.CreateDirectory(directory);
            string exe = Path.Combine(directory, "BenchmarkFixture.exe");
            File.Copy(Environment.ProcessPath!, exe);
            if (partial) File.WriteAllText(Path.Combine(directory, "single-report"), "");
            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(partial ? 5 : 15));
            bool passed;
            try
            {
                await MinerSetup.BenchmarkAsync(exe, dataFile, cards, 64, 72, timeout.Token);
                passed = true;
            }
            catch (OperationCanceledException) when (partial && timeout.IsCancellationRequested) { passed = false; }
            check(passed == !partial, partial ? "offline test waits for the missing GPU and can be cancelled" : "offline test passes when both selected GPUs hash");
            var args = JsonSerializer.Deserialize<string[]>(File.ReadAllText(Path.Combine(directory, "benchmark-args.json")))!;
            check(Option(args, "--url") == "http://127.0.0.1:1" && args.Contains("--benchmark") &&
                  Option(args, "--cl-devices") == "3:b50:o64:m1:t72" && Option(args, "--cu-devices") == "2:b50:o64:m1:t72",
                  "offline worker receives both selected hardware IDs and the loopback benchmark options");
        }
    }

    // VerthashMiner reports per-backend worker ordinals, even when the selected hardware IDs are 3 and 2.
    internal static async Task RunBenchmarkFixtureAsync(string[] args)
    {
        File.WriteAllText("benchmark-args.json", JsonSerializer.Serialize(args));
        bool partial = File.Exists("single-report");
        string log = DateTime.UtcNow.ToString("yyyy-MM-dd HH-mm-ss") + ".txt";
        File.WriteAllText(log, "INFO Configured 1(CL) and 1(CUDA) workers\nINFO cl_device(0): hashrate: 150.00 kH/s\n" +
            (partial ? "" : "INFO cu_device(0): hashrate: 200.00 kH/s\n"));
        await Task.Delay(Timeout.Infinite);
    }

    private static string Option(string[] args, string flag)
    {
        int index = Array.IndexOf(args, flag);
        return index >= 0 && index + 1 < args.Length && Array.LastIndexOf(args, flag) == index ? args[index + 1] : "";
    }
}
