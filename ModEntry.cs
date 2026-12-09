using StardewModdingAPI;
using StardewModdingAPI.Events;
using StardewValley.GameData.Machines;

namespace HeavyBatchFurnace;

public sealed class ModEntry : Mod
{
    private const string CoalQualifiedId = "(O)382";
    private const string GmcmUniqueId = "spacechase0.GenericModConfigMenu";

    private ModConfig Config = null!;

    public override void Entry(IModHelper helper)
    {
        Config = helper.ReadConfig<ModConfig>();
        helper.Events.Content.AssetRequested += OnAssetRequested;
        helper.Events.GameLoop.GameLaunched += OnGameLaunched;
    }

    private void OnGameLaunched(object? sender, GameLaunchedEventArgs e)
    {
        var gmcm = Helper.ModRegistry.GetApi<IGenericModConfigMenuApi>(GmcmUniqueId);
        if (gmcm is null)
            return;

        gmcm.Register(
            mod: ModManifest,
            reset: () => Config = new ModConfig(),
            save: () =>
            {
                Helper.WriteConfig(Config);
                Helper.GameContent.InvalidateCache("Data/Machines");
            }
        );

        gmcm.AddNumberOption(
            mod: ModManifest,
            getValue: () => Config.RequiredOre,
            setValue: value => Config.RequiredOre = value,
            name: () => "Jumlah Ore Dibutuhkan",
            tooltip: () => "Jumlah ore yang dibutuhkan untuk satu kali proses Heavy Furnace.",
            min: 1,
            max: 999,
            interval: 1
        );

        gmcm.AddBoolOption(
            mod: ModManifest,
            getValue: () => Config.RemoveCoalRequirement,
            setValue: value => Config.RemoveCoalRequirement = value,
            name: () => "Hapus Kebutuhan Coal",
            tooltip: () => "Jika aktif, Heavy Furnace tidak memerlukan Coal sebagai bahan tambahan."
        );

        gmcm.AddNumberOption(
            mod: ModManifest,
            getValue: () => Config.OutputBars,
            setValue: value => Config.OutputBars = value,
            name: () => "Jumlah Bar Dihasilkan",
            tooltip: () => "Jumlah bar pasti yang dihasilkan dari satu batch smelting.",
            min: 1,
            max: 200,
            interval: 1
        );

        gmcm.AddBoolOption(
            mod: ModManifest,
            getValue: () => Config.ScaleQuartzProportionally,
            setValue: value => Config.ScaleQuartzProportionally = value,
            name: () => "Lindungi Resep Quartz",
            tooltip: () => "Menjaga output Quartz/Fire Quartz tetap memakai stack awal."
        );

        gmcm.AddNumberOption(
            mod: ModManifest,
            getValue: () => (float)Config.ProcessingTimeMultiplier,
            setValue: value => Config.ProcessingTimeMultiplier = Math.Round(value, 2),
            name: () => "Pengali Waktu Proses",
            tooltip: () => "0.5 = 2x lebih cepat, 0.25 = 4x lebih cepat, 1.0 = durasi normal.",
            min: 0.05f,
            max: 2.0f,
            interval: 0.05f,
            formatValue: value => $"{value:0.00}x"
        );

        gmcm.AddNumberOption(
            mod: ModManifest,
            getValue: () => Config.MinimumProcessingMinutes,
            setValue: value => Config.MinimumProcessingMinutes = value,
            name: () => "Batas Menit Minimum",
            tooltip: () => "Durasi minimum proses smelting dalam menit in-game.",
            min: 1,
            max: 240,
            interval: 5
        );
    }

    private void OnAssetRequested(object? sender, AssetRequestedEventArgs e)
    {
        if (!e.NameWithoutLocale.IsEquivalentTo("Data/Machines"))
            return;

        e.Edit(asset =>
        {
            var machines = asset.AsDictionary<string, MachineData>().Data;
            if (!machines.TryGetValue("(BC)HeavyFurnace", out MachineData? heavyFurnace) &&
                !machines.TryGetValue("HeavyFurnace", out heavyFurnace))
            {
                return;
            }

            int targetOre = Math.Max(1, Config.RequiredOre);
            int targetOutput = Math.Max(1, Config.OutputBars);
            double timeMultiplier = Math.Clamp(Config.ProcessingTimeMultiplier, 0.01, 10.0);
            int minMinutes = Math.Max(1, Config.MinimumProcessingMinutes);

            if (heavyFurnace.AdditionalIngredients is not null && Config.RemoveCoalRequirement)
            {
                heavyFurnace.AdditionalIngredients.RemoveAll(ing => ing.Id == CoalQualifiedId);
            }

            if (heavyFurnace.Triggers is not null)
            {
                foreach (MachineItemTrigger trigger in heavyFurnace.Triggers)
                {
                    if (trigger.RequiredCount > 1)
                    {
                        trigger.RequiredCount = targetOre;
                    }
                }
            }

            if (heavyFurnace.OutputRules is not null)
            {
                foreach (MachineOutputRule rule in heavyFurnace.OutputRules)
                {
                    if (rule.MinutesUntilReady > 0)
                    {
                        int scaledMinutes = (int)Math.Round(rule.MinutesUntilReady * timeMultiplier);
                        rule.MinutesUntilReady = Math.Max(minMinutes, scaledMinutes);
                    }

                    if (rule.OutputItem is null)
                        continue;

                    foreach (MachineItemOutput output in rule.OutputItem)
                    {
                        int baseMin = Math.Max(1, output.MinStack);
                        if (Config.ScaleQuartzProportionally && baseMin < 5)
                        {
                            output.MinStack = baseMin;
                            output.MaxStack = Math.Max(baseMin, output.MaxStack);
                        }
                        else
                        {
                            output.MinStack = targetOutput;
                            output.MaxStack = targetOutput;
                        }
                    }
                }
            }
        });
    }
}
