
namespace HeavyBatchFurnace;

public sealed class ModConfig
{
    // =============================================
    // HEAVY FURNACE - PENGATURAN LAMA
    // =============================================

    public int RequiredOre { get; set; } = 100;

    public bool RemoveCoalRequirement { get; set; } = true;

    public int OutputBars { get; set; } = 20;

    public bool ScaleQuartzProportionally { get; set; } = true;

    public double ProcessingTimeMultiplier { get; set; } = 0.5;

    public int MinimumProcessingMinutes { get; set; } = 10;


    // =============================================
    // VANILLA FURNACE - PENGATURAN BARU
    // =============================================

    public int FurnaceRequiredOre { get; set; } = 25;

    public int FurnaceOutputBars { get; set; } = 5;

    public bool FurnaceRemoveCoalRequirement { get; set; } = true;
}
