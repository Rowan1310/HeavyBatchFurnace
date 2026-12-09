using System.Collections;
using System.Reflection;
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

            if (heavyFurnace.OutputRules is null)
                return;

            int targetOre = Math.Max(1, Config.RequiredOre);
            int targetOutput = Math.Max(1, Config.OutputBars);
            double timeMultiplier = Math.Clamp(Config.ProcessingTimeMultiplier, 0.01, 10.0);
            int minMinutes = Math.Max(1, Config.MinimumProcessingMinutes);

            foreach (MachineOutputRule rule in heavyFurnace.OutputRules)
            {
                if (Config.RemoveCoalRequirement)
                {
                    TryRemoveCoalFromRule(rule);
                }

                TryUpdateTriggerCount(rule, targetOre);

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
        });
    }

    private static void TryRemoveCoalFromRule(MachineOutputRule rule)
    {
        PropertyInfo? prop = rule.GetType().GetProperty("AdditionalIngredients", BindingFlags.Public | BindingFlags.Instance);
        if (prop?.GetValue(rule) is not IList list)
            return;

        for (int i = list.Count - 1; i >= 0; i--)
        {
            object? item = list[i];
            if (item is null)
                continue;

            PropertyInfo? idProp = item.GetType().GetProperty("Id", BindingFlags.Public | BindingFlags.Instance)
                                ?? item.GetType().GetProperty("ItemId", BindingFlags.Public | BindingFlags.Instance);
            if (idProp?.GetValue(item) is string id && id == CoalQualifiedId)
            {
                list.RemoveAt(i);
            }
        }
    }

    private static void TryUpdateTriggerCount(MachineOutputRule rule, int targetOre)
    {
        PropertyInfo? prop = rule.GetType().GetProperty("Triggers", BindingFlags.Public | BindingFlags.Instance);
        if (prop?.GetValue(rule) is not IEnumerable triggers)
            return;

        foreach (object? trigger in triggers)
        {
            if (trigger is null)
                continue;

            PropertyInfo? countProp = trigger.GetType().GetProperty("RequiredCount", BindingFlags.Public | BindingFlags.Instance)
                                   ?? trigger.GetType().GetProperty("RequiredItemCount", BindingFlags.Public | BindingFlags.Instance);
            if (countProp is not null && countProp.CanWrite && countProp.PropertyType == typeof(int))
            {
                int current = (int)(countProp.GetValue(trigger) ?? 0);
                if (current > 1)
                {
                    countProp.SetValue(trigger, targetOre);
                }
            }
        }
    }
}
