namespace HeavyBatchFurnace;

public sealed class ModConfig
{
    public int RequiredOre { get; set; } = 100;
    public bool RemoveCoalRequirement { get; set; } = true;
    public int OutputBars { get; set; } = 20;
    public bool ScaleQuartzProportionally { get; set; } = true;
    public double ProcessingTimeMultiplier { get; set; } = 0.5;
    public int MinimumProcessingMinutes { get; set; } = 10;
}
