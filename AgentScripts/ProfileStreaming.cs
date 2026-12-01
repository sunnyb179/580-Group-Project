using System.Threading.Tasks;

/// <summary>Explicit Editor entry; uses the exact same recorder as the standalone route.</summary>
public static class ProfileStreaming
{
    public static Task<string> Run(string label = "after-long", float distance = 960, float speed = 16)
        => MoonlitStreamingBenchmark.Capture(label, distance, speed, "output/moonlit-bloom/streaming-baseline");
}
